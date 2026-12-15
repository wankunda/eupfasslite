using System.Net.Http.Json;
using Eupfass.Domaine.Synchro;

namespace Eupfass.Poste.Synchro;

/// <summary>
/// Parle au serveur en HTTP. C'est la SEULE classe du poste qui touche au réseau :
/// tout le reste du poste fonctionne sans connexion.
/// </summary>
public class ClientSynchro(HttpClient http)
{
    public virtual async Task<ReponseEnvoi> EnvoyerAsync(DemandeEnvoi demande, CancellationToken ct)
    {
        var reponse = await http.PostAsJsonAsync("api/synchro/envoyer", demande, ct);
        reponse.EnsureSuccessStatusCode();
        return (await reponse.Content.ReadFromJsonAsync<ReponseEnvoi>(ct))!;
    }

    public virtual async Task<ReponseReception> RecevoirAsync(long depuis, CancellationToken ct) =>
        (await http.GetFromJsonAsync<ReponseReception>($"api/synchro/recevoir?depuis={depuis}", ct))!;
}
