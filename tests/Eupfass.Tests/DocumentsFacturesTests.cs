using ClosedXML.Excel;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Poste.Modules.Prestations;

namespace Eupfass.Tests;

/// <summary>Calculs des PDF (sans mise en page), montants en lettres, PDF et export Excel.</summary>
public class DocumentsFacturesTests
{
    private static Dossier D(string service, decimal tp, EtatDossier etat, int jours = 1, string? motif = null, bool urgence = false) => new()
    {
        NumDossier = Guid.NewGuid().ToString("N")[..6], Service = service, Tp = tp, Etat = etat, Motif = motif, Urgence = urgence,
        DateEntree = new DateTime(2026, 9, 1), DateSortie = new DateTime(2026, 9, 1).AddDays(jours),
    };

    private static Facture UneFacture(EtatFacture etat) => new()
    {
        NumFacture = "F202609-ABC123", Periode = "2026-09", Etat = etat, NomVerificateur = "Awa", Mdh = "Dr K",
        Dossiers =
        [
            D("Consultation", 5000m, EtatDossier.Valide, urgence: true),
            D("Consultation", 5000m, EtatDossier.Ecarte, motif: "Doublon"),
            D("Consultation", 5000m, EtatDossier.Ecarte, motif: "doublon"),
            D("Hospitalisation", 40000m, EtatDossier.Ajourne, jours: 30), // 2 épisodes
        ],
    };

    [Fact]
    public void Le_pv_compte_les_episodes_et_regroupe_les_motifs_de_rejet()
    {
        var pv = SyntheseFactures.CalculerPv(UneFacture(EtatFacture.Verifiee).Dossiers);

        var consultation = pv.Single(l => l.Service == "Consultation");
        Assert.Equal((3, 1, 2), (consultation.Declares, consultation.Valides, consultation.Ecart));
        Assert.Equal("Doublon", consultation.RaisonsRejet); // sans doublon, majuscules ignorées
        Assert.Equal(2, pv.Single(l => l.Service == "Hospitalisation").Valides);
    }

    [Fact]
    public void La_facture_multiplie_la_quantite_validee_par_le_tp()
    {
        var lignes = SyntheseFactures.CalculerFacture(UneFacture(EtatFacture.Validee).Dossiers);

        Assert.Equal(85000m, lignes.Sum(l => l.Montant)); // 1 × 5 000 + 2 × 40 000
    }

    [Theory]
    [InlineData(0, "zéro")]
    [InlineData(71, "soixante et onze")]
    [InlineData(80, "quatre-vingts")]
    [InlineData(200, "deux cents")]
    [InlineData(1250, "mille deux cent cinquante")]
    [InlineData(2000000, "deux millions")]
    public void Les_montants_s_ecrivent_en_lettres(long nombre, string attendu) =>
        Assert.Equal(attendu, NombreEnLettres.Convertir(nombre));

    [Fact]
    public void La_facture_pdf_attend_la_validation()
    {
        Assert.NotNull(SyntheseFactures.RaisonRefus(DocumentFacture.ProcesVerbal, EtatFacture.Ouverte));
        Assert.Null(SyntheseFactures.RaisonRefus(DocumentFacture.ProcesVerbal, EtatFacture.Verifiee));
        Assert.NotNull(SyntheseFactures.RaisonRefus(DocumentFacture.Facture, EtatFacture.Verifiee));
        Assert.Null(SyntheseFactures.RaisonRefus(DocumentFacture.Facture, EtatFacture.Payee));
    }

    [Fact]
    public void Les_cinq_pdf_se_fabriquent()
    {
        var facture = UneFacture(EtatFacture.Validee);
        var donnees = new DonneesPdfFacture(facture, "HGR Kisanga", "ZS Centre", "Projet A", "C-01",
            ReglesFactures.CalculerMontants(facture, 10m));

        foreach (var type in Enum.GetValues<DocumentFacture>())
        {
            var pdf = PdfFactures.Generer(type, donnees);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4)); // un vrai fichier PDF commence ainsi
        }
    }

    [Fact]
    public void L_export_excel_a_une_ligne_par_facture_et_par_dossier()
    {
        var facture = UneFacture(EtatFacture.Validee);
        var contenu = ExportFacturesExcel.Exporter([facture], new Dictionary<Guid, string> { [facture.IdStructure] = "HGR" },
            new Dictionary<Guid, MontantsFacture> { [facture.Id] = ReglesFactures.CalculerMontants(facture, 10m) });

        using var classeur = new XLWorkbook(new MemoryStream(contenu));
        Assert.Equal(2, classeur.Worksheet("Factures").RowsUsed().Count());   // titres + 1 facture
        Assert.Equal(5, classeur.Worksheet("Dossiers").RowsUsed().Count());   // titres + 4 dossiers
        Assert.Equal(85000d, classeur.Worksheet("Factures").Cell(2, 14).GetDouble()); // total validé
    }
}
