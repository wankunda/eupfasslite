using System.Text.Json;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Modules.Prestations;

/// <summary>Le rapport montré à l'écran après lecture d'un fichier.</summary>
/// <param name="Donnees">Ce qui sera envoyé si l'utilisateur confirme (null si le fichier est refusé).</param>
public sealed record RapportImportFacture(string? Structure, string? Periode, int LignesLues, decimal TotalTp,
    List<string> Erreurs, List<LigneRejetee> Rejets, DonneesImporterFacture? Donnees)
{
    public bool Enregistrable => Donnees is not null;
}

/// <summary>
/// Le modèle Excel et l'import des factures, sur le poste (hors ligne). Deux temps, comme l'import du socle :
/// 1) <see cref="LireAsync"/> lit et contrôle, sans rien enregistrer ; 2) <see cref="EnregistrerAsync"/> crée la
/// facture et met l'opération « ImporterFacture » en file. Le serveur refera le contrôle avec ses tarifs.
/// </summary>
public sealed class ImportFacturesPoste(BaseLocale db, SessionPoste session, TimeProvider horloge)
{
    /// <summary>Les contrats d'une structure (pour les listes de l'écran).</summary>
    public Task<List<Contrat>> ContratsAsync(Guid idStructure, CancellationToken ct = default) =>
        db.Contrats.AsNoTracking().Where(c => c.IdStructure == idStructure && !c.EstSupprime && c.TypeContrat == TypeContrat.AchatPrestation).OrderBy(c => c.Numero).ToListAsync(ct);

    /// <summary>Fabrique le modèle vierge pour une structure, un contrat et un mois (« 2026-09 »).</summary>
    /// <returns>Le nom de fichier proposé et son contenu, ou la raison du refus.</returns>
    public async Task<(string? Nom, byte[]? Contenu, string? Refus)> FabriquerModeleAsync(Guid idContrat, string periode, CancellationToken ct = default)
    {
        var contrat = await db.Contrats.AsNoTracking().FirstOrDefaultAsync(c => c.Id == idContrat, ct);
        if (contrat is null) return (null, null, "Contrat introuvable sur ce poste.");
        var structure = await db.Structures.AsNoTracking().FirstAsync(s => s.Id == contrat.IdStructure, ct);
        var zone = await db.ZonesSante.AsNoTracking().FirstOrDefaultAsync(z => z.Id == structure.IdZoneSante, ct);
        var projet = await db.Projets.AsNoTracking().FirstOrDefaultAsync(p => p.Id == structure.IdProjet, ct);

        var tarifs = ReglesTarifs.Valables(await db.Tarifs.AsNoTracking().Where(t => t.IdContrat == idContrat).ToListAsync(ct), idContrat, periode);
        if (tarifs.Count == 0) return (null, null, "Ce contrat n'a aucun tarif valable pour ce mois : saisissez d'abord ses tarifs (Administration).");

        var contenu = FichierFactureExcel.FabriquerModele(
            new(structure.Id, structure.Nom, zone?.Nom, projet?.Nom, contrat.Id, contrat.Numero, periode), tarifs);
        var nom = $"Facture {structure.Nom} {periode}.xlsx";
        return (string.Join("_", nom.Split(Path.GetInvalidFileNameChars())), contenu, null);
    }

