using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Presence;
using Eupfass.Domaine.Synchro;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Modules.Prestations;
using Eupfass.Serveur.Synchro;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Modules.Presence;

// Absences, sorties et visites côté serveur. Comme pour les pointages, chaque gestionnaire REFAIT la règle
// du Domaine (ReglesRegistre) avec les données du serveur, qui voit celles de tous les postes.

/// <summary>
/// « EnregistrerAbsence » : l'absence non justifiée (clôture de la journée) demande PRES.PointerDepart (l'accueil) ;
/// les autres types, PRES.SaisirAbsences (la RH). La permission dépend donc du contenu : on entre avec
/// PRES.Acceder et on vérifie le reste ici.
/// </summary>
public sealed class GestionnaireEnregistrerAbsence(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.EnregistrerAbsence;
    public string Permission => CatalogueDroits.Presence.Acceder;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<SaisieAbsence>(operation) is not { } s) return "Contenu de l'opération illisible.";
        var droit = ReglesRegistre.PermissionSaisie(s.Type);
        if (!acteur.APermission(droit)) return $"Permission manquante : {droit}.";
        if (await db.Absences.AnyAsync(a => a.Id == s.IdAbsence, ct)) return null; // déjà reçue (rejeu)

        var agent = await db.Agents.FirstOrDefaultAsync(a => a.Id == s.IdAgent, ct);
        var autres = await db.Absences.Where(a => a.IdAgent == s.IdAgent).ToListAsync(ct);
        if (ReglesRegistre.RaisonRefusSaisie(s, agent, autres) is { } refus) return refus;

        db.Absences.Add(ReglesRegistre.Creer(s, acteur.Id, await OutilsPresence.NomAsync(db, acteur.Id, ct), horloge.GetUtcNow().UtcDateTime));
        return null;
    }
}

public sealed class GestionnaireModifierAbsence(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.ModifierAbsence;
    public string Permission => CatalogueDroits.Presence.ModifierAbsence;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<SaisieAbsence>(operation) is not { } s) return "Contenu de l'opération illisible.";
        var absence = await db.Absences.FirstOrDefaultAsync(a => a.Id == s.IdAbsence, ct);
        var agent = await db.Agents.FirstOrDefaultAsync(a => a.Id == s.IdAgent, ct);
        var autres = await db.Absences.Where(a => a.IdAgent == s.IdAgent && a.Id != s.IdAbsence).ToListAsync(ct);
        if (ReglesRegistre.RaisonRefusModification(s, absence, agent, autres) is { } refus) return refus;

        ReglesRegistre.Appliquer(s, absence!, acteur.Id, await OutilsPresence.NomAsync(db, acteur.Id, ct), horloge.GetUtcNow().UtcDateTime);
        return null;
    }
}

public sealed class GestionnaireAnnulerAbsence : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.AnnulerAbsence;
    public string Permission => CatalogueDroits.Presence.AnnulerAbsence;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<AnnulationAbsence>(operation) is not { } c) return "Contenu de l'opération illisible.";
        var absence = await db.Absences.FirstOrDefaultAsync(a => a.Id == c.IdAbsence, ct);
        if (ReglesRegistre.RaisonRefusAnnulation(absence) is { } refus) return refus;
        if (absence!.Statut != StatutAbsence.Annulee) ReglesRegistre.Appliquer(c, absence);
        return null;
    }
}

public sealed class GestionnaireDeciderAbsence(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.DeciderAbsence;
    public string Permission => "";

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<DecisionSurAbsence>(operation) is not { } d) return "Contenu de l'opération illisible.";
        var droit = ReglesRegistre.PermissionDecision(d.Decision); // approuver ou refuser
        if (!acteur.APermission(droit)) return $"Permission manquante : {droit}.";
        var absence = await db.Absences.FirstOrDefaultAsync(a => a.Id == d.IdAbsence, ct);
        if (ReglesRegistre.RaisonRefusDecision(d, absence, acteur.Id) is { } refus) return refus;
        if (absence!.Statut == ReglesRegistre.StatutApres(d.Decision)) return null; // même décision déjà prise

        ReglesRegistre.Appliquer(d, absence, acteur.Id, await OutilsPresence.NomAsync(db, acteur.Id, ct), horloge.GetUtcNow().UtcDateTime);
        return null;
    }
}

