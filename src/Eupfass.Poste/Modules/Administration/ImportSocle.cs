using ClosedXML.Excel;
using Eupfass.Domaine.Commun;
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
        [nameof(Projet)] = ["Nom", "TauxFondsEquite"],
        [nameof(ZoneSante)] = ["Nom", "Province"],
        [nameof(Structure)] = ["Nom", "Projet", "ZoneSante"],
        [nameof(Succursale)] = ["Nom"],
        [nameof(Agent)] = ["NomComplet", "Fonction", "Succursale", "Actif"],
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
        var zones = await ParNomAsync<ZoneSante>(z => z.Nom, ct);
        var succursales = await ParNomAsync<Succursale>(s => s.Nom, ct);

        foreach (var rangee in feuille.RowsUsed().Skip(1))
        {
            string Lire(string colonne) => rangee.Cell(position[colonne]).GetString().Trim();
            var numero = rangee.RowNumber();
            try
            {
                Entite entite = typeEntite switch
                {
                    nameof(Projet) => await PreparerAsync<Projet>(Lire("Nom"), p => p.Nom, p =>
                    {
                        p.Nom = Lire("Nom");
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
                    _ => await PreparerAsync<Agent>(Lire("NomComplet"), a => a.NomComplet, a =>
                    {
                        a.NomComplet = Lire("NomComplet");
                        a.Fonction = Vide(Lire("Fonction"));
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
                erreurs.Add($"Ligne {numero} : nombre illisible.");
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
