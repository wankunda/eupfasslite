using Eupfass.Domaine.Prestations.Missions;

namespace Eupfass.Ui.Pages.Prestations.Missions;

/// <summary>Couleurs et textes des écrans de missions, repris de la Suite (AffichageMissions).</summary>
public static class AffichageMissions
{
    public static string BadgeStatut(StatutMission statut) => statut switch
    {
        StatutMission.Brouillon => "badge-secondary",
        StatutMission.Soumise => "badge-warning",
        StatutMission.Approuvee => "badge-success",
        StatutMission.Refusee => "badge-danger",
        StatutMission.Cloturee => "badge-info",
        _ => "badge-secondary",
    };

    /// <summary>« le 12/12/2026 » ou « du 12/12/2026 au 15/12/2026 ».</summary>
    public static string Periode(DateOnly debut, DateOnly fin) =>
        debut == fin ? $"le {debut:dd/MM/yyyy}" : $"du {debut:dd/MM/yyyy} au {fin:dd/MM/yyyy}";

    /// <summary>Le texte du bouton qui fait passer la mission dans ce statut.</summary>
    public static string Action(StatutMission vers) => vers switch
    {
        StatutMission.Soumise => "Soumettre à l'approbation",
        StatutMission.Brouillon => "Reprendre en brouillon",
        StatutMission.Approuvee => "Approuver",
        StatutMission.Refusee => "Refuser",
        _ => "Clôturer la mission",
    };
}
