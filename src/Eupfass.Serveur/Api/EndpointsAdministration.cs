using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Connexion;
using Eupfass.Domaine.Site;
using Eupfass.Serveur.Connexion;
using Eupfass.Serveur.Modules.Administration;
using Eupfass.Serveur.Modules.Site;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Eupfass.Serveur.Api;

/// <summary>
/// Les adresses /api/admin/... Chaque groupe exige une permission précise, lue dans le badge JWT :
/// <c>RequireAuthorization(p => p.RequireClaim(...))</c> répond 403 si elle manque.
/// </summary>
public static class EndpointsAdministration
{
    public static IEndpointRouteBuilder MapEndpointsAdministration(this IEndpointRouteBuilder routes)
    {
        var admin = routes.MapGroup("/api/admin");

        var comptes = admin.MapGroup("/comptes").RequireAuthorization(Exiger(CatalogueDroits.Admin.GererComptes));
        comptes.MapGet("/", (ServiceAdministration s, CancellationToken ct) => s.ListerComptesAsync(ct));
        comptes.MapPost("/", async (DemandeCreationCompte d, ServiceAdministration s, CancellationToken ct) =>
            Reponse(await s.CreerCompteAsync(d, ct)));
        comptes.MapPut("/{id:guid}", async (Guid id, DemandeModificationCompte d, ServiceAdministration s, HttpContext http, CancellationToken ct) =>
            Reponse(await s.ModifierCompteAsync(id, d, IdConnecte(http), ct)));
        comptes.MapPut("/{id:guid}/mot-de-passe", async (Guid id, DemandeMotDePasse d, ServiceAdministration s,
            ServiceMotDePasseOublie oublis, HttpContext http, CancellationToken ct) =>
        {
            var refus = await s.ChangerMotDePasseAsync(id, d.NouveauMotDePasse, ct);
            // Mot de passe provisoire donné : les demandes « Mot de passe oublié » de ce compte sont traitées
            if (refus is null) await oublis.MarquerTraiteesAsync(id, IdConnecte(http), ct);
            return Reponse(refus);
        });

        // Demandes « Mot de passe oublié » en attente (comme la Suite : notifiées aux administrateurs des comptes)
        var demandes = admin.MapGroup("/demandes-mot-de-passe").RequireAuthorization(Exiger(CatalogueDroits.Admin.GererComptes));
        demandes.MapGet("/", (ServiceMotDePasseOublie s, CancellationToken ct) => s.EnAttenteAsync(ct));
        demandes.MapPost("/{id:guid}/refuser", async (Guid id, ServiceMotDePasseOublie s, HttpContext http, CancellationToken ct) =>
            Reponse(await s.RefuserAsync(id, IdConnecte(http), ct)));

        // La liste des rôles sert aussi à l'écran des comptes (cases à cocher) : GererComptes OU GererRoles
        admin.MapGet("/roles", (ServiceAdministration s, CancellationToken ct) => s.ListerRolesAsync(ct))
            .RequireAuthorization(Politiques.Exiger(CatalogueDroits.Admin.GererRoles, CatalogueDroits.Admin.GererComptes));
        var roles = admin.MapGroup("/roles").RequireAuthorization(Exiger(CatalogueDroits.Admin.GererRoles));
        roles.MapPost("/", async (DemandeRole d, ServiceAdministration s) => Reponse(await s.CreerRoleAsync(d)));
        roles.MapPut("/{id:guid}", async (Guid id, DemandeRole d, ServiceAdministration s) => Reponse(await s.ModifierRoleAsync(id, d)));
        roles.MapDelete("/{id:guid}", async (Guid id, ServiceAdministration s) => Reponse(await s.SupprimerRoleAsync(id)));

        var postes = admin.MapGroup("/postes").RequireAuthorization(Exiger(CatalogueDroits.Admin.GererPostes));
        postes.MapGet("/", (ServiceAdministration s, CancellationToken ct) => s.ListerPostesAsync(ct));
        postes.MapPut("/{id:guid}", async (Guid id, DemandeAutorisationPoste d, ServiceAdministration s, CancellationToken ct) =>
            Reponse(await s.AutoriserPosteAsync(id, d.EstAutorise, ct)));

        // Historique des chiffres du site : l'import remplace tout ; 400 avec la liste des erreurs si le fichier est refusé
        var statistiques = admin.MapGroup("/statistiques").RequireAuthorization(Exiger(CatalogueDroits.Admin.GererStatistiquesSite));
        statistiques.MapGet("/", (ServiceHistorique s, CancellationToken ct) => s.ApercuAsync(ct));
        statistiques.MapPost("/", async (DemandeImportHistorique d, ServiceHistorique s, HttpContext http, CancellationToken ct) =>
            await s.ImporterAsync(d, IdConnecte(http), http.User.FindFirst("name")?.Value ?? "?", ct) is { } erreurs
                ? Results.BadRequest(new ErreurApi(string.Join("\n", erreurs.Take(50))))
                : Results.NoContent());

        return routes;
    }

    private static Action<Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder> Exiger(string permission) =>
        Politiques.Exiger(permission);

    /// <summary>204 si c'est fait, 400 avec le message sinon.</summary>
    private static IResult Reponse(string? refus) =>
        refus is null ? Results.NoContent() : Results.BadRequest(new ErreurApi(refus));

    private static Guid IdConnecte(HttpContext http) => Guid.Parse(http.User.FindFirst("sub")!.Value);
}
