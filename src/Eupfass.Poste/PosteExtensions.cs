using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Enquetes;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Missions;
using Eupfass.Domaine.Prestations.Plaintes;
using Eupfass.Domaine.Presence;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Modules.Prestations;
using Eupfass.Poste.Session;
using Eupfass.Poste.Synchro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Poste;

/// <summary>Le « branchement » du poste. L'application MAUI n'appelle que <c>AddEupfassPoste(...)</c>.</summary>
public static class PosteExtensions
{
    public static IServiceCollection AddEupfassPoste(this IServiceCollection services, string cheminBase, Uri adresseServeur)
    {
        services.AddDbContext<BaseLocale>(options => options.UseSqlite($"Data Source={cheminBase}"));
        services.AddHttpClient<ClientSynchro>(http => http.BaseAddress = adresseServeur);
        services.AddHttpClient<ClientConnexion>(http =>
        {
            http.BaseAddress = adresseServeur;
            http.Timeout = TimeSpan.FromSeconds(15); // ne pas faire attendre l'écran de connexion trop longtemps
        });
        return services.AddEupfassPosteSansBase();
    }

    /// <summary>Tout sauf la base et le réseau : utile aux tests.</summary>
    public static IServiceCollection AddEupfassPosteSansBase(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);

        // Connexion : une seule session et un seul badge pour toute l'application
        services.AddSingleton<SessionPoste>();
        services.AddSingleton<JetonsSession>();
        services.AddScoped<IdentitePoste>();
        services.AddScoped<FournisseurBadge>();
        services.AddScoped<IAuthentification, AuthentificationServeur>();

        services.AddScoped<MoteurSynchro>();
        services.AddScoped<ServiceFacturesPoste>();

        // Une ligne par table reçue du serveur (mêmes tables que ServeurExtensions)
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Projet>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<ZoneSante>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Structure>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Succursale>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Agent>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Facture>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Dossier>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Pointage>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Mission>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<ParticipantMission>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Contrat>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Enquete>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Plainte>>();
        return services;
    }
}
