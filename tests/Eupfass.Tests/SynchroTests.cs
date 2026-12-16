using System.Text.Json;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Modules.Prestations;
using Eupfass.Poste.Session;
using Eupfass.Poste.Synchro;
using Eupfass.Serveur;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Synchro;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

/// <summary>
/// Teste le circuit complet hors ligne → serveur → poste, SANS réseau :
/// le « faux client » ci-dessous appelle directement le ServiceSynchro du serveur.
/// </summary>
public class SynchroTests
{
    [Fact]
    public async Task Une_decision_prise_hors_ligne_arrive_sur_le_serveur_une_seule_fois()
    {
        // Préparer : un serveur avec une facture ouverte par notre vérificateur et un dossier « Déclaré »
        using var serveur = CreerServeur();
        var facture = new Facture { NumFacture = "F202609-TEST01", Periode = "2026-09", Etat = EtatFacture.Ouverte, IdVerificateur = IdVerificateur };
        var dossier = new Dossier { IdFacture = facture.Id, NumDossier = "D1", Tp = 100m };
        facture.Dossiers.Add(dossier);
        var dbServeur = serveur.GetRequiredService<EupfassDbContext>();
        dbServeur.Factures.Add(facture);
        await dbServeur.SaveChangesAsync();

        // ... et un poste qui reçoit cette facture à sa première synchronisation
        using var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        using var poste = CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        var moteur = poste.GetRequiredService<MoteurSynchro>();
        var bilan1 = await moteur.SynchroniserAsync();
        Assert.Equal(2, bilan1.Recues); // la facture et son dossier

        // Agir : le vérificateur, connecté sur le poste, valide le dossier hors ligne
        poste.GetRequiredService<SessionPoste>().Ouvrir(new UtilisateurConnecte(IdVerificateur, "Vérificateur",
            new HashSet<string> { CatalogueDroits.Verification.Acceder, CatalogueDroits.Verification.ValiderDossier }));
        var refus = await poste.GetRequiredService<ServiceFacturesPoste>().DeciderDossierAsync(dossier.Id, DecisionDossier.Valider, null);
        Assert.Null(refus);
        Assert.Equal(1, await poste.GetRequiredService<BaseLocale>().OperationsEnAttente.CountAsync());

        // ... puis le réseau revient
        var bilan2 = await moteur.SynchroniserAsync();

        // Vérifier : le serveur a la décision, la boîte d'envoi est vide
        Assert.Equal(1, bilan2.Envoyees);
        dbServeur.ChangeTracker.Clear();
        Assert.Equal(EtatDossier.Valide, (await dbServeur.Dossiers.SingleAsync()).Etat);
        Assert.Equal(0, await poste.GetRequiredService<BaseLocale>().OperationsEnAttente.CountAsync());
    }

    [Fact]
    public async Task Une_operation_refusee_peut_etre_reessayee_ou_ignoree_mais_pas_une_operation_en_attente()
    {
        // Préparer : un poste avec trois opérations dans sa file, dont deux refusées par le serveur
        using var serveur = CreerServeur();
        using var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        using var poste = CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        var db = poste.GetRequiredService<BaseLocale>();
        var enAttente = new OperationEnAttente { Module = "ACHAT", TypeOperation = OperationsFactures.DeciderDossier };
        var aReessayer = new OperationEnAttente { Module = "ACHAT", TypeOperation = OperationsFactures.DeciderDossier, Refus = "Droit manquant." };
        var aIgnorer = new OperationEnAttente { Module = "ACHAT", TypeOperation = OperationsFactures.DeciderDossier, Refus = "Facture fermée." };
        db.OperationsEnAttente.AddRange(enAttente, aReessayer, aIgnorer);
        await db.SaveChangesAsync();
        var moteur = poste.GetRequiredService<MoteurSynchro>();

        // Agir
        await moteur.ReessayerAsync(aReessayer.OperationId);
        await moteur.IgnorerAsync(aIgnorer.OperationId);
        await moteur.IgnorerAsync(enAttente.OperationId); // sans refus : ignoré refusé, elle reste

        // Vérifier : deux opérations restent, plus aucune refusée ; l'écran voit la même chose
        var etat = await moteur.EtatAsync();
        Assert.Equal(2, etat.Operations.Count);
        Assert.All(etat.Operations, o => Assert.Null(o.Refus));
        Assert.DoesNotContain(etat.Operations, o => o.OperationId == aIgnorer.OperationId);
    }

