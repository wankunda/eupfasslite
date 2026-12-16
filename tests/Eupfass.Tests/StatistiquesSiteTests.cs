using ClosedXML.Excel;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Site;
using Eupfass.Poste.Modules.Administration;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Modules.Site;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

/// <summary>Chiffres du site public : historique importé + calcul depuis Lite (l'historique l'emporte).</summary>
public class StatistiquesSiteTests
{
    private static readonly DateTime Maintenant = new(2026, 12, 16, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Sept = new(2026, 9, 1);

    private static Historique HistoriqueExemple() => new(
        [new StatProjet { Designation = "Projet Santé UE", Bailleur = "UE", Budget = 1000m, Execution = 800m, Ineligibles = 8m, Monnaie = Monnaie.USD }],
        [new StatMission { Projet = "projet  santé ue", Structure = "HGR Kansele", DateDebut = Sept, DateFin = new(2026, 9, 30), DossiersDeclares = 50, DossiersValides = 45 }],
        [new StatPaiement { Projet = "Projet Santé UE", Structure = "HGR Kansele", Mois = Sept, Monnaie = Monnaie.CDF, MontantDeclare = 500m, MontantValide = 450m }],
        [new StatContrat { Projet = "Projet Santé UE", Structure = "HGR Kansele", Valeur = 9000m, Monnaie = Monnaie.USD, DateDebut = new(2026, 1, 1), DateFin = new(2026, 12, 31) }]);

    [Fact]
    public void La_fusion_garde_l_historique_quand_le_calcul_occupe_la_meme_case()
    {
        var calcul = new DonneesVitrine(
            [new ProjetVitrine("PROJET SANTÉ UE", null, null, null, null, null, null, null, null, null, null, Monnaie.CDF),
             new ProjetVitrine("Projet Lite", null, null, null, null, null, null, null, null, null, null, Monnaie.CDF)],
            [new MissionVitrine("Projet Santé UE", "hgr kansele", null, null, Sept, new(2026, 9, 30), 99, 1), // même case : ignorée
             new MissionVitrine("Projet Lite", "CS Tshilenge", null, "Tshilenge", new(2026, 10, 1), new(2026, 10, 31), 10, 8)],
            [], [], null, Maintenant);

        var d = ReglesStatistiques.Fusionner(HistoriqueExemple(), calcul, Maintenant);

        Assert.Equal(2, d.Projets.Count);
        Assert.Equal(1000m, d.Projets.Single(p => p.Designation == "Projet Santé UE").Budget); // les chiffres de l'historique restent
        Assert.Equal(2, d.Missions.Count);
        Assert.Equal(45, d.Missions.Single(m => m.Structure == "HGR Kansele").DossiersValides);
        // Le nom du projet est harmonisé avec la liste des projets
        Assert.All(d.Missions.Where(m => m.Structure == "HGR Kansele"), m => Assert.Equal("Projet Santé UE", m.Projet));

        var filtre = new FiltreVitrine(ReglesStatistiques.Code("Projet Santé UE"));
        Assert.Equal("projet-sante-ue", filtre.Projet);
        var dossiers = Assert.Single(ReglesStatistiques.DossiersParProjet(d, filtre));
        Assert.Equal(90m, dossiers.TauxValidation);
        var ue = d.Projets.Single(p => p.Code == "projet-sante-ue");
        Assert.Equal(80m, ue.TauxExecution);
        Assert.Equal(1m, ue.TauxIneligibilite);
        Assert.Equal(2, ReglesStatistiques.Structures(d, new FiltreVitrine()).Count);
        Assert.Single(ReglesStatistiques.Structures(d, new FiltreVitrine(), "tshil"));
    }

    [Fact]
    public void Le_controle_refuse_projet_inconnu_doublon_et_trop_de_valides()
    {
        var h = HistoriqueExemple();
        Assert.Empty(ReglesHistorique.Controler(h, []));

        h.Missions.Add(new StatMission { Projet = "Projet Lite", Structure = "CS A", DateDebut = Sept, DateFin = Sept, DossiersDeclares = 5, DossiersValides = 6 });
        h.Missions.Add(new StatMission { Projet = "Inconnu", Structure = "CS B", DateDebut = Sept, DateFin = Sept, DossiersDeclares = 1, DossiersValides = 1 });
        h.Contrats.Add(new StatContrat { Projet = "Projet Santé UE", Structure = "hgr  kansele", Valeur = 1, DateDebut = new(2026, 1, 1), DateFin = new(2026, 1, 2) });

        var erreurs = ReglesHistorique.Controler(h, ["Projet Lite"]); // « Projet Lite » existe dans Lite : accepté
        Assert.Equal(3, erreurs.Count);
        Assert.Contains(erreurs, e => e.Contains("plus de dossiers validés"));
        Assert.Contains(erreurs, e => e.Contains("« Inconnu » inconnu"));
        Assert.Contains(erreurs, e => e.StartsWith("CONTRATS") && e.Contains("2 fois"));
    }

    [Fact]
    public void Le_calcul_compte_les_factures_validees_et_payees_de_Lite()
    {
        var projet = new Projet { Nom = "Projet Lite" };
        var zone = new ZoneSante { Nom = "Tshilenge" };
        var hgr = new Structure { Nom = "HGR Tshilenge", IdProjet = projet.Id, IdZoneSante = zone.Id };
        var cs = new Structure { Nom = "CS sans projet" };
        Facture Facture(Structure s, string periode, EtatFacture etat, params EtatDossier[] dossiers)
        {
            var f = new Facture { IdStructure = s.Id, Periode = periode, Etat = etat };
            f.Dossiers.AddRange(dossiers.Select(e => new Dossier { IdFacture = f.Id, Tp = 10m, DateEntree = new(2026, 9, 2), DateSortie = new(2026, 9, 3), Etat = e }));
            return f;
        }
        var payee = Facture(hgr, "2026-09", EtatFacture.Payee, EtatDossier.Valide, EtatDossier.Ajourne, EtatDossier.Ecarte);
        payee.TotalValideFige = 20m;
        var factures = new[]
        {
            payee,
            Facture(hgr, "2026-10", EtatFacture.Validee, EtatDossier.Valide),
            Facture(hgr, "2026-11", EtatFacture.Ouverte, EtatDossier.Valide), // pas encore vérifiée : ignorée
            Facture(cs, "2026-09", EtatFacture.Validee, EtatDossier.Ecarte),
        };
        var contrats = new[] { new Contrat { IdStructure = hgr.Id, ValeurContrat = 5000m, DateDebut = new(2026, 1, 1), DateFin = new(2026, 12, 31) } };

        var d = CalculVitrine.Calculer([projet], [zone], [hgr, cs], factures, contrats, Monnaie.CDF, Maintenant);

        Assert.Equal(3, d.Missions.Count);
        var sept = d.Missions.Single(m => m.Structure == "HGR Tshilenge" && m.DateDebut == Sept);
        Assert.Equal((3, 2, "Projet Lite", "Tshilenge"), (sept.DossiersDeclares, sept.DossiersValides, sept.Projet, sept.ZoneSante));
        var paiement = Assert.Single(d.Paiements); // seule la facture payée
        Assert.Equal((30m, 20m, Monnaie.CDF), (paiement.MontantDeclare, paiement.MontantValide, paiement.Monnaie));
        Assert.Equal("Projet Lite", Assert.Single(d.Contrats).Projet);
        Assert.Contains(d.Missions, m => m.Projet == CalculVitrine.HorsProjet);
        Assert.Contains(d.Projets, p => p.Designation == CalculVitrine.HorsProjet);
    }

    [Fact]
    public void Le_modele_Excel_se_relit_et_signale_les_cellules_illisibles()
    {
        using var modele = new XLWorkbook(new MemoryStream(FichierHistoriqueExcel.FabriquerModele()));
        var projets = modele.Worksheet(ModeleHistorique.FeuilleProjets);
        projets.Cell(2, 1).Value = "Projet Santé UE";
        projets.Cell(2, 6).Value = 1000;
        projets.Cell(2, 7).Value = "en cours";
        projets.Cell(2, 9).Value = "CDF";
        var paiements = modele.Worksheet(ModeleHistorique.FeuillePaiements);
        paiements.Cell(2, 1).Value = "Projet Santé UE";
        paiements.Cell(2, 2).Value = "HGR Kansele";
        paiements.Cell(2, 3).Value = "09/2026";
        paiements.Cell(2, 4).Value = "1 500,50";
        paiements.Cell(2, 5).Value = 1200;
        var missions = modele.Worksheet(ModeleHistorique.FeuilleMissions);
        missions.Cell(2, 1).Value = "Projet Santé UE";
        missions.Cell(2, 2).Value = "pas une date";
        using var flux = new MemoryStream();
        modele.SaveAs(flux);
        flux.Position = 0;

        var lu = FichierHistoriqueExcel.Lire(flux);

        var p = Assert.Single(lu.Historique.Projets);
        Assert.Equal((1000m, (decimal?)null, "en cours", Monnaie.CDF), (p.Budget!.Value, p.Execution, p.ExecutionTexte, p.Monnaie));
        var paiement = Assert.Single(lu.Historique.Paiements);
        Assert.Equal((Sept, 1500.50m, Monnaie.CDF), (paiement.Mois, paiement.MontantDeclare, paiement.Monnaie)); // monnaie du projet
        Assert.Contains(lu.Erreurs, e => e.StartsWith("MISSIONS, ligne 2") && e.Contains("n'est pas une date"));
        Assert.Contains(lu.Erreurs, e => e.Contains("« Structure »") || e.Contains("« Date fin » est obligatoire"));
    }

    [Fact]
    public async Task L_import_remplace_l_historique_et_le_site_le_voit_tout_de_suite()
    {
        using var serveur = SynchroTests.CreerServeur();
        using var scope = serveur.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EupfassDbContext>();
        var historique = scope.ServiceProvider.GetRequiredService<ServiceHistorique>();
        var vitrine = scope.ServiceProvider.GetRequiredService<ServiceVitrine>();
        db.Projets.Add(new Projet { Nom = "Projet Lite" });
        await db.SaveChangesAsync();

        Assert.Single((await vitrine.DonneesAsync()).Projets); // seulement le projet de Lite (et le résultat est mis en cache)

        var idCompte = Guid.NewGuid();
        Assert.Null(await historique.ImporterAsync(new DemandeImportHistorique("histo.xlsx", HistoriqueExemple()), idCompte, "Admin"));
        Assert.Null(await historique.ImporterAsync(new DemandeImportHistorique("histo.xlsx", HistoriqueExemple()), idCompte, "Admin"));

        var apercu = await historique.ApercuAsync();
        Assert.Equal((1, 1, 1, 1, "Admin"), (apercu.Projets, apercu.Missions, apercu.Paiements, apercu.Contrats, apercu.ParQui)); // remplacé, pas doublé
        var d = await vitrine.DonneesAsync(); // le cache a été vidé par l'import
        Assert.Equal(2, d.Projets.Count);
        Assert.NotNull(d.DateImport);

        var mauvais = HistoriqueExemple();
        mauvais.Missions[0].DossiersValides = 999;
        var erreurs = await historique.ImporterAsync(new DemandeImportHistorique("faux.xlsx", mauvais), idCompte, "Admin");
        Assert.NotNull(erreurs);
        Assert.Equal(45, db.StatMissions.Single().DossiersValides); // rien n'a changé
    }
}
