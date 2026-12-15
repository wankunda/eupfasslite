using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Factures;

namespace Eupfass.Domaine.Prestations.Contrats;

/// <summary>
/// Contrat d'une structure sanitaire. <see cref="ValeurContrat"/> et <see cref="DateFin"/> sont celles EN VIGUEUR
/// (après le dernier avenant) : tous les écrans restent justes sans calcul. Les valeurs d'origine se retrouvent
/// dans le premier avenant (ValeurAvant, FinAvant).
/// </summary>
public class Contrat : Entite
{
    public string Numero { get; set; } = string.Empty;
    public Guid IdStructure { get; set; }
    public decimal ValeurContrat { get; set; }
    public DateOnly DateDebut { get; set; }
    public DateOnly DateFin { get; set; }

    /// <summary>Décide comment le contrat est payé : sur factures, au forfait mensuel ou à la performance.</summary>
    public TypeContrat TypeContrat { get; set; } = TypeContrat.AchatPrestation;

    /// <summary>Contrat de performance seulement : la période d'évaluation, en mois (1, 3 ou 6).</summary>
    public int PeriodeEvaluation { get; set; } = 3;
}

/// <summary>
/// Type d'un contrat (repris de la Suite, mêmes nombres). Seuls les contrats « Achat de prestation » reçoivent des factures ;
/// les deux autres sont payés par MENSUALITÉS calculées par l'échéancier (voir <see cref="ReglesEcheancier"/>).
/// </summary>
public enum TypeContrat
{
    /// <summary>La structure déclare ses prestations chaque mois ; seules les factures validées sont payées.</summary>
    AchatPrestation = 0,
    /// <summary>Mensualités fixes : la valeur du contrat étalée sur ses mois, sans facture.</summary>
    Forfaitaire = 1,
    /// <summary>Mensualités payées selon le score de la structure sur chaque période d'évaluation (voir ReglesPerformance).</summary>
    Performance = 2,
}

/// <summary>
/// Avenant (repris de la Suite) : change la valeur, la date de fin et/ou des tarifs, à partir de sa date d'effet.
/// Jamais la structure. Un avenant ne se supprime pas : une erreur se corrige par un nouvel avenant.
/// </summary>
public class Avenant : Entite
{
    public Guid IdContrat { get; set; }

    /// <summary>1, 2, 3... dans le contrat.</summary>
    public int Numero { get; set; }
    public DateOnly DateSignature { get; set; }
    public DateOnly DateEffet { get; set; }
    public decimal ValeurAvant { get; set; }
    public decimal? NouvelleValeur { get; set; }
    public DateOnly FinAvant { get; set; }
    public DateOnly? NouvelleFin { get; set; }
    public string Motif { get; set; } = string.Empty;

    /// <summary>Référence de l'avenant signé (n°, classement).</summary>
    public string? Reference { get; set; }

    /// <summary>
    /// Contrats au forfait et de performance : premier mois dont l'échéance est recalculée par cet avenant
    /// (le mois de la date d'effet, ou le premier mois suivant qui n'a pas encore de paiement). Vide pour l'achat de prestation.
    /// </summary>
    public DateOnly? MoisApplication { get; set; }

    /// <summary>Nombre de tarifs changés ou retirés par cet avenant.</summary>
    public int TarifsModifies { get; set; }
    public Guid IdEnregistrePar { get; set; }
}

/// <summary>Un tarif changé par un avenant : nouveau TP/TM, ou retrait du service.</summary>
public sealed record ModificationTarif(string Service, bool Retirer, decimal Tp, decimal TmContractuel);

/// <summary>Ce que le formulaire d'avenant envoie (c'est aussi le contenu de l'opération « EnregistrerAvenant »).</summary>
/// <param name="IdAvenant">Choisi par le poste, pour que le poste et le serveur parlent du même avenant.</param>
/// <param name="IdsNouveauxTarifs">Un identifiant par tarif créé (même ordre que Tarifs, null pour un retrait).</param>
public sealed record SaisieAvenant(Guid IdAvenant, Guid IdContrat, DateOnly? DateSignature, DateOnly? DateEffet,
    decimal? NouvelleValeur, DateOnly? NouvelleFin, string Motif, string? Reference, List<ModificationTarif> Tarifs,
    List<Guid?> IdsNouveauxTarifs);

