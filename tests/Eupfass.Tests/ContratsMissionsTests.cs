using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Missions;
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

/// <summary>Suivi de contrats, avenants et missions de vérification.</summary>
public class ContratsMissionsTests
{
    private static readonly DateOnly Aujourdhui = new(2026, 12, 15);

    private static Contrat UnContrat() => new() { Numero = "C-01", ValeurContrat = 100_000m, DateDebut = new(2026, 1, 1), DateFin = new(2026, 12, 31) };

    private static Facture Facture(Contrat c, string periode, EtatFacture etat, decimal tp, decimal paye = 0, decimal avance = 0) => new()
    {
        IdContrat = c.Id, Periode = periode, Etat = etat, AvancePayee = avance, MontantPaye = paye,
        TotalValideFige = etat >= EtatFacture.Validee ? tp : null,
        Dossiers = [new Dossier { Tp = tp, Etat = EtatDossier.Valide, DateEntree = new(2026, 1, 1), DateSortie = new(2026, 1, 2) }],
    };

    private static SaisieAvenant Avenant(Contrat c, decimal? valeur = null, DateOnly? fin = null, DateOnly? effet = null, params ModificationTarif[] tarifs) =>
        new(Guid.NewGuid(), c.Id, Aujourdhui, effet ?? new DateOnly(2026, 12, 1), valeur, fin, "Extension", "AV-1", [.. tarifs],
            [.. tarifs.Select(t => t.Retirer ? (Guid?)null : Guid.NewGuid())]);

    // ---------------- Suivi et alertes ----------------

    [Fact]
    public void Le_suivi_separe_declare_valide_et_paye()
    {
        var c = UnContrat();
        var suivi = ReglesContrats.Calculer(c, [
            Facture(c, "2026-09", EtatFacture.Payee, 50_000m, paye: 40_000m, avance: 10_000m),
            Facture(c, "2026-10", EtatFacture.Ouverte, 30_000m),
        ]);

        Assert.Equal((80_000m, 50_000m, 30_000m, 50_000m), (suivi.Declare, suivi.Valide, suivi.EnCours, suivi.Paye));
        Assert.Equal(80_000m, suivi.Engage);
        Assert.Equal(2, suivi.Mois.Count);
    }

    [Fact]
    public void Les_alertes_portent_sur_le_paye_et_la_fin()
    {
        var c = UnContrat();
        var suivi = ReglesContrats.Calculer(c, [Facture(c, "2026-09", EtatFacture.Payee, 85_000m, paye: 85_000m)]);

        var alertes = ReglesContrats.Alertes(suivi, Aujourdhui); // fin le 31/12 : dans 16 jours
        Assert.Contains(AlerteContrat.Seuil80, alertes);
        Assert.Contains(AlerteContrat.FinProche, alertes);
    }

    // ---------------- Avenants ----------------

    [Fact]
    public void Un_avenant_ne_ramene_pas_la_valeur_sous_l_engage()
    {
        var c = UnContrat();
        Assert.NotNull(ReglesContrats.RaisonRefusAvenant(Avenant(c, valeur: 40_000m), c, engage: 50_000m, [], Aujourdhui));
        Assert.Null(ReglesContrats.RaisonRefusAvenant(Avenant(c, valeur: 150_000m), c, engage: 50_000m, [], Aujourdhui));
    }

    [Fact]
    public void Un_avenant_qui_change_des_tarifs_prend_effet_le_1er_du_mois()
    {
        var c = UnContrat();
        var tarif = new ModificationTarif("Consultation", false, 6000m, 1000m);
        Assert.NotNull(ReglesContrats.RaisonRefusAvenant(Avenant(c, effet: new(2026, 12, 10), tarifs: tarif), c, 0, [], Aujourdhui));
        Assert.NotNull(ReglesContrats.RaisonRefusAvenant(Avenant(c), c, 0, [], Aujourdhui)); // ne change rien
    }

    [Fact]
    public void Un_avenant_ferme_l_ancien_tarif_la_veille_et_ouvre_le_nouveau()
    {
        var c = UnContrat();
        var ancien = new Tarif { IdContrat = c.Id, Service = "Consultation", Tp = 5000m };
        var saisie = Avenant(c, valeur: 120_000m, effet: new DateOnly(2026, 12, 1), tarifs: new ModificationTarif("consultation", false, 6000m, 1000m));

        var (avenant, fermes, crees) = ReglesContrats.Appliquer(saisie, c, 1, [ancien], Guid.NewGuid());

        Assert.Equal(new DateOnly(2026, 11, 30), Assert.Single(fermes).DateFin);
        Assert.Equal(6000m, Assert.Single(crees).Tp);
        Assert.Equal(120_000m, c.ValeurContrat);
        Assert.Equal(100_000m, avenant.ValeurAvant);
        // Les factures de novembre gardent l'ancien prix, celles de décembre prennent le nouveau
        Assert.Equal(5000m, ReglesTarifs.Trouver(ReglesTarifs.Valables([ancien, .. crees], c.Id, "2026-11"), "Consultation")!.Tp);
        Assert.Equal(6000m, ReglesTarifs.Trouver(ReglesTarifs.Valables([ancien, .. crees], c.Id, "2026-12"), "Consultation")!.Tp);
    }

