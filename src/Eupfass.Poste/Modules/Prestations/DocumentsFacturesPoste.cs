using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Poste.Donnees;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Modules.Prestations;

/// <summary>
/// Les PDF d'une facture et l'export Excel, fabriqués à partir de la base locale (donc hors ligne),
/// puis rangés dans « Documents\EUPFASS Lite » par <see cref="DossierFichiers"/>.
/// </summary>
public sealed class DocumentsFacturesPoste(BaseLocale db, ServiceFacturesPoste factures, DossierFichiers fichiers)
{
    /// <returns>Le chemin du PDF écrit, ou la raison du refus.</returns>
    public async Task<(string? Chemin, string? Refus)> PdfAsync(Guid idFacture, DocumentFacture type, CancellationToken ct = default)
    {
        var facture = await factures.FactureAsync(idFacture, ct);
        if (facture is null) return (null, "Facture introuvable sur ce poste.");
        if (SyntheseFactures.RaisonRefus(type, facture.Etat) is { } refus) return (null, refus);

        var structure = await db.Structures.AsNoTracking().FirstOrDefaultAsync(s => s.Id == facture.IdStructure, ct);
        var zone = structure?.IdZoneSante is { } idZone ? (await db.ZonesSante.AsNoTracking().FirstOrDefaultAsync(z => z.Id == idZone, ct))?.Nom : null;
        var projet = structure?.IdProjet is { } idProjet ? (await db.Projets.AsNoTracking().FirstOrDefaultAsync(p => p.Id == idProjet, ct))?.Nom : null;
        var contrat = facture.IdContrat is { } idContrat ? (await db.Contrats.AsNoTracking().FirstOrDefaultAsync(c => c.Id == idContrat, ct))?.Numero : null;

        var pdf = PdfFactures.Generer(type, new DonneesPdfFacture(facture, structure?.Nom, zone, projet, contrat,
            await factures.MontantsAsync(facture, ct)));
        return (await fichiers.EnregistrerAsync($"{SyntheseFactures.NomCourt(type)}-{facture.NumFacture}.pdf", pdf, ct), null);
    }

    /// <returns>Le chemin du classeur écrit : toutes les factures du poste, de la plus récente à la plus ancienne.</returns>
    public async Task<string> ExporterExcelAsync(CancellationToken ct = default)
    {
        var liste = await db.Factures.AsNoTracking().Include(f => f.Dossiers).Where(f => !f.EstSupprime).ToListAsync(ct);
        liste = [.. liste.OrderByDescending(f => f.Periode).ThenBy(f => f.NumFacture)];
        var montants = new Dictionary<Guid, MontantsFacture>();
        foreach (var f in liste) montants[f.Id] = await factures.MontantsAsync(f, ct);

        var contenu = ExportFacturesExcel.Exporter(liste, await factures.NomsStructuresAsync(ct), montants);
        return await fichiers.EnregistrerAsync($"Factures {DateTime.Now:yyyy-MM-dd HHmm}.xlsx", contenu, ct);
    }
}
