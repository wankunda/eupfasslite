using Eupfass.Domaine.Prestations.Contrats;

namespace Eupfass.Ui.Pages.Prestations.Contrats;

/// <summary>Couleurs des écrans du suivi de contrats, reprises de la Suite (AffichageContrats).</summary>
public static class AffichageContrats
{
    public static string BadgeAlerte(AlerteContrat alerte) => alerte switch
    {
        AlerteContrat.FactureApresFin or AlerteContrat.Depasse => "badge-danger",
        AlerteContrat.Seuil80 => "badge-warning",
        AlerteContrat.FinProche => "badge-info",
        _ => "badge-success",
    };

    /// <summary>Couleur de la barre de consommation : verte, orange à partir de 80 %, rouge au-delà de 100 %.</summary>
    public static string ClasseBarre(decimal taux) => taux > 100 ? "barre-danger" : taux >= ReglesContrats.SeuilAlerte ? "barre-warning" : "barre-ok";
}
