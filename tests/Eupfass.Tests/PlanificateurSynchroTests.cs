using System.Text.Json;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Eupfass.Poste.Synchro;
using Eupfass.Serveur.Synchro;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

/// <summary>La synchronisation automatique (déclencheurs de la Suite) et son historique.</summary>
public class PlanificateurSynchroTests
{
    [Fact]
    public async Task Sans_session_on_ne_synchronise_pas()
    {
        var (serveur, _, poste, connexion) = await PreparerAsync();
        using (serveur) using (poste) using (connexion)
        {
            var resultat = await poste.GetRequiredService<PlanificateurSynchro>().SynchroniserAsync(DeclencheurSynchro.Manuel);
            Assert.False(resultat.Reussie);
        }
    }

    [Fact]
    public async Task Une_synchronisation_manuelle_est_notee_mais_pas_une_routine_vide()
    {
        var (serveur, _, poste, connexion) = await PreparerAsync();
        using (serveur) using (poste) using (connexion)
        {
            Connecter(poste);
            var planificateur = poste.GetRequiredService<PlanificateurSynchro>();

            Assert.True((await planificateur.SynchroniserAsync(DeclencheurSynchro.Manuel)).Reussie);
            Assert.True((await planificateur.SynchroniserAsync(DeclencheurSynchro.Automatique)).Reussie); // rien de nouveau

            var historique = await planificateur.HistoriqueAsync();
            Assert.Single(historique);
            Assert.Equal(nameof(DeclencheurSynchro.Manuel), historique[0].Declencheur);
            Assert.NotNull(poste.GetRequiredService<EtatApplication>().DerniereSynchroReussie);
        }
    }

    [Fact]
    public async Task Une_coupure_passe_hors_ligne_et_n_est_notee_qu_une_fois()
    {
        var (serveur, client, poste, connexion) = await PreparerAsync();
        using (serveur) using (poste) using (connexion)
        {
            Connecter(poste);
            var planificateur = poste.GetRequiredService<PlanificateurSynchro>();
            var etat = poste.GetRequiredService<EtatApplication>();

            client.Coupe = true;
            var resultat = await planificateur.SynchroniserAsync(DeclencheurSynchro.Automatique);
            Assert.False(resultat.Reussie);
            Assert.Contains("injoignable", resultat.Message);
            Assert.False(etat.EnLigne);
            await planificateur.SynchroniserAsync(DeclencheurSynchro.Automatique); // la routine réessaie
            Assert.Single(await planificateur.HistoriqueAsync());

            client.Coupe = false;
            Assert.True((await planificateur.SynchroniserAsync(DeclencheurSynchro.Automatique)).Reussie);
            Assert.True(etat.EnLigne); // le serveur répond de nouveau
        }
    }

    [Fact]
    public async Task La_connexion_declenche_une_premiere_synchronisation()
    {
        var (serveur, _, poste, connexion) = await PreparerAsync();
        using (serveur) using (poste) using (connexion)
        {
            PlanificateurSynchro.DelaiPremiereSynchro = TimeSpan.Zero;
            var planificateur = poste.GetRequiredService<PlanificateurSynchro>();
            var fin = new TaskCompletionSource<ResultatSynchro>();
            planificateur.SynchroTerminee += r => fin.TrySetResult(r);
            planificateur.Demarrer();

            Connecter(poste);

            var resultat = await fin.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(resultat.Reussie);
            Assert.Equal(nameof(DeclencheurSynchro.Connexion), (await planificateur.HistoriqueAsync()).Single().Declencheur);
        }
    }

    // ---- Préparation ----

    private static void Connecter(IServiceProvider poste) =>
        poste.GetRequiredService<SessionPoste>().Ouvrir(new UtilisateurConnecte(Guid.NewGuid(), "Agent", new HashSet<string>()));

    private static async Task<(ServiceProvider, ClientCoupable, ServiceProvider, SqliteConnection)> PreparerAsync()
    {
        var serveur = SynchroTests.CreerServeur();
        var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        var client = new ClientCoupable(serveur.GetRequiredService<ServiceSynchro>());
        var services = new ServiceCollection();
        services.AddDbContext<BaseLocale>(o => o.UseSqlite(connexion));
        services.AddSingleton<ClientSynchro>(client);
        services.AddEupfassPosteSansBase();
        var poste = services.BuildServiceProvider();
        poste.GetRequiredService<BaseLocale>().Database.Migrate();
        return (serveur, client, poste, connexion);
    }

    /// <summary>Le faux réseau de SynchroTests, que l'on peut « couper ».</summary>
    private sealed class ClientCoupable(ServiceSynchro serveur) : ClientSynchro(new HttpClient())
    {
        public bool Coupe { get; set; }

        public override async Task<ReponseEnvoi> EnvoyerAsync(DemandeEnvoi demande, CancellationToken ct) =>
            Coupe ? throw new HttpRequestException("coupé")
                  : AllerRetour(await serveur.EnvoyerAsync(AllerRetour(demande), SynchroTests.ToutPermis, ct));

        public override async Task<ReponseReception> RecevoirAsync(long depuis, CancellationToken ct) =>
            Coupe ? throw new HttpRequestException("coupé") : AllerRetour(await serveur.RecevoirAsync(depuis, ct: ct));

        private static T AllerRetour<T>(T valeur) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(valeur))!;
    }
}
