using System.Text.Json;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Performances;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Donnees;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Modules.Administration;

/// <summary>
/// Les données du socle sur le poste. Même modèle que ServiceFacturesPoste (vérifier, modifier, mettre en
/// file, enregistrer), mais GÉNÉRIQUE : <c>T</c> peut être n'importe quel type du socle (Bailleur, Projet,
/// ZoneSante, Structure, Succursale, Fonction, Agent, Contrat...). Une seule classe au lieu de dix presque identiques.
/// </summary>
public sealed class ServiceSoclePoste(BaseLocale db)
{
    /// <summary>
    /// Les lignes non supprimées, triées par nom. AsNoTracking : l'écran peut modifier ces objets
    /// (formulaire) sans toucher la base tant qu'il n'appelle pas EnregistrerAsync.
    /// </summary>
    public async Task<List<T>> ListerAsync<T>(CancellationToken ct = default) where T : Entite =>
        (await db.Set<T>().AsNoTracking().Where(e => !e.EstSupprime).ToListAsync(ct))
            .OrderBy(NomAffiche)
            .ToList();

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> EnregistrerAsync<T>(T entite, CancellationToken ct = default) where T : Entite
    {
        ReglesSocle.Preparer(entite);
        var refus = ReglesSocle.RaisonRefus(entite);
        if (refus is not null) return refus;

        var existante = await db.Set<T>().FindAsync([entite.Id], ct);
        if (existante is null)
            db.Set<T>().Add(entite);
        else if (!ReferenceEquals(existante, entite))
            db.Entry(existante).CurrentValues.SetValues(entite);

        db.OperationsEnAttente.Add(new OperationEnAttente
        {
            // Le module qui gère ce type (Présence pour agents, fonctions et succursales ; Achat pour le reste)
            Module = ReglesSocle.PermissionPour(typeof(T).Name).StartsWith("PRES.")
                ? global::Eupfass.Domaine.Commun.Modules.Presence
                : global::Eupfass.Domaine.Commun.Modules.AchatPrestations,
            TypeOperation = OperationsSocle.EnregistrerSocle,
            EntiteId = entite.Id,
            DonneesJson = JsonSerializer.Serialize(new OperationsSocle.DonneesEnregistrerSocle(typeof(T).Name,
                JsonSerializer.Serialize(entite))),
        });
        await db.SaveChangesAsync(ct);
        return null;
    }

    /// <summary>
    /// Enregistre les lignes préparées par l'import Excel. Le « switch » retrouve le type exact de chaque
    /// ligne pour appeler EnregistrerAsync&lt;Projet&gt;, EnregistrerAsync&lt;Agent&gt;...
    /// </summary>
    /// <returns>Le nombre de lignes enregistrées.</returns>
    public async Task<int> ImporterAsync(IEnumerable<Entite> lignes, CancellationToken ct = default)
    {
        var nombre = 0;
        foreach (var ligne in lignes)
        {
            string? refus = ligne switch
            {
                Bailleur b => await EnregistrerAsync(b, ct),
                Fonction f => await EnregistrerAsync(f, ct),
                Projet p => await EnregistrerAsync(p, ct),
                ZoneSante z => await EnregistrerAsync(z, ct),
                Structure s => await EnregistrerAsync(s, ct),
                Succursale s => await EnregistrerAsync(s, ct),
                Agent a => await EnregistrerAsync(a, ct),
                Contrat c => await EnregistrerAsync(c, ct),
                Tarif t => await EnregistrerAsync(t, ct),
                Indicateur i => await EnregistrerAsync(i, ct),
                PalierPerformance p => await EnregistrerAsync(p, ct),
                _ => "Type non pris en charge.",
            };
            if (refus is null) nombre++;
        }
        return nombre;
    }

    /// <summary>
    /// Les lignes saisies sur ce poste et pas encore acceptées par le serveur (badge « En attente » des listes,
    /// comme le SyncStatus de la Suite).
    /// </summary>
    public async Task<HashSet<Guid>> IdsEnAttenteAsync(CancellationToken ct = default) =>
        (await db.OperationsEnAttente.AsNoTracking()
            .Where(o => o.TypeOperation == OperationsSocle.EnregistrerSocle)
            .Select(o => o.EntiteId).ToListAsync(ct)).ToHashSet();

    /// <summary>Suppression « logique » : la ligne reste, marquée supprimée, pour que les autres postes le sachent.</summary>
    public async Task<string?> SupprimerAsync<T>(Guid id, CancellationToken ct = default) where T : Entite
    {
        var entite = await db.Set<T>().FindAsync([id], ct);
        if (entite is null) return "Ligne introuvable sur ce poste.";
        entite.EstSupprime = true;
        return await EnregistrerAsync(entite, ct);
    }

    public static string NomAffiche(Entite e) => e switch
    {
        Bailleur b => string.IsNullOrWhiteSpace(b.Sigle) ? b.Nom : $"{b.Sigle} · {b.Nom}",
        Fonction f => f.Nom,
        Projet p => p.Nom,
        ZoneSante z => z.Nom,
        Structure s => s.Nom,
        Succursale s => s.Nom,
        Agent a => a.NomComplet,
        Contrat c => c.Numero,
        Tarif t => $"{t.Service} (TP {t.Tp:N2}, TM {t.TmContractuel:N2})",
        Indicateur i => $"{i.Code} · {i.Libelle}",
        PalierPerformance p => $"{p.DepuisPourcent:000.00}",
        _ => e.Id.ToString(),
    };
}
