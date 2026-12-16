using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Plaintes;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Modules.Prestations;
using Eupfass.Poste.Session;
using Eupfass.Poste.Synchro;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Modules.Prestations;
using Eupfass.Serveur.Synchro;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

/// <summary>Registre des plaintes : dépôt sur le site, code de suivi, traitement hors ligne.</summary>
public class PlaintesTests
{
    private static readonly DateOnly Aujourdhui = new(2026, 12, 15);

    private static DepotPlaintePublique Depot() => new()
    {
        Categorie = CategoriePlainte.FacturationPaiement, TypePlaignant = TypePlaignant.Usager, Entite = "HGR Kansele",
        Description = "On m'a fait payer une consultation qui devait être gratuite.", Contact = "+243 812 000 000",
    };

    [Fact]
    public void Un_depot_demande_une_description_une_entite_et_un_contact_sauf_anonymat()
    {
        Assert.Null(ReglesPlaintes.RaisonRefusDepot(Depot(), false));
        var court = Depot(); court.Description = "Trop court";
        Assert.NotNull(ReglesPlaintes.RaisonRefusDepot(court, false));
        var sansContact = Depot(); sansContact.Contact = null;
        Assert.NotNull(ReglesPlaintes.RaisonRefusDepot(sansContact, false));
        sansContact.Anonyme = true;
        Assert.Null(ReglesPlaintes.RaisonRefusDepot(sansContact, false));
        var structure = Depot(); structure.TypePlaignant = TypePlaignant.Structure; structure.IdStructure = Guid.NewGuid();
        Assert.NotNull(ReglesPlaintes.RaisonRefusDepot(structure, structureExiste: false));
    }

    [Fact]
    public void Une_plainte_anonyme_ne_garde_ni_nom_ni_contact_et_le_code_n_est_garde_qu_en_empreinte()
    {
        var d = Depot(); d.Anonyme = true; d.Nom = "Awa";
        var p = ReglesPlaintes.Creer(d, "ABCDE-FGHJK", Aujourdhui);

        Assert.Equal((TypePlaignant.Anonyme, (string?)null, (string?)null), (p.TypePlaignant, p.NomPlaignant, p.ContactPlaignant));
        Assert.Equal(new DateOnly(2026, 12, 30), p.DateLimiteReponse);
        Assert.DoesNotContain("ABCDE", p.CodeSuiviEmpreinte);
        Assert.True(ReglesPlaintes.CodeValide(p, "abcde fghjk")); // tirets, espaces et minuscules ne comptent pas
        Assert.False(ReglesPlaintes.CodeValide(p, "ABCDE-FGHJL"));
    }

    [Fact]
    public void Les_numeros_se_suivent_par_annee()
    {
        Assert.Equal("PL-2026-001", ReglesPlaintes.NumeroSuivant([], 2026));
        Assert.Equal("PL-2026-013", ReglesPlaintes.NumeroSuivant(["PL-2026-012", "PL-2025-099", "PL-2026-003"], 2026));
    }

    [Fact]
    public void Le_circuit_demande_un_motif_pour_annuler_escalader_ou_rouvrir()
    {
        var p = ReglesPlaintes.Creer(Depot(), "X", Aujourdhui);
        ChangementStatutPlainte Vers(StatutPlainte s, string? motif = null, string? reponse = null) => new(p.Id, s, motif, null, null, reponse, null);

        Assert.NotNull(ReglesPlaintes.RaisonRefusChangement(p, Vers(StatutPlainte.Annulee), Aujourdhui));
        Assert.NotNull(ReglesPlaintes.RaisonRefusChangement(p, Vers(StatutPlainte.Cloturee), Aujourdhui)); // pas encore de réponse
        Assert.NotNull(ReglesPlaintes.RaisonRefusChangement(p, Vers(StatutPlainte.ReponseDonnee), Aujourdhui)); // réponse vide
        ReglesPlaintes.Appliquer(p, Vers(StatutPlainte.ReponseDonnee, reponse: "Le montant vous sera remboursé."), Aujourdhui);
        Assert.Equal(Aujourdhui, p.DateReponse);
        Assert.NotNull(ReglesPlaintes.RaisonRefusChangement(p, Vers(StatutPlainte.EnCours), Aujourdhui)); // recours sans motif
        Assert.Null(ReglesPlaintes.RaisonRefusChangement(p, Vers(StatutPlainte.EnCours, motif: "Pas remboursé"), Aujourdhui));
    }

