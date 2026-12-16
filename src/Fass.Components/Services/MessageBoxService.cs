namespace Fass.Components;

/// <summary>
/// Service pour gérer les boîtes de dialogue de message
/// </summary>
public class MessageBoxService
{
    private MessageBoxOptions? _currentMessage;

    /// <summary>
    /// Événement déclenché lors d'un changement de message
    /// </summary>
    public event Action? OnShow;
    public event Action? OnHide;

    /// <summary>
    /// Message actuellement affiché
    /// </summary>
    public MessageBoxOptions? CurrentMessage => _currentMessage;

    /// <summary>
    /// Affiche une boîte de dialogue de confirmation
    /// </summary>
    public Task<bool> ShowConfirmAsync(string message, string? title = null)
    {
        return ShowAsync(message, MessageBoxType.Confirm, title);
    }

    /// <summary>
    /// Affiche une boîte de dialogue d'alerte
    /// </summary>
    public Task<bool> ShowAlertAsync(string message, string? title = null)
    {
        return ShowAsync(message, MessageBoxType.Alert, title);
    }

    /// <summary>
    /// Affiche une boîte de dialogue d'information
    /// </summary>
    public Task<bool> ShowInfoAsync(string message, string? title = null)
    {
        return ShowAsync(message, MessageBoxType.Info, title);
    }

    /// <summary>
    /// Affiche une boîte de dialogue d'avertissement
    /// </summary>
    public Task<bool> ShowWarningAsync(string message, string? title = null)
    {
        return ShowAsync(message, MessageBoxType.Warning, title);
    }

    /// <summary>
    /// Affiche une boîte de dialogue d'erreur
    /// </summary>
    public Task<bool> ShowErrorAsync(string message, string? title = null)
    {
        return ShowAsync(message, MessageBoxType.Error, title);
    }

    /// <summary>
    /// Affiche une boîte de dialogue personnalisée
    /// </summary>
    public Task<bool> ShowAsync(
        string message,
        MessageBoxType type = MessageBoxType.Info,
        string? title = null,
        string? confirmText = null,
        string? cancelText = null)
    {
        var tcs = new TaskCompletionSource<bool>();

        _currentMessage = new MessageBoxOptions
        {
            Message = message,
            Type = type,
            Title = title ?? GetDefaultTitle(type),
            ConfirmText = confirmText ?? GetDefaultConfirmText(type),
            CancelText = cancelText ?? "Annuler",
            TaskCompletionSource = tcs
        };

        OnShow?.Invoke();
        return tcs.Task;
    }

    /// <summary>
    /// Ferme la boîte de dialogue avec un résultat
    /// </summary>
    public void Close(bool result)
    {
        if (_currentMessage != null)
        {
            _currentMessage.TaskCompletionSource.SetResult(result);
            _currentMessage = null;
            OnHide?.Invoke();
        }
    }

    /// <summary>
    /// Ferme la boîte de dialogue (équivalent à annuler)
    /// </summary>
    public void Hide()
    {
        Close(false);
    }

    private static string GetDefaultTitle(MessageBoxType type) => type switch
    {
        MessageBoxType.Confirm => "Confirmation",
        MessageBoxType.Alert => "Alerte",
        MessageBoxType.Info => "Information",
        MessageBoxType.Warning => "Avertissement",
        MessageBoxType.Error => "Erreur",
        _ => "Message"
    };

    private static string GetDefaultConfirmText(MessageBoxType type) => type switch
    {
        MessageBoxType.Confirm => "Confirmer",
        MessageBoxType.Alert => "OK",
        MessageBoxType.Info => "OK",
        MessageBoxType.Warning => "OK",
        MessageBoxType.Error => "OK",
        _ => "OK"
    };
}

/// <summary>
/// Options de la boîte de dialogue
/// </summary>
public class MessageBoxOptions
{
    public required string Message { get; set; }
    public MessageBoxType Type { get; set; }
    public required string Title { get; set; }
    public required string ConfirmText { get; set; }
    public required string CancelText { get; set; }
    public required TaskCompletionSource<bool> TaskCompletionSource { get; set; }
}

/// <summary>
/// Type de boîte de dialogue
/// </summary>
public enum MessageBoxType
{
    Confirm,
    Alert,
    Info,
    Warning,
    Error
}