    [Fact]
    public async Task La_liste_des_factures_montre_au_verificateur_seulement_les_siennes_et_ce_qui_attend_l_envoi()
    {
        // Préparer : deux factures sur le serveur, l'une confiée à notre vérificateur, l'autre à personne
        using var serveur = CreerServeur();
        var mienne = new Facture { NumFacture = "F202609-MIENNE", Periode = "2026-09", Etat = EtatFacture.Ouverte, IdVerificateur = IdVerificateur };
        var dossier = new Dossier { IdFacture = mienne.Id, NumDossier = "D1", Tp = 100m };
        mienne.Dossiers.Add(dossier);
        var autre = new Facture { NumFacture = "F202610-AUTRE", Periode = "2026-10" };
        var dbServeur = serveur.GetRequiredService<EupfassDbContext>();
        dbServeur.Factures.AddRange(mienne, autre);
        await dbServeur.SaveChangesAsync();

        using var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        using var poste = CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        await poste.GetRequiredService<MoteurSynchro>().SynchroniserAsync();
        var session = poste.GetRequiredService<SessionPoste>();
        var factures = poste.GetRequiredService<ServiceFacturesPoste>();

        // Le vérificateur : seulement sa facture ; sa décision hors ligne la marque « en attente d'envoi »
        session.Ouvrir(new UtilisateurConnecte(IdVerificateur, "Vérificateur",
            new HashSet<string> { CatalogueDroits.Verification.Acceder, CatalogueDroits.Verification.ValiderDossier }));
        Assert.False(factures.VoitToutes);
        Assert.Null(await factures.DeciderDossierAsync(dossier.Id, DecisionDossier.Valider, null));
        var ligne = Assert.Single(await factures.ListerAsync(new FiltreFactures()));
        Assert.Equal("F202609-MIENNE", ligne.Facture.NumFacture);
        Assert.NotNull(ligne.Envoi);
        Assert.Null(ligne.Envoi!.Refus);

        // Le chef de cellule : tout, et le filtre « pas encore affectées » ne garde que l'autre
        session.Ouvrir(new UtilisateurConnecte(Guid.NewGuid(), "Chef de cellule",
            new HashSet<string> { CatalogueDroits.Verification.Acceder, CatalogueDroits.Verification.AffecterFacture }));
        Assert.Equal(2, (await factures.ListerAsync(new FiltreFactures())).Count);
        Assert.Equal("F202610-AUTRE", Assert.Single(await factures.ListerAsync(new FiltreFactures { SeulementNonAffectees = true })).Facture.NumFacture);
        Assert.Single(await factures.ListerAsync(new FiltreFactures { Texte = "mienne" }));
        Assert.Single(await factures.ListerAsync(new FiltreFactures { Periode = "2026-10" }));

        // Le détail : la facture, ses montants et l'opération qui attend l'envoi
        var fiche = await factures.DetailAsync(mienne.Id);
        Assert.NotNull(fiche);
        Assert.Equal(100m, fiche!.Montants.TotalValide);
        Assert.Single(fiche.EnAttente);
    }

