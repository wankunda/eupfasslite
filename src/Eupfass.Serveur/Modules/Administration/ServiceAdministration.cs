using System.Security.Claims;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Connexion;
using Eupfass.Serveur.Connexion;
using Eupfass.Serveur.Donnees;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Modules.Administration;

/// <summary>
/// Les actions du module Administration côté serveur : comptes, rôles et postes.
/// Chaque méthode qui modifie renvoie null si c'est fait, sinon la raison du refus (comme les règles).
/// UserManager et RoleManager (fournis par Identity) font le travail délicat (hachage, unicité des noms).
/// </summary>
public sealed class ServiceAdministration(
    EupfassDbContext db,
    UserManager<Utilisateur> comptes,
    RoleManager<RoleUtilisateur> roles,
    TimeProvider horloge)
{
    // ---------------- Comptes ----------------

    public async Task<List<CompteResume>> ListerComptesAsync(CancellationToken ct = default)
    {
        var maintenant = horloge.GetUtcNow();
        // Les rôles de chaque compte, en une seule requête (au lieu d'une par compte)
        var rolesParCompte = (await (from lien in db.UserRoles
                                     join role in db.Roles on lien.RoleId equals role.Id
                                     select new { lien.UserId, role.Name }).ToListAsync(ct))
            .ToLookup(x => x.UserId, x => x.Name!);

        return (await db.Users.OrderBy(u => u.NomComplet).ToListAsync(ct))
            .Select(u => new CompteResume(u.Id, u.UserName!, u.NomComplet, u.EstActif,
                EstBloque: u.LockoutEnd > maintenant,
                rolesParCompte[u.Id].OrderBy(r => r).ToList()))
            .ToList();
    }

    public async Task<string?> CreerCompteAsync(DemandeCreationCompte demande, CancellationToken ct = default)
    {
        var refus = ReglesAdministration.RaisonRefusCompte(demande.Identifiant, demande.NomComplet)
                    ?? await RaisonRefusRolesAsync(demande.Roles);
        if (refus is not null) return refus;

        var compte = new Utilisateur { UserName = demande.Identifiant.Trim(), NomComplet = demande.NomComplet.Trim() };
        var resultat = await comptes.CreateAsync(compte, demande.MotDePasseProvisoire);
        if (!resultat.Succeeded) return Traduire(resultat);

        resultat = await comptes.AddToRolesAsync(compte, demande.Roles);
        return resultat.Succeeded ? null : Traduire(resultat);
    }

    /// <param name="idConnecte">L'administrateur qui fait la modification (lu dans son badge).</param>
    public async Task<string?> ModifierCompteAsync(Guid id, DemandeModificationCompte demande, Guid idConnecte, CancellationToken ct = default)
    {
        var compte = await comptes.FindByIdAsync(id.ToString());
        if (compte is null) return "Compte introuvable.";

        var rolesActuels = await comptes.GetRolesAsync(compte);
        var refus = ReglesAdministration.RaisonRefusCompte(compte.UserName!, demande.NomComplet)
                    ?? ReglesAdministration.RaisonRefusModificationDeSoiMeme(id, idConnecte, demande.EstActif, demande.Roles,
                        rolesActuels.Contains(ReglesAdministration.RoleAdministrateur))
                    ?? await RaisonRefusRolesAsync(demande.Roles);
        if (refus is not null) return refus;

        compte.NomComplet = demande.NomComplet.Trim();
        var desactive = compte.EstActif && !demande.EstActif;
        compte.EstActif = demande.EstActif;
        var resultat = await comptes.UpdateAsync(compte);
        if (!resultat.Succeeded) return Traduire(resultat);

        await comptes.RemoveFromRolesAsync(compte, rolesActuels.Except(demande.Roles));
        await comptes.AddToRolesAsync(compte, demande.Roles.Except(rolesActuels));

        // Compte désactivé : ses postes ne pourront plus renouveler leur badge
        if (desactive) await AnnulerJetonsAsync(j => j.IdUtilisateur == id, ct);
        return null;
    }

    /// <summary>Donne un nouveau mot de passe (oubli) et débloque le compte.</summary>
    public async Task<string?> ChangerMotDePasseAsync(Guid id, string nouveau, CancellationToken ct = default)
    {
        var compte = await comptes.FindByIdAsync(id.ToString());
        if (compte is null) return "Compte introuvable.";

        // RemovePassword + AddPassword : Identity vérifie la force du nouveau mot de passe
        await comptes.RemovePasswordAsync(compte);
        var resultat = await comptes.AddPasswordAsync(compte, nouveau);
        if (!resultat.Succeeded) return Traduire(resultat);

        await comptes.SetLockoutEndDateAsync(compte, null);
        await comptes.ResetAccessFailedCountAsync(compte);
        await AnnulerJetonsAsync(j => j.IdUtilisateur == id, ct); // les anciens postes devront se reconnecter
        return null;
    }

    // ---------------- Rôles ----------------

    public async Task<List<RoleResume>> ListerRolesAsync(CancellationToken ct = default)
    {
        var permissions = (await db.RoleClaims.Where(c => c.ClaimType == ConstantesConnexion.TypePermission).ToListAsync(ct))
            .ToLookup(c => c.RoleId, c => c.ClaimValue!);
        var nombres = (await db.UserRoles.GroupBy(l => l.RoleId).Select(g => new { g.Key, Nombre = g.Count() }).ToListAsync(ct))
            .ToDictionary(x => x.Key, x => x.Nombre);

        return (await db.Roles.OrderBy(r => r.Name).ToListAsync(ct))
            .Select(r => new RoleResume(r.Id, r.Name!, r.Description, permissions[r.Id].OrderBy(p => p).ToList(),
                nombres.GetValueOrDefault(r.Id)))
            .ToList();
    }

    public async Task<string?> CreerRoleAsync(DemandeRole demande)
    {
        var refus = ReglesAdministration.RaisonRefusRole(demande.Nom, demande.Permissions);
        if (refus is not null) return refus;

        var role = new RoleUtilisateur { Name = demande.Nom.Trim(), Description = demande.Description };
        var resultat = await roles.CreateAsync(role);
        if (!resultat.Succeeded) return Traduire(resultat);

        foreach (var permission in demande.Permissions.Distinct())
            await roles.AddClaimAsync(role, new Claim(ConstantesConnexion.TypePermission, permission));
        return null;
    }

    public async Task<string?> ModifierRoleAsync(Guid id, DemandeRole demande)
    {
        var role = await roles.FindByIdAsync(id.ToString());
        if (role is null) return "Rôle introuvable.";

        var refus = ReglesAdministration.RaisonRefusModificationRole(role.Name!)
                    ?? ReglesAdministration.RaisonRefusRole(demande.Nom, demande.Permissions);
        if (refus is not null) return refus;

        role.Name = demande.Nom.Trim();
        role.Description = demande.Description;
        var resultat = await roles.UpdateAsync(role);
        if (!resultat.Succeeded) return Traduire(resultat);

        // On compare l'ancienne et la nouvelle liste : on retire ce qui manque, on ajoute ce qui est nouveau
        var actuelles = (await roles.GetClaimsAsync(role)).Where(c => c.Type == ConstantesConnexion.TypePermission).ToList();
        foreach (var claim in actuelles.Where(c => !demande.Permissions.Contains(c.Value)))
            await roles.RemoveClaimAsync(role, claim);
        foreach (var permission in demande.Permissions.Distinct().Except(actuelles.Select(c => c.Value)))
            await roles.AddClaimAsync(role, new Claim(ConstantesConnexion.TypePermission, permission));

        // Les nouveaux droits arrivent sur les postes au prochain renouvellement du badge (15 min au plus)
        return null;
    }

    public async Task<string?> SupprimerRoleAsync(Guid id)
    {
        var role = await roles.FindByIdAsync(id.ToString());
        if (role is null) return "Rôle introuvable.";

        var refus = ReglesAdministration.RaisonRefusModificationRole(role.Name!);
        if (refus is not null) return refus;
        if (await db.UserRoles.AnyAsync(l => l.RoleId == id))
            return "Ce rôle est encore donné à des comptes : retirez-le d'abord de ces comptes.";

        var resultat = await roles.DeleteAsync(role);
        return resultat.Succeeded ? null : Traduire(resultat);
    }

    // ---------------- Postes ----------------

    public Task<List<PosteResume>> ListerPostesAsync(CancellationToken ct = default) =>
        db.Postes
            .OrderBy(p => p.EstAutorise).ThenBy(p => p.Nom) // les postes en attente en premier
            .Select(p => new PosteResume(p.Id, p.Nom, p.EstAutorise, p.DeclareLe, p.DerniereConnexion))
            .ToListAsync(ct);

    public async Task<string?> AutoriserPosteAsync(Guid id, bool estAutorise, CancellationToken ct = default)
    {
        var poste = await db.Postes.FindAsync([id], ct);
        if (poste is null) return "Poste introuvable.";

        poste.EstAutorise = estAutorise;
        await db.SaveChangesAsync(ct);

        // Poste bloqué : il ne peut plus renouveler son badge (il perd l'accès en 15 minutes au plus)
        if (!estAutorise) await AnnulerJetonsAsync(j => j.IdPoste == id, ct);
        return null;
    }

    // ---------------- Outils ----------------

    private async Task<string?> RaisonRefusRolesAsync(IEnumerable<string> nomsRoles)
    {
        foreach (var nom in nomsRoles)
            if (!await roles.RoleExistsAsync(nom))
                return $"Rôle inconnu : {nom}.";
        return null;
    }

    private async Task AnnulerJetonsAsync(System.Linq.Expressions.Expression<Func<JetonRenouvellement, bool>> filtre, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        await db.JetonsRenouvellement.Where(filtre).Where(j => j.UtiliseLe == null)
            .ForEachAsync(j => j.UtiliseLe = maintenant, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Les messages d'Identity sont en anglais : on traduit les plus courants.</summary>
    private static string Traduire(IdentityResult resultat) => string.Join(" ", resultat.Errors.Select(e => e.Code switch
    {
        "DuplicateUserName" => "Cet identifiant est déjà pris.",
        "DuplicateRoleName" => "Un rôle porte déjà ce nom.",
        "PasswordTooShort" => "Le mot de passe doit faire au moins 8 caractères.",
        "PasswordRequiresDigit" => "Le mot de passe doit contenir au moins un chiffre.",
        "PasswordRequiresLower" => "Le mot de passe doit contenir au moins une minuscule.",
        "PasswordRequiresUpper" => "Le mot de passe doit contenir au moins une majuscule.",
        "InvalidUserName" => "L'identifiant contient des caractères non permis (lettres, chiffres, - . _ @ seulement).",
        _ => e.Description,
    }));
}
