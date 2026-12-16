using System.Security.Cryptography;
using System.Text;
using Eupfass.Domaine.Administration;

namespace Eupfass.Domaine.Prestations.Factures;

/// <summary>
/// Les montants d'une facture, tels qu'ils apparaissent à l'écran et sur le PDF :
/// total validé + fonds d'équité − avance = solde à payer.
/// </summary>
public sealed record MontantsFacture(decimal TotalValide, decimal TauxFondsEquite, decimal FondsEquite, decimal AvancePayee)
{
    public decimal Solde => TotalValide + FondsEquite - AvancePayee;
}

/// <summary>Qui fait l'action : son compte et ses permissions. Le serveur le lit dans le badge, le poste dans la session.</summary>
public sealed record Acteur(Guid Id, Func<string, bool> APermission);

/// <summary>
/// Règles métier des factures (étape 1, « bureau »), reprises de la Suite. Elles sont « pures » : pas de base,
/// pas de réseau. Le serveur ET le poste hors ligne appellent exactement le même code.
/// Chaque contrôle renvoie null si c'est permis, sinon la raison du refus (à afficher telle quelle).
/// </summary>
/// <remarks>
/// Le cycle : le data manager importe la facture (Normal) ; le chef de cellule la confie à un vérificateur
/// (Affectée) ; ce vérificateur l'ouvre (Ouverte), décide chaque dossier puis la passe Vérifiée ; le data
/// manager saisit l'avance, valide (Validée, montants figés) ou renvoie en vérification ; enfin il saisit le
/// paiement (Payée).
/// </remarks>
public static class ReglesFactures
{
    // ---------------- Numéro et épisodes ----------------

    /// <summary>
    /// Numéro calculé à partir de la structure, du contrat et du mois : le même fichier redonne toujours le
    /// même numéro, ce qui rend un réimport détectable.
    /// </summary>
    public static string NumeroFacture(Guid idStructure, Guid? idContrat, string periode)
    {
        var empreinte = SHA256.HashData(Encoding.UTF8.GetBytes($"{idStructure:N}{idContrat ?? Guid.Empty:N}"));
        return $"F{periode.Replace("-", "")}-{Convert.ToHexString(empreinte, 0, 3)}";
    }

    /// <summary>Un épisode maladie dure 21 jours : un séjour plus long compte (et se paie) plusieurs fois.</summary>
    public const int DureeEpisodeJours = 21;

    /// <summary>1 épisode par tranche de 21 jours commencée, au moins 1. Ex. 0 à 21 jours = 1 ; 22 à 42 = 2.</summary>
    public static int NombreEpisodes(DateTime entree, DateTime sortie)
    {
        var duree = Math.Max(0, (sortie.Date - entree.Date).Days);
        return Math.Max(1, (duree + DureeEpisodeJours - 1) / DureeEpisodeJours);
    }

    /// <summary>Part projet comptée pour un dossier : TP du tarif × nombre d'épisodes.</summary>
    public static decimal TpCompte(Dossier d) => d.Tp * NombreEpisodes(d.DateEntree, d.DateSortie);

    /// <summary>Un dossier compte dans le total s'il est validé ou ajourné (l'ajourné est payé en attendant).</summary>
    public static bool CompteDansTotal(EtatDossier etat) => etat is EtatDossier.Valide or EtatDossier.Ajourne;

    // ---------------- Montants ----------------

    /// <summary>
    /// Montants de la facture. Une fois validée, on reprend les valeurs FIGÉES ; avant, on calcule avec le
    /// taux actuel du projet. Fonds d'équité = total × taux / 100, arrondi au centime.
    /// </summary>
    public static MontantsFacture CalculerMontants(Facture facture, decimal tauxFondsEquiteActuel)
    {
        if (facture.TotalValideFige is { } totalFige)
            return new(totalFige, facture.TauxFondsEquiteFige ?? 0, facture.FondsEquiteFige ?? 0, facture.AvancePayee);

        var total = facture.Dossiers.Where(d => CompteDansTotal(d.Etat)).Sum(TpCompte);
        var fonds = Math.Round(total * tauxFondsEquiteActuel / 100m, 2, MidpointRounding.AwayFromZero);
        return new(total, tauxFondsEquiteActuel, fonds, facture.AvancePayee);
    }

