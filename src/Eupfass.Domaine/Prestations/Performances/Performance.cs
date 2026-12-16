using D = Eupfass.Domaine.Administration.CatalogueDroits;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;

namespace Eupfass.Domaine.Prestations.Performances;

// =====================================================================================
// Contrats de PERFORMANCE (repris de la Suite, Performance.cs et Docs/PERFORMANCE-CONTRATS.md).
// - Chaque PÉRIODE D'ÉVALUATION (1, 3 ou 6 mois depuis le début du contrat), la structure est payée d'un pourcentage
//   de la somme des échéances de la période, qui dépend de son SCORE.
// - Score = moyenne, sur les indicateurs du projet qui comptent pour la performance, de « réalisé ÷ cible » plafonné
//   à 100 %. Le réalisé vient du CONSTATÉ (vérificateur), sinon du DÉCLARÉ (structure) ; sans donnée : 0.
// - Paliers par projet : « à partir de X % de score : Y % payé ». Sous le premier palier : 0 %. La partie non payée est perdue.
// - Le chef de cellule CONFIRME (score et palier figés) ; les mois de la période deviennent alors payables.
// =====================================================================================

public enum ModeSaisieIndicateur
{
    /// <summary>La valeur du mois (le réalisé d'une période = la somme de ses mois).</summary>
    Mensuel = 0,
    /// <summary>Un cumul depuis le début (le réalisé = dernier cumul de la période − dernier cumul d'avant).</summary>
    Cumul = 1,
}

/// <summary>Indicateur du catalogue d'un projet (socle, géré dans Administration).</summary>
public class Indicateur : Entite
{
    public Guid IdProjet { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Libelle { get; set; } = string.Empty;
    public ModeSaisieIndicateur ModeSaisie { get; set; }

    /// <summary>Cible de la période d'évaluation. Sans cible, l'indicateur ne compte pas dans le score.</summary>
    public decimal? Cible { get; set; }
    public bool ComptePerformance { get; set; } = true;
    public bool EstActif { get; set; } = true;
}

/// <summary>Un palier de paiement d'un projet (socle, géré dans Administration).</summary>
public class PalierPerformance : Entite
{
    public Guid IdProjet { get; set; }

    /// <summary>Score minimal (0 à 100) à partir duquel le palier s'applique.</summary>
    public decimal DepuisPourcent { get; set; }

    /// <summary>Part payée (0 à 100).</summary>
    public decimal PourcentagePaye { get; set; }
}

public enum NatureValeur
{
    /// <summary>Déclaré par la structure.</summary>
    Declaree = 0,
    /// <summary>Constaté par le vérificateur : il l'emporte sur le déclaré.</summary>
    Constatee = 1,
}

/// <summary>
/// Valeur d'un indicateur pour une structure et un mois. Son identifiant est CALCULÉ à partir de la structure,
/// de l'indicateur, du mois et de la nature : deux postes hors ligne qui saisissent la même case parlent de la même ligne.
/// </summary>
public class ValeurIndicateur : Entite
{
    public Guid IdStructure { get; set; }
    public Guid IdIndicateur { get; set; }

    /// <summary>« aaaa-mm ».</summary>
    public string Periode { get; set; } = string.Empty;
    public NatureValeur Nature { get; set; }

