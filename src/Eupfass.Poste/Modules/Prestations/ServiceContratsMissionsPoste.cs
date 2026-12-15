using System.Text.Json;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Missions;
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
    /// <summary>Le suivi de tous les contrats, triés par structure puis numéro.</summary>
    public async Task<List<SuiviContrat>> SuivisAsync(CancellationToken ct = default)
    {
        var contrats = await db.Contrats.AsNoTracking().Where(c => !c.EstSupprime).ToListAsync(ct);
        var factures = await db.Factures.AsNoTracking().Include(f => f.Dossiers).Where(f => !f.EstSupprime).ToListAsync(ct);
        return [.. contrats.Select(c => ReglesContrats.Calculer(c, factures)).OrderBy(s => s.Contrat.Numero)];
    }

    public async Task<SuiviContrat?> SuiviAsync(Guid idContrat, CancellationToken ct = default)
    {
        var contrat = await db.Contrats.AsNoTracking().FirstOrDefaultAsync(c => c.Id == idContrat && !c.EstSupprime, ct);
        if (contrat is null) return null;
        var factures = await db.Factures.AsNoTracking().Include(f => f.Dossiers).Where(f => f.IdContrat == idContrat && !f.EstSupprime).ToListAsync(ct);
        return ReglesContrats.Calculer(contrat, factures);
    }

    public Task<List<Avenant>> AvenantsAsync(Guid idContrat, CancellationToken ct = default) =>
        db.Avenants.AsNoTracking().Where(a => a.IdContrat == idContrat).OrderBy(a => a.Numero).ToListAsync(ct);

    public Task<List<Tarif>> TarifsAsync(Guid idContrat, CancellationToken ct = default) =>
        db.Tarifs.AsNoTracking().Where(t => t.IdContrat == idContrat && !t.EstSupprime).OrderBy(t => t.Service).ThenBy(t => t.DateDebut).ToListAsync(ct);

    public DateOnly Aujourdhui => DateOnly.FromDateTime(horloge.GetLocalNow().DateTime);

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> EnregistrerAvenantAsync(SaisieAvenant saisie, CancellationToken ct = default)
    {
        if (!session.APermission(CatalogueDroits.Achat.GererAvenants)) return "Vous n'avez pas la permission d'enregistrer un avenant.";

        // Un identifiant pour chaque nouveau tarif, choisi ici pour que le serveur crée les mêmes
        var s = saisie with { IdsNouveauxTarifs = [.. saisie.Tarifs.Select(t => t.Retirer ? (Guid?)null : Guid.CreateVersion7())] };
        var contrat = await db.Contrats.FirstOrDefaultAsync(c => c.Id == s.IdContrat, ct);
        var tarifs = await db.Tarifs.Where(t => t.IdContrat == s.IdContrat).ToListAsync(ct);
        var factures = await db.Factures.AsNoTracking().Include(f => f.Dossiers).Where(f => f.IdContrat == s.IdContrat).ToListAsync(ct);
        var engage = contrat is null ? 0 : ReglesContrats.Calculer(contrat, factures).Engage;

        var refus = ReglesContrats.RaisonRefusAvenant(s, contrat, engage, tarifs, Aujourdhui);
        if (refus is not null) return refus;

        // Numéro provisoire : le serveur donne le numéro définitif (il voit les avenants des autres postes)
        var numero = await db.Avenants.CountAsync(a => a.IdContrat == s.IdContrat, ct) + 1;
        var (avenant, _, crees) = ReglesContrats.Appliquer(s, contrat!, numero, tarifs, session.Utilisateur?.Id ?? Guid.Empty);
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
        if (!session.APermission(CatalogueDroits.Achat.GererMissions)) return "Vous n'avez pas la permission de gérer les missions.";
        var mission = await db.Missions.Include(m => m.Participants).FirstOrDefaultAsync(m => m.Id == s.IdMission, ct);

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
    public static async Task<string?> EnfilerAsync<T>(BaseLocale db, string type, Guid idEntite, T donnees, CancellationToken ct)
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
