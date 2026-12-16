using System.Text.Json;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Synchro;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Synchro;

namespace Eupfass.Serveur.Modules.Administration;

/// <summary>
/// Applique « enregistrer une ligne du socle » envoyée par un poste : création si l'Id est nouveau,
/// sinon recopie des valeurs. La Version et la date sont données par le serveur (SaveChangesAsync).
/// La permission dépend du type de la ligne et de l'action (ReglesSocle.PermissionPour), avec les codes de la Suite :
/// PROJ.AjouterStructure, CONTR.ModifierTarif, PERS.AjouterAgent, ADMIN.ModifierSuccursale...
/// </summary>
public sealed class GestionnaireEnregistrerSocle : IGestionnaireOperation
{
    public string TypeOperation => OperationsSocle.EnregistrerSocle;
    public string Permission => ""; // vérifiée plus bas, selon le type de la ligne

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        var donnees = JsonSerializer.Deserialize<OperationsSocle.DonneesEnregistrerSocle>(operation.DonneesJson);
        if (donnees is null || !ReglesSocle.Types.TryGetValue(donnees.TypeEntite, out var type))
            return "Contenu de l'opération illisible.";

        // JsonSerializer sait créer l'objet à partir du type trouvé dans le dictionnaire
        if (JsonSerializer.Deserialize(donnees.EntiteJson, type) is not Entite recue)
            return "Contenu de l'opération illisible.";

        // Ajouter ou modifier : ce ne sont pas les mêmes permissions (comme dans la Suite)
        var existante = (Entite?)await db.FindAsync(type, [recue.Id], ct);
        var droit = ReglesSocle.PermissionPour(donnees.TypeEntite, creation: existante is null);
        if (!acteur.APermission(droit)) return $"Permission manquante : {droit}.";

        ReglesSocle.Preparer(recue);
        var refus = ReglesSocle.RaisonRefus(recue);
        if (refus is not null) return refus;

        if (existante is null)
        {
            db.Add(recue);
        }
        else
        {
            // Recopie toutes les colonnes reçues, sauf la version : c'est le serveur qui la donne
            var version = existante.Version;
            db.Entry(existante).CurrentValues.SetValues(recue);
            existante.Version = version;
        }
        return null;
    }
}