public enum AlerteContrat
{
    Aucune,
    FinProche,
    Seuil80,
    Depasse,
    FactureApresFin,
}

/// <summary>Un mois de factures du contrat (tableau du suivi).</summary>
public sealed record MoisContrat(string Periode, int Factures, decimal Declare, decimal Valide, decimal Paye, bool ToutesValidees);

/// <summary>Le suivi d'un contrat, calculé à partir des factures (sur le poste, donc hors ligne).</summary>
/// <param name="Declare">TP de tous les dossiers déclarés (toutes les factures).</param>
/// <param name="Valide">Total validé (figé) des factures validées ou payées.</param>
/// <param name="EnCours">Déclaré des factures pas encore validées.</param>
/// <param name="Paye">Réellement versé : avances + paiements saisis.</param>
/// <param name="Mensualites">Contrats au forfait et de performance : l'échéancier avec ce qui est dû et payé (null sinon).</param>
public sealed record SuiviContrat(Contrat Contrat, int NombreFactures, decimal Declare, decimal Valide, decimal EnCours,
    decimal Paye, int FacturesApresFin, List<MoisContrat> Mois, List<LigneMensualite>? Mensualites = null)
{
    public bool EstMensualise => Contrat.TypeContrat != TypeContrat.AchatPrestation;

    /// <summary>Engagé : validé + en cours de vérification. Un avenant ne peut pas ramener la valeur en dessous.</summary>
    public decimal Engage => Valide + EnCours;
    public decimal Reste => Contrat.ValeurContrat - Paye;
    public decimal TauxPaye => ReglesContrats.Taux(Paye, Contrat.ValeurContrat);
}

/// <summary>Règles pures du suivi de contrats et des avenants, partagées par le poste et le serveur.</summary>
public static class ReglesContrats
{
    public const decimal SeuilAlerte = 80m; // %
    public const int JoursAvantFin = 30;
    public const int LongueurMotif = 500;

    public static decimal Taux(decimal montant, decimal valeur) => valeur > 0 ? Math.Round(montant * 100 / valeur, 1) : 0;

    /// <summary>
    /// Calcule le suivi. Comme dans la Suite (correction du 26/11/2026), les seuils portent sur le PAYÉ réel :
    /// un montant déclaré ou validé n'est pas encore une dépense.
    /// </summary>
    public static SuiviContrat Calculer(Contrat contrat, IEnumerable<Facture> factures)
    {
        var liste = factures.Where(f => f.IdContrat == contrat.Id && !f.EstSupprime).ToList();
        static decimal Declare(Facture f) => f.Dossiers.Sum(ReglesFactures.TpCompte);
        static bool EstValidee(Facture f) => f.Etat is EtatFacture.Validee or EtatFacture.Payee;
        static decimal Valide(Facture f) => EstValidee(f) ? f.TotalValideFige ?? 0 : 0;
        static decimal Paye(Facture f) => f.AvancePayee + (f.Etat == EtatFacture.Payee ? f.MontantPaye : 0);
        var finMois = $"{contrat.DateFin:yyyy-MM}";

        var mois = liste.GroupBy(f => f.Periode).OrderBy(g => g.Key)
            .Select(g => new MoisContrat(g.Key, g.Count(), g.Sum(Declare), g.Sum(Valide), g.Sum(Paye), g.All(EstValidee)))
            .ToList();
        return new(contrat, liste.Count, liste.Sum(Declare), liste.Sum(Valide),
            liste.Where(f => !EstValidee(f)).Sum(Declare), liste.Sum(Paye),
            liste.Count(f => string.CompareOrdinal(f.Periode, finMois) > 0), mois);
    }

    /// <summary>Toutes les alertes d'un contrat, de la plus grave à la moins grave.</summary>
    /// <summary>
    /// Suivi d'un contrat au forfait ou de performance, à partir de ses mensualités (pas de facture).
    /// « Validé » = ce qui est DÛ aujourd'hui (forfait : échéances des mois commencés ; performance : montants des périodes confirmées).
    /// </summary>
    public static SuiviContrat CalculerMensualise(Contrat contrat, List<LigneMensualite> lignes)
    {
        var mois = lignes.Select(l => new MoisContrat(l.Echeance.Periode, 0, l.Echeance.Montant, l.Du ?? 0, l.Paye, l.Etat == EtatMensualite.Payee)).ToList();
        return new(contrat, 0, lignes.Sum(l => l.Echeance.Montant), lignes.Where(l => l.EstEchue).Sum(l => l.Du ?? 0), 0,
            lignes.Sum(l => l.Paye), 0, mois, lignes);
    }

