using Eupfass.Domaine.Commun;

namespace Eupfass.Domaine.Administration;

public sealed record DefinitionModule(string Code, string Nom, int Ordre);

/// <param name="Code">Format : MODULE.Rubrique.Action, ex. « ACHAT.Verification.Decider ».</param>
public sealed record DefinitionPermission(string Code, string Libelle);

/// <summary>
/// La liste de référence des modules et des permissions. Le module Administration s'en sert pour
/// afficher les cases à cocher d'un rôle ; le serveur et le poste s'en servent pour vérifier les droits.
/// Écrite une seule fois ici, comme toutes les règles partagées.
/// </summary>
public static class CatalogueDroits
{
    public static readonly IReadOnlyList<DefinitionModule> Modules =
    [
        new(Commun.Modules.AchatPrestations, "Achat de prestations", 1),
        new(Commun.Modules.Presence, "Présence", 2),
        new(Commun.Modules.Administration, "Administration", 3),
    ];

    // Les constantes évitent les fautes de frappe : le compilateur vérifie le nom, pas la chaîne.
    public static class Achat
    {
        public const string Acceder = "ACHAT.Acceder";
        public const string GererReferentiel = "ACHAT.Referentiel.Gerer";
        public const string DeciderDossier = "ACHAT.Verification.Decider";
        public const string PasserVerifiee = "ACHAT.Verification.PasserVerifiee";
        public const string AffecterFacture = "ACHAT.Verification.Affecter";
        public const string ImporterFactures = "ACHAT.Validation.Importer";
        public const string ConsulterFactures = "ACHAT.Validation.Consulter";
        public const string ModifierFactureVerifiee = "ACHAT.Validation.ModifierVerifiee";
        public const string SaisirAvance = "ACHAT.Validation.SaisirAvance";
        public const string RenvoyerVerification = "ACHAT.Validation.Renvoyer";
        public const string ValiderFacture = "ACHAT.Validation.Valider";
        public const string AnnulerValidation = "ACHAT.Validation.AnnulerValidation";
        public const string PayerFacture = "ACHAT.Validation.Payer";
        public const string GererMissions = "ACHAT.Missions.Gerer";
        public const string ApprouverMission = "ACHAT.Missions.Approuver";
        public const string GererEnquetes = "ACHAT.Enquetes.Gerer";
        public const string PublierEnquete = "ACHAT.Enquetes.Publier";
        public const string SaisirFichesEnquete = "ACHAT.Enquetes.SaisirFiches";
        public const string ConsulterContrats = "ACHAT.Contrats.Consulter";
        public const string GererAvenants = "ACHAT.Contrats.GererAvenants";
        public const string PayerMensualite = "ACHAT.Contrats.PayerMensualite";
        public const string SaisirIndicateurs = "ACHAT.Performance.Saisir";
        public const string ConfirmerPerformance = "ACHAT.Performance.Confirmer";
        public const string TraiterPlainte = "ACHAT.Plaintes.Traiter";
        public const string ConsulterPlaintesSensibles = "ACHAT.Plaintes.ConsulterSensibles";
    }

    public static class Presence
    {
        public const string Acceder = "PRES.Acceder";
        public const string GererReferentiel = "PRES.Referentiel.Gerer";
        public const string Pointer = "PRES.Pointer";
        public const string CorrigerPointages = "PRES.CorrigerPointages";
        public const string SaisirAbsences = "PRES.SaisirAbsences";
        public const string PlanifierGardes = "PRES.PlanifierGardes";
        public const string ApprouverAbsence = "PRES.ApprouverAbsence";
        public const string Arbitrer = "PRES.Arbitrer";
    }

    public static class Admin
    {
        public const string Acceder = "ADMIN.Acceder";
        public const string GererComptes = "ADMIN.GererComptes";
        public const string GererRoles = "ADMIN.GererRoles";
        public const string GererPostes = "ADMIN.GererPostes";
        public const string GererStatistiquesSite = "ADMIN.GererStatistiquesSite";
    }

