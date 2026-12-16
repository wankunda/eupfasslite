using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Enquetes;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Modules.Prestations;

/// <summary>Une ligne de la liste des échantillons.</summary>
public sealed record EchantillonResume(Echantillon Echantillon, string Structure, string Questionnaire, string? Enqueteur,
    int NbFiches, int NbCompletes, int NbRepondues);

/// <summary>Tout ce que l'écran d'un échantillon affiche.</summary>
public sealed record DetailEchantillon(Echantillon Echantillon, string Structure, Questionnaire Questionnaire, List<QuestionEnquete> Questions,
    List<FicheEnquete> Fiches, string? Enqueteur);

/// <summary>Une facture sur laquelle on peut tirer un échantillon.</summary>
public sealed record FactureTirable(Guid Id, string NumFacture, string Structure, string Periode, int NbValides);

/// <summary>
/// L'enquête communautaire sur le poste, hors ligne. Même schéma que le reste : la règle du Domaine,
/// le changement local, l'opération mise en file, un seul enregistrement. Le serveur refait tout.
/// </summary>
public sealed class ServiceEnquetesPoste(BaseLocale db, SessionPoste session, TimeProvider horloge)
{
    public DateOnly Aujourdhui => DateOnly.FromDateTime(horloge.GetLocalNow().DateTime);
    // Codes de la Suite : « gérer » = l'une des permissions du validateur ; chaque action vérifie la sienne
    public bool PeutGerer => A(CatalogueDroits.Enquete.GererQuestionnairesEnquete) || A(CatalogueDroits.Enquete.GenererFichesEnquete)
        || A(CatalogueDroits.Enquete.ConfierEchantillonsOps) || A(CatalogueDroits.Enquete.CloturerEnquete) || A(CatalogueDroits.Enquete.AnonymiserEnquete);
    public bool PeutGererQuestionnaires => A(CatalogueDroits.Enquete.GererQuestionnairesEnquete);
    public bool PeutPublierQuestionnaires => A(CatalogueDroits.Enquete.PublierQuestionnaireEnquete);
    public bool PeutTirer => A(CatalogueDroits.Enquete.GenererFichesEnquete);
    public bool PeutSaisir => A(CatalogueDroits.Enquete.SaisirReponses) || A(CatalogueDroits.Enquete.CorrigerIdentiteEnquete);

    private bool A(string permission) => session.APermission(permission);
    public bool PeutPublier => session.APermission(CatalogueDroits.Enquete.PublierResultatsEnquete);

    private const string RefusGerer = "Vous n'avez pas la permission de gérer les enquêtes.";
    private const string RefusSaisir = "Vous n'avez pas la permission de compléter les fiches d'enquête.";

    // ---------------------------------------------------------------- questionnaires

    public Task<List<Questionnaire>> ListerQuestionnairesAsync(CancellationToken ct = default) =>
        db.Questionnaires.AsNoTracking().Where(q => !q.EstSupprime).OrderBy(q => q.Statut).ThenBy(q => q.Intitule).ToListAsync(ct);

    public Task<Questionnaire?> QuestionnaireAsync(Guid id, CancellationToken ct = default) =>
        db.Questionnaires.AsNoTracking().FirstOrDefaultAsync(q => q.Id == id, ct);

    public async Task<string?> EnregistrerQuestionnaireAsync(SaisieQuestionnaire s, CancellationToken ct = default)
    {
        if (!PeutGererQuestionnaires) return RefusGerer;
        var existant = await db.Questionnaires.FirstOrDefaultAsync(q => q.Id == s.IdQuestionnaire, ct);
        if (ReglesQuestionnaire.RaisonRefusSaisie(s, existant) is { } refus) return refus;
        if (ReglesQuestionnaire.Appliquer(s, existant) is { } nouveau) db.Questionnaires.Add(nouveau);
        return await Outils.EnfilerAsync(db, OperationsEnquetes.EnregistrerQuestionnaire, s.IdQuestionnaire, s, ct);
    }

