using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Factures;

namespace Eupfass.Tests;

/// <summary>
/// Un test suit toujours le même plan, « Préparer / Agir / Vérifier » :
/// on fabrique une facture, on appelle la règle, on compare le résultat attendu.
/// </summary>
public class ReglesFacturesTests
{
    private static readonly Guid Verificateur = Guid.NewGuid();

    /// <summary>Un acteur qui n'a QUE les permissions données.</summary>
    private static Acteur Avec(Guid id, params string[] permissions) => new(id, permissions.Contains);

    private static readonly Acteur LeVerificateur = Avec(Verificateur, CatalogueDroits.Verification.ConsulterMesFactures,
        CatalogueDroits.Verification.ValiderDossier, CatalogueDroits.Verification.EcarterDossier, CatalogueDroits.Verification.AjournerDossier, CatalogueDroits.Verification.PasserVerifiee);
    private static readonly Acteur DataManager = Avec(Guid.NewGuid(), CatalogueDroits.Validation.ModifierDossierVerifie,
        CatalogueDroits.Validation.ValiderFacture, CatalogueDroits.Validation.RenvoyerVerification, CatalogueDroits.Validation.AnnulerValidationFacture);

    /// <summary>Une facture du vérificateur, avec des dossiers d'un jour (= 1 épisode chacun).</summary>
    private static Facture FactureAvec(EtatFacture etat, params (decimal Tp, EtatDossier Etat)[] dossiers) => new()
    {
        Etat = etat,
        IdVerificateur = Verificateur,
        Dossiers = dossiers.Select(d => new Dossier
        {
            Tp = d.Tp, Etat = d.Etat, DateEntree = new DateTime(2026, 9, 1), DateSortie = new DateTime(2026, 9, 2),
        }).ToList(),
    };

    // ---------------- Épisodes et montants ----------------

    [Theory]
    [InlineData(0, 1)]
    [InlineData(21, 1)]
    [InlineData(22, 2)]
    [InlineData(43, 3)]
    public void Un_sejour_compte_un_episode_par_tranche_de_21_jours(int jours, int episodes)
    {
        var entree = new DateTime(2026, 9, 1);
        Assert.Equal(episodes, ReglesFactures.NombreEpisodes(entree, entree.AddDays(jours)));
    }

    [Fact]
    public void Les_montants_comptent_les_dossiers_valides_et_ajournes()
    {
        var facture = FactureAvec(EtatFacture.Ouverte, (100m, EtatDossier.Valide), (50m, EtatDossier.Ecarte), (30m, EtatDossier.Ajourne), (7m, EtatDossier.Declare));
        facture.AvancePayee = 20m;

        var montants = ReglesFactures.CalculerMontants(facture, tauxFondsEquiteActuel: 10m);

        Assert.Equal(130m, montants.TotalValide);
        Assert.Equal(13m, montants.FondsEquite);
        Assert.Equal(123m, montants.Solde); // 130 + 13 − 20
    }

    [Fact]
    public void Le_fonds_d_equite_est_arrondi_au_centime()
    {
        var facture = FactureAvec(EtatFacture.Ouverte, (33.33m, EtatDossier.Valide));

        var montants = ReglesFactures.CalculerMontants(facture, tauxFondsEquiteActuel: 7.5m);

        Assert.Equal(2.50m, montants.FondsEquite); // 2,49975 arrondi à 2,50
    }

    [Fact]
    public void La_validation_fige_les_montants_et_son_annulation_les_libere()
    {
        var facture = FactureAvec(EtatFacture.Verifiee, (100m, EtatDossier.Valide));

        ReglesFactures.AppliquerTransition(facture, EtatFacture.Validee, 10m, DateTime.UtcNow);
        var apresChangementDeTaux = ReglesFactures.CalculerMontants(facture, tauxFondsEquiteActuel: 50m);
        Assert.Equal(10m, apresChangementDeTaux.FondsEquite); // le nouveau taux n'a pas d'effet

        ReglesFactures.AppliquerTransition(facture, EtatFacture.Verifiee, 50m, DateTime.UtcNow);
        Assert.Null(facture.TotalValideFige);
        Assert.Equal(50m, ReglesFactures.CalculerMontants(facture, 50m).FondsEquite);
    }

    // ---------------- Affectation, ouverture, décisions ----------------

    [Fact]
    public void Seul_le_verificateur_affecte_ouvre_la_facture()
    {
        var facture = FactureAvec(EtatFacture.Affectee);
        Assert.Null(ReglesFactures.RaisonRefusOuverture(facture, LeVerificateur));
        Assert.NotNull(ReglesFactures.RaisonRefusOuverture(facture, Avec(Guid.NewGuid(), CatalogueDroits.Verification.ValiderDossier)));
    }

    [Fact]
    public void Une_facture_verifiee_ne_se_reaffecte_plus()
    {
        Assert.Null(ReglesFactures.RaisonRefusAffectation(FactureAvec(EtatFacture.Ouverte)));
        Assert.NotNull(ReglesFactures.RaisonRefusAffectation(FactureAvec(EtatFacture.Verifiee)));
    }