    // ---------------- Missions ----------------

    [Fact]
    public void Refuser_une_mission_demande_un_motif_et_la_permission()
    {
        var mission = new Mission { Statut = StatutMission.Soumise };
        var chef = new Acteur(Guid.NewGuid(), p => p is CatalogueDroits.Missions.ApprouverMission or CatalogueDroits.Missions.RefuserMission);
        var agent = new Acteur(Guid.NewGuid(), p => p == CatalogueDroits.Missions.AjouterMission);

        Assert.NotNull(ReglesMissions.RaisonRefusChangement(mission, new(mission.Id, StatutMission.Refusee, null), chef));
        Assert.NotNull(ReglesMissions.RaisonRefusChangement(mission, new(mission.Id, StatutMission.Approuvee, null), agent));
        Assert.Null(ReglesMissions.RaisonRefusChangement(mission, new(mission.Id, StatutMission.Refusee, "Budget"), chef));
    }

    [Fact]
    public void Modifier_un_brouillon_retire_et_ajoute_les_verificateurs()
    {
        var (a, b, c) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var mission = new Mission();
        ReglesMissions.AppliquerSaisie(mission, Saisie(mission.Id, a, b));

        var ajoutes = ReglesMissions.AppliquerSaisie(mission, Saisie(mission.Id, b, c));

        Assert.Equal(c, Assert.Single(ajoutes).IdAgent);
        Assert.Equal([b, c], mission.Participants.Where(p => !p.EstSupprime).Select(p => p.IdAgent));
    }

    private static SaisieMission Saisie(Guid id, params Guid[] agents) =>
        new(id, "Vérification", null, new(2026, 12, 1), new(2026, 12, 5), Guid.NewGuid(), null,
            [.. agents.Select(x => new ParticipantSaisi(Guid.NewGuid(), x))]);

    // ---------------- De bout en bout : poste → serveur ----------------

    [Fact]
    public async Task Un_avenant_et_une_mission_saisis_hors_ligne_arrivent_sur_le_serveur()
    {
        using var serveur = SynchroTests.CreerServeur();
        var dbServeur = serveur.GetRequiredService<EupfassDbContext>();
        var contrat = UnContrat();
        var zone = new ZoneSante { Nom = "ZS Centre" };
        var agent = new Agent { NomComplet = "Awa" };
        dbServeur.AddRange(contrat, zone, agent, new Tarif { IdContrat = contrat.Id, Service = "Consultation", Tp = 5000m });
        await dbServeur.SaveChangesAsync();

        using var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        using var poste = SynchroTests.CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        var moteur = poste.GetRequiredService<MoteurSynchro>();
        await moteur.SynchroniserAsync();
        poste.GetRequiredService<SessionPoste>().Ouvrir(new UtilisateurConnecte(Guid.NewGuid(), "Chef",
            new HashSet<string> { CatalogueDroits.Verification.Acceder, CatalogueDroits.Contrats.AjouterAvenant, CatalogueDroits.Missions.AjouterMission, CatalogueDroits.Missions.SoumettreMission }));

        var effet = new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1);
        Assert.Null(await poste.GetRequiredService<ServiceContratsPoste>().EnregistrerAvenantAsync(
            new SaisieAvenant(Guid.NewGuid(), contrat.Id, DateOnly.FromDateTime(DateTime.Today), effet, null, effet.AddYears(1), "Prolongation", null,
                [new ModificationTarif("Consultation", false, 7000m, 1000m)], [])));
        var missions = poste.GetRequiredService<ServiceMissionsPoste>();
        var saisie = new SaisieMission(Guid.NewGuid(), "Vérification", "HGR", effet, effet.AddDays(3), zone.Id, null, [new(Guid.NewGuid(), agent.Id)]);
        Assert.Null(await missions.EnregistrerAsync(saisie));
        Assert.Null(await missions.ChangerStatutAsync(new(saisie.IdMission, StatutMission.Soumise, null)));

        var bilan = await moteur.SynchroniserAsync();

        Assert.Equal(3, bilan.Envoyees);
        dbServeur.ChangeTracker.Clear();
        Assert.Equal(effet.AddYears(1), (await dbServeur.Contrats.SingleAsync()).DateFin);
        Assert.Equal(1, (await dbServeur.Avenants.SingleAsync()).Numero);
        Assert.Equal(2, await dbServeur.Tarifs.CountAsync()); // l'ancien (fermé) et le nouveau
        var mission = await dbServeur.Missions.Include(m => m.Participants).SingleAsync();
        Assert.Equal(StatutMission.Soumise, mission.Statut);
        Assert.Single(mission.Participants);
        Assert.Equal(0, await poste.GetRequiredService<BaseLocale>().OperationsEnAttente.CountAsync());
    }
}
