using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Performances;
using Eupfass.Domaine.Synchro;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Synchro;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Modules.Prestations;

/// <summary>Lectures communes : tout ce qu'il faut pour calculer les mensualités et les évaluations d'un contrat.</summary>
internal static class DonneesContrat
{
    public static DateOnly Aujourdhui => DateOnly.FromDateTime(DateTime.UtcNow);

    public static async Task<List<LigneMensualite>> MensualitesAsync(EupfassDbContext db, Contrat contrat, CancellationToken ct)
    {
        var avenants = await db.Avenants.Where(a => a.IdContrat == contrat.Id).ToListAsync(ct);
        var paiements = await db.PaiementsMensualites.Where(p => p.IdContrat == contrat.Id).ToListAsync(ct);
        var evaluations = await db.EvaluationsPerformance.Where(e => e.IdContrat == contrat.Id).ToListAsync(ct);
        // Un jour de marge : le poste vit à l'heure locale, le serveur en UTC
        return ReglesEcheancier.Mensualites(contrat, avenants, paiements, evaluations, Aujourdhui.AddDays(1));
    }

    public static async Task<(List<EvaluationCalculee> Evaluations, List<PalierPerformance> Paliers)> EvaluationsAsync(
        EupfassDbContext db, Contrat contrat, CancellationToken ct)
    {
        var structure = await db.Structures.FirstOrDefaultAsync(s => s.Id == contrat.IdStructure, ct);
        var idProjet = structure?.IdProjet;
        var indicateurs = ReglesPerformance.IndicateursDuScore(await db.Indicateurs.Where(i => i.IdProjet == idProjet).ToListAsync(ct), idProjet);
        var paliers = await db.PaliersPerformance.Where(p => p.IdProjet == idProjet && !p.EstSupprime).ToListAsync(ct);
        var valeurs = await db.ValeursIndicateurs.Where(v => v.IdStructure == contrat.IdStructure).ToListAsync(ct);
        var avenants = await db.Avenants.Where(a => a.IdContrat == contrat.Id).ToListAsync(ct);
        var confirmees = await db.EvaluationsPerformance.Where(e => e.IdContrat == contrat.Id).ToListAsync(ct);
        var echeances = ReglesEcheancier.Calculer(contrat, avenants);
        return (ReglesPerformance.Evaluer(contrat, echeances, indicateurs, paliers, valeurs, confirmees, Aujourdhui), paliers);
    }
}

/// <summary>Paiement d'une mensualité (forfait ou performance) : le serveur refait le contrôle avec SES paiements.</summary>
public sealed class GestionnairePayerMensualite : IGestionnaireOperation
{
    public string TypeOperation => OperationsPerformance.PayerMensualite;
    public string Permission => CatalogueDroits.Paiement.MarquerPaiementPaye;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<SaisiePaiementMensualite>(operation) is not { } s) return "Contenu de l'opération illisible.";
        if (await db.PaiementsMensualites.AnyAsync(p => p.Id == s.IdPaiement, ct)) return "Ce paiement est déjà enregistré.";
        var contrat = await db.Contrats.FirstOrDefaultAsync(c => c.Id == s.IdContrat, ct);
        var lignes = contrat is null ? [] : await DonneesContrat.MensualitesAsync(db, contrat, ct);

        var refus = ReglesEcheancier.RaisonRefusPaiement(s, contrat, lignes, DonneesContrat.Aujourdhui.AddDays(1));
        if (refus is null) db.PaiementsMensualites.Add(ReglesEcheancier.Appliquer(s, acteur.Id));
        return refus;
    }
}

/// <summary>Saisie des valeurs d'indicateurs d'une structure pour un mois.</summary>
public sealed class GestionnaireSaisirValeursIndicateurs : IGestionnaireOperation
{
    public string TypeOperation => OperationsPerformance.SaisirValeursIndicateurs;
    public string Permission => ""; // déclaré ou constaté : vérifiée plus bas

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<SaisieValeursIndicateurs>(operation) is not { } s) return "Contenu de l'opération illisible.";
        var droit = ReglesPerformance.PermissionSaisie(s.Nature);
        if (!acteur.APermission(droit)) return $"Permission manquante : {droit}.";
        var structure = await db.Structures.FirstOrDefaultAsync(x => x.Id == s.IdStructure, ct);
        var indicateurs = await db.Indicateurs.ToListAsync(ct);
        var idsContrats = await db.Contrats.Where(c => c.IdStructure == s.IdStructure).Select(c => c.Id).ToListAsync(ct);
        var confirmees = await db.EvaluationsPerformance.Where(e => idsContrats.Contains(e.IdContrat)).ToListAsync(ct);

        var refus = ReglesPerformance.RaisonRefusSaisie(s, structure, indicateurs, confirmees, DonneesContrat.Aujourdhui.AddDays(1));
        if (refus is not null) return refus;

        var ids = ReglesPerformance.IdsValeurs(s);
        var existantes = await db.ValeursIndicateurs.Where(v => ids.Contains(v.Id)).ToListAsync(ct);
        db.ValeursIndicateurs.AddRange(ReglesPerformance.Appliquer(s, existantes, acteur.Id));
        return null;
    }
}

/// <summary>Confirmation de la performance d'une période : le serveur recalcule le score avec SES valeurs, puis le fige.</summary>
public sealed class GestionnaireConfirmerPerformance : IGestionnaireOperation
{
    public string TypeOperation => OperationsPerformance.ConfirmerPerformance;
    public string Permission => CatalogueDroits.Verification.ConfirmerPerformance;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<ConfirmationPerformance>(operation) is not { } c) return "Contenu de l'opération illisible.";
        var contrat = await db.Contrats.FirstOrDefaultAsync(x => x.Id == c.IdContrat, ct);
        if (contrat is null) return "Contrat introuvable.";
        var (evaluations, paliers) = await DonneesContrat.EvaluationsAsync(db, contrat, ct);

        var refus = ReglesPerformance.RaisonRefusConfirmation(c, contrat, evaluations, paliers);
        if (refus is not null) return refus;

        var e = evaluations.First(x => x.PeriodeDebut == c.PeriodeDebut);
        db.EvaluationsPerformance.Add(ReglesPerformance.Confirmer(c, e, acteur.Id, DonneesContrat.Aujourdhui));
        return null;
    }
}
