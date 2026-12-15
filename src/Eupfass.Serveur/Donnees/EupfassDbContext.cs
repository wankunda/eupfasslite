using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Enquetes;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Missions;
using Eupfass.Domaine.Prestations.Plaintes;
using Eupfass.Domaine.Presence;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Donnees;

/// <summary>
/// La base du serveur. Un seul DbContext pour tout Lite : avec 3 modules, inutile de le découper.
/// Il remplace Fass.Data + Fass.Repositories (le DbContext EST déjà un « repository »).
/// </summary>
public class EupfassDbContext(DbContextOptions<EupfassDbContext> options) : DbContext(options)
{
    // Socle
    public DbSet<Projet> Projets => Set<Projet>();
    public DbSet<ZoneSante> ZonesSante => Set<ZoneSante>();
    public DbSet<Structure> Structures => Set<Structure>();
    public DbSet<Succursale> Succursales => Set<Succursale>();
    public DbSet<Agent> Agents => Set<Agent>();

    // Modules
    public DbSet<Facture> Factures => Set<Facture>();
    public DbSet<Dossier> Dossiers => Set<Dossier>();
    public DbSet<Pointage> Pointages => Set<Pointage>();
    public DbSet<Mission> Missions => Set<Mission>();
    public DbSet<ParticipantMission> ParticipantsMission => Set<ParticipantMission>();
    public DbSet<Contrat> Contrats => Set<Contrat>();
    public DbSet<Enquete> Enquetes => Set<Enquete>();
    public DbSet<Plainte> Plaintes => Set<Plainte>();

    // Synchronisation
    public DbSet<OperationTraitee> OperationsTraitees => Set<OperationTraitee>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Tous les montants en decimal(18,2) d'un coup, au lieu de le répéter sur chaque propriété
        foreach (var propriete in modelBuilder.Model.GetEntityTypes()
                     .SelectMany(t => t.GetProperties())
                     .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
        {
            propriete.SetPrecision(18);
            propriete.SetScale(2);
        }

        // La version sert à chaque « donne-moi ce qui a changé depuis... » : on l'indexe.
        foreach (var type in modelBuilder.Model.GetEntityTypes().Where(t => typeof(Entite).IsAssignableFrom(t.ClrType)))
            modelBuilder.Entity(type.ClrType).HasIndex(nameof(Entite.Version));

        modelBuilder.Entity<Facture>().HasMany(f => f.Dossiers).WithOne().HasForeignKey(d => d.IdFacture);
        modelBuilder.Entity<Mission>().HasMany(m => m.Participants).WithOne().HasForeignKey(p => p.IdMission);
        modelBuilder.Entity<OperationTraitee>().HasKey(o => o.OperationId);
    }

    /// <summary>
    /// Avant chaque enregistrement, on donne une nouvelle version à toute ligne ajoutée ou modifiée.
    /// C'est ce numéro que les postes utilisent pour savoir ce qu'ils n'ont pas encore reçu.
    /// </summary>
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var maintenant = DateTime.UtcNow;
        foreach (var entree in ChangeTracker.Entries<Entite>()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            entree.Entity.Version = GenerateurVersion.Suivante();
            entree.Entity.ModifieLe = maintenant;
        }
        return base.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>
/// Fabrique des numéros de version toujours croissants.
/// Version simple pour le squelette (horloge du serveur) ; à remplacer par une SEQUENCE SQL Server
/// quand le site tournera sur plusieurs serveurs.
/// </summary>
public static class GenerateurVersion
{
    private static long _derniere;

    public static long Suivante()
    {
        while (true)
        {
            var precedente = Interlocked.Read(ref _derniere);
            var candidate = Math.Max(DateTime.UtcNow.Ticks, precedente + 1);
            if (Interlocked.CompareExchange(ref _derniere, candidate, precedente) == precedente)
                return candidate;
        }
    }
}
