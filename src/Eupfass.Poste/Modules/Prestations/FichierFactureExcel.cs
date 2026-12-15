using System.Globalization;
using ClosedXML.Excel;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Factures;

namespace Eupfass.Poste.Modules.Prestations;

/// <summary>
/// Le fichier Excel d'une facture (modèle repris de la Suite) : 3 feuilles.
/// <list type="bullet">
/// <item>« Accueil » : HGR, zone, projet, contrat, mois ; la structure remplit le MDH et la date d'envoi ;</item>
/// <item>« Liste des patients » : une ligne par dossier (13 colonnes), à partir de la ligne 4 ;</item>
/// <item>« Paramètre » : identifiants techniques et tableau des tarifs (liste déroulante des services).</item>
/// </list>
/// Le poste FABRIQUE le modèle (il a toutes les données) et LIT le fichier rempli : les deux utilisent les
/// constantes ci-dessous, ce qui garantit qu'ils parlent du même fichier.
/// </summary>
public static class FichierFactureExcel
{
    public const string Version = "lite-2026-12";

    public const string FeuilleAccueil = "Accueil";
    public const string FeuillePatients = "Liste des patients";
    public const string FeuilleParametre = "Paramètre";

    // Accueil : libellé en colonne A, valeur en colonne B
    public const string CelluleHgr = "B4", CelluleZone = "B5", CelluleProjet = "B6", CelluleContrat = "B7", CellulePeriode = "B8";
    public const string CelluleMdh = "B10", CelluleDateEnvoi = "B11";

    // Paramètre
    public const string CelluleIdStructure = "B3", CelluleIdContrat = "B4", CellulePeriodeInterne = "B5", CelluleVersion = "B6";
    public const int LigneTitresTarifs = 8;
    public const string NomServices = "Services", NomTarifs = "Tarifs";

    // Liste des patients
    public const int LigneTitres = 3, PremiereLigne = 4, LignesPreparees = 1000;
    public const int ColNumero = 1, ColEntree = 2, ColSortie = 3, ColNumDossier = 4, ColReference = 5, ColUrgence = 6,
        ColIndigence = 7, ColProvenance = 8, ColService = 9, ColTmPaye = 10, ColTp = 11, ColTm = 12, ColMedecin = 13;

    public static readonly IReadOnlyList<string> Titres =
    [
        "N°", "Date d'admission", "Date de sortie", "N° du dossier", "Référé (Oui/Non)", "Urgence (Oui/Non)",
        "Incapable de payer (Oui/Non)", "Provenance (AS de la ZS ou HZ)", "Service utilisé / Prestation",
        "Ticket modérateur payé", "Montant subvention (TP)", "TM contractuel", "Nom du médecin certificateur",
    ];

    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    // ======================== Fabriquer le modèle vierge ========================

    /// <summary>Ce que le modèle doit afficher (noms) et cacher (identifiants).</summary>
    public sealed record EnteteModele(Guid IdStructure, string Structure, string? Zone, string? Projet,
        Guid IdContrat, string NumContrat, string Periode);

