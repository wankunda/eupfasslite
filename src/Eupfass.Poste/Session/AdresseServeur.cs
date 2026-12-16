using System.Net;
using System.Net.Sockets;

namespace Eupfass.Poste.Session;

/// <summary>
/// Règles sur l'adresse du serveur, reprises telles quelles de la Suite (Fass.Client.Core/Api/AdresseServeur.cs).
///
/// Avec « https:// », tout ce que le poste envoie (mot de passe, jetons, données) est chiffré pendant le trajet.
/// Avec « http:// », tout circule EN CLAIR : sur un Wi-Fi partagé ou sur Internet, n'importe qui peut le lire.
/// « http:// » n'est donc accepté que pour les essais, quand le serveur est sur ce PC ou sur le réseau local
/// (ex. un serveur d'essai : http://192.168.1.10:8080/).
/// </summary>
public static class AdresseServeur
{
    public const string MessageInvalide = "Adresse invalide (exemple : https://eupfasskor.com/).";

    public const string MessageHttpRefuse =
        "Adresse refusée : avec « http:// » le mot de passe circulerait en clair. Utilisez « https:// ». "
        + "(« http:// » n'est accepté que pour un serveur d'essai sur ce PC ou sur le réseau local.)";

    public const string MessageNonChiffree =
        "Connexion non chiffrée (http://) : réservée aux essais sur le réseau local, jamais pour les vraies données.";

    /// <summary>
    /// Remet une adresse saisie en forme : espaces retirés, « / » final ajouté.
    /// Null si elle est refusée ; <see cref="Probleme"/> dit pourquoi.
    /// </summary>
    public static string? Normaliser(string? adresse)
    {
        var texte = adresse?.Trim();
        if (Probleme(texte) != null)
            return null;
        return texte!.EndsWith('/') ? texte : texte + "/";
    }

    /// <summary>Message à afficher si l'adresse est refusée, null si elle est acceptée.</summary>
    public static string? Probleme(string? adresse)
    {
        var texte = adresse?.Trim();
        if (string.IsNullOrEmpty(texte) || !Uri.TryCreate(texte, UriKind.Absolute, out var uri))
            return MessageInvalide;
        if (uri.Scheme == Uri.UriSchemeHttps)
            return null;
        if (uri.Scheme != Uri.UriSchemeHttp)
            return MessageInvalide;
        return EstLocale(uri) ? null : MessageHttpRefuse;
    }

    /// <summary>Adresse acceptée mais en « http:// » (essai local) : l'écran affiche un avertissement.</summary>
    public static bool EstNonChiffree(string? adresse)
        => Uri.TryCreate(adresse?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttp;

    /// <summary>
    /// Le serveur est-il sur ce PC ou sur le réseau local ? Vrai pour « localhost », une adresse IP privée
    /// (10.x.x.x, 172.16 à 172.31.x.x, 192.168.x.x, 169.254.x.x) ou un simple nom de machine sans point (ex. « serveur-essai »).
    /// </summary>
    public static bool EstLocale(Uri uri)
    {
        if (uri.IsLoopback)
            return true;

        var hote = uri.Host.Trim('[', ']');
        if (IPAddress.TryParse(hote, out var ip))
        {
            if (ip.IsIPv4MappedToIPv6)
                ip = ip.MapToIPv4();
            if (ip.AddressFamily == AddressFamily.InterNetworkV6)
                return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6UniqueLocal;
            var o = ip.GetAddressBytes();
            return o[0] == 10
                || (o[0] == 172 && o[1] >= 16 && o[1] <= 31)
                || (o[0] == 192 && o[1] == 168)
                || (o[0] == 169 && o[1] == 254);
        }

        // Nom de machine du réseau local (sans point) ; un nom avec des points est un nom Internet
        return !hote.Contains('.');
    }
}

/// <summary>
/// Dernier garde-fou (comme dans la Suite) : même si parametres.json a été modifié à la main, le poste n'envoie RIEN
/// (ni mot de passe ni jeton) vers une adresse « http:// » qui n'est pas locale.
/// L'erreur est traitée comme un serveur injoignable.
/// </summary>
public sealed class ConnexionChiffreeHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri is { } uri && uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttp && !AdresseServeur.EstLocale(uri))
            throw new HttpRequestException("adresse du serveur en « http:// » refusée, corrigez-la en « https:// »");
        return base.SendAsync(request, cancellationToken);
    }
}
