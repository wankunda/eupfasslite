using A = Eupfass.Domaine.Administration.CatalogueDroits.Achat;
using P = Eupfass.Domaine.Administration.CatalogueDroits.Presence;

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
            [A.Acceder, A.DeciderDossier, A.PasserVerifiee, A.SaisirFichesEnquete]),
        new("Chef de cellule Achat", "Affecte et valide les factures, gère le référentiel (projets, structures, contrats...), missions, enquêtes et performance",
            [A.Acceder, A.GererReferentiel, A.AffecterFacture, A.ImporterFactures, A.ConsulterFactures, A.ModifierFactureVerifiee, A.SaisirAvance,
             A.RenvoyerVerification, A.ValiderFacture, A.AnnulerValidation, A.GererMissions, A.ApprouverMission,
             A.GererEnquetes, A.PublierEnquete, A.ConsulterContrats, A.GererAvenants, A.SaisirIndicateurs, A.ConfirmerPerformance]),
        new("Comptable", "Enregistre les paiements des factures validées et des mensualités",
            [A.Acceder, A.ConsulterFactures, A.PayerFacture, A.ConsulterContrats, A.PayerMensualite]),
        new("Gestionnaire des plaintes", "Traite les plaintes déposées sur le site, y compris les sensibles",
            [A.Acceder, A.TraiterPlainte, A.ConsulterPlaintesSensibles]),
        new("Accueil", "Tient le registre : arrivées, départs, sorties, visites, clôture de la journée",
            [P.Acceder, P.Pointer]),
        new("Ressources humaines", "Agents et fonctions, absences, corrections du registre, planning de garde et arbitrage des journées",
            [P.Acceder, P.GererReferentiel, P.CorrigerPointages, P.SaisirAbsences, P.ApprouverAbsence, P.PlanifierGardes, P.Arbitrer]),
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