    [Fact]
    public async Task Le_serveur_ignore_une_operation_recue_deux_fois()
    {
        using var serveur = CreerServeur();
        var dbServeur = serveur.GetRequiredService<EupfassDbContext>();
        var facture = new Facture { Etat = EtatFacture.Ouverte, IdVerificateur = IdVerificateur };
        var dossier = new Dossier { IdFacture = facture.Id };
        facture.Dossiers.Add(dossier);
        dbServeur.Factures.Add(facture);
        await dbServeur.SaveChangesAsync();

        var operation = new OperationSynchro(Guid.NewGuid(), "ACHAT", OperationsFactures.DeciderDossier, dossier.Id,
            JsonSerializer.Serialize(new OperationsFactures.DonneesDeciderDossier(dossier.Id, DecisionDossier.Valider, null)),
            DateTime.UtcNow);
        var synchro = serveur.GetRequiredService<ServiceSynchro>();

        var premier = await synchro.EnvoyerAsync(new DemandeEnvoi([operation]), ToutPermis);
        var versionApres1 = (await dbServeur.Dossiers.AsNoTracking().SingleAsync()).Version;
        var second = await synchro.EnvoyerAsync(new DemandeEnvoi([operation]), ToutPermis); // le poste renvoie

        Assert.True(premier.Resultats[0].Acceptee);
        Assert.True(second.Resultats[0].Acceptee);
        Assert.Equal(versionApres1, (await dbServeur.Dossiers.AsNoTracking().SingleAsync()).Version); // rien de réappliqué
    }

    [Fact]
    public async Task Le_serveur_refuse_une_operation_sans_permission()
    {
        using var serveur = CreerServeur();
        var operation = new OperationSynchro(Guid.NewGuid(), "ACHAT", OperationsFactures.DeciderDossier, Guid.NewGuid(), "{}", DateTime.UtcNow);

        var reponse = await serveur.GetRequiredService<ServiceSynchro>().EnvoyerAsync(new DemandeEnvoi([operation]), new Acteur(IdVerificateur, _ => false));

        Assert.False(reponse.Resultats[0].Acceptee);
    }

    [Fact]
    public async Task Le_serveur_suit_tout_le_cycle_d_une_facture_jusqu_a_payee()
    {
        // Préparer : un projet à 10 % de fonds d'équité, sa structure, une facture importée et le compte du vérificateur
        using var serveur = CreerServeur();
        var db = serveur.GetRequiredService<EupfassDbContext>();
        var projet = new Eupfass.Domaine.Commun.Projet { Nom = "P", TauxFondsEquite = 10m };
        var structure = new Eupfass.Domaine.Commun.Structure { Nom = "Hôpital", IdProjet = projet.Id };
        var facture = new Facture { IdStructure = structure.Id };
        var dossier = new Dossier { IdFacture = facture.Id, Tp = 200m, DateEntree = new DateTime(2026, 9, 1), DateSortie = new DateTime(2026, 9, 3) };
        facture.Dossiers.Add(dossier);
        db.AddRange(projet, structure, facture);
        db.Users.Add(new Eupfass.Serveur.Connexion.Utilisateur { Id = IdVerificateur, UserName = "verif", NomComplet = "Awa Verif" });
        await db.SaveChangesAsync();
        var synchro = serveur.GetRequiredService<ServiceSynchro>();

        // Agir : chaque étape envoyée comme par un poste
        async Task Envoyer(string type, object donnees, Acteur acteur)
        {
            var operation = new OperationSynchro(Guid.NewGuid(), "ACHAT", type, facture.Id, JsonSerializer.Serialize(donnees, donnees.GetType()), DateTime.UtcNow);
            var reponse = await synchro.EnvoyerAsync(new DemandeEnvoi([operation]), acteur);
            Assert.True(reponse.Resultats[0].Acceptee, reponse.Resultats[0].Message);
        }
        var dataManager = new Acteur(Guid.NewGuid(), _ => true);
        await Envoyer(OperationsFactures.AffecterFacture, new OperationsFactures.DonneesAffecterFacture(facture.Id, IdVerificateur), dataManager);
        await Envoyer(OperationsFactures.OuvrirFacture, new OperationsFactures.DonneesOuvrirFacture(facture.Id), ToutPermis);
        await Envoyer(OperationsFactures.DeciderDossier, new OperationsFactures.DonneesDeciderDossier(dossier.Id, DecisionDossier.Valider, null), ToutPermis);
        await Envoyer(OperationsFactures.ChangerEtatFacture, new OperationsFactures.DonneesChangerEtatFacture(facture.Id, EtatFacture.Verifiee), ToutPermis);
        await Envoyer(OperationsFactures.SaisirAvance, new OperationsFactures.DonneesSaisirAvance(facture.Id, 20m), dataManager);
        await Envoyer(OperationsFactures.ChangerEtatFacture, new OperationsFactures.DonneesChangerEtatFacture(facture.Id, EtatFacture.Validee), dataManager);
        await Envoyer(OperationsFactures.PayerFacture, new OperationsFactures.DonneesPayerFacture(facture.Id, 200m, new DateOnly(2026, 12, 15), "VIR-1"), dataManager);

        // Vérifier : 200 + 20 (10 %) − 20 = 200 payés ; le nom du vérificateur vient du serveur
        db.ChangeTracker.Clear();
        var finale = await db.Factures.SingleAsync();
        Assert.Equal(EtatFacture.Payee, finale.Etat);
        Assert.Equal("Awa Verif", finale.NomVerificateur);
        Assert.Equal(200m, finale.TotalValideFige);
        Assert.Equal(20m, finale.FondsEquiteFige);
        Assert.Equal(200m, finale.MontantPaye);
    }

