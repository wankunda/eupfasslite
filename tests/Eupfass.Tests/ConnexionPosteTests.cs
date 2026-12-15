using System.Text.Json;
using Eupfass.Domaine.Connexion;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Eupfass.Serveur.Connexion;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

/// <summary>La connexion côté poste : en ligne, puis hors ligne avec le profil gardé.</summary>
public class ConnexionPosteTests
{
    [Fact]
    public async Task Apres_une_connexion_en_ligne_on_peut_se_reconnecter_sans_reseau()
    {
        var (serveur, reseau, poste, connexion) = await PreparerAsync();
        using (serveur) using (poste) using (connexion)
        {
            Assert.NotNull((await Auth(poste).ConnecterAsync("admin", "MotDePasse1")).Utilisateur);

            reseau.Coupe = true;
            var horsLigne = await Auth(poste).ConnecterAsync("ADMIN", "MotDePasse1"); // majuscules acceptées
            Assert.NotNull(horsLigne.Utilisateur);
            Assert.True(horsLigne.Utilisateur.Permissions.Count > 0);

            Assert.Null((await Auth(poste).ConnecterAsync("admin", "faux")).Utilisateur);
        }
    }

    [Fact]
    public async Task Sans_reseau_un_compte_jamais_connecte_sur_ce_poste_est_refuse()
    {
        var (serveur, reseau, poste, connexion) = await PreparerAsync();
        using (serveur) using (poste) using (connexion)
        {
            reseau.Coupe = true;
            var resultat = await Auth(poste).ConnecterAsync("admin", "MotDePasse1");
            Assert.Null(resultat.Utilisateur);
            Assert.Contains("première connexion", resultat.Erreur);
        }
    }

    [Fact]
    public async Task Un_refus_du_serveur_efface_la_possibilite_d_entrer_hors_ligne()
    {
        var (serveur, reseau, poste, connexion) = await PreparerAsync();
        using (serveur) using (poste) using (connexion)
        {
            await Auth(poste).ConnecterAsync("admin", "MotDePasse1");
            await Auth(poste).ConnecterAsync("admin", "faux"); // le serveur dit non

            reseau.Coupe = true;
            Assert.Null((await Auth(poste).ConnecterAsync("admin", "MotDePasse1")).Utilisateur);
        }
    }

    [Fact]
    public async Task Apres_une_connexion_hors_ligne_le_badge_est_obtenu_au_retour_du_reseau()
    {
        var (serveur, reseau, poste, connexion) = await PreparerAsync();
        using (serveur) using (poste) using (connexion)
        {
            await Auth(poste).ConnecterAsync("admin", "MotDePasse1");
            poste.GetRequiredService<JetonsSession>().Oublier(); // comme après un redémarrage

            reseau.Coupe = true;
            var horsLigne = await Auth(poste).ConnecterAsync("admin", "MotDePasse1");
            poste.GetRequiredService<SessionPoste>().Ouvrir(horsLigne.Utilisateur!);
            var fournisseur = poste.GetRequiredService<FournisseurBadge>();
            Assert.Null(await fournisseur.ObtenirAsync()); // pas de réseau : pas de badge, pas d'erreur

            reseau.Coupe = false;
            Assert.NotNull(await fournisseur.ObtenirAsync()); // renouvelé avec le jeton du profil
        }
    }

    [Fact]
    public void L_empreinte_du_mot_de_passe_depend_du_sel()
    {
        var sel1 = EmpreinteMotDePasse.NouveauSel();
        var sel2 = EmpreinteMotDePasse.NouveauSel();

        Assert.NotEqual(EmpreinteMotDePasse.Calculer("secret", sel1), EmpreinteMotDePasse.Calculer("secret", sel2));
        Assert.True(EmpreinteMotDePasse.Verifier("secret", sel1, EmpreinteMotDePasse.Calculer("secret", sel1)));
    }

    // ---- Préparation ----

    private static IAuthentification Auth(IServiceProvider poste) => poste.GetRequiredService<IAuthentification>();

    private static async Task<(ServiceProvider, FauxReseau, ServiceProvider, SqliteConnection)> PreparerAsync()
    {
        var serveur = Outils.CreerServeur();
        await Outils.InitialiserAsync(serveur);
        var reseau = new FauxReseau(serveur);
        var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        return (serveur, reseau, Outils.CreerPoste(connexion, reseau), connexion);
    }

    /// <summary>Remplace le réseau : appelle le serveur directement (en passant par du JSON), sauf si « coupé ».</summary>
    private sealed class FauxReseau(IServiceProvider serveur) : ClientConnexion(new HttpClient())
    {
        public bool Coupe { get; set; }

        public override Task<ReponseServeurConnexion> ConnecterAsync(DemandeConnexion demande, CancellationToken ct = default) =>
            AppelerAsync(s => s.ConnecterAsync(AllerRetour(demande), ct));

        public override Task<ReponseServeurConnexion> RenouvelerAsync(DemandeRenouvellement demande, CancellationToken ct = default) =>
            AppelerAsync(s => s.RenouvelerAsync(AllerRetour(demande), ct));

        private async Task<ReponseServeurConnexion> AppelerAsync(Func<ServiceConnexion, Task<ResultatConnexionServeur>> appel)
        {
            if (Coupe) return ReponseServeurConnexion.PasDeReseau;
            using var scope = serveur.CreateScope(); // une requête HTTP = un « scope » côté serveur
            var resultat = await appel(scope.ServiceProvider.GetRequiredService<ServiceConnexion>());
            return resultat.Reponse is { } r
                ? ReponseServeurConnexion.Acceptee(AllerRetour(r))
                : ReponseServeurConnexion.Refusee(resultat.Message!);
        }

        private static T AllerRetour<T>(T valeur) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(valeur))!;
    }
}
