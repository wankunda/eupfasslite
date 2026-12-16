using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Synchro;
using Fass.Components;

namespace Eupfass.Ui.Pages;

/// <summary>
/// Textes de l'écran Synchronisation : une phrase lisible pour chaque type d'opération de la file,
/// comme AffichageSynchro.Decrire dans la Suite.
/// </summary>
public static class AffichageSynchro
{
    private static readonly Dictionary<string, string> Libelles = new()
    {
        [OperationsSocle.EnregistrerSocle] = "Donnée de référence enregistrée",
        [OperationsFactures.ImporterFacture] = "Facture importée",
        [OperationsFactures.AffecterFacture] = "Facture affectée à un vérificateur",
        [OperationsFactures.OuvrirFacture] = "Facture ouverte pour vérification",
        [OperationsFactures.DeciderDossier] = "Décision sur un dossier",
        [OperationsFactures.ChangerEtatFacture] = "Changement d'état d'une facture",
        [OperationsFactures.SaisirAvance] = "Avance saisie",
        [OperationsFactures.PayerFacture] = "Paiement d'une facture",
        [OperationsContratsMissions.EnregistrerAvenant] = "Avenant enregistré",
        [OperationsContratsMissions.EnregistrerMission] = "Mission enregistrée",
        [OperationsContratsMissions.ChangerStatutMission] = "Changement de statut d'une mission",
        [OperationsPerformance.PayerMensualite] = "Paiement d'une mensualité",
        [OperationsPerformance.SaisirValeursIndicateurs] = "Valeurs d'indicateurs saisies",
        [OperationsPerformance.ConfirmerPerformance] = "Évaluation de performance confirmée",
        [OperationsPlaintes.EnregistrerPlainte] = "Plainte enregistrée",
        [OperationsPlaintes.ChangerStatutPlainte] = "Changement de statut d'une plainte",
        [OperationsEnquetes.EnregistrerQuestionnaire] = "Questionnaire enregistré",
        [OperationsEnquetes.ChangerQuestionnaire] = "Questionnaire modifié",
        [OperationsEnquetes.PublierResultats] = "Résultats d'enquête publiés",
        [OperationsEnquetes.TirerEchantillon] = "Échantillon tiré",
        [OperationsEnquetes.ChangerEchantillon] = "Échantillon modifié",
        [OperationsEnquetes.SaisirIdentite] = "Identité d'une fiche d'enquête saisie",
        [OperationsEnquetes.SaisirReponses] = "Réponses d'une fiche d'enquête saisies",
        [OperationsPresence.Pointer] = "Pointage",
        [OperationsPresence.CorrigerDepart] = "Heure de départ corrigée",
        [OperationsPresence.AjouterDepartOublie] = "Départ oublié ajouté",
        [OperationsPresence.SupprimerPointageIncomplet] = "Pointage incomplet supprimé",
        [OperationsPresence.EnregistrerAbsence] = "Absence enregistrée",
        [OperationsPresence.ModifierAbsence] = "Absence modifiée",
        [OperationsPresence.AnnulerAbsence] = "Absence annulée",
        [OperationsPresence.DeciderAbsence] = "Décision sur une absence",
        [OperationsPresence.EnregistrerSortie] = "Sortie enregistrée",
        [OperationsPresence.NoterRetourSortie] = "Retour de sortie noté",
        [OperationsPresence.CorrigerSortie] = "Sortie corrigée",
        [OperationsPresence.EnregistrerVisite] = "Visite enregistrée",
        [OperationsPresence.NoterDepartVisiteur] = "Départ d'un visiteur noté",
        [OperationsPresence.PlanifierGardes] = "Planning de garde",
        [OperationsPresence.RetirerGarde] = "Garde retirée",
        [OperationsPresence.ArbitrerJournee] = "Arbitrage d'une journée",
    };

    public static string Decrire(string typeOperation) => Libelles.GetValueOrDefault(typeOperation, typeOperation);

    public static string NomModule(string code) => code switch
    {
        Modules.AchatPrestations => "Achat de prestations",
        Modules.Presence => "Présence",
        Modules.Administration => "Administration",
        _ => code,
    };

    /// <summary>Le déclencheur d'un passage, en clair (colonne « Déclencheur » de l'historique).</summary>
    public static string Declencheur(string declencheur) => declencheur switch
    {
        nameof(DeclencheurSynchro.Connexion) => "Connexion",
        nameof(DeclencheurSynchro.Automatique) => "Automatique",
        nameof(DeclencheurSynchro.RetourReseau) => "Retour du réseau",
        nameof(DeclencheurSynchro.Manuel) => "Manuelle",
        _ => declencheur
    };

    /// <summary>Le petit message (toast) après une synchronisation lancée à la main.</summary>
    public static void Annoncer(ToastService toasts, ResultatSynchro resultat)
    {
        if (resultat.Reussie && resultat.Bilan?.Refusees == 0)
            toasts.ShowSuccess(resultat.Message ?? "Synchronisation terminée.", "Synchronisation");
        else
            toasts.ShowWarning(resultat.Message ?? "La synchronisation n'a pas abouti.", "Synchronisation");
    }
}
