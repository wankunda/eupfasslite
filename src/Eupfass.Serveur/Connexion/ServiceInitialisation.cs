using System.Security.Claims;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Connexion;
using Microsoft.AspNetCore.Identity;

namespace Eupfass.Serveur.Connexion;

/// <summary>
/// Ce qui doit exister pour que quelqu'un puisse se connecter la toute première fois :
/// le rôle Administrateur (avec toutes les permissions) et un premier compte.
/// Appelé à chaque démarrage du serveur ; ne fait rien si c'est déjà en place.
/// </summary>
public sealed class ServiceInitialisation(UserManager<Utilisateur> comptes, RoleManager<RoleUtilisateur> roles)
{
    public async Task InitialiserAsync(string? identifiantAdmin, string? motDePasseAdmin)
    {
        var role = await AssurerRoleAdministrateurAsync();

        // Le premier compte n'est créé que si la base n'a encore AUCUN compte
        if (comptes.Users.Any() || string.IsNullOrWhiteSpace(identifiantAdmin) || string.IsNullOrWhiteSpace(motDePasseAdmin))
            return;

        var admin = new Utilisateur { UserName = identifiantAdmin, NomComplet = "Administrateur" };
        var resultat = await comptes.CreateAsync(admin, motDePasseAdmin);
        if (!resultat.Succeeded)
            throw new InvalidOperationException("Premier administrateur refusé : "
                + string.Join(" ", resultat.Errors.Select(e => e.Description)));
        await comptes.AddToRoleAsync(admin, role.Name!);
    }

    /// <summary>
    /// Crée le rôle s'il manque, puis lui ajoute les permissions apparues dans CatalogueDroits
    /// depuis le dernier démarrage (quand on ajoute une action, l'administrateur la reçoit tout seul).
    /// </summary>
    private async Task<RoleUtilisateur> AssurerRoleAdministrateurAsync()
    {
        var role = await roles.FindByNameAsync(ConstantesConnexion.RoleAdministrateur);
        if (role is null)
        {
            role = new RoleUtilisateur { Name = ConstantesConnexion.RoleAdministrateur, Description = "Toutes les permissions" };
            await roles.CreateAsync(role);
        }

        var dejaLa = (await roles.GetClaimsAsync(role))
            .Where(c => c.Type == ConstantesConnexion.TypePermission)
            .Select(c => c.Value)
            .ToHashSet();
        foreach (var permission in CatalogueDroits.Permissions.Where(p => !dejaLa.Contains(p.Code)))
            await roles.AddClaimAsync(role, new Claim(ConstantesConnexion.TypePermission, permission.Code));

        return role;
    }
}