    public static readonly IReadOnlyList<DefinitionPermission> Permissions =
    [
        new(Achat.Acceder, "Ouvrir le module Achat de prestations"),
        new(Achat.GererReferentiel, "Gérer bailleurs, projets, zones de santé, structures, contrats, tarifs et indicateurs"),
        new(Achat.DeciderDossier, "Ouvrir ses factures et valider, ajourner ou écarter un dossier"),
        new(Achat.PasserVerifiee, "Passer sa facture « Vérifiée »"),
        new(Achat.AffecterFacture, "Confier une facture à un vérificateur (chef de cellule)"),
        new(Achat.ImporterFactures, "Générer le modèle Excel et importer les factures"),
        new(Achat.ConsulterFactures, "Consulter toutes les factures"),
        new(Achat.ModifierFactureVerifiee, "Changer une décision sur une facture vérifiée (data manager)"),
        new(Achat.SaisirAvance, "Saisir l'avance déjà payée"),
        new(Achat.RenvoyerVerification, "Renvoyer une facture vérifiée en vérification"),
        new(Achat.ValiderFacture, "Valider une facture vérifiée"),
        new(Achat.AnnulerValidation, "Annuler la validation d'une facture (non payée)"),
        new(Achat.PayerFacture, "Saisir le paiement d'une facture validée"),
        new(Achat.GererMissions, "Créer et soumettre une mission de vérification"),
        new(Achat.ApprouverMission, "Approuver ou refuser une mission"),
        new(Achat.GererEnquetes, "Gérer les enquêtes (questionnaires, tirage, clôture)"),
        new(Achat.PublierEnquete, "Publier les résultats d'enquête sur le site"),
        new(Achat.SaisirFichesEnquete, "Compléter les fiches d'enquête (identité du patient, réponses)"),
        new(Achat.ConsulterContrats, "Consulter le suivi des contrats"),
        new(Achat.GererAvenants, "Enregistrer un avenant"),
        new(Achat.PayerMensualite, "Saisir le paiement d'une mensualité (contrats au forfait et de performance)"),
        new(Achat.SaisirIndicateurs, "Saisir les valeurs des indicateurs (déclaré et constaté)"),
        new(Achat.ConfirmerPerformance, "Confirmer la performance d'une période (chef de cellule)"),
        new(Achat.TraiterPlainte, "Saisir et traiter les plaintes (site, téléphone, courrier...)"),
        new(Achat.ConsulterPlaintesSensibles, "Voir et traiter les plaintes sensibles (EAS/HS)"),
        new(Presence.Acceder, "Ouvrir le module Présence"),
        new(Presence.GererReferentiel, "Gérer les agents, les fonctions et les succursales"),
        new(Presence.Pointer, "Tenir le registre de l'accueil (arrivées, départs, sorties, visites, clôture de la journée)"),
        new(Presence.CorrigerPointages, "Corriger le registre (départ erroné ou oublié, journée incomplète, sortie)"),
        new(Presence.SaisirAbsences, "Saisir, modifier, requalifier et annuler les absences (RH)"),
        new(Presence.ApprouverAbsence, "Approuver ou refuser une absence"),
        new(Presence.PlanifierGardes, "Tenir le planning de garde (manuel ou rotation automatique)"),
        new(Presence.Arbitrer, "Arbitrer les journées de moins de 8 heures (complète, prorata, invalidée)"),
        new(Admin.Acceder, "Ouvrir le module Administration"),
        new(Admin.GererComptes, "Créer et désactiver des comptes"),
        new(Admin.GererRoles, "Créer des rôles et choisir leurs permissions"),
        new(Admin.GererPostes, "Autoriser ou bloquer un poste"),
        new(Admin.GererStatistiquesSite, "Importer l'historique des chiffres du site public"),
    ];
}
