using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Connexion;
using Eupfass.Serveur;
using Eupfass.Serveur.Connexion;
using Eupfass.Serveur.Donnees;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Eupfass.Tests;

/// <summary>La connexion côté serveur : mot de passe, poste autorisé, jetons, API protégée.</summary>
public class ConnexionServeurTests
{
    private static DemandeConnexion Demande(string motDePasse = "MotDePasse1", Guid? poste = null) =>
        new("admin", motDePasse, poste ?? Guid.NewGuid(), "PC-TEST");

    [Fact]
    public async Task Le_premier_administrateur_recoit_un_badge_avec_toutes_les_permissions()
    {
        using var serveur = Outils.CreerServeur();
        await Outils.InitialiserAsync(serveur);

        var resultat = await serveur.GetRequiredService<ServiceConnexion>().ConnecterAsync(Demande());

        Assert.NotNull(resultat.Reponse);
        Assert.Equal(CatalogueDroits.Permissions.Count, resultat.Reponse.Permissions.Count);

        // Le badge est bien signé par le serveur et contient les permissions
        var verification = await new JsonWebTokenHandler().ValidateTokenAsync(resultat.Reponse.Jeton, new TokenValidationParameters
        {
            ValidIssuer = "eupfass-lite",
            ValidAudience = "eupfass-lite-postes",
            IssuerSigningKey = ServiceJetons.CreerCle(new OptionsJetons { CleSignature = Outils.CleDeTest }),
        });
        Assert.True(verification.IsValid);
        Assert.Contains(verification.ClaimsIdentity.FindAll(ConstantesConnexion.TypePermission),
            c => c.Value == CatalogueDroits.Verification.ValiderDossier);
    }

    [Fact]
    public async Task Un_mauvais_mot_de_passe_est_refuse_puis_le_compte_est_bloque_apres_5_essais()
    {
        using var serveur = Outils.CreerServeur();
        await Outils.InitialiserAsync(serveur);
        var service = serveur.GetRequiredService<ServiceConnexion>();

        for (var i = 0; i < 5; i++)
            Assert.Equal(MotifRefus.Identifiants, (await service.ConnecterAsync(Demande("faux"))).Motif);

        // Même le bon mot de passe est refusé pendant le blocage
        var bloque = await service.ConnecterAsync(Demande());
        Assert.Null(bloque.Reponse);
        Assert.Contains("bloqué", bloque.Message);
    }

    [Fact]
    public async Task Un_nouveau_poste_attend_d_etre_autorise_par_un_administrateur()
    {
        using var serveur = Outils.CreerServeur(autoriserNouveauxPostes: false);
        await Outils.InitialiserAsync(serveur);
        var service = serveur.GetRequiredService<ServiceConnexion>();
        var idPoste = Guid.NewGuid();

        var refus = await service.ConnecterAsync(Demande(poste: idPoste));
        Assert.Equal(MotifRefus.PosteNonAutorise, refus.Motif);

        // L'administrateur voit le poste en attente et l'autorise
        var db = serveur.GetRequiredService<EupfassDbContext>();
        var poste = await db.Postes.SingleAsync();
        Assert.False(poste.EstAutorise);
        poste.EstAutorise = true;
        await db.SaveChangesAsync();

        Assert.NotNull((await service.ConnecterAsync(Demande(poste: idPoste))).Reponse);
    }

    [Fact]
    public async Task Un_jeton_de_renouvellement_ne_sert_qu_une_fois()
    {
        using var serveur = Outils.CreerServeur();
        await Outils.InitialiserAsync(serveur);
        var service = serveur.GetRequiredService<ServiceConnexion>();
        var idPoste = Guid.NewGuid();
        var premier = (await service.ConnecterAsync(Demande(poste: idPoste))).Reponse!;

        var second = await service.RenouvelerAsync(new DemandeRenouvellement(premier.JetonRenouvellement, idPoste));
        Assert.NotNull(second.Reponse);
        Assert.NotEqual(premier.JetonRenouvellement, second.Reponse.JetonRenouvellement);

        // Le vieux jeton revient (copié ?) : refusé, et par prudence le nouveau est annulé aussi
        Assert.Equal(MotifRefus.JetonInvalide,
            (await service.RenouvelerAsync(new DemandeRenouvellement(premier.JetonRenouvellement, idPoste))).Motif);
        Assert.Equal(MotifRefus.JetonInvalide,
            (await service.RenouvelerAsync(new DemandeRenouvellement(second.Reponse.JetonRenouvellement, idPoste))).Motif);
    }

    [Fact]
    public async Task Un_jeton_de_renouvellement_ne_marche_pas_sur_un_autre_poste()
    {
        using var serveur = Outils.CreerServeur();
        await Outils.InitialiserAsync(serveur);
        var service = serveur.GetRequiredService<ServiceConnexion>();
        var reponse = (await service.ConnecterAsync(Demande())).Reponse!;

        var autrePoste = await service.RenouvelerAsync(new DemandeRenouvellement(reponse.JetonRenouvellement, Guid.NewGuid()));

        Assert.Equal(MotifRefus.JetonInvalide, autrePoste.Motif);
    }

