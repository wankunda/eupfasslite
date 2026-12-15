using ClosedXML.Excel;
using Eupfass.Domaine.Prestations.Factures;

namespace Eupfass.Poste.Modules.Prestations;

/// <summary>
/// Export Excel des factures, pour les tableaux de bord : une feuille « Factures » (une ligne par facture,
/// avec ses montants) et une feuille « Dossiers » (une ligne par dossier, avec la décision du vérificateur).
/// </summary>
public static class ExportFacturesExcel
{
    /// <param name="noms">Nom de chaque structure, par identifiant.</param>
    /// <param name="montants">Montants de chaque facture, par identifiant (calculés par le service).</param>
    public static byte[] Exporter(IReadOnlyList<Facture> factures, IReadOnlyDictionary<Guid, string> noms,
        IReadOnlyDictionary<Guid, MontantsFacture> montants)
    {
        using var classeur = new XLWorkbook();

        var feuille = classeur.AddWorksheet("Factures");
        Titres(feuille, ["N° facture", "Structure", "Période", "État", "Vérificateur", "Déclarée le", "Vérifiée le", "Validée le",
            "Dossiers", "À examiner", "Validés", "Ajournés", "Écartés", "Total validé (TP)", "Fonds d'équité", "Avance",
            "Solde à payer", "Payé", "Payée le", "Référence du paiement"]);
        var ligne = 2;
        foreach (var f in factures)
        {
            var m = montants[f.Id];
            int Nombre(EtatDossier etat) => f.Dossiers.Count(d => d.Etat == etat);
            Ecrire(feuille, ligne++, f.NumFacture, noms.GetValueOrDefault(f.IdStructure), f.Periode, ReglesFactures.Libelle(f.Etat),
                f.NomVerificateur ?? "Pas encore affectée", f.DateDeclaration, f.DateVerification, f.DateValidation,
                f.Dossiers.Count, Nombre(EtatDossier.Declare), Nombre(EtatDossier.Valide), Nombre(EtatDossier.Ajourne), Nombre(EtatDossier.Ecarte),
                m.TotalValide, m.FondsEquite, m.AvancePayee, m.Solde,
                f.Etat == EtatFacture.Payee ? f.MontantPaye : null, f.DatePaiement?.ToDateTime(TimeOnly.MinValue), f.ReferencePaiement);
        }
        Finir(feuille);

        var dossiers = classeur.AddWorksheet("Dossiers");
        Titres(dossiers, ["N° facture", "Structure", "Période", "N° du dossier", "Date d'admission", "Date de sortie", "Épisodes",
            "Service", "TP", "TP compté", "TM contractuel", "TM payé", "Référé", "Urgence", "Incapable de payer", "Provenance",
            "Médecin certificateur", "État du dossier", "Motif"]);
        ligne = 2;
        foreach (var f in factures)
            foreach (var d in f.Dossiers.OrderBy(d => d.NumDossier))
                Ecrire(dossiers, ligne++, f.NumFacture, noms.GetValueOrDefault(f.IdStructure), f.Periode, d.NumDossier, d.DateEntree, d.DateSortie,
                    ReglesFactures.NombreEpisodes(d.DateEntree, d.DateSortie), d.Service, d.Tp, ReglesFactures.TpCompte(d),
                    d.TmContractuel, d.TmPaye, OuiNon(d.Reference), OuiNon(d.Urgence), OuiNon(d.Indigence), d.Provenance,
                    d.MedecinCertificateur, ReglesFactures.Libelle(d.Etat), d.Motif);
        Finir(dossiers);

        using var memoire = new MemoryStream();
        classeur.SaveAs(memoire);
        return memoire.ToArray();
    }

    private static string OuiNon(bool valeur) => valeur ? "Oui" : "Non";

    private static void Titres(IXLWorksheet feuille, string[] titres)
    {
        for (var i = 0; i < titres.Length; i++) feuille.Cell(1, i + 1).Value = titres[i];
        var entete = feuille.Range(1, 1, 1, titres.Length);
        entete.Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(XLColor.FromHtml("#1D4ED8"));
    }

    /// <summary>Écrit une ligne ; chaque valeur garde son type (date, nombre, texte) pour qu'Excel sache trier et additionner.</summary>
    private static void Ecrire(IXLWorksheet feuille, int ligne, params object?[] valeurs)
    {
        for (var i = 0; i < valeurs.Length; i++)
        {
            var cellule = feuille.Cell(ligne, i + 1);
            cellule.Value = XLCellValue.FromObject(valeurs[i]);
            if (valeurs[i] is DateTime) cellule.Style.DateFormat.Format = "dd/mm/yyyy";
            else if (valeurs[i] is decimal) cellule.Style.NumberFormat.Format = "#,##0.00";
        }
    }

    private static void Finir(IXLWorksheet feuille)
    {
        feuille.SheetView.FreezeRows(1);
        feuille.RangeUsed()?.SetAutoFilter();
        feuille.Columns().AdjustToContents();
    }
}