/// <summary>« EnregistrerSortie » : une sortie par membre du groupe, contrôlée membre par membre.</summary>
public sealed class GestionnaireEnregistrerSortie : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.EnregistrerSortie;
    public string Permission => CatalogueDroits.Presence.NoterSortie;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<SaisieSortie>(operation) is not { } s) return "Contenu de l'opération illisible.";
        var ids = s.Membres.Select(m => m.IdSortie).ToList();
        if (await db.Sorties.AnyAsync(x => ids.Contains(x.Id), ct)) return null; // déjà reçue (rejeu)

        var idsAgents = s.Membres.Select(m => m.IdAgent).ToList();
        var agents = await db.Agents.Where(a => idsAgents.Contains(a.Id)).ToDictionaryAsync(a => a.Id, ct);
        var enCours = (await db.Sorties.Where(x => idsAgents.Contains(x.IdAgent) && x.Jour == s.Jour && x.Retour == null && !x.EstSupprime)
            .Select(x => x.IdAgent).ToListAsync(ct)).ToHashSet();
        foreach (var m in s.Membres)
            if (ReglesRegistre.RaisonRefusSortie(s, agents.GetValueOrDefault(m.IdAgent), enCours.Contains(m.IdAgent)) is { } refus) return refus;

        var noms = agents.ToDictionary(a => a.Key, a => a.Value.NomComplet);
        db.Sorties.AddRange(ReglesRegistre.Creer(s, noms, await OutilsPresence.NomAsync(db, acteur.Id, ct)));
        return null;
    }
}

public sealed class GestionnaireNoterRetourSortie : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.NoterRetourSortie;
    public string Permission => CatalogueDroits.Presence.NoterSortie;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<RetourSortie>(operation) is not { } r) return "Contenu de l'opération illisible.";
        var sortie = await db.Sorties.FirstOrDefaultAsync(x => x.Id == r.IdSortie, ct);
        if (ReglesRegistre.RaisonRefusRetour(r, sortie) is { } refus) return refus;
        if (sortie!.Retour is null) ReglesRegistre.Appliquer(r, sortie);
        return null;
    }
}

public sealed class GestionnaireCorrigerSortie : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.CorrigerSortie;
    public string Permission => CatalogueDroits.Presence.CorrigerSortie;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<CorrectionSortie>(operation) is not { } c) return "Contenu de l'opération illisible.";
        var sortie = await db.Sorties.FirstOrDefaultAsync(x => x.Id == c.IdSortie, ct);
        if (sortie is { EstSupprime: true }) return null; // déjà annulée
        if (ReglesRegistre.RaisonRefusCorrection(c, sortie) is { } refus) return refus;
        ReglesRegistre.Appliquer(c, sortie!, await OutilsPresence.NomAsync(db, acteur.Id, ct));
        return null;
    }
}

public sealed class GestionnaireEnregistrerVisite : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.EnregistrerVisite;
    public string Permission => CatalogueDroits.Presence.NoterVisite;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<SaisieVisite>(operation) is not { } v) return "Contenu de l'opération illisible.";
        if (await db.Visites.AnyAsync(x => x.Id == v.IdVisite, ct)) return null; // déjà reçue (rejeu)
        var agent = await db.Agents.FirstOrDefaultAsync(a => a.Id == v.IdAgent, ct);
        if (ReglesRegistre.RaisonRefusVisite(v, agent) is { } refus) return refus;
        db.Visites.Add(ReglesRegistre.Creer(v, await OutilsPresence.NomAsync(db, acteur.Id, ct)));
        return null;
    }
}

public sealed class GestionnaireNoterDepartVisiteur : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.NoterDepartVisiteur;
    public string Permission => CatalogueDroits.Presence.NoterDepartVisiteur;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<DepartVisiteur>(operation) is not { } d) return "Contenu de l'opération illisible.";
        var visite = await db.Visites.FirstOrDefaultAsync(x => x.Id == d.IdVisite, ct);
        if (ReglesRegistre.RaisonRefusDepart(d, visite) is { } refus) return refus;
        if (visite!.Depart is null) ReglesRegistre.Appliquer(d, visite);
        return null;
    }
}

