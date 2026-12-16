using Eupfass.Domaine.Administration;

namespace Eupfass.Poste.Session;

/// <summary>Résultat d'une tentative : l'utilisateur, ou le message d'erreur à afficher.</summary>
public sealed record ResultatConnexion(UtilisateurConnecte? Utilisateur, string? Erreur)
{
    public static ResultatConnexion Reussie(UtilisateurConnecte u) => new(u, null);
    public static ResultatConnexion Echouee(string erreur) => new(null, erreur);
}

/// <summary>
/// Vérifie un identifiant et un mot de passe. La page de connexion ne connaît que cette interface :
/// on peut changer la façon de vérifier sans toucher à l'écran.
/// </summary>
public interface IAuthentification
{
    /// <param name="seSouvenir">« Se souvenir de moi sur ce poste » : la session reprendra seule au prochain lancement.</param>
    Task<ResultatConnexion> ConnecterAsync(string identifiant, string motDePasse, bool seSouvenir = false, CancellationToken ct = default);

    /// <summary>
    /// Reconnexion automatique au lancement (comme <c>RestaurerAsync</c> de la Suite) : si « Se souvenir de moi » était
    /// coché, reprend la session du dernier compte, en ligne si le serveur répond, sinon hors ligne.
    /// </summary>
    /// <returns>L'utilisateur, ou null s'il faut passer par l'écran de connexion.</returns>
    Task<UtilisateurConnecte?> RestaurerAsync(CancellationToken ct = default);

    /// <summary>Déconnexion volontaire : « Se souvenir de moi » est oublié (comme dans la Suite).</summary>
    void Deconnecter();

    /// <summary>
    /// « Mot de passe oublié ? » : prévient les administrateurs (demande en ligne).
    /// </summary>
    /// <returns>Envoyee : le serveur a répondu (son message est à afficher tel quel) ; sinon le message d'erreur.</returns>
    Task<(bool Envoyee, string Message)> DemanderMotDePasseOublieAsync(string identifiant, CancellationToken ct = default);
}

/// <summary>
/// Pour travailler sur les écrans SANS serveur : seul l'identifiant « dev » est accepté (mot de passe
/// libre) et il reçoit toutes les permissions. Elle n'est pas branchée par défaut : voir le commentaire
/// dans MauiProgram.cs pour l'activer, en mode DEBUG seulement. La synchronisation ne marche pas avec elle.
/// </summary>
public sealed class AuthentificationDeveloppement : IAuthentification
{
    public Task<UtilisateurConnecte?> RestaurerAsync(CancellationToken ct = default) => Task.FromResult<UtilisateurConnecte?>(null);

    public void Deconnecter() { }

    public Task<(bool Envoyee, string Message)> DemanderMotDePasseOublieAsync(string identifiant, CancellationToken ct = default) =>
        Task.FromResult((false, "Pas de serveur en mode développement."));

    public Task<ResultatConnexion> ConnecterAsync(string identifiant, string motDePasse, bool seSouvenir = false, CancellationToken ct = default) =>
        Task.FromResult(identifiant == "dev"
            ? ResultatConnexion.Reussie(new UtilisateurConnecte(Guid.Empty, "Développeur",
                CatalogueDroits.Permissions.Select(p => p.Code).ToHashSet()))
            : ResultatConnexion.Echouee("Identifiant ou mot de passe incorrect."));
}
