namespace Eupfass.Domaine.Connexion;

// Les messages échangés au moment de la connexion. Comme pour la synchro, ce sont des « records »
// partagés : le poste les envoie en JSON, le serveur les relit avec la même classe.

/// <param name="IdPoste">Identifiant unique du poste, créé une fois pour toutes à l'installation.
/// Le serveur s'en sert pour savoir si ce poste est autorisé.</param>
public sealed record DemandeConnexion(string Identifiant, string MotDePasse, Guid IdPoste, string NomPoste);

public sealed record DemandeRenouvellement(string JetonRenouvellement, Guid IdPoste);

/// <summary>
/// Ce que le serveur renvoie quand la connexion réussit.
/// </summary>
/// <param name="Jeton">Le « badge » JWT, valable peu de temps, à joindre à chaque appel de l'API.</param>
/// <param name="JetonExpireLe">Date (UTC) après laquelle il faut demander un nouveau badge.</param>
/// <param name="DoitChangerMotDePasse">Vrai si le mot de passe est provisoire (donné par un administrateur) :
/// l'utilisateur doit en choisir un nouveau avant de travailler.</param>
/// <param name="JetonRenouvellement">Sert à obtenir un nouveau badge sans retaper le mot de passe.
/// Il ne sert qu'une fois : chaque renouvellement en donne un nouveau.</param>
public sealed record ReponseConnexion(
    string Jeton,
    DateTime JetonExpireLe,
    string JetonRenouvellement,
    Guid IdUtilisateur,
    string NomComplet,
    List<string> Permissions,
    bool DoitChangerMotDePasse = false);

/// <summary>L'utilisateur connecté change son propre mot de passe (obligatoire après un mot de passe provisoire).</summary>
public sealed record DemandeChangementMotDePasse(string Ancien, string Nouveau);

/// <summary>Noms partagés entre le serveur (qui écrit le jeton) et le poste.</summary>
public static class ConstantesConnexion
{
    /// <summary>Type de « claim » (information du jeton) qui porte une permission, ex. « ACHAT.Acceder ».</summary>
    public const string TypePermission = "permission";

    /// <summary>Type de claim qui porte l'identifiant du poste.</summary>
    public const string TypePoste = "poste";

    /// <summary>
    /// Claim présente dans le badge tant que le mot de passe est provisoire : ce badge ne sert alors
    /// qu'à changer le mot de passe (synchro et administration refusées).
    /// </summary>
    public const string TypeMotDePasseProvisoire = "mdp_provisoire";

    /// <summary>Nom du rôle créé au premier démarrage, qui a toutes les permissions.</summary>
    public const string RoleAdministrateur = Administration.ReglesAdministration.RoleAdministrateur;
}

/// <summary>Message d'erreur renvoyé par l'API, prêt à être affiché tel quel à l'utilisateur.</summary>
public sealed record ErreurApi(string Message);
