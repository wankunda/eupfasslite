using D = Eupfass.Domaine.Administration.CatalogueDroits;
using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using Eupfass.Domaine.Commun;

namespace Eupfass.Domaine.Presence;

// Module Présence, partie 3 : planning de garde (avec rotation automatique) et arbitrage des journées de
// moins de 8 heures. Règles reprises de la Suite (ReglesPersonnel, ReglesRotationGarde, ReglesPaie).
// Lite n'a pas de paie : la « valeur » d'une journée (1,0 / prorata / 0,0) sert au récapitulatif des présences.

/// <summary>Un gardien planifié un jour donné. Deux gardiens le même jour = un binôme.</summary>
public class GardePlanifiee : Entite
{
    public Guid IdAgent { get; set; }
    public DateOnly Jour { get; set; }
    public string? PlanifiePar { get; set; }
}

public enum StatutJournee
{
    /// <summary>Au moins 8 heures de travail : validée d'office (1,0 jour).</summary>
    [Description("Validée")] Validee,
    /// <summary>Moins de 8 heures, départ manquant, ou gardien venu hors planning : un gestionnaire tranche.</summary>
    [Description("En attente d'arbitrage")] EnAttenteArbitrage,
    [Description("Validée par arbitrage")] ValideeParArbitrage,
    [Description("Validée au prorata")] ValideeAuProrata,
    [Description("Invalidée")] Invalidee,
}

public enum DecisionJournee
{
    [Description("Valider la journée complète")] JourneeComplete,
    [Description("Valider au prorata des heures")] Prorata,
    [Description("Invalider la journée")] Invalider,
}

/// <summary>
/// La décision d'un gestionnaire sur une journée. Identifiant FIXE (agent + jour) : jamais deux décisions pour la
/// même journée, même si deux gestionnaires arbitrent en même temps sur deux postes.
/// </summary>
public class ArbitrageJournee : Entite
{
    public Guid IdAgent { get; set; }
    public DateOnly Jour { get; set; }
    public DecisionJournee Decision { get; set; }
    public StatutJournee Statut { get; set; }
    public decimal Valeur { get; set; }
    /// <summary>Minutes travaillées au moment de la décision (trace).</summary>
    public int Minutes { get; set; }
    public string Motif { get; set; } = string.Empty;
    public Guid IdArbitre { get; set; }
    public string? NomArbitre { get; set; }
    public DateTime DecideLe { get; set; }
}

/// <summary>Résultat du calcul d'une journée à partir de ses pointages.</summary>
public sealed record EvaluationJournee(int Minutes, bool Incomplete, bool HorsPlanning, StatutJournee Statut, decimal Valeur);

// ----- Contenus des opérations -----

/// <summary>Planifier des gardes. ParRotation : un jour qui a déjà un gardien n'est jamais modifié (règle de la rotation).</summary>
public sealed record PlanificationGardes(IReadOnlyList<GardeAPlanifier> Gardes, bool ParRotation);
public sealed record GardeAPlanifier(Guid IdAgent, DateOnly Jour);
public sealed record RetraitGarde(Guid IdAgent, DateOnly Jour);
public sealed record DecisionArbitrage(Guid IdAgent, DateOnly Jour, DecisionJournee Decision, string Motif);

// ======================================================================== planning de garde

public static class ReglesGarde
{
    public const int JoursMaxPlanification = 62;
    public const int MaxGardiensParJour = 2;

    /// <summary>Identifiant fixe d'une garde (agent + jour) : replanifier un jour retiré le rétablit, jamais de doublon.</summary>
    public static Guid IdGarde(Guid idAgent, DateOnly jour)
        => new(SHA256.HashData(Encoding.UTF8.GetBytes($"garde|{idAgent:N}|{jour:yyyy-MM-dd}")).AsSpan(0, 16));

    /// <summary>Le planning d'un jour passé ne se modifie plus (l'historique ne se réécrit pas).</summary>
    public static string? ControlerJour(DateOnly jour, DateOnly aujourdhui)
        => jour < aujourdhui ? "Le planning d'un jour passé ne se modifie plus." : null;

    public static string? ControlerPeriode(DateOnly debut, DateOnly fin, DateOnly aujourdhui)
    {
        if (fin < debut) return "La date de fin est avant la date de début.";
        if (fin.DayNumber - debut.DayNumber + 1 > JoursMaxPlanification) return $"Planifiez au plus {JoursMaxPlanification} jours à la fois.";
        return ControlerJour(debut, aujourdhui);
    }

