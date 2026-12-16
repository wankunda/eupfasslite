using System.Text.Json;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Presence;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Modules.Presence;
using Eupfass.Poste.Session;
using Eupfass.Poste.Synchro;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Synchro;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

public class PresenceTests
{
    private static readonly DateTime Midi = new(2026, 12, 16, 12, 0, 0);

    private static Pointage P(Guid agent, TypePointage type, DateTime heure)
        => new() { IdAgent = agent, Type = type, HeurePoste = heure, Jour = DateOnly.FromDateTime(heure) };

    [Fact]
    public void Un_agent_parti_ne_peut_pas_revenir_le_meme_jour()
    {
        var agent = new Agent { NomComplet = "Kabila Jean" };
        var duJour = new List<Pointage> { P(agent.Id, TypePointage.Entree, Midi.AddHours(-4)), P(agent.Id, TypePointage.Sortie, Midi.AddHours(-1)) };
        var retour = new SaisiePointage(Guid.NewGuid(), agent.Id, TypePointage.Entree, Midi, null, null);

        Assert.Equal(EtatJourAgent.Parti, ReglesPresence.Etat(duJour));
        Assert.Contains("déjà parti", ReglesPresence.RaisonRefusPointage(retour, agent, ReglesPresence.ADejaUnDepart(duJour, Midi), Midi));
        Assert.Contains("plus actif", ReglesPresence.RaisonRefusPointage(retour, new Agent { EstActif = false }, false, Midi));
        Assert.Contains("plausible", ReglesPresence.RaisonRefusPointage(retour with { HeurePoste = Midi.AddDays(3) }, agent, false, Midi));
    }

    [Fact]
    public void Un_depart_apres_minuit_peut_compter_pour_la_veille_mais_pas_une_arrivee()
    {
        var nuit = new DateTime(2026, 12, 16, 6, 30, 0);
        var veille = new DateOnly(2026, 12, 15);
        Assert.Equal(veille, ReglesPresence.JourDuPointage(nuit, veille, TypePointage.Sortie));
        Assert.Null(ReglesPresence.JourDuPointage(nuit, veille, TypePointage.Entree));
        Assert.Equal(new DateOnly(2026, 12, 16), ReglesPresence.JourDuPointage(nuit, null, TypePointage.Entree));
    }

    [Fact]
    public void Les_pointages_sont_regroupes_en_passages_meme_pour_une_garde_de_nuit()
    {
        var a = Guid.NewGuid();
        var arrivee = new DateTime(2026, 12, 15, 18, 0, 0);
        var passages = ReglesPresence.Regrouper([
            P(a, TypePointage.Entree, arrivee),
            P(a, TypePointage.Sortie, arrivee.AddHours(13)), // le lendemain à 7 h
            P(a, TypePointage.Entree, arrivee.AddDays(1)),   // nouvelle garde, pas encore finie
        ]);

        Assert.Equal(2, passages.Count);
        Assert.True(passages[0].DepartManquant);
        Assert.True(passages[1].DepartLendemain);
        Assert.Equal(TimeSpan.FromHours(13), passages[1].Duree);
    }

    [Fact]
    public void Corrections_de_la_RH_motif_obligatoire_et_trace()
    {
        var a = Guid.NewGuid();
        var arrivee = P(a, TypePointage.Entree, Midi.AddHours(-4));
        var depart = P(a, TypePointage.Sortie, Midi.AddHours(-3));

        Assert.Contains("motif", ReglesPresence.RaisonRefusCorrection(new CorrectionDepart(depart.Id, null, null, " "), depart, arrivee.HeurePoste, Midi));
        Assert.Contains("Seul un départ", ReglesPresence.RaisonRefusCorrection(new CorrectionDepart(arrivee.Id, null, null, "erreur"), arrivee, null, Midi));
        var avantArrivee = new CorrectionDepart(depart.Id, Midi.AddHours(-5), Guid.NewGuid(), "erreur d'heure");
        Assert.Contains("avant l'arrivée", ReglesPresence.RaisonRefusCorrection(avantArrivee, depart, arrivee.HeurePoste, Midi));

        var correction = new CorrectionDepart(depart.Id, Midi.AddHours(-1), Guid.NewGuid(), "erreur d'heure");
        Assert.Null(ReglesPresence.RaisonRefusCorrection(correction, depart, arrivee.HeurePoste, Midi));
        var nouveau = ReglesPresence.Appliquer(correction, depart, Guid.NewGuid(), "Mme RH");
        Assert.True(depart.EstSupprime);
        Assert.Contains("Corrigé par la RH (Mme RH)", depart.Observation);
        Assert.Equal(Midi.AddHours(-1), nouveau!.HeurePoste);

        // Journée d'aujourd'hui : pas encore finie, l'accueil notera le départ
        var duJour = new List<Pointage> { arrivee };
        var ajout = new AjoutDepartOublie(Guid.NewGuid(), a, arrivee.Jour, Midi, "oubli");
        Assert.Contains("pas finie", ReglesPresence.RaisonRefusAjout(ajout, new Agent(), duJour, Midi));
        Assert.Null(ReglesPresence.RaisonRefusAjout(ajout, new Agent(), duJour, Midi.AddDays(1)));
        Assert.Contains("pas finie", ReglesPresence.RaisonRefusSuppression(new SuppressionIncomplet(a, arrivee.Jour, "venu par erreur"), duJour, Midi));
    }

