using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Performances;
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

/// <summary>Contrats au forfait (échéancier, mensualités, avenants) et contrats de performance.</summary>
public class ForfaitPerformanceTests
{
    private static readonly DateOnly Aujourdhui = new(2026, 12, 15);

    private static Contrat Forfait(decimal valeur = 120_000m) => new()
    {
        Numero = "F-01", ValeurContrat = valeur, DateDebut = new(2026, 1, 1), DateFin = new(2026, 12, 31), TypeContrat = TypeContrat.Forfaitaire,
    };

    private static Avenant AvenantEnregistre(Contrat c, int numero, decimal valeurAvant, decimal? nouvelleValeur, DateOnly moisApplication) => new()
    {
        IdContrat = c.Id, Numero = numero, DateEffet = moisApplication, MoisApplication = moisApplication,
        ValeurAvant = valeurAvant, NouvelleValeur = nouvelleValeur, FinAvant = c.DateFin,
    };

    private static SaisieAvenant SaisieValeur(Contrat c, decimal valeur, DateOnly effet) =>
        new(Guid.NewGuid(), c.Id, Aujourdhui, effet, valeur, null, "Révision", null, [], []);

    // ---------------- Échéancier ----------------

    [Fact]
    public void L_echeancier_etale_la_valeur_sur_les_mois_et_le_dernier_absorbe_l_arrondi()
    {
        Assert.Equal([33.33m, 33.33m, 33.34m], ReglesEcheancier.Repartir(100m, 3));

        var echeances = ReglesEcheancier.Calculer(Forfait(), []);
        Assert.Equal(12, echeances.Count);
        Assert.All(echeances, e => Assert.Equal(10_000m, e.Montant));
        Assert.Equal("2026-01", echeances[0].Periode);
    }

    [Fact]
    public void Un_avenant_etale_le_reste_sans_toucher_au_passe()
    {
        var c = Forfait();
        // Avenant appliqué en juillet : 6 mois à 10 000 déjà prévus, il reste 180 000 − 60 000 = 120 000 sur 6 mois
        var a = AvenantEnregistre(c, 1, 120_000m, 180_000m, new(2026, 7, 1));
        c.ValeurContrat = 180_000m;

        var echeances = ReglesEcheancier.Calculer(c, [a]);

        Assert.All(echeances.Take(6), e => Assert.Equal(10_000m, e.Montant));
        Assert.All(echeances.Skip(6), e => Assert.Equal((20_000m, (int?)1), (e.Montant, e.NumeroAvenant)));
        Assert.Equal(180_000m, echeances.Sum(e => e.Montant));
    }

    [Fact]
    public void Le_mois_d_application_saute_les_mois_deja_payes()
    {
        var mois = ReglesEcheancier.MoisApplication(new(2026, 3, 10), [new(2026, 3, 1), new(2026, 4, 1)], new(2026, 12, 1));
        Assert.Equal(new DateOnly(2026, 5, 1), mois);
    }

    [Fact]
    public void L_apercu_refuse_une_valeur_deja_toute_prevue()
    {
        var c = Forfait();
        // En décembre, 11 mois à 10 000 sont déjà prévus : 100 000 ne laisse rien à étaler
        var apercu = ReglesEcheancier.Apercu(SaisieValeur(c, 100_000m, new(2026, 12, 1)), c, [], [], Aujourdhui);
        Assert.NotNull(apercu.Erreur);

        var bon = ReglesEcheancier.Apercu(SaisieValeur(c, 150_000m, new(2026, 12, 1)), c, [], [], Aujourdhui);
        Assert.Null(bon.Erreur);
        Assert.Equal((10_000m, 40_000m, new DateOnly(2026, 12, 1)), (bon.MensuelAvant, bon.MensuelApres, bon.MoisApplication));
    }

    [Fact]
    public void Un_contrat_au_forfait_n_a_pas_de_tarifs_dans_ses_avenants()
    {
        var c = Forfait();
        var s = new SaisieAvenant(Guid.NewGuid(), c.Id, Aujourdhui, new(2026, 12, 1), null, null, "Tarifs", null,
            [new ModificationTarif("Consultation", false, 1m, 1m)], [Guid.NewGuid()]);
        Assert.NotNull(ReglesContrats.RaisonRefusAvenant(s, c, 0, [], Aujourdhui));
    }

