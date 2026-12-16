using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Poste.Synchro;

/// <summary>Pourquoi une synchronisation a été lancée (mêmes déclencheurs que la Suite).</summary>
public enum DeclencheurSynchro { Connexion, Automatique, RetourReseau, Manuel }

/// <summary>Ce qu'a donné une synchronisation : le bilan si elle a abouti, sinon le message à afficher.</summary>
/// <param name="SessionExpiree">Le serveur ne reconnaît plus la session : il faut se reconnecter en ligne.</param>
public sealed record ResultatSynchro(bool Reussie, BilanSynchro? Bilan, string? Message, bool SessionExpiree = false)
{
    public static ResultatSynchro Echec(string message) => new(false, null, message);
}

/// <summary>
/// L'état du poste vu par les écrans (comme EtatApplication de la Suite) : en ligne ou non, synchro en cours,
/// dernière synchronisation réussie. Un seul objet pour toute l'application (Singleton).
/// </summary>
public sealed class EtatApplication
{
    public bool EnLigne { get; private set; } = true;
    public bool SynchroEnCours { get; private set; }
    public DateTime? DerniereSynchroReussie { get; private set; }

    /// <summary>Levé depuis un fil d'arrière-plan : un composant Blazor passe par InvokeAsync.</summary>
    public event Action? Changement;

    internal void DefinirConnexion(bool enLigne)
    {
        if (EnLigne == enLigne) return;
        EnLigne = enLigne;
        Changement?.Invoke();
    }

    internal void DefinirSynchro(bool enCours, DateTime? reussieLe = null)
    {
        SynchroEnCours = enCours;
        if (reussieLe is not null) DerniereSynchroReussie = reussieLe;
        Changement?.Invoke();
    }
}

