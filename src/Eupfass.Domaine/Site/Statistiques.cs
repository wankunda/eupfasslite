using System.Globalization;
using System.Text.RegularExpressions;

namespace Eupfass.Domaine.Site;

// Les chiffres du site public (pages Expériences, Vérification, Paiement, Structures, Contractualisation).
// Décision du 16/12/2026 : comme dans la Suite, ils viennent de DEUX sources :
//   1. l'HISTORIQUE importé par Excel (projets passés, missions, paiements, contrats d'avant Lite) ;
//   2. le CALCUL fait en direct depuis les données de Lite (factures, contrats, projets, structures).
// Si les deux parlent de la même « case » (même projet, structure et période), l'historique l'emporte :
// un chiffre saisi à la main par l'administrateur n'est jamais écrasé par un calcul.
// Le site ne montre que des TOTAUX : aucun nom de patient, aucun numéro de dossier.

/// <summary>Monnaie d'un montant (mêmes valeurs que la Suite).</summary>
public enum Monnaie
{
    CDF = 0,
    USD = 1,
    EURO = 2,
}

// ======================== L'historique importé (tables du serveur seulement) ========================
// Ces tables ne descendent PAS sur les postes : elles ne servent qu'au site. Les projets et structures y sont
// cités par leur NOM (pas d'Id) : un projet d'hier n'a pas besoin d'exister dans Lite.

/// <summary>Un projet de l'historique : période, budget et exécution.</summary>
public class StatProjet
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Designation { get; set; } = string.Empty;
    public string? Sigle { get; set; }
    public string? Bailleur { get; set; }
    public DateOnly? DateDebut { get; set; }
    public DateOnly? DateFin { get; set; }
    public decimal? Budget { get; set; }
    public decimal? Execution { get; set; }
    public decimal? Ineligibles { get; set; }

    /// <summary>Texte affiché à la place du montant (« en cours », « non communiqué »...).</summary>
    public string? BudgetTexte { get; set; }
    public string? ExecutionTexte { get; set; }
    public string? IneligiblesTexte { get; set; }
    public Monnaie Monnaie { get; set; } = Monnaie.USD;
}

/// <summary>Une mission de vérification de l'historique : une structure vérifiée pour une période.</summary>
public class StatMission
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Projet { get; set; } = string.Empty;
    public string Structure { get; set; } = string.Empty;
    public string? TypeStructure { get; set; }
    public string? ZoneSante { get; set; }
    public DateOnly DateDebut { get; set; }
    public DateOnly DateFin { get; set; }
    public int DossiersDeclares { get; set; }
    public int DossiersValides { get; set; }
}

/// <summary>Un paiement de l'historique : ce qu'une structure a déclaré et ce qui a été validé pour un mois.</summary>
public class StatPaiement
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Projet { get; set; } = string.Empty;
    public string Structure { get; set; } = string.Empty;

    /// <summary>Premier jour du mois payé.</summary>
    public DateOnly Mois { get; set; }
    public Monnaie Monnaie { get; set; }
    public decimal MontantDeclare { get; set; }
    public decimal MontantValide { get; set; }
}

/// <summary>Un contrat de l'historique, signé entre un projet et une structure.</summary>
public class StatContrat
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Projet { get; set; } = string.Empty;
    public string Structure { get; set; } = string.Empty;
    public decimal Valeur { get; set; }
    public Monnaie Monnaie { get; set; }
    public DateOnly DateDebut { get; set; }
    public DateOnly DateFin { get; set; }
}

/// <summary>Trace d'un import : qui, quand, quel fichier. Le dernier sert à « Historique importé le ... ».</summary>
public class StatImport
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public DateTime Date { get; set; }
    public Guid IdCompte { get; set; }
    public string NomCompte { get; set; } = string.Empty;
    public string? NomFichier { get; set; }
    public int NombreLignes { get; set; }
}

/// <summary>Tout l'historique, tel que le serveur le garde (ou tel qu'un fichier Excel le propose).</summary>
public sealed record Historique(List<StatProjet> Projets, List<StatMission> Missions, List<StatPaiement> Paiements, List<StatContrat> Contrats)
{
    public static Historique Vide() => new([], [], [], []);
    public int NombreLignes => Projets.Count + Missions.Count + Paiements.Count + Contrats.Count;
}

