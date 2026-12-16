using System.Text.Json;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Missions;
using Eupfass.Domaine.Prestations.Performances;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Modules.Prestations;

/// <summary>
/// Suivi de contrats sur le poste : tout se calcule à partir des factures locales (donc hors ligne).
/// Un avenant suit le modèle habituel : règle partagée, changement local, opération en file, un seul SaveChanges.
/// </summary>
public sealed class ServiceContratsPoste(BaseLocale db, SessionPoste session, TimeProvider horloge)
{
    /// <summary>Le suivi de tous les contrats, triés par numéro.</summary>
    public async Task<List<SuiviContrat>> SuivisAsync(CancellationToken ct = default)
    {
        var contrats = await db.Contrats.AsNoTracking().Where(c => !c.EstSupprime).ToListAsync(ct);
        var factures = await db.Factures.AsNoTracking().Include(f => f.Dossiers).Where(f => !f.EstSupprime).ToListAsync(ct);
        var avenants = await db.Avenants.AsNoTracking().ToListAsync(ct);
        var paiements = await db.PaiementsMensualites.AsNoTracking().Where(p => !p.EstSupprime).ToListAsync(ct);
        var evaluations = await db.EvaluationsPerformance.AsNoTracking().Where(e => !e.EstSupprime).ToListAsync(ct);
        return [.. contrats.Select(c => Calculer(c, factures, avenants, paiements, evaluations)).OrderBy(s => s.Contrat.Numero)];
    }

    public async Task<SuiviContrat?> SuiviAsync(Guid idContrat, CancellationToken ct = default)
    {
        var contrat = await db.Contrats.AsNoTracking().FirstOrDefaultAsync(c => c.Id == idContrat && !c.EstSupprime, ct);
        if (contrat is null) return null;
        var factures = await db.Factures.AsNoTracking().Include(f => f.Dossiers).Where(f => f.IdContrat == idContrat && !f.EstSupprime).ToListAsync(ct);
        var avenants = await db.Avenants.AsNoTracking().Where(a => a.IdContrat == idContrat).ToListAsync(ct);
        var paiements = await db.PaiementsMensualites.AsNoTracking().Where(p => p.IdContrat == idContrat && !p.EstSupprime).ToListAsync(ct);
        var evaluations = await db.EvaluationsPerformance.AsNoTracking().Where(e => e.IdContrat == idContrat && !e.EstSupprime).ToListAsync(ct);
        return Calculer(contrat, factures, avenants, paiements, evaluations);
    }

    /// <summary>Sur factures : calcul habituel. Forfait et performance : à partir des mensualités.</summary>
    private SuiviContrat Calculer(Contrat c, List<Facture> factures, List<Avenant> avenants, List<PaiementMensualite> paiements,
        List<EvaluationPerformance> evaluations) =>
        c.TypeContrat == TypeContrat.AchatPrestation
            ? ReglesContrats.Calculer(c, factures)
            : ReglesContrats.CalculerMensualise(c, ReglesEcheancier.Mensualites(c, avenants, paiements, evaluations, Aujourdhui));

    public Task<List<PaiementMensualite>> PaiementsAsync(Guid idContrat, CancellationToken ct = default) =>
        db.PaiementsMensualites.AsNoTracking().Where(p => p.IdContrat == idContrat && !p.EstSupprime)
            .OrderBy(p => p.Periode).ThenBy(p => p.DatePaiement).ToListAsync(ct);

