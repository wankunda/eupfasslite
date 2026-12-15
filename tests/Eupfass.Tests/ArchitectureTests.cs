using Eupfass.Domaine.Commun;

namespace Eupfass.Tests;

/// <summary>
/// Garde-fou : Eupfass.Domaine doit rester « pur ». S'il se met à dépendre d'EF Core, du réseau
/// ou d'un autre projet Eupfass, ce test échoue et le signale tout de suite.
/// </summary>
public class ArchitectureTests
{
    [Fact]
    public void Le_domaine_ne_depend_d_aucun_autre_projet_ni_d_EF_Core()
    {
        var references = typeof(Entite).Assembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        Assert.DoesNotContain(references, n => n.StartsWith("Eupfass.", StringComparison.Ordinal));
        Assert.DoesNotContain(references, n => n.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
        Assert.DoesNotContain(references, n => n.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Le_poste_ne_depend_pas_du_serveur()
    {
        var references = typeof(Eupfass.Poste.PosteExtensions).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();
        Assert.DoesNotContain("Eupfass.Serveur", references);
    }
}
