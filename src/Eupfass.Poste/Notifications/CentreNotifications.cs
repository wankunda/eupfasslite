using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Poste.Notifications;

/// <summary>Gravité d'une notification (mêmes niveaux que la Suite).</summary>
public enum NiveauNotification { Info = 0, Rappel = 1, Alerte = 2, Erreur = 3 }

/// <summary>
/// Historique des notifications, consultable même hors ligne (LocalNotification de la Suite).
/// La base de la Lite est partagée par tous les comptes du poste : chaque notification porte donc son destinataire.
/// </summary>
public class NotificationLocale
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid IdUtilisateur { get; set; }
    public NiveauNotification Niveau { get; set; }
    public string Module { get; set; } = string.Empty;
    public string Titre { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;

    /// <summary>Adresse de l'écran à ouvrir au clic (ex. prestations/factures/...).</summary>
    public string? Lien { get; set; }

    /// <summary>Clé pour regrouper les événements nombreux, ou pour ne prévenir qu'une fois.</summary>
    public string? CleRegroupement { get; set; }

    /// <summary>Nombre d'événements regroupés dans cette notification.</summary>
    public int Nombre { get; set; } = 1;

    public DateTime CreeLe { get; set; } = DateTime.UtcNow;
    public DateTime ModifieLe { get; set; } = DateTime.UtcNow;
    public bool EstLue { get; set; }
}

/// <summary>
/// Affichage d'une bulle Windows (implémentée par l'application, voir Platforms/Windows/BullesWindowsNatives.cs).
/// Règle de la Suite : jamais de donnée sensible dans le texte, seulement un résumé.
/// </summary>
public interface IBullesWindows
{
    void Afficher(string titre, string texte);
}

/// <summary>Pas de bulle (tests, ou systèmes autres que Windows).</summary>
public sealed class AucuneBulle : IBullesWindows
{
    public void Afficher(string titre, string texte) { }
}

