using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Missions;
using Eupfass.Domaine.Presence;

namespace Eupfass.Tests;

public class ReglesModulesTests
{
    [Fact]
    public void Une_journee_de_moins_de_8_heures_part_en_arbitrage()
    {
        var pointage = new Pointage { Arrivee = new TimeOnly(8, 0), Depart = new TimeOnly(15, 30) };
        Assert.True(ReglesPresence.DemandeArbitrage(pointage));
    }

    [Fact]
    public void Une_mission_refusee_ne_peut_plus_changer_de_statut()
    {
        Assert.False(ReglesMissions.PeutPasser(StatutMission.Refusee, StatutMission.Soumise));
        Assert.True(ReglesMissions.PeutPasser(StatutMission.Soumise, StatutMission.Approuvee));
    }

    [Fact]
    public void Un_contrat_consomme_a_85_pourcent_est_en_alerte()
    {
        var contrat = new Contrat { ValeurContrat = 1000m, DateFin = new DateOnly(2027, 12, 31) };
        Assert.Equal(AlerteContrat.ValeurProche, ReglesContrats.Alerte(contrat, consomme: 850m, new DateOnly(2027, 1, 1)));
    }
}
