using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Missions;
using Eupfass.Domaine.Prestations.Plaintes;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Modules.Prestations;
using Eupfass.Poste.Session;
using Eupfass.Serveur.Synchro;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

/// <summary>Les chiffres du tableau de bord Achat de prestations, comptés sur le poste.</summary>
public class TableauxDeBordTests
{
    [Fact]
    public async Task Le_tableau_de_bord_achat_compte_ce_qui_reste_a_faire()
    {
        using var serveur = Outils.CreerServeur();
        using var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        using var poste = SynchroTests.CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        var moi = Guid.NewGuid();
        poste.GetRequiredService<SessionPoste>().Ouvrir(new UtilisateurConnecte(moi, "Vérificateur", new HashSet<string> { CatalogueDroits.Verification.Acceder }));
        var tableau = poste.GetRequiredService<TableauDeBordAchatPoste>();
        var aujourdhui = tableau.Aujourdhui;

        Facture F(EtatFacture etat, Guid? verificateur = null, params EtatDossier[] dossiers)
        {
            var f = new Facture { NumFacture = $"F{Guid.NewGuid():N}"[..8], Periode = "2026-11", Etat = etat, IdVerificateur = verificateur };
            f.Dossiers.AddRange(dossiers.Select((d, i) => new Dossier { IdFacture = f.Id, NumDossier = $"D{i}", Service = "Maternité", Etat = d }));
            return f;
        }
        var db = poste.GetRequiredService<BaseLocale>();
        db.AddRange(
            F(EtatFacture.Ouverte, moi, EtatDossier.Declare, EtatDossier.Declare, EtatDossier.Valide),
            F(EtatFacture.Affectee, Guid.NewGuid(), EtatDossier.Ajourne),
            F(EtatFacture.Normal),
            F(EtatFacture.Verifiee),
            new Facture { NumFacture = "PAYEE", Periode = "2026-11", Etat = EtatFacture.Payee, DatePaiement = aujourdhui },
            new Mission { Objet = "Kasaï", Statut = StatutMission.Soumise, DateDebut = aujourdhui, DateFin = aujourdhui },
            new Mission { Objet = "Kwilu", Statut = StatutMission.Approuvee, DateDebut = aujourdhui.AddDays(-10), DateFin = aujourdhui.AddDays(-3) },
            new Plainte { Numero = "PL-2026-001", Statut = StatutPlainte.Recue, DateReception = aujourdhui.AddDays(-20), DateLimiteReponse = aujourdhui.AddDays(-5) },
            new Plainte { Numero = "PL-2026-002", Statut = StatutPlainte.Cloturee, DateReception = aujourdhui.AddDays(-20), DateLimiteReponse = aujourdhui.AddDays(-5) });
        await db.SaveChangesAsync();

        var t = await tableau.CalculerAsync();
        Assert.Equal((1, 2), (t.MesFactures, t.MesDossiersAVerifier));
        Assert.Equal((1, 2, 1), (t.FacturesAAffecter, t.FacturesEnVerification, t.DossiersAjournes));
        Assert.Equal((1, 0, 1), (t.FacturesAValider, t.FacturesAPayer, t.FacturesPayeesCeMois));
        Assert.Equal((1, 1), (t.MissionsAApprouver, t.ComptesRendusEnRetard));
        Assert.Equal((1, 1), (t.PlaintesOuvertes, t.PlaintesHorsDelai)); // la plainte clôturée ne compte pas
    }
}
