using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Eupfass.Domaine.Connexion;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Eupfass.Serveur.Connexion;

/// <summary>
/// Fabrique les deux jetons donnés au poste :
/// <list type="bullet">
/// <item>le <b>badge JWT</b> : un texte signé qui dit « je suis X, j'ai les permissions A, B, C ».
/// Le serveur n'a rien à chercher en base pour le croire : la signature prouve que c'est lui qui l'a écrit ;</item>
/// <item>le <b>jeton de renouvellement</b> : un simple nombre aléatoire, dont on garde l'empreinte en base.</item>
/// </list>
/// </summary>
public sealed class ServiceJetons(IOptions<OptionsJetons> options, TimeProvider horloge)
{
    private readonly OptionsJetons _options = options.Value;

    /// <summary>La clé qui signe les badges. Utilisée aussi par ASP.NET Core pour les vérifier.</summary>
    public static SymmetricSecurityKey CreerCle(OptionsJetons options)
    {
        if (Encoding.UTF8.GetByteCount(options.CleSignature) < 32)
            throw new InvalidOperationException(
                "Jetons:CleSignature doit faire au moins 32 caractères. Voir docs/ARCHITECTURE.md (Connexion).");
        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.CleSignature));
    }

    public (string Jeton, DateTime ExpireLe) CreerBadge(Utilisateur utilisateur, Guid idPoste, IEnumerable<string> permissions)
    {
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var expireLe = maintenant + _options.DureeJeton;

        // Les « claims » sont les informations écrites dans le badge
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, utilisateur.Id.ToString()),
            new(JwtRegisteredClaimNames.Name, utilisateur.NomComplet),
            new(ConstantesConnexion.TypePoste, idPoste.ToString()),
        };
        claims.AddRange(permissions.Select(p => new Claim(ConstantesConnexion.TypePermission, p)));
        if (utilisateur.DoitChangerMotDePasse)
            claims.Add(new Claim(ConstantesConnexion.TypeMotDePasseProvisoire, "1"));

        var description = new SecurityTokenDescriptor
        {
            Issuer = _options.Emetteur,
            Audience = _options.Audience,
            Subject = new ClaimsIdentity(claims),
            NotBefore = maintenant,
            IssuedAt = maintenant,
            Expires = expireLe,
            SigningCredentials = new SigningCredentials(CreerCle(_options), SecurityAlgorithms.HmacSha256),
        };
        return (new JsonWebTokenHandler().CreateToken(description), expireLe);
    }

    /// <summary>32 octets aléatoires, écrits en texte (base64 « url », sans caractères spéciaux).</summary>
    public static string NouveauJetonRenouvellement() =>
        Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

    /// <summary>L'empreinte SHA-256 du jeton : c'est elle, et elle seule, qu'on range en base.</summary>
    public static string Empreinte(string jeton) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(jeton)));
}
