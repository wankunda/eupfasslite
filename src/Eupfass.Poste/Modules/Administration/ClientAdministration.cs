using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Connexion;
using Eupfass.Poste.Session;

namespace Eupfass.Poste.Modules.Administration;

/// <summary>La réponse d'un appel : la valeur, ou le message d'erreur à afficher.</summary>
public sealed record ResultatApi<T>(T? Valeur, string? Erreur)
{
    public bool EstReussi => Erreur is null;
}

/// <summary>
/// Les appels en ligne au serveur (comptes, rôles, postes, « Mon profil », et la liste des vérificateurs). Contrairement au reste du poste,
/// ces actions demandent le réseau : elles touchent à la sécurité, le serveur doit répondre tout de suite.
/// </summary>
public class ClientAdministration(HttpClient http, FournisseurBadge badge)
{
    private const string HorsLigne = "Cette action demande une connexion au serveur. Réessayez quand le réseau sera revenu.";

    public Task<ResultatApi<List<CompteResume>>> ListerComptesAsync() => LireAsync<List<CompteResume>>("api/admin/comptes");
    public Task<ResultatApi<bool>> CreerCompteAsync(DemandeCreationCompte d) => EcrireAsync(HttpMethod.Post, "api/admin/comptes", d);
    public Task<ResultatApi<bool>> ModifierCompteAsync(Guid id, DemandeModificationCompte d) => EcrireAsync(HttpMethod.Put, $"api/admin/comptes/{id}", d);
    public Task<ResultatApi<bool>> ChangerMotDePasseAsync(Guid id, string nouveau) =>
        EcrireAsync(HttpMethod.Put, $"api/admin/comptes/{id}/mot-de-passe", new DemandeMotDePasse(nouveau));

    /// <summary>Demandes « Mot de passe oublié » en attente, et leur refus (« Écarter »).</summary>
    public Task<ResultatApi<List<Domaine.Connexion.DemandeReinitialisationResume>>> DemandesMotDePasseAsync() =>
        LireAsync<List<Domaine.Connexion.DemandeReinitialisationResume>>("api/admin/demandes-mot-de-passe");
    public Task<ResultatApi<bool>> EcarterDemandeMotDePasseAsync(Guid id) =>
        EcrireAsync<object?>(HttpMethod.Post, $"api/admin/demandes-mot-de-passe/{id}/refuser", null);

    public Task<ResultatApi<List<RoleResume>>> ListerRolesAsync() => LireAsync<List<RoleResume>>("api/admin/roles");
    public Task<ResultatApi<bool>> CreerRoleAsync(DemandeRole d) => EcrireAsync(HttpMethod.Post, "api/admin/roles", d);
    public Task<ResultatApi<bool>> ModifierRoleAsync(Guid id, DemandeRole d) => EcrireAsync(HttpMethod.Put, $"api/admin/roles/{id}", d);
    public Task<ResultatApi<bool>> SupprimerRoleAsync(Guid id) => EcrireAsync<object?>(HttpMethod.Delete, $"api/admin/roles/{id}", null);

    public Task<ResultatApi<List<PosteResume>>> ListerPostesAsync() => LireAsync<List<PosteResume>>("api/admin/postes");
    public Task<ResultatApi<bool>> AutoriserPosteAsync(Guid id, bool autorise) =>
        EcrireAsync(HttpMethod.Put, $"api/admin/postes/{id}", new DemandeAutorisationPoste(autorise));

    /// <summary>Historique des chiffres du site : ce que le serveur garde, et l'import (qui remplace tout).</summary>
    public Task<ResultatApi<Domaine.Site.ApercuHistorique>> ApercuHistoriqueAsync() =>
        LireAsync<Domaine.Site.ApercuHistorique>("api/admin/statistiques");
    public Task<ResultatApi<bool>> ImporterHistoriqueAsync(Domaine.Site.DemandeImportHistorique d) =>
        EcrireAsync(HttpMethod.Post, "api/admin/statistiques", d);

    /// <summary>Les vérificateurs (comptes actifs pouvant décider un dossier), pour l'écran d'affectation.</summary>
    public Task<ResultatApi<List<Domaine.Synchro.VerificateurResume>>> ListerVerificateursAsync() =>
        LireAsync<List<Domaine.Synchro.VerificateurResume>>("api/prestations/verificateurs");

    /// <summary>« Mon profil » : le compte de l'utilisateur connecté (aucune permission demandée, seulement en ligne).</summary>
    public Task<ResultatApi<ProfilUtilisateur>> ProfilAsync() => LireAsync<ProfilUtilisateur>("api/profil");
    public Task<ResultatApi<bool>> ModifierCoordonneesAsync(CoordonneesProfil c) => EcrireAsync(HttpMethod.Put, "api/profil/coordonnees", c);
    public Task<ResultatApi<List<MonPoste>>> MesPostesAsync() => LireAsync<List<MonPoste>>("api/profil/postes");
    public Task<ResultatApi<bool>> RetirerMonPosteAsync(Guid idPoste) => EcrireAsync<object?>(HttpMethod.Delete, $"api/profil/postes/{idPoste}", null);

    // ---- La mécanique commune ----

    private async Task<ResultatApi<T>> LireAsync<T>(string adresse)
    {
        var (reponse, erreur) = await EnvoyerAsync(new HttpRequestMessage(HttpMethod.Get, adresse));
        if (erreur is not null) return new(default, erreur);
        using (reponse)
            return new(await reponse!.Content.ReadFromJsonAsync<T>(), null);
    }

    private async Task<ResultatApi<bool>> EcrireAsync<TDemande>(HttpMethod methode, string adresse, TDemande demande)
    {
        var requete = new HttpRequestMessage(methode, adresse);
        if (demande is not null) requete.Content = JsonContent.Create(demande);
        var (reponse, erreur) = await EnvoyerAsync(requete);
        reponse?.Dispose();
        return new(erreur is null, erreur);
    }

    /// <summary>Joint le badge, envoie, et transforme chaque problème en message lisible.</summary>
    protected virtual async Task<(HttpResponseMessage? Reponse, string? Erreur)> EnvoyerAsync(HttpRequestMessage requete)
    {
        using (requete)
        {
            try
            {
                var jeton = await badge.ObtenirAsync();
                if (jeton is null) return (null, HorsLigne);
                requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jeton);

                var reponse = await http.SendAsync(requete);
                if (reponse.IsSuccessStatusCode) return (reponse, null);

                using (reponse)
                {
                    return reponse.StatusCode switch
                    {
                        HttpStatusCode.BadRequest => (null, (await reponse.Content.ReadFromJsonAsync<ErreurApi>())?.Message ?? "Demande refusée."),
                        HttpStatusCode.Forbidden => (null, "Vous n'avez pas la permission de faire cette action."),
                        HttpStatusCode.Unauthorized => (null, "Votre session a expiré. Reconnectez-vous."),
                        _ => (null, $"Le serveur a répondu une erreur ({(int)reponse.StatusCode})."),
                    };
                }
            }
            catch (SessionExpireeException e) { return (null, e.Message); }
            catch (HttpRequestException) { return (null, HorsLigne); }
            catch (TaskCanceledException) { return (null, HorsLigne); }
        }
    }
}
