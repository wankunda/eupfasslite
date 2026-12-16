using Eupfass.Serveur.Modules.Presence;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Performances;
using Eupfass.Domaine.Prestations.Enquetes;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Missions;
using Eupfass.Domaine.Prestations.Plaintes;
using Eupfass.Domaine.Presence;
using Eupfass.Domaine.Connexion;
using Eupfass.Serveur.Api;
using Eupfass.Serveur.Connexion;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Modules.Administration;
using Eupfass.Serveur.Modules.Prestations;
using Eupfass.Serveur.Modules.Site;
using Eupfass.Serveur.Synchro;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Eupfass.Serveur;

/// <summary>
/// Le « branchement » du serveur. Eupfass.Web n'appelle que ces trois méthodes :
/// <c>builder.Services.AddEupfassServeur(...)</c>, <c>app.Services.InitialiserEupfassAsync(...)</c>
/// puis <c>app.MapEupfassApi()</c>.
/// Remplace Fass.Extensions de la Suite.
/// </summary>
public static class ServeurExtensions
{
    /// <param name="configuration">appsettings.json (+ user secrets en développement) : on y lit
    /// la chaîne de connexion « Eupfass » et la section « Jetons ».</param>
    public static IServiceCollection AddEupfassServeur(this IServiceCollection services, IConfiguration configuration)
    {
        var chaineConnexion = configuration.GetConnectionString("Eupfass")
            ?? throw new InvalidOperationException("Chaîne de connexion « Eupfass » absente (appsettings.json).");
        services.AddDbContext<EupfassDbContext>(options => options.UseSqlServer(chaineConnexion));
        services.Configure<OptionsJetons>(configuration.GetSection(OptionsJetons.Section));
        services.Configure<OptionsSite>(configuration.GetSection(OptionsSite.Section));
        return services.AddEupfassServeurSansBase();
    }

    /// <summary>Tout sauf la base : utile aux tests, qui fournissent leur propre base en mémoire.</summary>
    public static IServiceCollection AddEupfassServeurSansBase(this IServiceCollection services)
    {
        services.AddEupfassConnexion();
        services.AddScoped<ServiceSynchro>();

        // Opérations acceptées (une ligne par type d'action)
        services.AddScoped<IGestionnaireOperation, GestionnaireImporterFacture>();
        services.AddScoped<IGestionnaireOperation, GestionnaireAffecterFacture>();
        services.AddScoped<IGestionnaireOperation, GestionnaireOuvrirFacture>();
        services.AddScoped<IGestionnaireOperation, GestionnaireDeciderDossier>();
        services.AddScoped<IGestionnaireOperation, GestionnaireChangerEtatFacture>();
        services.AddScoped<IGestionnaireOperation, GestionnaireSaisirAvance>();
        services.AddScoped<IGestionnaireOperation, GestionnairePayerFacture>();
        services.AddScoped<IGestionnaireOperation, GestionnaireEnregistrerAvenant>();
        services.AddScoped<IGestionnaireOperation, GestionnairePayerMensualite>();
        services.AddScoped<IGestionnaireOperation, GestionnaireSaisirValeursIndicateurs>();
        services.AddScoped<IGestionnaireOperation, GestionnaireConfirmerPerformance>();
        services.AddScoped<IGestionnaireOperation, GestionnaireEnregistrerMission>();
        services.AddScoped<IGestionnaireOperation, GestionnaireChangerStatutMission>();
        services.AddScoped<IGestionnaireOperation, GestionnaireEnregistrerPlainte>();
        services.AddScoped<IGestionnaireOperation, GestionnaireChangerStatutPlainte>();
        services.AddScoped<IGestionnaireOperation, GestionnaireEnregistrerQuestionnaire>();
        services.AddScoped<IGestionnaireOperation, GestionnaireChangerQuestionnaire>();
        services.AddScoped<IGestionnaireOperation, GestionnairePublierResultats>();
        services.AddScoped<IGestionnaireOperation, GestionnaireTirerEchantillon>();
        services.AddScoped<IGestionnaireOperation, GestionnaireChangerEchantillon>();
        services.AddScoped<IGestionnaireOperation, GestionnaireSaisirIdentite>();
        services.AddScoped<IGestionnaireOperation, GestionnaireSaisirReponses>();
        services.AddScoped<IGestionnaireOperation, GestionnaireEnregistrerSocle>();
        // Présence (pointages)
        services.AddScoped<IGestionnaireOperation, GestionnairePointer>();
        services.AddScoped<IGestionnaireOperation, GestionnaireCorrigerDepart>();
        services.AddScoped<IGestionnaireOperation, GestionnaireAjouterDepartOublie>();
        services.AddScoped<IGestionnaireOperation, GestionnaireSupprimerPointageIncomplet>();
        // Présence (absences, sorties, visites)
        services.AddScoped<IGestionnaireOperation, GestionnaireEnregistrerAbsence>();
        services.AddScoped<IGestionnaireOperation, GestionnaireModifierAbsence>();
        services.AddScoped<IGestionnaireOperation, GestionnaireAnnulerAbsence>();
        services.AddScoped<IGestionnaireOperation, GestionnaireDeciderAbsence>();
        services.AddScoped<IGestionnaireOperation, GestionnaireEnregistrerSortie>();
        services.AddScoped<IGestionnaireOperation, GestionnaireNoterRetourSortie>();
        services.AddScoped<IGestionnaireOperation, GestionnaireCorrigerSortie>();
        services.AddScoped<IGestionnaireOperation, GestionnaireEnregistrerVisite>();
        services.AddScoped<IGestionnaireOperation, GestionnaireNoterDepartVisiteur>();
        // Présence (planning de garde, arbitrage)
        services.AddScoped<IGestionnaireOperation, GestionnairePlanifierGardes>();
        services.AddScoped<IGestionnaireOperation, GestionnaireRetirerGarde>();
        services.AddScoped<IGestionnaireOperation, GestionnaireArbitrerJournee>();

        // Site public : plaintes déposées sans compte
        services.AddScoped<ServicePlaintesPubliques>();
        services.AddSingleton<LimiteurDepots>();

        // Site public : chiffres (historique importé + calcul Lite), gardés 10 minutes en mémoire
        services.AddMemoryCache();
        services.AddScoped<ServiceVitrine>();
        services.AddScoped<ServiceHistorique>();
        services.AddScoped<ServiceResultatsEnquete>();

        // Tables envoyées aux postes (une ligne par table)
        services.AddScoped<ISourceSynchro, SourceSynchro<Bailleur>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Projet>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<ZoneSante>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Structure>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Succursale>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Fonction>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Agent>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Facture>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Dossier>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Pointage>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Absence>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Sortie>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Visite>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<GardePlanifiee>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<ArbitrageJournee>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Mission>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<ParticipantMission>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Contrat>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Tarif>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Avenant>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<PaiementMensualite>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Indicateur>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<PalierPerformance>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<ValeurIndicateur>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<EvaluationPerformance>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Questionnaire>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Echantillon>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<FicheEnquete>>();
        services.AddScoped<ISourceSynchro, SourceSynchro<Plainte>>();

        return services;
    }

