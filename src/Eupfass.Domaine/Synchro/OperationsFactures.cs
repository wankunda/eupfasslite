using Eupfass.Domaine.Prestations.Factures;

namespace Eupfass.Domaine.Synchro;

/// <summary>
/// Les opérations sur les factures (rubriques Vérification et Validation). Une constante par type, un record par contenu.
/// Toutes passent par la synchro : on peut les faire hors ligne.
/// </summary>
public static class OperationsFactures
{
    public const string ImporterFacture = "ImporterFacture"; // contenu : DonneesImporterFacture (Prestations.Factures)
    public const string AffecterFacture = "AffecterFacture";
    public const string OuvrirFacture = "OuvrirFacture";
    public const string DeciderDossier = "DeciderDossier";
    public const string ChangerEtatFacture = "ChangerEtatFacture";
    public const string SaisirAvance = "SaisirAvance";
    public const string PayerFacture = "PayerFacture";

    public sealed record DonneesAffecterFacture(Guid IdFacture, Guid IdVerificateur, string? NomVerificateur = null);
    public sealed record DonneesOuvrirFacture(Guid IdFacture);
    public sealed record DonneesDeciderDossier(Guid IdDossier, DecisionDossier Decision, string? Motif);
    public sealed record DonneesChangerEtatFacture(Guid IdFacture, EtatFacture Vers);
    public sealed record DonneesSaisirAvance(Guid IdFacture, decimal Avance);
    public sealed record DonneesPayerFacture(Guid IdFacture, decimal Montant, DateOnly Date, string? Reference);
}

/// <summary>Un compte qui peut recevoir des factures à vérifier (liste en ligne, pour l'écran d'affectation).</summary>
public sealed record VerificateurResume(Guid Id, string NomComplet);
