using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Presence;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Modules.Prestations;
using Eupfass.Poste.Session;
using Microsoft.EntityFrameworkCore;
using static Eupfass.Domaine.Presence.ReglesRotationGarde;

namespace Eupfass.Poste.Modules.Presence;

/// <summary>Une garde planifiée avec le nom du gardien.</summary>
public sealed record LigneGarde(GardePlanifiee Garde, string Agent, string? Succursale);

/// <summary>Une journée à arbitrer (moins de 8 h, départ manquant, ou gardien venu hors planning).</summary>
public sealed record JourneeAArbitrer(Guid IdAgent, string Agent, DateOnly Jour, EvaluationJournee Evaluation);

/// <summary>Une décision d'arbitrage déjà prise, avec le nom de l'agent.</summary>
public sealed record LigneArbitrage(ArbitrageJournee Arbitrage, string Agent);

/// <summary>Récapitulatif des journées d'un agent sur une période (Lite n'a pas de paie : c'est le total en jours).</summary>
public sealed record RecapAgent(string Agent, int Validees, int ParArbitrage, int AuProrata, int Invalidees, int EnAttente, decimal TotalJours);

/// <summary>
/// Planning de garde (manuel ou rotation automatique) et arbitrage des journées, sur le poste (hors ligne). Même
/// recette que les autres services : permission, règle du Domaine, base locale, opération mise en file.
/// </summary>
public sealed class ServiceGardePoste(BaseLocale db, SessionPoste session, TimeProvider horloge)
{
    private const string Module = global::Eupfass.Domaine.Commun.Modules.Presence;

    public DateTime Maintenant => horloge.GetLocalNow().DateTime;
    public DateOnly Aujourdhui => DateOnly.FromDateTime(Maintenant);

    public bool PeutPlanifier => session.APermission(CatalogueDroits.Presence.PlanifierGardes);
    public bool PeutArbitrer => ReglesJournee.PeutArbitrer(session.APermission);

    // ======================================================================== planning de garde

    /// <summary>Les gardiens actifs (fonction « gardien » ou « sentinelle »), d'une succursale ou de toutes.</summary>
    public async Task<List<Agent>> GardiensAsync(Guid? idSuccursale = null, CancellationToken ct = default)
        => [.. (await db.Agents.AsNoTracking()
                .Where(a => !a.EstSupprime && a.EstActif && (idSuccursale == null || a.IdSuccursale == idSuccursale)).ToListAsync(ct))
            .Where(ReglesRegistre.EstGardien).OrderBy(a => a.NomComplet)];

