namespace Eupfass.Domaine.Prestations.Factures;

/// <summary>Les montants d'une facture, tels qu'ils apparaissent sur le PDF.</summary>
public sealed record MontantsFacture(decimal TotalValide, decimal FondsEquite, decimal Avance, decimal SoldeAPayer);

/// <summary>
/// Règles métier des factures. Elles sont « pures » : pas de base de données, pas de réseau.
/// Le serveur ET le poste hors ligne appellent exactement le même code, donc ils ne peuvent pas diverger.
/// C'est aussi ce qui les rend faciles à tester (voir Eupfass.Tests).
/// </summary>
public static class ReglesFactures
{
    /// <summary>Un vérificateur ne peut décider un dossier que si la facture est encore ouverte.</summary>
    public static string? RaisonRefusDecision(Facture facture, EtatDossier decision, string? motif)
    {
        if (facture.Etat != EtatFacture.Ouverte)
            return "La facture n'est plus en vérification.";
        if (decision == EtatDossier.Declare)
            return "Choisissez Validé, Ajourné ou Écarté.";
        if (decision != EtatDossier.Valide && string.IsNullOrWhiteSpace(motif))
            return "Un motif est obligatoire pour ajourner ou écarter un dossier.";
        return null; // null = aucune raison de refuser : c'est permis
    }

    /// <summary>La facture passe « Vérifiée » quand tous ses dossiers ont été décidés.</summary>
    public static bool PeutPasserVerifiee(Facture facture) =>
        facture.Etat == EtatFacture.Ouverte
        && facture.Dossiers.Count > 0
        && facture.Dossiers.All(d => d.Etat != EtatDossier.Declare);

    /// <summary>Le paiement se saisit sur une facture validée, avec un montant positif et une date.</summary>
    public static string? RaisonRefusPaiement(Facture facture, decimal montant, DateOnly? date)
    {
        if (facture.Etat != EtatFacture.Validee)
            return "Seule une facture validée peut être payée.";
        if (montant <= 0)
            return "Le montant payé doit être supérieur à zéro.";
        if (date is null)
            return "La date du paiement est obligatoire.";
        return null;
    }

    /// <summary>
    /// Total validé = somme des TP des dossiers validés ; fonds d'équité = total × taux / 100 ;
    /// solde = total + fonds − avance. Arrondi au centime.
    /// </summary>
    public static MontantsFacture CalculerMontants(Facture facture, decimal tauxFondsEquite)
    {
        var total = facture.Dossiers.Where(d => d.Etat == EtatDossier.Valide).Sum(d => d.MontantTp);
        var fonds = Math.Round(total * tauxFondsEquite / 100m, 2, MidpointRounding.AwayFromZero);
        return new MontantsFacture(total, fonds, facture.AvancePayee, total + fonds - facture.AvancePayee);
    }
}
