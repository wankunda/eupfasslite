using System.Globalization;
using Eupfass.Domaine.Commun;

namespace Eupfass.Domaine.Prestations.Contrats;

// =====================================================================================
// Mensualités des contrats AU FORFAIT et DE PERFORMANCE (repris de la Suite, Echeancier.cs).
// - L'ÉCHÉANCIER n'est jamais stocké : il est recalculé à partir de la valeur d'origine, des dates et des avenants
//   (qui ne se suppriment jamais). Il reste donc toujours d'accord avec l'historique.
// - Règle « étaler le reste » : un avenant ne réécrit JAMAIS le passé. À partir de son MOIS D'APPLICATION, il étale
//   « nouvelle valeur − ce qui était déjà prévu avant ce mois » sur les mois restants jusqu'à la (nouvelle) fin.
// - Mois civils entiers ; arrondi au centime, le dernier mois de chaque étalement absorbe le reste.
// - Ce qui est stocké : les PAIEMENTS (PaiementMensualite), un par versement.
// =====================================================================================

/// <summary>Une ligne de l'échéancier : le montant prévu pour un mois (à 100 %).</summary>
/// <param name="Mois">Premier jour du mois.</param>
/// <param name="NumeroAvenant">N° de l'avenant qui a fixé ce montant (null = contrat d'origine).</param>
public sealed record Echeance(DateOnly Mois, decimal Montant, int? NumeroAvenant)
{
    /// <summary>« aaaa-mm », comme la période d'une facture.</summary>
    public string Periode => ReglesEcheancier.Periode(Mois);
}

/// <summary>Ce qu'un avenant change à l'échéancier.</summary>
public sealed record ChangementEcheancier(int Numero, DateOnly MoisApplication, decimal? NouvelleValeur, DateOnly? NouvelleFin);

/// <summary>Où en est le paiement d'une mensualité.</summary>
public enum EtatMensualite
{
    AVenir,
    Impayee,
    Partielle,
    Payee,
    /// <summary>Performance : la période n'est pas encore confirmée, rien n'est encore dû.</summary>
    AEvaluer,
    /// <summary>Performance : période confirmée sous le premier palier (0 %).</summary>
    RienADu,
}

/// <summary>Une mensualité : l'échéance, ce qui est dû (null = pas encore évalué), ce qui est payé.</summary>
/// <param name="EstEchue">Le mois est commencé.</param>
public sealed record LigneMensualite(Echeance Echeance, decimal? Du, decimal Paye, EtatMensualite Etat, bool EstEchue)
{
    /// <summary>Ce qu'on peut encore payer pour ce mois.</summary>
    public decimal ResteAPayer => Math.Max(0, (Du ?? 0) - Paye);
}

/// <summary>Un versement d'une mensualité (saisi par la Validation, comme le paiement d'une facture).</summary>
public class PaiementMensualite : Entite
{
    public Guid IdContrat { get; set; }

    /// <summary>« aaaa-mm » : le mois payé.</summary>
    public string Periode { get; set; } = string.Empty;
    public decimal Montant { get; set; }
    public DateOnly DatePaiement { get; set; }
    public string? Reference { get; set; }
    public Guid IdSaisiPar { get; set; }
}

/// <summary>Ce que le formulaire de paiement envoie (contenu de l'opération « PayerMensualite »).</summary>
/// <param name="IdPaiement">Choisi par le poste.</param>
public sealed record SaisiePaiementMensualite(Guid IdPaiement, Guid IdContrat, string Periode, decimal Montant, DateOnly? DatePaiement, string? Reference);

/// <summary>Effet d'un avenant sur l'échéancier (formulaire d'avenant, contrôle du serveur).</summary>
public sealed record ApercuAvenant(bool ChangeLEcheancier, DateOnly MoisApplication, decimal MensuelAvant, decimal MensuelApres,
    decimal DejaPrevu, decimal Reste, int MoisRestants, string? Erreur);

/// <summary>Règles pures de l'échéancier et des mensualités, partagées par le poste et le serveur.</summary>
public static class ReglesEcheancier
{
    public const int LongueurReference = 100;

    /// <summary>Premier jour du mois de cette date.</summary>
    public static DateOnly Mois(DateOnly date) => new(date.Year, date.Month, 1);

