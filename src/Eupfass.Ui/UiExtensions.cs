using Fass.Components;
using Fass.Components.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Ui;

/// <summary>Les services des écrans, enregistrés comme dans la Suite (Fass.App/MauiProgram.cs).</summary>
public static class UiExtensions
{
    public static IServiceCollection AddEupfassUi(this IServiceCollection services)
    {
        // Messages en bas de l'écran : Toasts.ShowSuccess("Enregistré", "Agent")
        services.AddSingleton<ToastService>();
        // Fenêtre modale (<Modal /> placé dans CadreModule) : Dialogue.Show<Composant>("Titre", paramètres)
        services.AddSingleton<DialogService>();
        // Question oui / non (<MessageBox /> placé dans CadreModule)
        services.AddSingleton<MessageBoxService>();
        return services;
    }
}