    public async Task<string?> ChangerQuestionnaireAsync(ChangementQuestionnaire c, CancellationToken ct = default)
    {
        if (!PeutPublierQuestionnaires) return RefusGerer;
        var q = await db.Questionnaires.FirstOrDefaultAsync(x => x.Id == c.IdQuestionnaire, ct);
        if (ReglesQuestionnaire.RaisonRefusChangement(q, c) is { } refus) return refus;
        ReglesQuestionnaire.Appliquer(q!, c);
        return await Outils.EnfilerAsync(db, OperationsEnquetes.ChangerQuestionnaire, c.IdQuestionnaire, c, ct);
    }

    public async Task<string?> PublierResultatsAsync(PublicationResultats p, CancellationToken ct = default)
    {
        if (!PeutPublier) return "Vous n'avez pas la permission de publier les résultats.";
        var q = await db.Questionnaires.FirstOrDefaultAsync(x => x.Id == p.IdQuestionnaire, ct);
        var (echantillons, fiches) = await EchantillonsEtFichesAsync(p.IdQuestionnaire, ct);
        if (ReglesEnquete.RaisonRefusPublication(q, p, ReglesEnquete.FichesPubliables(echantillons, fiches).Count) is { } refus) return refus;
        ReglesEnquete.Appliquer(q!, p, horloge.GetUtcNow().UtcDateTime);
        return await Outils.EnfilerAsync(db, OperationsEnquetes.PublierResultats, p.IdQuestionnaire, p, ct);
    }

    /// <summary>Résultats internes (textes libres compris) : fiches répondues des échantillons non annulés.</summary>
    public async Task<(ResultatsQuestionnaire Resultats, int NbPubliables)?> ResultatsAsync(Guid idQuestionnaire, CancellationToken ct = default)
    {
        var q = await QuestionnaireAsync(idQuestionnaire, ct);
        if (q is null) return null;
        var (echantillons, fiches) = await EchantillonsEtFichesAsync(idQuestionnaire, ct);
        var actifs = echantillons.Where(e => e.Statut != StatutEchantillon.Annule).Select(e => e.Id).ToHashSet();
        var repondues = fiches.Where(f => f.Statut == StatutFiche.Repondue && actifs.Contains(f.IdEchantillon)).ToList();
        return (ResultatsEnquete.Calculer(q, repondues, avecTextes: true), ReglesEnquete.FichesPubliables(echantillons, fiches).Count);
    }

    private async Task<(List<Echantillon>, List<FicheEnquete>)> EchantillonsEtFichesAsync(Guid idQuestionnaire, CancellationToken ct)
    {
        var echantillons = await db.Echantillons.AsNoTracking().Where(e => e.IdQuestionnaire == idQuestionnaire && !e.EstSupprime).ToListAsync(ct);
        var ids = echantillons.Select(e => e.Id).ToList();
        return (echantillons, await db.FichesEnquete.AsNoTracking().Where(f => ids.Contains(f.IdEchantillon) && !f.EstSupprime).ToListAsync(ct));
    }

    // ---------------------------------------------------------------- tirage et échantillons

    /// <summary>Factures vérifiées (ou plus loin) qui n'ont pas encore d'échantillon actif, et ont au moins un dossier validé.</summary>
    public async Task<List<FactureTirable>> FacturesTirablesAsync(CancellationToken ct = default)
    {
        var avecEchantillon = await db.Echantillons.Where(e => e.Statut != StatutEchantillon.Annule && !e.EstSupprime).Select(e => e.IdFacture).ToListAsync(ct);
        var factures = await db.Factures.AsNoTracking().Include(f => f.Dossiers)
            .Where(f => !f.EstSupprime && (f.Etat == EtatFacture.Verifiee || f.Etat == EtatFacture.Validee || f.Etat == EtatFacture.Payee)
                        && !avecEchantillon.Contains(f.Id))
            .ToListAsync(ct);
        var structures = await NomsStructuresAsync(ct);
        return [.. factures.Select(f => new FactureTirable(f.Id, f.NumFacture, structures.GetValueOrDefault(f.IdStructure, "?"), f.Periode, ReglesEnquete.Eligibles(f).Count))
            .Where(f => f.NbValides > 0).OrderByDescending(f => f.Periode).ThenBy(f => f.Structure)];
    }

