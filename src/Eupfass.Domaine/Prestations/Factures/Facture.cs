using Eupfass.Domaine.Commun;

namespace Eupfass.Domaine.Prestations.Factures;

/// <summary>
/// Facture mensuelle d'une structure (une par structure et par mois). Les rubriques Vérification et Validation
/// travaillent sur <b>les mêmes</b> factures : ce sont deux écrans, pas deux bases de données.
/// </summary>
public class Facture : Entite
{
    /// <summary>Format repris de la Suite : F{aaaamm}-XXXXXX (voir <see cref="ReglesFactures.NumeroFacture"/>).</summary>
    public string NumFacture { get; set; } = string.Empty;

    /// <summary>Mois facturé, au format « 2026-09 ».</summary>
    public string Periode { get; set; } = string.Empty;

    public Guid IdStructure { get; set; }
    public Guid? IdContrat { get; set; }

    /// <summary>Compte du vérificateur à qui la facture est confiée (vide = pas encore affectée).</summary>
    public Guid? IdVerificateur { get; set; }

    /// <summary>
    /// Nom du vérificateur, recopié à l'affectation. Les comptes ne descendent pas sur les postes :
    /// cette copie permet d'afficher « qui vérifie » même hors ligne.
    /// </summary>
    public string? NomVerificateur { get; set; }

    public EtatFacture Etat { get; set; } = EtatFacture.Normal;

    /// <summary>Médecin directeur de l'hôpital (déclaré dans le fichier Excel).</summary>
    public string? Mdh { get; set; }

    public DateTime DateDeclaration { get; set; }
    public DateTime? DateVerification { get; set; }
    public DateTime? DateValidation { get; set; }

    /// <summary>Avance déjà payée, saisie dans Validation avant la validation.</summary>
    public decimal AvancePayee { get; set; }

    // ---- Montants FIGÉS à la validation (si le taux du projet change ensuite, la facture ne bouge plus) ----

    /// <summary>Part projet des dossiers validés et ajournés, au moment de la validation.</summary>
    public decimal? TotalValideFige { get; set; }
    public decimal? TauxFondsEquiteFige { get; set; }
    public decimal? FondsEquiteFige { get; set; }

    // ---- Paiement (rubrique Validation et paiement) ----

    public decimal MontantPaye { get; set; }
    public DateOnly? DatePaiement { get; set; }

    /// <summary>Référence du paiement (n° de virement, de chèque...).</summary>
    public string? ReferencePaiement { get; set; }

    public List<Dossier> Dossiers { get; set; } = [];
}

/// <summary>Une ligne de la facture : le séjour d'un patient.</summary>
public class Dossier : Entite
{
    public Guid IdFacture { get; set; }

    /// <summary>N° du dossier à l'hôpital.</summary>
    public string NumDossier { get; set; } = string.Empty;

    /// <summary>Service utilisé / prestation (tel qu'au tarif du contrat).</summary>
    public string Service { get; set; } = string.Empty;

    public DateTime DateEntree { get; set; }
    public DateTime DateSortie { get; set; }

    /// <summary>TP : part projet (subvention) du tarif, pour UN épisode maladie.</summary>
    public decimal Tp { get; set; }

    /// <summary>Ticket modérateur payé par le patient, et celui prévu au contrat.</summary>
    public decimal TmPaye { get; set; }
    public decimal TmContractuel { get; set; }

    public bool Reference { get; set; }
    public bool Urgence { get; set; }

    /// <summary>Patient incapable de payer.</summary>
    public bool Indigence { get; set; }

    /// <summary>Aire de santé d'où vient le patient, ou « HZ » (hors zone).</summary>
    public string? Provenance { get; set; }
    public string? MedecinCertificateur { get; set; }
    public string? Observation { get; set; }

    public EtatDossier Etat { get; set; } = EtatDossier.Declare;

    /// <summary>Motif de la dernière décision (obligatoire pour écarter).</summary>
    public string? Motif { get; set; }
    public Guid? IdDecideur { get; set; }
    public DateTime? DateDecision { get; set; }
}

/// <summary>
/// Le cycle d'une facture (repris de la Suite, étape 1 « bureau ») :
/// Normal → Affectée → Ouverte → Vérifiée → Validée → Payée.
/// </summary>
public enum EtatFacture
{
    /// <summary>Importée, confiée à personne.</summary>
    Normal = 0,
    /// <summary>Confiée à un vérificateur, qui ne l'a pas encore ouverte.</summary>
    Affectee = 1,
    /// <summary>Ouverte par son vérificateur : il décide les dossiers.</summary>
    Ouverte = 2,
    /// <summary>Tous les dossiers sont examinés : au data manager de valider.</summary>
    Verifiee = 3,
    /// <summary>Validée : montants figés, plus modifiable.</summary>
    Validee = 4,
    /// <summary>Paiement saisi (décision du 15/12/2026).</summary>
    Payee = 5,
}

public enum EtatDossier
{
    Declare = 0,
    Valide = 1,
    Ajourne = 2,
    Ecarte = 3,
}

/// <summary>Ce que le vérificateur décide sur un dossier.</summary>
public enum DecisionDossier
{
    /// <summary>Conforme : payé.</summary>
    Valider,
    /// <summary>Suspect : payé en attendant d'être revu (motif facultatif).</summary>
    Ajourner,
    /// <summary>Non conforme : pas payé (motif obligatoire).</summary>
    Ecarter,
}
