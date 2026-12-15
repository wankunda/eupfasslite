using Eupfass.Domaine.Prestations.Contrats;

namespace Eupfass.Domaine.Commun;

/// <summary>Les contrôles avant d'enregistrer une ligne du socle (null = permis, sinon la raison).</summary>
public static class ReglesSocle
{
    /// <summary>Les types du socle, par nom : sert au poste, au serveur et à l'import Excel.</summary>
    public static readonly IReadOnlyDictionary<string, Type> Types = new Dictionary<string, Type>
    {
        [nameof(Projet)] = typeof(Projet),
        [nameof(ZoneSante)] = typeof(ZoneSante),
        [nameof(Structure)] = typeof(Structure),
        [nameof(Succursale)] = typeof(Succursale),
        [nameof(Agent)] = typeof(Agent),
        // Contrats et tarifs : saisis dans Administration (paramétrage), utilisés par l'import des factures
        [nameof(Contrat)] = typeof(Contrat),
        [nameof(Tarif)] = typeof(Tarif),
    };

    public static string? RaisonRefus(Entite entite) => entite switch
    {
        Projet p when string.IsNullOrWhiteSpace(p.Nom) => "Donnez un nom au projet.",
        Projet p when p.TauxFondsEquite is < 0 or > 100 => "Le taux du fonds d'équité doit être entre 0 et 100 %.",
        ZoneSante z when string.IsNullOrWhiteSpace(z.Nom) => "Donnez un nom à la zone de santé.",
        Structure s when string.IsNullOrWhiteSpace(s.Nom) => "Donnez un nom à la structure.",
        Succursale s when string.IsNullOrWhiteSpace(s.Nom) => "Donnez un nom à la succursale.",
        Agent a when string.IsNullOrWhiteSpace(a.NomComplet) => "Saisissez le nom complet de l'agent.",
        Contrat c when string.IsNullOrWhiteSpace(c.Numero) => "Saisissez le numéro du contrat.",
        Contrat c when c.IdStructure == Guid.Empty => "Choisissez la structure du contrat.",
        Contrat c when c.ValeurContrat < 0 => "La valeur du contrat ne peut pas être négative.",
        Contrat c when c.DateFin < c.DateDebut => "La fin du contrat est avant son début.",
        Tarif t when t.IdContrat == Guid.Empty => "Choisissez le contrat du tarif.",
        Tarif t when string.IsNullOrWhiteSpace(t.Service) => "Saisissez le service du tarif.",
        Tarif t when t.Tp < 0 || t.TmContractuel < 0 => "Le TP et le TM ne peuvent pas être négatifs.",
        Tarif t when t.DateDebut is { } d && t.DateFin is { } f && f < d => "La fin du tarif est avant son début.",
        Projet or ZoneSante or Structure or Succursale or Agent or Contrat or Tarif => null,
        _ => $"« {entite.GetType().Name} » ne fait pas partie du socle.",
    };
}
