namespace Eupfass.Serveur.Donnees;

/// <summary>
/// Mémoire des opérations déjà reçues. Si un poste renvoie la même opération (le réseau a coupé
/// avant qu'il reçoive la réponse), le serveur renvoie le même résultat sans l'appliquer deux fois.
/// On appelle cela « l'idempotence ».
/// </summary>
public class OperationTraitee
{
    public Guid OperationId { get; set; }
    public bool Acceptee { get; set; }
    public string? Message { get; set; }
    public DateTime TraiteeLe { get; set; }
}