    /// <summary>Lit et contrôle un fichier rempli. Rien n'est enregistré.</summary>
    public async Task<RapportImportFacture> LireAsync(Stream fichier, CancellationToken ct = default)
    {
        if (!session.APermission(CatalogueDroits.Validation.ImporterFactures))
            return Refus("Vous n'avez pas la permission d'importer des factures.");

        var lu = FichierFactureExcel.Lire(fichier);
        if (lu.Erreurs.Count > 0) return Refus([.. lu.Erreurs], lu.Lignes.Count, lu.Periode);

        // 1. Structure : par l'identifiant caché, sinon par le nom écrit dans l'Accueil
        var structures = await db.Structures.AsNoTracking().Where(s => !s.EstSupprime).ToListAsync(ct);
        var structure = structures.FirstOrDefault(s => s.Id == lu.IdStructure)
                        ?? structures.FirstOrDefault(s => string.Equals(s.Nom, lu.Structure, StringComparison.OrdinalIgnoreCase));
        if (structure is null)
            return Refus([$"Structure « {lu.Structure} » inconnue sur ce poste (synchronisez, ou vérifiez l'orthographe)."], lu.Lignes.Count, lu.Periode);

        // 2. Contrat : identifiant caché, sinon numéro, sinon le seul contrat de la structure
        var contrats = await ContratsAsync(structure.Id, ct);
        var contrat = contrats.FirstOrDefault(c => c.Id == lu.IdContrat)
                      ?? contrats.FirstOrDefault(c => string.Equals(c.Numero, lu.NumContrat, StringComparison.OrdinalIgnoreCase))
                      ?? (contrats.Count == 1 ? contrats[0] : null);
        if (contrat is null)
            return Refus([contrats.Count == 0 ? "Aucun contrat pour cette structure sur ce poste." : $"Contrat « {lu.NumContrat} » introuvable pour cette structure."],
                lu.Lignes.Count, lu.Periode, structure.Nom);

        // 3. Doublon : une seule facture par structure et par mois
        var existe = await db.Factures.AnyAsync(f => f.IdStructure == structure.Id && f.Periode == lu.Periode && !f.EstSupprime, ct);
        if (ReglesImportFactures.RaisonRefusDoublon(existe, lu.Periode!) is { } doublon)
            return Refus([doublon], lu.Lignes.Count, lu.Periode, structure.Nom);

        // 4. Chaque ligne, avec la même règle que le serveur
        var donnees = new DonneesImporterFacture(Guid.CreateVersion7(), structure.Id, contrat.Id, lu.Periode!, lu.Mdh,
            lu.DateEnvoi ?? horloge.GetUtcNow().UtcDateTime, lu.Lignes);
        var preparee = await PreparerAsync(donnees, ct);
        return new(structure.Nom, lu.Periode, lu.Lignes.Count,
            preparee.Facture?.Dossiers.Sum(d => d.Tp) ?? 0, preparee.Erreurs, preparee.Rejets, preparee.EstValide ? donnees : null);
    }

    /// <summary>Crée la facture sur le poste et met l'opération en file (un seul SaveChanges).</summary>
    public async Task<string?> EnregistrerAsync(DonneesImporterFacture donnees, CancellationToken ct = default)
    {
        if (!session.APermission(CatalogueDroits.Validation.ImporterFactures))
            return "Vous n'avez pas la permission d'importer des factures.";
        var preparee = await PreparerAsync(donnees, ct);
        if (!preparee.EstValide) return string.Join(" ", preparee.Erreurs);

        db.Factures.Add(preparee.Facture!);
        db.OperationsEnAttente.Add(new OperationEnAttente
        {
            Module = global::Eupfass.Domaine.Commun.Modules.AchatPrestations,
            TypeOperation = OperationsFactures.ImporterFacture,
            EntiteId = donnees.IdFacture,
            DonneesJson = JsonSerializer.Serialize(donnees),
        });
        await db.SaveChangesAsync(ct);
        return null;
    }

    private async Task<FacturePreparee> PreparerAsync(DonneesImporterFacture d, CancellationToken ct)
    {
        var contrat = await db.Contrats.AsNoTracking().FirstOrDefaultAsync(c => c.Id == d.IdContrat, ct);
        var tarifs = await db.Tarifs.AsNoTracking().Where(t => t.IdContrat == d.IdContrat).ToListAsync(ct);
        return ReglesImportFactures.Preparer(d, contrat, tarifs, horloge.GetUtcNow().UtcDateTime);
    }

    private static RapportImportFacture Refus(string erreur) => Refus([erreur], 0, null);

    private static RapportImportFacture Refus(List<string> erreurs, int lues, string? periode, string? structure = null) =>
        new(structure, periode, lues, 0, erreurs, [], null);
}
