using Eupfass.Domaine.Factures;

namespace Eupfass.Domaine.Synchro;

/// <summary>Les opérations du module Vérification. Une constante par type, un record par contenu.</summary>
public static class OperationsFactures
{
    public const string DeciderDossier = "DeciderDossier";

    public sealed record DonneesDeciderDossier(Guid IdDossier, EtatDossier Decision, string? Motif);
}
