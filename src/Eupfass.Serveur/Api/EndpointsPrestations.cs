using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Connexion;
using Eupfass.Domaine.Synchro;
using Eupfass.Serveur.Donnees;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Api;

/// <summary>
/// Les adresses /api/prestations/... Presque tout le module passe par la synchro (hors ligne) ;
/// ici, seulement ce qui a besoin des COMPTES, qui ne vivent que sur le serveur.
/// </summary>
public static class EndpointsPrestations
{
    public static IEndpointRouteBuilder MapEndpointsPrestations(this IEndpointRouteBuilder routes)
    {
        // Les vérificateurs = comptes actifs dont un rôle donne « consulter mes factures » (VERIF.ConsulterMesFactures).
        // Lu par l'écran d'affectation du chef de cellule.
        routes.MapGet("/api/prestations/verificateurs", async (EupfassDbContext db, CancellationToken ct) =>
            {
                var rolesVerificateurs = db.RoleClaims
                    .Where(c => c.ClaimType == ConstantesConnexion.TypePermission && c.ClaimValue == CatalogueDroits.Verification.ConsulterMesFactures)
                    .Select(c => c.RoleId);

                // Jointure comptes ↔ rôles (table d'Identity UserRoles), triée par nom
                return await (from u in db.Users
                              where u.EstActif && db.UserRoles.Any(ur => ur.UserId == u.Id && rolesVerificateurs.Contains(ur.RoleId))
                              orderby u.NomComplet
                              select new VerificateurResume(u.Id, u.NomComplet)).ToListAsync(ct);
            })
            .RequireAuthorization(Politiques.Exiger(CatalogueDroits.Verification.AffecterFacture));
        return routes;
    }
}
