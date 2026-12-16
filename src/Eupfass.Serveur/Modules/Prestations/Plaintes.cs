using System.Collections.Concurrent;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Plaintes;
using Eupfass.Domaine.Synchro;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Synchro;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Modules.Prestations;

/// <summary>Donne le numéro « PL-aaaa-nnn » d'une nouvelle plainte (le serveur seul numérote : il voit toutes les plaintes).</summary>
internal static class NumerotationPlaintes
{
    public static async Task<string> ProchainAsync(EupfassDbContext db, int annee, CancellationToken ct)
    {
        var prefixe = $"PL-{annee}-";
        var existants = await db.Plaintes.Where(p => p.Numero.StartsWith(prefixe)).Select(p => p.Numero).ToListAsync(ct);
        // Plaintes ajoutées dans cette même transaction (plusieurs opérations dans un envoi)
        existants.AddRange(db.ChangeTracker.Entries<Plainte>().Select(e => e.Entity.Numero));
        return ReglesPlaintes.NumeroSuivant(existants, annee);
    }
}

/// <summary>
/// Plaintes déposées et suivies par le public sur le site, sans compte. Le plaignant reçoit un numéro et un code de suivi
/// montré UNE SEULE FOIS ; pour suivre sa plainte il faut le numéro ET le code.
/// </summary>
public sealed class ServicePlaintesPubliques(EupfassDbContext db, TimeProvider horloge)
{
    /// <summary>Les structures proposées dans le formulaire (noms seulement).</summary>
    public Task<List<Structure>> StructuresAsync(CancellationToken ct = default) =>
        db.Structures.AsNoTracking().Where(s => !s.EstSupprime).OrderBy(s => s.Nom).ToListAsync(ct);

    /// <returns>L'accusé de réception, ou la raison du refus.</returns>
    public async Task<(ResultatDepotPlainte? Resultat, string? Refus)> DeposerAsync(DepotPlaintePublique depot, CancellationToken ct = default)
    {
        var structureExiste = depot.IdStructure is { } id && await db.Structures.AnyAsync(s => s.Id == id && !s.EstSupprime, ct);
        if (ReglesPlaintes.RaisonRefusDepot(depot, structureExiste) is { } refus) return (null, refus);

        var aujourdhui = DateOnly.FromDateTime(horloge.GetLocalNow().DateTime);
        var code = ReglesPlaintes.GenererCode();
        // Deux dépôts au même moment peuvent viser le même numéro : l'index unique en refuse un, qui réessaie
        for (var essai = 1; ; essai++)
        {
            var plainte = ReglesPlaintes.Creer(depot, code, aujourdhui);
            plainte.Numero = await NumerotationPlaintes.ProchainAsync(db, aujourdhui.Year, ct);
            db.Plaintes.Add(plainte);
            try
            {
                await db.SaveChangesAsync(ct);
                return (new ResultatDepotPlainte(plainte.Numero, code, plainte.DateLimiteReponse), null);
            }
            catch (DbUpdateException) when (essai < 5)
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    /// <summary>Le suivi public, ou null si le numéro et le code ne vont pas ensemble (même réponse pour un numéro inconnu).</summary>
    public async Task<SuiviPlaintePublique?> SuivreAsync(string? numero, string? code, CancellationToken ct = default)
    {
        var n = (numero ?? "").Trim().ToUpperInvariant();
        if (n.Length is < 5 or > 20 || string.IsNullOrWhiteSpace(code)) return null;
        var plainte = await db.Plaintes.AsNoTracking().FirstOrDefaultAsync(p => p.Numero == n && !p.EstSupprime, ct);
        return plainte is not null && ReglesPlaintes.CodeValide(plainte, code) ? ReglesPlaintes.Suivi(plainte) : null;
    }
}

/// <summary>Limite les envois du site par adresse : 5 par heure. Gardé en mémoire (un redémarrage remet les compteurs à zéro).</summary>
public sealed class LimiteurDepots
{
    public const int MaximumParHeure = 5;
    private readonly ConcurrentDictionary<string, List<DateTime>> _envois = new();

    /// <summary>Note un envoi pour cette clé (adresse) ; faux si elle a déjà atteint la limite.</summary>
    /// <param name="maximum">Envois permis par heure (5 par défaut ; 3 pour « Mot de passe oublié », comme la Suite).</param>
    public bool Autoriser(string? cle, DateTime maintenantUtc, int maximum = MaximumParHeure)
    {
        var liste = _envois.GetOrAdd(string.IsNullOrWhiteSpace(cle) ? "inconnue" : cle, _ => []);
        lock (liste)
        {
            liste.RemoveAll(d => d < maintenantUtc.AddHours(-1));
            if (liste.Count >= maximum) return false;
            liste.Add(maintenantUtc);
            return true;
        }
    }
}

/// <summary>Saisie ou correction d'une plainte par un agent (hors ligne).</summary>
public sealed class GestionnaireEnregistrerPlainte(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsPlaintes.EnregistrerPlainte;
    public string Permission => CatalogueDroits.Registres.SaisirPlainte;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<SaisiePlainte>(operation) is not { } s) return "Contenu de l'opération illisible.";
        var existante = await db.Plaintes.FirstOrDefaultAsync(p => p.Id == s.IdPlainte, ct);
        if (ReglesPlaintes.EstSensible(existante?.Categorie ?? s.Categorie) && !acteur.APermission(CatalogueDroits.Registres.ConsulterPlaintesSensibles))
            return "Les plaintes EAS/HS sont réservées aux comptes habilités.";

        // Un jour de marge : le poste vit à l'heure locale
        var refus = ReglesPlaintes.RaisonRefusSaisie(s, existante, DateOnly.FromDateTime(horloge.GetUtcNow().UtcDateTime).AddDays(1));
        if (refus is not null) return refus;

        if (ReglesPlaintes.Appliquer(s, existante, acteur.Id) is { } nouvelle)
        {
            nouvelle.Numero = await NumerotationPlaintes.ProchainAsync(db, nouvelle.DateReception.Year, ct);
            db.Plaintes.Add(nouvelle);
        }
        return null;
    }
}

/// <summary>Changement de statut d'une plainte (traitement, réponse, clôture, annulation).</summary>
public sealed class GestionnaireChangerStatutPlainte(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsPlaintes.ChangerStatutPlainte;
    public string Permission => CatalogueDroits.Registres.TraiterPlainte;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<ChangementStatutPlainte>(operation) is not { } c) return "Contenu de l'opération illisible.";
        var plainte = await db.Plaintes.FirstOrDefaultAsync(p => p.Id == c.IdPlainte, ct);
        if (plainte is not null && ReglesPlaintes.EstSensible(plainte.Categorie) && !acteur.APermission(CatalogueDroits.Registres.ConsulterPlaintesSensibles))
            return "Les plaintes EAS/HS sont réservées aux comptes habilités.";

        var aujourdhui = DateOnly.FromDateTime(horloge.GetUtcNow().UtcDateTime).AddDays(1);
        var refus = ReglesPlaintes.RaisonRefusChangement(plainte, c, aujourdhui);
        if (refus is null) ReglesPlaintes.Appliquer(plainte!, c, aujourdhui);
        return refus;
    }
}
