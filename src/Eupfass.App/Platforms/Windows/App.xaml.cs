namespace Eupfass.App.WinUI;

/// <summary>Point d'entrée Windows : il se contente de démarrer MAUI.</summary>
public partial class App : MauiWinUIApplication
{
    public App() => InitializeComponent();

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
