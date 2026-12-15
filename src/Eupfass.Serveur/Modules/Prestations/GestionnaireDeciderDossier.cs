using System.Text.Json;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Synchro;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Synchro;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Modules.Prestations;

/// <summary>
/// Exemple complet d'opération : un vérificateur valide, ajourne ou écarte un dossier.
/// Le serveur refait la vérification avec la MÊME règle que le poste (ReglesFactures) :
/// on ne fait jamais confiance aveuglément à ce qu'envoie un poste.
/// </summary>
public sealed class GestionnaireDeciderDossier : IGestionnaireOperation
{
    public string TypeOperation => OperationsFactures.DeciderDossier;
    public string Permission => CatalogueDroits.Achat.DeciderDossier;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, EupfassDbContext db, CancellationToken ct)
    {
        var donnees = JsonSerializer.Deserialize<OperationsFactures.DonneesDeciderDossier>(operation.DonneesJson);
        if (donnees is null) return "Contenu de l'opération illisible.";

        var dossier = await db.Dossiers.FirstOrDefaultAsync(d => d.Id == donnees.IdDossier, ct);
        if (dossier is null) return "Dossier introuvable.";

        var facture = await db.Factures.FirstAsync(f => f.Id == dossier.IdFacture, ct);
        var refus = ReglesFactures.RaisonRefusDecision(facture, donnees.Decision, donnees.Motif);
        if (refus is not null) return refus;

        dossier.Etat = donnees.Decision;
        dossier.Motif = donnees.Motif;
        return null;
    }
}
