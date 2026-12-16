using Eupfass.Domaine.Prestations.Plaintes;

namespace Eupfass.Ui.Pages.Prestations.Plaintes;

/// <summary>Couleurs et petits textes du registre des plaintes, repris de la Suite (AffichageRegistres).</summary>
public static class AffichagePlaintes
{
    public static string ClasseStatut(StatutPlainte s) => s switch
    {
        StatutPlainte.Recue => "badge-info",
        StatutPlainte.EnCours => "badge-primary",
        StatutPlainte.ReponseDonnee => "badge-success",
        StatutPlainte.Escaladee => "badge-warning",
        StatutPlainte.Cloturee => "badge-secondary",
        _ => "badge-danger",
    };

    public static string ClasseGravite(GravitePlainte g) => g switch
    {
        GravitePlainte.Faible => "badge-secondary",
        GravitePlainte.Moyenne => "badge-info",
        GravitePlainte.Elevee => "badge-warning",
        _ => "badge-danger",
    };

    /// <summary>Une plainte saisie hors ligne n'a son numéro PL-AAAA-NNN qu'après la synchronisation.</summary>
    public static string Numero(Plainte p) => string.IsNullOrEmpty(p.Numero) ? "(numéro à la synchronisation)" : p.Numero;

    public static string Jour(DateOnly? d) => d?.ToString("dd/MM/yyyy") ?? "—";

    public static string OuiNon(bool? b) => b switch { true => "Oui", false => "Non", _ => "Pas encore connu" };

    public static DateTime? EnDateTime(DateOnly? d) => d?.ToDateTime(TimeOnly.MinValue);

    public static DateOnly? EnDateOnly(DateTime? d) => d is { } x ? DateOnly.FromDateTime(x) : null;
}
