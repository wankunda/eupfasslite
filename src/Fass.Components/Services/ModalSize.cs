namespace Fass.Components.Services
{
    /// <summary>
    /// Taille d'une fenêtre modale. Chaque valeur correspond à une classe CSS
    /// (modal-sm, modal-md, modal-lg, modal-xl, modal-full) définie dans Style.css.
    /// </summary>
    public enum ModalSize
    {
        /// <summary>Petite fenêtre (560 px) : confirmation, formulaire court.</summary>
        Small,
        /// <summary>Taille par défaut (900 px) : apparence historique des modales.</summary>
        Medium,
        /// <summary>Grande fenêtre (1100 px) : formulaire à plusieurs colonnes.</summary>
        Large,
        /// <summary>Très grande fenêtre (1300 px) : tableaux ou fiches détaillées.</summary>
        ExtraLarge,
        /// <summary>Quasi plein écran (96 % de l'écran).</summary>
        Full
    }

    public static class ModalSizeExtensions
    {
        /// <summary>Retourne la classe CSS associée à la taille.</summary>
        public static string ToCssClass(this ModalSize size) => size switch
        {
            ModalSize.Small => "modal-sm",
            ModalSize.Large => "modal-lg",
            ModalSize.ExtraLarge => "modal-xl",
            ModalSize.Full => "modal-full",
            _ => "modal-md"
        };
    }
}
