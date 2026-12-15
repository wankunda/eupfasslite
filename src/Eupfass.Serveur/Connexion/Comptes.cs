using Microsoft.AspNetCore.Identity;

namespace Eupfass.Serveur.Connexion;

// ASP.NET Core Identity fournit déjà les tables des comptes (AspNetUsers, AspNetRoles, ...),
// le hachage des mots de passe et le blocage après plusieurs erreurs.
// On hérite simplement de ses classes pour ajouter nos colonnes.
// <Guid> : les identifiants sont des Guid, comme partout dans Lite (et dans la Suite, ce qui facilitera la reprise).

/// <summary>
/// Un compte de connexion. Il n'est lié ni à un agent ni à une succursale (décisions du plan de migration) :
/// il porte seulement ses rôles.
/// </summary>
public class Utilisateur : IdentityUser<Guid>
{
    public string NomComplet { get; set; } = string.Empty;

    /// <summary>Un compte désactivé ne peut plus se connecter (on ne supprime jamais un compte).</summary>
    public bool EstActif { get; set; } = true;

    /// <summary>
    /// Vrai quand un administrateur a donné le mot de passe (création du compte ou oubli) :
    /// l'utilisateur doit en choisir un nouveau à sa prochaine connexion.
    /// </summary>
    public bool DoitChangerMotDePasse { get; set; }
}

/// <summary>
/// Un rôle = un nom + une liste de permissions. Les permissions sont rangées dans la table
/// AspNetRoleClaims fournie par Identity (une ligne par permission) : pas de table à inventer.
/// </summary>
public class RoleUtilisateur : IdentityRole<Guid>
{
    public string? Description { get; set; }
}

/// <summary>
/// Un poste de travail (un ordinateur avec l'application Windows). Un poste inconnu qui se connecte
/// est enregistré « en attente » : un administrateur doit l'autoriser avant qu'il puisse travailler.
/// </summary>
public class PosteTravail
{
    public Guid Id { get; set; }
    public string Nom { get; set; } = string.Empty;
    public bool EstAutorise { get; set; }
    public DateTime DeclareLe { get; set; } = DateTime.UtcNow;
    public DateTime? DerniereConnexion { get; set; }
}

/// <summary>
/// Un jeton de renouvellement donné à un poste. On ne garde que son empreinte (hash) :
/// même quelqu'un qui lirait la base ne pourrait pas s'en servir.
/// </summary>
public class JetonRenouvellement
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid IdUtilisateur { get; set; }
    public Guid IdPoste { get; set; }
    public string Empreinte { get; set; } = string.Empty;
    public DateTime CreeLe { get; set; } = DateTime.UtcNow;
    public DateTime ExpireLe { get; set; }

    /// <summary>Rempli quand le jeton a servi (ou a été annulé) : il ne marche plus.</summary>
    public DateTime? UtiliseLe { get; set; }
}
