using Eupfass.Domaine.Commun;

namespace Eupfass.Domaine.Administration;

/// <param name="Code">Le code du module de la Suite, ex. « VERIF » : c'est le préfixe de ses permissions.</param>
/// <param name="ModuleLite">Le module de Lite qui l'affiche (Achat de prestations, Présence ou Administration).</param>
public sealed record DefinitionModule(string Code, string Nom, int Ordre, string ModuleLite);

/// <param name="Code">Le code de la Suite, au format MODULE.Action, ex. « VERIF.ValiderDossier ».</param>
public sealed record DefinitionPermission(string Code, string Libelle)
{
    /// <summary>Le module de la Suite auquel appartient la permission (« VERIF » pour « VERIF.ValiderDossier »).</summary>
    public string ModuleCode => Code[..Code.IndexOf('.')];
}

/// <summary>
/// La liste de référence des modules et des permissions. Décision du 16/12/2026 : Lite reprend les CODES de la Suite
/// (Fass.CoreDTO/Securite/Permissions.cs), seulement ceux des actions qui existent dans Lite. Un rôle préparé dans Lite
/// garde donc ses permissions quand les autres modules de la Suite seront intégrés.
/// L'écran garde ses 3 modules : chaque module de la Suite est rangé dans l'un d'eux (<see cref="DefinitionModule.ModuleLite"/>).
/// Écrite une seule fois ici, comme toutes les règles partagées : le serveur, le poste et les écrans s'en servent.
/// </summary>
public static class CatalogueDroits
{
    public static readonly IReadOnlyList<DefinitionModule> Modules =
    [
        new("VERIF", "Vérification des factures et dossiers", 1, Commun.Modules.AchatPrestations),
        new("VALID", "Validation des factures", 2, Commun.Modules.AchatPrestations),
        new("PAIEM", "Paiement", 3, Commun.Modules.AchatPrestations),
        new("MISS", "Missions", 4, Commun.Modules.AchatPrestations),
        new("CONTR", "Suivi de contrats", 5, Commun.Modules.AchatPrestations),
        new("ENQ", "Enquête", 6, Commun.Modules.AchatPrestations),
        new("REG", "Registres de traçabilité", 7, Commun.Modules.AchatPrestations),
        new("PROJ", "Projets", 8, Commun.Modules.AchatPrestations),
        new("PERS", "Personnel", 9, Commun.Modules.Presence),
        new("PRES", "Présence", 10, Commun.Modules.Presence),
        new("ADMIN", "Administration", 11, Commun.Modules.Administration),
    ];

    // Les constantes évitent les fautes de frappe : le compilateur vérifie le nom, pas la chaîne.
    // Les noms et les valeurs sont ceux de la Suite (Permissions.Verification.ValiderDossier = "VERIF.ValiderDossier").

    public static class Verification
    {
        public const string Acceder = "VERIF.Acceder";
        public const string ConsulterMesFactures = "VERIF.ConsulterMesFactures";
        public const string VoirFacturesNonAffectees = "VERIF.VoirFacturesNonAffectees";
        public const string AffecterFacture = "VERIF.AffecterFacture";
        public const string ValiderDossier = "VERIF.ValiderDossier";
        public const string EcarterDossier = "VERIF.EcarterDossier";
        public const string AjournerDossier = "VERIF.AjournerDossier";
        public const string PasserVerifiee = "VERIF.PasserVerifiee";
        public const string SaisirPrestationsVerifiees = "VERIF.SaisirPrestationsVerifiees";
        public const string ConfirmerPerformance = "VERIF.ConfirmerPerformance";
    }

