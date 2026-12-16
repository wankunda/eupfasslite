namespace Fass.Components;

/// <summary>
/// Service pour gérer les notifications Toast.
/// Les toasts s'affichent par lots : au plus <see cref="NombreMaxVisibles"/> (15) à l'écran en même temps.
/// Les suivants attendent dans une file (premier arrivé, premier affiché) et prennent la place
/// de chaque toast qui se ferme (fin de son délai ou clic sur la croix).
/// </summary>
public class ToastService
{
    /// <summary>Nombre de toasts affichés en même temps (taille d'un lot).</summary>
    public const int NombreMaxVisibles = 15;

    // Toasts à l'écran (au plus NombreMaxVisibles)
    private readonly List<ToastMessage> _messages = new();

    // Toasts en attente d'une place libre, dans leur ordre d'arrivée
    private readonly Queue<ToastMessage> _enAttente = new();

    // Le délai de fermeture tourne sur un autre fil (Task.Run) que l'écran :
    // ce verrou évite que deux fils modifient les listes en même temps.
    private readonly object _verrou = new();

    /// <summary>
    /// Événement déclenché lors d'un changement dans les messages
    /// </summary>
    public event Action? OnChange;

    /// <summary>
    /// Liste des messages actuellement affichés (au plus 15)
    /// </summary>
    public IReadOnlyList<ToastMessage> Messages
    {
        get { lock (_verrou) return _messages.ToArray(); }
    }

    /// <summary>
    /// Nombre de toasts qui attendent une place à l'écran
    /// </summary>
    public int NombreEnAttente
    {
        get { lock (_verrou) return _enAttente.Count; }
    }

    /// <summary>
    /// Affiche un toast de succès
    /// </summary>
    public void ShowSuccess(string message, string? title = null, int duration = 3000)
    {
        Show(message, ToastType.Success, title, duration);
    }

    /// <summary>
    /// Affiche un toast d'erreur
    /// </summary>
    public void ShowError(string message, string? title = null, int duration = 5000)
    {
        Show(message, ToastType.Error, title, duration);
    }

    /// <summary>
    /// Affiche un toast d'avertissement
    /// </summary>
    public void ShowWarning(string message, string? title = null, int duration = 4000)
    {
        Show(message, ToastType.Warning, title, duration);
    }

    /// <summary>
    /// Affiche un toast d'information
    /// </summary>
    public void ShowInfo(string message, string? title = null, int duration = 3000)
    {
        Show(message, ToastType.Info, title, duration);
    }

    /// <summary>
    /// Affiche un toast personnalisé (ou le met en attente si 15 toasts sont déjà à l'écran)
    /// </summary>
    public void Show(string message, ToastType type = ToastType.Info, string? title = null, int duration = 3000)
    {
        var toast = new ToastMessage
        {
            Id = Guid.NewGuid(),
            Message = message,
            Type = type,
            Title = title,
            Duration = duration,
            CreatedAt = DateTime.Now
        };

        bool affiche;
        lock (_verrou)
        {
            affiche = _messages.Count < NombreMaxVisibles;
            if (affiche)
                _messages.Add(toast);
            else
                _enAttente.Enqueue(toast); // il attendra qu'une place se libère
        }

        // Le délai ne démarre qu'au moment où le toast est réellement visible :
        // un toast sorti de la file reste donc affiché toute sa durée.
        if (affiche)
            DemarrerDelai(toast);

        NotifyStateChanged();
    }

    /// <summary>
    /// Supprime un toast affiché par son ID et fait monter le suivant de la file
    /// </summary>
    public void Remove(Guid id)
    {
        ToastMessage? suivant = null;
        lock (_verrou)
        {
            var message = _messages.FirstOrDefault(m => m.Id == id);
            if (message == null)
                return; // déjà fermé (clic sur la croix puis fin du délai, par exemple)

            _messages.Remove(message);

            // Une place vient de se libérer : le plus ancien toast en attente la prend
            if (_enAttente.Count > 0)
            {
                suivant = _enAttente.Dequeue();
                _messages.Add(suivant);
            }
        }

        if (suivant != null)
            DemarrerDelai(suivant);

        NotifyStateChanged();
    }

    /// <summary>
    /// Supprime tous les toasts (affichés et en attente)
    /// </summary>
    public void Clear()
    {
        lock (_verrou)
        {
            _messages.Clear();
            _enAttente.Clear();
        }
        NotifyStateChanged();
    }

    // Fermeture automatique après la durée du toast (0 = reste jusqu'au clic sur la croix)
    private void DemarrerDelai(ToastMessage toast)
    {
        if (toast.Duration <= 0)
            return;

        _ = Task.Run(async () =>
        {
            await Task.Delay(toast.Duration);
            Remove(toast.Id);
        });
    }

    private void NotifyStateChanged() => OnChange?.Invoke();
}

/// <summary>
/// Message toast
/// </summary>
public class ToastMessage
{
    public Guid Id { get; set; }
    public required string Message { get; set; }
    public ToastType Type { get; set; }
    public string? Title { get; set; }
    public int Duration { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Type de toast
/// </summary>
public enum ToastType
{
    Success,
    Error,
    Warning,
    Info
}
