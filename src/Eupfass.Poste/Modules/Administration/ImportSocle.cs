using ClosedXML.Excel;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Poste.Donnees;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Modules.Administration;

/// <summary>Ce que l'import a compris du fichier : les lignes prêtes, et les problèmes ligne par ligne.</summary>
public sealed record ResultatImport(List<Entite> Lignes, List<string> Erreurs);

/// <summary>
/// Lit un fichier Excel du socle (première feuille, titres en ligne 1) et prépare les lignes.
/// Une ligne dont le nom existe déjà est une MODIFICATION (même Id), pas un doublon :
/// on peut donc réimporter le même fichier corrigé sans rien dupliquer.
/// Rien n'est enregistré ici : l'écran montre d'abord le résultat, puis appelle ServiceSoclePoste.
/// </summary>
public sealed class ImportSocle(BaseLocale db)
{
    /// <summary>Les colonnes attendues pour chaque type (affichées à l'écran pour préparer le fichier).</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Colonnes = new Dictionary<string, string[]>
    {
        [nameof(Bailleur)] = ["Sigle", "Nom"],
        [nameof(Projet)] = ["Nom", "Bailleur", "TauxFondsEquite"],
        [nameof(ZoneSante)] = ["Nom", "Province"],
        [nameof(Structure)] = ["Nom", "Projet", "ZoneSante"],
        [nameof(Succursale)] = ["Nom"],
        [nameof(Fonction)] = ["Nom"],
        [nameof(Agent)] = ["NomComplet", "Fonction", "Succursale", "Actif"],
        [nameof(Contrat)] = ["Numero", "Structure", "Valeur", "DateDebut", "DateFin"],
        // Un tarif est reconnu par son contrat, son service et sa date de début : réimporter le corrige
        [nameof(Tarif)] = ["Contrat", "Service", "TP", "TM", "DateDebut", "DateFin"],
    };

    public async Task<ResultatImport> LireAsync(string typeEntite, Stream fichier, CancellationToken ct = default)
    {
        var lignes = new List<Entite>();
        var erreurs = new List<string>();
        if (!Colonnes.TryGetValue(typeEntite, out var attendues))
            return new(lignes, [$"Type inconnu : {typeEntite}."]);

        using var classeur = new XLWorkbook(fichier);
        var feuille = classeur.Worksheet(1);

        // Repérer chaque colonne par son titre (l'ordre des colonnes dans le fichier n'a pas d'importance)
        var position = feuille.Row(1).CellsUsed().ToDictionary(c => c.GetString().Trim(), c => c.Address.ColumnNumber,
            StringComparer.OrdinalIgnoreCase);
        var manquantes = attendues.Where(a => !position.ContainsKey(a)).ToList();
        if (manquantes.Count > 0)
            return new(lignes, [$"Colonnes manquantes en ligne 1 : {string.Join(", ", manquantes)}."]);

        // Les noms déjà connus sur le poste, pour retrouver les Id (doublons et références)
        var projets = await ParNomAsync<Projet>(p => p.Nom, ct);
        var fonctions = await ParNomAsync<Fonction>(f => f.Nom, ct);
        // Un bailleur se cite par son sigle OU par son nom
        var bailleurs = await ParNomAsync<Bailleur>(b => b.Nom, ct);
        foreach (var (sigle, id) in await ParNomAsync<Bailleur>(b => b.Sigle ?? "", ct))
            if (sigle.Length > 0) bailleurs.TryAdd(sigle, id);
        var nomsFonctions = (await db.Fonctions.AsNoTracking().Where(f => !f.EstSupprime).ToListAsync(ct))
            .GroupBy(f => f.Nom, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.First().Id, g => g.First().Nom);
        var zones = await ParNomAsync<ZoneSante>(z => z.Nom, ct);
        var succursales = await ParNomAsync<Succursale>(s => s.Nom, ct);
        var structures = await ParNomAsync<Structure>(s => s.Nom, ct);
        var contrats = await ParNomAsync<Contrat>(c => c.Numero, ct);

        foreach (var rangee in feuille.RowsUsed().Skip(1))
        {
            string Lire(string colonne) => rangee.Cell(position[colonne]).GetString().Trim();
            decimal Nombre(string colonne) => string.IsNullOrEmpty(Lire(colonne)) ? 0
                : decimal.Parse(Lire(colonne).Replace(" ", "").Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture);
            DateOnly? Date(string colonne) => LireDate(rangee.Cell(position[colonne]));
            var numero = rangee.RowNumber();
            try
            {
                Entite entite = typeEntite switch
                {
                    nameof(Bailleur) => await PreparerAsync<Bailleur>(Lire("Nom"), b => b.Nom, b =>
                    {
                        b.Nom = Lire("Nom");
                        b.Sigle = Vide(Lire("Sigle"));
                    }, ct),
                    nameof(Fonction) => await PreparerAsync<Fonction>(Lire("Nom"), f => f.Nom, f => f.Nom = Lire("Nom"), ct),
                    nameof(Projet) => await PreparerAsync<Projet>(Lire("Nom"), p => p.Nom, p =>
                    {
                        p.Nom = Lire("Nom");
                        p.IdBailleur = Reference(bailleurs, Lire("Bailleur"), "bailleur");
                        p.TauxFondsEquite = string.IsNullOrEmpty(Lire("TauxFondsEquite")) ? 0
                            : decimal.Parse(Lire("TauxFondsEquite").Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture);
                    }, ct),
                    nameof(ZoneSante) => await PreparerAsync<ZoneSante>(Lire("Nom"), z => z.Nom, z =>
                    {
                        z.Nom = Lire("Nom");
                        z.Province = Vide(Lire("Province"));
                    }, ct),
                    nameof(Structure) => await PreparerAsync<Structure>(Lire("Nom"), s => s.Nom, s =>
                    {
                        s.Nom = Lire("Nom");
                        s.IdProjet = Reference(projets, Lire("Projet"), "projet");
                        s.IdZoneSante = Reference(zones, Lire("ZoneSante"), "zone de santé");
                    }, ct),
                    nameof(Succursale) => await PreparerAsync<Succursale>(Lire("Nom"), s => s.Nom, s => s.Nom = Lire("Nom"), ct),
                    nameof(Contrat) => await PreparerAsync<Contrat>(Lire("Numero"), c => c.Numero, c =>
                    {
                        c.Numero = Lire("Numero");
                        c.IdStructure = Reference(structures, Lire("Structure"), "structure") ?? Guid.Empty;
                        c.ValeurContrat = Nombre("Valeur");
                        c.DateDebut = Date("DateDebut") ?? throw new FormatException();
                        c.DateFin = Date("DateFin") ?? throw new FormatException();
                    }, ct),
                    nameof(Tarif) => await PreparerTarifAsync(
                        Reference(contrats, Lire("Contrat"), "contrat") ?? Guid.Empty, Lire("Service"), Date("DateDebut"), t =>
                    {
                        t.Tp = Nombre("TP");
                        t.TmContractuel = Nombre("TM");
                        t.DateFin = Date("DateFin");
                    }, ct),
                    _ => await PreparerAsync<Agent>(Lire("NomComplet"), a => a.NomComplet, a =>
                    {
                        a.NomComplet = Lire("NomComplet");
                        // La fonction doit exister dans la liste ; l'agent garde son nom tel qu'il est écrit dans la liste
                        a.Fonction = Reference(fonctions, Lire("Fonction"), "fonction") is { } idFonction ? nomsFonctions[idFonction] : null;
                        a.IdSuccursale = Reference(succursales, Lire("Succursale"), "succursale");
                        a.EstActif = !Lire("Actif").Equals("Non", StringComparison.OrdinalIgnoreCase);
                    }, ct),
                };

                var refus = ReglesSocle.RaisonRefus(entite);
                if (refus is not null) erreurs.Add($"Ligne {numero} : {refus}");
                else lignes.Add(entite);
            }
            catch (FormatException)
            {
                erreurs.Add($"Ligne {numero} : nombre ou date illisible.");
            }
            catch (ReferenceInconnueException e)
            {
                erreurs.Add($"Ligne {numero} : {e.Message}");
            }
        }
        return new(lignes, erreurs);
    }

