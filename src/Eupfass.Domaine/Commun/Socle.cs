namespace Eupfass.Domaine.Commun;

// Le « socle » : les données dont les modules ont besoin (géré dans Administration), réduites au strict nécessaire.
// Dans la Suite, elles étaient dispersées entre les modules Projets, Personnel et Parc.

/// <summary>Projet financé (ex. un programme FASS). Porte le taux du fonds d'équité.</summary>
public class Projet : Entite
{
    public string Nom { get; set; } = string.Empty;

    /// <summary>Pourcentage : 10 veut dire 10 %.</summary>
    public decimal TauxFondsEquite { get; set; }
}

/// <summary>Zone de santé (carte sanitaire). Les missions de vérification s'y rattachent.</summary>
public class ZoneSante : Entite
{
    public string Nom { get; set; } = string.Empty;
    public string? Province { get; set; }
}

/// <summary>Structure sanitaire (HGR, centre de santé...) qui envoie des factures.</summary>
public class Structure : Entite
{
    public string Nom { get; set; } = string.Empty;
    public Guid? IdProjet { get; set; }
    public Guid? IdZoneSante { get; set; }
}

/// <summary>Bureau ou antenne. Dans la Suite, cette table vivait dans le module Parc.</summary>
public class Succursale : Entite
{
    public string Nom { get; set; } = string.Empty;
}

/// <summary>Agent : seulement ce dont Présence et Missions ont besoin (pas de dossier, ni de paie).</summary>
public class Agent : Entite
{
    public string NomComplet { get; set; } = string.Empty;
    public string? Fonction { get; set; }
    public Guid? IdSuccursale { get; set; }
    public bool EstActif { get; set; } = true;
}
