using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Donnees;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Synchro;

/// <summary>Ce qu'une synchronisation a fait, pour l'afficher à l'utilisateur.</summary>
public sealed record BilanSynchro(int Envoyees, int Refusees, int Recues);

/// <summary>
/// Une synchronisation, en deux temps et toujours dans cet ordre :
/// <list type="number">
/// <item><b>Envoyer</b> d'abord les opérations en attente (le travail de l'utilisateur passe en premier) ;</item>
/// <item><b>Recevoir</b> ensuite les changements du serveur, page par page.</item>
/// </list>
/// Si le réseau coupe au milieu, rien n'est perdu : les opérations restent dans la file,
/// et la dernière version reçue n'avance qu'après l'enregistrement de chaque page.
/// </summary>
public sealed class MoteurSynchro(BaseLocale db, ClientSynchro client, IEnumerable<IAppliqueurChangement> appliqueurs)
{
    public async Task<BilanSynchro> SynchroniserAsync(CancellationToken ct = default)
    {
        var (envoyees, refusees) = await EnvoyerAsync(ct);
        var recues = await RecevoirAsync(ct);
        return new BilanSynchro(envoyees, refusees, recues);
    }

    private async Task<(int Envoyees, int Refusees)> EnvoyerAsync(CancellationToken ct)
    {
        var enAttente = await db.OperationsEnAttente
            .Where(o => o.Refus == null)
            .OrderBy(o => o.CreeLe)
            .ToListAsync(ct);
        if (enAttente.Count == 0) return (0, 0);

        var demande = new DemandeEnvoi(enAttente
            .Select(o => new OperationSynchro(o.OperationId, o.Module, o.TypeOperation, o.EntiteId, o.DonneesJson, o.CreeLe))
            .ToList());
        var reponse = await client.EnvoyerAsync(demande, ct);

        var refusees = 0;
        foreach (var resultat in reponse.Resultats)
        {
            var operation = enAttente.First(o => o.OperationId == resultat.OperationId);
            if (resultat.Acceptee)
                db.OperationsEnAttente.Remove(operation); // acceptée : on vide la boîte d'envoi
            else
            {
                operation.Refus = resultat.Message ?? "Refusée par le serveur.";
                refusees++;
            }
        }
        await db.SaveChangesAsync(ct);
        return (reponse.Resultats.Count - refusees, refusees);
    }

    private async Task<int> RecevoirAsync(CancellationToken ct)
    {
        var etat = await db.EtatSynchro.FindAsync([1], ct) ?? db.EtatSynchro.Add(new EtatSynchro()).Entity;
        var total = 0;

        while (true)
        {
            var reponse = await client.RecevoirAsync(etat.DerniereVersion, ct);
            foreach (var changement in reponse.Changements)
            {
                var appliqueur = appliqueurs.FirstOrDefault(a => a.TypeEntite == changement.TypeEntite);
                if (appliqueur is not null)
                    await appliqueur.AppliquerAsync(db, changement, ct);
            }

            etat.DerniereVersion = reponse.VersionSuivante;
            etat.DerniereSynchro = DateTime.UtcNow;
            await db.SaveChangesAsync(ct); // la page ET la nouvelle version ensemble
            total += reponse.Changements.Count;

            if (!reponse.IlEnReste) return total;
        }
    }
}
