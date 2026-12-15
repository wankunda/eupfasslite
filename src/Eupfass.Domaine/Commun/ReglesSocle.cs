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
    };

    public static string? RaisonRefus(Entite entite) => entite switch
    {
        Projet p when string.IsNullOrWhiteSpace(p.Nom) => "Donnez un nom au projet.",
        Projet p when p.TauxFondsEquite is < 0 or > 100 => "Le taux du fonds d'équité doit être entre 0 et 100 %.",
        ZoneSante z when string.IsNullOrWhiteSpace(z.Nom) => "Donnez un nom à la zone de santé.",
        Structure s when string.IsNullOrWhiteSpace(s.Nom) => "Donnez un nom à la structure.",
        Succursale s when string.IsNullOrWhiteSpace(s.Nom) => "Donnez un nom à la succursale.",
        Agent a when string.IsNullOrWhiteSpace(a.NomComplet) => "Saisissez le nom complet de l'agent.",
        Projet or ZoneSante or Structure or Succursale or Agent => null,
        _ => $"« {entite.GetType().Name} » ne fait pas partie du socle.",
    };
}
