namespace Eupfass.Domaine.Synchro;

// Les messages échangés entre le poste et le serveur. Ce sont de simples « records » :
// des classes immuables, pensées pour être transformées en JSON et relues de l'autre côté.

/// <summary>
/// Une action faite sur le poste (souvent hors ligne), en attente d'être envoyée au serveur.
/// Exemple : « le vérificateur a validé le dossier X ».
/// </summary>
/// <param name="OperationId">Identifiant unique : si le poste renvoie deux fois la même opération
/// (coupure réseau pendant l'envoi), le serveur la reconnaît et ne l'applique qu'une fois.</param>
/// <param name="DonneesJson">Le détail de l'action (voir <see cref="OperationsFactures"/>).</param>
public sealed record OperationSynchro(
    Guid OperationId,
    string Module,
    string TypeOperation,
    Guid EntiteId,
    string DonneesJson,
    DateTime CreeLe);

public sealed record DemandeEnvoi(List<OperationSynchro> Operations);

public sealed record ResultatOperation(Guid OperationId, bool Acceptee, string? Message = null);

public sealed record ReponseEnvoi(List<ResultatOperation> Resultats);

/// <summary>Une ligne modifiée sur le serveur, que le poste doit recopier dans sa base locale.</summary>
public sealed record Changement(string TypeEntite, Guid EntiteId, long Version, bool EstSupprime, string DonneesJson);

/// <param name="VersionSuivante">À renvoyer au prochain appel (« depuis »).</param>
/// <param name="IlEnReste">Vrai si le serveur a coupé la liste : le poste redemande tout de suite.</param>
public sealed record ReponseReception(List<Changement> Changements, long VersionSuivante, bool IlEnReste);
