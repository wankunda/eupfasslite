using Eupfass.Poste;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Eupfass.Serveur;
using Eupfass.Serveur.Connexion;
using Eupfass.Serveur.Donnees;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

/// <summary>Fabrique un serveur et un poste « jetables » pour les tests de connexion.</summary>
internal static class Outils
{
    /// <summary>Clé de signature réservée aux tests (la vraie est un secret, hors du dépôt).</summary>
    public const string CleDeTest = "cle-de-test-uniquement-0123456789-abcdefghij";

    public static ServiceProvider CreerServeur(bool autoriserNouveauxPostes = true)
    {
        var services = new ServiceCollection();
        var nomBase = Guid.NewGuid().ToString();
        services.AddDbContext<EupfassDbContext>(o => o.UseInMemoryDatabase(nomBase));
        services.AddLogging();
        services.Configure<OptionsJetons>(o =>
        {
            o.CleSignature = CleDeTest;
            o.AutoriserNouveauxPostes = autoriserNouveauxPostes;
        });
        services.AddEupfassServeurSansBase();
        return services.BuildServiceProvider();
    }

    /// <summary>Crée le rôle Administrateur et le compte « admin ».</summary>
    public static async Task InitialiserAsync(IServiceProvider serveur, string motDePasse = "MotDePasse1")
    {
        using var scope = serveur.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ServiceInitialisation>().InitialiserAsync("admin", motDePasse);
    }

    public static ServiceProvider CreerPoste(SqliteConnection connexion, ClientConnexion client)
    {
        var services = new ServiceCollection();
        services.AddDbContext<BaseLocale>(o => o.UseSqlite(connexion));
        services.AddSingleton(client);
        services.AddEupfassPosteSansBase();
        var poste = services.BuildServiceProvider();
        poste.GetRequiredService<BaseLocale>().Database.Migrate(); // vérifie au passage les migrations du poste
        return poste;
    }
}
