using Eupfass.Domaine.Connexion;
using Microsoft.AspNetCore.Authorization;

namespace Eupfass.Serveur.Api;

/// <summary>
/// Les conditions d'accès à l'API, écrites une seule fois :
/// un badge valide, PAS de mot de passe provisoire, et éventuellement une (ou plusieurs) permission(s).
/// </summary>
public static class Politiques
{
    /// <param name="permissions">L'une de ces permissions suffit. Aucune = seulement être connecté.</param>
    public static Action<AuthorizationPolicyBuilder> Exiger(params string[] permissions) => politique =>
    {
        politique.RequireAuthenticatedUser();
        // Tant que le mot de passe est provisoire, le badge ne sert qu'à le changer
        politique.RequireAssertion(c => !c.User.HasClaim(ConstantesConnexion.TypeMotDePasseProvisoire, "1"));
        if (permissions.Length > 0)
            politique.RequireClaim(ConstantesConnexion.TypePermission, permissions);
    };
}
