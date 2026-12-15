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
        var groupe = routes.MapGroup("/api/synchro");
        // Lot 1 (connexion) : ajouter ici .RequireAuthorization() et lire les permissions du jeton JWT.

        groupe.MapPost("/envoyer", async (DemandeEnvoi demande, ServiceSynchro synchro, HttpContext http, CancellationToken ct) =>
        {
            // Provisoire : en attendant la connexion, on accepte tout. À remplacer par la lecture des permissions.
            Func<string, bool> aLaPermission = _ => true;
            return Results.Ok(await synchro.EnvoyerAsync(demande, aLaPermission, ct));
        });

        groupe.MapGet("/recevoir", async (long depuis, ServiceSynchro synchro, CancellationToken ct) =>
            Results.Ok(await synchro.RecevoirAsync(depuis, ct: ct)));

        return routes;
    }
}
