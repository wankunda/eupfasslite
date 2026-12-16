using Eupfass.Domaine.Connexion;
using Eupfass.Serveur.Connexion;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

/// <summary>« Mon profil » côté serveur : coordonnées, changement de mot de passe et « Mes appareils ».</summary>
public class ProfilTests
{
    private static readonly Guid PosteA = Guid.NewGuid(), PosteB = Guid.NewGuid();

    [Fact]
    public async Task Le_profil_montre_le_compte_et_les_coordonnees_sont_verifiees()
    {
        using var serveur = Outils.CreerServeur();
        await Outils.InitialiserAsync(serveur);
        var id = (await ConnecterAsync(serveur, PosteA)).IdUtilisateur;

        using var scope = serveur.CreateScope();
        var profil = scope.ServiceProvider.GetRequiredService<ServiceProfil>();
        Assert.Equal("admin", (await profil.LireAsync(id))!.Identifiant);

        var (_, erreur) = await profil.ModifierCoordonneesAsync(id, new CoordonneesProfil("pas-une-adresse", null));
        Assert.NotNull(erreur);

        var (apres, ok) = await profil.ModifierCoordonneesAsync(id, new CoordonneesProfil(" a@b.org ", "+243 81 000 00 00"));
        Assert.Null(ok);
        Assert.Equal("a@b.org", apres!.Email);
        Assert.Equal("+243 81 000 00 00", apres.Telephone);
    }

    [Fact]
    public async Task Retirer_un_autre_poste_l_empeche_de_se_reconnecter_mais_pas_le_poste_courant()
    {
        using var serveur = Outils.CreerServeur();
        await Outils.InitialiserAsync(serveur);
        await ConnecterAsync(serveur, PosteA);
        var surB = await ConnecterAsync(serveur, PosteB);

        using (var scope = serveur.CreateScope())
        {
            var profil = scope.ServiceProvider.GetRequiredService<ServiceProfil>();
            var postes = await profil.PostesAsync(surB.IdUtilisateur, PosteB);
            Assert.Equal(2, postes.Count);
            Assert.True(postes[0].EstCePoste); // le poste courant d'abord
            Assert.All(postes, p => Assert.True(p.EstActif));

            Assert.NotNull(await profil.RetirerPosteAsync(surB.IdUtilisateur, PosteB, PosteB)); // pas le poste où l'on est
            Assert.Null(await profil.RetirerPosteAsync(surB.IdUtilisateur, PosteA, PosteB));
            Assert.False((await profil.PostesAsync(surB.IdUtilisateur, PosteB)).Single(p => p.IdPoste == PosteA).EstActif);
        }
    }

    [Fact]
    public async Task Changer_son_mot_de_passe_sans_deconnecter_les_autres_postes_les_laisse_actifs()
    {
        using var serveur = Outils.CreerServeur();
        await Outils.InitialiserAsync(serveur);
        await ConnecterAsync(serveur, PosteA);
        var surB = await ConnecterAsync(serveur, PosteB);

        using var scope = serveur.CreateScope();
        var connexion = scope.ServiceProvider.GetRequiredService<ServiceConnexion>();
        var profil = scope.ServiceProvider.GetRequiredService<ServiceProfil>();

        var r = await connexion.ChangerMotDePasseAsync(surB.IdUtilisateur, PosteB, new DemandeChangementMotDePasse("MotDePasse1", "Nouveau123", false));
        Assert.NotNull(r.Reponse);
        Assert.All(await profil.PostesAsync(surB.IdUtilisateur, PosteB), p => Assert.True(p.EstActif));

        r = await connexion.ChangerMotDePasseAsync(surB.IdUtilisateur, PosteB, new DemandeChangementMotDePasse("Nouveau123", "Encore1234", true));
        Assert.NotNull(r.Reponse);
        var postes = await profil.PostesAsync(surB.IdUtilisateur, PosteB);
        Assert.True(postes.Single(p => p.IdPoste == PosteB).EstActif);  // nouveau jeton pour ce poste
        Assert.False(postes.Single(p => p.IdPoste == PosteA).EstActif); // l'autre poste devra se reconnecter
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData("nom@domaine.org", "+243 (0) 81-000", true)]
    [InlineData("nom@domaine", null, false)]
    [InlineData(null, "abc", false)]
    public void Les_regles_des_coordonnees(string? email, string? telephone, bool acceptees) =>
        Assert.Equal(acceptees, ReglesProfil.Probleme(new CoordonneesProfil(email, telephone)) is null);

    private static async Task<ReponseConnexion> ConnecterAsync(IServiceProvider serveur, Guid poste)
    {
        using var scope = serveur.CreateScope();
        var r = await scope.ServiceProvider.GetRequiredService<ServiceConnexion>()
            .ConnecterAsync(new DemandeConnexion("admin", "MotDePasse1", poste, "PC-" + poste.ToString()[..4]));
        return r.Reponse!;
    }
}
