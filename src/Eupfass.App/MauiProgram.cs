using Eupfass.Poste;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Microsoft.EntityFrameworkCore;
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

        return app;
    }
}
