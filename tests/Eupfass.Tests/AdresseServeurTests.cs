using Eupfass.Poste.Session;

namespace Eupfass.Tests;

/// <summary>L'adresse du serveur saisie sur l'écran de connexion (mêmes règles que la Suite).</summary>
public class AdresseServeurTests
{
    [Theory]
    [InlineData("https://eupfasskor.com", "https://eupfasskor.com/")]
    [InlineData("  https://eupfasskor.com/api/ ", "https://eupfasskor.com/api/")]
    [InlineData("http://localhost:5148", "http://localhost:5148/")]
    [InlineData("http://192.168.1.10:8080", "http://192.168.1.10:8080/")]
    [InlineData("http://serveur-essai", "http://serveur-essai/")]
    public void Une_adresse_acceptee_est_remise_en_forme(string saisie, string attendue) =>
        Assert.Equal(attendue, AdresseServeur.Normaliser(saisie));

    [Theory]
    [InlineData("http://eupfasskor.com", AdresseServeur.MessageHttpRefuse)] // en clair sur Internet
    [InlineData("http://8.8.8.8", AdresseServeur.MessageHttpRefuse)]
    [InlineData("ftp://eupfasskor.com", AdresseServeur.MessageInvalide)]
    [InlineData("pas une adresse", AdresseServeur.MessageInvalide)]
    [InlineData("", AdresseServeur.MessageInvalide)]
    public void Une_adresse_refusee_dit_pourquoi(string saisie, string message)
    {
        Assert.Null(AdresseServeur.Normaliser(saisie));
        Assert.Equal(message, AdresseServeur.Probleme(saisie));
    }

    [Fact]
    public void Le_fichier_de_parametres_garde_l_adresse_et_ignore_une_adresse_abimee()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"eupfass-parametres-{Guid.NewGuid():N}.json");
        try
        {
            var stockage = new StockageParametresLocaux(chemin, "https://defaut.example/");
            Assert.Equal("https://defaut.example/", stockage.Lire().AdresseServeur);

            var p = stockage.Lire();
            p.AdresseServeur = "https://eupfasskor.com/";
            p.SeSouvenir = true;
            stockage.Enregistrer(p);

            var relu = new StockageParametresLocaux(chemin, "https://defaut.example/").Lire(); // comme au lancement suivant
            Assert.Equal("https://eupfasskor.com/", relu.AdresseServeur);
            Assert.True(relu.SeSouvenir);
            Assert.DoesNotContain("motdepasse", File.ReadAllText(chemin), StringComparison.OrdinalIgnoreCase);

            // Modifié à la main avec une adresse « http:// » publique : refusée, on revient à l'adresse par défaut
            File.WriteAllText(chemin, """{"AdresseServeur":"http://eupfasskor.com/"}""");
            Assert.Equal("https://defaut.example/", new StockageParametresLocaux(chemin, "https://defaut.example/").Lire().AdresseServeur);
        }
        finally
        {
            File.Delete(chemin);
        }
    }

    [Fact]
    public async Task Le_garde_fou_n_envoie_rien_en_clair_sur_Internet()
    {
        using var http = new HttpClient(new ConnexionChiffreeHandler { InnerHandler = new HttpClientHandler() });
        await Assert.ThrowsAsync<HttpRequestException>(() => http.GetAsync("http://eupfasskor.com/api/connexion"));
    }
}
