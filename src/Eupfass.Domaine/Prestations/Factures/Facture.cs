using Eupfass.Domaine.Commun;

namespace Eupfass.Domaine.Prestations.Factures;

/// <summary>
/// Facture mensuelle d'une structure. Les modules Vérification et Validation travaillent sur
/// <b>les mêmes</b> factures : ils sont deux écrans, pas deux bases de données.
/// </summary>
public class Facture : Entite
{
    /// <summary>Format repris de la Suite : F{aaaamm}-XXXXXX.</summary>
    public string NumFacture { get; set; } = string.Empty;

    /// <summary>Mois facturé, au format « 2026-09 ».</summary>
    public string Periode { get; set; } = string.Empty;

    public Guid IdStructure { get; set; }
    public Guid? IdContrat { get; set; }

    /// <summary>Vérificateur à qui la facture est confiée (vide = pas encore affectée).</summary>
    public Guid? IdVerificateur { get; set; }

    public EtatFacture Etat { get; set; } = EtatFacture.Ouverte;

    /// <summary>Avance déjà payée, saisie dans Validation (il n'y a plus de module Paiement).</summary>
    public decimal AvancePayee { get; set; }

    /// <summary>Montant payé à la structure, saisi dans Validation quand la facture passe « Payée ».</summary>
    public decimal MontantPaye { get; set; }
    public DateOnly? DatePaiement { get; set; }

    public List<Dossier> Dossiers { get; set; } = [];
}

/// <summary>Une ligne de la facture : le séjour d'un patient.</summary>
public class Dossier : Entite
{
    public Guid IdFacture { get; set; }
    public string Numero { get; set; } = string.Empty;
    public string Service { get; set; } = string.Empty;

    /// <summary>TP : montant de la subvention pour ce dossier (tarif du contrat).</summary>
    public decimal MontantTp { get; set; }

    public EtatDossier Etat { get; set; } = EtatDossier.Declare;
    public string? Motif { get; set; }
}

public enum EtatFacture
{
    Ouverte = 0,
    Verifiee = 1,
    Validee = 2,

    /// <summary>Paiement saisi dans Validation (décision du 15/12/2026).</summary>
    Payee = 3,
}

public enum EtatDossier
{
    Declare = 0,
    Valide = 1,
    Ajourne = 2,
    Ecarte = 3,
}