// ======================== Ce que le site affiche ========================

/// <summary>Un projet tel qu'affiché (historique, ou projet de Lite sans budget).</summary>
public sealed record ProjetVitrine(string Designation, string? Sigle, string? Bailleur, DateOnly? DateDebut, DateOnly? DateFin,
    decimal? Budget, decimal? Execution, decimal? Ineligibles, string? BudgetTexte, string? ExecutionTexte, string? IneligiblesTexte, Monnaie Monnaie)
{
    /// <summary>Adresse de la fiche : /experiences/{Code}. Calculée depuis le nom, donc stable d'un import à l'autre.</summary>
    public string Code => ReglesStatistiques.Code(Designation);
    public decimal? TauxExecution => Budget is > 0 && Execution is not null ? Math.Round(Execution.Value / Budget.Value * 100, 1) : null;
    public decimal? TauxIneligibilite => Execution is > 0 && Ineligibles is not null ? Math.Round(Ineligibles.Value / Execution.Value * 100, 1) : null;
}

public sealed record MissionVitrine(string Projet, string Structure, string? TypeStructure, string? ZoneSante,
    DateOnly DateDebut, DateOnly DateFin, int DossiersDeclares, int DossiersValides)
{
    public int Ecart => DossiersDeclares - DossiersValides;
}

public sealed record PaiementVitrine(string Projet, string Structure, DateOnly Mois, Monnaie Monnaie, decimal MontantDeclare, decimal MontantValide);

public sealed record ContratVitrine(string Projet, string Structure, decimal Valeur, Monnaie Monnaie, DateOnly DateDebut, DateOnly DateFin);

/// <summary>Toutes les lignes que le site peut montrer, déjà fusionnées (historique + calcul).</summary>
public sealed record DonneesVitrine(List<ProjetVitrine> Projets, List<MissionVitrine> Missions, List<PaiementVitrine> Paiements,
    List<ContratVitrine> Contrats, DateTime? DateImport, DateTime DateCalcul)
{
    public static DonneesVitrine Vide(DateTime maintenant) => new([], [], [], [], null, maintenant);
}

/// <summary>Le filtre des pages : un projet (par son code) et/ou une année.</summary>
public sealed record FiltreVitrine(string? Projet = null, int? Annee = null);

public sealed record DossiersParProjet(string Projet, int Missions, int Structures, int DossiersVerifies, int DossiersValides)
{
    public int Ecart => DossiersVerifies - DossiersValides;
    public decimal? TauxValidation => DossiersVerifies > 0 ? Math.Round((decimal)DossiersValides / DossiersVerifies * 100, 1) : null;
}

public sealed record MontantsParLigne(string Projet, string? Structure, Monnaie Monnaie, decimal MontantDeclare, decimal MontantValide)
{
    public decimal Ecart => MontantDeclare - MontantValide;
}

public sealed record ContratsParProjet(string Projet, int Contrats, int Structures, Monnaie Monnaie, decimal Valeur);

public sealed record Montant(Monnaie Monnaie, decimal Valeur);

public sealed record StructureVitrine(string Designation, string? TypeStructure, string? ZoneSante, IReadOnlyList<string> Projets,
    int Missions, int DossiersValides, int Contrats, IReadOnlyList<Montant> MontantsValides);

public sealed record ChiffresCles(int Projets, int Structures, int Missions, int DossiersVerifies, int DossiersValides, int Contrats);

// ======================== Les règles ========================

public static partial class ReglesStatistiques
{
    /// <summary>Clé de comparaison d'un nom : majuscules et espaces en trop ignorés (« Projet  A » = « projet a »).</summary>
    public static string Cle(string? nom) => Espaces().Replace((nom ?? "").Trim(), " ").ToUpperInvariant();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espaces();

