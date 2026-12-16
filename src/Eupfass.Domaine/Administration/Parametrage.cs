using D = Eupfass.Domaine.Administration.CatalogueDroits;

namespace Eupfass.Domaine.Administration;

// Lot 7 : données de départ. La Lite démarre vide (aucune reprise de la Suite). Ce fichier aide l'administrateur
// à la remplir : des rôles types prêts à créer, et la liste des étapes de la mise en route.

/// <summary>Un rôle proposé au démarrage. L'administrateur peut ensuite le modifier comme n'importe quel rôle.</summary>
public sealed record RoleType(string Nom, string Description, IReadOnlyList<string> Permissions);

public static class RolesTypes
{
    /// <summary>
    /// Les rôles types, inspirés des fonctions de la Suite. Aucun ne donne de droit d'Administration (réservé au
    /// rôle Administrateur, créé par le serveur). Les tâches qui doivent être séparées le restent : celui qui
    /// vérifie ne valide pas, celui qui valide ne paie pas.
    /// </summary>
    public static readonly IReadOnlyList<RoleType> Liste =
    [
        new("Vérificateur", "Vérifie les dossiers des factures et remplit les fiches d'enquête",
            [D.Verification.Acceder, D.Verification.ConsulterMesFactures, D.Verification.ValiderDossier, D.Verification.EcarterDossier,
             D.Verification.AjournerDossier, D.Verification.PasserVerifiee, D.Verification.SaisirPrestationsVerifiees,
             D.Enquete.Acceder, D.Enquete.SaisirReponses, D.Enquete.CorrigerIdentiteEnquete]),
        new("Chef de cellule Achat", "Affecte et valide les factures, gère les données communes (projets, structures, contrats...), missions, enquêtes et performance",
            [D.Verification.Acceder, D.Verification.VoirFacturesNonAffectees, D.Verification.AffecterFacture, D.Verification.ConfirmerPerformance,
             D.Validation.Acceder, D.Validation.ConsulterToutesFactures, D.Validation.ImporterFactures, D.Validation.GenererModeleFactures,
             D.Validation.ModifierDossierVerifie, D.Validation.RenvoyerVerification, D.Validation.ValiderFacture, D.Validation.AnnulerValidationFacture,
             D.Validation.TelechargerPdfFacture, D.Validation.ExporterFactures, D.Validation.SaisirPrestationsCS,
             D.Paiement.Acceder, D.Paiement.PreparerPaiementFacture,
             D.Missions.Acceder, D.Missions.ConsulterMissions, D.Missions.AjouterMission, D.Missions.ModifierMission, D.Missions.SoumettreMission,
             D.Missions.ApprouverMission, D.Missions.RefuserMission, D.Missions.CloturerMission,
             D.Contrats.Acceder, D.Contrats.ConsulterContrats, D.Contrats.AjouterContrat, D.Contrats.ModifierContrat, D.Contrats.AjouterTarif,
             D.Contrats.ModifierTarif, D.Contrats.AjouterAvenant,
             D.Enquete.Acceder, D.Enquete.GererQuestionnairesEnquete, D.Enquete.PublierQuestionnaireEnquete, D.Enquete.GenererFichesEnquete, D.Enquete.ConfierEchantillonsOps,
             D.Enquete.CloturerEnquete, D.Enquete.AnonymiserEnquete, D.Enquete.ConsulterResultatsEnquete, D.Enquete.PublierResultatsEnquete,
             D.Projets.Acceder, D.Projets.AjouterBailleur, D.Projets.ModifierBailleur, D.Projets.AjouterProjet, D.Projets.ModifierProjet,
             D.Projets.AjouterZone, D.Projets.ModifierZone, D.Projets.AjouterStructure, D.Projets.ModifierStructure,
             D.Projets.AjouterIndicateur, D.Projets.ModifierIndicateur, D.Projets.GererPaliers]),
        new("Comptable", "Enregistre les paiements des factures validées et des mensualités",
            [D.Validation.Acceder, D.Validation.ConsulterToutesFactures, D.Paiement.Acceder, D.Paiement.MarquerPaiementPaye,
             D.Contrats.Acceder, D.Contrats.ConsulterContrats]),
        new("Gestionnaire des plaintes", "Traite les plaintes déposées sur le site, y compris les sensibles",
            [D.Registres.Acceder, D.Registres.ConsulterPlaintes, D.Registres.SaisirPlainte, D.Registres.TraiterPlainte, D.Registres.ConsulterPlaintesSensibles]),
        new("Accueil", "Tient le registre : arrivées, départs, sorties, visites, clôture de la journée",
            [D.Presence.Acceder, D.Presence.PointerArrivee, D.Presence.PointerDepart, D.Presence.NoterSortie, D.Presence.NoterVisite, D.Presence.NoterDepartVisiteur]),
        new("Ressources humaines", "Agents et fonctions, absences, corrections du registre, planning de garde et arbitrage des journées",
            [D.Presence.Acceder, D.Personnel.Acceder, D.Personnel.AjouterAgent, D.Personnel.ModifierAgent, D.Personnel.AjouterFonction, D.Personnel.ModifierFonction,
             D.Admin.AjouterSuccursale, D.Admin.ModifierSuccursale,
             D.Presence.CorrigerDepart, D.Presence.CorrigerSortie, D.Presence.SupprimerPointageJournee,
             D.Presence.SaisirAbsenceApprouvee, D.Presence.ModifierAbsence, D.Presence.AnnulerAbsence, D.Presence.ApprouverAbsence, D.Presence.RefuserAbsence,
             D.Presence.PlanifierGardes, D.Presence.ArbitrerJourneeComplete, D.Presence.ArbitrerJourneeProrata, D.Presence.InvaliderJournee]),
    ];

    /// <summary>Les rôles types qui n'existent pas encore (comparaison du nom sans tenir compte de la casse).</summary>
    public static List<RoleType> Manquants(IEnumerable<string> nomsExistants)
    {
        var existants = nomsExistants.Select(n => n.Trim()).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        return [.. Liste.Where(r => !existants.Contains(r.Nom))];
    }
}

/// <summary>Ce que contient la base, compté sur le poste (le socle) ou demandé au serveur (comptes, rôles, postes).</summary>
public sealed record EtatParametrage(int? Roles, int? Comptes, int? PostesAutorises, int Projets, int ZonesSante, int Succursales,
    int Structures, int Agents, int Contrats, int Tarifs, int Gardiens, int GardesPlanifiees);
