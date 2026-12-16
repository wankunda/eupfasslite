using System.Globalization;
using ClosedXML.Excel;
using Eupfass.Domaine.Site;
using M = Eupfass.Domaine.Site.ModeleHistorique;

namespace Eupfass.Poste.Modules.Administration;

/// <summary>
/// Le fichier Excel de l'historique du site : le poste fabrique le modèle vierge et lit le fichier rempli.
/// Les colonnes sont retrouvées par leur TITRE (ligne 1) : leur ordre dans le fichier n'a pas d'importance.
/// </summary>
public static class FichierHistoriqueExcel
{
    public const string NomModele = "Modele historique site.xlsx";

    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    // ======================== Fabriquer le modèle vierge ========================

    public static byte[] FabriquerModele()
    {
        using var classeur = new XLWorkbook();
        var lisezMoi = classeur.AddWorksheet("Lisez-moi");
        string[] lignes =
        [
            "FASS KORLS · Historique des chiffres du site public",
            "",
            "1. Remplissez les feuilles utiles (les autres peuvent rester vides). Une ligne = un élément.",
            "2. Les titres en gras avec * sont obligatoires. Survolez un titre pour lire son aide.",
            "3. Le nom du projet doit être écrit à l'identique dans toutes les feuilles (majuscules et espaces ignorés).",
            "   Il doit être dans la feuille PROJET, ou être un projet de Lite.",
            "4. Dates au format jj/mm/aaaa. Période des paiements : un mois, par exemple « 01/2023 ».",
            "5. Ne saisissez ni les écarts ni les taux : le site les calcule.",
            "6. L'import REMPLACE tout l'historique déjà enregistré : gardez ce fichier, corrigez-le et réimportez-le.",
            "7. Les chiffres de Lite (factures payées, contrats) s'ajoutent tout seuls ; pour une même structure et une même",
            "   période, la ligne de ce fichier l'emporte sur le calcul.",
        ];
        for (var i = 0; i < lignes.Length; i++) lisezMoi.Cell(i + 1, 1).Value = lignes[i];
        lisezMoi.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14);
        lisezMoi.Column(1).Width = 110;

        foreach (var feuille in M.Feuilles)
        {
            var ws = classeur.AddWorksheet(feuille.Nom);
            for (var c = 0; c < feuille.Colonnes.Count; c++)
            {
                var colonne = feuille.Colonnes[c];
                var cellule = ws.Cell(1, c + 1);
                cellule.Value = colonne.Titre + (colonne.Obligatoire ? " *" : "");
                cellule.Style.Font.SetBold(colonne.Obligatoire);
                cellule.CreateComment().AddText(colonne.Aide);
                ws.Column(c + 1).Width = colonne.Titre == M.Projet ? 40 : 18;
                if (colonne.Titre is M.DateDebut or M.DateFin) ws.Column(c + 1).Style.DateFormat.Format = "dd/MM/yyyy";
                if (colonne.Titre == M.Monnaie)
                    ws.Range(2, c + 1, 5000, c + 1).CreateDataValidation().List("\"CDF,USD,EURO\"");
            }
            ws.Row(1).Style.Fill.SetBackgroundColor(XLColor.LightGray);
            ws.SheetView.FreezeRows(1);
        }