/// <summary>
/// Point unique pour notifier l'utilisateur, repris de la Suite (Fass.Client.Core/Notifications/CentreNotifications.cs) :
/// les modules ne parlent jamais directement à l'écran. Chaque notification est d'abord écrite dans l'historique
/// local du compte connecté, puis annoncée (événement <see cref="NotificationAjoutee"/> : toast et compteur de la cloche).
/// Un seul objet pour toute l'application (Singleton) : il ouvre la base dans son propre « scope » à chaque appel.
/// Les rappels, alertes et erreurs s'affichent aussi en bulle Windows, sauf si Paramètres › Notifications les coupe.
/// </summary>
public sealed class CentreNotifications(IServiceScopeFactory scopes, SessionPoste session, IBullesWindows bulles,
    StockageParametresLocaux parametres)
{
    /// <summary>Une notification LUE et plus touchée depuis ce nombre de jours est effacée (une fois par lancement).</summary>
    public const int JoursConservationLues = 90;

    private readonly HashSet<Guid> _dejaNettoyes = [];

    /// <summary>Levé à chaque nouvelle notification (depuis n'importe quel fil : un composant passe par InvokeAsync).</summary>
    public event Action<NotificationLocale>? NotificationAjoutee;

    /// <summary>Levé après « Tout marquer comme lu » (pour remettre à zéro le compteur de la cloche).</summary>
    public event Action? NotificationsLues;

    public async Task NotifierAsync(NiveauNotification niveau, string titre, string message,
        string module = "SOCLE", string? lien = null, string? cleRegroupement = null, CancellationToken ct = default)
    {
        if (session.Utilisateur is not { } utilisateur) return; // personne à prévenir

        var notification = Nouvelle(utilisateur.Id, niveau, titre, message, module, lien, cleRegroupement);
        using (var scope = scopes.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BaseLocale>();
            var existante = cleRegroupement is null ? null
                : await db.Notifications.FirstOrDefaultAsync(
                    n => n.IdUtilisateur == utilisateur.Id && n.CleRegroupement == cleRegroupement && !n.EstLue, ct);

            if (existante is not null)
            {
                // Regroupement : « 3 modifications refusées » plutôt que 3 notifications
                existante.Nombre++;
                existante.Niveau = niveau > existante.Niveau ? niveau : existante.Niveau;
                existante.Titre = notification.Titre;
                existante.Message = notification.Message;
                existante.ModifieLe = DateTime.UtcNow;
                notification = existante;
            }
            else
                db.Notifications.Add(notification);
            await db.SaveChangesAsync(ct);
        }
        NotificationAjoutee?.Invoke(notification);

        // Bulle Windows si le niveau le justifie (Rappel, Alerte, Erreur), comme la Suite
        if (niveau >= NiveauNotification.Rappel && parametres.Lire().BullesWindows)
            bulles.Afficher(notification.Titre,
                notification.Nombre > 1 ? $"{notification.Message} ({notification.Nombre})" : notification.Message);
    }

    /// <summary>
    /// Prévient UNE SEULE FOIS pour cette clé (lue ou non) : sert aux rappels recalculés après chaque synchronisation
    /// (« Facture affectée »...). Renvoie vrai si la notification a été créée.
    /// </summary>
    public async Task<bool> NotifierUneFoisAsync(string cle, NiveauNotification niveau, string titre, string message,
        string module, string? lien = null, CancellationToken ct = default)
    {
        if (session.Utilisateur is not { } utilisateur) return false;
        using (var scope = scopes.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BaseLocale>();
            if (await db.Notifications.AnyAsync(n => n.IdUtilisateur == utilisateur.Id && n.CleRegroupement == cle, ct))
                return false;
        }
        await NotifierAsync(niveau, titre, message, module, lien, cle, ct);
        return true;
    }

    public async Task<List<NotificationLocale>> ListerAsync(int nombre = 100, CancellationToken ct = default)
    {
        if (session.Utilisateur is not { } utilisateur) return [];
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BaseLocale>();
        await NettoyerUneFoisAsync(db, utilisateur.Id, ct);
        return await db.Notifications.AsNoTracking()
            .Where(n => n.IdUtilisateur == utilisateur.Id)
            .OrderByDescending(n => n.ModifieLe)
            .Take(nombre)
            .ToListAsync(ct);
    }

    public async Task<int> CompterNonLuesAsync(CancellationToken ct = default)
    {
        if (session.Utilisateur is not { } utilisateur) return 0;
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BaseLocale>();
        await NettoyerUneFoisAsync(db, utilisateur.Id, ct);
        return await db.Notifications.CountAsync(n => n.IdUtilisateur == utilisateur.Id && !n.EstLue, ct);
    }

    public async Task MarquerToutesLuesAsync(CancellationToken ct = default)
    {
        if (session.Utilisateur is not { } utilisateur) return;
        using (var scope = scopes.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BaseLocale>();
            await db.Notifications.Where(n => n.IdUtilisateur == utilisateur.Id && !n.EstLue)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.EstLue, true), ct);
        }
        NotificationsLues?.Invoke();
    }

    /// <summary>Supprime de ce poste les notifications déjà lues du compte. Renvoie le nombre supprimé.</summary>
    public async Task<int> SupprimerLuesAsync(CancellationToken ct = default)
    {
        if (session.Utilisateur is not { } utilisateur) return 0;
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BaseLocale>();
        // ExecuteDeleteAsync : un seul « DELETE ... WHERE » envoyé à la base, sans charger les lignes
        return await db.Notifications.Where(n => n.IdUtilisateur == utilisateur.Id && n.EstLue).ExecuteDeleteAsync(ct);
    }

    private async Task NettoyerUneFoisAsync(BaseLocale db, Guid idUtilisateur, CancellationToken ct)
    {
        lock (_dejaNettoyes)
            if (!_dejaNettoyes.Add(idUtilisateur)) return; // déjà fait depuis le lancement

        var limite = DateTime.UtcNow.AddDays(-JoursConservationLues);
        await db.Notifications.Where(n => n.IdUtilisateur == idUtilisateur && n.EstLue && n.ModifieLe < limite)
            .ExecuteDeleteAsync(ct);
    }

    private static NotificationLocale Nouvelle(Guid idUtilisateur, NiveauNotification niveau, string titre, string message,
        string module, string? lien, string? cle) => new()
    {
        IdUtilisateur = idUtilisateur,
        Niveau = niveau,
        Titre = Couper(titre, 150),
        Message = Couper(message, 500),
        Module = module,
        Lien = lien,
        CleRegroupement = cle
    };

    private static string Couper(string texte, int max) => texte.Length <= max ? texte : texte[..max];
}
