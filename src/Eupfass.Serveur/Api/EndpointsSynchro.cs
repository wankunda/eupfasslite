using Eupfass.Domaine.Connexion;
using Eupfass.Domaine.Synchro;
using Eupfass.Serveur.Synchro;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Eupfass.Serveur.Api;

/// <summary>
/// Les deux adresses de synchronisation, écrites en « Minimal API » : une ligne par adresse,
/// au lieu d'un contrôleur entier. ASP.NET Core transforme le JSON reçu en DemandeEnvoi tout seul,
/// et nous donne ServiceSynchro par injection de dépendances.
/// </summary>
public static class EndpointsSynchro
{
    public static IEndpointRouteBuilder MapEndpointsSynchro(this IEndpointRouteBuilder routes)
    {
        // RequireAuthorization : sans badge JWT valide, ASP.NET Core répond 401 avant même d'arriver ici.
        var groupe = routes.MapGroup("/api/synchro").RequireAuthorization();

        groupe.MapPost("/envoyer", async (DemandeEnvoi demande, ServiceSynchro synchro, HttpContext http, CancellationToken ct) =>
        {
            // Les permissions sont écrites dans le badge (une « claim » par permission)
            bool ALaPermission(string code) => http.User.HasClaim(ConstantesConnexion.TypePermission, code);
            return Results.Ok(await synchro.EnvoyerAsync(demande, ALaPermission, ct));
        });

        groupe.MapGet("/recevoir", async (long depuis, ServiceSynchro synchro, CancellationToken ct) =>
            Results.Ok(await synchro.RecevoirAsync(depuis, ct: ct)));

        return routes;
    }
}