    // ---------------- Mensualités ----------------

    [Fact]
    public void Les_mensualites_d_un_forfait_suivent_les_paiements()
    {
        var c = Forfait();
        var paiements = new List<PaiementMensualite>
        {
            new() { IdContrat = c.Id, Periode = "2026-01", Montant = 10_000m },
            new() { IdContrat = c.Id, Periode = "2026-02", Montant = 4_000m },
        };

        var lignes = ReglesEcheancier.Mensualites(c, [], paiements, [], Aujourdhui);

        Assert.Equal(EtatMensualite.Payee, lignes[0].Etat);
        Assert.Equal((EtatMensualite.Partielle, 6_000m), (lignes[1].Etat, lignes[1].ResteAPayer));
        Assert.Equal(EtatMensualite.Impayee, lignes[2].Etat);
        var suivi = ReglesContrats.CalculerMensualise(c, lignes);
        Assert.Equal((14_000m, 120_000m), (suivi.Paye, suivi.Valide)); // tout est échu en décembre
    }

    [Fact]
    public void Un_paiement_ne_depasse_pas_le_reste_de_la_mensualite()
    {
        var c = Forfait();
        var lignes = ReglesEcheancier.Mensualites(c, [], [], [], Aujourdhui);
        SaisiePaiementMensualite Paiement(decimal montant, string periode = "2026-03") => new(Guid.NewGuid(), c.Id, periode, montant, Aujourdhui, "OP-1");

        Assert.Null(ReglesEcheancier.RaisonRefusPaiement(Paiement(10_000m), c, lignes, Aujourdhui));
        Assert.NotNull(ReglesEcheancier.RaisonRefusPaiement(Paiement(10_000.01m), c, lignes, Aujourdhui));
        Assert.NotNull(ReglesEcheancier.RaisonRefusPaiement(Paiement(100m, "2027-01"), c, lignes, Aujourdhui));
        var achat = Forfait();
        achat.TypeContrat = TypeContrat.AchatPrestation;
        Assert.NotNull(ReglesEcheancier.RaisonRefusPaiement(Paiement(100m), achat, lignes, Aujourdhui));
    }

    [Fact]
    public void L_import_de_factures_refuse_un_contrat_au_forfait()
    {
        var c = Forfait();
        var d = new DonneesImporterFacture(Guid.NewGuid(), Guid.NewGuid(), c.Id, "2026-11", null, DateTime.Now,
            [new LigneImport(Guid.NewGuid(), 1, "D-1", new DateTime(2026, 11, 2), new DateTime(2026, 11, 3), false, false, false, null, "Consultation", 0, null)]);
        c.IdStructure = d.IdStructure;
        var preparee = ReglesImportFactures.Preparer(d, c, [], DateTime.Now);
        Assert.Contains(preparee.Erreurs, e => e.Contains("mensualités"));
    }

    // ---------------- Performance ----------------

    private static (Contrat, Indicateur, Indicateur, List<PalierPerformance>) ContratPerformance()
    {
        var projet = Guid.NewGuid();
        var c = new Contrat
        {
            Numero = "P-01", IdStructure = Guid.NewGuid(), ValeurContrat = 120_000m, DateDebut = new(2026, 1, 1), DateFin = new(2026, 12, 31),
            TypeContrat = TypeContrat.Performance, PeriodeEvaluation = 3,
        };
        var consultations = new Indicateur { IdProjet = projet, Code = "CPN", Libelle = "Consultations", Cible = 100m };
        var vaccins = new Indicateur { IdProjet = projet, Code = "VAC", Libelle = "Vaccinés", Cible = 50m, ModeSaisie = ModeSaisieIndicateur.Cumul };
        List<PalierPerformance> paliers = [new() { IdProjet = projet, DepuisPourcent = 50, PourcentagePaye = 60 }, new() { IdProjet = projet, DepuisPourcent = 80, PourcentagePaye = 100 }];
        return (c, consultations, vaccins, paliers);
    }

