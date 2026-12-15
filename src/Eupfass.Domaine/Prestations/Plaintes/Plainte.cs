using Eupfass.Domaine.Commun;

namespace Eupfass.Domaine.Prestations.Plaintes;

/// <summary>
/// Plainte déposée sur le site public. Le déposant reçoit un numéro de suivi pour suivre
/// le traitement en ligne (page /plaintes/suivi).
/// </summary>
public class Plainte : Entite
{
    public string NumeroSuivi { get; set; } = string.Empty;
    public Guid? IdStructure { get; set; }
    public string Objet { get; set; } = string.Empty;
    public string Texte { get; set; } = string.Empty;
    public DateTime DeposeeLe { get; set; }
    public StatutPlainte Statut { get; set; } = StatutPlainte.Recue;

    /// <summary>Réponse visible par le déposant sur la page de suivi.</summary>
    public string? ReponsePublique { get; set; }
}

public enum StatutPlainte
{
    Recue = 0,
    EnTraitement = 1,
    Close = 2,
}
