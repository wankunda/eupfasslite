using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Enquetes;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Missions;
using Eupfass.Domaine.Prestations.Plaintes;
using Eupfass.Domaine.Presence;
using Eupfass.Serveur.Api;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Modules.Prestations;
using Eupfass.Serveur.Synchro;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Serveur;

/// <summary>
/// Le « branchement » du serveur. Eupfass.Web n'appelle que ces deux méthodes :
/// <c>builder.Services.AddEupfassServeur(...)</c> puis <c>app.MapEupfassApi()</c>.
/// Remplace Fass.Extensions de la Suite.
/// </summary>
public static class ServeurExtensions
{
    public static IServiceCollection AddEupfassServeur(this IServiceCollection services, string chaineConnexion)
    {
        services.AddDbContext<EupfassDbContext>(options => options.UseSqlServer(chaineConnexion));
        return services.AddEupfassServeurSansBase();
    }

    /// <summary>Tout sauf la base : utile aux tests, qui fournissent leur propre base en mémoire.</summary>
    public static IServiceCollection AddEupfassServeurSansBase(this IServiceCollection services)
    {
        services.AddScoped<ServiceSynchro>();

        // Opérations acceptées (une ligne par type d'action)
        services.AddScoped<IGestionnaireOperation, GestionnaireDeciderDossier>();

        // Tables envoyées aux postes (une ligne par table)
        services.AddScoped<ISourceSynchro, SourceSynchro<Projet>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<ZoneSante>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Structure>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Succursale>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Agent>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Facture>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Dossier>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Pointage>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Mission>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<ParticipantMission>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Contrat>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Enquete>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Plainte>>();

        return services;
    }

    public static IEndpointRouteBuilder MapEupfassApi(this IEndpointRouteBuilder routes) =>
        routes.MapEndpointsSynchro();
}