    private static ValeurIndicateur Valeur(Contrat c, Indicateur i, string periode, decimal v, NatureValeur n = NatureValeur.Declaree) =>
        new() { IdStructure = c.IdStructure, IdIndicateur = i.Id, Periode = periode, Valeur = v, Nature = n };

    [Fact]
    public void Le_realise_somme_les_mois_ou_soustrait_les_cumuls()
    {
        Assert.Equal(30m, ReglesPerformance.Realise(ModeSaisieIndicateur.Mensuel, [("2026-01", 10m), ("2026-02", 20m), ("2026-04", 99m)], "2026-01", "2026-03"));
        Assert.Equal(25m, ReglesPerformance.Realise(ModeSaisieIndicateur.Cumul, [("2026-03", 15m), ("2026-05", 40m)], "2026-04", "2026-06"));
        Assert.Null(ReglesPerformance.Realise(ModeSaisieIndicateur.Mensuel, [], "2026-01", "2026-03"));
    }

    [Fact]
    public void Les_paliers_donnent_le_pourcentage_du_plus_haut_atteint_et_doivent_monter()
    {
        var (_, _, _, paliers) = ContratPerformance();
        Assert.Equal((0m, 60m, 100m), (ReglesPerformance.PourcentagePaye(paliers, 49.99m), ReglesPerformance.PourcentagePaye(paliers, 70m), ReglesPerformance.PourcentagePaye(paliers, 80m)));
        Assert.Null(ReglesPerformance.ControlerPaliers(paliers));
        paliers[1].PourcentagePaye = 50;
        Assert.NotNull(ReglesPerformance.ControlerPaliers(paliers));
    }

    [Fact]
    public void L_evaluation_prefere_le_constate_et_calcule_le_montant_du()
    {
        var (c, cpn, vac, paliers) = ContratPerformance();
        var valeurs = new List<ValeurIndicateur>
        {
            Valeur(c, cpn, "2026-01", 50m), Valeur(c, cpn, "2026-02", 50m),
            Valeur(c, cpn, "2026-01", 30m, NatureValeur.Constatee), // le constaté l'emporte : 30 / 100 = 30 %
            Valeur(c, vac, "2026-03", 50m),                         // cumul : 50 / 50 = 100 %
        };
        var echeances = ReglesEcheancier.Calculer(c, []);

        var evaluations = ReglesPerformance.Evaluer(c, echeances, [cpn, vac], paliers, valeurs, [], Aujourdhui);

        Assert.Equal(4, evaluations.Count); // 4 trimestres
        var t1 = evaluations[0];
        Assert.Equal(("2026-01", "2026-03", EtatEvaluation.AConfirmer), (t1.PeriodeDebut, t1.PeriodeFin, t1.Etat));
        Assert.Equal(NatureValeur.Constatee, t1.Lignes[0].Source);
        Assert.Equal((65m, 60m, 30_000m, 18_000m), (t1.Score, t1.PourcentagePaye, t1.MontantEcheances, t1.MontantDu));
        Assert.Equal(EtatEvaluation.EnCours, evaluations[3].Etat); // octobre-décembre : pas fini le 15/12
    }

