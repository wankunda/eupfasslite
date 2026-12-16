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
        new("Chef de cellule Achat", "Affecte et valide les factures, gère contrats, missions, enquêtes et performance",
            [A.Acceder, A.AffecterFacture, A.ImporterFactures, A.ConsulterFactures, A.ModifierFactureVerifiee, A.SaisirAvance,
             A.RenvoyerVerification, A.ValiderFacture, A.AnnulerValidation, A.GererMissions, A.ApprouverMission,
             A.GererEnquetes, A.PublierEnquete, A.ConsulterContrats, A.GererAvenants, A.SaisirIndicateurs, A.ConfirmerPerformance]),
        new("Comptable", "Enregistre les paiements des factures validées et des mensualités",
            [A.Acceder, A.ConsulterFactures, A.PayerFacture, A.ConsulterContrats, A.PayerMensualite]),
        new("Gestionnaire des plaintes", "Traite les plaintes déposées sur le site, y compris les sensibles",
            [A.Acceder, A.TraiterPlainte, A.ConsulterPlaintesSensibles]),
        new("Accueil", "Tient le registre : arrivées, départs, sorties, visites, clôture de la journée",
            [P.Acceder, P.Pointer]),
        new("Ressources humaines", "Absences, corrections du registre, planning de garde et arbitrage des journées",
            [P.Acceder, P.CorrigerPointages, P.SaisirAbsences, P.ApprouverAbsence, P.PlanifierGardes, P.Arbitrer]),
    ];

    /// <summary>Les rôles types qui n'existent pas encore (comparaison du nom sans tenir compte de la casse).</summary>
    public static List<RoleType> Manquants(IEnumerable<string> nomsExistants)
    {
        var existants = nomsExistants.Select(n => n.Trim()).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        return [.. Liste.Where(r => !existants.Contains(r.Nom))];
    }
}

/// <summary>Une étape de la mise en route. Nombre null : inconnu (hors ligne pour les comptes, rôles et postes).</summary>
public sealed record EtapeMiseEnRoute(int Ordre, string Titre, string Explication, string Lien, int? Nombre, bool Faite, bool Facultative = false);

/// <summary>Ce que contient la base, compté sur le poste (le socle) ou demandé au serveur (comptes, rôles, postes).</summary>
public sealed record EtatParametrage(int? Roles, int? Comptes, int? PostesAutorises, int Projets, int ZonesSante, int Succursales,
    int Structures, int Agents, int Contrats, int Tarifs, int Gardiens, int GardesPlanifiees);

public static class ReglesMiseEnRoute
{
    /// <summary>
    /// Les étapes dans l'ordre où il faut les faire : les structures font référence aux projets et zones de santé,
    /// les agents aux succursales, les tarifs aux contrats, les contrats aux structures. Le rôle Administrateur
    /// existe toujours : « rôles » est fait dès qu'il y en a un autre ; « comptes » dès qu'il y a un autre compte.
    /// </summary>
    public static List<EtapeMiseEnRoute> Etapes(EtatParametrage e) =>
    [
        new(1, "Rôles", "Créez les rôles types en un clic, puis ajustez leurs permissions.", "administration/roles", e.Roles, e.Roles > 1),
        new(2, "Projets", "Les projets financés (taux du fonds d'équité).", "administration/projets", e.Projets, e.Projets > 0),
        new(3, "Zones de santé", "Les zones de santé couvertes.", "administration/zones", e.ZonesSante, e.ZonesSante > 0),
        new(4, "Succursales", "Les bureaux où travaillent les agents.", "administration/succursales", e.Succursales, e.Succursales > 0),
        new(5, "Structures", "Les formations sanitaires (projet et zone de santé).", "administration/structures", e.Structures, e.Structures > 0),
        new(6, "Agents", "Le personnel suivi par la Présence (gardiens : fonction « gardien » ou « sentinelle »).", "administration/agents", e.Agents, e.Agents > 0),
        new(7, "Contrats", "Les contrats des structures, avant les premières factures.", "administration/contrats", e.Contrats, e.Contrats > 0),
        new(8, "Tarifs", "Les tarifs des contrats d'achat de prestations (TP et TM par service).", "administration/contrats", e.Tarifs, e.Tarifs > 0),
        new(9, "Comptes", "Un compte par utilisateur, avec un mot de passe provisoire.", "administration/comptes", e.Comptes, e.Comptes > 1),
        new(10, "Postes", "Autorisez chaque ordinateur à sa première connexion.", "administration/postes", e.PostesAutorises, e.PostesAutorises > 0),
        new(11, "Planning de garde", "Facultatif : sans planning, un gardien n'est jamais « hors planning ».", "presence/planning",
            e.GardesPlanifiees, e.GardesPlanifiees > 0 || e.Gardiens == 0, Facultative: true),
    ];

    /// <summary>La mise en route est finie quand toutes les étapes obligatoires sont faites.</summary>
    public static bool Terminee(IEnumerable<EtapeMiseEnRoute> etapes) => etapes.Where(x => !x.Facultative).All(x => x.Faite);
}
