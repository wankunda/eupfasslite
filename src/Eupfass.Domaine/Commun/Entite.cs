namespace Eupfass.Domaine.Commun;

/// <summary>
/// Classe de base de toutes les tables qui voyagent entre le serveur et les postes.
/// </summary>
/// <remarks>
/// <para><b>Id</b> : un Guid créé sur le poste lui-même, même hors ligne. Pas besoin de demander au serveur
/// « quel est le prochain numéro ? » : deux postes ne peuvent pas inventer le même Guid.</para>
/// <para><b>Version</b> : donnée par le serveur à chaque enregistrement. Le poste demande « tout ce qui a une
/// version plus grande que la dernière que j'ai reçue » : c'est le cœur de la synchronisation.</para>
/// <para><b>EstSupprime</b> : on ne supprime jamais vraiment une ligne synchronisée (suppression « logique »),
/// sinon les postes ne sauraient pas qu'elle a disparu.</para>
/// </remarks>
public abstract class Entite
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public long Version { get; set; }
    public DateTime ModifieLe { get; set; }
    public bool EstSupprime { get; set; }
}