// ======================================================================== partie 3 : planning de garde et arbitrage

public sealed class GestionnairePlanifierGardes(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.PlanifierGardes;
    public string Permission => CatalogueDroits.Presence.PlanifierGardes;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<PlanificationGardes>(operation) is not { } p) return "Contenu de l'opération illisible.";
        var ids = p.Gardes.Select(g => g.IdAgent).Distinct().ToList();
        var agents = await db.Agents.Where(a => ids.Contains(a.Id)).ToDictionaryAsync(a => a.Id, ct);
        // « Aujourd'hui » avec un jour de marge en arrière : un poste peut être en retard d'un fuseau
        var aujourdhui = DateOnly.FromDateTime(OutilsPresence.Maintenant(horloge)).AddDays(-1);
        if (ReglesGarde.RaisonRefus(p, agents, aujourdhui) is { } refus) return refus;

        var debut = p.Gardes.Min(g => g.Jour);
        var fin = p.Gardes.Max(g => g.Jour);
        var existantes = await db.GardesPlanifiees.Where(g => g.Jour >= debut && g.Jour <= fin).ToListAsync(ct);
        var succursales = await db.Agents.ToDictionaryAsync(a => a.Id, a => a.IdSuccursale, ct);
        var nom = await OutilsPresence.NomAsync(db, acteur.Id, ct);
        foreach (var g in ReglesGarde.AAjouter(p, existantes, id => succursales.GetValueOrDefault(id), nom))
        {
            // Identifiant fixe : un jour retiré puis replanifié est rétabli (pas de doublon)
            if (existantes.FirstOrDefault(x => x.Id == g.Id) is { } retiree) { retiree.EstSupprime = false; retiree.PlanifiePar = nom; }
            else db.GardesPlanifiees.Add(g);
        }
        return null;
    }
}

public sealed class GestionnaireRetirerGarde(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.RetirerGarde;
    public string Permission => CatalogueDroits.Presence.PlanifierGardes;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<RetraitGarde>(operation) is not { } r) return "Contenu de l'opération illisible.";
        if (ReglesGarde.ControlerJour(r.Jour, DateOnly.FromDateTime(OutilsPresence.Maintenant(horloge)).AddDays(-1)) is { } refus) return refus;
        var garde = await db.GardesPlanifiees.FirstOrDefaultAsync(g => g.Id == ReglesGarde.IdGarde(r.IdAgent, r.Jour), ct);
        if (garde is not null) garde.EstSupprime = true; // absente ou déjà retirée : rien à faire
        return null;
    }
}

/// <summary>« ArbitrerJournee » : la journée est REcalculée avec les pointages du serveur avant de décider.</summary>
public sealed class GestionnaireArbitrerJournee(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsPresence.ArbitrerJournee;
    public string Permission => "";

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<DecisionArbitrage>(operation) is not { } d) return "Contenu de l'opération illisible.";
        var droit = ReglesJournee.PermissionDecision(d.Decision); // une permission par décision
        if (!acteur.APermission(droit)) return $"Permission manquante : {droit}.";
        var existant = await db.ArbitragesJournees.FirstOrDefaultAsync(a => a.Id == ReglesJournee.IdArbitrage(d.IdAgent, d.Jour), ct);
        var evaluation = ReglesJournee.Evaluer(await OutilsPresence.DuJourAsync(db, d.IdAgent, d.Jour, ct));
        var aujourdhui = DateOnly.FromDateTime(OutilsPresence.Maintenant(horloge));
        if (ReglesJournee.RaisonRefus(d, evaluation, existant, aujourdhui) is { } refus) return refus;
        if (existant is { EstSupprime: false }) return null; // même décision déjà prise (rejeu)

        db.ArbitragesJournees.Add(ReglesJournee.Creer(d, evaluation, acteur.Id, await OutilsPresence.NomAsync(db, acteur.Id, ct), horloge.GetUtcNow().UtcDateTime));
        return null;
    }
}