    [Fact]
    public async Task Un_mot_de_passe_provisoire_bloque_l_api_jusqu_a_son_changement()
    {
        await using var app = await DemarrerApiAsync();
        using (var scope = app.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<Eupfass.Serveur.Modules.Administration.ServiceAdministration>()
                .CreerCompteAsync(new Eupfass.Domaine.Administration.DemandeCreationCompte("jean", "Jean", "Provisoire1", []));
        var http = app.GetTestClient();

        var connexion = (await (await http.PostAsJsonAsync("/api/connexion",
            new DemandeConnexion("jean", "Provisoire1", Guid.NewGuid(), "PC"))).Content.ReadFromJsonAsync<ReponseConnexion>())!;
        Assert.True(connexion.DoitChangerMotDePasse);
        Assert.Equal(HttpStatusCode.Forbidden, await RecevoirAsync(http, connexion.Jeton)); // badge provisoire

        // Mauvais mot de passe actuel : 400 avec un message clair
        var refus = await ChangerAsync(http, connexion.Jeton, new DemandeChangementMotDePasse("faux", "Nouveau123"));
        Assert.Equal(HttpStatusCode.BadRequest, refus.StatusCode);
        Assert.Equal("Mot de passe actuel incorrect.", (await refus.Content.ReadFromJsonAsync<ErreurApi>())!.Message);

        var change = await ChangerAsync(http, connexion.Jeton, new DemandeChangementMotDePasse("Provisoire1", "Nouveau123"));
        var nouveau = (await change.Content.ReadFromJsonAsync<ReponseConnexion>())!;
        Assert.False(nouveau.DoitChangerMotDePasse);
        Assert.Equal(HttpStatusCode.OK, await RecevoirAsync(http, nouveau.Jeton));

        // L'ancien jeton de renouvellement ne marche plus
        var renouvellement = await http.PostAsJsonAsync("/api/connexion/renouveler",
            new DemandeRenouvellement(connexion.JetonRenouvellement, Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.Unauthorized, renouvellement.StatusCode);
    }

    private static async Task<WebApplication> DemarrerApiAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        var nomBase = Guid.NewGuid().ToString();
        builder.Services.AddDbContext<EupfassDbContext>(o => o.UseInMemoryDatabase(nomBase));
        builder.Services.Configure<OptionsJetons>(o => { o.CleSignature = Outils.CleDeTest; o.AutoriserNouveauxPostes = true; });
        builder.Services.AddEupfassServeurSansBase();
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapEupfassApi();
        using (var scope = app.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ServiceInitialisation>().InitialiserAsync("admin", "MotDePasse1");
        await app.StartAsync();
        return app;
    }

    private static async Task<HttpStatusCode> RecevoirAsync(HttpClient http, string badge)
    {
        using var requete = new HttpRequestMessage(HttpMethod.Get, "/api/synchro/recevoir?depuis=0");
        requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", badge);
        return (await http.SendAsync(requete)).StatusCode;
    }

    private static Task<HttpResponseMessage> ChangerAsync(HttpClient http, string badge, DemandeChangementMotDePasse demande)
    {
        var requete = new HttpRequestMessage(HttpMethod.Post, "/api/connexion/mot-de-passe") { Content = JsonContent.Create(demande) };
        requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", badge);
        return http.SendAsync(requete);
    }

    [Fact]
    public async Task L_api_de_synchro_refuse_les_appels_sans_badge()
    {
        // Un vrai serveur web, mais en mémoire (TestServer) : on passe par HTTP comme le poste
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
        await app.Services.InitialiserEupfassAsync(app.Configuration);
        using (var scope = app.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ServiceInitialisation>().InitialiserAsync("admin", "MotDePasse1");
        await app.StartAsync();
        var http = app.GetTestClient();

        // Sans badge : 401
        var sansBadge = await http.GetAsync("/api/synchro/recevoir?depuis=0");
        Assert.Equal(HttpStatusCode.Unauthorized, sansBadge.StatusCode);

        // Mauvais mot de passe : 401 avec un message lisible
        var refus = await http.PostAsJsonAsync("/api/connexion", Demande("faux"));
        Assert.Equal(HttpStatusCode.Unauthorized, refus.StatusCode);
        Assert.Equal("Identifiant ou mot de passe incorrect.", (await refus.Content.ReadFromJsonAsync<ErreurApi>())!.Message);

        // Connexion, puis synchro avec le badge : 200
        var connexion = await http.PostAsJsonAsync("/api/connexion", Demande());
        var badge = (await connexion.Content.ReadFromJsonAsync<ReponseConnexion>())!.Jeton;
        using var requete = new HttpRequestMessage(HttpMethod.Get, "/api/synchro/recevoir?depuis=0");
        requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", badge);
        Assert.Equal(HttpStatusCode.OK, (await http.SendAsync(requete)).StatusCode);
    }
}
