using Eupfass.Domaine.Prestations.Factures;

namespace Eupfass.Tests;

/// <summary>
/// Un test suit toujours le même plan, « Préparer / Agir / Vérifier » :
/// on fabrique une facture, on appelle la règle, on compare le résultat attendu.
/// </summary>
public class ReglesFacturesTests
{
    private static Facture FactureAvec(params (decimal Tp, EtatDossier Etat)[] dossiers) => new()
    {
        Dossiers = dossiers.Select(d => new Dossier { MontantTp = d.Tp, Etat = d.Etat }).ToList(),
    };

    [Fact]
    public void Les_montants_ne_comptent_que_les_dossiers_valides()
    {
        var facture = FactureAvec((100m, EtatDossier.Valide), (50m, EtatDossier.Ecarte), (30m, EtatDossier.Valide));
        facture.AvancePayee = 20m;

        var montants = ReglesFactures.CalculerMontants(facture, tauxFondsEquite: 10m);

        Assert.Equal(130m, montants.TotalValide);
        Assert.Equal(13m, montants.FondsEquite);
        Assert.Equal(123m, montants.SoldeAPayer); // 130 + 13 − 20
    }

    [Fact]
    public void Le_fonds_d_equite_est_arrondi_au_centime()
    {
        var facture = FactureAvec((33.33m, EtatDossier.Valide));

        var montants = ReglesFactures.CalculerMontants(facture, tauxFondsEquite: 7.5m);

        Assert.Equal(2.50m, montants.FondsEquite); // 2,49975 arrondi à 2,50
    }

    [Fact]
    public void Une_facture_ne_passe_verifiee_que_si_tous_les_dossiers_sont_decides()
    {
        Assert.False(ReglesFactures.PeutPasserVerifiee(FactureAvec((10m, EtatDossier.Valide), (10m, EtatDossier.Declare))));
        Assert.True(ReglesFactures.PeutPasserVerifiee(FactureAvec((10m, EtatDossier.Valide), (10m, EtatDossier.Ajourne))));
    }

    [Fact]
    public void Seule_une_facture_validee_peut_passer_payee()
    {
        var date = new DateOnly(2026, 12, 15);
        Assert.NotNull(ReglesFactures.RaisonRefusPaiement(new Facture { Etat = EtatFacture.Verifiee }, 100m, date));
        Assert.Null(ReglesFactures.RaisonRefusPaiement(new Facture { Etat = EtatFacture.Validee }, 100m, date));
    }

    [Theory] // un même test, lancé avec plusieurs jeux de données
    [InlineData(EtatDossier.Ecarte, null, false)]
    [InlineData(EtatDossier.Ecarte, "Doublon", true)]
    [InlineData(EtatDossier.Valide, null, true)]
    public void Ecarter_ou_ajourner_demande_un_motif(EtatDossier decision, string? motif, bool permis)
    {
        var refus = ReglesFactures.RaisonRefusDecision(new Facture(), decision, motif);
        Assert.Equal(permis, refus is null);
    }
}
