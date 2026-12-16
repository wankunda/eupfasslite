using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Performances;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Modules.Prestations;

/// <summary>
/// Contrats de performance sur le poste (hors ligne) : saisie des valeurs des indicateurs, évaluations par période,
/// confirmation par le chef de cellule. Même modèle que les autres services : règle partagée, changement local, file, SaveChanges.
/// </summary>
public sealed class ServicePerformancePoste(BaseLocale db, SessionPoste session, TimeProvider horloge)
{
    public DateOnly Aujourdhui => DateOnly.FromDateTime(horloge.GetLocalNow().DateTime);

    /// <summary>Les indicateurs actifs du projet de la structure (tous, pas seulement ceux du score : on peut tout suivre).</summary>
    public async Task<List<Indicateur>> IndicateursAsync(Guid idStructure, CancellationToken ct = default)
    {
        var structure = await db.Structures.AsNoTracking().FirstOrDefaultAsync(s => s.Id == idStructure, ct);
        if (structure?.IdProjet is not { } idProjet) return [];
        return await db.Indicateurs.AsNoTracking().Where(i => i.IdProjet == idProjet && i.EstActif && !i.EstSupprime)
            .OrderBy(i => i.Code).ToListAsync(ct);
    }

    /// <summary>Les valeurs déjà saisies pour une structure et un mois (les deux natures).</summary>
    public Task<List<ValeurIndicateur>> ValeursAsync(Guid idStructure, string periode, CancellationToken ct = default) =>
        db.ValeursIndicateurs.AsNoTracking().Where(v => v.IdStructure == idStructure && v.Periode == periode && !v.EstSupprime).ToListAsync(ct);

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> SaisirValeursAsync(SaisieValeursIndicateurs s, CancellationToken ct = default)
    {
        if (!session.APermission(ReglesPerformance.PermissionSaisie(s.Nature))) return "Vous n'avez pas la permission de saisir ces valeurs (déclarées ou constatées).";
        var structure = await db.Structures.AsNoTracking().FirstOrDefaultAsync(x => x.Id == s.IdStructure, ct);
        var indicateurs = await db.Indicateurs.AsNoTracking().ToListAsync(ct);
        var idsContrats = await db.Contrats.Where(c => c.IdStructure == s.IdStructure).Select(c => c.Id).ToListAsync(ct);
        var confirmees = await db.EvaluationsPerformance.AsNoTracking().Where(e => idsContrats.Contains(e.IdContrat)).ToListAsync(ct);

        var refus = ReglesPerformance.RaisonRefusSaisie(s, structure, indicateurs, confirmees, Aujourdhui);
        if (refus is not null) return refus;

        var ids = ReglesPerformance.IdsValeurs(s);
        var existantes = await db.ValeursIndicateurs.Where(v => ids.Contains(v.Id)).ToListAsync(ct);
        db.ValeursIndicateurs.AddRange(ReglesPerformance.Appliquer(s, existantes, session.Utilisateur?.Id ?? Guid.Empty));
        return await Outils.EnfilerAsync(db, OperationsPerformance.SaisirValeursIndicateurs, s.IdStructure, s, ct);
    }

    /// <summary>Les évaluations d'un contrat de performance (vide pour les autres types).</summary>
    public async Task<(List<EvaluationCalculee> Evaluations, List<PalierPerformance> Paliers)> EvaluationsAsync(Guid idContrat, CancellationToken ct = default)
    {
        var contrat = await db.Contrats.AsNoTracking().FirstOrDefaultAsync(c => c.Id == idContrat && !c.EstSupprime, ct);
        if (contrat is not { TypeContrat: TypeContrat.Performance }) return ([], []);
        var structure = await db.Structures.AsNoTracking().FirstOrDefaultAsync(s => s.Id == contrat.IdStructure, ct);
        var idProjet = structure?.IdProjet;
        var indicateurs = ReglesPerformance.IndicateursDuScore(await db.Indicateurs.AsNoTracking().Where(i => i.IdProjet == idProjet).ToListAsync(ct), idProjet);
        var paliers = await db.PaliersPerformance.AsNoTracking().Where(p => p.IdProjet == idProjet && !p.EstSupprime).ToListAsync(ct);
        var valeurs = await db.ValeursIndicateurs.AsNoTracking().Where(v => v.IdStructure == contrat.IdStructure).ToListAsync(ct);
        var avenants = await db.Avenants.AsNoTracking().Where(a => a.IdContrat == idContrat).ToListAsync(ct);
        var confirmees = await db.EvaluationsPerformance.AsNoTracking().Where(e => e.IdContrat == idContrat).ToListAsync(ct);
        var echeances = ReglesEcheancier.Calculer(contrat, avenants);
        return (ReglesPerformance.Evaluer(contrat, echeances, indicateurs, paliers, valeurs, confirmees, Aujourdhui), paliers);
    }

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> ConfirmerAsync(ConfirmationPerformance c, CancellationToken ct = default)
    {
        if (!session.APermission(CatalogueDroits.Verification.ConfirmerPerformance)) return "Vous n'avez pas la permission de confirmer la performance.";
        var contrat = await db.Contrats.AsNoTracking().FirstOrDefaultAsync(x => x.Id == c.IdContrat, ct);
        var (evaluations, paliers) = await EvaluationsAsync(c.IdContrat, ct);

        var refus = ReglesPerformance.RaisonRefusConfirmation(c, contrat, evaluations, paliers);
        if (refus is not null) return refus;

        var evaluation = ReglesPerformance.Confirmer(c, evaluations.First(e => e.PeriodeDebut == c.PeriodeDebut), session.Utilisateur?.Id ?? Guid.Empty, Aujourdhui);
        db.EvaluationsPerformance.Add(evaluation);
        return await Outils.EnfilerAsync(db, OperationsPerformance.ConfirmerPerformance, evaluation.Id, c, ct);
    }

    /// <summary>Les structures qui ont un projet (seules elles ont des indicateurs), triées par nom.</summary>
    public Task<List<Structure>> StructuresAsync(CancellationToken ct = default) =>
        db.Structures.AsNoTracking().Where(s => !s.EstSupprime && s.IdProjet != null).OrderBy(s => s.Nom).ToListAsync(ct);
}
