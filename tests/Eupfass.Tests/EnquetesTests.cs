using System.Text.Json;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Enquetes;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Modules.Prestations;
using Eupfass.Poste.Session;
using Eupfass.Poste.Synchro;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Modules.Site;
using Eupfass.Serveur.Synchro;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Eupfass.Tests;

/// <summary>Enquête communautaire : questionnaire, tirage reproductible, fiches, réponses, publication et anonymisation.</summary>
public class EnquetesTests
{
    private static readonly DateOnly Aujourdhui = new(2026, 12, 16);

    private static Facture FactureVerifiee(int nbValides, int nbEcartes = 0)
    {
        var f = new Facture { NumFacture = "F202610-ABC123", Periode = "2026-10", IdStructure = Guid.NewGuid(), Etat = EtatFacture.Verifiee };
        for (var i = 0; i < nbValides + nbEcartes; i++)
            f.Dossiers.Add(new Dossier { IdFacture = f.Id, NumDossier = $"D{i:000}", Etat = i < nbValides ? EtatDossier.Valide : EtatDossier.Ecarte });
        return f;
    }

    private static Questionnaire Publie()
    {
        var q = new Questionnaire();
        ReglesQuestionnaire.Appliquer(ReglesQuestionnaire.Exemple(q.Id), q);
        q.Statut = StatutQuestionnaire.Publie;
        return q;
    }

    [Fact]
    public void Le_tirage_est_reproductible_et_ne_prend_que_les_dossiers_valides()
    {
        var f = FactureVerifiee(40, nbEcartes: 5);
        var eligibles = ReglesEnquete.Eligibles(f);
        Assert.Equal(40, eligibles.Count);

        var a = ReglesEnquete.Tirer(eligibles, 30, 12345);
        var b = ReglesEnquete.Tirer(Enumerable.Reverse(eligibles), 30, 12345); // l'ordre d'arrivée ne compte pas
        Assert.Equal(a, b);
        Assert.Equal(30, a.Distinct().Count());
        Assert.NotEqual(a, ReglesEnquete.Tirer(eligibles, 30, 54321));
        Assert.Equal(40, ReglesEnquete.Tirer(eligibles, 500, 1).Count); // jamais plus que les éligibles

        var t = new TirageEchantillon(Guid.NewGuid(), f.Id, Guid.NewGuid(), 30, 12345, a);
        Assert.True(ReglesEnquete.TirageConforme(t, f));
        Assert.False(ReglesEnquete.TirageConforme(t with { DossiersTires = [.. a.Skip(1).Append(eligibles[0].Id)] }, f));
    }

    [Fact]
    public void Un_questionnaire_publie_ne_change_plus_et_un_choix_demande_deux_options()
    {
        var vide = new Questionnaire { Intitule = "Satisfaction" };
        Assert.Equal("Ajoutez au moins une question avant de publier.",
            ReglesQuestionnaire.RaisonRefusChangement(vide, new(vide.Id, ActionQuestionnaire.Publier)));

        var choix = new QuestionEnquete(Guid.NewGuid(), null, "Qui a payé ?", TypeQuestion.ChoixUnique, true, Options: ["Moi"]);
        Assert.Contains("au moins 2 options", ReglesQuestionnaire.Controler("Satisfaction", null, [choix]));

        var q = Publie();
        Assert.Contains("ne change plus", ReglesQuestionnaire.RaisonRefusSaisie(new(q.Id, "Autre", null, []), q));
        var copie = ReglesQuestionnaire.Dupliquer(q, Guid.NewGuid());
        Assert.Equal(ReglesQuestionnaire.Questions(q).Count, copie.Questions.Count);
        Assert.Empty(copie.Questions.Select(x => x.Id).Intersect(ReglesQuestionnaire.Questions(q).Select(x => x.Id)));
    }

