using Eupfass.Poste.Session;

namespace Eupfass.Tests;

public class SessionTests
{
    [Fact]
    public async Task La_connexion_de_developpement_refuse_tout_autre_identifiant_que_dev()
    {
        var auth = new AuthentificationDeveloppement();

        Assert.Null((await auth.ConnecterAsync("admin", "x")).Utilisateur);
        Assert.NotNull((await auth.ConnecterAsync("dev", "x")).Utilisateur);
    }

    [Fact]
    public async Task Sans_serveur_branche_la_connexion_est_refusee()
    {
        var resultat = await new AuthentificationNonBranchee().ConnecterAsync("dev", "x");
        Assert.Null(resultat.Utilisateur);
        Assert.NotNull(resultat.Erreur);
    }

    [Fact]
    public void La_session_previent_les_ecrans_et_oublie_tout_a_la_deconnexion()
    {
        var session = new SessionPoste();
        var notifications = 0;
        session.AChange += () => notifications++;

        session.Ouvrir(new UtilisateurConnecte(Guid.NewGuid(), "Agent", new HashSet<string> { "PRES.Acceder" }));
        Assert.True(session.APermission("PRES.Acceder"));
        Assert.False(session.APermission("ADMIN.Acceder"));

        session.Fermer();
        Assert.False(session.EstConnecte);
        Assert.False(session.APermission("PRES.Acceder"));
        Assert.Equal(2, notifications);
    }
}
