namespace Fass.Components.Services
{
    /// <summary>
    /// Taille par défaut d'un composant affiché dans la modale (via DialogService.Show).
    /// Usage dans un fichier .razor : @attribute [ModalTaille(ModalSize.Small)]
    /// Sans attribut, la taille est Medium. Un appel Show(..., size) l'emporte sur l'attribut.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public sealed class ModalTailleAttribute : Attribute
    {
        public ModalTailleAttribute(ModalSize taille) => Taille = taille;

        public ModalSize Taille { get; }
    }
}
