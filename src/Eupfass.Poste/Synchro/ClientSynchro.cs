using System.Net.Http.Headers;
using System.Net.Http.Json;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Session;

namespace Eupfass.Poste.Synchro;

/// <summary>
/// Parle au serveur en HTTP. C'est la SEULE classe du poste qui touche au réseau pour la synchro :
/// tout le reste du poste fonctionne sans connexion.
/// Chaque appel porte le badge JWT (en-tête « Authorization: Bearer ... ») : sans lui, le serveur répond 401.
/// </summary>
/// <param name="badge">Fournit le badge. Absent dans les tests, qui n'utilisent pas le réseau.</param>
public class ClientSynchro(HttpClient http, FournisseurBadge? badge = null)
{
    public virtual async Task<ReponseEnvoi> EnvoyerAsync(DemandeEnvoi demande, CancellationToken ct)
    {
        using var requete = new HttpRequestMessage(HttpMethod.Post, "api/synchro/envoyer") { Content = JsonContent.Create(demande) };
        using var reponse = await EnvoyerAvecBadgeAsync(requete, ct);
        return (await reponse.Content.ReadFromJsonAsync<ReponseEnvoi>(ct))!;
    }

    public virtual async Task<ReponseReception> RecevoirAsync(long depuis, CancellationToken ct)
    {
        using var requete = new HttpRequestMessage(HttpMethod.Get, $"api/synchro/recevoir?depuis={depuis}");
        using var reponse = await EnvoyerAvecBadgeAsync(requete, ct);
        return (await reponse.Content.ReadFromJsonAsync<ReponseReception>(ct))!;
    }

    private async Task<HttpResponseMessage> EnvoyerAvecBadgeAsync(HttpRequestMessage requete, CancellationToken ct)
    {
        if (badge is not null)
        {
            // null = serveur injoignable : même erreur qu'une coupure réseau, l'écran sait l'afficher
            var jeton = await badge.ObtenirAsync(ct) ?? throw new HttpRequestException("Serveur injoignable.");
            requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jeton);
        }

        var reponse = await http.SendAsync(requete, ct);
        reponse.EnsureSuccessStatusCode();
        return reponse;
    }
}