    /// <summary>Contrôle d'une planification. agents : les agents concernés (doivent être des gardiens actifs).</summary>
    public static string? RaisonRefus(PlanificationGardes p, IReadOnlyDictionary<Guid, Agent> agents, DateOnly aujourdhui)
    {
        if (p.Gardes.Count == 0) return "Aucune garde à enregistrer.";
        var jours = p.Gardes.Select(g => g.Jour).ToList();
        if (ControlerPeriode(jours.Min(), jours.Max(), aujourdhui) is { } periode) return periode;
        foreach (var g in p.Gardes)
        {
            if (!agents.TryGetValue(g.IdAgent, out var a) || a.EstSupprime) return "Gardien introuvable.";
            if (!a.EstActif) return $"{a.NomComplet} n'est plus actif.";
            if (!ReglesRegistre.EstGardien(a)) return $"{a.NomComplet} n'est pas gardien (fonction « gardien » ou « sentinelle »).";
        }
        return null;
    }

    /// <summary>
    /// Les gardes à créer ou rétablir. Manuel : on ignore seulement les jours où CE gardien est déjà planifié.
    /// Rotation : on ignore aussi les jours qui ont déjà un gardien (de la même succursale).
    /// </summary>
    public static List<GardePlanifiee> AAjouter(PlanificationGardes p, IEnumerable<GardePlanifiee> existantes,
        Func<Guid, Guid?> succursaleDe, string? par)
    {
        var actives = existantes.Where(g => !g.EstSupprime).ToList();
        var resultat = new List<GardePlanifiee>();
        foreach (var g in p.Gardes.DistinctBy(g => (g.IdAgent, g.Jour)))
        {
            if (actives.Any(x => x.IdAgent == g.IdAgent && x.Jour == g.Jour)) continue;
            if (p.ParRotation && actives.Any(x => x.Jour == g.Jour && succursaleDe(x.IdAgent) == succursaleDe(g.IdAgent))) continue;
            resultat.Add(new GardePlanifiee { Id = IdGarde(g.IdAgent, g.Jour), IdAgent = g.IdAgent, Jour = g.Jour, PlanifiePar = par });
        }
        return resultat;
    }

    /// <summary>
    /// « Hors planning » (règle de la Suite) : un gardien dont le planning est tenu (il a au moins une garde planifiée
    /// sur les 31 jours autour) arrive un jour où il n'est pas planifié : sa journée part en arbitrage.
    /// </summary>
    public static bool EstHorsPlanning(Agent agent, DateOnly jour, IEnumerable<GardePlanifiee> gardesDuGardien)
    {
        if (!ReglesRegistre.EstGardien(agent)) return false;
        var gardes = gardesDuGardien.Where(g => !g.EstSupprime && g.IdAgent == agent.Id).ToList();
        var planningTenu = gardes.Any(g => Math.Abs(g.Jour.DayNumber - jour.DayNumber) <= 31);
        return planningTenu && !gardes.Any(g => g.Jour == jour);
    }
}

// ======================================================================== rotation automatique

/// <summary>
/// Rotation automatique (règles de la Suite, ReglesRotationGarde) : la RH donne le premier jour de chaque gardien,
/// l'application répète le cycle (A, B, C, A, B, C…) avec 1 ou 2 gardiens par jour. Un gardien indisponible (congé,
/// formation, mission) est remplacé par le suivant du cycle qui est libre (« remplaçant », à confirmer), sinon la place
/// reste un « trou » à combler à la main.
/// </summary>
public static class ReglesRotationGarde
{
    public sealed record DebutGardien(Guid IdAgent, string Nom, DateOnly PremierJour);
    public enum NatureAffectation { Titulaire, Remplacant }
    public sealed record AffectationGarde(DateOnly Jour, Guid IdAgent, NatureAffectation Nature, Guid? IdTitulaireRemplace);
    public sealed record TrouGarde(DateOnly Jour, Guid IdTitulaireIndisponible);
    public sealed record PlanRotation(List<AffectationGarde> Gardes, List<TrouGarde> Trous);

    /// <summary>
    /// Les premiers jours doivent suivre le cycle : avec 3 gardiens et un par jour, A le 01, B le 02, C le 03 ;
    /// avec deux par jour, A et B le 01, C le 02. Renvoie l'erreur (qui dit quel jour attendre) ou null.
    /// </summary>
    public static string? ControlerPremiersJours(IReadOnlyList<DebutGardien> debuts, int parJour, out List<Guid> ordre, out DateOnly ancre)
    {
        ordre = [];
        ancre = default;
        if (parJour is < 1 or > ReglesGarde.MaxGardiensParJour) return $"Choisissez 1 ou {ReglesGarde.MaxGardiensParJour} gardiens par jour.";
        if (debuts.Select(d => d.IdAgent).Distinct().Count() != debuts.Count) return "Un gardien est choisi deux fois.";
        if (debuts.Count < 2) return "Une rotation demande au moins deux gardiens.";
        var tries = debuts.OrderBy(d => d.PremierJour).ThenBy(d => d.Nom, StringComparer.CurrentCultureIgnoreCase).ToList();
        var cadence = Math.Min(parJour, tries.Count);
        var depart = tries[0].PremierJour;
        for (var i = 0; i < tries.Count; i++)
        {
            var attendu = depart.AddDays(i / cadence);
            if (tries[i].PremierJour != attendu)
                return $"Pour une rotation régulière, {tries[i].Nom} doit commencer le {attendu:dd/MM/yyyy} (et non le {tries[i].PremierJour:dd/MM/yyyy}).";
        }
        ordre = [.. tries.Select(d => d.IdAgent)];
        ancre = depart;
        return null;
    }

