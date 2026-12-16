using Eupfass.Poste;
using Eupfass.Ui;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Eupfass.Poste.Synchro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Eupfass.App;

public static class MauiProgram
{
    /// <summary>
    /// Adresse du serveur au premier lancement. On la change ensuite sur l'écran de connexion (« Adresse du serveur »),
    /// comme dans la Suite : elle est alors gardée dans parametres.json, dans le dossier de l'application.
    /// </summary>
    private const string AdresseServeurParDefaut = "https://localhost:7093/";

    public static MauiApp CreateMauiApp()
    {
        // Dates et nombres en français partout (« mercredi 16 décembre 2026 »), quelle que soit la langue de Windows
        var francais = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = francais;
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = francais;

        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        builder.Services.AddMauiBlazorWebView();

        // Toute la logique du poste (base locale, synchro, services des modules) en une ligne.
        // La base SQLite, chiffrée, est rangée dans le dossier de l'application de l'utilisateur Windows.
        var cheminBase = Path.Combine(FileSystem.AppDataDirectory, "eupfass-lite-chiffree.db");
        var cheminParametres = Path.Combine(FileSystem.AppDataDirectory, "parametres.json");
        builder.Services.AddEupfassPoste(cheminBase, LireOuCreerCleBase(), cheminParametres, AdresseServeurParDefaut);
        builder.Services.AddEupfassUi(); // toasts, fenêtre modale, questions (composants de la Suite)
#if WINDOWS
        // Bulles Windows des notifications (Paramètres › Notifications permet de les couper)
        builder.Services.AddSingleton<Eupfass.Poste.Notifications.IBullesWindows, Eupfass.App.WinUI.BullesWindowsNatives>();
#endif

#if DEBUG
        // Pour travailler sur les écrans sans serveur, décommenter la ligne suivante
        // (identifiant « dev », toutes les permissions, pas de synchro). Jamais en Release.
        // builder.Services.AddScoped<IAuthentification, AuthentificationDeveloppement>();
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();

        // Crée la base locale au premier lancement, puis la met à jour à chaque nouvelle version
        // de l'application (migrations EF Core rangées dans Eupfass.Poste/Donnees/Migrations).
        using (var scope = app.Services.CreateScope())
            scope.ServiceProvider.GetRequiredService<BaseLocale>().Database.Migrate();

        // Synchronisation automatique, comme la Suite : après la connexion, toutes les minutes, et 30 s après
        // le retour du réseau (Windows prévient l'application quand le réseau change).
        var planificateur = app.Services.GetRequiredService<PlanificateurSynchro>();
        planificateur.Demarrer();
        Connectivity.Current.ConnectivityChanged += (_, e) =>
            planificateur.SignalerReseau(e.NetworkAccess is not (NetworkAccess.None or NetworkAccess.Unknown)); // « Local » : serveur sur le réseau local

        return app;
    }

    /// <summary>
    /// La clé de la base locale : 32 octets aléatoires créés au premier lancement, puis gardés dans
    /// SecureStorage (sous Windows, protégé par le compte de l'utilisateur). Si on la perd, la base
    /// est illisible : il suffit alors de la supprimer, elle se reremplit à la synchronisation suivante
    /// (seules les opérations pas encore envoyées seraient perdues).
    /// </summary>
    private static string LireOuCreerCleBase()
    {
        const string nom = "eupfass-cle-base-locale";
        // Appelé une seule fois au démarrage : attendre le résultat ici est acceptable
        var cle = SecureStorage.Default.GetAsync(nom).GetAwaiter().GetResult();
        if (cle is null)
        {
            cle = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
            SecureStorage.Default.SetAsync(nom, cle).GetAwaiter().GetResult();
        }
        return cle;
    }
}
