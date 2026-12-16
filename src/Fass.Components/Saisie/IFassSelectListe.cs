using Microsoft.AspNetCore.Components;

namespace Fass.Components.Saisie
{
    /// <summary>
    /// Ce que la FassInputSelect offre à ses FassSelectOption, sans dépendre du type de valeur.
    /// Une option peut donc avoir un autre type que la liste : par exemple Value="@r.RoleId" (Guid)
    /// dans une liste liée à une chaîne. Sans cette interface, l'option (FassSelectOption&lt;Guid&gt;) ne
    /// trouvait pas sa liste (FassInputSelect&lt;string&gt;) et la liste restait vide.
    /// </summary>
    public interface IFassSelectListe
    {
        /// <summary>Clé texte d'une valeur (la même règle que pour la valeur de la liste).</summary>
        string FormaterCle(object? valeur);

        void Enregistrer(IFassSelectChoix option);

        void Retirer(IFassSelectChoix option);

        void OptionModifiee();
    }

    /// <summary>Un choix vu par la liste : sa valeur (de n'importe quel type) et son affichage.</summary>
    public interface IFassSelectChoix
    {
        object? ValeurBrute { get; }

        string? Text { get; }

        RenderFragment? ChildContent { get; }

        bool Disabled { get; }

        string? Group { get; }
    }
}
