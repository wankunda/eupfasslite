using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Eupfass.Poste.Donnees;

/// <summary>
/// Utilisée UNIQUEMENT par l'outil « dotnet ef » pour écrire les migrations de la base locale SQLite.
/// Commande (depuis la racine du dépôt) :
/// <code>dotnet ef migrations add NomDeLaMigration --project src/Eupfass.Poste --output-dir Donnees/Migrations</code>
/// </summary>
public sealed class FabriqueConception : IDesignTimeDbContextFactory<BaseLocale>
{
    public BaseLocale CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<BaseLocale>().UseSqlite("Data Source=conception.db").Options);
}
