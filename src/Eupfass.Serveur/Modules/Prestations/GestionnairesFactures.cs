using System.Text.Json;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Synchro;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Synchro;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Modules.Prestations;

/// <summary>
/// Base commune des opérations sur une facture : lire le contenu, charger la facture AVEC ses dossiers,
/// puis laisser la classe fille appliquer la règle. Le serveur refait toujours le contrôle avec la MÊME
/// règle que le poste (ReglesFactures) : on ne fait jamais confiance aveuglément à ce qu'envoie un poste.
/// </summary>
/// <typeparam name="TDonnees">Le record qui décrit le contenu de l'opération.</typeparam>
public abstract class GestionnaireFacture<TDonnees> : IGestionnaireOperation where TDonnees : class
{
    public abstract string TypeOperation { get; }
    public abstract string Permission { get; }

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        TDonnees? donnees;
        try { donnees = JsonSerializer.Deserialize<TDonnees>(operation.DonneesJson); }
        catch (JsonException) { donnees = null; }
        if (donnees is null) return "Contenu de l'opération illisible.";

        var idFacture = await IdFactureAsync(donnees, db, ct);
        var facture = idFacture is null ? null
            : await db.Factures.Include(f => f.Dossiers).FirstOrDefaultAsync(f => f.Id == idFacture, ct);
        if (facture is null) return "Facture introuvable.";

        return await AppliquerAsync(donnees, facture, acteur, db, ct);
    }

    /// <summary>Retrouve la facture visée (directement, ou à partir d'un dossier).</summary>
    protected abstract Task<Guid?> IdFactureAsync(TDonnees donnees, EupfassDbContext db, CancellationToken ct);

    protected abstract Task<string?> AppliquerAsync(TDonnees donnees, Facture facture, Acteur acteur, EupfassDbContext db, CancellationToken ct);

    /// <summary>Taux de fonds d'équité actuel du projet de la structure (0 si la structure n'a pas de projet).</summary>
    protected static async Task<decimal> TauxFondsEquiteAsync(Facture facture, EupfassDbContext db, CancellationToken ct) =>
        await (from s in db.Structures
               join p in db.Projets on s.IdProjet equals p.Id
               where s.Id == facture.IdStructure
               select (decimal?)p.TauxFondsEquite).FirstOrDefaultAsync(ct) ?? 0m;
}

/// <summary>
/// Import d'une facture préparée sur un poste. Le serveur refait TOUT le contrôle avec ses propres tarifs :
/// c'est lui qui décide du TP de chaque dossier.
/// </summary>
public sealed class GestionnaireImporterFacture : IGestionnaireOperation
{
    public string TypeOperation => OperationsFactures.ImporterFacture;
    public string Permission => CatalogueDroits.Validation.ImporterFactures;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        DonneesImporterFacture? d;
        try { d = JsonSerializer.Deserialize<DonneesImporterFacture>(operation.DonneesJson); }
        catch (JsonException) { d = null; }
        if (d is null) return "Contenu de l'opération illisible.";

        var doublon = await db.Factures.AnyAsync(f => f.Id == d.IdFacture
            || (f.IdStructure == d.IdStructure && f.Periode == d.Periode && !f.EstSupprime), ct);
        var refus = ReglesImportFactures.RaisonRefusDoublon(doublon, d.Periode);
        if (refus is not null) return refus;

        var contrat = await db.Contrats.FirstOrDefaultAsync(c => c.Id == d.IdContrat, ct);
        var tarifs = await db.Tarifs.Where(t => t.IdContrat == d.IdContrat && !t.EstSupprime).ToListAsync(ct);
        var preparee = ReglesImportFactures.Preparer(d, contrat, tarifs, DateTime.UtcNow);
        if (!preparee.EstValide)
            return string.Join(" ", preparee.Erreurs.Concat(preparee.Rejets.Select(r => $"Ligne {r.NumeroLigne} : {r.Raison}")));

        db.Factures.Add(preparee.Facture!);
        return null;
    }
}

/// <summary>Le chef de cellule confie la facture à un vérificateur (Normal ou Affectée → Affectée).</summary>
public sealed class GestionnaireAffecterFacture : GestionnaireFacture<OperationsFactures.DonneesAffecterFacture>
{
    public override string TypeOperation => OperationsFactures.AffecterFacture;
    public override string Permission => CatalogueDroits.Verification.AffecterFacture;

    protected override Task<Guid?> IdFactureAsync(OperationsFactures.DonneesAffecterFacture d, EupfassDbContext db, CancellationToken ct) =>
        Task.FromResult<Guid?>(d.IdFacture);

    protected override async Task<string?> AppliquerAsync(OperationsFactures.DonneesAffecterFacture d, Facture facture, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        var refus = ReglesFactures.RaisonRefusAffectation(facture);
        if (refus is not null) return refus;

        // Le vérificateur doit être un compte actif (les comptes ne vivent que sur le serveur)
        var nom = await db.Users.Where(u => u.Id == d.IdVerificateur && u.EstActif).Select(u => u.NomComplet).FirstOrDefaultAsync(ct);
        if (nom is null) return "Ce vérificateur n'existe pas ou son compte est désactivé.";

        facture.IdVerificateur = d.IdVerificateur;
        facture.NomVerificateur = nom; // le nom officiel vient du serveur, pas du poste
        facture.Etat = EtatFacture.Affectee; // une facture déjà ouverte redevient « Affectée » pour le nouveau vérificateur
        return null;
    }
}

/// <summary>Le vérificateur ouvre une facture qui lui est confiée (Affectée → Ouverte).</summary>
public sealed class GestionnaireOuvrirFacture : GestionnaireFacture<OperationsFactures.DonneesOuvrirFacture>
{
    public override string TypeOperation => OperationsFactures.OuvrirFacture;
    public override string Permission => CatalogueDroits.Verification.ConsulterMesFactures;

