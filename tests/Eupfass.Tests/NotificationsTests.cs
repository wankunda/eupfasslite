using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Poste;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Notifications;
using Eupfass.Poste.Session;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

/// <summary>Le centre de notifications (repris de la Suite) et les rappels recalculés après la synchronisation.</summary>
public class NotificationsTests : IDisposable
{
    private readonly SqliteConnection _connexion = new("Data Source=:memory:");
    private readonly ServiceProvider _poste;
    private readonly BullesNotees _bulles = new();

    private sealed class BullesNotees : IBullesWindows
    {
        public List<string> Titres { get; } = [];
        public void Afficher(string titre, string texte) => Titres.Add(titre);
    }

    [Fact]
    public async Task Les_rappels_vont_aussi_en_bulle_Windows_sauf_si_on_les_coupe()
    {
        Connecter();
        await Centre.NotifierAsync(NiveauNotification.Info, "Info", "pas de bulle");
        await Centre.NotifierAsync(NiveauNotification.Rappel, "Rappel", "bulle");

        var reglages = _poste.GetRequiredService<StockageParametresLocaux>();
        var p = reglages.Lire();
        p.BullesWindows = false;
        reglages.Enregistrer(p);
        await Centre.NotifierAsync(NiveauNotification.Alerte, "Alerte", "coupée");

        Assert.Equal(["Rappel"], _bulles.Titres);
    }

    public NotificationsTests()
    {
        _connexion.Open();
        var services = new ServiceCollection();
        services.AddDbContext<BaseLocale>(o => o.UseSqlite(_connexion));
        services.AddSingleton<IBullesWindows>(_bulles);
        services.AddEupfassPosteSansBase();
        _poste = services.BuildServiceProvider();
        _poste.GetRequiredService<BaseLocale>().Database.Migrate();
    }

    public void Dispose()
    {
        _poste.Dispose();
        _connexion.Dispose();
    }

    private CentreNotifications Centre => _poste.GetRequiredService<CentreNotifications>();

    private Guid Connecter(params string[] permissions)
    {
        var id = Guid.NewGuid();
        _poste.GetRequiredService<SessionPoste>().Ouvrir(new UtilisateurConnecte(id, "Agent", permissions.ToHashSet()));
        return id;
    }

    [Fact]
    public async Task Une_meme_cle_regroupe_les_evenements_tant_que_la_notification_n_est_pas_lue()
    {
        Connecter();
        NotificationLocale? annoncee = null;
        Centre.NotificationAjoutee += n => annoncee = n;

        await Centre.NotifierAsync(NiveauNotification.Alerte, "Modifications refusées", "1 refusée", cleRegroupement: "refus");
        await Centre.NotifierAsync(NiveauNotification.Alerte, "Modifications refusées", "2 refusées", cleRegroupement: "refus");

        var liste = await Centre.ListerAsync();
        Assert.Single(liste);
        Assert.Equal(2, liste[0].Nombre);
        Assert.Equal(2, annoncee?.Nombre);

        await Centre.MarquerToutesLuesAsync();
        Assert.Equal(0, await Centre.CompterNonLuesAsync());
        await Centre.NotifierAsync(NiveauNotification.Alerte, "Modifications refusées", "1 refusée", cleRegroupement: "refus");
        Assert.Equal(2, (await Centre.ListerAsync()).Count); // une nouvelle, l'ancienne étant lue
        Assert.Equal(1, await Centre.SupprimerLuesAsync());
    }

    [Fact]
    public async Task Chaque_compte_du_poste_ne_voit_que_ses_notifications()
    {
        Connecter();
        await Centre.NotifierAsync(NiveauNotification.Info, "Pour le premier", "...");

        Connecter(); // un autre compte sur le même poste
        Assert.Empty(await Centre.ListerAsync());
        Assert.Equal(0, await Centre.CompterNonLuesAsync());
    }

    [Fact]
    public async Task Un_rappel_n_est_publie_qu_une_fois_meme_apres_lecture()
    {
        Connecter();
        Assert.True(await Centre.NotifierUneFoisAsync("cle", NiveauNotification.Rappel, "Titre", "Message", "ACHAT"));
        await Centre.MarquerToutesLuesAsync();
        Assert.False(await Centre.NotifierUneFoisAsync("cle", NiveauNotification.Rappel, "Titre", "Message", "ACHAT"));
    }

    [Fact]
    public async Task Le_verificateur_est_prevenu_d_une_facture_affectee_et_le_valideur_d_une_facture_verifiee()
    {
        var verificateur = Guid.NewGuid();
        var db = _poste.GetRequiredService<BaseLocale>();
        db.Factures.Add(new Facture { NumFacture = "F1", Periode = "2026-11", Etat = EtatFacture.Affectee, IdVerificateur = verificateur });
        db.Factures.Add(new Facture { NumFacture = "F2", Periode = "2026-11", Etat = EtatFacture.Verifiee, IdVerificateur = verificateur,
            DateVerification = DateTime.UtcNow.AddDays(-1) });
        db.Factures.Add(new Facture { NumFacture = "F3", Periode = "2026-01", Etat = EtatFacture.Verifiee, IdVerificateur = verificateur,
            DateVerification = DateTime.UtcNow.AddDays(-60) }); // trop ancienne : pas de rappel
        await db.SaveChangesAsync();

        // Le vérificateur
        _poste.GetRequiredService<SessionPoste>().Ouvrir(new UtilisateurConnecte(verificateur, "Vérificateur", new HashSet<string>()));
        await VerifierRappelsAsync();
        await VerifierRappelsAsync(); // recalculé à chaque synchronisation : toujours une seule notification
        var pourVerificateur = await Centre.ListerAsync();
        Assert.Equal("Facture affectée", Assert.Single(pourVerificateur).Titre);

        // Celui qui valide
        Connecter(CatalogueDroits.Validation.ValiderFacture);
        await VerifierRappelsAsync();
        var pourValideur = await Centre.ListerAsync();
        Assert.Contains("F2", Assert.Single(pourValideur).Message);
    }

    private async Task VerifierRappelsAsync()
    {
        using var scope = _poste.CreateScope();
        await scope.ServiceProvider.GetRequiredService<RappelsPoste>().VerifierAsync();
    }
}
