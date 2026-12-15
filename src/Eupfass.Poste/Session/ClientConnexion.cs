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

    private async Task<ReponseServeurConnexion> EnvoyerAsync<T>(string adresse, T demande, CancellationToken ct)
    {
        try
        {
            using var reponse = await http.PostAsJsonAsync(adresse, demande, ct);
            if (reponse.IsSuccessStatusCode)
                return ReponseServeurConnexion.Acceptee((await reponse.Content.ReadFromJsonAsync<ReponseConnexion>(ct))!);

            if (reponse.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                var erreur = await reponse.Content.ReadFromJsonAsync<ErreurApi>(ct);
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
