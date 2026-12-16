using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Performances;
using Eupfass.Domaine.Prestations.Enquetes;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Missions;
using Eupfass.Domaine.Prestations.Plaintes;
using Eupfass.Domaine.Site;
using Eupfass.Domaine.Presence;
using Eupfass.Serveur.Connexion;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Donnees;

/// <summary>
/// La base du serveur. Un seul DbContext pour tout Lite : avec 3 modules, inutile de le découper.
/// Il remplace Fass.Data + Fass.Repositories (le DbContext EST déjà un « repository »).
/// Il hérite d'IdentityDbContext : les tables des comptes et des rôles (AspNetUsers, AspNetRoles,
/// AspNetUserRoles, AspNetRoleClaims...) sont ajoutées toutes seules.
/// </summary>
public class EupfassDbContext(DbContextOptions<EupfassDbContext> options)
    : IdentityDbContext<Utilisateur, RoleUtilisateur, Guid>(options)
{
    // Socle
    public DbSet<Bailleur> Bailleurs => Set<Bailleur>();
    public DbSet<Projet> Projets => Set<Projet>();
    public DbSet<ZoneSante> ZonesSante => Set<ZoneSante>();
    public DbSet<Structure> Structures => Set<Structure>();
    public DbSet<Succursale> Succursales => Set<Succursale>();
    public DbSet<Fonction> Fonctions => Set<Fonction>();
    public DbSet<Agent> Agents => Set<Agent>();

    // Modules
    public DbSet<Facture> Factures => Set<Facture>();
    public DbSet<Dossier> Dossiers => Set<Dossier>();
    public DbSet<Pointage> Pointages => Set<Pointage>();
    public DbSet<Absence> Absences => Set<Absence>();
    public DbSet<Sortie> Sorties => Set<Sortie>();
    public DbSet<Visite> Visites => Set<Visite>();
    public DbSet<GardePlanifiee> GardesPlanifiees => Set<GardePlanifiee>();
    public DbSet<ArbitrageJournee> ArbitragesJournees => Set<ArbitrageJournee>();
    public DbSet<Mission> Missions => Set<Mission>();
    public DbSet<ParticipantMission> ParticipantsMission => Set<ParticipantMission>();
    public DbSet<Contrat> Contrats => Set<Contrat>();
    public DbSet<Tarif> Tarifs => Set<Tarif>();
    public DbSet<Avenant> Avenants => Set<Avenant>();
    public DbSet<PaiementMensualite> PaiementsMensualites => Set<PaiementMensualite>();
    public DbSet<Indicateur> Indicateurs => Set<Indicateur>();
    public DbSet<PalierPerformance> PaliersPerformance => Set<PalierPerformance>();
    public DbSet<ValeurIndicateur> ValeursIndicateurs => Set<ValeurIndicateur>();
    public DbSet<EvaluationPerformance> EvaluationsPerformance => Set<EvaluationPerformance>();
    public DbSet<Questionnaire> Questionnaires => Set<Questionnaire>();
    public DbSet<Echantillon> Echantillons => Set<Echantillon>();
    public DbSet<FicheEnquete> FichesEnquete => Set<FicheEnquete>();
    public DbSet<Plainte> Plaintes => Set<Plainte>();

    // Historique des chiffres du site public (serveur seulement : ces tables ne descendent pas sur les postes)
    public DbSet<StatProjet> StatProjets => Set<StatProjet>();
    public DbSet<StatMission> StatMissions => Set<StatMission>();
    public DbSet<StatPaiement> StatPaiements => Set<StatPaiement>();
    public DbSet<StatContrat> StatContrats => Set<StatContrat>();
    public DbSet<StatImport> StatImports => Set<StatImport>();

    // Synchronisation
    public DbSet<OperationTraitee> OperationsTraitees => Set<OperationTraitee>();

    // Connexion (les comptes et rôles viennent d'IdentityDbContext)
    public DbSet<PosteTravail> Postes => Set<PosteTravail>();
    public DbSet<JetonRenouvellement> JetonsRenouvellement => Set<JetonRenouvellement>();
    public DbSet<DemandeReinitialisation> DemandesReinitialisation => Set<DemandeReinitialisation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // D'abord la configuration des tables d'Identity (obligatoire avec IdentityDbContext)
        base.OnModelCreating(modelBuilder);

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
        // Le numéro d'une plainte est unique : deux dépôts simultanés ne peuvent pas prendre le même
        // Présence : on cherche les pointages d'un agent pour un jour
        modelBuilder.Entity<Pointage>().HasIndex(p => new { p.IdAgent, p.Jour });
        modelBuilder.Entity<Pointage>().Property(p => p.Observation).HasMaxLength(250);
        modelBuilder.Entity<Pointage>().Property(p => p.NomSaisiPar).HasMaxLength(200);
        modelBuilder.Entity<Absence>().HasIndex(a => a.IdAgent);
        modelBuilder.Entity<Absence>().Property(a => a.Motif).HasMaxLength(500);
        modelBuilder.Entity<Absence>().Property(a => a.CommentaireDecision).HasMaxLength(500);
        modelBuilder.Entity<Absence>().Property(a => a.NomDemandeur).HasMaxLength(200);
        modelBuilder.Entity<Absence>().Property(a => a.NomDecideur).HasMaxLength(200);
        modelBuilder.Entity<Sortie>().HasIndex(x => new { x.IdAgent, x.Jour });
        foreach (var champ in new[] { nameof(Sortie.Destination), nameof(Sortie.MoyenTransport), nameof(Sortie.Engin), nameof(Sortie.Accompagnateur), nameof(Sortie.Observation), nameof(Sortie.SaisiPar) })
            modelBuilder.Entity<Sortie>().Property(champ).HasMaxLength(250);
        modelBuilder.Entity<Visite>().HasIndex(x => x.Jour);
        modelBuilder.Entity<GardePlanifiee>().HasIndex(g => g.Jour);
        modelBuilder.Entity<GardePlanifiee>().Property(g => g.PlanifiePar).HasMaxLength(200);
        modelBuilder.Entity<ArbitrageJournee>().HasIndex(a => a.Jour);
        modelBuilder.Entity<ArbitrageJournee>().Property(a => a.Valeur).HasPrecision(3, 1);
        modelBuilder.Entity<ArbitrageJournee>().Property(a => a.Motif).HasMaxLength(500);
        modelBuilder.Entity<ArbitrageJournee>().Property(a => a.NomArbitre).HasMaxLength(200);
        foreach (var champ in new[] { nameof(Visite.Visiteur), nameof(Visite.Telephone), nameof(Visite.Raison), nameof(Visite.Observation), nameof(Visite.SaisiPar) })
            modelBuilder.Entity<Visite>().Property(champ).HasMaxLength(250);
        modelBuilder.Entity<Plainte>().HasIndex(p => p.Numero).IsUnique();
        modelBuilder.Entity<Plainte>().Property(p => p.Numero).HasMaxLength(20);
        modelBuilder.Entity<Plainte>().Property(p => p.CodeSuiviEmpreinte).HasMaxLength(64);

        // Enquête : une facture n'a qu'un échantillon actif (vérifié par la règle), une fiche par rang
        modelBuilder.Entity<FicheEnquete>().HasIndex(f => new { f.IdEchantillon, f.Rang }).IsUnique();
        modelBuilder.Entity<Echantillon>().HasIndex(e => e.IdFacture);

        // Historique du site : longueurs reprises de la Suite (les mêmes que ReglesHistorique contrôle)
        modelBuilder.Entity<StatProjet>(e =>
        {
            e.Property(x => x.Designation).HasMaxLength(500);
            e.Property(x => x.Sigle).HasMaxLength(50);
            e.Property(x => x.Bailleur).HasMaxLength(100);
            e.Property(x => x.BudgetTexte).HasMaxLength(100);
            e.Property(x => x.ExecutionTexte).HasMaxLength(100);
            e.Property(x => x.IneligiblesTexte).HasMaxLength(100);
        });
        modelBuilder.Entity<StatMission>(e =>
        {
            e.Property(x => x.Projet).HasMaxLength(500);
            e.Property(x => x.Structure).HasMaxLength(250);
            e.Property(x => x.TypeStructure).HasMaxLength(50);
            e.Property(x => x.ZoneSante).HasMaxLength(100);
        });
        modelBuilder.Entity<StatPaiement>(e =>
        {
            e.Property(x => x.Projet).HasMaxLength(500);
            e.Property(x => x.Structure).HasMaxLength(250);
        });
        modelBuilder.Entity<StatContrat>(e =>
        {
            e.Property(x => x.Projet).HasMaxLength(500);
            e.Property(x => x.Structure).HasMaxLength(250);
        });
        modelBuilder.Entity<StatImport>(e =>
        {
            e.Property(x => x.NomCompte).HasMaxLength(200);
            e.Property(x => x.NomFichier).HasMaxLength(260);
        });

        modelBuilder.Entity<PosteTravail>().Property(p => p.Nom).HasMaxLength(200);
        modelBuilder.Entity<JetonRenouvellement>(j =>
        {
            j.Property(x => x.Empreinte).HasMaxLength(64); // SHA-256 en hexadécimal = 64 caractères
            j.HasIndex(x => x.Empreinte).IsUnique();
        });
        modelBuilder.Entity<Utilisateur>().Property(u => u.NomComplet).HasMaxLength(200);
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