/// <summary>
/// Déclencheurs de la synchronisation pendant que l'application est ouverte, repris de la Suite :
/// <list type="bullet">
/// <item>après la connexion (après 3 s, pour laisser l'accueil s'afficher) ;</item>
/// <item>au retour du réseau (après 30 s, pour ignorer les coupures brèves) ;</item>
/// <item>la routine : toutes les minutes, une passe en arrière-plan (la synchro de la Lite est incrémentale :
///       elle n'envoie que la file d'attente et ne reçoit que les changements depuis la dernière version) ;</item>
/// <item>le bouton « Synchroniser maintenant ».</item>
/// </list>
/// Hors ligne, rien n'est perdu : le travail reste dans la file d'attente et part au retour du réseau.
/// </summary>
public sealed class PlanificateurSynchro(IServiceScopeFactory scopes, SessionPoste session, EtatApplication etat,
    Notifications.CentreNotifications notifications, TimeProvider horloge)
    : IDisposable
{
    internal static TimeSpan DelaiPremiereSynchro { get; set; } = TimeSpan.FromSeconds(3);
    internal static TimeSpan AttenteRetourReseau { get; set; } = TimeSpan.FromSeconds(30);
    internal static TimeSpan PeriodeRoutine { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>L'historique ne garde que les derniers passages.</summary>
    public const int TailleHistorique = 100;

    private readonly SemaphoreSlim _uneALaFois = new(1, 1);
    private readonly CancellationTokenSource _arret = new();
    private CancellationTokenSource? _retourReseau;
    private bool _demarre;

    /// <summary>Levé à la fin de chaque synchronisation (pour rafraîchir les écrans).</summary>
    public event Action<ResultatSynchro>? SynchroTerminee;

    /// <summary>Levé quand une synchronisation a apporté des données : les listes peuvent se recharger.</summary>
    public event Action? DonneesRecues;

    /// <summary>Appelé une fois au lancement de l'application (MauiProgram).</summary>
    public void Demarrer()
    {
        if (_demarre) return;
        _demarre = true;
        session.AChange += SurChangementSession;
        _ = BoucleRoutineAsync(_arret.Token);
    }

    /// <summary>
    /// Le réseau du PC a changé (MAUI le signale). Au retour, on attend 30 s qu'il soit stable avant de synchroniser.
    /// </summary>
    public void SignalerReseau(bool disponible)
    {
        _retourReseau?.Cancel();
        if (!disponible)
        {
            etat.DefinirConnexion(false);
            return;
        }
        _retourReseau = new CancellationTokenSource();
        var jeton = _retourReseau.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(AttenteRetourReseau, jeton);
                if (session.EstConnecte)
                    await SynchroniserAsync(DeclencheurSynchro.RetourReseau);
            }
            catch (TaskCanceledException) { }
        });
    }

    /// <summary>Synchronise tout de suite. Si une synchronisation tourne déjà, on n'en lance pas une deuxième.</summary>
    public async Task<ResultatSynchro> SynchroniserAsync(DeclencheurSynchro declencheur, CancellationToken ct = default)
    {
        if (!session.EstConnecte)
            return ResultatSynchro.Echec("Connectez-vous pour synchroniser.");
        if (!await _uneALaFois.WaitAsync(0, ct))
            return ResultatSynchro.Echec("Une synchronisation est déjà en cours.");

        var debut = horloge.GetUtcNow().UtcDateTime;
        var etaitEnLigne = etat.EnLigne;
        etat.DefinirSynchro(true);
        ResultatSynchro resultat;
        try
        {
            // Task.Run : les écritures SQLite se font sur un fil d'arrière-plan, l'écran reste fluide (comme la Suite)
            resultat = await Task.Run(() => PasseAsync(ct), ct);
        }
        finally
        {
            _uneALaFois.Release();
        }

        etat.DefinirSynchro(false, resultat.Reussie ? horloge.GetUtcNow().UtcDateTime : null);
        // La routine des minutes « vides » ne remplit pas l'historique ; une coupure n'y est notée qu'une fois
        var aNoter = declencheur != DeclencheurSynchro.Automatique
                     || resultat.Bilan is { } b && (b.Envoyees + b.Refusees + b.Recues) > 0
                     || !resultat.Reussie && etaitEnLigne;
        if (aNoter)
            await NoterAsync(debut, declencheur, resultat, ct);

        await NotifierAsync(resultat, ct);
        SynchroTerminee?.Invoke(resultat);
        if (resultat.Bilan?.Recues > 0)
            DonneesRecues?.Invoke();
        return resultat;
    }

    /// <summary>
    /// Comme le MoteurSynchro de la Suite : les modifications refusées et la reconnexion nécessaire deviennent
    /// des notifications, puis les rappels des modules sont recalculés avec les données reçues.
    /// </summary>
    private async Task NotifierAsync(ResultatSynchro resultat, CancellationToken ct)
    {
        try
        {
            if (resultat.Bilan is { Refusees: > 0 } bilan)
                await notifications.NotifierAsync(Notifications.NiveauNotification.Alerte, "Modifications refusées",
                    $"{bilan.Refusees} modification(s) refusée(s) par le serveur : ouvrez l'écran Synchronisation.",
                    lien: "synchronisation", cleRegroupement: "synchro.refusees", ct: ct);
            else if (resultat.SessionExpiree)
                await notifications.NotifierAsync(Notifications.NiveauNotification.Rappel, "Reconnexion nécessaire",
                    resultat.Message ?? "Reconnectez-vous avec le réseau pour synchroniser.",
                    cleRegroupement: "synchro.reconnexion", ct: ct);

            if (resultat.Reussie)
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<Notifications.RappelsPoste>().VerifierAsync(ct);
                await NotifierDemandesMotDePasseAsync(scope.ServiceProvider, ct);
            }
        }
        catch (Exception)
        {
            // Une notification manquée ne doit jamais faire échouer la synchronisation
        }
    }

    /// <summary>
    /// Comme la Suite : les administrateurs des comptes sont prévenus de chaque demande « Mot de passe oublié »
    /// (une notification par demande). Les demandes ne sont que sur le serveur : on les lit en ligne.
    /// </summary>
    private async Task NotifierDemandesMotDePasseAsync(IServiceProvider services, CancellationToken ct)
    {
        if (!session.APermission(Domaine.Administration.CatalogueDroits.Admin.ReinitialiserMotDePasse)) return;
        var demandes = await services.GetRequiredService<Modules.Administration.ClientAdministration>().DemandesMotDePasseAsync();
        foreach (var d in demandes.Valeur ?? [])
            await notifications.NotifierUneFoisAsync($"mdp.demande.{d.Id:N}", Notifications.NiveauNotification.Alerte,
                "Mot de passe oublié",
                $"{(string.IsNullOrWhiteSpace(d.NomComplet) ? d.NomUtilisateur : d.NomComplet)} ({d.NomUtilisateur}) demande un mot de passe provisoire.",
                "ADMIN", "administration/comptes", ct);
    }

    /// <summary>Les derniers passages, le plus récent d'abord (panneau « Historique »).</summary>
    public async Task<IReadOnlyList<PassageSynchro>> HistoriqueAsync(CancellationToken ct = default)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BaseLocale>();
        return await db.PassagesSynchro.AsNoTracking().OrderByDescending(p => p.Debut).Take(TailleHistorique).ToListAsync(ct);
    }

    private async Task<ResultatSynchro> PasseAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        try
        {
            var bilan = await scope.ServiceProvider.GetRequiredService<MoteurSynchro>().SynchroniserAsync(ct);
            etat.DefinirConnexion(true);
            var message = bilan.Refusees == 0
                ? $"{bilan.Envoyees} envoi(s), {bilan.Recues} changement(s) reçu(s)."
                : $"{bilan.Refusees} opération(s) refusée(s) par le serveur : voir l'écran Synchronisation.";
            return new ResultatSynchro(true, bilan, message);
        }
        catch (SessionExpireeException e)
        {
            // Le serveur répond mais ne reconnaît plus la session (compte désactivé, poste retiré, jeton trop ancien)
            etat.DefinirConnexion(true);
            return new ResultatSynchro(false, null, e.Message, SessionExpiree: true);
        }
        catch (HttpRequestException)
        {
            etat.DefinirConnexion(false);
            return ResultatSynchro.Echec("Serveur injoignable. Votre travail est gardé sur ce poste ; il partira au retour du réseau.");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            etat.DefinirConnexion(false);
            return ResultatSynchro.Echec("Le serveur ne répond pas (délai dépassé). Votre travail est gardé sur ce poste.");
        }
    }

    private async Task NoterAsync(DateTime debut, DeclencheurSynchro declencheur, ResultatSynchro resultat, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BaseLocale>();
        db.PassagesSynchro.Add(new PassageSynchro
        {
            Debut = debut,
            Declencheur = declencheur.ToString(),
            Reussi = resultat.Reussie && resultat.Bilan?.Refusees == 0,
            Message = resultat.Message,
            NbEnvoyees = resultat.Bilan?.Envoyees ?? 0,
            NbRefusees = resultat.Bilan?.Refusees ?? 0,
            NbRecues = resultat.Bilan?.Recues ?? 0
        });
        await db.SaveChangesAsync(ct);

        // On ne garde que les derniers passages
        var anciens = await db.PassagesSynchro.OrderByDescending(p => p.Debut).Skip(TailleHistorique).ToListAsync(ct);
        if (anciens.Count > 0)
        {
            db.PassagesSynchro.RemoveRange(anciens);
            await db.SaveChangesAsync(ct);
        }
    }

    // Connexion ouverte : première synchronisation, après un petit délai
    private void SurChangementSession()
    {
        if (!session.EstConnecte) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(DelaiPremiereSynchro, _arret.Token);
                if (session.EstConnecte)
                    await SynchroniserAsync(DeclencheurSynchro.Connexion);
            }
            catch (TaskCanceledException) { }
        });
    }

    private async Task BoucleRoutineAsync(CancellationToken arret)
    {
        using var minuterie = new PeriodicTimer(PeriodeRoutine);
        try
        {
            while (await minuterie.WaitForNextTickAsync(arret))
            {
                // Pas de session ou une synchronisation déjà en cours : on attend le tour suivant.
                // Hors ligne, la routine réessaie aussi : c'est elle qui voit revenir le serveur.
                if (session.EstConnecte && !etat.SynchroEnCours)
                    await SynchroniserAsync(DeclencheurSynchro.Automatique);
            }
        }
        catch (OperationCanceledException) { }
    }

    public void Dispose()
    {
        if (_arret.IsCancellationRequested) return; // déjà arrêté
        session.AChange -= SurChangementSession;
        _retourReseau?.Cancel();
        _arret.Cancel();
    }
}
