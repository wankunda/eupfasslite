using Eupfass.Domaine.Prestations.Factures;

namespace Eupfass.Ui.Pages.Prestations.Factures;

/// <summary>
/// Couleurs et libellés des écrans de factures, repris de la Suite (AffichageVerification) :
/// un seul endroit pour que la liste et le détail affichent les mêmes badges.
/// </summary>
public static class AffichageFactures
{
    /// <summary>Classe CSS du badge d'état d'une facture.</summary>
    public static string BadgeFacture(EtatFacture etat) => etat switch
    {
        EtatFacture.Normal => "badge-secondary",
        EtatFacture.Affectee => "badge-info",
        EtatFacture.Ouverte => "badge-warning",
        EtatFacture.Verifiee => "badge-info",
        EtatFacture.Validee => "badge-success",
        EtatFacture.Payee => "badge-primary",
        _ => "badge-secondary",
    };

    public static string BadgeDossier(EtatDossier etat) => etat switch
    {
        EtatDossier.Valide => "badge-success",
        EtatDossier.Ecarte => "badge-danger",
        EtatDossier.Ajourne => "badge-warning",
        _ => "badge-secondary",
    };

    /// <summary>Un dossier pas encore examiné s'affiche « À vérifier », comme dans la Suite.</summary>
    public static string LibelleDossier(EtatDossier etat) =>
        etat == EtatDossier.Declare ? "À vérifier" : ReglesFactures.Libelle(etat);

    /// <summary>Badge d'envoi au serveur (rien si tout est déjà parti).</summary>
    public static (string Classe, string Libelle)? BadgeEnvoi(Eupfass.Poste.Modules.Prestations.EnvoiServeur? envoi) => envoi switch
    {
        null => null,
        { Refus: not null } => ("badge-danger", "refusé par le serveur"),
        _ => ("badge-info", "en attente d'envoi"),
    };

    public static string Montant(decimal montant) => montant.ToString("N2");

    public static string Date(DateTime? date) => date?.ToLocalTime().ToString("dd/MM/yyyy") ?? "—";

    public static string Episodes(int nombre) => nombre > 1 ? $"{nombre} épisodes" : $"{nombre} épisode";

    /// <summary>Le libellé du bouton qui fait passer la facture d'un état à l'autre (Suite : LibelleAction).</summary>
    public static string LibelleAction(EtatFacture de, EtatFacture vers) => (de, vers) switch
    {
        (EtatFacture.Ouverte, EtatFacture.Verifiee) => "Marquer vérifiée",
        (EtatFacture.Verifiee, EtatFacture.Ouverte) => "Renvoyer en vérification",
        (EtatFacture.Verifiee, EtatFacture.Validee) => "Valider la facture",
        (EtatFacture.Validee, EtatFacture.Verifiee) => "Annuler la validation",
        _ => ReglesFactures.Libelle(vers),
    };
}
