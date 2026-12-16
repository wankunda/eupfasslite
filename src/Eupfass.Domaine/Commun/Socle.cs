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

/// <summary>
/// Succursale de l'EUPFASS : le siège (direction) ou une antenne. Les agents y sont affectés.
/// Champs repris de la Suite (Administration › Succursales) ; Nom = « Désignation » de la Suite.
/// À ne pas confondre avec les structures de santé, qui sont des partenaires.
/// </summary>
public class Succursale : Entite
{
    /// <summary>Désignation, ex. « Antenne de Kabinda ».</summary>
    public string Nom { get; set; } = string.Empty;
    /// <summary>Code court et unique, en majuscules (ex. DIR, KAB).</summary>
    public string? Code { get; set; }
    public TypeSuccursale Type { get; set; } = TypeSuccursale.Antenne;
    public string? Ville { get; set; }
    public string? Adresse { get; set; }
    public string? Telephone { get; set; }
    /// <summary>L'agent qui dirige la succursale (un agent actif).</summary>
    public Guid? IdAgentResponsable { get; set; }
    public bool EstActive { get; set; } = true;
}

/// <summary>Siège (direction) ou antenne (bureau local), comme dans la Suite.</summary>
public enum TypeSuccursale
{
    [System.ComponentModel.Description("Siège (direction)")] Siege = 1,
    [System.ComponentModel.Description("Antenne")] Antenne = 2,
}

/// <summary>
/// Fonction d'un agent (chauffeur, vérificateur, gardien...). La liste sert à choisir la fonction de l'agent ;
/// l'agent garde le NOM de sa fonction (Agent.Fonction), ce qui permet à la Présence de reconnaître un gardien.
/// </summary>
public class Fonction : Entite
{
    public string Nom { get; set; } = string.Empty;
}

/// <summary>
/// Agent : la fiche du personnel, reprise de la Suite (identité, fonction, affectation, contacts, état civil, pièce
/// d'identité, personne à prévenir). Ce qui dépend des modules pas encore intégrés (contrats RH, salaire, enfants,
/// documents...) viendra avec eux. La Présence et les Missions n'utilisent que NomComplet, Fonction et EstActif.
/// </summary>
public class Agent : Entite
{
    /// <summary>« Nom Postnom Prénom », recalculé à chaque enregistrement (ReglesSocle.Preparer) : les listes l'affichent.</summary>
    public string NomComplet { get; set; } = string.Empty;
    public string? Nom { get; set; }
    public string? Postnom { get; set; }
    public string? Prenom { get; set; }
    /// <summary>Numéro unique de l'agent dans l'institution (carte de service).</summary>
    public string? Matricule { get; set; }
    /// <summary>Nom de la fonction, choisi dans la liste des fonctions (« Gardien » ou « Sentinelle » = gardien).</summary>
    public string? Fonction { get; set; }
    /// <summary>Catégorie ou échelon, distinct de la fonction.</summary>
    public string? Grade { get; set; }
    public Guid? IdSuccursale { get; set; }
    public bool EstActif { get; set; } = true;
    public DateTime? DateEngagement { get; set; }

    // Contacts
    public string? Telephone { get; set; }
    public string? Email { get; set; }
    public string? Adresse { get; set; }

    // État civil et pièce d'identité
    public Sexe Sexe { get; set; }
    public DateTime? DateNaissance { get; set; }
    public string? LieuNaissance { get; set; }
    public string? Nationalite { get; set; }
    public EtatCivil EtatCivil { get; set; }
    public string? NomConjoint { get; set; }
    public TypePieceIdentite TypePieceIdentite { get; set; }
    public string? NumeroPieceIdentite { get; set; }
    public DateTime? ExpirationPieceIdentite { get; set; }

    // Personne à prévenir en cas d'urgence
    public string? UrgenceNom { get; set; }
    public string? UrgenceLien { get; set; }
    public string? UrgenceTelephone { get; set; }

    /// <summary>Une copie de la fiche, pour la modifier dans un formulaire sans toucher la liste affichée.</summary>
    public Agent Copie() => (Agent)MemberwiseClone();
}

// Énumérations de la fiche agent, reprises telles quelles de la Suite (Fass.CoreDTO/Personnel/ReglesDossierAgent.cs).
// [Description] donne le texte affiché par FassInputSelect.

/// <summary>Sexe d'un agent.</summary>
public enum Sexe
{
    [System.ComponentModel.Description("Non précisé")] NonPrecise = 0,
    [System.ComponentModel.Description("Masculin")] Masculin = 1,
    [System.ComponentModel.Description("Féminin")] Feminin = 2,
}

/// <summary>Situation familiale d'un agent.</summary>
public enum EtatCivil
{
    [System.ComponentModel.Description("Non précisé")] NonPrecise = 0,
    [System.ComponentModel.Description("Célibataire")] Celibataire = 1,
    [System.ComponentModel.Description("Marié(e)")] Marie = 2,
    [System.ComponentModel.Description("Divorcé(e)")] Divorce = 3,
    [System.ComponentModel.Description("Veuf / veuve")] Veuf = 4,
    [System.ComponentModel.Description("Séparé(e)")] Separe = 5,
}

/// <summary>Pièce d'identité présentée par l'agent.</summary>
public enum TypePieceIdentite
{
    [System.ComponentModel.Description("Aucune")] Aucune = 0,
    [System.ComponentModel.Description("Carte d'électeur")] CarteElecteur = 1,
    [System.ComponentModel.Description("Carte d'identité")] CarteIdentite = 2,
    [System.ComponentModel.Description("Passeport")] Passeport = 3,
    [System.ComponentModel.Description("Permis de conduire")] PermisConduire = 4,
    [System.ComponentModel.Description("Autre")] Autre = 5,
}