    public static class Validation
    {
        public const string Acceder = "VALID.Acceder";
        public const string ConsulterToutesFactures = "VALID.ConsulterToutesFactures";
        public const string ImporterFactures = "VALID.ImporterFactures";
        public const string GenererModeleFactures = "VALID.GenererModeleFactures";
        public const string ModifierDossierVerifie = "VALID.ModifierDossierVerifie";
        public const string RenvoyerVerification = "VALID.RenvoyerVerification";
        public const string ValiderFacture = "VALID.ValiderFacture";
        public const string AnnulerValidationFacture = "VALID.AnnulerValidationFacture";
        public const string TelechargerPdfFacture = "VALID.TelechargerPdfFacture";
        public const string ExporterFactures = "VALID.ExporterFactures";
        public const string SaisirPrestationsCS = "VALID.SaisirPrestationsCS";
    }

    /// <summary>Dans la Suite, les paiements sont un module à part ; Lite n'en garde que la saisie.</summary>
    public static class Paiement
    {
        public const string Acceder = "PAIEM.Acceder";
        public const string PreparerPaiementFacture = "PAIEM.PreparerPaiementFacture";
        public const string MarquerPaiementPaye = "PAIEM.MarquerPaiementPaye";
    }

    public static class Missions
    {
        public const string Acceder = "MISS.Acceder";
        public const string ConsulterMissions = "MISS.ConsulterMissions";
        public const string AjouterMission = "MISS.AjouterMission";
        public const string ModifierMission = "MISS.ModifierMission";
        public const string SoumettreMission = "MISS.SoumettreMission";
        public const string ApprouverMission = "MISS.ApprouverMission";
        public const string RefuserMission = "MISS.RefuserMission";
        public const string CloturerMission = "MISS.CloturerMission";
    }

    public static class Contrats
    {
        public const string Acceder = "CONTR.Acceder";
        public const string ConsulterContrats = "CONTR.ConsulterContrats";
        public const string AjouterContrat = "CONTR.AjouterContrat";
        public const string ModifierContrat = "CONTR.ModifierContrat";
        public const string AjouterTarif = "CONTR.AjouterTarif";
        public const string ModifierTarif = "CONTR.ModifierTarif";
        public const string AjouterAvenant = "CONTR.AjouterAvenant";
    }

    public static class Enquete
    {
        public const string Acceder = "ENQ.Acceder";
        public const string GererQuestionnairesEnquete = "ENQ.GererQuestionnairesEnquete";
        public const string PublierQuestionnaireEnquete = "ENQ.PublierQuestionnaireEnquete";
        public const string GenererFichesEnquete = "ENQ.GenererFichesEnquete";
        public const string ConfierEchantillonsOps = "ENQ.ConfierEchantillonsOps";
        public const string CloturerEnquete = "ENQ.CloturerEnquete";
        public const string AnonymiserEnquete = "ENQ.AnonymiserEnquete";
        public const string ConsulterResultatsEnquete = "ENQ.ConsulterResultatsEnquete";
        public const string PublierResultatsEnquete = "ENQ.PublierResultatsEnquete";
        public const string SaisirReponses = "ENQ.SaisirReponses";
        public const string CorrigerIdentiteEnquete = "ENQ.CorrigerIdentiteEnquete";
    }

    public static class Registres
    {
        public const string Acceder = "REG.Acceder";
        public const string ConsulterPlaintes = "REG.ConsulterPlaintes";
        public const string SaisirPlainte = "REG.SaisirPlainte";
        public const string TraiterPlainte = "REG.TraiterPlainte";
        public const string ConsulterPlaintesSensibles = "REG.ConsulterPlaintesSensibles";
    }

    /// <summary>Les données communes de l'achat de prestations (dans la Suite : module Projets).</summary>
    public static class Projets
    {
        public const string Acceder = "PROJ.Acceder";
        public const string AjouterBailleur = "PROJ.AjouterBailleur";
        public const string ModifierBailleur = "PROJ.ModifierBailleur";
        public const string AjouterProjet = "PROJ.AjouterProjet";
        public const string ModifierProjet = "PROJ.ModifierProjet";
        public const string AjouterZone = "PROJ.AjouterZone";
        public const string ModifierZone = "PROJ.ModifierZone";
        public const string AjouterStructure = "PROJ.AjouterStructure";
        public const string ModifierStructure = "PROJ.ModifierStructure";
        public const string AjouterIndicateur = "PROJ.AjouterIndicateur";
        public const string ModifierIndicateur = "PROJ.ModifierIndicateur";
        public const string GererPaliers = "PROJ.GererPaliers";
    }

