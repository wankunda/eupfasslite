using System.Text.Json;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Modules.Prestations;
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
        // Préparer : un serveur avec une facture ouverte et un dossier « Déclaré »
        using var serveur = CreerServeur();
        var facture = new Facture { NumFacture = "F202609-TEST01", Periode = "2026-09" };
        var dossier = new Dossier { IdFacture = facture.Id, Numero = "D1", MontantTp = 100m };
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

        // Agir : le vérificateur valide le dossier hors ligne
        var refus = await poste.GetRequiredService<ServiceFacturesPoste>().DeciderDossierAsync(dossier.Id, EtatDossier.Valide, null);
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
    public async Task Le_serveur_ignore_une_operation_recue_deux_fois()
    {
        using var serveur = CreerServeur();
        var dbServeur = serveur.GetRequiredService<EupfassDbContext>();
        var facture = new Facture();
        var dossier = new Dossier { IdFacture = facture.Id };
        facture.Dossiers.Add(dossier);
        dbServeur.Factures.Add(facture);
        await dbServeur.SaveChangesAsync();

        var operation = new OperationSynchro(Guid.NewGuid(), "ACHAT", OperationsFactures.DeciderDossier, dossier.Id,
            JsonSerializer.Serialize(new OperationsFactures.DonneesDeciderDossier(dossier.Id, EtatDossier.Valide, null)),
            DateTime.UtcNow);
        var synchro = serveur.GetRequiredService<ServiceSynchro>();

        var premier = await synchro.EnvoyerAsync(new DemandeEnvoi([operation]), _ => true);
        var versionApres1 = (await dbServeur.Dossiers.AsNoTracking().SingleAsync()).Version;
        var second = await synchro.EnvoyerAsync(new DemandeEnvoi([operation]), _ => true); // le poste renvoie

        Assert.True(premier.Resultats[0].Acceptee);
        Assert.True(second.Resultats[0].Acceptee);
        Assert.Equal(versionApres1, (await dbServeur.Dossiers.AsNoTracking().SingleAsync()).Version); // rien de réappliqué
    }

    [Fact]
    public async Task Le_serveur_refuse_une_operation_sans_permission()
    {
        using var serveur = CreerServeur();
        var operation = new OperationSynchro(Guid.NewGuid(), "ACHAT", OperationsFactures.DeciderDossier, Guid.NewGuid(), "{}", DateTime.UtcNow);

        var reponse = await serveur.GetRequiredService<ServiceSynchro>().EnvoyerAsync(new DemandeEnvoi([operation]), _ => false);

        Assert.False(reponse.Resultats[0].Acceptee);
    }

    // ---- Fabrication du serveur et du poste de test ----

    private static ServiceProvider CreerServeur()
    {
        var services = new ServiceCollection();
        var nomBase = Guid.NewGuid().ToString(); // une base neuve par test
        services.AddDbContext<EupfassDbContext>(o => o.UseInMemoryDatabase(nomBase));
        services.AddLogging();
        services.Configure<Eupfass.Serveur.Connexion.OptionsJetons>(o => o.CleSignature = Outils.CleDeTest);
        services.AddEupfassServeurSansBase();
        return services.BuildServiceProvider();
    }

    private static ServiceProvider CreerPoste(SqliteConnection connexion, ServiceSynchro serveur)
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
            AllerRetour(await serveur.EnvoyerAsync(AllerRetour(demande), _ => true, ct));

        public override async Task<ReponseReception> RecevoirAsync(long depuis, CancellationToken ct) =>
            AllerRetour(await serveur.RecevoirAsync(depuis, ct: ct));

        private static T AllerRetour<T>(T valeur) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(valeur))!;
    }
}
