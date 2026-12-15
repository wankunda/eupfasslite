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

}