    // ---------------- Affectation et ouverture ----------------

    /// <summary>Une facture se (ré)affecte tant que sa vérification n'est pas terminée.</summary>
    public static bool EstEnVerification(EtatFacture etat) => etat is EtatFacture.Normal or EtatFacture.Affectee or EtatFacture.Ouverte;

    public static string? RaisonRefusAffectation(Facture facture) =>
        EstEnVerification(facture.Etat) ? null : "La vérification de cette facture est terminée : elle ne se réaffecte plus.";

    /// <summary>Seul le vérificateur à qui la facture est confiée l'ouvre (Affectée → Ouverte).</summary>
    public static string? RaisonRefusOuverture(Facture facture, Acteur acteur)
    {
        if (facture.Etat != EtatFacture.Affectee) return "Seule une facture affectée, pas encore ouverte, peut être ouverte.";
        return facture.IdVerificateur == acteur.Id ? null : "Cette facture est confiée à un autre vérificateur.";
    }

    // ---------------- Décisions sur les dossiers ----------------

    public static EtatDossier EtatApres(DecisionDossier decision) => decision switch
    {
        DecisionDossier.Valider => EtatDossier.Valide,
        DecisionDossier.Ecarter => EtatDossier.Ecarte,
        _ => EtatDossier.Ajourne,
    };

    /// <summary>
    /// Qui peut décider : le vérificateur affecté sur une facture OUVERTE ; le data manager
    /// (VALID.ModifierDossierVerifie) sur une facture VÉRIFIÉE. Un dossier validé ou écarté n'est plus
    /// changé par le vérificateur ; le data manager, lui, peut changer la décision.
    /// </summary>
    /// <summary>Valider, écarter, ajourner : une permission de la Suite par décision.</summary>
    public static string PermissionDecision(DecisionDossier decision) => decision switch
    {
        DecisionDossier.Valider => CatalogueDroits.Verification.ValiderDossier,
        DecisionDossier.Ecarter => CatalogueDroits.Verification.EcarterDossier,
        _ => CatalogueDroits.Verification.AjournerDossier,
    };

    public static string? RaisonRefusDecision(Facture facture, Dossier dossier, DecisionDossier decision, string? motif, Acteur acteur)
    {
        var dataManager = acteur.APermission(CatalogueDroits.Validation.ModifierDossierVerifie);
        switch (facture.Etat)
        {
            case EtatFacture.Ouverte:
                if (!acteur.APermission(PermissionDecision(decision)))
                    return "Vous n'avez pas la permission de prendre cette décision sur un dossier.";
                if (facture.IdVerificateur != acteur.Id)
                    return "Cette facture est confiée à un autre vérificateur.";
                if (dossier.Etat is EtatDossier.Valide or EtatDossier.Ecarte)
                    return "Ce dossier est déjà validé ou écarté : seul le data manager peut changer la décision.";
                break;
            case EtatFacture.Verifiee when dataManager:
                break;
            case EtatFacture.Normal or EtatFacture.Affectee:
                return "La facture n'a pas encore été ouverte par son vérificateur : ses dossiers sont en lecture seule.";
            case EtatFacture.Verifiee:
                return "La facture est vérifiée : seul le data manager peut encore la modifier.";
            default:
                return "La facture est validée : elle n'est plus modifiable.";
        }

        if (decision == DecisionDossier.Ecarter && string.IsNullOrWhiteSpace(motif))
            return "Un motif est obligatoire pour écarter un dossier.";
        return null;
    }

    // ---------------- Changements d'état de la facture ----------------

    /// <summary>Permission exigée pour passer d'un état à l'autre ; null si le passage n'existe pas.</summary>
    public static string? PermissionTransition(EtatFacture de, EtatFacture vers) => (de, vers) switch
    {
        (EtatFacture.Ouverte, EtatFacture.Verifiee) => CatalogueDroits.Verification.PasserVerifiee,
        (EtatFacture.Verifiee, EtatFacture.Ouverte) => CatalogueDroits.Validation.RenvoyerVerification,
        (EtatFacture.Verifiee, EtatFacture.Validee) => CatalogueDroits.Validation.ValiderFacture,
        (EtatFacture.Validee, EtatFacture.Verifiee) => CatalogueDroits.Validation.AnnulerValidationFacture,
        _ => null, // Payée passe par RaisonRefusPaiement ; Affectée et Ouverte par l'affectation et l'ouverture
    };

