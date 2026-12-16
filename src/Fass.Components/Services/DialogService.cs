using Microsoft.AspNetCore.Components;

namespace Fass.Components.Services
{
    public class DialogService
    {
        public event Action? OnChange;
        public bool IsVisible { get; private set; }
        public string Title { get; private set; } = string.Empty;
        public Type? ContentType { get; private set; }
        public Dictionary<string, object>? Parameters { get; private set; }
        public ModalSize Size { get; private set; } = ModalSize.Medium;

        public void Show<T>(string title, Dictionary<string, object>? parameters = null, ModalSize? size = null) where T : IComponent
        {
            Title = title;
            ContentType = typeof(T);
            Parameters = parameters;
            // Taille demandée à l'appel, sinon celle déclarée par le composant ([ModalTaille]), sinon Medium.
            Size = size ?? TailleDuComposant(typeof(T));
            IsVisible = true;
            NotifyStateChanged();
        }

        public void Close()
        {
            IsVisible = false;
            ContentType = null;
            Parameters = null;
            Size = ModalSize.Medium;
            NotifyStateChanged();
        }

        private static ModalSize TailleDuComposant(Type type)
            => type.GetCustomAttributes(typeof(ModalTailleAttribute), true).FirstOrDefault() is ModalTailleAttribute a
                ? a.Taille
                : ModalSize.Medium;

        private void NotifyStateChanged() => OnChange?.Invoke();
    }

    /// <summary>
    /// Helper pour permettre la syntaxe DialogService<T>.Show()
    /// Note: Cela nécessite tout de même l'instance injectée. 
    /// Pour respecter strictement la demande, on pourrait utiliser un wrapper.
    /// </summary>
    public class DialogService<T> where T : IComponent
    {
        private readonly DialogService _dialogService;

        public DialogService(DialogService dialogService)
        {
            _dialogService = dialogService;
        }

        public void Show(string title, Dictionary<string, object>? parameters = null, ModalSize? size = null)
        {
            _dialogService.Show<T>(title, parameters, size);
        }
    }
}
