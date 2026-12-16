using System.Security.Claims;
using Eupfass.Domaine.Connexion;
using Eupfass.Serveur.Connexion;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Eupfass.Serveur.Api;

/// <summary>
/// « Mon profil » : il suffit d'être connecté (aucune permission demandée), et chaque adresse
/// ne touche que le compte du badge. Le poste courant vient lui aussi du badge.
/// </summary>
public static class EndpointsProfil
{
    public static IEndpointRouteBuilder MapEndpointsProfil(this IEndpointRouteBuilder routes)
    {
        var profil = routes.MapGroup("/api/profil").RequireAuthorization(Politiques.Exiger());

        profil.MapGet("/", async (ClaimsPrincipal user, ServiceProfil service, CancellationToken ct) =>
            await service.LireAsync(Utilisateur(user), ct) is { } p ? Results.Ok(p) : Results.NotFound());

        profil.MapPut("/coordonnees", async (CoordonneesProfil demande, ClaimsPrincipal user, ServiceProfil service, CancellationToken ct) =>
        {
            var (p, erreur) = await service.ModifierCoordonneesAsync(Utilisateur(user), demande, ct);
            return erreur is null ? Results.Ok(p) : Results.BadRequest(new ErreurApi(erreur));
        });

        profil.MapGet("/postes", async (ClaimsPrincipal user, ServiceProfil service, CancellationToken ct) =>
            Results.Ok(await service.PostesAsync(Utilisateur(user), Poste(user), ct)));

        profil.MapDelete("/postes/{id:guid}", async (Guid id, ClaimsPrincipal user, ServiceProfil service, CancellationToken ct) =>
            await service.RetirerPosteAsync(Utilisateur(user), id, Poste(user), ct) is { } erreur
                ? Results.BadRequest(new ErreurApi(erreur))
                : Results.NoContent());

        return routes;
    }

    private static Guid Utilisateur(ClaimsPrincipal user) => Guid.Parse(user.FindFirst("sub")!.Value);
    private static Guid Poste(ClaimsPrincipal user) => Guid.Parse(user.FindFirst(ConstantesConnexion.TypePoste)!.Value);
}
