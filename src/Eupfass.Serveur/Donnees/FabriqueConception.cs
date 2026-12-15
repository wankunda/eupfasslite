using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Eupfass.Serveur.Donnees;

/// <summary>
/// Utilisée UNIQUEMENT par l'outil « dotnet ef » (jamais par l'application) pour fabriquer le DbContext
/// et écrire les migrations. La chaîne de connexion n'est pas utilisée pour créer une migration.
/// Commande (depuis la racine du dépôt) :
/// <code>dotnet ef migrations add NomDeLaMigration --project src/Eupfass.Serveur --output-dir Donnees/Migrations</code>
/// </summary>
public sealed class FabriqueConception : IDesignTimeDbContextFactory<EupfassDbContext>
{
    public EupfassDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<EupfassDbContext>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=EupfassLite;Trusted_Connection=True")
            .Options);
}
