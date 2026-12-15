using System.Text.Json;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Synchro;
using Eupfass.Serveur.Donnees;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Synchro;

/// <summary>Une table que le serveur envoie aux postes.</summary>
public interface ISourceSynchro
{
    Task<List<Changement>> LireAsync(EupfassDbContext db, long depuisVersion, int nombreMax, CancellationToken ct);
}

/// <summary>
/// Version « générique » : une seule classe sert pour toutes les tables. <c>T</c> est remplacé
/// par Facture, Dossier, Pointage... au moment de l'enregistrement (voir ServeurExtensions).
/// </summary>
public sealed class SourceSynchro<T> : ISourceSynchro where T : Entite
{
    public async Task<List<Changement>> LireAsync(EupfassDbContext db, long depuisVersion, int nombreMax, CancellationToken ct)
    {
        var lignes = await db.Set<T>()
            .AsNoTracking()
            .Where(e => e.Version > depuisVersion)
            .OrderBy(e => e.Version)
            .Take(nombreMax)
            .ToListAsync(ct);

        return lignes
            .Select(e => new Changement(typeof(T).Name, e.Id, e.Version, e.EstSupprime, JsonSerializer.Serialize(e)))
            .ToList();
    }
}