    /// <returns>Le classeur .xlsx, en octets.</returns>
    public static byte[] FabriquerModele(EnteteModele e, IReadOnlyList<Tarif> tarifs)
    {
        using var classeur = new XLWorkbook();

        var accueil = classeur.AddWorksheet(FeuilleAccueil);
        accueil.Cell("A1").Value = "Déclaration mensuelle des prestations";
        accueil.Cell("A1").Style.Font.SetBold().Font.SetFontSize(14);
        void Ligne(string cellule, string libelle, string? valeur)
        {
            accueil.Cell(cellule).CellLeft().Value = libelle;
            accueil.Cell(cellule).Value = valeur ?? "";
        }
        Ligne(CelluleHgr, "HGR", e.Structure);
        Ligne(CelluleZone, "Zone de santé", e.Zone);
        Ligne(CelluleProjet, "Projet", e.Projet);
        Ligne(CelluleContrat, "Contrat", e.NumContrat);
        Ligne(CellulePeriode, "Mois déclaré", DateTime.ParseExact(e.Periode, "yyyy-MM", CultureInfo.InvariantCulture).ToString("MM/yyyy"));
        Ligne(CelluleMdh, "Médecin directeur (à remplir)", null);
        Ligne(CelluleDateEnvoi, "Date d'envoi (à remplir)", null);
        accueil.Range(CelluleMdh + ":" + CelluleDateEnvoi).Style.Fill.SetBackgroundColor(XLColor.LightYellow);
        accueil.Columns(1, 2).AdjustToContents();

        var parametre = classeur.AddWorksheet(FeuilleParametre);
        parametre.Cell(CelluleIdStructure).Value = e.IdStructure.ToString();
        parametre.Cell(CelluleIdContrat).Value = e.IdContrat.ToString();
        parametre.Cell(CellulePeriodeInterne).Value = e.Periode;
        parametre.Cell(CelluleVersion).Value = Version;
        parametre.Cell(LigneTitresTarifs, 1).Value = "Service";
        parametre.Cell(LigneTitresTarifs, 2).Value = "TP";
        parametre.Cell(LigneTitresTarifs, 3).Value = "TM";
        for (var i = 0; i < tarifs.Count; i++)
        {
            parametre.Cell(LigneTitresTarifs + 1 + i, 1).Value = tarifs[i].Service;
            parametre.Cell(LigneTitresTarifs + 1 + i, 2).Value = tarifs[i].Tp;
            parametre.Cell(LigneTitresTarifs + 1 + i, 3).Value = tarifs[i].TmContractuel;
        }
        var derniere = LigneTitresTarifs + Math.Max(1, tarifs.Count);
        // Plages nommées : la liste déroulante et les formules s'y réfèrent par leur nom
        classeur.DefinedNames.Add(NomServices, parametre.Range(LigneTitresTarifs + 1, 1, derniere, 1));
        classeur.DefinedNames.Add(NomTarifs, parametre.Range(LigneTitresTarifs + 1, 1, derniere, 3));
        parametre.Visibility = XLWorksheetVisibility.Hidden;

        var patients = classeur.AddWorksheet(FeuillePatients);
        patients.Cell("A1").Value = $"{e.Structure} · {e.NumContrat} · {e.Periode}";
        patients.Cell("A1").Style.Font.SetBold();
        for (var c = 0; c < Titres.Count; c++) patients.Cell(LigneTitres, c + 1).Value = Titres[c];
        patients.Row(LigneTitres).Style.Font.SetBold().Alignment.SetWrapText();

        var fin = PremiereLigne + LignesPreparees - 1;
        var ouiNon = patients.Range(PremiereLigne, ColReference, fin, ColIndigence).CreateDataValidation();
        ouiNon.List("\"Oui,Non\"");
        patients.Range(PremiereLigne, ColService, fin, ColService).CreateDataValidation().List("=" + NomServices);
        patients.Range(PremiereLigne, ColEntree, fin, ColSortie).Style.DateFormat.Format = "dd/MM/yyyy";
        for (var l = PremiereLigne; l <= fin; l++)
        {
            // TP et TM se remplissent seuls d'après le service choisi (l'import les recalcule de toute façon)
            patients.Cell(l, ColTp).FormulaA1 = $"IF(I{l}=\"\",\"\",IFERROR(VLOOKUP(I{l},{NomTarifs},2,FALSE),\"?\"))";
            patients.Cell(l, ColTm).FormulaA1 = $"IF(I{l}=\"\",\"\",IFERROR(VLOOKUP(I{l},{NomTarifs},3,FALSE),\"?\"))";
        }
        patients.Columns(1, Titres.Count).Width = 16;
        patients.Column(ColService).Width = 32;
        patients.SetTabActive();

        using var memoire = new MemoryStream();
        classeur.SaveAs(memoire);
        return memoire.ToArray();
    }

    // ======================== Lire un fichier rempli ========================

    /// <summary>Ce qu'on a lu : l'en-tête (pas encore vérifié), les lignes converties, les erreurs bloquantes.</summary>
    public sealed record FactureLue(Guid? IdStructure, Guid? IdContrat, string Structure, string? NumContrat, string? Periode,
        string? Mdh, DateTime? DateEnvoi, List<LigneImport> Lignes, List<string> Erreurs);