    [Fact]
    public async Task Le_serveur_refuse_qu_un_autre_verificateur_ouvre_la_facture()
    {
        using var serveur = CreerServeur();
        var db = serveur.GetRequiredService<EupfassDbContext>();
        var facture = new Facture { Etat = EtatFacture.Affectee, IdVerificateur = IdVerificateur };
        db.Factures.Add(facture);
        await db.SaveChangesAsync();

        var operation = new OperationSynchro(Guid.NewGuid(), "ACHAT", OperationsFactures.OuvrirFacture, facture.Id,
            JsonSerializer.Serialize(new OperationsFactures.DonneesOuvrirFacture(facture.Id)), DateTime.UtcNow);
        var reponse = await serveur.GetRequiredService<ServiceSynchro>().EnvoyerAsync(new DemandeEnvoi([operation]), new Acteur(Guid.NewGuid(), _ => true));

        Assert.False(reponse.Resultats[0].Acceptee);
    }

    // ---- Fabrication du serveur et du poste de test ----

    private static readonly Guid IdVerificateur = Guid.NewGuid();

    /// <summary>Le vérificateur du test, avec toutes les permissions (le contrôle des permissions a son propre test).</summary>
    internal static readonly Acteur ToutPermis = new(IdVerificateur, _ => true);

    internal static ServiceProvider CreerServeur()
    {
        var services = new ServiceCollection();
        var nomBase = Guid.NewGuid().ToString(); // une base neuve par test
        services.AddDbContext<EupfassDbContext>(o => o.UseInMemoryDatabase(nomBase));
        services.AddLogging();
        services.Configure<Eupfass.Serveur.Connexion.OptionsJetons>(o => o.CleSignature = Outils.CleDeTest);
        services.AddEupfassServeurSansBase();
        return services.BuildServiceProvider();
    }

    internal static ServiceProvider CreerPoste(SqliteConnection connexion, ServiceSynchro serveur)
    {
        var services = new ServiceCollection();
        services.AddDbContext<BaseLocale>(o => o.UseSqlite(connexion));
        services.AddSingleton<ClientSynchro>(new FauxClient(serveur));
        services.AddEupfassPosteSansBase();
        var fournisseur = services.BuildServiceProvider();
        fournisseur.GetRequiredService<BaseLocale>().Database.Migrate(); // vérifie au passage les migrations du poste
        return fournisseur;
    }

    /// <summary>Remplace le réseau : appelle le serveur directement, en passant par du JSON comme en vrai.</summary>
    internal sealed class FauxClient(ServiceSynchro serveur) : ClientSynchro(new HttpClient())
    {
        public override async Task<ReponseEnvoi> EnvoyerAsync(DemandeEnvoi demande, CancellationToken ct) =>
            AllerRetour(await serveur.EnvoyerAsync(AllerRetour(demande), ToutPermis, ct));

        public override async Task<ReponseReception> RecevoirAsync(long depuis, CancellationToken ct) =>
            AllerRetour(await serveur.RecevoirAsync(depuis, ct: ct));

        private static T AllerRetour<T>(T valeur) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(valeur))!;
    }
}
