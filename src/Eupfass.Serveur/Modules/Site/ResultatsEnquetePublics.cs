using Eupfass.Domaine.Prestations.Enquetes;
using Eupfass.Serveur.Donnees;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Modules.Site;

/// <summary>
/// Les résultats d'enquête affichés sur le site : questionnaires publiés, fiches répondues des échantillons CLÔTURÉS,
/// sans texte libre (un patient a pu y écrire un nom). Le seuil de 10 fiches est revérifié à chaque lecture :
/// rouvrir un échantillon peut repasser sous le seuil, et les résultats disparaissent alors du site.
/// </summary>
public sealed class ServiceResultatsEnquete(EupfassDbContext db)
{
    public async Task<List<ResultatsQuestionnaire>> PublicsAsync(CancellationToken ct = default)
    {
        var resultats = new List<ResultatsQuestionnaire>();
        var questionnaires = await db.Questionnaires.AsNoTracking().Where(q => q.ResultatsPublics && !q.EstSupprime).OrderBy(q => q.Intitule).ToListAsync(ct);
        foreach (var q in questionnaires)
        {
            var echantillons = await db.Echantillons.AsNoTracking().Where(e => e.IdQuestionnaire == q.Id).ToListAsync(ct);
            var ids = echantillons.Select(e => e.Id).ToList();
            var fiches = ReglesEnquete.FichesPubliables(echantillons,
                await db.FichesEnquete.AsNoTracking().Where(f => ids.Contains(f.IdEchantillon)).ToListAsync(ct));
            if (fiches.Count >= ReglesEnquete.SeuilPublication)
                resultats.Add(ResultatsEnquete.Calculer(q, fiches, avecTextes: false));
        }
        return resultats;
    }
}