    public static string? RaisonRefusTransition(Facture facture, EtatFacture vers, Acteur acteur)
    {
        var permission = PermissionTransition(facture.Etat, vers);
        if (permission is null) return $"Une facture « {Libelle(facture.Etat)} » ne peut pas passer « {Libelle(vers)} ».";
        if (!acteur.APermission(permission)) return "Vous n'avez pas la permission de faire ce changement.";

        if (vers == EtatFacture.Verifiee && facture.Etat == EtatFacture.Ouverte)
        {
            if (facture.IdVerificateur != acteur.Id) return "Cette facture est confiée à un autre vérificateur.";
            if (facture.Dossiers.Count == 0) return "La facture n'a aucun dossier.";
            var restants = facture.Dossiers.Count(d => d.Etat == EtatDossier.Declare);
            if (restants > 0) return $"Il reste {restants} dossier(s) à examiner.";
        }
        return null;
    }

    /// <summary>
    /// Applique le changement d'état (après le contrôle). À la validation, les montants sont FIGÉS ;
    /// à l'annulation de la validation, ils sont libérés.
    /// </summary>
    public static void AppliquerTransition(Facture facture, EtatFacture vers, decimal tauxFondsEquiteActuel, DateTime maintenant)
    {
        if (vers == EtatFacture.Validee)
        {
            var montants = CalculerMontants(facture, tauxFondsEquiteActuel);
            (facture.TotalValideFige, facture.TauxFondsEquiteFige, facture.FondsEquiteFige) =
                (montants.TotalValide, montants.TauxFondsEquite, montants.FondsEquite);
            facture.DateValidation = maintenant;
        }
        else if (facture.Etat == EtatFacture.Validee)
        {
            (facture.TotalValideFige, facture.TauxFondsEquiteFige, facture.FondsEquiteFige, facture.DateValidation) = (null, null, null, null);
        }

        if (vers == EtatFacture.Verifiee && facture.Etat == EtatFacture.Ouverte)
            facture.DateVerification = maintenant;
        facture.Etat = vers;
    }

    // ---------------- Avance et paiement ----------------

    /// <summary>L'avance se saisit avant la validation, par le data manager.</summary>
    public static string? RaisonRefusAvance(Facture facture, decimal avance)
    {
        if (facture.Etat is EtatFacture.Validee or EtatFacture.Payee) return "La facture est validée : l'avance ne se change plus.";
        return avance < 0 ? "L'avance déjà payée ne peut pas être négative." : null;
    }

    /// <summary>Le paiement se saisit sur une facture validée : montant positif, pas plus que le solde, et une date.</summary>
    public static string? RaisonRefusPaiement(Facture facture, decimal montant, DateOnly? date, decimal solde)
    {
        if (facture.Etat != EtatFacture.Validee) return "Seule une facture validée (et pas encore payée) peut être payée.";
        if (montant <= 0) return "Le montant payé doit être supérieur à zéro.";
        if (montant > solde) return $"Le montant payé dépasse le solde à payer ({solde:N2}).";
        return date is null ? "La date du paiement est obligatoire." : null;
    }

    public static string Libelle(EtatFacture etat) => etat switch
    {
        EtatFacture.Normal => "Normal",
        EtatFacture.Affectee => "Affectée",
        EtatFacture.Ouverte => "Ouverte",
        EtatFacture.Verifiee => "Vérifiée",
        EtatFacture.Validee => "Validée",
        _ => "Payée",
    };

    public static string Libelle(EtatDossier etat) => etat switch
    {
        EtatDossier.Declare => "Déclaré",
        EtatDossier.Valide => "Validé",
        EtatDossier.Ajourne => "Ajourné",
        _ => "Écarté",
    };
}
