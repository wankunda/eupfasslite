namespace Eupfass.Domaine.Commun;

// Le « socle » : les données de référence dont les modules ont besoin, réduites au strict nécessaire.
// Chacune se gère dans le module qui s'en sert : bailleurs, projets, zones de santé et structures dans Achat de
// prestations ; agents, fonctions et succursales dans Présence (voir ReglesSocle.PermissionPour).
// Dans la Suite, elles étaient dispersées entre les modules Projets, Personnel et Parc.

/// <summary>Bailleur de fonds (ex. « BM », Banque mondiale) : il finance un ou plusieurs projets.</summary>
public class Bailleur : Entite
{
    /// <summary>Sigle court, ex. « BM ».</summary>
    public string? Sigle { get; set; }
    public string Nom { get; set; } = string.Empty;
    public bool EstActif { get; set; } = true;
}

/// <summary>Projet financé (ex. un programme FASS). Porte le taux du fonds d'équité.</summary>
public class Projet : Entite
{
    public string Nom { get; set; } = string.Empty;

    /// <summary>Le bailleur qui finance le projet (facultatif).</summary>
    public Guid? IdBailleur { get; set; }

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

/// <summary>
/// Fonction d'un agent (chauffeur, vérificateur, gardien...). La liste sert à choisir la fonction de l'agent ;
/// l'agent garde le NOM de sa fonction (Agent.Fonction), ce qui permet à la Présence de reconnaître un gardien.
/// </summary>
public class Fonction : Entite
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
