using Eupfass.Domaine.Synchro;
using Eupfass.Serveur.Donnees;

namespace Eupfass.Serveur.Synchro;

/// <summary>
/// Un gestionnaire sait appliquer UN type d'opération (ex. « DeciderDossier »).
/// Pour ajouter une action à un module, on écrit une nouvelle classe qui implémente cette interface,
/// et on l'enregistre dans ServeurExtensions : rien d'autre à toucher.
/// </summary>
public interface IGestionnaireOperation
{
    string TypeOperation { get; }

    /// <summary>Permission demandée, ex. « ACHAT.Verification.Decider ».</summary>
    string Permission { get; }

    /// <summary>Applique l'opération dans le DbContext (sans SaveChanges) ; renvoie null si tout va bien, sinon la raison du refus.</summary>
    Task<string?> AppliquerAsync(OperationSynchro operation, EupfassDbContext db, CancellationToken ct);
}