    [Fact]
    public void Une_fiche_est_repondue_quand_les_questions_obligatoires_le_sont()
    {
        var q = Publie();
        var questions = ReglesQuestionnaire.Questions(q);
        var fiche = new FicheEnquete();
        var identite = new SaisieIdentite(fiche.Id, "Kabeya Mutombo", "F", null, 34, "Avenue du marché 12, Tshilenge", null, "+243 812 000 000");
        Assert.Null(ReglesEnquete.ControlerIdentite(identite, Aujourdhui));
        Assert.Contains("âge estimé", ReglesEnquete.ControlerIdentite(identite with { AgeEstime = null }, Aujourdhui));
        ReglesEnquete.Appliquer(fiche, identite, Aujourdhui);
        Assert.Equal((StatutFiche.Complete, "25-44 ans"), (fiche.Statut, fiche.TrancheAge));

        var partielles = new SaisieReponses(fiche.Id, new() { [questions[0].Id] = new("Oui") }, Aujourdhui);
        Assert.Null(ReglesEnquete.RaisonRefusReponses(fiche, questions, partielles, Aujourdhui));
        ReglesEnquete.Appliquer(fiche, questions, partielles, Aujourdhui);
        Assert.Equal(StatutFiche.Complete, fiche.Statut); // il manque des obligatoires

        var echelleHorsBornes = partielles with { Reponses = new() { [questions[1].Id] = new("9") } };
        Assert.Contains("entre 1 et 5", ReglesEnquete.RaisonRefusReponses(fiche, questions, echelleHorsBornes, Aujourdhui));

        ReglesEnquete.Appliquer(fiche, questions, Completes(fiche.Id, questions), Aujourdhui);
        Assert.Equal(StatutFiche.Repondue, fiche.Statut);
    }

    [Fact]
    public void On_anonymise_douze_mois_apres_la_cloture_et_les_reponses_restent()
    {
        var e = new Echantillon { Statut = StatutEchantillon.Cloture, DateCloture = new(2025, 12, 17) };
        var fiche = new FicheEnquete { NomPatient = "Kabeya", Sexe = "F", TrancheAge = "25-44 ans", Adresse = "Tshilenge", ReponsesJson = "{}" };
        var c = new ChangementEchantillon(e.Id, ActionEchantillon.Anonymiser);
        Assert.NotNull(ReglesEnquete.RaisonRefusChangement(e, c, Aujourdhui, false));
        Assert.Null(ReglesEnquete.RaisonRefusChangement(e, c, Aujourdhui.AddDays(1), false));

        ReglesEnquete.Appliquer(e, [fiche], c, Aujourdhui.AddDays(1));
        Assert.True(e.EstAnonymise);
        Assert.Equal((null, null, "F", "25-44 ans", "{}"), (fiche.NomPatient, fiche.Adresse, fiche.Sexe, fiche.TrancheAge, fiche.ReponsesJson));
        Assert.NotNull(ReglesEnquete.RaisonRefusChangement(e, new(e.Id, ActionEchantillon.Rouvrir, Motif: "Erreur de saisie"), Aujourdhui, false));
    }

