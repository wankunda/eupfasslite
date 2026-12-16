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
    public async Task Un_mot_de_passe_provisoire_doit_etre_change_en_ligne_avant_le_hors_ligne()
    {
        var (serveur, reseau, poste, connexion) = await PreparerAsync();
        using (serveur) using (poste) using (connexion)
        {
            using (var scope = serveur.CreateScope())
                await scope.ServiceProvider.GetRequiredService<Eupfass.Serveur.Modules.Administration.ServiceAdministration>()
                    .CreerCompteAsync(new Eupfass.Domaine.Administration.DemandeCreationCompte("jean", "Jean", "Provisoire1", []));

            var premiere = await Auth(poste).ConnecterAsync("jean", "Provisoire1");
            Assert.True(premiere.Utilisateur!.DoitChangerMotDePasse);
            var session = poste.GetRequiredService<SessionPoste>();
            session.Ouvrir(premiere.Utilisateur);

            // Hors ligne avec le mot de passe provisoire : refusé
            reseau.Coupe = true;
            Assert.Contains("provisoire", (await Auth(poste).ConnecterAsync("jean", "Provisoire1")).Erreur);
            Assert.NotNull(await poste.GetRequiredService<ServiceMotDePasse>().ChangerAsync("Provisoire1", "Nouveau123", "Nouveau123"));

            // En ligne : la confirmation doit correspondre, puis le changement réussit
            reseau.Coupe = false;
            Assert.NotNull(await poste.GetRequiredService<ServiceMotDePasse>().ChangerAsync("Provisoire1", "Nouveau123", "Autre"));
            Assert.Null(await poste.GetRequiredService<ServiceMotDePasse>().ChangerAsync("Provisoire1", "Nouveau123", "Nouveau123"));
            Assert.False(session.Utilisateur!.DoitChangerMotDePasse);

            // Le hors ligne marche maintenant avec le NOUVEAU mot de passe seulement
            reseau.Coupe = true;
            Assert.NotNull((await Auth(poste).ConnecterAsync("jean", "Nouveau123")).Utilisateur);
            Assert.Null((await Auth(poste).ConnecterAsync("jean", "Provisoire1")).Utilisateur);
        }
    }

    [Fact]
    public async Task Se_souvenir_de_moi_reprend_la_session_au_lancement_en_ligne_puis_hors_ligne()
    {
        var (serveur, reseau, poste, connexion) = await PreparerAsync();
        using (serveur) using (poste) using (connexion)
        {
            var premiere = await Auth(poste).ConnecterAsync("admin", "MotDePasse1", seSouvenir: true);
            poste.GetRequiredService<JetonsSession>().Oublier(); // comme après un redémarrage

            var enLigne = await Auth(poste).RestaurerAsync();
            Assert.Equal(premiere.Utilisateur!.Id, enLigne?.Id);
            Assert.NotNull(poste.GetRequiredService<JetonsSession>().Badge); // badge renouvelé sans mot de passe

            reseau.Coupe = true;
            var horsLigne = await Auth(poste).RestaurerAsync();
            Assert.Equal(premiere.Utilisateur.Id, horsLigne?.Id);
            Assert.Null(poste.GetRequiredService<JetonsSession>().Badge); // le badge viendra au retour du réseau
        }
    }

    [Fact]
    public async Task Sans_se_souvenir_de_moi_ou_apres_une_deconnexion_rien_ne_reprend()
    {
        var (serveur, reseau, poste, connexion) = await PreparerAsync();
        using (serveur) using (poste) using (connexion)
        {
            await Auth(poste).ConnecterAsync("admin", "MotDePasse1", seSouvenir: false);
            Assert.Null(await Auth(poste).RestaurerAsync());

            await Auth(poste).ConnecterAsync("admin", "MotDePasse1", seSouvenir: true);
            Auth(poste).Deconnecter();
            Assert.Null(await Auth(poste).RestaurerAsync());
            Assert.False(poste.GetRequiredService<StockageParametresLocaux>().Lire().SeSouvenir);
        }
    }

    [Fact]
    public async Task Un_jeton_refuse_au_lancement_oblige_a_se_reconnecter_en_ligne()
    {
        var (serveur, reseau, poste, connexion) = await PreparerAsync();
        using (serveur) using (poste) using (connexion)
        {
            await Auth(poste).ConnecterAsync("admin", "MotDePasse1", seSouvenir: true);
            var db = poste.GetRequiredService<BaseLocale>();
            var profil = await db.ProfilsLocaux.SingleAsync();
            profil.JetonRenouvellement = "jeton-inconnu"; // comme un jeton révoqué par l'administrateur
            await db.SaveChangesAsync();

            Assert.Null(await Auth(poste).RestaurerAsync());
            reseau.Coupe = true;
            Assert.Null(await Auth(poste).RestaurerAsync()); // plus de reprise hors ligne non plus
            Assert.Null((await Auth(poste).ConnecterAsync("admin", "MotDePasse1")).Utilisateur);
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

        public override Task<ReponseServeurConnexion> ChangerMotDePasseAsync(DemandeChangementMotDePasse demande, string badge, CancellationToken ct = default)
        {
            // Comme le vrai serveur : l'utilisateur et le poste sont lus dans le badge
            var jeton = new Microsoft.IdentityModel.JsonWebTokens.JsonWebToken(badge);
            var idUtilisateur = Guid.Parse(jeton.GetClaim("sub").Value);
            var idPoste = Guid.Parse(jeton.GetClaim(ConstantesConnexion.TypePoste).Value);
            return AppelerAsync(s => s.ChangerMotDePasseAsync(idUtilisateur, idPoste, AllerRetour(demande), ct));
        }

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

/// <summary>La base locale est chiffrée : sans la clé, le fichier est illisible.</summary>
public class BaseChiffreeTests
{
    [Fact]
    public async Task Sans_la_cle_la_base_locale_est_illisible()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"eupfass-test-{Guid.NewGuid():N}.db");
        try
        {
            var chaine = Eupfass.Poste.PosteExtensions.ChaineConnexionChiffree(chemin, "cle-secrete-de-test");
            await using (var db = new BaseLocale(new DbContextOptionsBuilder<BaseLocale>().UseSqlite(chaine).Options))
            {
                await db.Database.MigrateAsync();
                db.ParametresPoste.Add(new ParametrePoste { Cle = "IdPoste", Valeur = "texte-a-cacher" });
                await db.SaveChangesAsync();
            }
            SqliteConnection.ClearAllPools(); // libère le fichier

            // Un fichier SQLite normal commence par « SQLite format 3 » ; chiffré, non.
            var octets = await File.ReadAllBytesAsync(chemin);
            Assert.NotEqual("SQLite format 3", System.Text.Encoding.ASCII.GetString(octets, 0, 15));
            Assert.DoesNotContain("texte-a-cacher", System.Text.Encoding.ASCII.GetString(octets));

            // Mauvaise clé : impossible de lire
            var mauvaise = Eupfass.Poste.PosteExtensions.ChaineConnexionChiffree(chemin, "mauvaise-cle");
            await using var autre = new BaseLocale(new DbContextOptionsBuilder<BaseLocale>().UseSqlite(mauvaise).Options);
            await Assert.ThrowsAsync<SqliteException>(() => autre.ParametresPoste.ToListAsync());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(chemin);
        }
    }

    [Fact]
    public void Une_cle_vide_est_refusee()
    {
        Assert.Throws<ArgumentException>(() => Eupfass.Poste.PosteExtensions.ChaineConnexionChiffree("x.db", ""));
    }
}
