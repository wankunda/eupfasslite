using System.Net;
using System.Net.Http.Json;
using Eupfass.Domaine.Connexion;

namespace Eupfass.Poste.Session;

/// <summary>Trois issues possibles quand on parle au serveur de connexion.</summary>
public sealed record ReponseServeurConnexion(ReponseConnexion? Reponse, string? Refus, bool HorsLigne)
{
    public static ReponseServeurConnexion Acceptee(ReponseConnexion r) => new(r, null, false);
    public static ReponseServeurConnexion Refusee(string message) => new(null, message, false);
    public static readonly ReponseServeurConnexion PasDeReseau = new(null, null, true);
}

/// <summary>
/// Les appels HTTP de connexion. Comme ClientSynchro, c'est la seule classe qui touche au réseau
/// pour la connexion ; les méthodes sont « virtual » pour pouvoir les remplacer dans les tests.
/// </summary>
public class ClientConnexion(HttpClient http)
{
    public virtual Task<ReponseServeurConnexion> ConnecterAsync(DemandeConnexion demande, CancellationToken ct = default) =>
        EnvoyerAsync("api/connexion", demande, ct);

    public virtual Task<ReponseServeurConnexion> RenouvelerAsync(DemandeRenouvellement demande, CancellationToken ct = default) =>
        EnvoyerAsync("api/connexion/renouveler", demande, ct);

    /// <summary>Changer son mot de passe : demande le badge (même provisoire) de la session.</summary>
    public virtual Task<ReponseServeurConnexion> ChangerMotDePasseAsync(DemandeChangementMotDePasse demande, string badge, CancellationToken ct = default) =>
        EnvoyerAsync("api/connexion/mot-de-passe", demande, ct, badge);

    /// <summary>
    /// « Tester » de Paramètres (comme TesterServeurAsync de la Suite) : le serveur à cette adresse répond-il ?
    /// </summary>
    public virtual async Task<bool> TesterAsync(string adresse, CancellationToken ct = default)
    {
        try
        {
            using var reponse = await http.GetAsync(new Uri(new Uri(adresse), "api/sante"), ct);
            return reponse.IsSuccessStatusCode;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or UriFormatException)
        {
            return false;
        }
    }

    /// <summary>« Mot de passe oublié ? » : renvoie le message du serveur, ou null si le serveur est injoignable.</summary>
    public virtual async Task<string?> DemanderMotDePasseOublieAsync(DemandeMotDePasseOublie demande, CancellationToken ct = default)
    {
        try
        {
            using var reponse = await http.PostAsJsonAsync("api/connexion/mot-de-passe-oublie", demande, ct);
            if (!reponse.IsSuccessStatusCode && (int)reponse.StatusCode != 429) return null; // serveur en panne
            return (await reponse.Content.ReadFromJsonAsync<ErreurApi>(ct))?.Message;
        }
        catch (HttpRequestException) { return null; }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { return null; }
    }

    private async Task<ReponseServeurConnexion> EnvoyerAsync<T>(string adresse, T demande, CancellationToken ct, string? badge = null)
    {
        try
        {
            using var requete = new HttpRequestMessage(HttpMethod.Post, adresse) { Content = JsonContent.Create(demande) };
            if (badge is not null)
                requete.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", badge);
            using var reponse = await http.SendAsync(requete, ct);
            if (reponse.IsSuccessStatusCode)
                return ReponseServeurConnexion.Acceptee((await reponse.Content.ReadFromJsonAsync<ReponseConnexion>(ct))!);

            if (reponse.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.BadRequest)
            {
                // Un 401 « nu » (badge refusé par ASP.NET Core) n'a pas de corps JSON
                var texte = await reponse.Content.ReadAsStringAsync(ct);
                var erreur = string.IsNullOrWhiteSpace(texte) ? null : System.Text.Json.JsonSerializer.Deserialize<ErreurApi>(texte,
                    new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
                return ReponseServeurConnexion.Refusee(erreur?.Message ?? "Connexion refusée.");
            }

            // Serveur en panne (500, 503...) : on fait comme s'il n'y avait pas de réseau
            return ReponseServeurConnexion.PasDeReseau;
        }
        catch (HttpRequestException)
        {
            return ReponseServeurConnexion.PasDeReseau;
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return ReponseServeurConnexion.PasDeReseau; // délai dépassé
        }
    }
}
