using Eupfass.Domaine.Connexion;
using Eupfass.Serveur.Connexion;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

/// <summary>« Mot de passe oublié ? » côté serveur (même règles que la Suite).</summary>
public class MotDePasseOublieTests
{
    [Fact]
    public async Task La_reponse_est_la_meme_que_le_compte_existe_ou_non_et_une_seule_demande_reste_en_attente()
    {
        using var serveur = Outils.CreerServeur();
        await Outils.InitialiserAsync(serveur);

        var inconnu = await DemanderAsync(serveur, "personne", "10.0.0.1");
        var admin = await DemanderAsync(serveur, "ADMIN", "10.0.0.2");
        var encore = await DemanderAsync(serveur, "admin", "10.0.0.3");

        Assert.Equal(inconnu, admin); // on ne révèle pas quels comptes existent
        Assert.Equal((true, MotDePasseOublie.MessageDemandeEnvoyee), encore);
        using var scope = serveur.CreateScope();
        var demande = Assert.Single(await scope.ServiceProvider.GetRequiredService<ServiceMotDePasseOublie>().EnAttenteAsync());
        Assert.Equal("admin", demande.NomUtilisateur);
    }

    [Fact]
    public async Task Au_dela_de_trois_demandes_par_heure_depuis_la_meme_adresse_on_refuse()
    {
        using var serveur = Outils.CreerServeur();
        for (var i = 0; i < MotDePasseOublie.DemandesMaximumParHeure; i++)
            Assert.True((await DemanderAsync(serveur, "x" + i, "10.0.0.9")).Acceptee);
        Assert.Equal((false, MotDePasseOublie.MessageTropDeDemandes), await DemanderAsync(serveur, "y", "10.0.0.9"));
    }

    [Fact]
    public async Task Un_mot_de_passe_provisoire_ou_un_refus_sort_la_demande_de_la_liste()
    {
        using var serveur = Outils.CreerServeur();
        await Outils.InitialiserAsync(serveur);
        await DemanderAsync(serveur, "admin", "10.0.0.1");

        using (var scope = serveur.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ServiceMotDePasseOublie>();
            var demande = Assert.Single(await service.EnAttenteAsync());
            await service.MarquerTraiteesAsync(demande.IdUtilisateur, Guid.NewGuid());
            Assert.Empty(await service.EnAttenteAsync());
        }

        await DemanderAsync(serveur, "admin", "10.0.0.2"); // nouvelle demande, cette fois écartée
        using (var scope = serveur.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ServiceMotDePasseOublie>();
            var demande = Assert.Single(await service.EnAttenteAsync());
            Assert.Null(await service.RefuserAsync(demande.Id, Guid.NewGuid()));
            Assert.Empty(await service.EnAttenteAsync());
            Assert.NotNull(await service.RefuserAsync(demande.Id, Guid.NewGuid())); // plus en attente
        }
    }

    private static async Task<(bool Acceptee, string Message)> DemanderAsync(IServiceProvider serveur, string identifiant, string ip)
    {
        using var scope = serveur.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ServiceMotDePasseOublie>()
            .DemanderAsync(new DemandeMotDePasseOublie(identifiant, Guid.NewGuid(), "PC-TEST"), ip);
    }
}
