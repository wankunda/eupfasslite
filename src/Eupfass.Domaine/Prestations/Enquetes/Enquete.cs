using Eupfass.Domaine.Commun;

namespace Eupfass.Domaine.Prestations.Enquetes;

/// <summary>
/// Enquête communautaire auprès des patients d'une structure, pour une période.
/// Ses résultats peuvent être publiés sur le site public (page « Résultats d'enquête »).
/// Squelette : les questions et les réponses détaillées viendront avec la reprise du module de la Suite.
/// </summary>
public class Enquete : Entite
{
    public Guid IdStructure { get; set; }
    public string Periode { get; set; } = string.Empty;

    /// <summary>Note globale de satisfaction, de 0 à 100.</summary>
    public decimal Score { get; set; }

    public bool EstPubliee { get; set; }
}