    /// <summary>Code d'adresse d'un projet : « Projet Santé 2024 » → « projet-sante-2024 ».</summary>
    public static string Code(string designation)
    {
        var sansAccents = new string(designation.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        var code = NonAlphanumerique().Replace(sansAccents.ToLowerInvariant(), "-").Trim('-');
        return code.Length == 0 ? "projet" : code;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphanumerique();

    public static string Symbole(Monnaie m) => m switch { Monnaie.CDF => "FC", Monnaie.USD => "$", _ => "€" };

    /// <summary>« 12 500 $ » (espace des milliers, sans décimales inutiles).</summary>
    public static string Formater(decimal montant, Monnaie monnaie) =>
        montant.ToString("#,##0.##", CultureInfo.GetCultureInfo("fr-FR")) + " " + Symbole(monnaie);

    /// <summary>Le montant, ou le texte saisi à sa place, ou « — ».</summary>
    public static string Formater(decimal? montant, string? texte, Monnaie monnaie) =>
        montant is { } m ? Formater(m, monnaie) : string.IsNullOrWhiteSpace(texte) ? "—" : texte;

    public static string Pourcent(decimal? taux) => taux is { } t ? t.ToString("0.#", CultureInfo.GetCultureInfo("fr-FR")) + " %" : "—";

    public static string Nombre(int n) => n.ToString("#,##0", CultureInfo.GetCultureInfo("fr-FR"));

    public static string Periode(DateOnly? debut, DateOnly? fin) => (debut, fin) switch
    {
        (null, null) => "—",
        ({ } d, null) => $"Depuis {d.Year}",
        (null, { } f) => $"Jusqu'en {f.Year}",
        ({ } d, { } f) => d.Year == f.Year ? $"{d.Year}" : $"{d.Year} - {f.Year}",
    };

    // ---------------------------------------------------------------- fusion

    /// <summary>
    /// Fusionne l'historique et le calcul de Lite. Une ligne calculée est laissée de côté quand l'historique
    /// occupe déjà la même case (projet + structure + période, et monnaie pour un paiement).
    /// Un projet de Lite absent de l'historique apparaît, sans budget ; présent, il garde les chiffres de l'historique.
    /// </summary>
    public static DonneesVitrine Fusionner(Historique h, DonneesVitrine calcul, DateTime? dateImport)
    {
        var projets = h.Projets.Select(p => new ProjetVitrine(p.Designation, p.Sigle, p.Bailleur, p.DateDebut, p.DateFin,
            p.Budget, p.Execution, p.Ineligibles, p.BudgetTexte, p.ExecutionTexte, p.IneligiblesTexte, p.Monnaie)).ToList();
        var nomsProjets = projets.Select(p => Cle(p.Designation)).ToHashSet();
        projets.AddRange(calcul.Projets.Where(p => nomsProjets.Add(Cle(p.Designation))));

        var missions = h.Missions.Select(m => new MissionVitrine(m.Projet, m.Structure, m.TypeStructure, m.ZoneSante,
            m.DateDebut, m.DateFin, m.DossiersDeclares, m.DossiersValides)).ToList();
        var casesMissions = missions.Select(m => (Cle(m.Projet), Cle(m.Structure), m.DateDebut, m.DateFin)).ToHashSet();
        missions.AddRange(calcul.Missions.Where(m => !casesMissions.Contains((Cle(m.Projet), Cle(m.Structure), m.DateDebut, m.DateFin))));

        var paiements = h.Paiements.Select(p => new PaiementVitrine(p.Projet, p.Structure, p.Mois, p.Monnaie, p.MontantDeclare, p.MontantValide)).ToList();
        var casesPaiements = paiements.Select(p => (Cle(p.Projet), Cle(p.Structure), p.Mois, p.Monnaie)).ToHashSet();
        paiements.AddRange(calcul.Paiements.Where(p => !casesPaiements.Contains((Cle(p.Projet), Cle(p.Structure), p.Mois, p.Monnaie))));

        var contrats = h.Contrats.Select(c => new ContratVitrine(c.Projet, c.Structure, c.Valeur, c.Monnaie, c.DateDebut, c.DateFin)).ToList();
        var casesContrats = contrats.Select(c => (Cle(c.Projet), Cle(c.Structure), c.DateDebut)).ToHashSet();
        contrats.AddRange(calcul.Contrats.Where(c => !casesContrats.Contains((Cle(c.Projet), Cle(c.Structure), c.DateDebut))));

        // Le nom affiché d'un projet est celui de la liste des projets (même s'il est écrit autrement ailleurs)
        var nomAffiche = projets.GroupBy(p => Cle(p.Designation)).ToDictionary(g => g.Key, g => g.First().Designation);
        string Nom(string projet) => nomAffiche.GetValueOrDefault(Cle(projet), projet);

        return new DonneesVitrine(
            projets.OrderBy(p => p.DateDebut ?? DateOnly.MaxValue).ThenBy(p => p.Designation).ToList(),
            missions.Select(m => m with { Projet = Nom(m.Projet) }).ToList(),
            paiements.Select(p => p with { Projet = Nom(p.Projet) }).ToList(),
            contrats.Select(c => c with { Projet = Nom(c.Projet) }).ToList(),
            dateImport, calcul.DateCalcul);
    }

    // ---------------------------------------------------------------- lectures des pages

    public static ProjetVitrine? Projet(DonneesVitrine d, string? code) =>
        string.IsNullOrEmpty(code) ? null : d.Projets.FirstOrDefault(p => p.Code == code);

    /// <summary>Les années présentes dans les chiffres (filtre « Année »), la plus récente d'abord.</summary>
    public static List<int> Annees(DonneesVitrine d) =>
        d.Missions.Select(m => m.DateDebut.Year).Concat(d.Paiements.Select(p => p.Mois.Year)).Concat(d.Contrats.Select(c => c.DateDebut.Year))
            .Distinct().OrderDescending().ToList();

    private static bool Garde(DonneesVitrine d, FiltreVitrine f, string projet, int annee) =>
        (f.Annee is null || f.Annee == annee) && (Projet(d, f.Projet) is not { } p || Cle(p.Designation) == Cle(projet));

    public static List<MissionVitrine> Missions(DonneesVitrine d, FiltreVitrine f) =>
        d.Missions.Where(m => Garde(d, f, m.Projet, m.DateDebut.Year))
            .OrderByDescending(m => m.DateDebut).ThenBy(m => m.Structure).ToList();

    public static List<DossiersParProjet> DossiersParProjet(DonneesVitrine d, FiltreVitrine f) =>
        Missions(d, f).GroupBy(m => m.Projet)
            .Select(g => new DossiersParProjet(g.Key, g.Count(), g.Select(m => Cle(m.Structure)).Distinct().Count(),
                g.Sum(m => m.DossiersDeclares), g.Sum(m => m.DossiersValides)))
            .OrderBy(x => x.Projet).ToList();

    private static IEnumerable<PaiementVitrine> Paiements(DonneesVitrine d, FiltreVitrine f) =>
        d.Paiements.Where(p => Garde(d, f, p.Projet, p.Mois.Year));

    public static List<MontantsParLigne> PaiementsParProjet(DonneesVitrine d, FiltreVitrine f) =>
        Paiements(d, f).GroupBy(p => (p.Projet, p.Monnaie))
            .Select(g => new MontantsParLigne(g.Key.Projet, null, g.Key.Monnaie, g.Sum(p => p.MontantDeclare), g.Sum(p => p.MontantValide)))
            .OrderBy(x => x.Projet).ThenBy(x => x.Monnaie).ToList();

    public static List<MontantsParLigne> PaiementsParStructure(DonneesVitrine d, FiltreVitrine f) =>
        Paiements(d, f).GroupBy(p => (p.Projet, Structure: Cle(p.Structure), p.Monnaie))
            .Select(g => new MontantsParLigne(g.Key.Projet, g.First().Structure, g.Key.Monnaie, g.Sum(p => p.MontantDeclare), g.Sum(p => p.MontantValide)))
            .OrderBy(x => x.Projet).ThenBy(x => x.Structure).ToList();

    public static List<ContratsParProjet> ContratsParProjet(DonneesVitrine d, FiltreVitrine f) =>
        d.Contrats.Where(c => Garde(d, f, c.Projet, c.DateDebut.Year)).GroupBy(c => (c.Projet, c.Monnaie))
            .Select(g => new ContratsParProjet(g.Key.Projet, g.Count(), g.Select(c => Cle(c.Structure)).Distinct().Count(), g.Key.Monnaie, g.Sum(c => c.Valeur)))
            .OrderBy(x => x.Projet).ToList();

    /// <summary>Les structures citées par les missions, paiements ou contrats retenus par le filtre, avec leurs totaux.</summary>
    public static List<StructureVitrine> Structures(DonneesVitrine d, FiltreVitrine f, string? recherche = null)
    {
        var missions = Missions(d, f);
        var paiements = Paiements(d, f).ToList();
        var contrats = d.Contrats.Where(c => Garde(d, f, c.Projet, c.DateDebut.Year)).ToList();
        var noms = missions.Select(m => m.Structure).Concat(paiements.Select(p => p.Structure)).Concat(contrats.Select(c => c.Structure))
            .GroupBy(Cle).Select(g => (Cle: g.Key, Nom: g.First()));
        var cleRecherche = Cle(recherche);

        return noms.Where(n => cleRecherche.Length == 0 || n.Cle.Contains(cleRecherche))
            .Select(n =>
            {
                var sesMissions = missions.Where(m => Cle(m.Structure) == n.Cle).ToList();
                var sesPaiements = paiements.Where(p => Cle(p.Structure) == n.Cle).ToList();
                var sesContrats = contrats.Where(c => Cle(c.Structure) == n.Cle).ToList();
                var derniere = sesMissions.FirstOrDefault();
                return new StructureVitrine(n.Nom,
                    sesMissions.Select(m => m.TypeStructure).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t)),
                    sesMissions.Select(m => m.ZoneSante).FirstOrDefault(z => !string.IsNullOrWhiteSpace(z)),
                    sesMissions.Select(m => m.Projet).Concat(sesPaiements.Select(p => p.Projet)).Concat(sesContrats.Select(c => c.Projet)).Distinct().Order().ToList(),
                    sesMissions.Count, sesMissions.Sum(m => m.DossiersValides), sesContrats.Count,
                    sesPaiements.GroupBy(p => p.Monnaie).Select(g => new Montant(g.Key, g.Sum(p => p.MontantValide))).OrderBy(m => m.Monnaie).ToList());
            })
            .OrderBy(s => s.Designation).ToList();
    }

