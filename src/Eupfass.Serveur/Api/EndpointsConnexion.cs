using Eupfass.Domaine.Connexion;
using Eupfass.Serveur.Connexion;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Eupfass.Serveur.Api;

/// <summary>
/// Les deux adresses de connexion. Elles sont ouvertes à tous (pas de badge demandé),
/// puisque c'est justement là qu'on obtient son badge.
/// </summary>
public static class EndpointsConnexion
{
    public static IEndpointRouteBuilder MapEndpointsConnexion(this IEndpointRouteBuilder routes)
    {
        var groupe = routes.MapGroup("/api/connexion").AllowAnonymous();

        // « Tester » l'adresse du serveur depuis Paramètres : répond seulement que le serveur est là
        routes.MapGet("/api/sante", () => Results.Ok(new { Statut = "ok" })).AllowAnonymous();

        groupe.MapPost("/", async (DemandeConnexion demande, ServiceConnexion service, CancellationToken ct) =>
            EnReponse(await service.ConnecterAsync(demande, ct)));

        groupe.MapPost("/renouveler", async (DemandeRenouvellement demande, ServiceConnexion service, CancellationToken ct) =>
            EnReponse(await service.RenouvelerAsync(demande, ct)));

        // « Mot de passe oublié ? » : la demande part aux administrateurs ; la réponse ne dit jamais si le compte existe
        groupe.MapPost("/mot-de-passe-oublie", async (DemandeMotDePasseOublie demande, ServiceMotDePasseOublie service,
                HttpContext http, CancellationToken ct) =>
            {
                var (acceptee, message) = await service.DemanderAsync(demande, http.Connection.RemoteIpAddress?.ToString(), ct);
                return acceptee
                    ? Results.Ok(new ErreurApi(message))
                    : Results.Json(new ErreurApi(message), statusCode: StatusCodes.Status429TooManyRequests);
            });

        // Changer son propre mot de passe : il faut un badge, même « provisoire » (c'est justement son usage)
        routes.MapPost("/api/connexion/mot-de-passe", async (DemandeChangementMotDePasse demande, ServiceConnexion service,
                HttpContext http, CancellationToken ct) =>
            {
                var idUtilisateur = Guid.Parse(http.User.FindFirst("sub")!.Value);
                var idPoste = Guid.Parse(http.User.FindFirst(ConstantesConnexion.TypePoste)!.Value);
                var resultat = await service.ChangerMotDePasseAsync(idUtilisateur, idPoste, demande, ct);
                // Ici un refus est une erreur de saisie (400), pas un problème de connexion (401)
                return resultat.Reponse is not null
                    ? Results.Ok(resultat.Reponse)
                    : Results.BadRequest(new ErreurApi(resultat.Message!));
            })
            .RequireAuthorization();

        return routes;
    }

    /// <summary>
    /// 200 avec les jetons, sinon 401 (identifiants ou jeton refusés) ou 403 (poste non autorisé),
    /// avec un message que le poste affiche tel quel.
    /// </summary>
    private static IResult EnReponse(ResultatConnexionServeur resultat) => resultat.Motif switch
    {
        null => Results.Ok(resultat.Reponse),
        MotifRefus.PosteNonAutorise => Results.Json(new ErreurApi(resultat.Message!), statusCode: StatusCodes.Status403Forbidden),
        _ => Results.Json(new ErreurApi(resultat.Message!), statusCode: StatusCodes.Status401Unauthorized),
    };
}