    [Fact]
    public async Task Pointages_et_correction_de_bout_en_bout_avec_la_synchro()
    {
        using var serveur = SynchroTests.CreerServeur();
        var dbServeur = serveur.GetRequiredService<EupfassDbContext>();
        var gardien = new Agent { NomComplet = "Mbuyi Gardien", Fonction = "Gardien" };
        var agent = new Agent { NomComplet = "Ilunga Paul", Fonction = "Comptable" };
        // Hier : Ilunga est arrivé mais personne n'a noté son départ (journée incomplète)
        var hier = DateTime.Today.AddDays(-1).AddHours(8);
        var oubli = new Pointage { IdAgent = agent.Id, Type = TypePointage.Entree, HeurePoste = hier, Jour = DateOnly.FromDateTime(hier) };
        dbServeur.AddRange(gardien, agent, oubli);
        await dbServeur.SaveChangesAsync();

        using var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        using var poste = SynchroTests.CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        var idCompte = Guid.NewGuid();
        poste.GetRequiredService<SessionPoste>().Ouvrir(new UtilisateurConnecte(idCompte, "Accueil et RH", new HashSet<string>
        {
            CatalogueDroits.Presence.Acceder, CatalogueDroits.Presence.Pointer, CatalogueDroits.Presence.CorrigerPointages,
        }));
        var moteur = poste.GetRequiredService<MoteurSynchro>();
        await moteur.SynchroniserAsync();
        var presence = poste.GetRequiredService<ServicePresencePoste>();

        // L'accueil pointe le gardien (registre tenu par l'accueil : le gardien est un agent comme les autres)
        Assert.Null(await presence.PointerAsync(gardien.Id, TypePointage.Entree));
        Assert.Null(await presence.PointerAsync(agent.Id, TypePointage.Entree));
        Assert.Null(await presence.PointerAsync(agent.Id, TypePointage.Sortie));
        Assert.Contains("déjà parti", await presence.PointerAsync(agent.Id, TypePointage.Entree));

        var lignes = await presence.PresencesDuJourAsync(presence.Aujourdhui);
        Assert.Equal(EtatJourAgent.Present, lignes.Single(l => l.Agent.Id == gardien.Id).Etat);
        Assert.Equal(EtatJourAgent.Parti, lignes.Single(l => l.Agent.Id == agent.Id).Etat);

        // La RH complète la journée d'hier
        var incompletes = await presence.JourneesIncompletesAsync();
        Assert.Single(incompletes);
        Assert.Null(await presence.AjouterDepartOublieAsync(agent.Id, incompletes[0].Jour, new TimeOnly(16, 0), "Départ non noté par l'accueil"));
        Assert.Empty(await presence.JourneesIncompletesAsync());

        var bilan = await moteur.SynchroniserAsync();
        Assert.Equal(4, bilan.Envoyees);
        Assert.Equal(0, bilan.Refusees);
        var serveurPointages = await dbServeur.Pointages.AsNoTracking().ToListAsync();
        Assert.Equal(5, serveurPointages.Count);
        Assert.All(serveurPointages.Where(p => p.Id != oubli.Id), p => Assert.NotNull(p.RecuLe));
        Assert.All(serveurPointages.Where(p => p.Id != oubli.Id), p => Assert.NotEqual(Guid.Empty, p.IdSaisiPar)); // le compte vu par le serveur (badge)

        // La RH annule le départ d'aujourd'hui (l'accueil s'est trompé d'agent) : Ilunga redevient présent
        var depart = serveurPointages.Single(p => p.Type == TypePointage.Sortie && p.Jour == presence.Aujourdhui);
        Assert.Null(await presence.CorrigerDepartAsync(depart.Id, null, "Erreur d'agent"));
        Assert.Equal(EtatJourAgent.Present, (await presence.PresencesDuJourAsync(presence.Aujourdhui)).Single(l => l.Agent.Id == agent.Id).Etat);
        bilan = await moteur.SynchroniserAsync();
        Assert.Equal(1, bilan.Envoyees);
        Assert.True((await dbServeur.Pointages.AsNoTracking().SingleAsync(p => p.Id == depart.Id)).EstSupprime);
    }

