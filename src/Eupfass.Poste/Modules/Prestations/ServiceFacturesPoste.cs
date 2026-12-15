using System.Text.Json;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Donnees;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Modules.Prestations;

/// <summary>
/// Le service que la rubrique Vérification du module Achat de prestations appelle. Il montre LE modèle à suivre pour toute action hors ligne :
/// <list type="number">
/// <item>vérifier avec la règle partagée (Eupfass.Domaine) ;</item>
/// <item>modifier la base locale tout de suite (l'utilisateur voit le résultat sans attendre le réseau) ;</item>
/// <item>ajouter une opération dans la file, pour que le serveur fasse la même chose plus tard ;</item>
/// <item>enregistrer les deux ensemble (un seul SaveChanges = tout ou rien).</item>
/// </list>
/// </summary>
public sealed class ServiceFacturesPoste(BaseLocale db)
{
    public Task<List<Facture>> FacturesOuvertesAsync(CancellationToken ct = default) =>
        db.Factures
            .Include(f => f.Dossiers)
            .Where(f => f.Etat == EtatFacture.Ouverte)
            .OrderBy(f => f.Periode)
            .ToListAsync(ct);

    /// <returns>null si c'est fait, sinon la raison du refus (à afficher à l'utilisateur).</returns>
    public async Task<string?> DeciderDossierAsync(Guid idDossier, EtatDossier decision, string? motif, CancellationToken ct = default)
    {
        var dossier = await db.Dossiers.FirstOrDefaultAsync(d => d.Id == idDossier, ct);
        if (dossier is null) return "Dossier introuvable sur ce poste.";
        var facture = await db.Factures.FirstAsync(f => f.Id == dossier.IdFacture, ct);

        // 1. Même règle que le serveur
        var refus = ReglesFactures.RaisonRefusDecision(facture, decision, motif);
        if (refus is not null) return refus;

        // 2. Changement local immédiat
        dossier.Etat = decision;
        dossier.Motif = motif;

        // 3. L'opération à envoyer plus tard
        db.OperationsEnAttente.Add(new OperationEnAttente
        {
            Module = global::Eupfass.Domaine.Commun.Modules.AchatPrestations,
            TypeOperation = OperationsFactures.DeciderDossier,
            EntiteId = dossier.Id,
            DonneesJson = JsonSerializer.Serialize(new OperationsFactures.DonneesDeciderDossier(idDossier, decision, motif)),
        });

        // 4. Tout ou rien
        await db.SaveChangesAsync(ct);
        return null;
    }
}
