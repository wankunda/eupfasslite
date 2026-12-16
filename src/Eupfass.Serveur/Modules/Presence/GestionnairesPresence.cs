using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Presence;
using Eupfass.Domaine.Synchro;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Modules.Prestations;
using Eupfass.Serveur.Synchro;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Modules.Presence;

// Les opérations du module Présence (pointages), côté serveur. Chaque gestionnaire REFAIT la règle du Domaine
// (ReglesPresence) déjà appliquée sur le poste, avec les pointages que le SERVEUR connaît (ceux de tous les postes).

/// <summary>Heure « locale » du serveur et nom du compte, communs aux gestionnaires de la Présence.</summary>
internal static class OutilsPresence
{
    /// <summary>
    /// Les postes donnent l'heure locale de la RDC (UTC+1 à Kinshasa, UTC+2 à Lubumbashi). Le serveur se place à
    /// l'heure la plus en avance (UTC+2) : il ne refuse jamais un pointage qu'un poste a pu noter honnêtement.
    /// </summary>
    public static DateTime Maintenant(TimeProvider horloge) => horloge.GetUtcNow().UtcDateTime.AddHours(2);

    public static Task<string?> NomAsync(EupfassDbContext db, Guid idCompte, CancellationToken ct)
        => db.Users.Where(u => u.Id == idCompte).Select(u => (string?)u.NomComplet).FirstOrDefaultAsync(ct);

    /// <summary>Le gardien est-il venu hors planning ce jour-là ? (voir ReglesGarde.EstHorsPlanning)</summary>
    public static async Task<bool> HorsPlanningAsync(EupfassDbContext db, Domaine.Commun.Agent agent, DateOnly jour, CancellationToken ct)
    {
        if (!ReglesRegistre.EstGardien(agent)) return false;
        var gardes = await db.GardesPlanifiees.Where(g => g.IdAgent == agent.Id && g.Jour >= jour.AddDays(-31) && g.Jour <= jour.AddDays(31)).ToListAsync(ct);
        return ReglesGarde.EstHorsPlanning(agent, jour, gardes);
    }

    public static Task<List<Pointage>> DuJourAsync(EupfassDbContext db, Guid idAgent, DateOnly jour, CancellationToken ct)
        => db.Pointages.Where(p => p.IdAgent == idAgent && p.Jour == jour && !p.EstSupprime).ToListAsync(ct);
}

/// <summary>« Pointer » : l'accueil note une arrivée ou un départ (ajout seul).</summary>
public sealed class GestionnairePointer(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.Pointer;
    public string Permission => "";

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<SaisiePointage>(operation) is not { } s) return "Contenu de l'opération illisible.";
        var droit = ReglesPresence.PermissionPointage(s.Type); // arrivée ou départ
        if (!acteur.APermission(droit)) return $"Permission manquante : {droit}.";
        if (await db.Pointages.AnyAsync(p => p.Id == s.IdPointage, ct)) return null; // déjà reçu (rejeu)

        var agent = await db.Agents.FirstOrDefaultAsync(a => a.Id == s.IdAgent, ct);
        var jour = ReglesPresence.JourDuPointage(s.HeurePoste, s.Jour, s.Type);
        var duJour = jour is { } j ? await OutilsPresence.DuJourAsync(db, s.IdAgent, j, ct) : [];
        var maintenant = OutilsPresence.Maintenant(horloge);
        if (ReglesPresence.RaisonRefusPointage(s, agent, ReglesPresence.ADejaUnDepart(duJour, s.HeurePoste), maintenant) is { } refus)
            return refus;

        // Gardien venu un jour où il n'est pas planifié : le SERVEUR le recalcule avec le planning qu'il connaît
        var horsPlanning = s.Type == TypePointage.Entree && await OutilsPresence.HorsPlanningAsync(db, agent!, jour!.Value, ct);
        var pointage = ReglesPresence.Creer(s, acteur.Id, await OutilsPresence.NomAsync(db, acteur.Id, ct), horsPlanning);
        pointage.RecuLe = horloge.GetUtcNow().UtcDateTime;
        db.Pointages.Add(pointage);
        return null;
    }
}