    public static string Libelle(TypeContrat t) => t switch
    {
        TypeContrat.Forfaitaire => "Forfaitaire",
        TypeContrat.Performance => "Performance",
        _ => "Achat de prestation",
    };

    public static List<AlerteContrat> Alertes(SuiviContrat s, DateOnly aujourdhui)
    {
        var alertes = new List<AlerteContrat>();
        if (s.FacturesApresFin > 0) alertes.Add(AlerteContrat.FactureApresFin);
        if (s.Contrat.ValeurContrat > 0 && s.Paye > s.Contrat.ValeurContrat) alertes.Add(AlerteContrat.Depasse);
        else if (s.TauxPaye >= SeuilAlerte) alertes.Add(AlerteContrat.Seuil80);
        if (s.Contrat.DateFin >= aujourdhui && s.Contrat.DateFin.DayNumber - aujourdhui.DayNumber <= JoursAvantFin)
            alertes.Add(AlerteContrat.FinProche);
        return [.. alertes.OrderByDescending(a => a)];
    }

    public static string Libelle(AlerteContrat a) => a switch
    {
        AlerteContrat.FactureApresFin => "Facture après la fin du contrat",
        AlerteContrat.Depasse => "Valeur dépassée",
        AlerteContrat.Seuil80 => $"Plus de {SeuilAlerte:0} % payés",
        AlerteContrat.FinProche => $"Fin dans moins de {JoursAvantFin} jours",
        _ => "",
    };

