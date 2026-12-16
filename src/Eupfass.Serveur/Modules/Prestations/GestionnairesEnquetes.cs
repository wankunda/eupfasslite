using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Enquetes;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Synchro;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Synchro;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Modules.Prestations;

// Les opérations de l'enquête communautaire, côté serveur. Chaque gestionnaire REFAIT la règle du Domaine
// déjà appliquée sur le poste : un poste ne peut rien imposer que la règle refuserait.

/// <summary>« Aujourd'hui » pour le serveur, avec un jour de marge : un poste peut avoir un fuseau horaire en avance.</summary>
internal static class JourServeur
{
    public static DateOnly Aujourdhui(TimeProvider horloge) => DateOnly.FromDateTime(horloge.GetUtcNow().UtcDateTime).AddDays(1);
}

public sealed class GestionnaireEnregistrerQuestionnaire : IGestionnaireOperation
{
    public string TypeOperation => OperationsEnquetes.EnregistrerQuestionnaire;
    public string Permission => CatalogueDroits.Enquete.GererQuestionnairesEnquete;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<SaisieQuestionnaire>(operation) is not { } s) return "Contenu de l'opération illisible.";
        var existant = await db.Questionnaires.FirstOrDefaultAsync(q => q.Id == s.IdQuestionnaire, ct);
        if (ReglesQuestionnaire.RaisonRefusSaisie(s, existant) is { } refus) return refus;
        if (ReglesQuestionnaire.Appliquer(s, existant) is { } nouveau) db.Questionnaires.Add(nouveau);
        return null;
    }
}

public sealed class GestionnaireChangerQuestionnaire : IGestionnaireOperation
{
    public string TypeOperation => OperationsEnquetes.ChangerQuestionnaire;
    public string Permission => CatalogueDroits.Enquete.PublierQuestionnaireEnquete; // publier ou archiver

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<ChangementQuestionnaire>(operation) is not { } c) return "Contenu de l'opération illisible.";
        var q = await db.Questionnaires.FirstOrDefaultAsync(x => x.Id == c.IdQuestionnaire, ct);
        if (ReglesQuestionnaire.RaisonRefusChangement(q, c) is { } refus) return refus;
        ReglesQuestionnaire.Appliquer(q!, c);
        return null;
    }
}

public sealed class GestionnairePublierResultats(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsEnquetes.PublierResultats;
    public string Permission => CatalogueDroits.Enquete.PublierResultatsEnquete;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<PublicationResultats>(operation) is not { } p) return "Contenu de l'opération illisible.";
        var q = await db.Questionnaires.FirstOrDefaultAsync(x => x.Id == p.IdQuestionnaire, ct);
        // Le seuil est recompté avec les fiches du SERVEUR (il voit celles de tous les postes)
        var echantillons = await db.Echantillons.Where(e => e.IdQuestionnaire == p.IdQuestionnaire).ToListAsync(ct);
        var ids = echantillons.Select(e => e.Id).ToList();
        var fiches = await db.FichesEnquete.Where(f => ids.Contains(f.IdEchantillon)).ToListAsync(ct);
        if (ReglesEnquete.RaisonRefusPublication(q, p, ReglesEnquete.FichesPubliables(echantillons, fiches).Count) is { } refus) return refus;
        ReglesEnquete.Appliquer(q!, p, horloge.GetUtcNow().UtcDateTime);
        return null;
    }
}

public sealed class GestionnaireTirerEchantillon(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsEnquetes.TirerEchantillon;
    public string Permission => CatalogueDroits.Enquete.GenererFichesEnquete;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<TirageEchantillon>(operation) is not { } t) return "Contenu de l'opération illisible.";
        var facture = await db.Factures.Include(f => f.Dossiers).FirstOrDefaultAsync(f => f.Id == t.IdFacture, ct);
        var questionnaire = await db.Questionnaires.FirstOrDefaultAsync(q => q.Id == t.IdQuestionnaire, ct);
        var existant = await db.Echantillons.AnyAsync(e => e.IdFacture == t.IdFacture && e.Statut != StatutEchantillon.Annule && !e.EstSupprime, ct);
        if (ReglesEnquete.RaisonRefusTirage(facture, questionnaire, t.Effectif, existant) is { } refus) return refus;
        // Le serveur rejoue le tirage avec la même graine : un poste ne peut pas choisir « ses » patients
        if (!ReglesEnquete.TirageConforme(t, facture!))
            return "Le tirage ne correspond pas aux dossiers de la facture (ils ont changé entre-temps ?). Refaites le tirage.";

        var (echantillon, fiches) = ReglesEnquete.Creer(t, facture!, acteur.Id, horloge.GetUtcNow().UtcDateTime);
        db.Echantillons.Add(echantillon);
        db.FichesEnquete.AddRange(fiches);
        return null;
    }
}