    [Fact]
    public async Task Le_serveur_refuse_une_arrivee_apres_un_depart_venu_d_un_autre_poste()
    {
        using var serveur = SynchroTests.CreerServeur();
        var db = serveur.GetRequiredService<EupfassDbContext>();
        var agent = new Agent { NomComplet = "Tshala Marie" };
        var maintenant = DateTime.UtcNow.AddHours(1); // heure de Kinshasa
        db.AddRange(agent, new Pointage { IdAgent = agent.Id, Type = TypePointage.Sortie, HeurePoste = maintenant.AddHours(-1), Jour = DateOnly.FromDateTime(maintenant.AddHours(-1)) });
        await db.SaveChangesAsync();

        var saisie = new SaisiePointage(Guid.NewGuid(), agent.Id, TypePointage.Entree, maintenant, null, null);
        var operation = new OperationSynchro(Guid.NewGuid(), Modules.Presence, OperationsPresence.Pointer, saisie.IdPointage,
            JsonSerializer.Serialize(saisie), DateTime.UtcNow);
        var reponse = await serveur.GetRequiredService<ServiceSynchro>().EnvoyerAsync(new DemandeEnvoi([operation]), new Acteur(Guid.NewGuid(), _ => true));

        // Seulement si le départ est bien le même jour (le test peut tourner juste après minuit)
        if (DateOnly.FromDateTime(maintenant.AddHours(-1)) == DateOnly.FromDateTime(maintenant))
        {
            Assert.False(reponse.Resultats[0].Acceptee);
            Assert.Contains("déjà parti", reponse.Resultats[0].Message);
        }
    }

    // ======================================================================== partie 2 : absences, sorties, visites

    [Fact]
    public void Regles_des_absences_comme_dans_la_Suite()
    {
        var agent = new Agent { NomComplet = "Kalala Rose" };
        var jour = new DateOnly(2026, 12, 16);
        var conge = new SaisieAbsence(Guid.NewGuid(), agent.Id, TypeAbsence.Conge, jour, jour.AddDays(4), "Congé de fin d'année");
        var existante = ReglesRegistre.Creer(conge, Guid.NewGuid(), "RH", Midi);

        Assert.Equal(StatutAbsence.Approuvee, existante.Statut); // saisie par la RH = approuvée d'office
        Assert.Equal(5, existante.NombreJours);
        Assert.Contains("déjà une absence", ReglesRegistre.RaisonRefusSaisie(conge with { IdAbsence = Guid.NewGuid() }, agent, [existante]));
        Assert.Contains("qu'une journée", ReglesRegistre.RaisonRefusSaisie(conge with { IdAbsence = Guid.NewGuid(), Type = TypeAbsence.NonJustifiee, DateDebut = jour.AddDays(10), DateFin = jour.AddDays(11) }, agent, []));
        Assert.Contains("avant la date de début", ReglesRegistre.RaisonRefusSaisie(conge with { DateFin = jour.AddDays(-1) }, agent, []));

        // Absence non justifiée (clôture) : en attente ; celui qui l'a notée ne la décide pas ; un refus doit être expliqué
        var accueil = Guid.NewGuid();
        var nj = ReglesRegistre.Creer(new SaisieAbsence(Guid.NewGuid(), agent.Id, TypeAbsence.NonJustifiee, jour, jour, null), accueil, "Accueil", Midi);
        Assert.Equal(StatutAbsence.Demandee, nj.Statut);
        Assert.Contains("vous-même", ReglesRegistre.RaisonRefusDecision(new DecisionSurAbsence(nj.Id, DecisionAbsence.Approuver, null), nj, accueil));
        Assert.Contains("commentaire", ReglesRegistre.RaisonRefusDecision(new DecisionSurAbsence(nj.Id, DecisionAbsence.Refuser, ""), nj, Guid.NewGuid()));

        // Requalifier (justificatif reçu) = l'absence devient approuvée
        var requalif = new SaisieAbsence(nj.Id, agent.Id, TypeAbsence.Maladie, jour, jour, "Certificat médical");
        Assert.True(ReglesRegistre.EstRequalification(nj, requalif));
        ReglesRegistre.Appliquer(requalif, nj, Guid.NewGuid(), "RH", Midi);
        Assert.Equal(StatutAbsence.Approuvee, nj.Statut);
        Assert.Contains("ne se modifie plus", ReglesRegistre.RaisonRefusModification(requalif, nj, agent, []));
        Assert.Null(ReglesRegistre.RaisonRefusAnnulation(nj)); // une absence approuvée s'annule encore
    }