    /// <summary>Contrôle d'un avenant (null = permis). <paramref name="engage"/> : validé + en cours de vérification.</summary>
    public static string? RaisonRefusAvenant(SaisieAvenant s, Contrat? contrat, decimal engage, IEnumerable<Tarif> tarifsActuels, DateOnly aujourdhui)
    {
        if (contrat is null || contrat.EstSupprime) return "Contrat introuvable.";
        if (s.DateSignature is not { } signature) return "Indiquez la date de signature de l'avenant.";
        if (signature > aujourdhui) return "La date de signature ne peut pas être dans le futur.";
        if (s.DateEffet is not { } effet) return "Indiquez la date d'effet de l'avenant.";
        if (effet < contrat.DateDebut) return $"La date d'effet ne peut pas être avant le début du contrat ({contrat.DateDebut:dd/MM/yyyy}).";
        var fin = s.NouvelleFin ?? contrat.DateFin;
        if (effet > fin) return $"La date d'effet est après la fin du contrat ({fin:dd/MM/yyyy}) : prolongez-le dans le même avenant.";
        if (string.IsNullOrWhiteSpace(s.Motif)) return "Indiquez le motif de l'avenant.";
        if (s.Motif.Trim().Length > LongueurMotif) return $"Le motif ne dépasse pas {LongueurMotif} caractères.";
        if (s.NouvelleValeur is { } v && v <= 0) return "La nouvelle valeur doit être plus grande que 0.";
        if (s.NouvelleValeur is { } v2 && v2 < engage)
            return $"La nouvelle valeur ({v2:N2}) est inférieure à ce qui est déjà engagé sur ce contrat ({engage:N2}).";
        if (s.NouvelleFin is { } nf && nf <= contrat.DateDebut) return "La nouvelle date de fin doit être après le début du contrat.";

        var changeValeur = s.NouvelleValeur is { } nv && nv != contrat.ValeurContrat;
        var changeFin = s.NouvelleFin is { } nfin && nfin != contrat.DateFin;
        if (!changeValeur && !changeFin && s.Tarifs.Count == 0)
            return "Cet avenant ne change rien : indiquez une nouvelle valeur, une nouvelle date de fin ou des tarifs.";

        if (s.Tarifs.Count > 0)
        {
            if (contrat.TypeContrat != TypeContrat.AchatPrestation)
                return "Un contrat au forfait ou de performance n'a pas de tarifs : l'avenant change seulement sa valeur ou sa fin.";
            if (effet.Day != 1) return "Un avenant qui change des tarifs prend effet le 1er d'un mois (les factures sont mensuelles).";
            if (s.Tarifs.Any(t => string.IsNullOrWhiteSpace(t.Service))) return "Indiquez le service de chaque tarif.";
            if (s.Tarifs.GroupBy(t => t.Service.Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
                return "Un même service apparaît deux fois dans l'avenant.";
            if (s.Tarifs.Any(t => !t.Retirer && (t.Tp < 0 || t.TmContractuel < 0))) return "Le TP et le TM ne peuvent pas être négatifs.";
            var enVigueur = tarifsActuels.Where(t => t.IdContrat == contrat.Id && !t.EstSupprime && (t.DateFin is null || t.DateFin >= effet)).ToList();
            foreach (var t in s.Tarifs.Where(t => t.Retirer))
                if (ReglesTarifs.Trouver(enVigueur, t.Service) is null) return $"Le service « {t.Service} » n'a pas de tarif à retirer.";
            if (s.IdsNouveauxTarifs.Count != s.Tarifs.Count) return "Contenu de l'avenant incomplet.";
        }
        return null;
    }

    /// <summary>
    /// Applique l'avenant (après le contrôle) : nouvelle valeur et fin en vigueur ; chaque ancien tarif du service
    /// est fermé la veille de la date d'effet, et le nouveau commence ce jour-là.
    /// </summary>
    /// <returns>L'avenant à enregistrer, les tarifs fermés (modifiés) et les tarifs créés.</returns>
    /// <param name="moisApplication">Contrats au forfait et de performance : donné par <see cref="ReglesEcheancier.Apercu"/>.</param>
    public static (Avenant Avenant, List<Tarif> Fermes, List<Tarif> Crees) Appliquer(SaisieAvenant s, Contrat contrat, int numero,
        IEnumerable<Tarif> tarifsActuels, Guid idActeur, DateOnly? moisApplication = null)
    {
        var effet = s.DateEffet!.Value;
        var avenant = new Avenant
        {
            Id = s.IdAvenant, IdContrat = contrat.Id, Numero = numero, DateSignature = s.DateSignature!.Value, DateEffet = effet,
            ValeurAvant = contrat.ValeurContrat, NouvelleValeur = s.NouvelleValeur, FinAvant = contrat.DateFin, NouvelleFin = s.NouvelleFin,
            Motif = s.Motif.Trim(), Reference = string.IsNullOrWhiteSpace(s.Reference) ? null : s.Reference.Trim(),
            TarifsModifies = s.Tarifs.Count, IdEnregistrePar = idActeur, MoisApplication = moisApplication,
        };
        if (s.NouvelleValeur is { } v) contrat.ValeurContrat = v;
        if (s.NouvelleFin is { } f) contrat.DateFin = f;

        var fermes = new List<Tarif>();
        var crees = new List<Tarif>();
        var actuels = tarifsActuels.Where(t => t.IdContrat == contrat.Id && !t.EstSupprime).ToList();
        for (var i = 0; i < s.Tarifs.Count; i++)
        {
            var m = s.Tarifs[i];
            foreach (var ancien in actuels.Where(t => string.Equals(t.Service.Trim(), m.Service.Trim(), StringComparison.OrdinalIgnoreCase)
                                                      && (t.DateFin is null || t.DateFin >= effet)))
            {
                // Un tarif qui commencerait après l'effet est remplacé entièrement : on le retire
                if (ancien.DateDebut is { } debut && debut >= effet) ancien.EstSupprime = true;
                else ancien.DateFin = effet.AddDays(-1);
                fermes.Add(ancien);
            }
            if (!m.Retirer)
                crees.Add(new Tarif
                {
                    Id = s.IdsNouveauxTarifs[i] ?? Guid.CreateVersion7(), IdContrat = contrat.Id, Service = m.Service.Trim(),
                    Tp = m.Tp, TmContractuel = m.TmContractuel, DateDebut = effet,
                });
        }
        return (avenant, fermes, crees);
    }
}
