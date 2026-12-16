using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Performances;
using Eupfass.Domaine.Prestations.Enquetes;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Missions;
using Eupfass.Domaine.Prestations.Plaintes;
using Eupfass.Domaine.Presence;
using Eupfass.Poste.Session;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Donnees;

/// <summary>
/// La base SQLite du poste. Elle reprend les MÊMES classes que le serveur (Eupfass.Domaine) :
/// une Facture est une Facture, sur le serveur comme sur le poste.
/// En plus, des tables propres au poste : la file des opérations, l'état de la synchro,
/// les profils gardés pour la connexion hors ligne et les paramètres du poste.
/// </summary>
public class BaseLocale(DbContextOptions<BaseLocale> options) : DbContext(options)
{
    public DbSet<Bailleur> Bailleurs => Set<Bailleur>();
    public DbSet<Projet> Projets => Set<Projet>();
    public DbSet<ZoneSante> ZonesSante => Set<ZoneSante>();
    public DbSet<Structure> Structures => Set<Structure>();
    public DbSet<Succursale> Succursales => Set<Succursale>();
    public DbSet<Fonction> Fonctions => Set<Fonction>();
    public DbSet<Agent> Agents => Set<Agent>();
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

    public DbSet<OperationEnAttente> OperationsEnAttente => Set<OperationEnAttente>();
    public DbSet<EtatSynchro> EtatSynchro => Set<EtatSynchro>();
    public DbSet<PassageSynchro> PassagesSynchro => Set<PassageSynchro>();
    public DbSet<Notifications.NotificationLocale> Notifications => Set<Notifications.NotificationLocale>();
    public DbSet<ProfilLocal> ProfilsLocaux => Set<ProfilLocal>();
    public DbSet<ParametrePoste> ParametresPoste => Set<ParametrePoste>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Facture>().HasMany(f => f.Dossiers).WithOne().HasForeignKey(d => d.IdFacture);
        modelBuilder.Entity<Mission>().HasMany(m => m.Participants).WithOne().HasForeignKey(p => p.IdMission);
        modelBuilder.Entity<OperationEnAttente>().HasKey(o => o.OperationId);
        // La cloche compte les non lues du compte connecté, et les rappels cherchent leur clé : un index pour les deux
        modelBuilder.Entity<Notifications.NotificationLocale>().HasIndex(n => new { n.IdUtilisateur, n.CleRegroupement });
        modelBuilder.Entity<ProfilLocal>(p =>
        {
            p.HasKey(x => x.IdUtilisateur);
            p.HasIndex(x => x.Identifiant).IsUnique();
        });
        modelBuilder.Entity<ParametrePoste>().HasKey(x => x.Cle);

        // Remarque : SQLite range les decimal en texte. Les montants restent exacts, mais on ne fait pas
        // de Sum() ni de tri sur un montant dans une requête : on charge les lignes puis on calcule en C#
        // (c'est ce que fait ReglesFactures.CalculerMontants).
    }
}

/// <summary>
/// Une action faite sur le poste et pas encore acceptée par le serveur.
/// C'est la « boîte d'envoi » : elle se vide à chaque synchronisation réussie.
/// </summary>
public class OperationEnAttente
{
    public Guid OperationId { get; set; } = Guid.CreateVersion7();
    public string Module { get; set; } = string.Empty;
    public string TypeOperation { get; set; } = string.Empty;
    public Guid EntiteId { get; set; }
    public string DonneesJson { get; set; } = "{}";
    public DateTime CreeLe { get; set; } = DateTime.UtcNow;

    /// <summary>Rempli si le serveur a refusé l'opération : l'écran Synchronisation l'affiche.</summary>
    public string? Refus { get; set; }
}

/// <summary>Une seule ligne : la dernière version reçue du serveur.</summary>
public class EtatSynchro
{
    public int Id { get; set; } = 1;
    public long DerniereVersion { get; set; }
    public DateTime? DerniereSynchro { get; set; }
}

/// <summary>
/// Une ligne de l'historique de l'écran Synchronisation (le « SyncRun » de la Suite) :
/// quand, pourquoi (déclencheur), et ce qui a été envoyé, refusé, reçu.
/// </summary>
public class PassageSynchro
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public DateTime Debut { get; set; }
    public string Declencheur { get; set; } = string.Empty;
    public bool Reussi { get; set; }
    public string? Message { get; set; }
    public int NbEnvoyees { get; set; }
    public int NbRefusees { get; set; }
    public int NbRecues { get; set; }
}