    [Fact]
    public void Regles_des_sorties_et_visites()
    {
        var gardien = new Agent { NomComplet = "Mbuyi", Fonction = "Gardienne de nuit" };
        var sentinelle = new Agent { NomComplet = "Kayembe", Fonction = "Sentinelle" };
        var agent = new Agent { NomComplet = "Ilunga Paul", Fonction = "Comptable" };
        var collegue = new Agent { NomComplet = "Tshala Marie", Fonction = "Vérificatrice" };
        var sortie = new SaisieSortie(Guid.NewGuid(), [new(Guid.NewGuid(), agent.Id), new(Guid.NewGuid(), collegue.Id)],
            new DateOnly(2026, 12, 16), new TimeOnly(10, 0), "Banque", ReglesRegistre.MoyenService, "Toyota 1234AB01", "Chauffeur du projet", null);

        Assert.True(ReglesRegistre.EstGardien(gardien));
        Assert.True(ReglesRegistre.EstGardien(sentinelle));
        Assert.Contains("gardien ne peut pas sortir", ReglesRegistre.RaisonRefusSortie(sortie, gardien, false));
        Assert.Contains("déjà en sortie", ReglesRegistre.RaisonRefusSortie(sortie, agent, true));
        Assert.Null(ReglesRegistre.RaisonRefusSortie(sortie, agent, false));

        var sorties = ReglesRegistre.Creer(sortie, new Dictionary<Guid, string> { [agent.Id] = agent.NomComplet, [collegue.Id] = collegue.NomComplet }, "Accueil");
        Assert.Equal(2, sorties.Count);
        Assert.All(sorties, x => Assert.Equal(sortie.IdGroupe, x.IdGroupe));
        Assert.Equal("Tshala Marie, Chauffeur du projet", sorties[0].Accompagnateur);

        // Retour : « premier arrivé » (un retour déjà noté à une autre heure fait foi)
        var retour = new RetourSortie(sorties[0].Id, new TimeOnly(11, 30), null);
        Assert.Null(ReglesRegistre.RaisonRefusRetour(retour, sorties[0]));
        ReglesRegistre.Appliquer(retour, sorties[0]);
        Assert.Contains("déjà été noté à 11:30", ReglesRegistre.RaisonRefusRetour(retour with { Retour = new TimeOnly(12, 0) }, sorties[0]));
        Assert.Contains("avant l'heure de départ", ReglesRegistre.RaisonRefusRetour(new RetourSortie(sorties[1].Id, new TimeOnly(9, 0), null), sorties[1]));

        var visite = new SaisieVisite(Guid.NewGuid(), agent.Id, new DateOnly(2026, 12, 16), new TimeOnly(9, 0), " ", null, null);
        Assert.Contains("nom du visiteur", ReglesRegistre.RaisonRefusVisite(visite, agent));
    }

