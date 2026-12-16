using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Performances;
using Eupfass.Domaine.Prestations.Enquetes;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Missions;
using Eupfass.Domaine.Prestations.Plaintes;
using Eupfass.Domaine.Presence;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Modules.Administration;
using Eupfass.Poste.Modules.Prestations;
using Eupfass.Poste.Session;
using Eupfass.Poste.Synchro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Eupfass.Poste;

/// <summary>Le « branchement » du poste. L'application MAUI n'appelle que <c>AddEupfassPoste(...)</c>.</summary>
public static class PosteExtensions
{
    /// <param name="cleBase">La clé qui chiffre la base locale (SQLCipher). Tirée au hasard une seule fois
    /// et rangée dans le coffre de Windows par l'application (voir MauiProgram.cs), jamais dans le code.</param>
    /// <param name="cheminParametres">Le fichier parametres.json du poste (adresse du serveur, « Se souvenir de moi »).</param>
    /// <param name="adresseParDefaut">L'adresse du serveur tant que personne n'en a saisi une autre sur l'écran de connexion.</param>
    public static IServiceCollection AddEupfassPoste(this IServiceCollection services, string cheminBase, string cleBase,
        string cheminParametres, string adresseParDefaut)
    {
        var chaine = ChaineConnexionChiffree(cheminBase, cleBase);
        services.AddDbContext<BaseLocale>(options => options.UseSqlite(chaine));
        services.AddSingleton(new StockageParametresLocaux(cheminParametres, adresseParDefaut));

        // L'adresse est relue à chaque création d'un client : une adresse enregistrée sur l'écran de connexion
        // sert tout de suite, sans redémarrer. ConnexionChiffreeHandler refuse un « http:// » qui n'est pas local.
        services.AddTransient<ConnexionChiffreeHandler>();
        services.AddHttpClient<ClientSynchro>((sp, http) => http.BaseAddress = sp.GetRequiredService<StockageParametresLocaux>().Adresse())
            .AddHttpMessageHandler<ConnexionChiffreeHandler>();
        services.AddHttpClient<ClientAdministration>((sp, http) => http.BaseAddress = sp.GetRequiredService<StockageParametresLocaux>().Adresse())
            .AddHttpMessageHandler<ConnexionChiffreeHandler>();
        services.AddHttpClient<ClientConnexion>((sp, http) =>
        {
            http.BaseAddress = sp.GetRequiredService<StockageParametresLocaux>().Adresse();
            http.Timeout = TimeSpan.FromSeconds(15); // ne pas faire attendre l'écran de connexion trop longtemps
        }).AddHttpMessageHandler<ConnexionChiffreeHandler>();
        return services.AddEupfassPosteSansBase();
    }

    /// <summary>
    /// « Password » : avec SQLCipher, Microsoft.Data.Sqlite s'en sert comme clé de chiffrement.
    /// Sans la clé, le fichier n'est qu'une suite d'octets illisibles.
    /// </summary>
    public static string ChaineConnexionChiffree(string cheminBase, string cleBase)
    {
        if (string.IsNullOrWhiteSpace(cleBase))
            throw new ArgumentException("La base locale doit être chiffrée : clé absente.", nameof(cleBase));
        return new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = cheminBase, Password = cleBase }.ToString();
    }

    /// <summary>Tout sauf la base et le réseau : utile aux tests.</summary>
    public static IServiceCollection AddEupfassPosteSansBase(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        // Réglages du poste : en mémoire seulement si AddEupfassPoste ne les a pas déjà branchés sur un fichier (tests)
        services.TryAddSingleton(new StockageParametresLocaux(null, "https://localhost:7093/"));

        // Connexion : une seule session et un seul badge pour toute l'application
        services.AddSingleton<SessionPoste>();
        services.AddSingleton<JetonsSession>();
        services.AddScoped<IdentitePoste>();
        services.AddScoped<FournisseurBadge>();
        services.AddScoped<ServiceMotDePasse>();
        services.AddScoped<IAuthentification, AuthentificationServeur>();

        services.AddScoped<MoteurSynchro>();
        services.AddSingleton<EtatApplication>();
        services.TryAddSingleton<Notifications.IBullesWindows, Notifications.AucuneBulle>(); // l'application Windows met la sienne
        services.AddSingleton<Notifications.CentreNotifications>();
        services.AddScoped<Notifications.RappelsPoste>();
        services.AddSingleton<PlanificateurSynchro>(); // synchronisation automatique (connexion, retour du réseau, routine)
        services.AddScoped<ServiceFacturesPoste>();
        services.AddScoped<ImportFacturesPoste>();
        services.AddScoped<DocumentsFacturesPoste>();
        services.AddScoped<ServiceContratsPoste>();
        services.AddScoped<ServiceMissionsPoste>();
        services.AddScoped<ServicePerformancePoste>();
        services.AddScoped<ServicePlaintesPoste>();
        services.AddScoped<TableauDeBordAchatPoste>();
        services.AddScoped<ServiceEnquetesPoste>();
        services.AddScoped<Eupfass.Poste.Modules.Presence.ServicePresencePoste>();
        services.AddScoped<Eupfass.Poste.Modules.Presence.ServiceRegistrePoste>();
        services.AddScoped<Eupfass.Poste.Modules.Presence.ServiceGardePoste>();
        services.AddSingleton<Modules.DossierFichiers>();
        services.AddScoped<ServiceSoclePoste>();
        services.AddScoped<ImportSocle>();
        services.AddScoped<ServiceParametragePoste>();
        services.AddScoped<ImportHistoriquePoste>();

        // Une ligne par table reçue du serveur (mêmes tables que ServeurExtensions)
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Bailleur>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Projet>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<ZoneSante>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Structure>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Succursale>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Fonction>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Agent>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Facture>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Dossier>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Pointage>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Absence>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Sortie>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Visite>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<GardePlanifiee>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<ArbitrageJournee>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Mission>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<ParticipantMission>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Contrat>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Tarif>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Avenant>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<PaiementMensualite>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Indicateur>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<PalierPerformance>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<ValeurIndicateur>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<EvaluationPerformance>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Questionnaire>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Echantillon>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<FicheEnquete>>();
        services.AddScoped<IAppliqueurChangement, AppliqueurChangement<Plainte>>();
        return services;
    }
}
