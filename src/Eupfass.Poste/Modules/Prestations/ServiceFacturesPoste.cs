using System.Text.Json;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Modules.Prestations;

/// <summary>
/// Les factures sur le poste (rubriques Vérification et Validation). Chaque action suit LE modèle hors ligne :
/// <list type="number">
/// <item>vérifier avec la règle partagée (Eupfass.Domaine), exactement comme le serveur le refera ;</item>
/// <item>modifier la base locale tout de suite (l'utilisateur voit le résultat sans attendre le réseau) ;</item>
/// <item>ajouter une opération dans la file, pour que le serveur fasse la même chose plus tard ;</item>
/// <item>enregistrer les deux ensemble (un seul SaveChanges = tout ou rien).</item>
/// </list>
/// Chaque action renvoie null si c'est fait, sinon la raison du refus (à afficher telle quelle).
/// </summary>
public sealed class ServiceFacturesPoste(BaseLocale db, SessionPoste session, TimeProvider horloge)
{
    // ---------------- Lectures ----------------

    /// <summary>Les factures confiées à l'utilisateur connecté et pas encore vérifiées.</summary>
    public Task<List<Facture>> MesFacturesAsync(CancellationToken ct = default)
    {
        var moi = session.Utilisateur?.Id;
        return Lister(f => f.IdVerificateur == moi && (f.Etat == EtatFacture.Affectee || f.Etat == EtatFacture.Ouverte), ct);
    }

    /// <summary>Les factures dont la vérification n'est pas terminée (écran d'affectation).</summary>
    public Task<List<Facture>> FacturesEnVerificationAsync(CancellationToken ct = default) =>
        Lister(f => f.Etat == EtatFacture.Normal || f.Etat == EtatFacture.Affectee || f.Etat == EtatFacture.Ouverte, ct);

    /// <summary>Les factures vérifiées, validées ou payées (rubrique Validation et paiement).</summary>
    public Task<List<Facture>> FacturesValidationAsync(CancellationToken ct = default) =>
        Lister(f => f.Etat == EtatFacture.Verifiee || f.Etat == EtatFacture.Validee || f.Etat == EtatFacture.Payee, ct);

    /// <summary>Une facture avec ses dossiers ; AsNoTracking : l'écran lit, il ne modifie pas directement.</summary>
    public Task<Facture?> FactureAsync(Guid id, CancellationToken ct = default) =>
        db.Factures.AsNoTracking().Include(f => f.Dossiers.OrderBy(d => d.NumDossier)).FirstOrDefaultAsync(f => f.Id == id && !f.EstSupprime, ct);