    public static string Periode(DateOnly mois) => mois.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    /// <summary>« 2026-09 » → 1er septembre 2026 (null si le texte n'est pas une période).</summary>
    public static DateOnly? DepuisPeriode(string? periode) =>
        DateOnly.TryParseExact((periode ?? "") + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    /// <summary>Nombre de mois civils entre deux dates, mois de début et de fin compris (0 si la fin est avant le début).</summary>
    public static int NombreMois(DateOnly debut, DateOnly fin) => Math.Max(0, (fin.Year - debut.Year) * 12 + fin.Month - debut.Month + 1);

    /// <summary>Partage un montant en parts égales au centime ; la dernière part absorbe le reste de l'arrondi.</summary>
    public static List<decimal> Repartir(decimal total, int nombre)
    {
        if (nombre <= 0) return [];
        var part = Math.Truncate(total / nombre * 100m) / 100m;
        var parts = Enumerable.Repeat(part, nombre).ToList();
        parts[^1] = total - part * (nombre - 1);
        return parts;
    }

    /// <summary>
    /// L'échéancier : une ligne par mois. Les avenants sont pris dans l'ordre de leurs numéros ; ceux qui ne changent
    /// ni la valeur ni la fin sont sans effet.
    /// </summary>
    public static List<Echeance> Calculer(DateOnly debut, DateOnly finInitiale, decimal valeurInitiale, IEnumerable<ChangementEcheancier> avenants)
    {
        var premier = Mois(debut);
        var echeances = Repartir(valeurInitiale, NombreMois(debut, finInitiale))
            .Select((m, i) => new Echeance(premier.AddMonths(i), m, null)).ToList();
        var valeur = valeurInitiale;
        var fin = Mois(finInitiale);

        foreach (var a in avenants.OrderBy(a => a.Numero))
        {
            var nouvelleValeur = a.NouvelleValeur ?? valeur;
            var nouvelleFin = a.NouvelleFin is { } f ? Mois(f) : fin;
            if (nouvelleValeur == valeur && nouvelleFin == fin) continue;

            // Le mois d'application ne peut pas laisser un trou : au plus le mois qui suit le dernier mois prévu
            var application = Mois(a.MoisApplication);
            var limite = echeances.Count > 0 ? echeances[^1].Mois.AddMonths(1) : premier;
            if (application > limite) application = limite;
            if (application < premier) application = premier;

            var conserves = echeances.Where(e => e.Mois < application).ToList();
            var parts = Repartir(nouvelleValeur - conserves.Sum(e => e.Montant), NombreMois(application, nouvelleFin));
            conserves.AddRange(parts.Select((m, i) => new Echeance(application.AddMonths(i), m, a.Numero)));
            echeances = conserves;
            valeur = nouvelleValeur;
            fin = nouvelleFin;
        }
        return echeances;
    }

    /// <summary>
    /// L'échéancier d'un contrat. La valeur et la fin D'ORIGINE sont celles d'avant le premier avenant
    /// (le contrat garde les valeurs en vigueur).
    /// </summary>
    public static List<Echeance> Calculer(Contrat contrat, IEnumerable<Avenant> avenants)
    {
        var liste = avenants.Where(a => a.IdContrat == contrat.Id && !a.EstSupprime).OrderBy(a => a.Numero).ToList();
        var premier = liste.FirstOrDefault();
        return Calculer(contrat.DateDebut, premier?.FinAvant ?? contrat.DateFin, premier?.ValeurAvant ?? contrat.ValeurContrat,
            liste.Select(Changement));
    }

    private static ChangementEcheancier Changement(Avenant a) =>
        new(a.Numero, a.MoisApplication ?? Mois(a.DateEffet), a.NouvelleValeur, a.NouvelleFin);

    /// <summary>
    /// Mois à partir duquel un avenant s'applique : le mois de sa date d'effet s'il n'a encore aucun paiement,
    /// sinon le premier mois suivant sans paiement (au plus le mois qui suit le dernier mois prévu).
    /// </summary>
    public static DateOnly MoisApplication(DateOnly dateEffet, IEnumerable<DateOnly> moisDejaPayes, DateOnly dernierMoisPrevu)
    {
        var pris = moisDejaPayes.Select(Mois).ToHashSet();
        var mois = Mois(dateEffet);
        while (pris.Contains(mois)) mois = mois.AddMonths(1);
        var limite = Mois(dernierMoisPrevu).AddMonths(1);
        return mois > limite ? limite : mois;
    }

    /// <summary>
    /// Aperçu d'un avenant sur un contrat au forfait ou de performance : mois d'application, mensuel avant et après,
    /// et l'erreur éventuelle (plus de mois à étaler, valeur pas plus grande que ce qui est déjà prévu).
    /// </summary>
    public static ApercuAvenant Apercu(SaisieAvenant saisie, Contrat contrat, IEnumerable<Avenant> avenants,
        IEnumerable<PaiementMensualite> paiements, DateOnly aujourdhui)
    {
        var listeAvenants = avenants.Where(a => a.IdContrat == contrat.Id && !a.EstSupprime).ToList();
        var avant = Calculer(contrat, listeAvenants);
        var effet = saisie.DateEffet ?? aujourdhui;
        var finActuelle = Mois(contrat.DateFin);
        var valeur = saisie.NouvelleValeur ?? contrat.ValeurContrat;
        var fin = saisie.NouvelleFin is { } nf ? Mois(nf) : finActuelle;
        var change = valeur != contrat.ValeurContrat || fin != finActuelle;
        var moisPayes = paiements.Where(p => p.IdContrat == contrat.Id && !p.EstSupprime && p.Montant > 0)
            .Select(p => DepuisPeriode(p.Periode)).OfType<DateOnly>();
        var dernier = avant.Count > 0 ? avant[^1].Mois : Mois(contrat.DateDebut);
        var application = MoisApplication(effet, moisPayes, dernier);
        if (!change)
            return new(false, application, MensuelAu(avant, application), MensuelAu(avant, application), 0, 0, 0, null);

        var numero = listeAvenants.Count == 0 ? 1 : listeAvenants.Max(a => a.Numero) + 1;
        var premier = listeAvenants.OrderBy(a => a.Numero).FirstOrDefault();
        var apres = Calculer(contrat.DateDebut, premier?.FinAvant ?? contrat.DateFin, premier?.ValeurAvant ?? contrat.ValeurContrat,
            listeAvenants.Select(Changement).Append(new ChangementEcheancier(numero, application, saisie.NouvelleValeur, saisie.NouvelleFin)));
        var dejaPrevu = avant.Where(e => e.Mois < application).Sum(e => e.Montant);
        var restants = NombreMois(application, fin);
        var reste = valeur - dejaPrevu;
        string? erreur = null;
        if (restants <= 0)
            erreur = $"Il ne reste aucun mois à partir de {application:MM/yyyy} : prolongez le contrat dans le même avenant.";
        else if (reste <= 0)
            erreur = $"La nouvelle valeur ({valeur:N2}) ne dépasse pas ce qui est déjà prévu avant {application:MM/yyyy} ({dejaPrevu:N2}) : il ne resterait rien à étaler.";
        return new(true, application, MensuelAu(avant, application), MensuelAu(apres, application), dejaPrevu, reste, restants, erreur);
    }

    /// <summary>Montant de l'échéance d'un mois (la dernière si le mois est au-delà ; 0 si l'échéancier est vide).</summary>
    public static decimal MensuelAu(IReadOnlyList<Echeance> echeances, DateOnly mois) =>
        echeances.FirstOrDefault(e => e.Mois == Mois(mois))?.Montant ?? echeances.LastOrDefault()?.Montant ?? 0;

    /// <summary>Total des échéances dont le mois est commencé à cette date.</summary>
    public static decimal EchuAu(IEnumerable<Echeance> echeances, DateOnly date) =>
        echeances.Where(e => e.Mois <= Mois(date)).Sum(e => e.Montant);

    /// <summary>
    /// Les mensualités d'un contrat au forfait ou de performance.
    /// Forfait : chaque échéance est due. Performance : seuls les mois d'une période CONFIRMÉE sont dus, au pourcentage
    /// du palier ; le dernier mois de la période absorbe l'arrondi pour que la somme fasse le montant dû confirmé.
    /// </summary>
    public static List<LigneMensualite> Mensualites(Contrat contrat, IEnumerable<Avenant> avenants, IEnumerable<PaiementMensualite> paiements,
        IEnumerable<Performances.EvaluationPerformance> evaluations, DateOnly aujourdhui)
    {
        var echeances = Calculer(contrat, avenants);
        var payes = paiements.Where(p => p.IdContrat == contrat.Id && !p.EstSupprime)
            .GroupBy(p => p.Periode).ToDictionary(g => g.Key, g => g.Sum(p => p.Montant));
        var dus = contrat.TypeContrat == TypeContrat.Performance
            ? Performances.ReglesPerformance.DuParMois(echeances, evaluations.Where(e => e.IdContrat == contrat.Id && !e.EstSupprime))
            : echeances.ToDictionary(e => e.Periode, e => (decimal?)e.Montant);
        var moisCourant = Mois(aujourdhui);

        return [.. echeances.Select(e =>
        {
            var paye = payes.GetValueOrDefault(e.Periode);
            var du = dus.GetValueOrDefault(e.Periode);
            return new LigneMensualite(e, du, paye, Etat(du, paye, e.Mois, moisCourant), e.Mois <= moisCourant);
        })];
    }

    private static EtatMensualite Etat(decimal? du, decimal paye, DateOnly mois, DateOnly moisCourant)
    {
        if (du is not { } montant) return EtatMensualite.AEvaluer;
        if (montant == 0) return EtatMensualite.RienADu;
        if (paye >= montant) return EtatMensualite.Payee;
        if (paye > 0) return EtatMensualite.Partielle;
        return mois > moisCourant ? EtatMensualite.AVenir : EtatMensualite.Impayee;
    }

    public static string Libelle(EtatMensualite e) => e switch
    {
        EtatMensualite.AVenir => "À venir",
        EtatMensualite.Impayee => "Échue, non payée",
        EtatMensualite.Partielle => "Payée en partie",
        EtatMensualite.Payee => "Payée",
        EtatMensualite.AEvaluer => "À évaluer",
        EtatMensualite.RienADu => "Rien à payer (score insuffisant)",
        _ => "",
    };

    /// <summary>Contrôle d'un paiement de mensualité (null = permis). Le paiement anticipé d'un forfait est permis.</summary>
    public static string? RaisonRefusPaiement(SaisiePaiementMensualite s, Contrat? contrat, IReadOnlyList<LigneMensualite> lignes, DateOnly aujourdhui)
    {
        if (contrat is null || contrat.EstSupprime) return "Contrat introuvable.";
        if (contrat.TypeContrat == TypeContrat.AchatPrestation) return "Ce contrat est payé sur factures : saisissez le paiement sur la facture.";
        if (s.Montant <= 0) return "Le montant payé doit être plus grand que 0.";
        if (decimal.Round(s.Montant, 2) != s.Montant) return "Le montant a deux décimales au plus.";
        if (s.DatePaiement is not { } date) return "Indiquez la date du paiement.";
        if (date > aujourdhui) return "La date du paiement ne peut pas être dans le futur.";
        if (s.Reference is { Length: > LongueurReference }) return $"La référence ne dépasse pas {LongueurReference} caractères.";
        var ligne = lignes.FirstOrDefault(l => l.Echeance.Periode == s.Periode);
        if (ligne is null) return "Ce mois ne fait pas partie de l'échéancier du contrat.";
        if (ligne.Du is null) return "Ce mois n'est pas encore payable : la performance de sa période doit d'abord être confirmée.";
        if (ligne.ResteAPayer <= 0) return "Cette mensualité est déjà entièrement payée (ou il n'y a rien à payer).";
        if (s.Montant > ligne.ResteAPayer)
            return $"Le montant ({s.Montant:N2}) dépasse ce qui reste à payer pour {s.Periode} ({ligne.ResteAPayer:N2}).";
        return null;
    }

    public static PaiementMensualite Appliquer(SaisiePaiementMensualite s, Guid idActeur) => new()
    {
        Id = s.IdPaiement, IdContrat = s.IdContrat, Periode = s.Periode, Montant = s.Montant, DatePaiement = s.DatePaiement!.Value,
        Reference = string.IsNullOrWhiteSpace(s.Reference) ? null : s.Reference.Trim(), IdSaisiPar = idActeur,
    };
}
