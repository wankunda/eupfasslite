using Eupfass.Domaine.Prestations.Contrats;

namespace Eupfass.Domaine.Prestations.Factures;

/// <summary>
/// Une ligne de la feuille « Liste des patients », déjà convertie (dates, Oui/Non, nombres).
/// Une valeur illisible arrive à null : la règle dit alors pourquoi la ligne est refusée.
/// Le TP n'y figure PAS : il vient toujours des tarifs de l'application, jamais du fichier.
/// </summary>
/// <param name="IdDossier">Choisi par le poste, pour que le poste et le serveur parlent du même dossier.</param>
/// <param name="NumeroLigne">Numéro de la ligne dans Excel, pour le rapport d'erreurs.</param>
public sealed record LigneImport(
    Guid IdDossier, int NumeroLigne, string NumDossier, DateTime? DateEntree, DateTime? DateSortie,
    bool? Reference, bool? Urgence, bool? Indigence, string? Provenance, string Service, decimal? TmPaye,
    string? MedecinCertificateur);

/// <summary>Une facture à importer, telle que lue dans le fichier (contenu de l'opération « ImporterFacture »).</summary>
public sealed record DonneesImporterFacture(
    Guid IdFacture, Guid IdStructure, Guid IdContrat, string Periode, string? Mdh, DateTime DateDeclaration,
    List<LigneImport> Lignes);

/// <summary>Une ligne refusée (ou un avertissement), pour le rapport affiché à l'écran.</summary>
public sealed record LigneRejetee(int NumeroLigne, string NumDossier, string Raison);

/// <summary>Le résultat : la facture prête (si aucune erreur), et les lignes refusées.</summary>
public sealed record FacturePreparee(Facture? Facture, List<string> Erreurs, List<LigneRejetee> Rejets)
{
    public bool EstValide => Facture is not null;
}

/// <summary>
/// Règles de l'import des factures, reprises de la Suite. Le poste les applique avant d'enregistrer,
/// le serveur les applique à nouveau quand l'opération arrive (avec SES tarifs, qui font foi).
/// Tout ou rien : une seule ligne en erreur et la facture n'est pas importée.
/// </summary>
public static class ReglesImportFactures
{
    /// <summary>
    /// Contrôle chaque ligne et fabrique la facture avec ses dossiers.
    /// </summary>
    /// <param name="contrat">Le contrat de la facture (null s'il est introuvable).</param>
    /// <param name="tarifs">Les tarifs connus (tous contrats confondus : la règle garde les bons).</param>
    public static FacturePreparee Preparer(DonneesImporterFacture d, Contrat? contrat, IEnumerable<Tarif> tarifs, DateTime maintenant)
    {
        var erreurs = new List<string>();
        if (!DateOnly.TryParseExact(d.Periode + "-01", "yyyy-MM-dd", out var debut))
            erreurs.Add("Mois déclaré illisible.");
        if (contrat is null || contrat.EstSupprime) erreurs.Add("Contrat introuvable.");
        else if (contrat.TypeContrat != TypeContrat.AchatPrestation)
            erreurs.Add($"Le contrat {contrat.Numero} ({ReglesContrats.Libelle(contrat.TypeContrat)}) est payé par mensualités : il ne reçoit pas de factures.");
        else if (contrat.IdStructure != d.IdStructure) erreurs.Add("Ce contrat n'est pas celui de cette structure.");
        if (d.Lignes.Count == 0) erreurs.Add("La liste des patients est vide.");
        if (erreurs.Count > 0) return new(null, erreurs, []);

        var debutMois = debut.ToDateTime(TimeOnly.MinValue);
        var finMois = debutMois.AddMonths(1).AddDays(-1);
        var valables = ReglesTarifs.Valables(tarifs, contrat!.Id, d.Periode);

        var facture = new Facture
        {
            Id = d.IdFacture,
            NumFacture = ReglesFactures.NumeroFacture(d.IdStructure, contrat.Id, d.Periode),
            Periode = d.Periode,
            IdStructure = d.IdStructure,
            IdContrat = contrat.Id,
            Mdh = string.IsNullOrWhiteSpace(d.Mdh) ? null : d.Mdh.Trim(),
            DateDeclaration = d.DateDeclaration == default ? maintenant : d.DateDeclaration,
        };

        var rejets = new List<LigneRejetee>();
        var numeros = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in d.Lignes)
        {
            var problemes = new List<string>();
            if (string.IsNullOrWhiteSpace(l.NumDossier)) problemes.Add("n° du dossier manquant");
            else if (!numeros.Add(l.NumDossier.Trim())) problemes.Add("n° du dossier en double dans le fichier");
            if (l.DateEntree is null) problemes.Add("date d'admission manquante ou illisible");
            if (l.DateSortie is null) problemes.Add("date de sortie manquante ou illisible");
            else if (l.DateSortie.Value.Date < debutMois || l.DateSortie.Value.Date > finMois)
                problemes.Add($"date de sortie {l.DateSortie:dd/MM/yyyy} hors du mois déclaré");
            if (l.DateEntree is { } e && l.DateSortie is { } s && s < e) problemes.Add("date de sortie avant la date d'admission");
            if (l.Reference is null) problemes.Add("« Référé » doit être Oui ou Non");
            if (l.Urgence is null) problemes.Add("« Urgence » doit être Oui ou Non");
            if (l.Indigence is null) problemes.Add("« Incapable de payer » doit être Oui ou Non");
            var tarif = ReglesTarifs.Trouver(valables, l.Service);
            if (string.IsNullOrWhiteSpace(l.Service)) problemes.Add("service manquant");
            else if (tarif is null) problemes.Add($"service « {l.Service} » absent des tarifs du contrat pour ce mois");
            if (l.TmPaye is null or < 0) problemes.Add("ticket modérateur payé manquant ou illisible");

            if (problemes.Count > 0)
            {
                rejets.Add(new(l.NumeroLigne, l.NumDossier, char.ToUpper(problemes[0][0]) + string.Join(" ; ", problemes)[1..] + "."));
                continue;
            }

            facture.Dossiers.Add(new Dossier
            {
                Id = l.IdDossier,
                IdFacture = facture.Id,
                NumDossier = l.NumDossier.Trim(),
                Service = tarif!.Service,
                DateEntree = l.DateEntree!.Value,
                DateSortie = l.DateSortie!.Value,
                Tp = tarif.Tp,                       // le tarif fait foi, pas le fichier
                TmContractuel = tarif.TmContractuel,
                TmPaye = l.TmPaye!.Value,
                Reference = l.Reference!.Value,
                Urgence = l.Urgence!.Value,
                Indigence = l.Indigence!.Value,
                Provenance = string.IsNullOrWhiteSpace(l.Provenance) ? null : l.Provenance.Trim(),
                MedecinCertificateur = string.IsNullOrWhiteSpace(l.MedecinCertificateur) ? null : l.MedecinCertificateur.Trim(),
            });
        }

        return rejets.Count > 0
            ? new(null, [$"{rejets.Count} ligne(s) en erreur : corrigez le fichier, rien n'a été importé."], rejets)
            : new(facture, [], []);
    }

    /// <summary>Une seule facture par structure et par mois.</summary>
    public static string? RaisonRefusDoublon(bool existeDeja, string periode) =>
        existeDeja ? $"La facture de cette structure pour {periode} a déjà été importée." : null;
}