    /// <summary>Les fiches des agents et les fonctions (dans la Suite : module Personnel ; dans Lite : rubrique de Présence).</summary>
    public static class Personnel
    {
        public const string Acceder = "PERS.Acceder";
        public const string AjouterAgent = "PERS.AjouterAgent";
        public const string ModifierAgent = "PERS.ModifierAgent";
        public const string AjouterFonction = "PERS.AjouterFonction";
        public const string ModifierFonction = "PERS.ModifierFonction";
    }

    public static class Presence
    {
        public const string Acceder = "PRES.Acceder";
        public const string PointerArrivee = "PRES.PointerArrivee";
        public const string PointerDepart = "PRES.PointerDepart";
        public const string NoterSortie = "PRES.NoterSortie";
        public const string NoterVisite = "PRES.NoterVisite";
        public const string NoterDepartVisiteur = "PRES.NoterDepartVisiteur";
        public const string CorrigerDepart = "PRES.CorrigerDepart";
        public const string CorrigerSortie = "PRES.CorrigerSortie";
        public const string SupprimerPointageJournee = "PRES.SupprimerPointageJournee";
        public const string SaisirAbsenceApprouvee = "PRES.SaisirAbsenceApprouvee";
        public const string ModifierAbsence = "PRES.ModifierAbsence";
        public const string AnnulerAbsence = "PRES.AnnulerAbsence";
        public const string ApprouverAbsence = "PRES.ApprouverAbsence";
        public const string RefuserAbsence = "PRES.RefuserAbsence";
        public const string PlanifierGardes = "PRES.PlanifierGardes";
        public const string ArbitrerJourneeComplete = "PRES.ArbitrerJourneeComplete";
        public const string ArbitrerJourneeProrata = "PRES.ArbitrerJourneeProrata";
        public const string InvaliderJournee = "PRES.InvaliderJournee";
    }

    public static class Admin
    {
        public const string Acceder = "ADMIN.Acceder";
        public const string AjouterCompte = "ADMIN.AjouterCompte";
        public const string ModifierCompte = "ADMIN.ModifierCompte";
        public const string ReinitialiserMotDePasse = "ADMIN.ReinitialiserMotDePasse";
        public const string ConsulterRoles = "ADMIN.ConsulterRoles";
        public const string AjouterRole = "ADMIN.AjouterRole";
        public const string ModifierRole = "ADMIN.ModifierRole";
        public const string SupprimerRole = "ADMIN.SupprimerRole";
        public const string AutoriserPoste = "ADMIN.AutoriserPoste";
        public const string ImporterDonneesBase = "ADMIN.ImporterDonneesBase";
        public const string AjouterSuccursale = "ADMIN.AjouterSuccursale";
        public const string ModifierSuccursale = "ADMIN.ModifierSuccursale";
        public const string ImporterStatistiques = "ADMIN.ImporterStatistiques";
    }

