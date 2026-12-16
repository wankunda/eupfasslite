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
        await RemplacerAnciensCodesAsync();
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
    /// Depuis le 16/12/2026, Lite utilise les codes de permission de la Suite. Un rôle créé avant garde ses droits :
    /// chaque ancien code (ex. « PRES.Pointer ») est remplacé par ses codes de la Suite (« PRES.PointerArrivee »,
    /// « PRES.PointerDepart »...), comme le fait la Suite quand elle déplace une permission. Rien à faire la fois suivante.
    /// </summary>
    private async Task RemplacerAnciensCodesAsync()
    {
        foreach (var role in roles.Roles.ToList())
        {
            var actuels = (await roles.GetClaimsAsync(role)).Where(c => c.Type == ConstantesConnexion.TypePermission).ToList();
            var anciens = actuels.Where(c => CatalogueDroits.AnciensCodes.ContainsKey(c.Value)).ToList();
            if (anciens.Count == 0) continue;

            var dejaLa = actuels.Select(c => c.Value).ToHashSet();
            foreach (var ancien in anciens)
            {
                await roles.RemoveClaimAsync(role, ancien);
                foreach (var nouveau in CatalogueDroits.AnciensCodes[ancien.Value].Where(dejaLa.Add))
                    await roles.AddClaimAsync(role, new Claim(ConstantesConnexion.TypePermission, nouveau));
            }
        }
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