    /// <summary>Les gardes planifiées sur la période, par jour puis par nom.</summary>
    public async Task<List<LigneGarde>> PlanningAsync(DateOnly du, DateOnly au, Guid? idSuccursale = null, CancellationToken ct = default)
    {
        var agents = await db.Agents.AsNoTracking().ToDictionaryAsync(a => a.Id, ct);
        var succursales = await db.Succursales.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Nom, ct);
        var gardes = await db.GardesPlanifiees.AsNoTracking().Where(g => !g.EstSupprime && g.Jour >= du && g.Jour <= au).ToListAsync(ct);
        return [.. gardes
            .Where(g => idSuccursale == null || agents.GetValueOrDefault(g.IdAgent)?.IdSuccursale == idSuccursale)
            .Select(g =>
            {
                var a = agents.GetValueOrDefault(g.IdAgent);
                return new LigneGarde(g, a?.NomComplet ?? "Agent inconnu",
                    a?.IdSuccursale is { } s && succursales.TryGetValue(s, out var nom) ? nom : null);
            })
            .OrderBy(l => l.Garde.Jour).ThenBy(l => l.Agent)];
    }

    /// <summary>Planifie des gardes (à la main, ou le résultat d'une rotation validée).</summary>
    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> PlanifierAsync(IReadOnlyList<GardeAPlanifier> gardes, bool parRotation, CancellationToken ct = default)
    {
        if (!PeutPlanifier) return "Vous n'avez pas la permission de tenir le planning de garde.";
        var p = new PlanificationGardes(gardes, parRotation);
        var ids = gardes.Select(g => g.IdAgent).Distinct().ToList();
        var agents = await db.Agents.Where(a => ids.Contains(a.Id)).ToDictionaryAsync(a => a.Id, ct);
        if (ReglesGarde.RaisonRefus(p, agents, Aujourdhui) is { } refus) return refus;

        var debut = gardes.Min(g => g.Jour);
        var fin = gardes.Max(g => g.Jour);
        var existantes = await db.GardesPlanifiees.Where(g => g.Jour >= debut && g.Jour <= fin).ToListAsync(ct);
        var succursales = await db.Agents.AsNoTracking().ToDictionaryAsync(a => a.Id, a => a.IdSuccursale, ct);
        var aAjouter = ReglesGarde.AAjouter(p, existantes, id => succursales.GetValueOrDefault(id), session.Utilisateur?.NomComplet);
        if (aAjouter.Count == 0) return "Ces gardes sont déjà au planning.";
        foreach (var g in aAjouter)
        {
            // Identifiant fixe (agent + jour) : une garde retirée puis replanifiée est rétablie, jamais en double
            if (existantes.FirstOrDefault(x => x.Id == g.Id) is { } retiree) { retiree.EstSupprime = false; retiree.PlanifiePar = g.PlanifiePar; }
            else db.GardesPlanifiees.Add(g);
        }
        return await Outils.EnfilerAsync(db, OperationsPresence.PlanifierGardes, Guid.CreateVersion7(), p, ct, Module);
    }

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> RetirerAsync(Guid idAgent, DateOnly jour, CancellationToken ct = default)
    {
        if (!PeutPlanifier) return "Vous n'avez pas la permission de tenir le planning de garde.";
        if (ReglesGarde.ControlerJour(jour, Aujourdhui) is { } refus) return refus;
        var garde = await db.GardesPlanifiees.FirstOrDefaultAsync(g => g.Id == ReglesGarde.IdGarde(idAgent, jour) && !g.EstSupprime, ct);
        if (garde is null) return "Cette garde n'est pas au planning.";
        garde.EstSupprime = true;
        var r = new RetraitGarde(idAgent, jour);
        return await Outils.EnfilerAsync(db, OperationsPresence.RetirerGarde, garde.Id, r, ct, Module);
    }

    // ======================================================================== rotation automatique

    /// <summary>
    /// Propose les premiers jours pour poursuivre le cycle du mois précédent : celui qui a gardé le plus tôt
    /// repasse en premier (règle de la Suite). La RH peut ensuite les modifier.
    /// </summary>
    public async Task<List<DebutGardien>> ProposerPremiersJoursAsync(IReadOnlyList<Agent> gardiens, int parJour, DateOnly debut, CancellationToken ct = default)
    {
        var ids = gardiens.Select(g => g.Id).ToList();
        var derniers = await db.GardesPlanifiees.AsNoTracking()
            .Where(g => !g.EstSupprime && ids.Contains(g.IdAgent) && g.Jour < debut)
            .GroupBy(g => g.IdAgent).Select(x => new { x.Key, Dernier = x.Max(g => g.Jour) })
            .ToDictionaryAsync(x => x.Key, x => x.Dernier, ct);
        var ordre = OrdreDeSuite(gardiens.Select(g => (g.Id, g.NomComplet, derniers.TryGetValue(g.Id, out var d) ? d : (DateOnly?)null)));
        var cadence = Math.Clamp(parJour, 1, Math.Max(1, ordre.Count));
        var noms = gardiens.ToDictionary(g => g.Id, g => g.NomComplet);
        return [.. ordre.Select((id, i) => new DebutGardien(id, noms[id], debut.AddDays(i / cadence)))];
    }

    /// <summary>
    /// Calcule la rotation SANS l'enregistrer (aperçu). Un gardien est indisponible un jour s'il a une absence
    /// active (demandée ou approuvée) ou une mission approuvée ce jour-là.
    /// </summary>
    public async Task<(string? Erreur, PlanRotation? Plan)> CalculerRotationAsync(IReadOnlyList<DebutGardien> debuts, int parJour,
        DateOnly debut, DateOnly fin, CancellationToken ct = default)
    {
        if (ControlerPremiersJours(debuts, parJour, out var ordre, out var ancre) is { } erreur) return (erreur, null);
        if (ReglesGarde.ControlerPeriode(debut, fin, Aujourdhui) is { } periode) return (periode, null);
        if (ancre > fin) return ("Le premier jour de la rotation est après la fin de la période.", null);

        var ids = ordre.ToList();
        var absences = await db.Absences.AsNoTracking()
            .Where(a => !a.EstSupprime && ids.Contains(a.IdAgent) && a.DateDebut <= fin && a.DateFin >= debut
                        && (a.Statut == StatutAbsence.Demandee || a.Statut == StatutAbsence.Approuvee))
            .Select(a => new { a.IdAgent, a.DateDebut, a.DateFin }).ToListAsync(ct);
        var missions = await db.Missions.AsNoTracking().Include(m => m.Participants)
            .Where(m => !m.EstSupprime && m.Statut == Eupfass.Domaine.Prestations.Missions.StatutMission.Approuvee
                        && m.DateDebut <= fin && m.DateFin >= debut)
            .ToListAsync(ct);
        var occupations = absences.Select(a => (a.IdAgent, a.DateDebut, a.DateFin))
            .Concat(missions.SelectMany(m => m.Participants.Where(p => !p.EstSupprime).Select(p => (p.IdAgent, m.DateDebut, m.DateFin))))
            .ToList();
        bool Disponible(Guid id, DateOnly jour) => !occupations.Any(o => o.IdAgent == id && o.DateDebut <= jour && o.DateFin >= jour);

        return (null, Generer(ordre, parJour, ancre, debut, fin, Disponible));
    }

    // ======================================================================== arbitrage des journées

    /// <summary>Les journées des 60 derniers jours qui attendent un arbitrage (les plus anciennes d'abord).</summary>
    public async Task<List<JourneeAArbitrer>> JourneesAArbitrerAsync(CancellationToken ct = default)
    {
        var debut = Aujourdhui.AddDays(-ReglesJournee.JoursArbitrables);
        var pointages = await db.Pointages.AsNoTracking().Where(p => p.Jour >= debut && p.Jour <= Aujourdhui && !p.EstSupprime).ToListAsync(ct);
        var arbitrees = (await db.ArbitragesJournees.AsNoTracking().Where(a => !a.EstSupprime && a.Jour >= debut).Select(a => a.Id).ToListAsync(ct)).ToHashSet();
        var noms = await NomsAsync(ct);
        return [.. pointages.GroupBy(p => (p.IdAgent, p.Jour))
            .Where(g => !arbitrees.Contains(ReglesJournee.IdArbitrage(g.Key.IdAgent, g.Key.Jour)))
            .Select(g => new JourneeAArbitrer(g.Key.IdAgent, noms.GetValueOrDefault(g.Key.IdAgent, "Agent inconnu"), g.Key.Jour, ReglesJournee.Evaluer(g)))
            .Where(j => ReglesJournee.AArbitrer(j.Evaluation, j.Jour, Aujourdhui))
            .OrderBy(j => j.Jour).ThenBy(j => j.Agent)];
    }

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> ArbitrerAsync(DecisionArbitrage d, CancellationToken ct = default)
    {
        if (!session.APermission(ReglesJournee.PermissionDecision(d.Decision))) return "Vous n'avez pas la permission de prendre cette décision d'arbitrage.";
        var id = ReglesJournee.IdArbitrage(d.IdAgent, d.Jour);
        var existant = await db.ArbitragesJournees.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (existant is { EstSupprime: false }) return "Cette journée a déjà été arbitrée.";
        var evaluation = ReglesJournee.Evaluer(await db.Pointages.Where(p => p.IdAgent == d.IdAgent && p.Jour == d.Jour && !p.EstSupprime).ToListAsync(ct));
        if (ReglesJournee.RaisonRefus(d, evaluation, existant, Aujourdhui) is { } refus) return refus;

        db.ArbitragesJournees.Add(ReglesJournee.Creer(d, evaluation, session.Utilisateur!.Id, session.Utilisateur.NomComplet, DateTime.UtcNow));
        return await Outils.EnfilerAsync(db, OperationsPresence.ArbitrerJournee, id, d, ct, Module);
    }

    /// <summary>Les décisions prises sur la période (les plus récentes d'abord).</summary>
    public async Task<List<LigneArbitrage>> ArbitragesAsync(DateOnly du, DateOnly au, CancellationToken ct = default)
    {
        var noms = await NomsAsync(ct);
        return [.. (await db.ArbitragesJournees.AsNoTracking().Where(a => !a.EstSupprime && a.Jour >= du && a.Jour <= au).ToListAsync(ct))
            .OrderByDescending(a => a.Jour).ThenBy(a => noms.GetValueOrDefault(a.IdAgent))
            .Select(a => new LigneArbitrage(a, noms.GetValueOrDefault(a.IdAgent, "Agent inconnu")))];
    }

    /// <summary>
    /// Récapitulatif par agent : chaque journée pointée compte 1,0 (8 h complètes), la valeur de l'arbitrage
    /// (1,0 / prorata / 0,0), ou 0 tant qu'elle attend une décision.
    /// </summary>
    public async Task<List<RecapAgent>> RecapitulatifAsync(DateOnly du, DateOnly au, CancellationToken ct = default)
    {
        var pointages = await db.Pointages.AsNoTracking().Where(p => p.Jour >= du && p.Jour <= au && !p.EstSupprime).ToListAsync(ct);
        var arbitrages = await db.ArbitragesJournees.AsNoTracking().Where(a => !a.EstSupprime && a.Jour >= du && a.Jour <= au).ToDictionaryAsync(a => a.Id, ct);
        var noms = await NomsAsync(ct);
        return [.. pointages.GroupBy(p => (p.IdAgent, p.Jour))
            .Select(g =>
            {
                var arbitrage = arbitrages.GetValueOrDefault(ReglesJournee.IdArbitrage(g.Key.IdAgent, g.Key.Jour));
                var e = ReglesJournee.Evaluer(g);
                var statut = arbitrage?.Statut ?? e.Statut;
                return (g.Key.IdAgent, Statut: statut, Valeur: arbitrage?.Valeur ?? e.Valeur);
            })
            .GroupBy(x => x.IdAgent)
            .Select(g => new RecapAgent(noms.GetValueOrDefault(g.Key, "Agent inconnu"),
                g.Count(x => x.Statut == StatutJournee.Validee),
                g.Count(x => x.Statut == StatutJournee.ValideeParArbitrage),
                g.Count(x => x.Statut == StatutJournee.ValideeAuProrata),
                g.Count(x => x.Statut == StatutJournee.Invalidee),
                g.Count(x => x.Statut == StatutJournee.EnAttenteArbitrage),
                g.Sum(x => x.Valeur)))
            .OrderBy(r => r.Agent)];
    }

    private Task<Dictionary<Guid, string>> NomsAsync(CancellationToken ct)
        => db.Agents.AsNoTracking().ToDictionaryAsync(a => a.Id, a => a.NomComplet, ct);
}