    protected override Task<Guid?> IdFactureAsync(OperationsFactures.DonneesOuvrirFacture d, EupfassDbContext db, CancellationToken ct) =>
        Task.FromResult<Guid?>(d.IdFacture);

    protected override Task<string?> AppliquerAsync(OperationsFactures.DonneesOuvrirFacture d, Facture facture, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        var refus = ReglesFactures.RaisonRefusOuverture(facture, acteur);
        if (refus is null) facture.Etat = EtatFacture.Ouverte;
        return Task.FromResult(refus);
    }
}

/// <summary>Valider, ajourner ou écarter un dossier (vérificateur sur facture ouverte, data manager sur facture vérifiée).</summary>
public sealed class GestionnaireDeciderDossier : GestionnaireFacture<OperationsFactures.DonneesDeciderDossier>
{
    public override string TypeOperation => OperationsFactures.DeciderDossier;

    // Vérificateur (VERIF.ValiderDossier...) ou data manager (VALID.ModifierDossierVerifie) : la règle vérifie
    // la bonne permission selon l'état de la facture et la décision
    public override string Permission => "";

    protected override async Task<Guid?> IdFactureAsync(OperationsFactures.DonneesDeciderDossier d, EupfassDbContext db, CancellationToken ct) =>
        await db.Dossiers.Where(x => x.Id == d.IdDossier).Select(x => (Guid?)x.IdFacture).FirstOrDefaultAsync(ct);

    protected override Task<string?> AppliquerAsync(OperationsFactures.DonneesDeciderDossier d, Facture facture, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        var dossier = facture.Dossiers.First(x => x.Id == d.IdDossier);
        var refus = ReglesFactures.RaisonRefusDecision(facture, dossier, d.Decision, d.Motif, acteur);
        if (refus is not null) return Task.FromResult<string?>(refus);

        dossier.Etat = ReglesFactures.EtatApres(d.Decision);
        dossier.Motif = d.Decision == DecisionDossier.Valider ? null : d.Motif?.Trim();
        dossier.IdDecideur = acteur.Id;
        dossier.DateDecision = DateTime.UtcNow;
        return Task.FromResult<string?>(null);
    }
}

/// <summary>Passer vérifiée, renvoyer en vérification, valider, annuler la validation.</summary>
public sealed class GestionnaireChangerEtatFacture : GestionnaireFacture<OperationsFactures.DonneesChangerEtatFacture>
{
    public override string TypeOperation => OperationsFactures.ChangerEtatFacture;
    public override string Permission => ""; // la permission exacte dépend du passage demandé (ReglesFactures)

    protected override Task<Guid?> IdFactureAsync(OperationsFactures.DonneesChangerEtatFacture d, EupfassDbContext db, CancellationToken ct) =>
        Task.FromResult<Guid?>(d.IdFacture);

    protected override async Task<string?> AppliquerAsync(OperationsFactures.DonneesChangerEtatFacture d, Facture facture, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        var refus = ReglesFactures.RaisonRefusTransition(facture, d.Vers, acteur);
        if (refus is not null) return refus;

        // Le taux est relu ICI, sur le serveur : c'est lui qui fige les montants à la validation
        var taux = await TauxFondsEquiteAsync(facture, db, ct);
        ReglesFactures.AppliquerTransition(facture, d.Vers, taux, DateTime.UtcNow);
        return null;
    }
}

/// <summary>Le data manager saisit l'avance déjà payée (avant validation).</summary>
public sealed class GestionnaireSaisirAvance : GestionnaireFacture<OperationsFactures.DonneesSaisirAvance>
{
    public override string TypeOperation => OperationsFactures.SaisirAvance;
    public override string Permission => CatalogueDroits.Paiement.PreparerPaiementFacture;

    protected override Task<Guid?> IdFactureAsync(OperationsFactures.DonneesSaisirAvance d, EupfassDbContext db, CancellationToken ct) =>
        Task.FromResult<Guid?>(d.IdFacture);

    protected override Task<string?> AppliquerAsync(OperationsFactures.DonneesSaisirAvance d, Facture facture, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        var refus = ReglesFactures.RaisonRefusAvance(facture, d.Avance);
        if (refus is null) facture.AvancePayee = d.Avance;
        return Task.FromResult(refus);
    }
}

/// <summary>Le paiement d'une facture validée : elle passe « Payée ».</summary>
public sealed class GestionnairePayerFacture : GestionnaireFacture<OperationsFactures.DonneesPayerFacture>
{
    public override string TypeOperation => OperationsFactures.PayerFacture;
    public override string Permission => CatalogueDroits.Paiement.MarquerPaiementPaye;

    protected override Task<Guid?> IdFactureAsync(OperationsFactures.DonneesPayerFacture d, EupfassDbContext db, CancellationToken ct) =>
        Task.FromResult<Guid?>(d.IdFacture);

    protected override async Task<string?> AppliquerAsync(OperationsFactures.DonneesPayerFacture d, Facture facture, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        var solde = ReglesFactures.CalculerMontants(facture, await TauxFondsEquiteAsync(facture, db, ct)).Solde;
        var refus = ReglesFactures.RaisonRefusPaiement(facture, d.Montant, d.Date, solde);
        if (refus is not null) return refus;

        facture.MontantPaye = d.Montant;
        facture.DatePaiement = d.Date;
        facture.ReferencePaiement = string.IsNullOrWhiteSpace(d.Reference) ? null : d.Reference.Trim();
        facture.Etat = EtatFacture.Payee;
        return null;
    }
}