    /// <summary>Effet d'un avenant sur les mensualités, montré dans le formulaire avant d'enregistrer.</summary>
    public async Task<ApercuAvenant?> ApercuAvenantAsync(SaisieAvenant saisie, CancellationToken ct = default)
    {
        var contrat = await db.Contrats.AsNoTracking().FirstOrDefaultAsync(c => c.Id == saisie.IdContrat, ct);
        if (contrat is null || contrat.TypeContrat == TypeContrat.AchatPrestation) return null;
        var avenants = await db.Avenants.AsNoTracking().Where(a => a.IdContrat == contrat.Id).ToListAsync(ct);
        var paiements = await db.PaiementsMensualites.AsNoTracking().Where(p => p.IdContrat == contrat.Id && !p.EstSupprime).ToListAsync(ct);
        return ReglesEcheancier.Apercu(saisie, contrat, avenants, paiements, Aujourdhui);
    }

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> PayerMensualiteAsync(SaisiePaiementMensualite saisie, CancellationToken ct = default)
    {
        if (!session.APermission(CatalogueDroits.Paiement.MarquerPaiementPaye)) return "Vous n'avez pas la permission de saisir le paiement d'une mensualité.";
        var s = saisie with { IdPaiement = Guid.CreateVersion7() };
        var suivi = await SuiviAsync(s.IdContrat, ct);
        var refus = ReglesEcheancier.RaisonRefusPaiement(s, suivi?.Contrat, suivi?.Mensualites ?? [], Aujourdhui);
        if (refus is not null) return refus;

        var paiement = ReglesEcheancier.Appliquer(s, session.Utilisateur?.Id ?? Guid.Empty);
        db.PaiementsMensualites.Add(paiement);
        return await Outils.EnfilerAsync(db, OperationsPerformance.PayerMensualite, paiement.Id, s, ct);
    }

    public Task<List<Avenant>> AvenantsAsync(Guid idContrat, CancellationToken ct = default) =>
        db.Avenants.AsNoTracking().Where(a => a.IdContrat == idContrat).OrderBy(a => a.Numero).ToListAsync(ct);

    public Task<List<Tarif>> TarifsAsync(Guid idContrat, CancellationToken ct = default) =>
        db.Tarifs.AsNoTracking().Where(t => t.IdContrat == idContrat && !t.EstSupprime).OrderBy(t => t.Service).ThenBy(t => t.DateDebut).ToListAsync(ct);

    public DateOnly Aujourdhui => DateOnly.FromDateTime(horloge.GetLocalNow().DateTime);

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> EnregistrerAvenantAsync(SaisieAvenant saisie, CancellationToken ct = default)
    {
        if (!session.APermission(CatalogueDroits.Contrats.AjouterAvenant)) return "Vous n'avez pas la permission d'enregistrer un avenant.";

        // Un identifiant pour chaque nouveau tarif, choisi ici pour que le serveur crée les mêmes
        var s = saisie with { IdsNouveauxTarifs = [.. saisie.Tarifs.Select(t => t.Retirer ? (Guid?)null : Guid.CreateVersion7())] };
        var contrat = await db.Contrats.FirstOrDefaultAsync(c => c.Id == s.IdContrat, ct);
        var tarifs = await db.Tarifs.Where(t => t.IdContrat == s.IdContrat).ToListAsync(ct);
        var factures = await db.Factures.AsNoTracking().Include(f => f.Dossiers).Where(f => f.IdContrat == s.IdContrat).ToListAsync(ct);
        var avenants = await db.Avenants.AsNoTracking().Where(a => a.IdContrat == s.IdContrat).ToListAsync(ct);
        var paiements = await db.PaiementsMensualites.AsNoTracking().Where(p => p.IdContrat == s.IdContrat && !p.EstSupprime).ToListAsync(ct);
        var mensualise = contrat is { TypeContrat: not TypeContrat.AchatPrestation };
        // Engagé : sur factures, validé + en cours ; au forfait ou à la performance, ce qui est déjà payé
        var engage = contrat is null ? 0 : mensualise ? paiements.Sum(p => p.Montant) : ReglesContrats.Calculer(contrat, factures).Engage;

        var refus = ReglesContrats.RaisonRefusAvenant(s, contrat, engage, tarifs, Aujourdhui);
        if (refus is not null) return refus;

        DateOnly? moisApplication = null;
        if (mensualise)
        {
            var apercu = ReglesEcheancier.Apercu(s, contrat!, avenants, paiements, Aujourdhui);
            if (apercu.Erreur is not null) return apercu.Erreur;
            if (apercu.ChangeLEcheancier) moisApplication = apercu.MoisApplication;
        }

        // Numéro provisoire : le serveur donne le numéro définitif (il voit les avenants des autres postes)
        var numero = avenants.Count + 1;
        var (avenant, _, crees) = ReglesContrats.Appliquer(s, contrat!, numero, tarifs, session.Utilisateur?.Id ?? Guid.Empty, moisApplication);
        db.Avenants.Add(avenant);
        db.Tarifs.AddRange(crees);
        return await Outils.EnfilerAsync(db, OperationsContratsMissions.EnregistrerAvenant, avenant.Id, s, ct);
    }
}

