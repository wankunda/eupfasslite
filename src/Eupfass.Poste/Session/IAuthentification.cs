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
    Task<ResultatConnexion> ConnecterAsync(string identifiant, string motDePasse, CancellationToken ct = default);
}

/// <summary>
/// Pour travailler sur les écrans SANS serveur : seul l'identifiant « dev » est accepté (mot de passe
/// libre) et il reçoit toutes les permissions. Elle n'est pas branchée par défaut : voir le commentaire
/// dans MauiProgram.cs pour l'activer, en mode DEBUG seulement. La synchronisation ne marche pas avec elle.
/// </summary>
public sealed class AuthentificationDeveloppement : IAuthentification
{
    public Task<ResultatConnexion> ConnecterAsync(string identifiant, string motDePasse, CancellationToken ct = default) =>
        Task.FromResult(identifiant == "dev"
            ? ResultatConnexion.Reussie(new UtilisateurConnecte(Guid.Empty, "Développeur",
                CatalogueDroits.Permissions.Select(p => p.Code).ToHashSet()))
            : ResultatConnexion.Echouee("Identifiant ou mot de passe incorrect."));
}
