using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Connexion;
using Eupfass.Serveur;
using Eupfass.Serveur.Connexion;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Modules.Administration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

/// <summary>Le module Administration côté serveur : comptes, rôles, postes.</summary>
public class AdministrationTests
{
    [Fact]
    public void Les_regles_refusent_un_role_sans_nom_ou_avec_une_permission_inconnue()
    {
        Assert.NotNull(ReglesAdministration.RaisonRefusRole("", []));
        Assert.NotNull(ReglesAdministration.RaisonRefusRole("Vérificateur", ["ACHAT.Inventee"]));
        Assert.Null(ReglesAdministration.RaisonRefusRole("Vérificateur", [CatalogueDroits.Verification.ValiderDossier]));
        Assert.NotNull(ReglesAdministration.RaisonRefusCompte("jean dupont", "Jean")); // espace interdit
    }

    [Fact]
    public async Task Un_compte_cree_avec_un_role_recoit_les_permissions_de_ce_role()
    {
        using var serveur = Outils.CreerServeur();
        await Outils.InitialiserAsync(serveur);
        var admin = serveur.GetRequiredService<ServiceAdministration>();

        Assert.Null(await admin.CreerRoleAsync(new DemandeRole("Vérificateur", null,
            [CatalogueDroits.Verification.Acceder, CatalogueDroits.Verification.ValiderDossier])));
        Assert.Null(await admin.CreerCompteAsync(new DemandeCreationCompte("jean", "Jean K.", "MotDePasse1", ["Vérificateur"])));

        var connexion = await serveur.GetRequiredService<ServiceConnexion>()
            .ConnecterAsync(new DemandeConnexion("jean", "MotDePasse1", Guid.NewGuid(), "PC"));
        Assert.Equal([CatalogueDroits.Verification.Acceder, CatalogueDroits.Verification.ValiderDossier], connexion.Reponse!.Permissions);

        // Doublon refusé, en français
        Assert.Equal("Cet identifiant est déjà pris.",
            await admin.CreerCompteAsync(new DemandeCreationCompte("jean", "Autre", "MotDePasse1", [])));
    }

    [Fact]
    public async Task Un_administrateur_ne_peut_pas_se_desactiver_lui_meme()
    {
        using var serveur = Outils.CreerServeur();
        await Outils.InitialiserAsync(serveur);
        var admin = serveur.GetRequiredService<ServiceAdministration>();
        var moi = (await admin.ListerComptesAsync()).Single();

        var refus = await admin.ModifierCompteAsync(moi.Id, new DemandeModificationCompte("Admin", false, moi.Roles), idConnecte: moi.Id);

        Assert.Equal("Vous ne pouvez pas désactiver votre propre compte.", refus);
    }

    [Fact]
    public async Task Desactiver_un_compte_annule_ses_jetons_de_renouvellement()
    {
        using var serveur = Outils.CreerServeur();
        await Outils.InitialiserAsync(serveur);
        var admin = serveur.GetRequiredService<ServiceAdministration>();
        await admin.CreerCompteAsync(new DemandeCreationCompte("jean", "Jean", "MotDePasse1", []));
        var poste = Guid.NewGuid();
        var connexion = serveur.GetRequiredService<ServiceConnexion>();
        var jetons = (await connexion.ConnecterAsync(new DemandeConnexion("jean", "MotDePasse1", poste, "PC"))).Reponse!;
        var jean = (await admin.ListerComptesAsync()).Single(c => c.Identifiant == "jean");

        await admin.ModifierCompteAsync(jean.Id, new DemandeModificationCompte("Jean", false, []), idConnecte: Guid.NewGuid());

        Assert.Equal(MotifRefus.JetonInvalide,
            (await connexion.RenouvelerAsync(new DemandeRenouvellement(jetons.JetonRenouvellement, poste))).Motif);
        Assert.Null((await connexion.ConnecterAsync(new DemandeConnexion("jean", "MotDePasse1", poste, "PC"))).Reponse);
    }

