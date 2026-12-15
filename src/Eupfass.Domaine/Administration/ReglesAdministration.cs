namespace Eupfass.Domaine.Administration;

/// <summary>
/// Les règles du module Administration. Comme toutes les règles : elles renvoient null si c'est permis,
/// sinon la raison du refus. Utilisées par le serveur ET par les écrans (pour prévenir avant d'envoyer).
/// </summary>
public static class ReglesAdministration
{
    /// <summary>Le nom du rôle qui a toujours toutes les permissions (voir ConstantesConnexion).</summary>
    public const string RoleAdministrateur = "Administrateur";

    public static string? RaisonRefusRole(string nom, IEnumerable<string> permissions)
    {
        if (string.IsNullOrWhiteSpace(nom)) return "Donnez un nom au rôle.";
        if (nom.Trim().Length > 100) return "Le nom du rôle ne doit pas dépasser 100 caractères.";

        var connues = CatalogueDroits.Permissions.Select(p => p.Code).ToHashSet();
        var inconnue = permissions.FirstOrDefault(p => !connues.Contains(p));
        return inconnue is null ? null : $"Permission inconnue : {inconnue}.";
    }

    /// <summary>Le rôle Administrateur est géré par le serveur : on ne le modifie pas à la main.</summary>
    public static string? RaisonRefusModificationRole(string nomActuel) =>
        nomActuel == RoleAdministrateur
            ? "Le rôle Administrateur a toujours toutes les permissions : il ne se modifie pas."
            : null;

    public static string? RaisonRefusCompte(string identifiant, string nomComplet)
    {
        if (string.IsNullOrWhiteSpace(identifiant)) return "Saisissez un identifiant.";
        if (identifiant.Any(char.IsWhiteSpace)) return "L'identifiant ne doit pas contenir d'espace.";
        if (string.IsNullOrWhiteSpace(nomComplet)) return "Saisissez le nom complet.";
        return null;
    }

    /// <summary>
    /// Un administrateur ne peut pas se désactiver lui-même ni se retirer le rôle Administrateur :
    /// sinon il risque de ne plus pouvoir rien gérer.
    /// </summary>
    public static string? RaisonRefusModificationDeSoiMeme(Guid idCompte, Guid idConnecte, bool estActif, IEnumerable<string> roles, bool etaitAdministrateur)
    {
        if (idCompte != idConnecte) return null;
        if (!estActif) return "Vous ne pouvez pas désactiver votre propre compte.";
        if (etaitAdministrateur && !roles.Contains(RoleAdministrateur))
            return "Vous ne pouvez pas vous retirer vous-même le rôle Administrateur.";
        return null;
    }
}
