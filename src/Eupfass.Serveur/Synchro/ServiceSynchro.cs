using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Synchro;
using Eupfass.Serveur.Donnees;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Synchro;

/// <summary>
/// Le chef d'orchestre de la synchronisation côté serveur. Deux méthodes, deux sens :
/// <list type="bullet">
/// <item><b>Envoyer</b> (poste → serveur) : appliquer les opérations faites sur le poste.</item>
/// <item><b>Recevoir</b> (serveur → poste) : donner au poste les lignes modifiées depuis sa dernière visite.</item>
/// </list>
/// Les gestionnaires et les sources sont « injectés » : le service ne connaît aucun module en particulier.
/// </summary>
public sealed class ServiceSynchro(
    EupfassDbContext db,
    IEnumerable<IGestionnaireOperation> gestionnaires,
    IEnumerable<ISourceSynchro> sources)
{
    public async Task<ReponseEnvoi> EnvoyerAsync(DemandeEnvoi demande, Acteur acteur, CancellationToken ct = default)
    {
        var resultats = new List<ResultatOperation>();

        foreach (var operation in demande.Operations)
        {
            // 1. Déjà reçue ? On renvoie la même réponse, sans rien refaire.
            var dejaTraitee = await db.OperationsTraitees.FindAsync([operation.OperationId], ct);
            if (dejaTraitee is not null)
            {
                resultats.Add(new ResultatOperation(operation.OperationId, dejaTraitee.Acceptee, dejaTraitee.Message));
                continue;
            }

            // 2. Trouver le gestionnaire et vérifier la permission
            var gestionnaire = gestionnaires.FirstOrDefault(g => g.TypeOperation == operation.TypeOperation);
            string? refus = gestionnaire switch
            {
                null => $"Opération inconnue : {operation.TypeOperation}.",
                _ when gestionnaire.Permission.Length > 0 && !acteur.APermission(gestionnaire.Permission) => "Vous n'avez pas la permission de faire cette action.",
                _ => await gestionnaire.AppliquerAsync(operation, acteur, db, ct),
            };

            // 3. Si l'opération est refusée, on annule ce qu'elle a pu changer en mémoire
            if (refus is not null)
                foreach (var entree in db.ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged).ToList())
                    entree.State = EntityState.Detached;

            // 4. On garde la trace, et on enregistre opération + changements ensemble (une seule transaction)
            db.OperationsTraitees.Add(new OperationTraitee
            {
                OperationId = operation.OperationId,
                Acceptee = refus is null,
                Message = refus,
                TraiteeLe = DateTime.UtcNow,
            });
            await db.SaveChangesAsync(ct);

            resultats.Add(new ResultatOperation(operation.OperationId, refus is null, refus));
        }

        return new ReponseEnvoi(resultats);
    }

    public async Task<ReponseReception> RecevoirAsync(long depuisVersion, int nombreMax = 500, CancellationToken ct = default)
    {
        // On lit un peu dans chaque table, puis on garde les plus anciens changements, toutes tables confondues
        var tous = new List<Changement>();
        foreach (var source in sources)
            tous.AddRange(await source.LireAsync(db, depuisVersion, nombreMax + 1, ct));

        var page = tous.OrderBy(c => c.Version).Take(nombreMax).ToList();
        var versionSuivante = page.Count > 0 ? page[^1].Version : depuisVersion;
        return new ReponseReception(page, versionSuivante, IlEnReste: tous.Count > nombreMax);
    }
}
