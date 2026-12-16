namespace Fass.Components.Shared;

/// <summary>Couleur d'un FassButton (correspond aux classes btn-primary, btn-success… de Style.css).</summary>
public enum ButtonVariant
{
    Primary,
    Secondary,
    Success,
    Danger,
    Warning,
    Info,
    Dark,
    White,
    /// <summary>Bouton qui ressemble à un lien (btn-link).</summary>
    Link,
    /// <summary>Bouton « verre » translucide (btn-liquid).</summary>
    Liquid
}

/// <summary>Aspect d'un FassButton : plein, contour seul, ou texte seul.</summary>
public enum ButtonAppearance
{
    Filled,
    Outline,
    Text
}

/// <summary>Taille d'un FassButton.</summary>
public enum ButtonSize
{
    Small,
    Normal,
    Medium,
    Large
}

/// <summary>Côté où s'affiche une info-bulle (FassTooltip, ou paramètre TooltipPosition d'un FassButton).</summary>
public enum PositionInfoBulle
{
    /// <summary>Au-dessus de l'élément (par défaut).</summary>
    Haut,
    /// <summary>En dessous de l'élément.</summary>
    Bas,
    /// <summary>À gauche de l'élément.</summary>
    Gauche,
    /// <summary>À droite de l'élément.</summary>
    Droite
}