    /// <summary>
    /// Comptes (Identity), jetons et vérification des badges JWT sur l'API.
    /// </summary>
    private static IServiceCollection AddEupfassConnexion(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System); // l'heure « officielle » (remplaçable dans les tests)

        // AddIdentityCore : juste les comptes et les rôles, sans les pages de connexion par cookie
        // (le site public n'a pas de connexion ; seuls les postes se connectent, par jeton).
        services.AddIdentityCore<Utilisateur>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                options.User.RequireUniqueEmail = false;
            })
            .AddRoles<RoleUtilisateur>()
            .AddEntityFrameworkStores<EupfassDbContext>();

        services.AddScoped<ServiceJetons>();
        services.AddScoped<ServiceConnexion>();
        services.AddScoped<ServiceMotDePasseOublie>();
        services.AddScoped<ServiceProfil>();
        services.AddScoped<ServiceInitialisation>();
        services.AddScoped<ServiceAdministration>();

        // Vérification des badges : mêmes émetteur, audience et clé que ServiceJetons.
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<OptionsJetons>>((jwt, jetons) =>
            {
                jwt.MapInboundClaims = false; // garder les noms courts (« sub », « permission »)
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jetons.Value.Emetteur,
                    ValidAudience = jetons.Value.Audience,
                    IssuerSigningKey = ServiceJetons.CreerCle(jetons.Value),
                    NameClaimType = "name",
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });
        services.AddAuthorization();
        return services;
    }

    /// <summary>
    /// À appeler une fois au démarrage : met la base à jour (migrations) puis crée le rôle Administrateur
    /// et, si la base n'a aucun compte, le premier administrateur (section « PremierAdministrateur »).
    /// </summary>
    public static async Task InitialiserEupfassAsync(this IServiceProvider services, IConfiguration configuration)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EupfassDbContext>();
        if (db.Database.IsRelational())
            await db.Database.MigrateAsync();

        await scope.ServiceProvider.GetRequiredService<ServiceInitialisation>().InitialiserAsync(
            configuration["PremierAdministrateur:Identifiant"],
            configuration["PremierAdministrateur:MotDePasse"]);
    }

    public static IEndpointRouteBuilder MapEupfassApi(this IEndpointRouteBuilder routes)
    {
        routes.MapEndpointsConnexion();
        routes.MapEndpointsProfil();
        routes.MapEndpointsSynchro();
        routes.MapEndpointsAdministration();
        routes.MapEndpointsPrestations();
        return routes;
    }
}
