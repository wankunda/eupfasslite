using Eupfass.Domaine.Site;
using Eupfass.Serveur.Donnees;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Eupfass.Serveur.Modules.Site;

/// <summary>Réglages du site public (section « Site » d'appsettings.json).</summary>
public sealed class OptionsSite
{
    public const string Section = "Site";

    /// <summary>La monnaie des montants de Lite (factures, contrats). CDF par défaut, comme dans la Suite.</summary>
    public Monnaie MonnaieLite { get; set; } = Monnaie.CDF;
}

/// <summary>
/// Les chiffres que lisent les pages du site : historique importé + calcul depuis Lite, fusionnés par
/// <see cref="ReglesStatistiques.Fusionner"/>. Le résultat est gardé 10 minutes en mémoire : le site ne relit pas
/// toute la base à chaque visite, et une nouvelle facture payée apparaît au plus tard 10 minutes après.
/// Un import d'historique vide ce cache (le changement se voit tout de suite).
/// </summary>
public sealed class ServiceVitrine(EupfassDbContext db, IMemoryCache cache, IOptions<OptionsSite> options, TimeProvider horloge)
{
    public const string CleCache = "site-vitrine";
    private static readonly TimeSpan DureeCache = TimeSpan.FromMinutes(10);

    public async Task<DonneesVitrine> DonneesAsync(CancellationToken ct = default) =>
        (await cache.GetOrCreateAsync(CleCache, async entree =>
        {
            entree.AbsoluteExpirationRelativeToNow = DureeCache;
            return await CalculerAsync(ct);
        }))!;

    private async Task<DonneesVitrine> CalculerAsync(CancellationToken ct)
    {
        // AsNoTracking : lecture seule, EF ne surveille pas ces milliers d'objets
        var calcul = CalculVitrine.Calculer(
            await db.Projets.AsNoTracking().ToListAsync(ct),
            await db.ZonesSante.AsNoTracking().ToListAsync(ct),
            await db.Structures.AsNoTracking().ToListAsync(ct),
            await db.Factures.AsNoTracking().Include(f => f.Dossiers)
                .Where(f => f.Etat == Domaine.Prestations.Factures.EtatFacture.Validee || f.Etat == Domaine.Prestations.Factures.EtatFacture.Payee)
                .ToListAsync(ct),
            await db.Contrats.AsNoTracking().ToListAsync(ct),
            options.Value.MonnaieLite,
            horloge.GetUtcNow().UtcDateTime);

        var historique = new Historique(
            await db.StatProjets.AsNoTracking().ToListAsync(ct),
            await db.StatMissions.AsNoTracking().ToListAsync(ct),
            await db.StatPaiements.AsNoTracking().ToListAsync(ct),
            await db.StatContrats.AsNoTracking().ToListAsync(ct));
        var dernierImport = await db.StatImports.OrderByDescending(i => i.Date).Select(i => (DateTime?)i.Date).FirstOrDefaultAsync(ct);

        return ReglesStatistiques.Fusionner(historique, calcul, dernierImport);
    }
}

/// <summary>
/// L'import de l'historique (Administration, en ligne). Le fichier est LA référence : un import REMPLACE tout
/// l'historique précédent. On corrige donc le fichier Excel et on le réimporte, sans risque de doublon.
/// </summary>
public sealed class ServiceHistorique(EupfassDbContext db, IMemoryCache cache, TimeProvider horloge)
{
    public async Task<ApercuHistorique> ApercuAsync(CancellationToken ct = default)
    {
        var dernier = await db.StatImports.AsNoTracking().OrderByDescending(i => i.Date).FirstOrDefaultAsync(ct);
        return new ApercuHistorique(await db.StatProjets.CountAsync(ct), await db.StatMissions.CountAsync(ct),
            await db.StatPaiements.CountAsync(ct), await db.StatContrats.CountAsync(ct), dernier?.Date, dernier?.NomCompte, dernier?.NomFichier);
    }

    /// <returns>null si c'est fait, sinon toutes les erreurs (rien n'est enregistré).</returns>
    public async Task<List<string>?> ImporterAsync(DemandeImportHistorique demande, Guid idCompte, string nomCompte, CancellationToken ct = default)
    {
        var h = demande.Historique;
        // Le serveur REFAIT les contrôles du poste : il ne fait pas confiance à ce qu'on lui envoie
        var projetsLite = await db.Projets.Where(p => !p.EstSupprime).Select(p => p.Nom).ToListAsync(ct);
        var erreurs = ReglesHistorique.Controler(h, projetsLite);
        if (erreurs.Count > 0) return erreurs;

        // Tout ou rien : si l'enregistrement échoue, l'ancien historique reste en place
        await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        db.StatProjets.RemoveRange(db.StatProjets);
        db.StatMissions.RemoveRange(db.StatMissions);
        db.StatPaiements.RemoveRange(db.StatPaiements);
        db.StatContrats.RemoveRange(db.StatContrats);

        // De nouveaux Id côté serveur : on ne garde pas ceux envoyés par le poste
        db.StatProjets.AddRange(h.Projets.Select(p => { p.Id = Guid.CreateVersion7(); return p; }));
        db.StatMissions.AddRange(h.Missions.Select(m => { m.Id = Guid.CreateVersion7(); return m; }));
        db.StatPaiements.AddRange(h.Paiements.Select(p => { p.Id = Guid.CreateVersion7(); return p; }));
        db.StatContrats.AddRange(h.Contrats.Select(c => { c.Id = Guid.CreateVersion7(); return c; }));
        db.StatImports.Add(new StatImport
        {
            Date = horloge.GetUtcNow().UtcDateTime, IdCompte = idCompte, NomCompte = nomCompte,
            NomFichier = demande.NomFichier is { Length: > 260 } nom ? nom[..260] : demande.NomFichier, NombreLignes = h.NombreLignes,
        });
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);

        cache.Remove(ServiceVitrine.CleCache);
        return null;
    }
}
