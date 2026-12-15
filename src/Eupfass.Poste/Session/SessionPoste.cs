namespace Eupfass.Poste.Session;

/// <summary>L'utilisateur connecté sur ce poste et ses permissions (ex. « ACHAT.Acceder »).</summary>
public sealed record UtilisateurConnecte(Guid Id, string NomComplet, IReadOnlySet<string> Permissions);

/// <summary>
/// Qui est connecté en ce moment ? Un seul objet pour toute l'application (enregistré en Singleton).
/// Les layouts l'interrogent pour savoir s'il faut renvoyer vers la page de connexion,
/// et quels modules afficher.
/// </summary>
public sealed class SessionPoste
{
    public UtilisateurConnecte? Utilisateur { get; private set; }

    public bool EstConnecte => Utilisateur is not null;

    /// <summary>Prévient les écrans quand on se connecte ou se déconnecte (pour se redessiner).</summary>
    public event Action? AChange;

    public bool APermission(string code) => Utilisateur?.Permissions.Contains(code) == true;

    public void Ouvrir(UtilisateurConnecte utilisateur)
    {
        Utilisateur = utilisateur;
        AChange?.Invoke();
    }

    public void Fermer()
    {
        Utilisateur = null;
        AChange?.Invoke();
    }
}
