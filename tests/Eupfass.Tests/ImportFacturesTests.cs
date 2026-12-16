using ClosedXML.Excel;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Modules.Prestations;
using Eupfass.Poste.Session;
using Eupfass.Poste.Synchro;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Synchro;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

/// <summary>Tarifs, modèle Excel et import des factures.</summary>
public class ImportFacturesTests
{
    private static readonly Guid IdStructure = Guid.NewGuid();
    private static readonly Contrat LeContrat = new() { Numero = "C-01", IdStructure = IdStructure };
    private static readonly Tarif Consultation = new() { IdContrat = LeContrat.Id, Service = "Consultation", Tp = 5000m, TmContractuel = 1000m };

    private static LigneImport Ligne(int numero, string dossier, DateTime sortie, string service = "consultation") =>
        new(Guid.NewGuid(), numero, dossier, sortie.AddDays(-2), sortie, false, false, false, null, service, 500m, null);

    private static DonneesImporterFacture Donnees(params LigneImport[] lignes) =>
        new(Guid.NewGuid(), IdStructure, LeContrat.Id, "2026-09", "Dr X", new DateTime(2026, 10, 2), [.. lignes]);

    // ---------------- Règles pures ----------------

    [Fact]
    public void Le_tp_vient_du_tarif_pas_du_fichier()
    {
        var preparee = ReglesImportFactures.Preparer(Donnees(Ligne(4, "D1", new DateTime(2026, 9, 10))), LeContrat, [Consultation], DateTime.UtcNow);

        Assert.True(preparee.EstValide);
        var dossier = Assert.Single(preparee.Facture!.Dossiers);
        Assert.Equal(5000m, dossier.Tp);
        Assert.Equal("Consultation", dossier.Service); // le nom officiel du tarif
    }

    [Fact]
    public void Une_seule_ligne_en_erreur_bloque_toute_la_facture()
    {
        var preparee = ReglesImportFactures.Preparer(Donnees(
            Ligne(4, "D1", new DateTime(2026, 9, 10)),
            Ligne(5, "D1", new DateTime(2026, 9, 11)),                 // numéro en double
            Ligne(6, "D3", new DateTime(2026, 10, 1)),                 // hors du mois
            Ligne(7, "D4", new DateTime(2026, 9, 12), "Chirurgie")),   // service sans tarif
            LeContrat, [Consultation], DateTime.UtcNow);

        Assert.False(preparee.EstValide);
        Assert.Equal([5, 6, 7], preparee.Rejets.Select(r => r.NumeroLigne));
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData("2026-09-15", null, true)]   // commence pendant le mois : valable
    [InlineData("2026-10-01", null, false)]  // commence après
    [InlineData(null, "2026-08-31", false)]  // fini avant
    public void Un_tarif_compte_s_il_couvre_un_jour_du_mois(string? debut, string? fin, bool valable)
    {
        var tarif = new Tarif
        {
            DateDebut = debut is null ? null : DateOnly.Parse(debut),
            DateFin = fin is null ? null : DateOnly.Parse(fin),
        };
        Assert.Equal(valable, ReglesTarifs.ValablePour(tarif, "2026-09"));
    }

    // ---------------- Du modèle Excel au serveur ----------------

