using System.Text.Json;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Missions;
using Eupfass.Domaine.Synchro;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Synchro;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Modules.Prestations;

/// <summary>Lecture commune du contenu JSON d'une opération (null si illisible).</summary>
internal static class Contenu
{
    public static T? Lire<T>(OperationSynchro operation) where T : class
    {
        try { return JsonSerializer.Deserialize<T>(operation.DonneesJson); }
        catch (JsonException) { return null; }
    }
}

/// <summary>Un avenant de contrat : le serveur refait le contrôle avec SES factures et SES tarifs.</summary>
public sealed class GestionnaireEnregistrerAvenant : IGestionnaireOperation
{
    public string TypeOperation => OperationsContratsMissions.EnregistrerAvenant;
    public string Permission => CatalogueDroits.Contrats.AjouterAvenant;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<SaisieAvenant>(operation) is not { } s) return "Contenu de l'opération illisible.";
        if (await db.Avenants.AnyAsync(a => a.Id == s.IdAvenant, ct)) return "Cet avenant est déjà enregistré.";

        var contrat = await db.Contrats.FirstOrDefaultAsync(c => c.Id == s.IdContrat, ct);
        var tarifs = await db.Tarifs.Where(t => t.IdContrat == s.IdContrat).ToListAsync(ct);
        var factures = await db.Factures.Include(f => f.Dossiers).Where(f => f.IdContrat == s.IdContrat).ToListAsync(ct);
        var avenants = await db.Avenants.Where(a => a.IdContrat == s.IdContrat).ToListAsync(ct);
        var paiements = await db.PaiementsMensualites.Where(p => p.IdContrat == s.IdContrat && !p.EstSupprime).ToListAsync(ct);
        var mensualise = contrat is { TypeContrat: not TypeContrat.AchatPrestation };
        // Engagé : sur factures, validé + en cours ; au forfait ou à la performance, ce qui est déjà payé
        var engage = contrat is null ? 0 : mensualise ? paiements.Sum(p => p.Montant) : ReglesContrats.Calculer(contrat, factures).Engage;

        // Un jour de marge sur « pas dans le futur » : le poste vit à l'heure locale, le serveur en UTC
        var aujourdhui = DateOnly.FromDateTime(DateTime.UtcNow);
        var refus = ReglesContrats.RaisonRefusAvenant(s, contrat, engage, tarifs, aujourdhui.AddDays(1));
        if (refus is not null) return refus;

        // Forfait et performance : même aperçu que sur le poste, mais avec les paiements que voit le serveur
        DateOnly? moisApplication = null;
        if (mensualise)
        {
            var apercu = ReglesEcheancier.Apercu(s, contrat!, avenants, paiements, aujourdhui);
            if (apercu.Erreur is not null) return apercu.Erreur;
            if (apercu.ChangeLEcheancier) moisApplication = apercu.MoisApplication;
        }

        // Le numéro est donné par le serveur : deux postes peuvent saisir un avenant le même jour
        var numero = avenants.Count + 1;
        var (avenant, _, crees) = ReglesContrats.Appliquer(s, contrat!, numero, tarifs, acteur.Id, moisApplication);
        db.Avenants.Add(avenant);
        db.Tarifs.AddRange(crees); // les tarifs fermés sont suivis par EF : leurs changements partent avec SaveChanges
        return null;
    }
}

/// <summary>Créer une mission, ou modifier un brouillon.</summary>
public sealed class GestionnaireEnregistrerMission : IGestionnaireOperation
{
    public string TypeOperation => OperationsContratsMissions.EnregistrerMission;
    public string Permission => ""; // créer ou modifier : vérifiée plus bas

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<SaisieMission>(operation) is not { } s) return "Contenu de l'opération illisible.";
        var mission = await db.Missions.Include(m => m.Participants).FirstOrDefaultAsync(m => m.Id == s.IdMission, ct);
        var droit = mission is null ? CatalogueDroits.Missions.AjouterMission : CatalogueDroits.Missions.ModifierMission;
        if (!acteur.APermission(droit)) return $"Permission manquante : {droit}.";

        var refus = ReglesMissions.RaisonRefusSaisie(s, mission);
        if (refus is not null) return refus;

        if (mission is null)
        {
            mission = new Mission { Id = s.IdMission, IdDemandeur = acteur.Id };
            db.Missions.Add(mission);
        }
        db.ParticipantsMission.AddRange(ReglesMissions.AppliquerSaisie(mission, s));
        return null;
    }
}

/// <summary>Soumettre, reprendre en brouillon, approuver, refuser, clôturer.</summary>
public sealed class GestionnaireChangerStatutMission : IGestionnaireOperation
{
    public string TypeOperation => OperationsContratsMissions.ChangerStatutMission;
    public string Permission => ""; // la permission exacte dépend du statut visé (ReglesMissions.PermissionPour)

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<ChangementStatutMission>(operation) is not { } c) return "Contenu de l'opération illisible.";
        var mission = await db.Missions.Include(m => m.Participants).FirstOrDefaultAsync(m => m.Id == c.IdMission, ct);
        if (mission is null) return "Mission introuvable.";

        var refus = ReglesMissions.RaisonRefusChangement(mission, c, acteur);
        if (refus is null) ReglesMissions.Appliquer(mission, c, acteur, DateTime.UtcNow);
        return refus;
    }
}
