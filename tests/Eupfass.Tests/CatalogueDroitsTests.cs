using Eupfass.Domaine.Administration;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

public class CatalogueDroitsTests
{
    [Fact]
    public void Chaque_permission_appartient_a_un_des_3_modules()
    {
        var codesModules = CatalogueDroits.Modules.Select(m => m.Code).ToHashSet();
        Assert.All(CatalogueDroits.Permissions, p => Assert.Contains(p.Code.Split('.')[0], codesModules));
    }

    [Fact]
    public void Aucune_permission_n_est_en_double()
    {
        var codes = CatalogueDroits.Permissions.Select(p => p.Code).ToList();
        Assert.Equal(codes.Count, codes.Distinct().Count());
    }

    [Fact]
    public void Chaque_module_a_sa_permission_Acceder()
    {
        Assert.All(CatalogueDroits.Modules, m =>
            Assert.Contains(CatalogueDroits.Permissions, p => p.Code == m.Code + ".Acceder"));
    }
}

/// <summary>Le passage aux codes de permission de la Suite (16/12/2026).</summary>
public class CodesSuiteTests
{
    [Fact]
    public void Un_module_Lite_s_ouvre_avec_l_acces_d_un_des_modules_de_la_Suite_qu_il_regroupe()
    {
        Assert.True(CatalogueDroits.PeutOuvrir(Eupfass.Domaine.Commun.Modules.AchatPrestations, p => p == CatalogueDroits.Missions.Acceder));
        Assert.True(CatalogueDroits.PeutOuvrir(Eupfass.Domaine.Commun.Modules.Presence, p => p == CatalogueDroits.Personnel.Acceder));
        Assert.False(CatalogueDroits.PeutOuvrir(Eupfass.Domaine.Commun.Modules.Administration, p => p == CatalogueDroits.Presence.Acceder));
        // Une action sans l'accès au module ne suffit pas, comme dans la Suite
        Assert.False(CatalogueDroits.PeutOuvrir(Eupfass.Domaine.Commun.Modules.AchatPrestations, p => p == CatalogueDroits.Verification.ValiderDossier));
    }

    [Fact]
    public void Chaque_ancien_code_est_remplace_par_des_codes_connus_du_catalogue()
    {
        var connus = CatalogueDroits.Permissions.Select(p => p.Code).ToHashSet();
        Assert.All(CatalogueDroits.AnciensCodes, paire =>
        {
            Assert.DoesNotContain(paire.Key, connus);
            Assert.NotEmpty(paire.Value);
            Assert.All(paire.Value, code => Assert.Contains(code, connus));
        });
    }

    [Fact]
    public async Task Au_demarrage_le_serveur_convertit_les_anciens_codes_des_roles()
    {
        using var serveur = Outils.CreerServeur();
        using (var scope = serveur.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.RoleManager<Eupfass.Serveur.Connexion.RoleUtilisateur>>();
            var role = new Eupfass.Serveur.Connexion.RoleUtilisateur { Name = "Accueil" };
            await roles.CreateAsync(role);
            await roles.AddClaimAsync(role, new System.Security.Claims.Claim(Eupfass.Domaine.Connexion.ConstantesConnexion.TypePermission, "PRES.Pointer"));
        }

        await Outils.InitialiserAsync(serveur);

        var roles2 = serveur.CreateScope().ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.RoleManager<Eupfass.Serveur.Connexion.RoleUtilisateur>>();
        var codes = (await roles2.GetClaimsAsync((await roles2.FindByNameAsync("Accueil"))!)).Select(c => c.Value).ToList();
        Assert.DoesNotContain("PRES.Pointer", codes);
        Assert.Contains(CatalogueDroits.Presence.PointerArrivee, codes);
        Assert.Contains(CatalogueDroits.Presence.PointerDepart, codes);
    }
}