    public static readonly IReadOnlyList<DefinitionPermission> Permissions =
    [
        // Vérification
        new(Verification.Acceder, "Accéder au module Vérification"),
        new(Verification.ConsulterMesFactures, "Consulter mes factures (celles qui me sont confiées), les ouvrir, et leurs dossiers"),
        new(Verification.VoirFacturesNonAffectees, "Voir les factures non affectées (chef de cellule)"),
        new(Verification.AffecterFacture, "Affecter les factures aux vérificateurs (chef de cellule)"),
        new(Verification.ValiderDossier, "Valider un dossier"),
        new(Verification.EcarterDossier, "Écarter un dossier"),
        new(Verification.AjournerDossier, "Ajourner un dossier"),
        new(Verification.PasserVerifiee, "Passer la facture à « Vérifiée »"),
        new(Verification.SaisirPrestationsVerifiees, "Saisir les valeurs constatées des indicateurs (contrats de performance)"),
        new(Verification.ConfirmerPerformance, "Confirmer la performance d'un contrat de performance (ouvre le paiement)"),
        // Validation
        new(Validation.Acceder, "Accéder au module Validation"),
        new(Validation.ConsulterToutesFactures, "Consulter toutes les factures et leurs dossiers"),
        new(Validation.ImporterFactures, "Importer les factures (fichier Excel)"),
        new(Validation.GenererModeleFactures, "Générer le modèle Excel de factures"),
        new(Validation.ModifierDossierVerifie, "Modifier les dossiers d'une facture vérifiée (data manager)"),
        new(Validation.RenvoyerVerification, "Renvoyer une facture vérifiée en vérification (état Ouverte)"),
        new(Validation.ValiderFacture, "Valider une facture vérifiée"),
        new(Validation.AnnulerValidationFacture, "Annuler la validation d'une facture (la ramener à « Vérifiée »)"),
        new(Validation.TelechargerPdfFacture, "Télécharger la facture et les listes (PDF) d'une facture validée"),
        new(Validation.ExporterFactures, "Exporter les factures et leurs dossiers (Excel)"),
        new(Validation.SaisirPrestationsCS, "Saisir les valeurs déclarées des indicateurs (contrats de performance)"),
        // Paiement
        new(Paiement.Acceder, "Accéder au module Paiement"),
        new(Paiement.PreparerPaiementFacture, "Saisir l'avance déjà payée sur une facture (avant validation)"),
        new(Paiement.MarquerPaiementPaye, "Saisir le paiement d'une facture validée ou d'une mensualité de contrat"),
        // Missions
        new(Missions.Acceder, "Accéder au module Missions"),
        new(Missions.ConsulterMissions, "Consulter toutes les missions de vérification"),
        new(Missions.AjouterMission, "Créer une mission de vérification"),
        new(Missions.ModifierMission, "Modifier une mission en brouillon"),
        new(Missions.SoumettreMission, "Soumettre une mission (ou la reprendre en brouillon)"),
        new(Missions.ApprouverMission, "Approuver une mission"),
        new(Missions.RefuserMission, "Refuser une mission (motif obligatoire)"),
        new(Missions.CloturerMission, "Clôturer une mission (compte rendu)"),
        // Suivi de contrats
        new(Contrats.Acceder, "Accéder au module Suivi de contrats"),
        new(Contrats.ConsulterContrats, "Consulter le suivi des contrats"),
        new(Contrats.AjouterContrat, "Ajouter un contrat"),
        new(Contrats.ModifierContrat, "Modifier un contrat"),
        new(Contrats.AjouterTarif, "Ajouter un tarif à un contrat"),
        new(Contrats.ModifierTarif, "Modifier un tarif"),
        new(Contrats.AjouterAvenant, "Enregistrer un avenant"),
        // Enquête
        new(Enquete.Acceder, "Accéder au module Enquête"),
        new(Enquete.GererQuestionnairesEnquete, "Créer et modifier les questionnaires d'enquête"),
        new(Enquete.PublierQuestionnaireEnquete, "Publier ou archiver un questionnaire"),
        new(Enquete.GenererFichesEnquete, "Tirer un échantillon et générer les fiches d'enquête"),
        new(Enquete.ConfierEchantillonsOps, "Confier un échantillon à un enquêteur"),
        new(Enquete.CloturerEnquete, "Clôturer, annuler ou rouvrir un échantillon"),
        new(Enquete.AnonymiserEnquete, "Effacer les identités d'un échantillon (anonymiser)"),
        new(Enquete.ConsulterResultatsEnquete, "Consulter les résultats des enquêtes"),
        new(Enquete.PublierResultatsEnquete, "Publier les résultats d'enquête sur le site"),
        new(Enquete.SaisirReponses, "Saisir les réponses des fiches d'enquête"),
        new(Enquete.CorrigerIdentiteEnquete, "Saisir et corriger l'identité des patients tirés"),
        // Registres
        new(Registres.Acceder, "Accéder au module Registres de traçabilité"),
        new(Registres.ConsulterPlaintes, "Consulter les plaintes (hors plaintes sensibles EAS/HS)"),
        new(Registres.SaisirPlainte, "Enregistrer une plainte reçue (téléphone, courrier...) et corriger sa saisie"),
        new(Registres.TraiterPlainte, "Traiter une plainte (statut, réponse)"),
        new(Registres.ConsulterPlaintesSensibles, "Voir et traiter les plaintes sensibles EAS/HS (accès restreint)"),
        // Projets (données communes)
        new(Projets.Acceder, "Accéder aux données communes (bailleurs, projets, zones de santé, structures, indicateurs)"),
        new(Projets.AjouterBailleur, "Ajouter un bailleur"),
        new(Projets.ModifierBailleur, "Modifier un bailleur"),
        new(Projets.AjouterProjet, "Ajouter un projet"),
        new(Projets.ModifierProjet, "Modifier un projet"),
        new(Projets.AjouterZone, "Ajouter une zone de santé"),
        new(Projets.ModifierZone, "Modifier une zone de santé"),
        new(Projets.AjouterStructure, "Ajouter une structure de santé"),
        new(Projets.ModifierStructure, "Modifier une structure de santé"),
        new(Projets.AjouterIndicateur, "Ajouter un indicateur de performance"),
        new(Projets.ModifierIndicateur, "Modifier un indicateur de performance"),
        new(Projets.GererPaliers, "Gérer les paliers de performance"),
        // Personnel (agents et fonctions)
        new(Personnel.Acceder, "Accéder aux fiches des agents et aux fonctions"),
        new(Personnel.AjouterAgent, "Créer une fiche agent"),
        new(Personnel.ModifierAgent, "Modifier les données d'un agent"),
        new(Personnel.AjouterFonction, "Ajouter une fonction"),
        new(Personnel.ModifierFonction, "Modifier ou supprimer une fonction"),
        // Présence
        new(Presence.Acceder, "Accéder au module Présence"),
        new(Presence.PointerArrivee, "Registre de l'accueil : noter l'arrivée d'un agent"),
        new(Presence.PointerDepart, "Registre de l'accueil : noter le départ d'un agent et clôturer la journée (départs et absents)"),
        new(Presence.NoterSortie, "Registre de l'accueil : noter la sortie et le retour d'un agent"),
        new(Presence.NoterVisite, "Registre de l'accueil : noter l'arrivée d'un visiteur"),
        new(Presence.NoterDepartVisiteur, "Registre de l'accueil : noter le départ d'un visiteur"),
        new(Presence.CorrigerDepart, "Corriger un départ erroné ou ajouter un départ oublié"),
        new(Presence.CorrigerSortie, "Corriger une sortie"),
        new(Presence.SupprimerPointageJournee, "Supprimer une journée incomplète"),
        new(Presence.SaisirAbsenceApprouvee, "Saisir une absence (RH)"),
        new(Presence.ModifierAbsence, "Modifier ou requalifier une absence"),
        new(Presence.AnnulerAbsence, "Annuler une absence"),
        new(Presence.ApprouverAbsence, "Approuver une absence"),
        new(Presence.RefuserAbsence, "Refuser une absence"),
        new(Presence.PlanifierGardes, "Tenir le planning de garde (manuel ou rotation automatique)"),
        new(Presence.ArbitrerJourneeComplete, "Arbitrer une journée de moins de 8 heures : la compter complète"),
        new(Presence.ArbitrerJourneeProrata, "Arbitrer une journée de moins de 8 heures : la compter au prorata"),
        new(Presence.InvaliderJournee, "Arbitrer une journée de moins de 8 heures : l'invalider"),
        // Administration
        new(Admin.Acceder, "Accéder au module Administration"),
        new(Admin.AjouterCompte, "Créer un compte"),
        new(Admin.ModifierCompte, "Modifier un compte (nom, rôles, activer ou désactiver, débloquer)"),
        new(Admin.ReinitialiserMotDePasse, "Donner un mot de passe provisoire (demandes « mot de passe oublié »)"),
        new(Admin.ConsulterRoles, "Consulter les rôles et leurs permissions"),
        new(Admin.AjouterRole, "Créer un rôle"),
        new(Admin.ModifierRole, "Modifier un rôle et cocher ses permissions"),
        new(Admin.SupprimerRole, "Supprimer un rôle"),
        new(Admin.AutoriserPoste, "Autoriser ou bloquer un poste, régler l'adresse du serveur"),
        new(Admin.ImporterDonneesBase, "Importer les données de départ (Excel)"),
        new(Admin.AjouterSuccursale, "Ajouter une succursale"),
        new(Admin.ModifierSuccursale, "Modifier une succursale et ses affectations"),
        new(Admin.ImporterStatistiques, "Importer l'historique des chiffres du site public"),
    ];

