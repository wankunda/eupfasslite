using Eupfass.Poste.Notifications;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace Eupfass.App.WinUI;

/// <summary>
/// Les bulles Windows (centre de notifications), comme ToastWindowsNatif de la Suite, mais avec l'API
/// « AppNotificationManager » du Windows App SDK que MAUI utilise déjà : pas de registre à remplir à la main.
/// Si Windows refuse (réglage du PC, session sans bureau...), on continue sans bulle :
/// la notification reste dans l'application (cloche et page Notifications).
/// </summary>
public sealed class BullesWindowsNatives : IBullesWindows
{
    private readonly bool _disponible;

    public BullesWindowsNatives()
    {
        try
        {
            // Un clic sur la bulle pendant que l'application tourne : rien de spécial, la page Notifications garde tout.
            // (L'abonnement doit précéder Register, sinon Windows relance un second exemplaire de l'application.)
            AppNotificationManager.Default.NotificationInvoked += (_, _) => { };
            AppNotificationManager.Default.Register();
            _disponible = true;
        }
        catch (Exception)
        {
            _disponible = false;
        }
    }

    public void Afficher(string titre, string texte)
    {
        if (!_disponible) return;
        try
        {
            // AddText s'occupe d'« échapper » les caractères spéciaux (< > &)
            var bulle = new AppNotificationBuilder().AddText(titre).AddText(texte).BuildNotification();
            AppNotificationManager.Default.Show(bulle);
        }
        catch (Exception)
        {
            // Bulle refusée : la notification reste visible dans l'application
        }
    }
}