    public static ChiffresCles Chiffres(DonneesVitrine d) => new(
        d.Projets.Count,
        d.Missions.Select(m => Cle(m.Structure)).Concat(d.Paiements.Select(p => Cle(p.Structure))).Concat(d.Contrats.Select(c => Cle(c.Structure))).Distinct().Count(),
        d.Missions.Count, d.Missions.Sum(m => m.DossiersDeclares), d.Missions.Sum(m => m.DossiersValides), d.Contrats.Count);
}

/// <summary>
/// Le calcul des chiffres depuis les données de Lite (règle pure : le serveur lui passe ses tables).
/// <list type="bullet">
/// <item>Mission : une facture Validée ou Payée = une structure vérifiée pour son mois ;</item>
/// <item>Paiement : une facture Payée (montant déclaré = TP de tous les dossiers, validé = total figé à la validation) ;</item>
/// <item>Contrat : chaque contrat du socle ; le projet est celui de la structure.</item>
/// </list>
/// Les montants de Lite sont tous dans une seule monnaie, réglée dans la configuration du serveur (Site:MonnaieLite).
/// </summary>
public static class CalculVitrine
{
    /// <summary>Nom affiché pour une structure rattachée à aucun projet.</summary>
    public const string HorsProjet = "Hors projet";

    public static DonneesVitrine Calculer(
        IEnumerable<Commun.Projet> projets, IEnumerable<Commun.ZoneSante> zones, IEnumerable<Commun.Structure> structures,
        IEnumerable<Prestations.Factures.Facture> factures, IEnumerable<Prestations.Contrats.Contrat> contrats,
        Monnaie monnaie, DateTime maintenant)
    {
        var lesProjets = projets.Where(p => !p.EstSupprime).ToList();
        var nomProjet = lesProjets.ToDictionary(p => p.Id, p => p.Nom);
        var nomZone = zones.Where(z => !z.EstSupprime).ToDictionary(z => z.Id, z => z.Nom);
        var lesStructures = structures.Where(s => !s.EstSupprime).ToDictionary(s => s.Id);

        string Projet(Guid idStructure) =>
            lesStructures.GetValueOrDefault(idStructure)?.IdProjet is { } id && nomProjet.TryGetValue(id, out var nom) ? nom : HorsProjet;
        string Structure(Guid idStructure) => lesStructures.GetValueOrDefault(idStructure)?.Nom ?? "Structure inconnue";
        string? Zone(Guid idStructure) => lesStructures.GetValueOrDefault(idStructure)?.IdZoneSante is { } id ? nomZone.GetValueOrDefault(id) : null;

        var verifiees = factures
            .Where(f => !f.EstSupprime && f.Etat is Prestations.Factures.EtatFacture.Validee or Prestations.Factures.EtatFacture.Payee
                        && lesStructures.ContainsKey(f.IdStructure))
            .Select(f => (Facture: f, Mois: Mois(f.Periode)))
            .Where(x => x.Mois is not null)
            .ToList();

        var missions = verifiees
            .GroupBy(x => (x.Facture.IdStructure, Mois: x.Mois!.Value))
            .Select(g =>
            {
                var dossiers = g.SelectMany(x => x.Facture.Dossiers).Where(d => !d.EstSupprime).ToList();
                return new MissionVitrine(Projet(g.Key.IdStructure), Structure(g.Key.IdStructure), null, Zone(g.Key.IdStructure),
                    g.Key.Mois, g.Key.Mois.AddMonths(1).AddDays(-1), dossiers.Count,
                    // « Validé » = payable : validés et ajournés, comme le total de la facture
                    dossiers.Count(d => Prestations.Factures.ReglesFactures.CompteDansTotal(d.Etat)));
            }).ToList();

        var paiements = verifiees.Where(x => x.Facture.Etat == Prestations.Factures.EtatFacture.Payee)
            .GroupBy(x => (x.Facture.IdStructure, Mois: x.Mois!.Value))
            .Select(g =>
            {
                var declare = g.SelectMany(x => x.Facture.Dossiers).Where(d => !d.EstSupprime).Sum(Prestations.Factures.ReglesFactures.TpCompte);
                var valide = g.Sum(x => x.Facture.TotalValideFige ?? x.Facture.Dossiers
                    .Where(d => !d.EstSupprime && Prestations.Factures.ReglesFactures.CompteDansTotal(d.Etat)).Sum(Prestations.Factures.ReglesFactures.TpCompte));
                return new PaiementVitrine(Projet(g.Key.IdStructure), Structure(g.Key.IdStructure), g.Key.Mois, monnaie, declare, valide);
            }).ToList();

        var lesContrats = contrats.Where(c => !c.EstSupprime && lesStructures.ContainsKey(c.IdStructure))
            .GroupBy(c => (c.IdStructure, c.DateDebut))
            .Select(g => new ContratVitrine(Projet(g.Key.IdStructure), Structure(g.Key.IdStructure), g.Sum(c => c.ValeurContrat), monnaie,
                g.Key.DateDebut, g.Max(c => c.DateFin)))
            .ToList();

        var projetsVitrine = lesProjets.Select(p => new ProjetVitrine(p.Nom, null, null, null, null, null, null, null, null, null, null, monnaie)).ToList();
        // « Hors projet » n'apparaît dans la liste que s'il porte des chiffres
        if (missions.Concat<object>(paiements).Concat(lesContrats).Any(x => x switch
            {
                MissionVitrine m => m.Projet == HorsProjet,
                PaiementVitrine p => p.Projet == HorsProjet,
                ContratVitrine c => c.Projet == HorsProjet,
                _ => false,
            }))
            projetsVitrine.Add(new ProjetVitrine(HorsProjet, null, null, null, null, null, null, null, null, null, null, monnaie));

        return new DonneesVitrine(projetsVitrine, missions, paiements, lesContrats, null, maintenant);
    }

    /// <summary>« 2026-09 » → 1er septembre 2026 (null si le format est inattendu).</summary>
    public static DateOnly? Mois(string periode) =>
        DateOnly.TryParseExact(periode + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
}