    /// <summary>
    /// Ouvrir un module de Lite : il suffit d'ouvrir L'UN des modules de la Suite qu'il regroupe
    /// (par exemple VERIF.Acceder ou MISS.Acceder pour « Achat de prestations »).
    /// </summary>
    public static bool PeutOuvrir(string moduleLite, Func<string, bool> aPermission) =>
        Modules.Where(m => m.ModuleLite == moduleLite).Any(m => aPermission(m.Code + ".Acceder"));

    /// <summary>
    /// Les anciens codes de Lite (MODULE.Rubrique.Action, avant le 16/12/2026) et leurs codes de la Suite. Au démarrage,
    /// le serveur remplace les anciens codes dans les rôles (comme CatalogueDroits.PermissionsDeplacees de la Suite).
    /// Les codes qui existent déjà sous le même nom dans la Suite (PRES.Acceder, PRES.ApprouverAbsence, PRES.PlanifierGardes,
    /// ADMIN.Acceder...) ne sont pas listés : ils restent tels quels. Refuser une absence demande désormais PRES.RefuserAbsence.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string[]> AnciensCodes = new Dictionary<string, string[]>
    {
        ["ACHAT.Acceder"] = [Verification.Acceder, Validation.Acceder, Paiement.Acceder, Missions.Acceder, Contrats.Acceder, Enquete.Acceder, Registres.Acceder, Projets.Acceder],
        ["ACHAT.Referentiel.Gerer"] = [Projets.AjouterBailleur, Projets.ModifierBailleur, Projets.AjouterProjet, Projets.ModifierProjet, Projets.AjouterZone, Projets.ModifierZone,
            Projets.AjouterStructure, Projets.ModifierStructure, Projets.AjouterIndicateur, Projets.ModifierIndicateur, Projets.GererPaliers,
            Contrats.AjouterContrat, Contrats.ModifierContrat, Contrats.AjouterTarif, Contrats.ModifierTarif, Admin.ImporterDonneesBase],
        ["ACHAT.Verification.Decider"] = [Verification.ConsulterMesFactures, Verification.ValiderDossier, Verification.EcarterDossier, Verification.AjournerDossier],
        ["ACHAT.Verification.PasserVerifiee"] = [Verification.PasserVerifiee],
        ["ACHAT.Verification.Affecter"] = [Verification.AffecterFacture, Verification.VoirFacturesNonAffectees],
        ["ACHAT.Validation.Importer"] = [Validation.ImporterFactures, Validation.GenererModeleFactures],
        ["ACHAT.Validation.Consulter"] = [Validation.ConsulterToutesFactures, Validation.TelechargerPdfFacture, Validation.ExporterFactures],
        ["ACHAT.Validation.ModifierVerifiee"] = [Validation.ModifierDossierVerifie],
        ["ACHAT.Validation.SaisirAvance"] = [Paiement.PreparerPaiementFacture],
        ["ACHAT.Validation.Renvoyer"] = [Validation.RenvoyerVerification],
        ["ACHAT.Validation.Valider"] = [Validation.ValiderFacture],
        ["ACHAT.Validation.AnnulerValidation"] = [Validation.AnnulerValidationFacture],
        ["ACHAT.Validation.Payer"] = [Paiement.MarquerPaiementPaye],
        ["ACHAT.Missions.Gerer"] = [Missions.ConsulterMissions, Missions.AjouterMission, Missions.ModifierMission, Missions.SoumettreMission, Missions.CloturerMission],
        ["ACHAT.Missions.Approuver"] = [Missions.ApprouverMission, Missions.RefuserMission],
        ["ACHAT.Enquetes.Gerer"] = [Enquete.GererQuestionnairesEnquete, Enquete.PublierQuestionnaireEnquete, Enquete.GenererFichesEnquete, Enquete.ConfierEchantillonsOps, Enquete.CloturerEnquete,
            Enquete.AnonymiserEnquete, Enquete.ConsulterResultatsEnquete],
        ["ACHAT.Enquetes.Publier"] = [Enquete.PublierResultatsEnquete],
        ["ACHAT.Enquetes.SaisirFiches"] = [Enquete.SaisirReponses, Enquete.CorrigerIdentiteEnquete],
        ["ACHAT.Contrats.Consulter"] = [Contrats.ConsulterContrats],
        ["ACHAT.Contrats.GererAvenants"] = [Contrats.AjouterAvenant],
        ["ACHAT.Contrats.PayerMensualite"] = [Paiement.MarquerPaiementPaye],
        ["ACHAT.Performance.Saisir"] = [Validation.SaisirPrestationsCS, Verification.SaisirPrestationsVerifiees],
        ["ACHAT.Performance.Confirmer"] = [Verification.ConfirmerPerformance],
        ["ACHAT.Plaintes.Traiter"] = [Registres.ConsulterPlaintes, Registres.SaisirPlainte, Registres.TraiterPlainte],
        ["ACHAT.Plaintes.ConsulterSensibles"] = [Registres.ConsulterPlaintesSensibles],
        ["PRES.Referentiel.Gerer"] = [Personnel.AjouterAgent, Personnel.ModifierAgent, Personnel.AjouterFonction, Personnel.ModifierFonction,
            Admin.AjouterSuccursale, Admin.ModifierSuccursale, Admin.ImporterDonneesBase],
        ["PRES.Pointer"] = [Presence.PointerArrivee, Presence.PointerDepart, Presence.NoterSortie, Presence.NoterVisite, Presence.NoterDepartVisiteur],
        ["PRES.CorrigerPointages"] = [Presence.CorrigerDepart, Presence.CorrigerSortie, Presence.SupprimerPointageJournee],
        ["PRES.SaisirAbsences"] = [Presence.SaisirAbsenceApprouvee, Presence.ModifierAbsence, Presence.AnnulerAbsence],
        ["PRES.Arbitrer"] = [Presence.ArbitrerJourneeComplete, Presence.ArbitrerJourneeProrata, Presence.InvaliderJournee],
        ["ADMIN.GererComptes"] = [Admin.AjouterCompte, Admin.ModifierCompte, Admin.ReinitialiserMotDePasse],
        ["ADMIN.GererRoles"] = [Admin.ConsulterRoles, Admin.AjouterRole, Admin.ModifierRole, Admin.SupprimerRole],
        ["ADMIN.GererPostes"] = [Admin.AutoriserPoste],
        ["ADMIN.GererStatistiquesSite"] = [Admin.ImporterStatistiques],
    };
}