    [Fact]
    public async Task Un_fichier_rempli_a_partir_du_modele_arrive_sur_le_serveur_avec_les_tarifs_du_serveur()
    {
        // Préparer : le socle sur le serveur, puis un poste synchronisé et un data manager connecté
        using var serveur = SynchroTests.CreerServeur();
        var dbServeur = serveur.GetRequiredService<EupfassDbContext>();
        var structure = new Structure { Nom = "HGR Kisanga" };
        var contrat = new Contrat { Numero = "C-77", IdStructure = structure.Id, DateDebut = new(2026, 1, 1), DateFin = new(2026, 12, 31) };
        dbServeur.AddRange(structure, contrat,
            new Tarif { IdContrat = contrat.Id, Service = "Consultation", Tp = 5000m, TmContractuel = 1000m },
            new Tarif { IdContrat = contrat.Id, Service = "Hospitalisation", Tp = 40000m, TmContractuel = 5000m });
        await dbServeur.SaveChangesAsync();

        using var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        using var poste = SynchroTests.CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        var moteur = poste.GetRequiredService<MoteurSynchro>();
        await moteur.SynchroniserAsync();
        poste.GetRequiredService<SessionPoste>().Ouvrir(new UtilisateurConnecte(Guid.NewGuid(), "Data manager",
            new HashSet<string> { CatalogueDroits.Validation.ImporterFactures }));
        var import = poste.GetRequiredService<ImportFacturesPoste>();

        // Agir : fabriquer le modèle, le « remplir » comme le ferait l'hôpital, puis l'importer
        var (_, modele, refus) = await import.FabriquerModeleAsync(contrat.Id, "2026-09");
        Assert.Null(refus);
        using var rempli = Remplir(modele!,
            [new DateTime(2026, 9, 1), new DateTime(2026, 9, 3), "D-001", "Non", "Oui", "", "AS Centre", "Hospitalisation", 2000],
            [new DateTime(2026, 9, 5), new DateTime(2026, 9, 5), "D-002", "", "", "Non", "HZ", "Consultation", 0]);
        var rapport = await import.LireAsync(rempli);
        Assert.True(rapport.Enregistrable, string.Join(" ", rapport.Erreurs.Concat(rapport.Rejets.Select(r => r.Raison))));
        Assert.Equal(45000m, rapport.TotalTp);
        Assert.Null(await import.EnregistrerAsync(rapport.Donnees!));

        // ... un second import du même mois est refusé
        rempli.Position = 0;
        Assert.False((await import.LireAsync(rempli)).Enregistrable);

        var bilan = await moteur.SynchroniserAsync();

        // Vérifier : la facture et ses 2 dossiers sont sur le serveur, en état Normal
        Assert.Equal(1, bilan.Envoyees);
        dbServeur.ChangeTracker.Clear();
        var facture = await dbServeur.Factures.Include(f => f.Dossiers).SingleAsync();
        Assert.Equal(EtatFacture.Normal, facture.Etat);
        Assert.Equal("2026-09", facture.Periode);
        Assert.Equal(2, facture.Dossiers.Count);
        Assert.True(facture.Dossiers.Single(d => d.NumDossier == "D-001").Urgence);
        Assert.Equal(0, await poste.GetRequiredService<BaseLocale>().OperationsEnAttente.CountAsync());
    }

    /// <summary>Écrit des lignes de patients dans le modèle, à partir de la colonne B (dates, n°, Oui/Non...).</summary>
    private static MemoryStream Remplir(byte[] modele, params object[][] lignes)
    {
        using var classeur = new XLWorkbook(new MemoryStream(modele));
        var feuille = classeur.Worksheet(FichierFactureExcel.FeuillePatients);
        for (var i = 0; i < lignes.Length; i++)
        {
            var colonnes = new[] { FichierFactureExcel.ColEntree, FichierFactureExcel.ColSortie, FichierFactureExcel.ColNumDossier,
                FichierFactureExcel.ColReference, FichierFactureExcel.ColUrgence, FichierFactureExcel.ColIndigence,
                FichierFactureExcel.ColProvenance, FichierFactureExcel.ColService, FichierFactureExcel.ColTmPaye };
            for (var c = 0; c < colonnes.Length; c++)
                feuille.Cell(FichierFactureExcel.PremiereLigne + i, colonnes[c]).Value = XLCellValue.FromObject(lignes[i][c]);
        }
        var sortie = new MemoryStream();
        classeur.SaveAs(sortie);
        sortie.Position = 0;
        return sortie;
    }
}
