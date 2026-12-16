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
}