    [Fact]
    public void Une_periode_confirmee_rend_ses_mois_payables_au_pourcentage_du_palier()
    {
        var (c, cpn, vac, paliers) = ContratPerformance();
        var echeances = ReglesEcheancier.Calculer(c, []);
        var evaluations = ReglesPerformance.Evaluer(c, echeances, [cpn, vac], paliers, [Valeur(c, cpn, "2026-01", 100m), Valeur(c, vac, "2026-02", 25m)], [], Aujourdhui);
        var confirmation = new ConfirmationPerformance(c.Id, "2026-01", "RAS");

        Assert.Null(ReglesPerformance.RaisonRefusConfirmation(confirmation, c, evaluations, paliers));
        Assert.NotNull(ReglesPerformance.RaisonRefusConfirmation(confirmation with { PeriodeDebut = "2026-10" }, c, evaluations, paliers)); // en cours
        var figee = ReglesPerformance.Confirmer(confirmation, evaluations[0], Guid.NewGuid(), Aujourdhui);
        Assert.Equal((75m, 60m, 18_000m), (figee.Score, figee.PourcentagePaye, figee.MontantDu));

        var lignes = ReglesEcheancier.Mensualites(c, [], [], [figee], Aujourdhui);
        Assert.Equal([6_000m, 6_000m, 6_000m], lignes.Take(3).Select(l => l.Du!.Value));
        Assert.Equal(EtatMensualite.AEvaluer, lignes[3].Etat);
        Assert.NotNull(ReglesEcheancier.RaisonRefusPaiement(new(Guid.NewGuid(), c.Id, "2026-04", 1m, Aujourdhui, null), c, lignes, Aujourdhui));

        // Après confirmation, les valeurs de la période ne changent plus
        var structure = new Structure { Id = c.IdStructure, Nom = "CS", IdProjet = cpn.IdProjet };
        var saisie = new SaisieValeursIndicateurs(c.IdStructure, "2026-02", NatureValeur.Constatee, [new(cpn.Id, 10m)]);
        Assert.NotNull(ReglesPerformance.RaisonRefusSaisie(saisie, structure, [cpn, vac], [figee], Aujourdhui));
        Assert.Null(ReglesPerformance.RaisonRefusSaisie(saisie with { Periode = "2026-04" }, structure, [cpn, vac], [figee], Aujourdhui));
    }

    [Fact]
    public void L_identifiant_d_une_valeur_est_le_meme_sur_tous_les_postes()
    {
        var (s, i) = (Guid.NewGuid(), Guid.NewGuid());
        Assert.Equal(ReglesPerformance.IdValeur(s, i, "2026-01", NatureValeur.Declaree), ReglesPerformance.IdValeur(s, i, "2026-01", NatureValeur.Declaree));
        Assert.NotEqual(ReglesPerformance.IdValeur(s, i, "2026-01", NatureValeur.Declaree), ReglesPerformance.IdValeur(s, i, "2026-01", NatureValeur.Constatee));
    }

    // ---------------- De bout en bout ----------------

    [Fact]
    public async Task Valeurs_confirmation_et_paiement_saisis_hors_ligne_arrivent_sur_le_serveur()
    {
        using var serveur = SynchroTests.CreerServeur();
        var dbServeur = serveur.GetRequiredService<EupfassDbContext>();
        // Contrat de performance mensuel qui a commencé il y a 3 mois : le premier mois est fini, donc à confirmer
        var debut = new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-3);
        var projet = new Projet { Nom = "FASS" };
        var structure = new Structure { Nom = "CS Matete", IdProjet = projet.Id };
        var contrat = new Contrat
        {
            Numero = "P-01", IdStructure = structure.Id, ValeurContrat = 120_000m, DateDebut = debut, DateFin = debut.AddYears(1).AddDays(-1),
            TypeContrat = TypeContrat.Performance, PeriodeEvaluation = 1,
        };
        var indicateur = new Indicateur { IdProjet = projet.Id, Code = "CPN", Libelle = "Consultations", Cible = 100m };
        dbServeur.AddRange(projet, structure, contrat, indicateur,
            new PalierPerformance { IdProjet = projet.Id, DepuisPourcent = 0, PourcentagePaye = 50 },
            new PalierPerformance { IdProjet = projet.Id, DepuisPourcent = 90, PourcentagePaye = 100 });
        await dbServeur.SaveChangesAsync();

        using var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        using var poste = SynchroTests.CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        var moteur = poste.GetRequiredService<MoteurSynchro>();
        await moteur.SynchroniserAsync();
        poste.GetRequiredService<SessionPoste>().Ouvrir(new UtilisateurConnecte(Guid.NewGuid(), "Chef", new HashSet<string>
        {
            CatalogueDroits.Verification.Acceder, CatalogueDroits.Validation.SaisirPrestationsCS, CatalogueDroits.Verification.SaisirPrestationsVerifiees, CatalogueDroits.Verification.ConfirmerPerformance,
            CatalogueDroits.Paiement.MarquerPaiementPaye,
        }));
        var performance = poste.GetRequiredService<ServicePerformancePoste>();
        var contrats = poste.GetRequiredService<ServiceContratsPoste>();
        var mois1 = ReglesEcheancier.Periode(debut);