public sealed class GestionnaireChangerEchantillon(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsEnquetes.ChangerEchantillon;
    public string Permission => ""; // une permission par action : vérifiée plus bas

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<ChangementEchantillon>(operation) is not { } c) return "Contenu de l'opération illisible.";
        var droit = ReglesEnquete.PermissionPour(c.Action);
        if (!acteur.APermission(droit)) return $"Permission manquante : {droit}.";
        var e = await db.Echantillons.FirstOrDefaultAsync(x => x.Id == c.IdEchantillon, ct);
        var enqueteurExiste = c.IdEnqueteur is { } id && await db.Agents.AnyAsync(a => a.Id == id && !a.EstSupprime, ct);
        var aujourdhui = JourServeur.Aujourdhui(horloge);
        if (ReglesEnquete.RaisonRefusChangement(e, c, aujourdhui, enqueteurExiste) is { } refus) return refus;
        var fiches = await db.FichesEnquete.Where(f => f.IdEchantillon == c.IdEchantillon).ToListAsync(ct);
        ReglesEnquete.Appliquer(e!, fiches, c, aujourdhui);
        return null;
    }
}

public sealed class GestionnaireSaisirIdentite(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsEnquetes.SaisirIdentite;
    public string Permission => CatalogueDroits.Enquete.CorrigerIdentiteEnquete;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<SaisieIdentite>(operation) is not { } s) return "Contenu de l'opération illisible.";
        var fiche = await db.FichesEnquete.FirstOrDefaultAsync(f => f.Id == s.IdFiche, ct);
        var echantillon = fiche is null ? null : await db.Echantillons.FirstOrDefaultAsync(e => e.Id == fiche.IdEchantillon, ct);
        var aujourdhui = JourServeur.Aujourdhui(horloge);
        if ((fiche is null ? "Fiche introuvable." : ReglesEnquete.RaisonRefusFiche(echantillon) ?? ReglesEnquete.ControlerIdentite(s, aujourdhui)) is { } refus)
            return refus;
        ReglesEnquete.Appliquer(fiche!, s, aujourdhui);
        return null;
    }
}

public sealed class GestionnaireSaisirReponses(TimeProvider horloge) : IGestionnaireOperation
{
    public string TypeOperation => OperationsEnquetes.SaisirReponses;
    public string Permission => CatalogueDroits.Enquete.SaisirReponses;

    public async Task<string?> AppliquerAsync(OperationSynchro operation, Acteur acteur, EupfassDbContext db, CancellationToken ct)
    {
        if (Contenu.Lire<SaisieReponses>(operation) is not { } s) return "Contenu de l'opération illisible.";
        var fiche = await db.FichesEnquete.FirstOrDefaultAsync(f => f.Id == s.IdFiche, ct);
        var echantillon = fiche is null ? null : await db.Echantillons.FirstOrDefaultAsync(e => e.Id == fiche.IdEchantillon, ct);
        var questionnaire = echantillon is null ? null : await db.Questionnaires.FirstOrDefaultAsync(q => q.Id == echantillon.IdQuestionnaire, ct);
        var questions = questionnaire is null ? [] : ReglesQuestionnaire.Questions(questionnaire);
        var aujourdhui = JourServeur.Aujourdhui(horloge);
        if ((fiche is null ? "Fiche introuvable." : ReglesEnquete.RaisonRefusFiche(echantillon) ?? ReglesEnquete.RaisonRefusReponses(fiche, questions, s, aujourdhui)) is { } refus)
            return refus;
        ReglesEnquete.Appliquer(fiche!, questions, s, aujourdhui);
        return null;
    }
}
