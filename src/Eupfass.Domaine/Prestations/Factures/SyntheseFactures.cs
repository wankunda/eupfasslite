namespace Eupfass.Domaine.Prestations.Factures;

/// <summary>Les 5 documents PDF d'une facture (repris de la Suite).</summary>
public enum DocumentFacture
{
    /// <summary>Liste générale des patients (dossiers validés et ajournés).</summary>
    ListeGenerale,
    /// <summary>Patients reçus en urgence.</summary>
    ListeUrgences,
    /// <summary>Patients incapables de payer le ticket modérateur.</summary>
    ListeIndigents,
    /// <summary>Procès-verbal de vérification : par service, déclaré, validé, écart, raisons de rejet.</summary>
    ProcesVerbal,
    /// <summary>La facture : par service, quantité validée × TP, puis fonds d'équité, avance et solde.</summary>
    Facture,
}

/// <summary>Une ligne du PV de vérification (un service), en épisodes maladie.</summary>
public sealed record LignePv(string Service, int Declares, int Valides, string RaisonsRejet)
{
    public int Ecart => Declares - Valides;
}

/// <summary>Une ligne de la facture PDF (un service et son TP).</summary>
public sealed record LigneFacturePdf(string Service, int Quantite, decimal Tp)
{
    public decimal Montant => Quantite * Tp;
}

/// <summary>
/// Les calculs des documents (PDF et export), SANS mise en page : on peut donc les tester simplement.
/// La mise en page QuestPDF est dans le poste (PdfFactures).
/// </summary>
public static class SyntheseFactures
{
    public static string Titre(DocumentFacture type) => type switch
    {
        DocumentFacture.ListeGenerale => "Liste générale des patients",
        DocumentFacture.ListeUrgences => "Liste des patients reçus en urgence",
        DocumentFacture.ListeIndigents => "Liste des patients en incapacité de payer le ticket modérateur",
        DocumentFacture.ProcesVerbal => "Procès-verbal de vérification",
        _ => "Facture",
    };

    /// <summary>Début du nom de fichier (« PV-verification-F202609-ABC123.pdf »).</summary>
    public static string NomCourt(DocumentFacture type) => type switch
    {
        DocumentFacture.ListeGenerale => "Liste-generale",
        DocumentFacture.ListeUrgences => "Liste-urgences",
        DocumentFacture.ListeIndigents => "Liste-indigents",
        DocumentFacture.ProcesVerbal => "PV-verification",
        _ => "Facture",
    };

    /// <summary>Les documents ne se tirent qu'une fois la vérification terminée ; la facture, une fois validée.</summary>
    public static string? RaisonRefus(DocumentFacture type, EtatFacture etat) =>
        etat < EtatFacture.Verifiee ? "Les documents se tirent une fois la facture vérifiée."
        : type == DocumentFacture.Facture && etat < EtatFacture.Validee ? "La facture se tire une fois validée (montants figés)."
        : null;

    /// <summary>Dossiers d'une liste : ceux qui comptent (validés, ajournés), triés par date de sortie puis numéro.</summary>
    public static List<Dossier> DossiersDeLaListe(DocumentFacture type, IEnumerable<Dossier> dossiers) =>
        dossiers
            .Where(d => ReglesFactures.CompteDansTotal(d.Etat))
            .Where(d => type switch
            {
                DocumentFacture.ListeUrgences => d.Urgence,
                DocumentFacture.ListeIndigents => d.Indigence,
                _ => true,
            })
            .OrderBy(d => d.DateSortie).ThenBy(d => d.NumDossier)
            .ToList();

    private static int Episodes(Dossier d) => ReglesFactures.NombreEpisodes(d.DateEntree, d.DateSortie);

    /// <summary>
    /// PV : par service, épisodes déclarés et validés (un séjour de plus de 21 jours compte plusieurs fois),
    /// et les motifs des dossiers écartés, sans doublon.
    /// </summary>
    public static List<LignePv> CalculerPv(IEnumerable<Dossier> dossiers) =>
        dossiers
            .GroupBy(d => d.Service)
            .OrderBy(g => g.Key)
            .Select(g => new LignePv(
                g.Key,
                g.Sum(Episodes),
                g.Where(d => ReglesFactures.CompteDansTotal(d.Etat)).Sum(Episodes),
                string.Join(" ; ", g.Where(d => d.Etat == EtatDossier.Ecarte)
                    .Select(d => d.Motif?.Trim())
                    .Where(m => !string.IsNullOrEmpty(m))
                    .Distinct(StringComparer.OrdinalIgnoreCase))))
            .ToList();