    /// <summary>Vide = effacée.</summary>
    public decimal? Valeur { get; set; }
    public Guid IdSaisiPar { get; set; }
}

/// <summary>Une évaluation CONFIRMÉE : le score et le palier sont figés (identifiant calculé : contrat + premier mois).</summary>
public class EvaluationPerformance : Entite
{
    public Guid IdContrat { get; set; }
    public string PeriodeDebut { get; set; } = string.Empty;
    public string PeriodeFin { get; set; } = string.Empty;
    public decimal Score { get; set; }
    public decimal PourcentagePaye { get; set; }
    public decimal MontantEcheances { get; set; }
    public decimal MontantDu { get; set; }
    public bool Incomplete { get; set; }
    public string? Observation { get; set; }
    public Guid IdConfirmePar { get; set; }
    public DateOnly ConfirmeLe { get; set; }
}

public enum EtatEvaluation
{
    /// <summary>La période n'est pas finie.</summary>
    EnCours,
    /// <summary>La période est finie : le chef de cellule peut confirmer.</summary>
    AConfirmer,
    Confirmee,
}

/// <summary>Une ligne de l'évaluation : un indicateur, sa cible, ce qui est réalisé.</summary>
public sealed record LigneEvaluation(Indicateur Indicateur, decimal Cible, decimal? Realise, NatureValeur? Source, decimal PourcentAtteint);

/// <summary>La performance d'un contrat sur une période (calculée, ou figée si confirmée).</summary>
public sealed record EvaluationCalculee(string PeriodeDebut, string PeriodeFin, EtatEvaluation Etat, List<LigneEvaluation> Lignes,
    decimal Score, decimal PourcentagePaye, decimal MontantEcheances, decimal MontantDu, bool Incomplete, EvaluationPerformance? Confirmation);

/// <summary>Une case du tableau de saisie.</summary>
public sealed record ValeurSaisie(Guid IdIndicateur, decimal? Valeur);

/// <summary>Contenu de l'opération « SaisirValeursIndicateurs » : les valeurs d'une structure pour un mois.</summary>
public sealed record SaisieValeursIndicateurs(Guid IdStructure, string Periode, NatureValeur Nature, List<ValeurSaisie> Valeurs);

/// <summary>Contenu de l'opération « ConfirmerPerformance ».</summary>
public sealed record ConfirmationPerformance(Guid IdContrat, string PeriodeDebut, string? Observation);

/// <summary>Règles pures des contrats de performance, partagées par le poste et le serveur.</summary>
public static class ReglesPerformance
{
    /// <summary>Codes de la Suite : le déclaré se saisit en Validation, le constaté par le vérificateur.</summary>
    public static string PermissionSaisie(NatureValeur nature) =>
        nature == NatureValeur.Declaree ? D.Validation.SaisirPrestationsCS : D.Verification.SaisirPrestationsVerifiees;

    public static readonly IReadOnlyList<int> PeriodesPossibles = [1, 3, 6];
    public const int LongueurObservation = 500;

    public static string LibellePeriode(int mois) => mois switch { 1 => "Mensuelle", 3 => "Trimestrielle", 6 => "Semestrielle", _ => $"{mois} mois" };

    public static string Libelle(EtatEvaluation e) => e switch
    {
        EtatEvaluation.EnCours => "En cours",
        EtatEvaluation.AConfirmer => "À confirmer",
        _ => "Confirmée",
    };

    public static string Libelle(NatureValeur n) => n == NatureValeur.Constatee ? "Constaté" : "Déclaré";

    /// <summary>Les périodes d'évaluation : des blocs de n mois depuis le mois de début du contrat (le dernier peut être plus court).</summary>
    public static List<(string Debut, string Fin)> Periodes(DateOnly debutContrat, DateOnly finContrat, int nombreMois)
    {
        var liste = new List<(string, string)>();
        if (nombreMois <= 0) return liste;
        var fin = ReglesEcheancier.Mois(finContrat);
        for (var debut = ReglesEcheancier.Mois(debutContrat); debut <= fin; debut = debut.AddMonths(nombreMois))
        {
            var dernier = debut.AddMonths(nombreMois - 1);
            if (dernier > fin) dernier = fin;
            liste.Add((ReglesEcheancier.Periode(debut), ReglesEcheancier.Periode(dernier)));
        }
        return liste;
    }

    /// <summary>Contrôle de l'ensemble des paliers d'un projet (null = correct).</summary>
    public static string? ControlerPaliers(IReadOnlyList<PalierPerformance> paliers)
    {
        if (paliers.Count == 0) return "Il faut au moins un palier.";
        foreach (var p in paliers)
            if (RaisonRefusPalier(p) is { } refus) return refus;
        if (paliers.Select(p => p.DepuisPourcent).Distinct().Count() != paliers.Count) return "Deux paliers commencent au même pourcentage.";
        var tries = paliers.OrderBy(p => p.DepuisPourcent).ToList();
        for (var i = 1; i < tries.Count; i++)
            if (tries[i].PourcentagePaye < tries[i - 1].PourcentagePaye)
                return "Un meilleur score ne peut pas être payé moins qu'un score plus faible : les pourcentages payés doivent augmenter avec les paliers.";
        return null;
    }

    /// <summary>Contrôle d'UN palier (utilisé aussi par le socle).</summary>
    public static string? RaisonRefusPalier(PalierPerformance p)
    {
        if (p.IdProjet == Guid.Empty) return "Choisissez le projet du palier.";
        if (p.DepuisPourcent is < 0 or > 100) return "« À partir de » : un pourcentage entre 0 et 100.";
        if (p.PourcentagePaye is < 0 or > 100) return "« Pourcentage payé » : un pourcentage entre 0 et 100.";
        if (decimal.Round(p.DepuisPourcent, 2) != p.DepuisPourcent || decimal.Round(p.PourcentagePaye, 2) != p.PourcentagePaye)
            return "Les pourcentages ont deux décimales au plus.";
        return null;
    }