    [Fact]
    public async Task Absences_sorties_visites_et_cloture_de_bout_en_bout()
    {
        using var serveur = SynchroTests.CreerServeur();
        var dbServeur = serveur.GetRequiredService<EupfassDbContext>();
        var gardien = new Agent { NomComplet = "Mbuyi Albert", Fonction = "Gardien" };
        var present = new Agent { NomComplet = "Ilunga Paul", Fonction = "Comptable" };
        var sortant = new Agent { NomComplet = "Tshala Marie", Fonction = "Vérificatrice" };
        var enConge = new Agent { NomComplet = "Kalala Rose", Fonction = "Assistante" };
        var absent = new Agent { NomComplet = "Kasongo Pierre", Fonction = "Chauffeur" };
        dbServeur.AddRange(gardien, present, sortant, enConge, absent);
        await dbServeur.SaveChangesAsync();

        using var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        using var poste = SynchroTests.CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        poste.GetRequiredService<SessionPoste>().Ouvrir(new UtilisateurConnecte(Guid.NewGuid(), "Accueil et RH", new HashSet<string>
        {
            CatalogueDroits.Presence.Acceder, CatalogueDroits.Presence.Pointer, CatalogueDroits.Presence.SaisirAbsences,
        }));
        var moteur = poste.GetRequiredService<MoteurSynchro>();
        await moteur.SynchroniserAsync();
        var presence = poste.GetRequiredService<ServicePresencePoste>();
        var registre = poste.GetRequiredService<ServiceRegistrePoste>();
        var jour = registre.Aujourdhui;

        // La RH saisit un congé : Kalala n'est pas attendue (« Absents du jour »)
        Assert.Null(await registre.EnregistrerAbsenceAsync(new SaisieAbsence(Guid.NewGuid(), enConge.Id, TypeAbsence.Conge, jour, jour.AddDays(2), null)));

        // L'accueil : arrivées, sortie, visite
        foreach (var a in new[] { gardien, present, sortant })
            Assert.Null(await presence.PointerAsync(a.Id, TypePointage.Entree));
        Assert.Contains("gardien ne peut pas sortir", await registre.EnregistrerSortieAsync([gardien.Id], "Marché", ReglesRegistre.APied, null, null, null));
        Assert.Null(await registre.EnregistrerSortieAsync([sortant.Id], "Banque", ReglesRegistre.APied, null, null, null));
        Assert.Null(await registre.EnregistrerVisiteAsync(present.Id, "M. Mukendi", "0990000000", "Livraison"));

        var lignes = await presence.PresencesDuJourAsync(jour);
        Assert.Equal(EtatJourAgent.EnSortie, lignes.Single(l => l.Agent.Id == sortant.Id).Etat);
        Assert.True(lignes.Single(l => l.Agent.Id == enConge.Id).DansAbsentsDuJour);

        // Clôture : départ des présents (gardien compris), sortie fermée, Kasongo noté absent (pas Kalala, en congé)
        var apercu = await registre.ApercuClotureAsync();
        Assert.Equal([absent.Id], apercu.Absents.Select(l => l.Agent.Id));
        Assert.Single(apercu.SortiesNonRevenues);
        Assert.Equal(3, apercu.Departs.Count);
        var (reussi, message) = await registre.CloturerJourneeAsync();
        Assert.True(reussi, message);
        Assert.All(await presence.PresencesDuJourAsync(jour), l => Assert.NotEqual(EtatJourAgent.Present, l.Etat));

        var bilan = await moteur.SynchroniserAsync();
        Assert.Equal(0, bilan.Refusees);
        Assert.Equal(2, await dbServeur.Absences.CountAsync());
        var nj = await dbServeur.Absences.SingleAsync(a => a.Type == TypeAbsence.NonJustifiee);
        Assert.Equal(StatutAbsence.Demandee, nj.Statut);
        Assert.Equal(ReglesRegistre.ObservationSortieNonRevenue, (await dbServeur.Sorties.SingleAsync()).Observation);
        Assert.Single(dbServeur.Visites);
        Assert.Equal(6, await dbServeur.Pointages.CountAsync());

        // Un autre compte de la RH refuse l'absence non justifiée (le serveur vérifie la séparation des tâches)
        var decision = new DecisionSurAbsence(nj.Id, DecisionAbsence.Refuser, "Pas de justificatif");
        var operation = new OperationSynchro(Guid.NewGuid(), Modules.Presence, OperationsPresence.DeciderAbsence, nj.Id,
            JsonSerializer.Serialize(decision), DateTime.UtcNow);
        var reponse = await serveur.GetRequiredService<ServiceSynchro>().EnvoyerAsync(new DemandeEnvoi([operation]), new Acteur(Guid.NewGuid(), _ => true));
        Assert.True(reponse.Resultats[0].Acceptee, reponse.Resultats[0].Message);
        Assert.Equal(StatutAbsence.Refusee, (await dbServeur.Absences.AsNoTracking().SingleAsync(a => a.Id == nj.Id)).Statut);
    }
}
