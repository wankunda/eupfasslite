namespace Eupfass.Poste.Session;

/// <summary>L'utilisateur connecté sur ce poste et ses permissions (ex. « ACHAT.Acceder »).</summary>
/// <param name="DoitChangerMotDePasse">Vrai tant que le mot de passe est provisoire : les écrans
/// renvoient alors vers la page « Changer mon mot de passe ».</param>
public sealed record UtilisateurConnecte(Guid Id, string NomComplet, IReadOnlySet<string> Permissions, bool DoitChangerMotDePasse = false);

/// <summary>
/// Qui est connecté en ce moment ? Un seul objet pour toute l'application (enregistré en Singleton).
/// Les layouts l'interrogent pour savoir s'il faut renvoyer vers la page de connexion,
/// et quels modules afficher.
/// </summary>
public sealed class SessionPoste
{
    public UtilisateurConnecte? Utilisateur { get; private set; }

    public bool EstConnecte => Utilisateur is not null;

    /// <summary>La reconnexion automatique (« Se souvenir de moi ») ne s'essaie qu'une fois, au lancement.</summary>
    public bool RepriseTentee { get; set; }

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