    /// <summary>Pourcentage payé pour un score : celui du plus haut palier atteint ; 0 sous le premier palier.</summary>
    public static decimal PourcentagePaye(IEnumerable<PalierPerformance> paliers, decimal score) =>
        paliers.Where(p => !p.EstSupprime && p.DepuisPourcent <= score).OrderByDescending(p => p.DepuisPourcent)
            .Select(p => p.PourcentagePaye).FirstOrDefault();

    /// <summary>Réalisé ÷ cible en %, plafonné à 100, jamais négatif ; sans donnée : 0.</summary>
    public static decimal PourcentAtteint(decimal cible, decimal? realise)
    {
        if (realise is not { } r || cible <= 0 || r <= 0) return 0;
        return decimal.Round(Math.Min(100m, r / cible * 100m), 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>Score = moyenne des pourcentages atteints (0 si aucun indicateur).</summary>
    public static decimal Score(IReadOnlyCollection<decimal> pourcentages) =>
        pourcentages.Count == 0 ? 0 : decimal.Round(pourcentages.Average(), 2, MidpointRounding.AwayFromZero);

    /// <summary>Montant dû : somme des échéances × pourcentage payé, arrondi au centime.</summary>
    public static decimal MontantDu(decimal montantEcheances, decimal pourcentagePaye) =>
        decimal.Round(montantEcheances * pourcentagePaye / 100m, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Réalisé d'un indicateur sur [debut, fin]. Mensuel : somme des mois saisis. Cumul : dernier cumul de la période −
    /// dernier cumul d'avant (0 s'il n'y en a pas). Aucune valeur dans la période : null.
    /// </summary>
    public static decimal? Realise(ModeSaisieIndicateur mode, IEnumerable<(string Periode, decimal? Valeur)> serie, string debut, string fin)
    {
        var valeurs = serie.Where(s => s.Valeur is not null).Select(s => (s.Periode, Valeur: s.Valeur!.Value)).ToList();
        var dedans = valeurs.Where(s => string.CompareOrdinal(s.Periode, debut) >= 0 && string.CompareOrdinal(s.Periode, fin) <= 0).ToList();
        if (dedans.Count == 0) return null;
        if (mode == ModeSaisieIndicateur.Mensuel) return dedans.Sum(s => s.Valeur);
        var dernier = dedans.OrderBy(s => s.Periode, StringComparer.Ordinal).Last().Valeur;
        var avant = valeurs.Where(s => string.CompareOrdinal(s.Periode, debut) < 0).OrderBy(s => s.Periode, StringComparer.Ordinal)
            .Select(s => (decimal?)s.Valeur).LastOrDefault() ?? 0;
        return dernier - avant;
    }

    /// <summary>Les indicateurs qui comptent dans le score d'un projet : actifs, « performance », avec une cible.</summary>
    public static List<Indicateur> IndicateursDuScore(IEnumerable<Indicateur> indicateurs, Guid? idProjet) =>
        [.. indicateurs.Where(i => !i.EstSupprime && i.EstActif && i.ComptePerformance && i.Cible > 0 && i.IdProjet == idProjet)
            .OrderBy(i => i.Code, StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// Les évaluations d'un contrat de performance, une par période. Une période confirmée garde ses chiffres figés ;
    /// les autres sont recalculées à partir des valeurs saisies.
    /// </summary>
    /// <param name="indicateurs">Les indicateurs du score (voir <see cref="IndicateursDuScore"/>).</param>
    /// <param name="valeurs">Les valeurs saisies pour la structure du contrat.</param>
    public static List<EvaluationCalculee> Evaluer(Contrat contrat, IReadOnlyList<Echeance> echeances, IReadOnlyList<Indicateur> indicateurs,
        IReadOnlyList<PalierPerformance> paliers, IEnumerable<ValeurIndicateur> valeurs, IEnumerable<EvaluationPerformance> confirmees, DateOnly aujourdhui)
    {
        var listeValeurs = valeurs.Where(v => !v.EstSupprime && v.IdStructure == contrat.IdStructure).ToList();
        var parDebut = confirmees.Where(e => e.IdContrat == contrat.Id && !e.EstSupprime).ToDictionary(e => e.PeriodeDebut);
        var moisCourant = ReglesEcheancier.Periode(ReglesEcheancier.Mois(aujourdhui));
        var resultat = new List<EvaluationCalculee>();

        foreach (var (debut, fin) in Periodes(contrat.DateDebut, contrat.DateFin, contrat.PeriodeEvaluation))
        {
            var lignes = indicateurs.Select(i =>
            {
                var serie = listeValeurs.Where(v => v.IdIndicateur == i.Id).ToList();
                var constate = Realise(i.ModeSaisie, serie.Where(v => v.Nature == NatureValeur.Constatee).Select(v => (v.Periode, v.Valeur)), debut, fin);
                var declare = Realise(i.ModeSaisie, serie.Where(v => v.Nature == NatureValeur.Declaree).Select(v => (v.Periode, v.Valeur)), debut, fin);
                var realise = constate ?? declare;
                NatureValeur? source = constate is not null ? NatureValeur.Constatee : declare is not null ? NatureValeur.Declaree : null;
                return new LigneEvaluation(i, i.Cible!.Value, realise, source, PourcentAtteint(i.Cible!.Value, realise));
            }).ToList();
            var montant = echeances.Where(e => string.CompareOrdinal(e.Periode, debut) >= 0 && string.CompareOrdinal(e.Periode, fin) <= 0).Sum(e => e.Montant);

            if (parDebut.TryGetValue(debut, out var c))
            {
                resultat.Add(new(debut, fin, EtatEvaluation.Confirmee, lignes, c.Score, c.PourcentagePaye, c.MontantEcheances, c.MontantDu, c.Incomplete, c));
                continue;
            }
            var score = Score([.. lignes.Select(l => l.PourcentAtteint)]);
            var pourcentage = PourcentagePaye(paliers, score);
            var etat = string.CompareOrdinal(fin, moisCourant) < 0 ? EtatEvaluation.AConfirmer : EtatEvaluation.EnCours;
            resultat.Add(new(debut, fin, etat, lignes, score, pourcentage, montant, MontantDu(montant, pourcentage),
                lignes.Count == 0 || lignes.Any(l => l.Realise is null), null));
        }
        return resultat;
    }

    /// <summary>
    /// Ce qui est dû pour chaque mois d'une période confirmée : l'échéance au pourcentage du palier ; le dernier mois
    /// absorbe l'arrondi. Les mois sans période confirmée ne sont pas dans le résultat (pas encore dus).
    /// </summary>
    public static Dictionary<string, decimal?> DuParMois(IReadOnlyList<Echeance> echeances, IEnumerable<EvaluationPerformance> confirmees)
    {
        var dus = new Dictionary<string, decimal?>();
        foreach (var e in confirmees)
        {
            var mois = echeances.Where(x => string.CompareOrdinal(x.Periode, e.PeriodeDebut) >= 0 && string.CompareOrdinal(x.Periode, e.PeriodeFin) <= 0).ToList();
            if (mois.Count == 0) continue;
            var parts = mois.Select(x => MontantDu(x.Montant, e.PourcentagePaye)).ToList();
            parts[^1] = e.MontantDu - parts.Take(parts.Count - 1).Sum();
            for (var i = 0; i < mois.Count; i++) dus[mois[i].Periode] = parts[i];
        }
        return dus;
    }

    /// <summary>Contrôle d'une confirmation (null = permis). Le serveur la refait avec SES valeurs.</summary>
    public static string? RaisonRefusConfirmation(ConfirmationPerformance c, Contrat? contrat, IReadOnlyList<EvaluationCalculee> evaluations,
        IReadOnlyList<PalierPerformance> paliers)
    {
        if (contrat is null || contrat.EstSupprime) return "Contrat introuvable.";
        if (contrat.TypeContrat != TypeContrat.Performance) return "Ce contrat n'est pas un contrat de performance.";
        var e = evaluations.FirstOrDefault(x => x.PeriodeDebut == c.PeriodeDebut);
        if (e is null) return "Cette période ne fait pas partie du contrat.";
        if (e.Etat == EtatEvaluation.Confirmee) return "Cette période est déjà confirmée.";
        if (e.Etat == EtatEvaluation.EnCours) return "La période n'est pas finie : on la confirme le mois qui suit sa fin.";
        if (e.Lignes.Count == 0) return "Le projet de la structure n'a aucun indicateur avec une cible qui compte pour la performance.";
        if (ControlerPaliers([.. paliers.Where(p => !p.EstSupprime)]) is { } refus) return $"Paliers du projet : {refus}";
        if (c.Observation is { Length: > LongueurObservation }) return $"L'observation ne dépasse pas {LongueurObservation} caractères.";
        return null;
    }

    public static EvaluationPerformance Confirmer(ConfirmationPerformance c, EvaluationCalculee e, Guid idActeur, DateOnly aujourdhui) => new()
    {
        Id = IdEvaluation(c.IdContrat, c.PeriodeDebut), IdContrat = c.IdContrat, PeriodeDebut = e.PeriodeDebut, PeriodeFin = e.PeriodeFin,
        Score = e.Score, PourcentagePaye = e.PourcentagePaye, MontantEcheances = e.MontantEcheances, MontantDu = e.MontantDu,
        Incomplete = e.Incomplete, Observation = string.IsNullOrWhiteSpace(c.Observation) ? null : c.Observation.Trim(),
        IdConfirmePar = idActeur, ConfirmeLe = aujourdhui,
    };

    /// <summary>Contrôle d'une saisie de valeurs (null = permis).</summary>
    /// <param name="indicateurs">Tous les indicateurs connus.</param>
    /// <param name="periodesConfirmees">Les périodes confirmées des contrats de la structure : leurs valeurs sont figées.</param>
    public static string? RaisonRefusSaisie(SaisieValeursIndicateurs s, Structure? structure, IEnumerable<Indicateur> indicateurs,
        IEnumerable<EvaluationPerformance> periodesConfirmees, DateOnly aujourdhui)
    {
        if (structure is null || structure.EstSupprime) return "Structure introuvable.";
        if (ReglesEcheancier.DepuisPeriode(s.Periode) is not { } mois) return "Choisissez le mois (aaaa-mm).";
        if (mois > ReglesEcheancier.Mois(aujourdhui)) return "On ne saisit pas les valeurs d'un mois qui n'a pas commencé.";
        if (s.Valeurs.Count == 0) return "Aucune valeur à enregistrer.";
        if (periodesConfirmees.Any(e => !e.EstSupprime && string.CompareOrdinal(s.Periode, e.PeriodeDebut) >= 0 && string.CompareOrdinal(s.Periode, e.PeriodeFin) <= 0))
            return "Ce mois fait partie d'une période dont la performance est déjà confirmée : ses valeurs ne changent plus.";
        var parId = indicateurs.Where(i => !i.EstSupprime).ToDictionary(i => i.Id);
        foreach (var v in s.Valeurs)
        {
            if (!parId.TryGetValue(v.IdIndicateur, out var i) || i.IdProjet != structure.IdProjet)
                return "Un indicateur ne fait pas partie du projet de la structure.";
            if (v.Valeur < 0) return $"« {i.Code} » : la valeur ne peut pas être négative.";
        }
        return null;
    }

    /// <summary>
    /// Applique la saisie : met à jour les lignes existantes et renvoie les nouvelles à ajouter.
    /// <paramref name="existantes"/> : les lignes déjà en base pour ces identifiants.
    /// </summary>
    public static List<ValeurIndicateur> Appliquer(SaisieValeursIndicateurs s, IEnumerable<ValeurIndicateur> existantes, Guid idActeur)
    {
        var parId = existantes.ToDictionary(v => v.Id);
        var nouvelles = new List<ValeurIndicateur>();
        foreach (var v in s.Valeurs)
        {
            var id = IdValeur(s.IdStructure, v.IdIndicateur, s.Periode, s.Nature);
            if (parId.TryGetValue(id, out var ligne))
            {
                ligne.Valeur = v.Valeur;
                ligne.EstSupprime = false;
                ligne.IdSaisiPar = idActeur;
            }
            else if (v.Valeur is not null)
                nouvelles.Add(new ValeurIndicateur
                {
                    Id = id, IdStructure = s.IdStructure, IdIndicateur = v.IdIndicateur, Periode = s.Periode, Nature = s.Nature,
                    Valeur = v.Valeur, IdSaisiPar = idActeur,
                });
        }
        return nouvelles;
    }

    /// <summary>Les identifiants des lignes que touche une saisie.</summary>
    public static List<Guid> IdsValeurs(SaisieValeursIndicateurs s) =>
        [.. s.Valeurs.Select(v => IdValeur(s.IdStructure, v.IdIndicateur, s.Periode, s.Nature))];

    public static Guid IdValeur(Guid idStructure, Guid idIndicateur, string periode, NatureValeur nature) =>
        IdCalcule($"valeur|{idStructure}|{idIndicateur}|{periode}|{(int)nature}");

    public static Guid IdEvaluation(Guid idContrat, string periodeDebut) => IdCalcule($"evaluation|{idContrat}|{periodeDebut}");

    /// <summary>Un identifiant toujours le même pour le même texte (les 16 premiers octets de son empreinte SHA-256).</summary>
    private static Guid IdCalcule(string cle) => new(SHA256.HashData(Encoding.UTF8.GetBytes(cle)).AsSpan(0, 16));

    public static string FormaterPourcent(decimal valeur) => valeur.ToString("0.##", CultureInfo.GetCultureInfo("fr-FR")) + " %";
}