        Assert.Null(await performance.SaisirValeursAsync(new(structure.Id, mois1, NatureValeur.Constatee, [new(indicateur.Id, 95m)])));
        Assert.Null(await performance.ConfirmerAsync(new(contrat.Id, mois1, null)));
        Assert.Null(await contrats.PayerMensualiteAsync(new(Guid.Empty, contrat.Id, mois1, 10_000m, contrats.Aujourdhui, "OP-7")));

        var bilan = await moteur.SynchroniserAsync();

        Assert.Equal(3, bilan.Envoyees);
        Assert.Equal(0, await poste.GetRequiredService<BaseLocale>().OperationsEnAttente.CountAsync());
        dbServeur.ChangeTracker.Clear();
        Assert.Equal(95m, (await dbServeur.ValeursIndicateurs.SingleAsync()).Valeur);
        var evaluation = await dbServeur.EvaluationsPerformance.SingleAsync();
        Assert.Equal((95m, 100m, 10_000m), (evaluation.Score, evaluation.PourcentagePaye, evaluation.MontantDu));
        Assert.Equal(10_000m, (await dbServeur.PaiementsMensualites.SingleAsync()).Montant);

        // Un deuxième paiement du même mois est refusé : la mensualité est soldée
        Assert.NotNull(await contrats.PayerMensualiteAsync(new(Guid.Empty, contrat.Id, mois1, 1m, contrats.Aujourdhui, null)));
    }

    [Fact]
    public async Task Un_avenant_de_forfait_garde_son_mois_d_application_sur_le_serveur()
    {
        using var serveur = SynchroTests.CreerServeur();
        var dbServeur = serveur.GetRequiredService<EupfassDbContext>();
        var debut = new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-2);
        var contrat = new Contrat
        {
            Numero = "F-01", IdStructure = Guid.NewGuid(), ValeurContrat = 120_000m, DateDebut = debut, DateFin = debut.AddYears(1).AddDays(-1),
            TypeContrat = TypeContrat.Forfaitaire,
        };
        dbServeur.Add(contrat);
        await dbServeur.SaveChangesAsync();

        using var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        using var poste = SynchroTests.CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        var moteur = poste.GetRequiredService<MoteurSynchro>();
        await moteur.SynchroniserAsync();
        poste.GetRequiredService<SessionPoste>().Ouvrir(new UtilisateurConnecte(Guid.NewGuid(), "Chef",
            new HashSet<string> { CatalogueDroits.Verification.Acceder, CatalogueDroits.Contrats.AjouterAvenant, CatalogueDroits.Paiement.MarquerPaiementPaye }));
        var contrats = poste.GetRequiredService<ServiceContratsPoste>();

        // Le premier mois est payé : un avenant qui prend effet ce mois-là s'applique au mois suivant
        Assert.Null(await contrats.PayerMensualiteAsync(new(Guid.Empty, contrat.Id, ReglesEcheancier.Periode(debut), 10_000m, contrats.Aujourdhui, null)));
        var saisie = new SaisieAvenant(Guid.NewGuid(), contrat.Id, contrats.Aujourdhui, debut, 150_000m, null, "Hausse", null, [], []);
        Assert.Equal(debut.AddMonths(1), (await contrats.ApercuAvenantAsync(saisie))!.MoisApplication);
        Assert.Null(await contrats.EnregistrerAvenantAsync(saisie));

        await moteur.SynchroniserAsync();

        dbServeur.ChangeTracker.Clear();
        var avenant = await dbServeur.Avenants.SingleAsync();
        Assert.Equal(debut.AddMonths(1), avenant.MoisApplication);
        Assert.Equal(150_000m, (await dbServeur.Contrats.SingleAsync()).ValeurContrat);
        var suivi = (await contrats.SuiviAsync(contrat.Id))!;
        Assert.Equal(150_000m, suivi.Mensualites!.Sum(l => l.Echeance.Montant));
    }
}