    /// <summary>Le nom de chaque structure, pour afficher « Hôpital X » plutôt qu'un identifiant.</summary>
    public Task<Dictionary<Guid, string>> NomsStructuresAsync(CancellationToken ct = default) =>
        db.Structures.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Nom, ct);

    /// <summary>Total validé, fonds d'équité, avance et solde, avec le taux actuel du projet (ou les montants figés).</summary>
    public async Task<MontantsFacture> MontantsAsync(Facture facture, CancellationToken ct = default) =>
        ReglesFactures.CalculerMontants(facture, await TauxFondsEquiteAsync(facture.IdStructure, ct));

    private Task<List<Facture>> Lister(System.Linq.Expressions.Expression<Func<Facture, bool>> filtre, CancellationToken ct) =>
        db.Factures.AsNoTracking()
            .Include(f => f.Dossiers)
            .Where(f => !f.EstSupprime)
            .Where(filtre)
            .OrderByDescending(f => f.Periode).ThenBy(f => f.NumFacture)
            .ToListAsync(ct);

    // ---------------- Actions ----------------

    /// <summary>Le chef de cellule confie la facture à un vérificateur.</summary>
    public async Task<string?> AffecterAsync(Guid idFacture, VerificateurResume verificateur, CancellationToken ct = default)
    {
        if (!session.APermission(Domaine.Administration.CatalogueDroits.Achat.AffecterFacture))
            return "Vous n'avez pas la permission d'affecter une facture.";
        var facture = await ChargerAsync(idFacture, ct);
        if (facture is null) return Introuvable;

        var refus = ReglesFactures.RaisonRefusAffectation(facture);
        if (refus is not null) return refus;

        facture.IdVerificateur = verificateur.Id;
        facture.NomVerificateur = verificateur.NomComplet;
        facture.Etat = EtatFacture.Affectee;
        return await EnfilerAsync(OperationsFactures.AffecterFacture, facture.Id,
            new OperationsFactures.DonneesAffecterFacture(facture.Id, verificateur.Id, verificateur.NomComplet), ct);
    }

    /// <summary>Le vérificateur ouvre sa facture : ses dossiers deviennent modifiables.</summary>
    public async Task<string?> OuvrirAsync(Guid idFacture, CancellationToken ct = default)
    {
        var facture = await ChargerAsync(idFacture, ct);
        if (facture is null) return Introuvable;

        var refus = ReglesFactures.RaisonRefusOuverture(facture, Acteur());
        if (refus is not null) return refus;

        facture.Etat = EtatFacture.Ouverte;
        return await EnfilerAsync(OperationsFactures.OuvrirFacture, facture.Id, new OperationsFactures.DonneesOuvrirFacture(facture.Id), ct);
    }

    /// <summary>Valider, ajourner ou écarter un dossier.</summary>
    public async Task<string?> DeciderDossierAsync(Guid idDossier, DecisionDossier decision, string? motif, CancellationToken ct = default)
    {
        var idFacture = await db.Dossiers.Where(d => d.Id == idDossier).Select(d => (Guid?)d.IdFacture).FirstOrDefaultAsync(ct);
        var facture = idFacture is null ? null : await ChargerAsync(idFacture.Value, ct);
        if (facture is null) return "Dossier introuvable sur ce poste.";
        var dossier = facture.Dossiers.First(d => d.Id == idDossier);

        // 1. Même règle que le serveur
        var acteur = Acteur();
        var refus = ReglesFactures.RaisonRefusDecision(facture, dossier, decision, motif, acteur);
        if (refus is not null) return refus;

        // 2. Changement local immédiat
        dossier.Etat = ReglesFactures.EtatApres(decision);
        dossier.Motif = decision == DecisionDossier.Valider ? null : motif?.Trim();
        dossier.IdDecideur = acteur.Id;
        dossier.DateDecision = horloge.GetUtcNow().UtcDateTime;

        // 3 et 4. L'opération à envoyer plus tard, enregistrée avec le changement
        return await EnfilerAsync(OperationsFactures.DeciderDossier, dossier.Id,
            new OperationsFactures.DonneesDeciderDossier(idDossier, decision, motif), ct);
    }

    /// <summary>Passer vérifiée, renvoyer en vérification, valider, annuler la validation.</summary>
    public async Task<string?> ChangerEtatAsync(Guid idFacture, EtatFacture vers, CancellationToken ct = default)
    {
        var facture = await ChargerAsync(idFacture, ct);
        if (facture is null) return Introuvable;

        var refus = ReglesFactures.RaisonRefusTransition(facture, vers, Acteur());
        if (refus is not null) return refus;

        // Le poste fige avec SON taux pour l'affichage ; le serveur refigera avec le sien, qui fait foi
        ReglesFactures.AppliquerTransition(facture, vers, await TauxFondsEquiteAsync(facture.IdStructure, ct), horloge.GetUtcNow().UtcDateTime);
        return await EnfilerAsync(OperationsFactures.ChangerEtatFacture, facture.Id,
            new OperationsFactures.DonneesChangerEtatFacture(facture.Id, vers), ct);
    }

    /// <summary>Le data manager saisit l'avance déjà payée.</summary>
    public async Task<string?> SaisirAvanceAsync(Guid idFacture, decimal avance, CancellationToken ct = default)
    {
        if (!session.APermission(Domaine.Administration.CatalogueDroits.Achat.SaisirAvance))
            return "Vous n'avez pas la permission de saisir l'avance.";
        var facture = await ChargerAsync(idFacture, ct);
        if (facture is null) return Introuvable;

        var refus = ReglesFactures.RaisonRefusAvance(facture, avance);
        if (refus is not null) return refus;

        facture.AvancePayee = avance;
        return await EnfilerAsync(OperationsFactures.SaisirAvance, facture.Id, new OperationsFactures.DonneesSaisirAvance(facture.Id, avance), ct);
    }

    /// <summary>Le paiement d'une facture validée : elle passe « Payée ».</summary>
    public async Task<string?> PayerAsync(Guid idFacture, decimal montant, DateOnly? date, string? reference, CancellationToken ct = default)
    {
        if (!session.APermission(Domaine.Administration.CatalogueDroits.Achat.PayerFacture))
            return "Vous n'avez pas la permission de saisir un paiement.";
        var facture = await ChargerAsync(idFacture, ct);
        if (facture is null) return Introuvable;

        var solde = (await MontantsAsync(facture, ct)).Solde;
        var refus = ReglesFactures.RaisonRefusPaiement(facture, montant, date, solde);
        if (refus is not null) return refus;

        facture.MontantPaye = montant;
        facture.DatePaiement = date;
        facture.ReferencePaiement = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        facture.Etat = EtatFacture.Payee;
        return await EnfilerAsync(OperationsFactures.PayerFacture, facture.Id,
            new OperationsFactures.DonneesPayerFacture(facture.Id, montant, date!.Value, facture.ReferencePaiement), ct);
    }

    // ---------------- La mécanique commune ----------------

    private const string Introuvable = "Facture introuvable sur ce poste.";

    /// <summary>Qui agit : l'utilisateur connecté et ses permissions (le serveur, lui, les lit dans le badge).</summary>
    private Acteur Acteur() => new(session.Utilisateur?.Id ?? Guid.Empty, session.APermission);

    /// <summary>Charge la facture SUIVIE par EF (avec ses dossiers) : les modifications seront enregistrées.</summary>
    private Task<Facture?> ChargerAsync(Guid id, CancellationToken ct) =>
        db.Factures.Include(f => f.Dossiers).FirstOrDefaultAsync(f => f.Id == id && !f.EstSupprime, ct);

    private async Task<decimal> TauxFondsEquiteAsync(Guid idStructure, CancellationToken ct) =>
        await (from s in db.Structures
               join p in db.Projets on s.IdProjet equals p.Id
               where s.Id == idStructure
               select (decimal?)p.TauxFondsEquite).FirstOrDefaultAsync(ct) ?? 0m;

    /// <summary>Met l'opération dans la file et enregistre tout d'un coup (changement local + opération).</summary>
    private async Task<string?> EnfilerAsync<TDonnees>(string type, Guid idEntite, TDonnees donnees, CancellationToken ct)
    {
        db.OperationsEnAttente.Add(new OperationEnAttente
        {
            Module = global::Eupfass.Domaine.Commun.Modules.AchatPrestations,
            TypeOperation = type,
            EntiteId = idEntite,
            DonneesJson = JsonSerializer.Serialize(donnees),
        });
        await db.SaveChangesAsync(ct);
        return null;
    }
}