    [Fact]
    public async Task Tirage_fiches_et_publication_de_bout_en_bout_avec_la_synchro()
    {
        using var serveur = SynchroTests.CreerServeur();
        var dbServeur = serveur.GetRequiredService<EupfassDbContext>();
        var facture = FactureVerifiee(40);
        dbServeur.Factures.Add(facture);
        await dbServeur.SaveChangesAsync();

        using var connexion = new SqliteConnection("Data Source=:memory:");
        await connexion.OpenAsync();
        using var poste = SynchroTests.CreerPoste(connexion, serveur.GetRequiredService<ServiceSynchro>());
        poste.GetRequiredService<SessionPoste>().Ouvrir(new UtilisateurConnecte(Guid.NewGuid(), "Chef de cellule", new HashSet<string>
        {
            CatalogueDroits.Verification.Acceder, CatalogueDroits.Enquete.GererQuestionnairesEnquete, CatalogueDroits.Enquete.PublierQuestionnaireEnquete, CatalogueDroits.Enquete.GenererFichesEnquete, CatalogueDroits.Enquete.ConfierEchantillonsOps, CatalogueDroits.Enquete.CloturerEnquete, CatalogueDroits.Enquete.AnonymiserEnquete, CatalogueDroits.Enquete.SaisirReponses, CatalogueDroits.Enquete.CorrigerIdentiteEnquete, CatalogueDroits.Enquete.PublierResultatsEnquete,
        }));
        var moteur = poste.GetRequiredService<MoteurSynchro>();
        await moteur.SynchroniserAsync();
        var enquetes = poste.GetRequiredService<ServiceEnquetesPoste>();

        // 1. Questionnaire (exemple) publié, puis tirage de 30 dossiers, hors ligne
        var idQ = Guid.NewGuid();
        Assert.Null(await enquetes.EnregistrerQuestionnaireAsync(ReglesQuestionnaire.Exemple(idQ)));
        Assert.Null(await enquetes.ChangerQuestionnaireAsync(new(idQ, ActionQuestionnaire.Publier)));
        Assert.Single(await enquetes.FacturesTirablesAsync());
        var (idEchantillon, refus) = await enquetes.TirerAsync(facture.Id, idQ, 30);
        Assert.Null(refus);
        Assert.Contains("déjà un échantillon", (await enquetes.TirerAsync(facture.Id, idQ, 30)).Refus);

        // 2. Le serveur refait le tirage et crée les MÊMES fiches (mêmes identifiants)
        var bilan = await moteur.SynchroniserAsync();
        Assert.Equal((3, 0), (bilan.Envoyees, bilan.Refusees));
        var fichesServeur = await dbServeur.FichesEnquete.Where(f => f.IdEchantillon == idEchantillon).OrderBy(f => f.Rang).ToListAsync();
        var fichesPoste = await poste.GetRequiredService<BaseLocale>().FichesEnquete.Where(f => f.IdEchantillon == idEchantillon).OrderBy(f => f.Rang).ToListAsync();
        Assert.Equal(30, fichesServeur.Count);
        Assert.Equal(fichesPoste.Select(f => f.Id), fichesServeur.Select(f => f.Id));

        // 3. 10 fiches complétées et répondues, clôture, publication
        var questions = ReglesQuestionnaire.Questions((await enquetes.QuestionnaireAsync(idQ))!);
        foreach (var f in fichesPoste.Take(10))
        {
            Assert.Null(await enquetes.SaisirIdentiteAsync(new(f.Id, "Patient " + f.Rang, f.Rang % 2 == 0 ? "M" : "F", null, 30, "Quartier 1", null, null)));
            Assert.Null(await enquetes.SaisirReponsesAsync(Completes(f.Id, questions)));
        }
        Assert.Contains("au moins 10", await enquetes.PublierResultatsAsync(new(idQ, true))); // pas encore clôturé
        Assert.Null(await enquetes.ChangerEchantillonAsync(new(idEchantillon!.Value, ActionEchantillon.Cloturer)));
        Assert.Null(await enquetes.PublierResultatsAsync(new(idQ, true)));
        bilan = await moteur.SynchroniserAsync();
        Assert.Equal((22, 0), (bilan.Envoyees, bilan.Refusees));

        // 4. Le site : un questionnaire publié, 10 fiches, et aucun texte libre
        var publics = await serveur.GetRequiredService<ServiceResultatsEnquete>().PublicsAsync();
        var r = Assert.Single(publics);
        Assert.Equal(10, r.NbFiches);
        Assert.All(r.Questions, q => Assert.Empty(q.Textes));
        Assert.Equal(10, r.Questions.Single(q => q.Question.Type == TypeQuestion.OuiNon).Repartition.Single(c => c.Libelle == "Oui").Nombre);
        Assert.DoesNotContain("Patient", JsonSerializer.Serialize(r.Questions));
    }

    [Fact]
    public async Task Le_serveur_refuse_un_tirage_qui_ne_correspond_pas_a_la_graine()
    {
        using var serveur = SynchroTests.CreerServeur();
        var db = serveur.GetRequiredService<EupfassDbContext>();
        var facture = FactureVerifiee(40);
        var q = Publie();
        db.AddRange(facture, q);
        await db.SaveChangesAsync();

        var juste = ReglesEnquete.Tirer(ReglesEnquete.Eligibles(facture), 5, 42);
        var choisis = ReglesEnquete.Eligibles(facture).Take(5).Select(d => d.Id).ToList(); // « mes » patients
        var operation = new OperationSynchro(Guid.NewGuid(), "ACHAT", OperationsEnquetes.TirerEchantillon, Guid.NewGuid(),
            JsonSerializer.Serialize(new TirageEchantillon(Guid.NewGuid(), facture.Id, q.Id, 5, 42, juste.SequenceEqual(choisis) ? [.. choisis.AsEnumerable().Reverse()] : choisis)),
            DateTime.UtcNow);
        var reponse = await serveur.GetRequiredService<ServiceSynchro>().EnvoyerAsync(new DemandeEnvoi([operation]), new Acteur(Guid.NewGuid(), _ => true));

        Assert.False(reponse.Resultats[0].Acceptee);
        Assert.Contains("ne correspond pas", reponse.Resultats[0].Message);
        Assert.Empty(db.Echantillons);
    }

    /// <summary>Une réponse valable à chaque question de l'exemple (« Oui », 4, première option, 1500, un texte).</summary>
    private static SaisieReponses Completes(Guid idFiche, List<QuestionEnquete> questions) => new(idFiche, questions.ToDictionary(q => q.Id, q => q.Type switch
    {
        TypeQuestion.OuiNon => new ReponseFiche("Oui"),
        TypeQuestion.Echelle => new ReponseFiche("4"),
        TypeQuestion.ChoixUnique => new ReponseFiche(null, [0]),
        TypeQuestion.Nombre => new ReponseFiche("1500"),
        _ => new ReponseFiche("Très bon accueil, merci Patient"),
    }), Aujourdhui);
}