    [Fact]
    public void Le_suivi_public_ne_montre_jamais_la_decision_interne()
    {
        var p = ReglesPlaintes.Creer(Depot(), "X", Aujourdhui);
        p.Numero = "PL-2026-001";
        ReglesPlaintes.Appliquer(p, new ChangementStatutPlainte(p.Id, StatutPlainte.Escaladee, "Direction", null, null, null, null), Aujourdhui);
        Assert.Equal("En cours de traitement", ReglesPlaintes.Suivi(p).Statut);
        ReglesPlaintes.Appliquer(p, new ChangementStatutPlainte(p.Id, StatutPlainte.ReponseDonnee, null, null, "Sanction de l'agent", "Remboursé", null), Aujourdhui);
        var suivi = ReglesPlaintes.Suivi(p);
        Assert.Equal("Remboursé", suivi.Reponse);
        Assert.DoesNotContain("Sanction", suivi.ToString());
    }

    [Fact]
    public void Hors_delai_sans_reponse_apres_la_date_limite()
    {
        var p = ReglesPlaintes.Creer(Depot(), "X", new DateOnly(2026, 11, 1));
        Assert.True(ReglesPlaintes.HorsDelai(p, Aujourdhui));
        p.Statut = StatutPlainte.Annulee;
        Assert.False(ReglesPlaintes.HorsDelai(p, Aujourdhui));
    }

    [Fact]
    public async Task Une_plainte_du_site_est_traitee_hors_ligne_et_le_plaignant_voit_la_reponse()
    {
        using var serveur = SynchroTests.CreerServeur();
        var dbServeur = serveur.GetRequiredService<EupfassDbContext>();
        var site = serveur.GetRequiredService<ServicePlaintesPubliques>();
        var (accuse, refus) = await site.DeposerAsync(Depot());
        Assert.Null(refus);
        Assert.StartsWith($"PL-{DateTime.Today.Year}-001", accuse!.Numero);

        using var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        using var poste = SynchroTests.CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        var moteur = poste.GetRequiredService<MoteurSynchro>();
        await moteur.SynchroniserAsync();
        poste.GetRequiredService<SessionPoste>().Ouvrir(new UtilisateurConnecte(Guid.NewGuid(), "Agent",
            new HashSet<string> { CatalogueDroits.Verification.Acceder, CatalogueDroits.Registres.TraiterPlainte, CatalogueDroits.Registres.SaisirPlainte, CatalogueDroits.Registres.ConsulterPlaintes }));
        var plaintes = poste.GetRequiredService<ServicePlaintesPoste>();

        var recue = Assert.Single(await plaintes.ListerAsync());
        Assert.Null(await plaintes.ChangerStatutAsync(new(recue.Id, StatutPlainte.ReponseDonnee, null, null, "Rappel à l'ordre", "Vous serez remboursé.", null)));
        // Une plainte saisie au téléphone : son numéro vient du serveur
        Assert.Null(await plaintes.EnregistrerAsync(new SaisiePlainte(Guid.NewGuid(), plaintes.Aujourdhui, CanalPlainte.Telephone, CategoriePlainte.QualiteSoins,
            TypePlaignant.Usager, GravitePlainte.Moyenne, null, "CS Bonzola", null, "Attente de six heures aux urgences.", false, "Jean", "0812", null)));
        // Une plainte EAS/HS est refusée sans la permission dédiée
        Assert.NotNull(await plaintes.EnregistrerAsync(new SaisiePlainte(Guid.NewGuid(), plaintes.Aujourdhui, CanalPlainte.Telephone, CategoriePlainte.EasHs,
            TypePlaignant.Usager, GravitePlainte.Elevee, null, "CS", null, "Faits graves signalés par téléphone.", true, null, null, null)));

        var bilan = await moteur.SynchroniserAsync();

        Assert.Equal(2, bilan.Envoyees);
        dbServeur.ChangeTracker.Clear();
        Assert.Equal(["PL-" + DateTime.Today.Year + "-001", "PL-" + DateTime.Today.Year + "-002"],
            await dbServeur.Plaintes.OrderBy(p => p.Numero).Select(p => p.Numero).ToListAsync());
        Assert.Equal(2, (await plaintes.ListerAsync()).Count(p => p.Numero != ""));
        var suivi = await site.SuivreAsync(accuse.Numero, accuse.CodeSuivi);
        Assert.Equal(("Réponse donnée", "Vous serez remboursé."), (suivi!.Statut, suivi.Reponse));
        Assert.Null(await site.SuivreAsync(accuse.Numero, "AAAAA-BBBBB"));
    }
}