    /// <returns>L'identifiant du nouvel échantillon, ou la raison du refus.</returns>
    public async Task<(Guid? Id, string? Refus)> TirerAsync(Guid idFacture, Guid idQuestionnaire, int effectif, CancellationToken ct = default)
    {
        if (!PeutTirer) return (null, RefusGerer);
        var facture = await db.Factures.Include(f => f.Dossiers).FirstOrDefaultAsync(f => f.Id == idFacture, ct);
        var questionnaire = await db.Questionnaires.FirstOrDefaultAsync(q => q.Id == idQuestionnaire, ct);
        var existant = await db.Echantillons.AnyAsync(e => e.IdFacture == idFacture && e.Statut != StatutEchantillon.Annule && !e.EstSupprime, ct);
        if (ReglesEnquete.RaisonRefusTirage(facture, questionnaire, effectif, existant) is { } refus) return (null, refus);

        // La graine est tirée ICI, au hasard ; elle part avec l'opération pour que le serveur refasse le même tirage
        var graine = ReglesEnquete.NouvelleGraine();
        var tires = ReglesEnquete.Tirer(ReglesEnquete.Eligibles(facture!), effectif, graine);
        var t = new TirageEchantillon(Guid.CreateVersion7(), idFacture, idQuestionnaire, effectif, graine, tires);
        var (echantillon, fiches) = ReglesEnquete.Creer(t, facture!, session.Utilisateur!.Id, horloge.GetUtcNow().UtcDateTime);
        db.Echantillons.Add(echantillon);
        db.FichesEnquete.AddRange(fiches);
        return (echantillon.Id, await Outils.EnfilerAsync(db, OperationsEnquetes.TirerEchantillon, echantillon.Id, t, ct));
    }

    public async Task<List<EchantillonResume>> ListerEchantillonsAsync(CancellationToken ct = default)
    {
        var echantillons = await db.Echantillons.AsNoTracking().Where(e => !e.EstSupprime).OrderByDescending(e => e.DateTirage).ToListAsync(ct);
        var fiches = (await db.FichesEnquete.AsNoTracking().Where(f => !f.EstSupprime).Select(f => new { f.IdEchantillon, f.Statut }).ToListAsync(ct))
            .ToLookup(f => f.IdEchantillon);
        var structures = await NomsStructuresAsync(ct);
        var questionnaires = await db.Questionnaires.AsNoTracking().ToDictionaryAsync(q => q.Id, q => q.Intitule, ct);
        var agents = await db.Agents.AsNoTracking().ToDictionaryAsync(a => a.Id, a => a.NomComplet, ct);
        return [.. echantillons.Select(e => new EchantillonResume(e, structures.GetValueOrDefault(e.IdStructure, "?"),
            questionnaires.GetValueOrDefault(e.IdQuestionnaire, "?"), e.IdEnqueteur is { } id ? agents.GetValueOrDefault(id) : null,
            fiches[e.Id].Count(), fiches[e.Id].Count(f => f.Statut != StatutFiche.AComplete), fiches[e.Id].Count(f => f.Statut == StatutFiche.Repondue)))];
    }

    public async Task<DetailEchantillon?> DetailAsync(Guid idEchantillon, CancellationToken ct = default)
    {
        var e = await db.Echantillons.AsNoTracking().FirstOrDefaultAsync(x => x.Id == idEchantillon, ct);
        if (e is null) return null;
        var q = await db.Questionnaires.AsNoTracking().FirstAsync(x => x.Id == e.IdQuestionnaire, ct);
        var fiches = await db.FichesEnquete.AsNoTracking().Where(f => f.IdEchantillon == e.Id && !f.EstSupprime).OrderBy(f => f.Rang).ToListAsync(ct);
        var structure = await db.Structures.Where(s => s.Id == e.IdStructure).Select(s => s.Nom).FirstOrDefaultAsync(ct) ?? "?";
        var enqueteur = e.IdEnqueteur is { } id ? await db.Agents.Where(a => a.Id == id).Select(a => a.NomComplet).FirstOrDefaultAsync(ct) : null;
        return new(e, structure, q, ReglesQuestionnaire.Questions(q), fiches, enqueteur);
    }