    /// <summary>Reprend la ligne existante qui porte ce nom (modification), sinon en crée une nouvelle.</summary>
    private async Task<T> PreparerAsync<T>(string nom, Func<T, string> lireNom, Action<T> remplir, CancellationToken ct)
        where T : Entite, new()
    {
        var existantes = await db.Set<T>().AsNoTracking().Where(e => !e.EstSupprime).ToListAsync(ct);
        var entite = existantes.FirstOrDefault(e => string.Equals(lireNom(e), nom, StringComparison.OrdinalIgnoreCase)) ?? new T();
        remplir(entite);
        return entite;
    }

    /// <summary>Un tarif n'a pas de « nom » : on le retrouve par contrat + service + date de début.</summary>
    private async Task<Tarif> PreparerTarifAsync(Guid idContrat, string service, DateOnly? debut, Action<Tarif> remplir, CancellationToken ct)
    {
        var existants = await db.Tarifs.AsNoTracking().Where(t => !t.EstSupprime && t.IdContrat == idContrat).ToListAsync(ct);
        var tarif = existants.FirstOrDefault(t => t.DateDebut == debut && string.Equals(t.Service, service, StringComparison.OrdinalIgnoreCase))
                    ?? new Tarif { IdContrat = idContrat, Service = service, DateDebut = debut };
        remplir(tarif);
        return tarif;
    }

    /// <summary>Une date Excel (vraie date, ou texte « jj/mm/aaaa ») ; null si vide ; FormatException si illisible.</summary>
    private static DateOnly? LireDate(IXLCell cellule)
    {
        if (cellule.IsEmpty()) return null;
        if (cellule.DataType == XLDataType.DateTime) return DateOnly.FromDateTime(cellule.GetDateTime());
        return DateOnly.TryParseExact(cellule.GetString().Trim(), ["dd/MM/yyyy", "yyyy-MM-dd"], out var d) ? d : throw new FormatException();
    }

    private async Task<Dictionary<string, Guid>> ParNomAsync<T>(Func<T, string> lireNom, CancellationToken ct) where T : Entite =>
        (await db.Set<T>().AsNoTracking().Where(e => !e.EstSupprime).ToListAsync(ct))
            .GroupBy(lireNom, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);

    /// <summary>Cellule vide = pas de lien ; nom inconnu = erreur (pour ne pas perdre un lien par faute de frappe).</summary>
    private static Guid? Reference(Dictionary<string, Guid> connus, string nom, string quoi) =>
        string.IsNullOrEmpty(nom) ? null
        : connus.TryGetValue(nom, out var id) ? id
        : throw new ReferenceInconnueException($"{quoi} « {nom} » inconnu(e) sur ce poste. Importez-la d'abord.");

    private static string? Vide(string texte) => texte.Length == 0 ? null : texte;

    private sealed class ReferenceInconnueException(string message) : Exception(message);
}
