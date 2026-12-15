using Eupfass.Poste;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Microsoft.Extensions.Logging;

namespace Eupfass.App;

public static class MauiProgram
{
    /// <summary>Adresse du serveur. À déplacer plus tard dans un écran Paramètres.</summary>
    private static readonly Uri AdresseServeur = new("https://localhost:7001/");

    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        builder.Services.AddMauiBlazorWebView();

        // Toute la logique du poste (base locale, synchro, services des modules) en une ligne.
        // La base SQLite est rangée dans le dossier de l'application de l'utilisateur Windows.
        var cheminBase = Path.Combine(FileSystem.AppDataDirectory, "eupfass-lite.db");
        builder.Services.AddEupfassPoste(cheminBase, AdresseServeur);

#if DEBUG
        // Connexion de développement (identifiant « dev ») : absente des versions publiées (Release)
        builder.Services.AddSingleton<IAuthentification, AuthentificationDeveloppement>();
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();

        // Squelette : crée la base locale si elle n'existe pas encore.
        // Lot suivant : la remplacer par des migrations EF Core (db.Database.Migrate()).
        using (var scope = app.Services.CreateScope())
            scope.ServiceProvider.GetRequiredService<BaseLocale>().Database.EnsureCreated();

        return app;
    }
}