    [Fact]
    public async Task Le_role_Administrateur_ne_se_modifie_pas_et_un_role_utilise_ne_se_supprime_pas()
    {
        using var serveur = Outils.CreerServeur();
        await Outils.InitialiserAsync(serveur);
        var admin = serveur.GetRequiredService<ServiceAdministration>();
        var roleAdmin = (await admin.ListerRolesAsync()).Single();

        Assert.NotNull(await admin.ModifierRoleAsync(roleAdmin.Id, new DemandeRole("Autre", null, [])));
        Assert.NotNull(await admin.SupprimerRoleAsync(roleAdmin.Id));

        await admin.CreerRoleAsync(new DemandeRole("Pointeur", null, [CatalogueDroits.Presence.PointerArrivee, CatalogueDroits.Presence.PointerDepart]));
        await admin.CreerCompteAsync(new DemandeCreationCompte("marie", "Marie", "MotDePasse1", ["Pointeur"]));
        var pointeur = (await admin.ListerRolesAsync()).Single(r => r.Nom == "Pointeur");
        Assert.Equal(1, pointeur.NombreComptes);
        Assert.NotNull(await admin.SupprimerRoleAsync(pointeur.Id));

        // Modifier les permissions : on retire Pointer, on ajoute Acceder
        Assert.Null(await admin.ModifierRoleAsync(pointeur.Id, new DemandeRole("Pointeur", "Agents de pointage", [CatalogueDroits.Presence.Acceder])));
        Assert.Equal([CatalogueDroits.Presence.Acceder], (await admin.ListerRolesAsync()).Single(r => r.Nom == "Pointeur").Permissions);
    }

    [Fact]
    public async Task Bloquer_un_poste_l_empeche_de_renouveler_son_badge()
    {
        using var serveur = Outils.CreerServeur();
        await Outils.InitialiserAsync(serveur);
        var connexion = serveur.GetRequiredService<ServiceConnexion>();
        var idPoste = Guid.NewGuid();
        var jetons = (await connexion.ConnecterAsync(new DemandeConnexion("admin", "MotDePasse1", idPoste, "PC-1"))).Reponse!;
        var admin = serveur.GetRequiredService<ServiceAdministration>();

        Assert.Single(await admin.ListerPostesAsync());
        Assert.Null(await admin.AutoriserPosteAsync(idPoste, false));

        Assert.Null((await connexion.RenouvelerAsync(new DemandeRenouvellement(jetons.JetonRenouvellement, idPoste))).Reponse);
    }

    [Fact]
    public async Task L_api_d_administration_exige_la_bonne_permission()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        var nomBase = Guid.NewGuid().ToString();
        builder.Services.AddDbContext<EupfassDbContext>(o => o.UseInMemoryDatabase(nomBase));
        builder.Services.Configure<OptionsJetons>(o => { o.CleSignature = Outils.CleDeTest; o.AutoriserNouveauxPostes = true; });
        builder.Services.AddEupfassServeurSansBase();
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapEupfassApi();
        using (var scope = app.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ServiceInitialisation>().InitialiserAsync("admin", "MotDePasse1");
            var admin = scope.ServiceProvider.GetRequiredService<ServiceAdministration>();
            await admin.CreerRoleAsync(new DemandeRole("Pointeur", null, [CatalogueDroits.Presence.PointerArrivee, CatalogueDroits.Presence.PointerDepart]));
            await admin.CreerCompteAsync(new DemandeCreationCompte("marie", "Marie", "MotDePasse1", ["Pointeur"]));
        }
        await app.StartAsync();
        var http = app.GetTestClient();

        async Task<HttpStatusCode> ListerComptesEnTantQue(string identifiant)
        {
            var connexion = await http.PostAsJsonAsync("/api/connexion", new DemandeConnexion(identifiant, "MotDePasse1", Guid.NewGuid(), "PC"));
            var badge = (await connexion.Content.ReadFromJsonAsync<ReponseConnexion>())!.Jeton;
            using var requete = new HttpRequestMessage(HttpMethod.Get, "/api/admin/comptes");
            requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", badge);
            return (await http.SendAsync(requete)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.OK, await ListerComptesEnTantQue("admin"));
        Assert.Equal(HttpStatusCode.Forbidden, await ListerComptesEnTantQue("marie"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/admin/comptes")).StatusCode);
    }
}