    public Task<List<Agent>> EnqueteursAsync(CancellationToken ct = default) =>
        db.Agents.AsNoTracking().Where(a => !a.EstSupprime && a.EstActif).OrderBy(a => a.NomComplet).ToListAsync(ct);

    public async Task<string?> ChangerEchantillonAsync(ChangementEchantillon c, CancellationToken ct = default)
    {
        if (!A(ReglesEnquete.PermissionPour(c.Action))) return RefusGerer;
        var e = await db.Echantillons.FirstOrDefaultAsync(x => x.Id == c.IdEchantillon, ct);
        var enqueteurExiste = c.IdEnqueteur is { } id && await db.Agents.AnyAsync(a => a.Id == id && !a.EstSupprime, ct);
        if (ReglesEnquete.RaisonRefusChangement(e, c, Aujourdhui, enqueteurExiste) is { } refus) return refus;
        var fiches = await db.FichesEnquete.Where(f => f.IdEchantillon == c.IdEchantillon).ToListAsync(ct);
        ReglesEnquete.Appliquer(e!, fiches, c, Aujourdhui);
        return await Outils.EnfilerAsync(db, OperationsEnquetes.ChangerEchantillon, c.IdEchantillon, c, ct);
    }

    // ---------------------------------------------------------------- fiches

    public async Task<string?> SaisirIdentiteAsync(SaisieIdentite s, CancellationToken ct = default)
    {
        if (!A(CatalogueDroits.Enquete.CorrigerIdentiteEnquete)) return RefusSaisir;
        var fiche = await db.FichesEnquete.FirstOrDefaultAsync(f => f.Id == s.IdFiche, ct);
        if (fiche is null) return "Fiche introuvable.";
        var echantillon = await db.Echantillons.FirstOrDefaultAsync(e => e.Id == fiche.IdEchantillon, ct);
        if ((ReglesEnquete.RaisonRefusFiche(echantillon) ?? ReglesEnquete.ControlerIdentite(s, Aujourdhui)) is { } refus) return refus;
        ReglesEnquete.Appliquer(fiche, s, Aujourdhui);
        return await Outils.EnfilerAsync(db, OperationsEnquetes.SaisirIdentite, fiche.Id, s, ct);
    }

    public async Task<string?> SaisirReponsesAsync(SaisieReponses s, CancellationToken ct = default)
    {
        if (!A(CatalogueDroits.Enquete.SaisirReponses)) return RefusSaisir;
        var fiche = await db.FichesEnquete.FirstOrDefaultAsync(f => f.Id == s.IdFiche, ct);
        if (fiche is null) return "Fiche introuvable.";
        var echantillon = await db.Echantillons.FirstOrDefaultAsync(e => e.Id == fiche.IdEchantillon, ct);
        var questionnaire = echantillon is null ? null : await db.Questionnaires.FirstOrDefaultAsync(q => q.Id == echantillon.IdQuestionnaire, ct);
        var questions = questionnaire is null ? [] : ReglesQuestionnaire.Questions(questionnaire);
        if ((ReglesEnquete.RaisonRefusFiche(echantillon) ?? ReglesEnquete.RaisonRefusReponses(fiche, questions, s, Aujourdhui)) is { } refus) return refus;
        ReglesEnquete.Appliquer(fiche, questions, s, Aujourdhui);
        return await Outils.EnfilerAsync(db, OperationsEnquetes.SaisirReponses, fiche.Id, s, ct);
    }

    private Task<Dictionary<Guid, string>> NomsStructuresAsync(CancellationToken ct) =>
        db.Structures.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Nom, ct);
}