    /// <summary>Poursuivre le cycle du mois précédent : celui qui a gardé le plus tôt repasse en premier.</summary>
    public static List<Guid> OrdreDeSuite(IEnumerable<(Guid IdAgent, string Nom, DateOnly? DernierJour)> gardiens)
        => [.. gardiens.OrderBy(g => g.DernierJour ?? DateOnly.MinValue).ThenBy(g => g.Nom, StringComparer.CurrentCultureIgnoreCase).Select(g => g.IdAgent)];

    /// <summary>Construit le planning de debut à fin. Le jour t après l'ancre, les titulaires sont aux positions t × parJour…</summary>
    public static PlanRotation Generer(IReadOnlyList<Guid> ordre, int parJour, DateOnly ancre, DateOnly debut, DateOnly fin,
        Func<Guid, DateOnly, bool> estDisponible)
    {
        var plan = new PlanRotation([], []);
        var n = ordre.Count;
        if (n == 0) return plan;
        var cadence = Math.Min(Math.Max(parJour, 1), n);
        for (var jour = debut; jour <= fin; jour = jour.AddDays(1))
        {
            long t = jour.DayNumber - ancre.DayNumber;
            if (t < 0) continue;
            var titulaires = Enumerable.Range(0, cadence).Select(j => { var pos = (int)((t * cadence + j) % n); return (Position: pos, Id: ordre[pos]); }).ToList();
            var prisCeJour = titulaires.Select(x => x.Id).ToHashSet();
            foreach (var (position, id) in titulaires)
            {
                if (estDisponible(id, jour))
                {
                    plan.Gardes.Add(new AffectationGarde(jour, id, NatureAffectation.Titulaire, null));
                    continue;
                }
                Guid? remplacant = null;
                for (var decalage = 1; decalage < n && remplacant is null; decalage++)
                {
                    var candidat = ordre[(position + decalage) % n];
                    if (!prisCeJour.Contains(candidat) && estDisponible(candidat, jour)) remplacant = candidat;
                }
                if (remplacant is { } r)
                {
                    prisCeJour.Add(r);
                    plan.Gardes.Add(new AffectationGarde(jour, r, NatureAffectation.Remplacant, id));
                }
                else plan.Trous.Add(new TrouGarde(jour, id));
            }
        }
        return plan;
    }
}

// ======================================================================== arbitrage des journées

public static class ReglesJournee
{
    /// <summary>Codes de la Suite : une permission par décision d'arbitrage.</summary>
    public static string PermissionDecision(DecisionJournee decision) => decision switch
    {
        DecisionJournee.JourneeComplete => D.Presence.ArbitrerJourneeComplete,
        DecisionJournee.Prorata => D.Presence.ArbitrerJourneeProrata,
        _ => D.Presence.InvaliderJournee,
    };

    /// <summary>Peut-on arbitrer au moins d'une façon ? (pour montrer l'écran)</summary>
    public static bool PeutArbitrer(Func<string, bool> aPermission) =>
        Enum.GetValues<DecisionJournee>().Any(d => aPermission(PermissionDecision(d)));

    public const int MinutesJourneeComplete = 8 * 60;
    public const int MinutesMinimumProrata = 4 * 60;
    public const decimal TauxMinimumProrata = 0.5m;
    public const decimal TauxMaximumProrata = 0.9m;
    public const int JoursArbitrables = 60;

    /// <summary>Identifiant fixe de la décision d'une journée (agent + jour).</summary>
    public static Guid IdArbitrage(Guid idAgent, DateOnly jour)
        => new(SHA256.HashData(Encoding.UTF8.GetBytes($"journee|{idAgent:N}|{jour:yyyy-MM-dd}")).AsSpan(0, 16));

