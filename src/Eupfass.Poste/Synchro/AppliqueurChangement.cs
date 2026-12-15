using System.Text.Json;
using Eupfass.Domaine.Commun;
using Eupfass.Poste.Donnees;

namespace Eupfass.Poste.Synchro;

/// <summary>Recopie dans la base locale une ligne reçue du serveur.</summary>
public interface IAppliqueurChangement
{
    string TypeEntite { get; }
    Task AppliquerAsync(BaseLocale db, Domaine.Synchro.Changement changement, CancellationToken ct);
}

/// <summary>
/// Version générique : « si la ligne existe, je la mets à jour ; sinon je l'ajoute ;
/// si elle est supprimée sur le serveur, je l'enlève du poste ».
/// </summary>
public sealed class AppliqueurChangement<T> : IAppliqueurChangement where T : Entite
{
    public string TypeEntite => typeof(T).Name;

    public async Task AppliquerAsync(BaseLocale db, Domaine.Synchro.Changement changement, CancellationToken ct)
    {
        var existante = await db.Set<T>().FindAsync([changement.EntiteId], ct);

        if (changement.EstSupprime)
        {
            if (existante is not null) db.Remove(existante);
            return;
        }

        var recue = JsonSerializer.Deserialize<T>(changement.DonneesJson)!;
        if (existante is null)
            db.Add(recue);
        else
            db.Entry(existante).CurrentValues.SetValues(recue); // copie les colonnes, pas les listes
    }
}