        using var memoire = new MemoryStream();
        classeur.SaveAs(memoire);
        return memoire.ToArray();
    }

    // ======================== Lire un fichier rempli ========================

    /// <summary>L'historique lu, et les problèmes de LECTURE (date ou nombre illisible, colonne manquante).</summary>
    public sealed record HistoriqueLu(Historique Historique, List<string> Erreurs);

    public static HistoriqueLu Lire(Stream fichier)
    {
        var h = Historique.Vide();
        var erreurs = new List<string>();
        XLWorkbook classeur;
        try { classeur = new XLWorkbook(fichier); }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new(h, ["Fichier illisible : ce n'est pas un classeur Excel (.xlsx) valide."]);
        }

        using (classeur)
        {
            if (!M.Feuilles.Any(f => classeur.TryGetWorksheet(f.Nom, out _)))
                return new(h, ["Aucune feuille PROJET, MISSIONS, PAIEMENTS ou CONTRATS : utilisez le modèle."]);

            foreach (var feuille in M.Feuilles)
            {
                if (!classeur.TryGetWorksheet(feuille.Nom, out var ws)) continue;

                // Titre → numéro de colonne (le « * » des obligatoires est ignoré)
                var position = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var c in ws.Row(1).CellsUsed())
                    position.TryAdd(c.GetString().Replace("*", "").Trim(), c.Address.ColumnNumber);
                var manquantes = feuille.Colonnes.Where(c => c.Obligatoire && !position.ContainsKey(c.Titre)).Select(c => c.Titre).ToList();
                if (manquantes.Count > 0)
                {
                    erreurs.Add($"{feuille.Nom} : colonne(s) manquante(s) en ligne 1 : {string.Join(", ", manquantes)}.");
                    continue;
                }

                foreach (var rangee in ws.RowsUsed().Skip(1))
                {
                    var ligne = new LecteurLigne(rangee, position, $"{feuille.Nom}, ligne {rangee.RowNumber()}");
                    if (ligne.EstVide) continue;
                    switch (feuille.Nom)
                    {
                        case M.FeuilleProjets:
                            var (budget, budgetTexte) = ligne.MontantOuTexte(M.Budget);
                            var (execution, executionTexte) = ligne.MontantOuTexte(M.Execution);
                            var (ineligibles, ineligiblesTexte) = ligne.MontantOuTexte(M.Ineligibles);
                            h.Projets.Add(new StatProjet
                            {
                                Designation = ligne.Texte(M.Projet) ?? "", Sigle = ligne.Texte(M.Sigle), Bailleur = ligne.Texte(M.Bailleur),
                                DateDebut = ligne.Date(M.DateDebut), DateFin = ligne.Date(M.DateFin),
                                Budget = budget, BudgetTexte = budgetTexte, Execution = execution, ExecutionTexte = executionTexte,
                                Ineligibles = ineligibles, IneligiblesTexte = ineligiblesTexte, Monnaie = ligne.Monnaie() ?? Monnaie.USD,
                            });
                            break;
                        case M.FeuilleMissions:
                            h.Missions.Add(new StatMission
                            {
                                Projet = ligne.Texte(M.Projet) ?? "", Structure = ligne.Texte(M.Structure) ?? "",
                                TypeStructure = ligne.Texte(M.TypeStructure), ZoneSante = ligne.Texte(M.ZoneSante),
                                DateDebut = ligne.DateObligatoire(M.DateDebut), DateFin = ligne.DateObligatoire(M.DateFin),
                                DossiersDeclares = ligne.Entier(M.DossiersDeclares), DossiersValides = ligne.Entier(M.DossiersValides),
                            });
                            break;
                        case M.FeuillePaiements:
                            var projetP = ligne.Texte(M.Projet) ?? "";
                            h.Paiements.Add(new StatPaiement
                            {
                                Projet = projetP, Structure = ligne.Texte(M.Structure) ?? "", Mois = ligne.Mois(M.Periode),
                                MontantDeclare = ligne.Montant(M.MontantDeclare), MontantValide = ligne.Montant(M.MontantValide),
                                Monnaie = ligne.Monnaie() ?? MonnaieDuProjet(h, projetP),
                            });
                            break;
                        case M.FeuilleContrats:
                            var projetC = ligne.Texte(M.Projet) ?? "";
                            h.Contrats.Add(new StatContrat
                            {
                                Projet = projetC, Structure = ligne.Texte(M.Structure) ?? "", Valeur = ligne.Montant(M.Valeur),
                                Monnaie = ligne.Monnaie() ?? MonnaieDuProjet(h, projetC),
                                DateDebut = ligne.DateObligatoire(M.DateDebut), DateFin = ligne.DateObligatoire(M.DateFin),
                            });
                            break;
                    }
                    erreurs.AddRange(ligne.Erreurs);
                }
            }
        }
        return new(h, erreurs);
    }

    /// <summary>Monnaie vide : celle du projet dans la feuille PROJET (lue avant), sinon USD.</summary>
    private static Monnaie MonnaieDuProjet(Historique h, string projet) =>
        h.Projets.FirstOrDefault(p => ReglesStatistiques.Cle(p.Designation) == ReglesStatistiques.Cle(projet))?.Monnaie ?? Monnaie.USD;

    /// <summary>Lit les cellules d'une ligne et note chaque valeur illisible, sans s'arrêter à la première.</summary>
    private sealed class LecteurLigne(IXLRow rangee, Dictionary<string, int> position, string ou)
    {
        public List<string> Erreurs { get; } = [];

        public bool EstVide => position.Values.All(c => rangee.Cell(c).IsEmpty());

        private IXLCell? Cellule(string titre) => position.TryGetValue(titre, out var c) ? rangee.Cell(c) : null;

        public string? Texte(string titre) =>
            Cellule(titre) is { } c && c.GetString().Trim() is { Length: > 0 } t ? t : null;

        public DateOnly? Date(string titre)
        {
            var c = Cellule(titre);
            if (c is null || c.IsEmpty()) return null;
            if (c.DataType == XLDataType.DateTime) return DateOnly.FromDateTime(c.GetDateTime());
            if (DateOnly.TryParseExact(c.GetString().Trim(), ["dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd"], Fr, DateTimeStyles.None, out var d)) return d;
            Erreurs.Add($"{ou} : « {titre} » n'est pas une date (jj/mm/aaaa).");
            return null;
        }

        public DateOnly DateObligatoire(string titre)
        {
            var d = Date(titre);
            if (d is null && (Cellule(titre)?.IsEmpty() ?? true)) Erreurs.Add($"{ou} : « {titre} » est obligatoire.");
            return d ?? DateOnly.MinValue;
        }

        /// <summary>Un mois : une date (on garde son mois), « 01/2023 » ou « 2023-01 ».</summary>
        public DateOnly Mois(string titre)
        {
            var c = Cellule(titre);
            if (c is null || c.IsEmpty()) { Erreurs.Add($"{ou} : « {titre} » est obligatoire."); return DateOnly.MinValue; }
            if (c.DataType == XLDataType.DateTime) { var d = c.GetDateTime(); return new DateOnly(d.Year, d.Month, 1); }
            var texte = c.GetString().Trim();
            if (DateOnly.TryParseExact("01/" + texte, ["dd/MM/yyyy", "dd/M/yyyy"], Fr, DateTimeStyles.None, out var m)
                || DateOnly.TryParseExact(texte + "-01", "yyyy-MM-dd", Fr, DateTimeStyles.None, out m)
                || DateOnly.TryParseExact(texte, "dd/MM/yyyy", Fr, DateTimeStyles.None, out m))
                return new DateOnly(m.Year, m.Month, 1);
            Erreurs.Add($"{ou} : « {titre} » n'est pas un mois (mm/aaaa).");
            return DateOnly.MinValue;
        }

        private decimal? Nombre(IXLCell c)
        {
            if (c.DataType == XLDataType.Number) return (decimal)c.GetDouble();
            var texte = c.GetString().Replace(" ", "").Replace(" ", "").Replace(" ", "").Replace(',', '.');
            return decimal.TryParse(texte, NumberStyles.Number, CultureInfo.InvariantCulture, out var n) ? n : null;
        }

        public decimal Montant(string titre)
        {
            var c = Cellule(titre);
            if (c is null || c.IsEmpty()) { Erreurs.Add($"{ou} : « {titre} » est obligatoire."); return 0; }
            if (Nombre(c) is { } n) return n;
            Erreurs.Add($"{ou} : « {titre} » n'est pas un nombre.");
            return 0;
        }

        public int Entier(string titre)
        {
            var n = Montant(titre);
            if (n != decimal.Truncate(n)) Erreurs.Add($"{ou} : « {titre} » doit être un nombre entier.");
            return (int)decimal.Truncate(n);
        }

        /// <summary>Un nombre, ou le texte saisi à sa place (« en cours »).</summary>
        public (decimal? Montant, string? Texte) MontantOuTexte(string titre)
        {
            var c = Cellule(titre);
            if (c is null || c.IsEmpty()) return (null, null);
            return Nombre(c) is { } n ? (n, null) : (null, c.GetString().Trim());
        }

        public Monnaie? Monnaie()
        {
            var texte = Texte(M.Monnaie)?.ToUpperInvariant();
            if (texte is null) return null;
            texte = texte switch { "FC" => "CDF", "$" => "USD", "€" or "EUR" => "EURO", _ => texte };
            if (Enum.TryParse<Monnaie>(texte, out var m) && Enum.IsDefined(m)) return m;
            Erreurs.Add($"{ou} : monnaie « {texte} » inconnue (CDF, USD ou EURO).");
            return null;
        }
    }
}
