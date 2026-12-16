using Eupfass.Domaine.Prestations.Factures;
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

    /// <summary>
    /// Permission demandée pour entrer, ex. « ACHAT.Verification.Decider ». Quand la permission dépend du
    /// contenu (ex. changer l'état d'une facture), on met celle du module et le gestionnaire vérifie le reste.
    /// Chaîne vide : aucune permission commune ne convient (ex. le socle, géré par deux modules) ; le
    /// gestionnaire DOIT alors faire tout le contrôle lui-même dans AppliquerAsync.
    /// </summary>
    string Permission { get; }

    /// <summary>
    /// Applique l'opération dans le DbContext (sans SaveChanges) ; renvoie null si tout va bien, sinon la raison du refus.
    /// </summary>
    /// <param name="acteur">Qui envoie l'opération (son compte et ses permissions, lus dans le badge).</param>
    Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct);
}
