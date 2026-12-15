using Eupfass.Domaine.Administration;

namespace Eupfass.Tests;

public class CatalogueDroitsTests
{
    [Fact]
    public void Chaque_permission_appartient_a_un_des_3_modules()
    {
        var codesModules = CatalogueDroits.Modules.Select(m => m.Code).ToHashSet();
        Assert.All(CatalogueDroits.Permissions, p => Assert.Contains(p.Code.Split('.')[0], codesModules));
    }

    [Fact]
    public void Aucune_permission_n_est_en_double()
    {
        var codes = CatalogueDroits.Permissions.Select(p => p.Code).ToList();
        Assert.Equal(codes.Count, codes.Distinct().Count());
    }

    [Fact]
    public void Chaque_module_a_sa_permission_Acceder()
    {
        Assert.All(CatalogueDroits.Modules, m =>
            Assert.Contains(CatalogueDroits.Permissions, p => p.Code == m.Code + ".Acceder"));
    }
}