    [Theory] // un même test, lancé avec plusieurs jeux de données
    [InlineData(DecisionDossier.Ecarter, null, false)]
    [InlineData(DecisionDossier.Ecarter, "Doublon", true)]
    [InlineData(DecisionDossier.Ajourner, null, true)]
    [InlineData(DecisionDossier.Valider, null, true)]
    public void Ecarter_demande_un_motif(DecisionDossier decision, string? motif, bool permis)
    {
        var facture = FactureAvec(EtatFacture.Ouverte, (10m, EtatDossier.Declare));
        var refus = ReglesFactures.RaisonRefusDecision(facture, facture.Dossiers[0], decision, motif, LeVerificateur);
        Assert.Equal(permis, refus is null);
    }

    [Fact]
    public void Le_verificateur_ne_revient_pas_sur_un_dossier_valide_mais_le_data_manager_oui()
    {
        var ouverte = FactureAvec(EtatFacture.Ouverte, (10m, EtatDossier.Valide));
        Assert.NotNull(ReglesFactures.RaisonRefusDecision(ouverte, ouverte.Dossiers[0], DecisionDossier.Ajourner, null, LeVerificateur));

        var verifiee = FactureAvec(EtatFacture.Verifiee, (10m, EtatDossier.Valide));
        Assert.NotNull(ReglesFactures.RaisonRefusDecision(verifiee, verifiee.Dossiers[0], DecisionDossier.Ajourner, null, LeVerificateur));
        Assert.Null(ReglesFactures.RaisonRefusDecision(verifiee, verifiee.Dossiers[0], DecisionDossier.Ajourner, null, DataManager));
    }

    [Fact]
    public void Un_autre_verificateur_ne_decide_pas()
    {
        var facture = FactureAvec(EtatFacture.Ouverte, (10m, EtatDossier.Declare));
        var autre = Avec(Guid.NewGuid(), CatalogueDroits.Verification.ValiderDossier);
        Assert.NotNull(ReglesFactures.RaisonRefusDecision(facture, facture.Dossiers[0], DecisionDossier.Valider, null, autre));
    }

    // ---------------- Changements d'état ----------------

    [Fact]
    public void Une_facture_ne_passe_verifiee_que_si_tous_les_dossiers_sont_decides()
    {
        Assert.NotNull(ReglesFactures.RaisonRefusTransition(
            FactureAvec(EtatFacture.Ouverte, (10m, EtatDossier.Valide), (10m, EtatDossier.Declare)), EtatFacture.Verifiee, LeVerificateur));
        Assert.Null(ReglesFactures.RaisonRefusTransition(
            FactureAvec(EtatFacture.Ouverte, (10m, EtatDossier.Valide), (10m, EtatDossier.Ajourne)), EtatFacture.Verifiee, LeVerificateur));
    }

    [Fact]
    public void Chaque_passage_demande_sa_permission()
    {
        var verifiee = FactureAvec(EtatFacture.Verifiee, (10m, EtatDossier.Valide));
        Assert.NotNull(ReglesFactures.RaisonRefusTransition(verifiee, EtatFacture.Validee, LeVerificateur));
        Assert.Null(ReglesFactures.RaisonRefusTransition(verifiee, EtatFacture.Validee, DataManager));
        Assert.Null(ReglesFactures.RaisonRefusTransition(verifiee, EtatFacture.Ouverte, DataManager));
        Assert.NotNull(ReglesFactures.RaisonRefusTransition(verifiee, EtatFacture.Payee, DataManager)); // passe par le paiement
    }

    // ---------------- Avance et paiement ----------------

    [Fact]
    public void L_avance_ne_change_plus_apres_la_validation()
    {
        Assert.Null(ReglesFactures.RaisonRefusAvance(FactureAvec(EtatFacture.Verifiee), 10m));
        Assert.NotNull(ReglesFactures.RaisonRefusAvance(FactureAvec(EtatFacture.Verifiee), -1m));
        Assert.NotNull(ReglesFactures.RaisonRefusAvance(FactureAvec(EtatFacture.Validee), 10m));
    }

    [Fact]
    public void Seule_une_facture_validee_peut_passer_payee_dans_la_limite_du_solde()
    {
        var date = new DateOnly(2026, 12, 15);
        Assert.NotNull(ReglesFactures.RaisonRefusPaiement(FactureAvec(EtatFacture.Verifiee), 100m, date, solde: 100m));
        Assert.Null(ReglesFactures.RaisonRefusPaiement(FactureAvec(EtatFacture.Validee), 100m, date, solde: 100m));
        Assert.NotNull(ReglesFactures.RaisonRefusPaiement(FactureAvec(EtatFacture.Validee), 101m, date, solde: 100m));
        Assert.NotNull(ReglesFactures.RaisonRefusPaiement(FactureAvec(EtatFacture.Validee), 100m, null, solde: 100m));
    }
}