/// <summary>« CorrigerDepart » : la RH annule, ou corrige l'heure, d'un départ noté par erreur.</summary>
public sealed class GestionnaireCorrigerDepart(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.CorrigerDepart;
    public string Permission => CatalogueDroits.Presence.CorrigerDepart;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<CorrectionDepart>(operation) is not { } c) return "Contenu de l'opération illisible.";
        var depart = await db.Pointages.FirstOrDefaultAsync(p => p.Id == c.IdPointage, ct);
        if (depart is { EstSupprime: true }) return null; // déjà annulé (rejeu, ou autre responsable)

        var arrivee = depart is null ? null : await db.Pointages
            .Where(p => p.IdAgent == depart.IdAgent && p.Jour == depart.Jour && p.Type == TypePointage.Entree && !p.EstSupprime)
            .OrderBy(p => p.HeurePoste).Select(p => (DateTime?)p.HeurePoste).FirstOrDefaultAsync(ct);
        if (ReglesPresence.RaisonRefusCorrection(c, depart, arrivee, OutilsPresence.Maintenant(horloge)) is { } refus) return refus;

        var nouveau = ReglesPresence.Appliquer(c, depart!, acteur.Id, await OutilsPresence.NomAsync(db, acteur.Id, ct));
        if (nouveau is not null && !await db.Pointages.AnyAsync(p => p.Id == nouveau.Id, ct))
        {
            nouveau.RecuLe = horloge.GetUtcNow().UtcDateTime;
            db.Pointages.Add(nouveau);
        }
        return null;
    }
}

/// <summary>« AjouterDepartOublie » : la RH ajoute le départ d'une journée passée restée sans départ.</summary>
public sealed class GestionnaireAjouterDepartOublie(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.AjouterDepartOublie;
    public string Permission => CatalogueDroits.Presence.CorrigerDepart;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<AjoutDepartOublie>(operation) is not { } a) return "Contenu de l'opération illisible.";
        if (await db.Pointages.AnyAsync(p => p.Id == a.IdPointage, ct)) return null; // déjà reçu (rejeu)

        var agent = await db.Agents.FirstOrDefaultAsync(x => x.Id == a.IdAgent, ct);
        var duJour = await OutilsPresence.DuJourAsync(db, a.IdAgent, a.Jour, ct);
        if (ReglesPresence.RaisonRefusAjout(a, agent, duJour, OutilsPresence.Maintenant(horloge)) is { } refus) return refus;

        var pointage = ReglesPresence.Creer(a, acteur.Id, await OutilsPresence.NomAsync(db, acteur.Id, ct));
        pointage.RecuLe = horloge.GetUtcNow().UtcDateTime;
        db.Pointages.Add(pointage);
        return null;
    }
}

/// <summary>« SupprimerPointageIncomplet » : la RH supprime (logiquement) les pointages d'une journée passée sans départ.</summary>
public sealed class GestionnaireSupprimerPointageIncomplet(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.SupprimerPointageIncomplet;
    public string Permission => CatalogueDroits.Presence.SupprimerPointageJournee;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<SuppressionIncomplet>(operation) is not { } s) return "Contenu de l'opération illisible.";
        var duJour = await OutilsPresence.DuJourAsync(db, s.IdAgent, s.Jour, ct);
        if (duJour.Count == 0) return null; // déjà supprimés (rejeu, ou autre responsable)
        var arbitree = await db.ArbitragesJournees.AnyAsync(a => a.Id == ReglesJournee.IdArbitrage(s.IdAgent, s.Jour) && !a.EstSupprime, ct);
        if (ReglesPresence.RaisonRefusSuppression(s, duJour, OutilsPresence.Maintenant(horloge), arbitree) is { } refus) return refus;

        ReglesPresence.Appliquer(s, duJour, await OutilsPresence.NomAsync(db, acteur.Id, ct));
        return null;
    }
}
