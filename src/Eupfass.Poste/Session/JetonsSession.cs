namespace Eupfass.Poste.Session;

/// <summary>
/// Le badge JWT de la session en cours, gardé en mémoire seulement (jamais sur disque) :
/// il disparaît quand on ferme l'application. Un seul objet pour toute l'application (Singleton).
/// </summary>
public sealed class JetonsSession
{
    public string? Badge { get; private set; }
    public DateTime ExpireLe { get; private set; }

    public void Definir(string badge, DateTime expireLe) => (Badge, ExpireLe) = (badge, expireLe);

    public void Oublier() => (Badge, ExpireLe) = (null, default);

    /// <summary>Valide encore au moins une minute ? (marge pour le temps de l'appel)</summary>
    public bool EstValide(DateTime maintenant) => Badge is not null && ExpireLe > maintenant.AddMinutes(1);
}