    /// <summary>Facture : par service et TP, la quantité validée (en épisodes) × TP.</summary>
    public static List<LigneFacturePdf> CalculerFacture(IEnumerable<Dossier> dossiers) =>
        dossiers
            .Where(d => ReglesFactures.CompteDansTotal(d.Etat))
            .GroupBy(d => (d.Service, d.Tp))
            .OrderBy(g => g.Key.Service)
            .Select(g => new LigneFacturePdf(g.Key.Service, g.Sum(Episodes), g.Key.Tp))
            .ToList();
}

/// <summary>Écrit un montant en toutes lettres, en français (« 1 250 » → « mille deux cent cinquante »).</summary>
public static class NombreEnLettres
{
    private static readonly string[] Unites =
    [
        "zéro", "un", "deux", "trois", "quatre", "cinq", "six", "sept", "huit", "neuf", "dix",
        "onze", "douze", "treize", "quatorze", "quinze", "seize", "dix-sept", "dix-huit", "dix-neuf",
    ];
    private static readonly string[] Dizaines = ["", "", "vingt", "trente", "quarante", "cinquante", "soixante", "soixante", "quatre-vingt", "quatre-vingt"];

    /// <summary>Partie entière en lettres ; les centimes éventuels sont ajoutés (« virgule cinquante »).</summary>
    public static string Convertir(decimal montant)
    {
        var entier = (long)Math.Floor(Math.Abs(montant));
        var centimes = (int)Math.Round((Math.Abs(montant) - entier) * 100);
        var texte = Entier(entier);
        if (centimes > 0) texte += " virgule " + Entier(centimes);
        return montant < 0 ? "moins " + texte : texte;
    }

    public static string Entier(long n)
    {
        if (n < 20) return Unites[n];
        if (n < 100) return MoinsDeCent((int)n, true);
        if (n < 1000) return Centaines((int)n, true);

        var parties = new List<string>();
        foreach (var (valeur, singulier, pluriel) in new[] { (1_000_000_000L, "milliard", "milliards"), (1_000_000L, "million", "millions") })
        {
            if (n < valeur) continue;
            var nombre = n / valeur;
            parties.Add($"{Entier(nombre)} {(nombre > 1 ? pluriel : singulier)}");
            n %= valeur;
        }
        if (n >= 1000)
        {
            var milliers = (int)(n / 1000);
            // « mille » est invariable, et on ne dit pas « un mille »
            parties.Add(milliers == 1 ? "mille" : $"{Centaines(milliers, false)} mille");
            n %= 1000;
        }
        if (n > 0) parties.Add(Centaines((int)n, true));
        return string.Join(" ", parties);
    }

    /// <summary>De 0 à 999 ; final = vrai si rien ne suit (le « s » de « cents » et « quatre-vingts » n'est mis qu'en fin).</summary>
    private static string Centaines(int n, bool final)
    {
        if (n < 100) return MoinsDeCent(n, final);
        var centaines = n / 100;
        var reste = n % 100;
        var debut = centaines == 1 ? "cent" : $"{Unites[centaines]} cent" + (reste == 0 && final ? "s" : "");
        return reste == 0 ? debut : $"{debut} {MoinsDeCent(reste, final)}";
    }

    private static string MoinsDeCent(int n, bool final)
    {
        if (n < 20) return Unites[n];
        var dizaine = n / 10;
        var unite = n % 10;
        if (dizaine is 7 or 9) // 70-79 : soixante-dix... ; 90-99 : quatre-vingt-dix...
            return Dizaines[dizaine] + (dizaine == 7 && unite == 1 ? " et " : "-") + Unites[10 + unite];
        if (unite == 0) return dizaine == 8 && final ? "quatre-vingts" : Dizaines[dizaine];
        if (unite == 1 && dizaine != 8) return $"{Dizaines[dizaine]} et un";
        return $"{Dizaines[dizaine]}-{Unites[unite]}";
    }
}
