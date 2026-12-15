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
/// Version actuelle : la connexion au serveur (jeton JWT + copie des droits pour le hors ligne) n'est pas
/// encore écrite, donc tout est refusé. C'est le « lot 1 » du guide d'architecture.
/// </summary>
public sealed class AuthentificationNonBranchee : IAuthentification
{
    public Task<ResultatConnexion> ConnecterAsync(string identifiant, string motDePasse, CancellationToken ct = default) =>
        Task.FromResult(ResultatConnexion.Echouee("La connexion au serveur n'est pas encore disponible."));
}

/// <summary>
/// Pour développer les écrans en attendant le lot 1 : seul l'identifiant « dev » est accepté (mot de passe
/// libre) et il reçoit toutes les permissions. N'est enregistrée qu'en mode DEBUG (voir MauiProgram.cs) :
/// elle n'existe pas dans une version publiée.
/// </summary>
public sealed class AuthentificationDeveloppement : IAuthentification
{
    public Task<ResultatConnexion> ConnecterAsync(string identifiant, string motDePasse, CancellationToken ct = default) =>
        Task.FromResult(identifiant == "dev"
            ? ResultatConnexion.Reussie(new UtilisateurConnecte(Guid.Empty, "Développeur",
                CatalogueDroits.Permissions.Select(p => p.Code).ToHashSet()))
            : ResultatConnexion.Echouee("Identifiant ou mot de passe incorrect."));
}
