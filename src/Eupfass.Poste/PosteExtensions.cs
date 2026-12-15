using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Contrats;
using Eupfass.Domaine.Factures;
using Eupfass.Domaine.Missions;
using Eupfass.Domaine.Presence;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Modules.Factures;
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
        return services.AddEupfassPosteSansBase();
    }

    /// <summary>Tout sauf la base et le réseau : utile aux tests.</summary>
    public static IServiceCollection AddEupfassPosteSansBase(this IServiceCollection services)
    {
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
        return services;
    }
}
