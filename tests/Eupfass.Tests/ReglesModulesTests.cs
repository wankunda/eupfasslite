using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Missions;

namespace Eupfass.Tests;

public class ReglesModulesTests
{
    [Fact]
    public void Une_mission_refusee_ne_peut_plus_changer_de_statut()
    {
        Assert.False(ReglesMissions.PeutPasser(StatutMission.Refusee, StatutMission.Soumise));
        Assert.True(ReglesMissions.PeutPasser(StatutMission.Soumise, StatutMission.Approuvee));
    }

}