/// <summary>Les missions de vérification sur le poste (hors ligne).</summary>
public sealed class ServiceMissionsPoste(BaseLocale db, SessionPoste session, TimeProvider horloge)
{
    public Task<List<Mission>> ListerAsync(CancellationToken ct = default) =>
        db.Missions.AsNoTracking().Include(m => m.Participants.Where(p => !p.EstSupprime))
            .Where(m => !m.EstSupprime).OrderByDescending(m => m.DateDebut).ToListAsync(ct);

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> EnregistrerAsync(SaisieMission s, CancellationToken ct = default)
    {
        var mission = await db.Missions.Include(m => m.Participants).FirstOrDefaultAsync(m => m.Id == s.IdMission, ct);
        if (!session.APermission(mission is null ? CatalogueDroits.Missions.AjouterMission : CatalogueDroits.Missions.ModifierMission))
            return mission is null ? "Vous n'avez pas la permission de créer une mission." : "Vous n'avez pas la permission de modifier une mission.";

        var refus = ReglesMissions.RaisonRefusSaisie(s, mission);
        if (refus is not null) return refus;

        if (mission is null)
        {
            mission = new Mission { Id = s.IdMission, IdDemandeur = session.Utilisateur?.Id ?? Guid.Empty };
            db.Missions.Add(mission);
        }
        db.ParticipantsMission.AddRange(ReglesMissions.AppliquerSaisie(mission, s));
        return await Outils.EnfilerAsync(db, OperationsContratsMissions.EnregistrerMission, mission.Id, s, ct);
    }

    public async Task<string?> ChangerStatutAsync(ChangementStatutMission c, CancellationToken ct = default)
    {
        var mission = await db.Missions.Include(m => m.Participants).FirstOrDefaultAsync(m => m.Id == c.IdMission, ct);
        if (mission is null) return "Mission introuvable sur ce poste.";

        var acteur = new Acteur(session.Utilisateur?.Id ?? Guid.Empty, session.APermission);
        var refus = ReglesMissions.RaisonRefusChangement(mission, c, acteur);
        if (refus is not null) return refus;

        ReglesMissions.Appliquer(mission, c, acteur, horloge.GetUtcNow().UtcDateTime);
        return await Outils.EnfilerAsync(db, OperationsContratsMissions.ChangerStatutMission, mission.Id, c, ct);
    }
}

/// <summary>La fin commune de toute action hors ligne : l'opération dans la file, puis un seul SaveChanges.</summary>
internal static class Outils
{
    public static async Task<string?> EnfilerAsync<T>(BaseLocale db, string type, Guid idEntite, T donnees, CancellationToken ct,
        string module = global::Eupfass.Domaine.Commun.Modules.AchatPrestations)
    {
        db.OperationsEnAttente.Add(new OperationEnAttente
        {
            Module = module,
            TypeOperation = type,
            EntiteId = idEntite,
            DonneesJson = JsonSerializer.Serialize(donnees),
        });
        await db.SaveChangesAsync(ct);
        return null;
    }
}
