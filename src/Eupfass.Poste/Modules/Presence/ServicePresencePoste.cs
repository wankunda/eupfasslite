using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Presence;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Modules.Prestations;
using Eupfass.Poste.Session;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Modules.Presence;

/// <summary>
/// Une ligne de l'écran « Présences du jour ». SortieEnCours : sortie sans retour. Absence : raison pour laquelle
/// l'agent n'est pas attendu (absence active ou mission approuvée), sinon null.
/// </summary>
public sealed record LignePresence(Agent Agent, string? Succursale, EtatJourAgent Etat, DateTime? Arrivee, DateTime? Depart,
    Sortie? SortieEnCours = null, string? Absence = null, bool? DeGarde = null)
{
    public const string PrefixeMission = "En mission : ";

    public bool EstGardien => ReglesRegistre.EstGardien(Agent);
    public bool EnMission => Absence?.StartsWith(PrefixeMission) == true;

    /// <summary>Règle de la Suite : un agent absent ou en mission sans pointage va dans « Absents du jour ».</summary>
    public bool DansAbsentsDuJour => Absence is not null && Etat == EtatJourAgent.NonArrive;

    /// <summary>
    /// Gardien dont le planning est tenu mais qui n'est pas de garde ce jour-là : il n'est pas attendu. S'il vient
    /// quand même, son arrivée est notée « hors planning » et sa journée part en arbitrage (règle de la Suite).
    /// </summary>
    public bool AuRepos => DeGarde == false;
}

/// <summary>Une ligne du journal : un passage (arrivée + départ) avec le nom de l'agent.</summary>
public sealed record LigneJournal(PassagePointage Passage, string Agent);

/// <summary>Une journée passée restée sans départ (à compléter ou supprimer par la RH).</summary>
public sealed record JourneeIncomplete(Guid IdAgent, string Agent, DateOnly Jour, DateTime DerniereArrivee);

/// <summary>
/// Le module Présence sur le poste (hors ligne). Chaque action : contrôle de la permission, règle du Domaine,
/// changement dans la base locale, puis mise en file de l'opération (envoyée à la prochaine synchronisation).
/// </summary>
public sealed class ServicePresencePoste(BaseLocale db, SessionPoste session, TimeProvider horloge)
{
    /// <summary>Heure locale du poste : c'est elle qui est notée sur le pointage (même hors ligne).</summary>
    public DateTime Maintenant => horloge.GetLocalNow().DateTime;
    public DateOnly Aujourdhui => DateOnly.FromDateTime(Maintenant);

    // Codes de la Suite : PRES.PointerArrivee / PointerDepart pour l'accueil ; CorrigerDepart, SupprimerPointageJournee pour la RH
    public bool PeutPointer => session.APermission(CatalogueDroits.Presence.PointerArrivee) || session.APermission(CatalogueDroits.Presence.PointerDepart);
    public bool PeutCorriger => session.APermission(CatalogueDroits.Presence.CorrigerDepart) || session.APermission(CatalogueDroits.Presence.SupprimerPointageJournee);

    public Task<List<Succursale>> SuccursalesAsync(CancellationToken ct = default)
        => db.Succursales.AsNoTracking().Where(s => !s.EstSupprime).OrderBy(s => s.Nom).ToListAsync(ct);

    /// <summary>Les agents actifs et leur état du jour (pas encore arrivé, présent, parti), triés par nom.</summary>
    public async Task<List<LignePresence>> PresencesDuJourAsync(DateOnly jour, Guid? idSuccursale = null, CancellationToken ct = default)
    {
        var agents = await db.Agents.AsNoTracking()
            .Where(a => !a.EstSupprime && a.EstActif && (idSuccursale == null || a.IdSuccursale == idSuccursale))
            .ToListAsync(ct);
        var succursales = await db.Succursales.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Nom, ct);
        var pointages = (await db.Pointages.AsNoTracking().Where(p => p.Jour == jour && !p.EstSupprime).ToListAsync(ct))
            .ToLookup(p => p.IdAgent);
        var sorties = (await db.Sorties.AsNoTracking().Where(x => x.Jour == jour && x.Retour == null && !x.EstSupprime).ToListAsync(ct))
            .ToLookup(x => x.IdAgent);
        var absences = await AbsencesDuJourAsync(jour, ct);
        var gardes = (await db.GardesPlanifiees.AsNoTracking()
            .Where(g => !g.EstSupprime && g.Jour >= jour.AddDays(-31) && g.Jour <= jour.AddDays(31)).ToListAsync(ct))
            .ToLookup(g => g.IdAgent);