    public static FactureLue Lire(Stream fichier)
    {
        XLWorkbook classeur;
        try { classeur = new XLWorkbook(fichier); }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new(null, null, "", null, null, null, null, [], ["Fichier illisible : ce n'est pas un classeur Excel (.xlsx) valide."]);
        }

        using (classeur)
        {
            var manquantes = new[] { FeuilleAccueil, FeuillePatients, FeuilleParametre }.Where(n => !classeur.TryGetWorksheet(n, out _)).ToList();
            if (manquantes.Count > 0)
                return new(null, null, "", null, null, null, null, [],
                    [$"Feuille(s) introuvable(s) : {string.Join(", ", manquantes)}. Utilisez le modèle généré par l'application."]);

            var accueil = classeur.Worksheet(FeuilleAccueil);
            var parametre = classeur.Worksheet(FeuilleParametre);
            var patients = classeur.Worksheet(FeuillePatients);

            // Le mois : celui de la feuille Paramètre, sinon celui de l'Accueil (« MM/aaaa »)
            var periode = Mois(Texte(parametre.Cell(CellulePeriodeInterne)), "yyyy-MM") ?? Mois(Texte(accueil.Cell(CellulePeriode)), "MM/yyyy");
            var erreurs = new List<string>();
            if (periode is null) erreurs.Add($"Mois déclaré illisible (feuille {FeuilleAccueil}, cellule {CellulePeriode}).");

            var lignes = new List<LigneImport>();
            var derniere = patients.LastRowUsed()?.RowNumber() ?? 0;
            for (var l = PremiereLigne; l <= derniere; l++)
            {
                var cellules = Enumerable.Range(ColEntree, ColMedecin - 1).Where(c => c is not (ColTp or ColTm));
                if (cellules.All(c => patients.Cell(l, c).IsEmpty())) break; // première ligne vide = fin de la liste

                string Col(int c) => Texte(patients.Cell(l, c));
                lignes.Add(new LigneImport(Guid.CreateVersion7(), l, Col(ColNumDossier),
                    Date(patients.Cell(l, ColEntree)), Date(patients.Cell(l, ColSortie)),
                    OuiNon(Col(ColReference)), OuiNon(Col(ColUrgence)), OuiNon(Col(ColIndigence)),
                    NullSiVide(Col(ColProvenance)), Col(ColService), Nombre(patients.Cell(l, ColTmPaye)), NullSiVide(Col(ColMedecin))));
            }

            return new(
                Guid.TryParse(Texte(parametre.Cell(CelluleIdStructure)), out var idS) ? idS : null,
                Guid.TryParse(Texte(parametre.Cell(CelluleIdContrat)), out var idC) ? idC : null,
                Texte(accueil.Cell(CelluleHgr)), NullSiVide(Texte(accueil.Cell(CelluleContrat))), periode,
                NullSiVide(Texte(accueil.Cell(CelluleMdh))), Date(accueil.Cell(CelluleDateEnvoi)), lignes, erreurs);
        }
    }

    /// <summary>Vide = Non (comme la Suite) ; Oui/Non/O/N ; autre chose = null (illisible).</summary>
    public static bool? OuiNon(string texte) => texte.Trim().ToLowerInvariant() switch
    {
        "" or "non" or "n" => false,
        "oui" or "o" => true,
        _ => null,
    };

    private static string Texte(IXLCell c) => c.GetFormattedString().Trim();
    private static string? NullSiVide(string t) => t.Length == 0 ? null : t;

    private static string? Mois(string texte, string format) =>
        DateTime.TryParseExact(texte, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.ToString("yyyy-MM") : null;

    private static DateTime? Date(IXLCell c)
    {
        if (c.IsEmpty()) return null;
        if (c.DataType == XLDataType.DateTime) return c.GetDateTime().Date;
        return DateTime.TryParseExact(c.GetString().Trim(), ["dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd"], Fr, DateTimeStyles.None, out var d) ? d : null;
    }

    private static decimal? Nombre(IXLCell c)
    {
        if (c.IsEmpty()) return 0; // ticket non saisi = rien payé par le patient
        if (c.DataType == XLDataType.Number) return (decimal)c.GetDouble();
        return decimal.TryParse(c.GetString().Replace(" ", "").Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var n) ? n : null;
    }
}