    /// <summary>
    /// Temps de travail : somme des intervalles « arrivée → départ suivant ». Une deuxième arrivée sans départ entre
    /// les deux est ignorée ; si le dernier pointage est une arrivée, la journée est incomplète. Les sorties pendant
    /// le service ne sont pas retirées (ce sont des courses de travail). 8 h complètes = validée d'office, sauf
    /// gardien venu hors planning.
    /// </summary>
    public static EvaluationJournee Evaluer(IEnumerable<Pointage> pointagesDuJour)
    {
        var minutes = 0.0;
        DateTime? ouverte = null;
        var liste = pointagesDuJour.Where(p => !p.EstSupprime).OrderBy(p => p.HeurePoste).ThenBy(p => p.Type).ToList();
        foreach (var p in liste)
        {
            if (p.Type == TypePointage.Entree) ouverte ??= p.HeurePoste;
            else if (ouverte is { } debut)
            {
                minutes += (p.HeurePoste - debut).TotalMinutes;
                ouverte = null;
            }
        }
        var total = (int)Math.Floor(minutes);
        var incomplete = ouverte is not null;
        var horsPlanning = liste.Any(p => p.HorsPlanning);
        return !incomplete && total >= MinutesJourneeComplete && !horsPlanning
            ? new EvaluationJournee(total, false, false, StatutJournee.Validee, 1.0m)
            : new EvaluationJournee(total, incomplete, horsPlanning, StatutJournee.EnAttenteArbitrage, 0.0m);
    }

    /// <summary>Une journée encore ouverte (aujourd'hui, sans départ) n'est pas encore à arbitrer.</summary>
    public static bool AArbitrer(EvaluationJournee e, DateOnly jour, DateOnly aujourdhui)
        => e.Statut == StatutJournee.EnAttenteArbitrage && (!e.Incomplete || jour < aujourdhui) && jour <= aujourdhui;

    /// <summary>Prorata arrondi au dixième INFÉRIEUR, entre 0,5 et 0,9 : 4h00 → 0,5 ; 6h00 → 0,7 ; 7h59 → 0,9.</summary>
    public static decimal TauxProrata(int minutes)
        => Math.Clamp(Math.Floor(minutes * 10m / MinutesJourneeComplete) / 10m, TauxMinimumProrata, TauxMaximumProrata);

    public static bool ProrataPossible(EvaluationJournee e) => !e.Incomplete && e.Minutes >= MinutesMinimumProrata;

    public static decimal ValeurApres(DecisionJournee d, int minutes) => d switch
    {
        DecisionJournee.JourneeComplete => 1.0m,
        DecisionJournee.Prorata => TauxProrata(minutes),
        _ => 0.0m,
    };

    public static StatutJournee StatutApres(DecisionJournee d) => d switch
    {
        DecisionJournee.JourneeComplete => StatutJournee.ValideeParArbitrage,
        DecisionJournee.Prorata => StatutJournee.ValideeAuProrata,
        _ => StatutJournee.Invalidee,
    };

    /// <summary>
    /// Contrôle d'une décision : la journée doit être en attente et finie, pas déjà arbitrée ; motif TOUJOURS
    /// obligatoire ; prorata seulement à partir de 4 heures et pour un pointage complet.
    /// </summary>
    public static string? RaisonRefus(DecisionArbitrage d, EvaluationJournee e, ArbitrageJournee? existant, DateOnly aujourdhui)
    {
        if (!Enum.IsDefined(d.Decision)) return "Décision illisible.";
        if (existant is { EstSupprime: false })
            return existant.Decision == d.Decision ? null : $"Cette journée a déjà été arbitrée ({existant.NomArbitre} : {Libelle(existant.Statut)}).";
        if (string.IsNullOrWhiteSpace(d.Motif)) return "Le motif est obligatoire : il explique la décision (traçabilité).";
        if (!AArbitrer(e, d.Jour, aujourdhui)) return "Cette journée n'est pas en attente d'arbitrage.";
        if (d.Decision == DecisionJournee.Prorata && !ProrataPossible(e))
            return e.Incomplete
                ? "Pointage incomplet (pas de départ) : le prorata n'est pas possible. Validez la journée complète ou invalidez-la."
                : "Moins de 4 heures prestées : le prorata n'est pas possible. Validez la journée complète ou invalidez-la.";
        return null;
    }

    public static ArbitrageJournee Creer(DecisionArbitrage d, EvaluationJournee e, Guid idArbitre, string? nom, DateTime maintenant) => new()
    {
        Id = IdArbitrage(d.IdAgent, d.Jour), IdAgent = d.IdAgent, Jour = d.Jour, Decision = d.Decision,
        Statut = StatutApres(d.Decision), Valeur = ValeurApres(d.Decision, e.Minutes), Minutes = e.Minutes,
        Motif = d.Motif.Trim(), IdArbitre = idArbitre, NomArbitre = nom, DecideLe = maintenant,
    };

    public static string Duree(int minutes) => $"{minutes / 60}h{minutes % 60:00}";

    public static string Libelle(StatutJournee s) => s switch
    {
        StatutJournee.Validee => "validée",
        StatutJournee.ValideeParArbitrage => "validée par arbitrage",
        StatutJournee.ValideeAuProrata => "validée au prorata",
        StatutJournee.Invalidee => "invalidée",
        _ => "en attente d'arbitrage",
    };
}