        return [.. agents.OrderBy(a => a.NomComplet).Select(a =>
        {
            var duJour = pointages[a.Id].ToList();
            var etat = ReglesPresence.Etat(duJour);
            var sortie = etat == EtatJourAgent.Present ? sorties[a.Id].FirstOrDefault() : null;
            return new LignePresence(a,
                a.IdSuccursale is { } id && succursales.TryGetValue(id, out var nom) ? nom : null,
                sortie is null ? etat : EtatJourAgent.EnSortie,
                duJour.Where(p => p.Type == TypePointage.Entree).Select(p => (DateTime?)p.HeurePoste).Min(),
                duJour.Where(p => p.Type == TypePointage.Sortie).Select(p => (DateTime?)p.HeurePoste).Max(),
                sortie,
                absences.GetValueOrDefault(a.Id),
                DeGarde(a, jour, gardes[a.Id]));
        })];
    }

    /// <summary>null : pas un gardien, ou son planning n'est pas tenu ; sinon : planifié ce jour-là ou non.</summary>
    private static bool? DeGarde(Agent a, DateOnly jour, IEnumerable<GardePlanifiee> gardes)
    {
        if (!ReglesRegistre.EstGardien(a) || !gardes.Any()) return null;
        return !ReglesGarde.EstHorsPlanning(a, jour, gardes);
    }

    /// <summary>
    /// Pourquoi chaque agent n'est pas attendu ce jour-là : absence active (demandée ou approuvée) ou mission de
    /// vérification approuvée qui couvre ce jour (règle de la Suite).
    /// </summary>
    public async Task<Dictionary<Guid, string>> AbsencesDuJourAsync(DateOnly jour, CancellationToken ct = default)
    {
        var resultat = new Dictionary<Guid, string>();
        var absences = await db.Absences.AsNoTracking()
            .Where(a => !a.EstSupprime && a.DateDebut <= jour && a.DateFin >= jour
                        && (a.Statut == StatutAbsence.Demandee || a.Statut == StatutAbsence.Approuvee))
            .ToListAsync(ct);
        foreach (var a in absences)
            resultat[a.IdAgent] = ReglesRegistre.Libelle(a.Type) + (a.Statut == StatutAbsence.Demandee ? " (à décider)" : "");
        var missions = await db.Missions.AsNoTracking().Include(m => m.Participants)
            .Where(m => !m.EstSupprime && m.Statut == Eupfass.Domaine.Prestations.Missions.StatutMission.Approuvee
                        && m.DateDebut <= jour && m.DateFin >= jour)
            .ToListAsync(ct);
        foreach (var m in missions)
            foreach (var p in m.Participants.Where(p => !p.EstSupprime))
                resultat.TryAdd(p.IdAgent, LignePresence.PrefixeMission + m.Objet);
        return resultat;
    }

    /// <summary>Pointe l'arrivée ou le départ de l'agent, à l'heure du poste.</summary>
    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> PointerAsync(Guid idAgent, TypePointage type, string? observation = null, CancellationToken ct = default)
    {
        if (!session.APermission(ReglesPresence.PermissionPointage(type)))
            return type == TypePointage.Entree ? "Vous n'avez pas la permission de noter une arrivée." : "Vous n'avez pas la permission de noter un départ.";
        var maintenant = Maintenant;
        var saisie = new SaisiePointage(Guid.CreateVersion7(), idAgent, type, maintenant, null, observation);
        var agent = await db.Agents.FirstOrDefaultAsync(a => a.Id == idAgent, ct);
        var duJour = await db.Pointages.Where(p => p.IdAgent == idAgent && p.Jour == DateOnly.FromDateTime(maintenant) && !p.EstSupprime).ToListAsync(ct);
        if (ReglesPresence.RaisonRefusPointage(saisie, agent, ReglesPresence.ADejaUnDepart(duJour, maintenant), maintenant) is { } refus)
            return refus;

        // Gardien venu un jour où il n'est pas planifié : la journée partira en arbitrage (le serveur le recalcule aussi)
        var jour = DateOnly.FromDateTime(maintenant);
        var horsPlanning = type == TypePointage.Entree && agent is not null && ReglesGarde.EstHorsPlanning(agent, jour,
            await db.GardesPlanifiees.Where(g => g.IdAgent == idAgent && g.Jour >= jour.AddDays(-31) && g.Jour <= jour.AddDays(31)).ToListAsync(ct));
        db.Pointages.Add(ReglesPresence.Creer(saisie, session.Utilisateur!.Id, session.Utilisateur.NomComplet, horsPlanning));
        return await Outils.EnfilerAsync(db, OperationsPresence.Pointer, saisie.IdPointage, saisie, ct, global::Eupfass.Domaine.Commun.Modules.Presence);
    }

    /// <summary>Le journal des pointages d'une période, regroupés en passages (le plus récent d'abord).</summary>
    public async Task<List<LigneJournal>> JournalAsync(DateOnly du, DateOnly au, CancellationToken ct = default)
    {
        var pointages = await db.Pointages.AsNoTracking().Where(p => p.Jour >= du && p.Jour <= au && !p.EstSupprime).ToListAsync(ct);
        var noms = await NomsAgentsAsync(ct);
        return [.. ReglesPresence.Regrouper(pointages).Select(p => new LigneJournal(p, noms.GetValueOrDefault(p.IdAgent, "Agent inconnu")))];
    }

    /// <summary>Les journées passées (60 derniers jours) dont le dernier pointage est une arrivée.</summary>
    public async Task<List<JourneeIncomplete>> JourneesIncompletesAsync(CancellationToken ct = default)
    {
        var debut = Aujourdhui.AddDays(-60);
        var pointages = await db.Pointages.AsNoTracking().Where(p => p.Jour >= debut && p.Jour < Aujourdhui && !p.EstSupprime).ToListAsync(ct);
        var noms = await NomsAgentsAsync(ct);
        return [.. pointages.GroupBy(p => (p.IdAgent, p.Jour))
            .Where(g => ReglesPresence.JourneeIncomplete(g))
            .Select(g => new JourneeIncomplete(g.Key.IdAgent, noms.GetValueOrDefault(g.Key.IdAgent, "Agent inconnu"), g.Key.Jour,
                g.Where(p => p.Type == TypePointage.Entree).Max(p => p.HeurePoste)))
            .OrderByDescending(j => j.Jour).ThenBy(j => j.Agent)];
    }

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> CorrigerDepartAsync(Guid idDepart, DateTime? nouvelleHeure, string motif, CancellationToken ct = default)
    {
        if (!session.APermission(CatalogueDroits.Presence.CorrigerDepart)) return "Vous n'avez pas la permission de corriger les départs.";
        var c = new CorrectionDepart(idDepart, nouvelleHeure, nouvelleHeure is null ? null : Guid.CreateVersion7(), motif);
        var depart = await db.Pointages.FirstOrDefaultAsync(p => p.Id == idDepart && !p.EstSupprime, ct);
        var arrivee = depart is null ? null : await db.Pointages
            .Where(p => p.IdAgent == depart.IdAgent && p.Jour == depart.Jour && p.Type == TypePointage.Entree && !p.EstSupprime)
            .OrderBy(p => p.HeurePoste).Select(p => (DateTime?)p.HeurePoste).FirstOrDefaultAsync(ct);
        if (ReglesPresence.RaisonRefusCorrection(c, depart, arrivee, Maintenant) is { } refus) return refus;

        if (ReglesPresence.Appliquer(c, depart!, session.Utilisateur!.Id, session.Utilisateur.NomComplet) is { } nouveau)
            db.Pointages.Add(nouveau);
        return await Outils.EnfilerAsync(db, OperationsPresence.CorrigerDepart, idDepart, c, ct, global::Eupfass.Domaine.Commun.Modules.Presence);
    }

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> AjouterDepartOublieAsync(Guid idAgent, DateOnly jour, TimeOnly heure, string motif, CancellationToken ct = default)
    {
        if (!session.APermission(CatalogueDroits.Presence.CorrigerDepart)) return "Vous n'avez pas la permission de corriger les départs.";
        var a = new AjoutDepartOublie(Guid.CreateVersion7(), idAgent, jour, jour.ToDateTime(heure), motif);
        var agent = await db.Agents.FirstOrDefaultAsync(x => x.Id == idAgent, ct);
        var duJour = await db.Pointages.Where(p => p.IdAgent == idAgent && p.Jour == jour && !p.EstSupprime).ToListAsync(ct);
        if (ReglesPresence.RaisonRefusAjout(a, agent, duJour, Maintenant) is { } refus) return refus;

        db.Pointages.Add(ReglesPresence.Creer(a, session.Utilisateur!.Id, session.Utilisateur.NomComplet));
        return await Outils.EnfilerAsync(db, OperationsPresence.AjouterDepartOublie, a.IdPointage, a, ct, global::Eupfass.Domaine.Commun.Modules.Presence);
    }

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> SupprimerJourneeIncompleteAsync(Guid idAgent, DateOnly jour, string motif, CancellationToken ct = default)
    {
        if (!session.APermission(CatalogueDroits.Presence.SupprimerPointageJournee)) return "Vous n'avez pas la permission de supprimer une journée.";
        var s = new SuppressionIncomplet(idAgent, jour, motif);
        var duJour = await db.Pointages.Where(p => p.IdAgent == idAgent && p.Jour == jour && !p.EstSupprime).ToListAsync(ct);
        var arbitree = await db.ArbitragesJournees.AnyAsync(a => a.Id == ReglesJournee.IdArbitrage(idAgent, jour) && !a.EstSupprime, ct);
        if (ReglesPresence.RaisonRefusSuppression(s, duJour, Maintenant, arbitree) is { } refus) return refus;

        ReglesPresence.Appliquer(s, duJour, session.Utilisateur!.NomComplet);
        return await Outils.EnfilerAsync(db, OperationsPresence.SupprimerPointageIncomplet, idAgent, s, ct, global::Eupfass.Domaine.Commun.Modules.Presence);
    }

    private Task<Dictionary<Guid, string>> NomsAgentsAsync(CancellationToken ct)
        => db.Agents.AsNoTracking().ToDictionaryAsync(a => a.Id, a => a.NomComplet, ct);
}
