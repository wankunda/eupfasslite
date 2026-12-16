using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Presence;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Modules.Prestations;
using Eupfass.Poste.Session;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Modules.Presence;

/// <summary>Une absence avec le nom de l'agent (écran Absences).</summary>
public sealed record LigneAbsence(Absence Absence, string Agent);

/// <summary>Une sortie ou une visite avec le nom de l'agent.</summary>
public sealed record LigneSortie(Sortie Sortie, string Agent);
public sealed record LigneVisite(Visite Visite, string Agent);

/// <summary>Ce que la clôture de la journée va faire (montré AVANT de clôturer).</summary>
public sealed record ApercuCloture(List<LignePresence> Departs, List<LignePresence> SortiesNonRevenues, List<LignePresence> Absents);

/// <summary>
/// Absences, sorties, visites et clôture de la journée sur le poste (hors ligne). Même recette que
/// ServicePresencePoste : permission, règle du Domaine, base locale, opération mise en file.
/// </summary>
public sealed class ServiceRegistrePoste(BaseLocale db, SessionPoste session, TimeProvider horloge, ServicePresencePoste presence)
{
    private const string Module = global::Eupfass.Domaine.Commun.Modules.Presence;

    public DateTime Maintenant => horloge.GetLocalNow().DateTime;
    public DateOnly Aujourdhui => DateOnly.FromDateTime(Maintenant);
    private TimeOnly Heure => TimeOnly.FromDateTime(Maintenant);

    // Codes de la Suite. « Tenir le registre » = l'une des permissions de l'accueil ; chaque action vérifie la sienne.
    public bool TientLeRegistre => A(CatalogueDroits.Presence.PointerArrivee) || A(CatalogueDroits.Presence.PointerDepart)
        || A(CatalogueDroits.Presence.NoterSortie) || A(CatalogueDroits.Presence.NoterVisite) || A(CatalogueDroits.Presence.NoterDepartVisiteur);
    public bool PeutSaisirAbsences => A(CatalogueDroits.Presence.SaisirAbsenceApprouvee);
    public bool PeutModifierAbsences => A(CatalogueDroits.Presence.ModifierAbsence);
    public bool PeutAnnulerAbsences => A(CatalogueDroits.Presence.AnnulerAbsence);
    public bool PeutDecider => A(CatalogueDroits.Presence.ApprouverAbsence) || A(CatalogueDroits.Presence.RefuserAbsence);
    public bool PeutCorriger => A(CatalogueDroits.Presence.CorrigerSortie);
    public bool PeutNoterSorties => A(CatalogueDroits.Presence.NoterSortie);
    public bool PeutNoterVisites => A(CatalogueDroits.Presence.NoterVisite);
    public bool PeutNoterDepartsVisiteurs => A(CatalogueDroits.Presence.NoterDepartVisiteur);
    public bool PeutCloturer => A(CatalogueDroits.Presence.PointerDepart);

    private bool A(string permission) => session.APermission(permission);
    public Guid IdCompte => session.Utilisateur?.Id ?? Guid.Empty;

    public Task<List<Agent>> AgentsActifsAsync(CancellationToken ct = default)
        => db.Agents.AsNoTracking().Where(a => !a.EstSupprime && a.EstActif).OrderBy(a => a.NomComplet).ToListAsync(ct);

    // ======================================================================== absences

    /// <summary>Les absences qui touchent la période (les plus récentes d'abord).</summary>
    public async Task<List<LigneAbsence>> AbsencesAsync(DateOnly du, DateOnly au, CancellationToken ct = default)
    {
        var noms = await NomsAsync(ct);
        return [.. (await db.Absences.AsNoTracking().Where(a => !a.EstSupprime && a.DateDebut <= au && a.DateFin >= du).ToListAsync(ct))
            .OrderByDescending(a => a.DateDebut).Select(a => new LigneAbsence(a, noms.GetValueOrDefault(a.IdAgent, "Agent inconnu")))];
    }

    /// <summary>Absences en attente de décision (surtout les « non justifiées » de la clôture).</summary>
    public async Task<int> AbsencesADeciderAsync(CancellationToken ct = default)
        => await db.Absences.CountAsync(a => !a.EstSupprime && a.Statut == StatutAbsence.Demandee, ct);

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> EnregistrerAbsenceAsync(SaisieAbsence s, CancellationToken ct = default)
    {
        if (!A(ReglesRegistre.PermissionSaisie(s.Type))) return "Vous n'avez pas la permission d'enregistrer ce type d'absence.";
        var agent = await db.Agents.FirstOrDefaultAsync(a => a.Id == s.IdAgent, ct);
        var autres = await db.Absences.Where(a => a.IdAgent == s.IdAgent).ToListAsync(ct);
        if (ReglesRegistre.RaisonRefusSaisie(s, agent, autres) is { } refus) return refus;

        db.Absences.Add(ReglesRegistre.Creer(s, IdCompte, session.Utilisateur?.NomComplet, DateTime.UtcNow));
        return await Outils.EnfilerAsync(db, OperationsPresence.EnregistrerAbsence, s.IdAbsence, s, ct, Module);
    }

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> ModifierAbsenceAsync(SaisieAbsence s, CancellationToken ct = default)
    {
        if (!PeutModifierAbsences) return "Vous n'avez pas la permission de modifier les absences.";
        var absence = await db.Absences.FirstOrDefaultAsync(a => a.Id == s.IdAbsence, ct);
        var agent = await db.Agents.FirstOrDefaultAsync(a => a.Id == s.IdAgent, ct);
        var autres = await db.Absences.Where(a => a.IdAgent == s.IdAgent && a.Id != s.IdAbsence).ToListAsync(ct);
        if (ReglesRegistre.RaisonRefusModification(s, absence, agent, autres) is { } refus) return refus;

        ReglesRegistre.Appliquer(s, absence!, IdCompte, session.Utilisateur?.NomComplet, DateTime.UtcNow);
        return await Outils.EnfilerAsync(db, OperationsPresence.ModifierAbsence, s.IdAbsence, s, ct, Module);
    }

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> AnnulerAbsenceAsync(Guid idAbsence, string? motif, CancellationToken ct = default)
    {
        if (!PeutAnnulerAbsences) return "Vous n'avez pas la permission d'annuler les absences.";
        var c = new AnnulationAbsence(idAbsence, motif);
        var absence = await db.Absences.FirstOrDefaultAsync(a => a.Id == idAbsence, ct);
        if (ReglesRegistre.RaisonRefusAnnulation(absence) is { } refus) return refus;
        ReglesRegistre.Appliquer(c, absence!);
        return await Outils.EnfilerAsync(db, OperationsPresence.AnnulerAbsence, idAbsence, c, ct, Module);
    }

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> DeciderAbsenceAsync(Guid idAbsence, DecisionAbsence decision, string? commentaire, CancellationToken ct = default)
    {
        if (!A(ReglesRegistre.PermissionDecision(decision))) return decision == DecisionAbsence.Approuver
            ? "Vous n'avez pas la permission d'approuver une absence." : "Vous n'avez pas la permission de refuser une absence.";
        var d = new DecisionSurAbsence(idAbsence, decision, commentaire);
        var absence = await db.Absences.FirstOrDefaultAsync(a => a.Id == idAbsence, ct);
        if (ReglesRegistre.RaisonRefusDecision(d, absence, IdCompte) is { } refus) return refus;
        ReglesRegistre.Appliquer(d, absence!, IdCompte, session.Utilisateur?.NomComplet, DateTime.UtcNow);
        return await Outils.EnfilerAsync(db, OperationsPresence.DeciderAbsence, idAbsence, d, ct, Module);
    }

    // ======================================================================== sorties

    public async Task<List<LigneSortie>> SortiesAsync(DateOnly du, DateOnly au, CancellationToken ct = default)
    {
        var noms = await NomsAsync(ct);
        return [.. (await db.Sorties.AsNoTracking().Where(x => !x.EstSupprime && x.Jour >= du && x.Jour <= au).ToListAsync(ct))
            .OrderBy(x => x.Retour is not null).ThenByDescending(x => x.Jour).ThenByDescending(x => x.Depart)
            .Select(x => new LigneSortie(x, noms.GetValueOrDefault(x.IdAgent, "Agent inconnu")))];
    }

    /// <summary>Note la sortie d'un agent (et de ceux qui l'accompagnent), à l'heure du poste.</summary>
    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> EnregistrerSortieAsync(IReadOnlyList<Guid> idsAgents, string? destination, string? moyenTransport,
        string? engin, string? accompagnateurExterieur, string? observation, CancellationToken ct = default)
    {
        if (!PeutNoterSorties) return "Vous n'avez pas la permission de noter les sorties.";
        var s = new SaisieSortie(Guid.CreateVersion7(), [.. idsAgents.Select(id => new SortieMembre(Guid.CreateVersion7(), id))],
            Aujourdhui, Heure, destination, moyenTransport, engin, accompagnateurExterieur, observation);
        var agents = await db.Agents.Where(a => idsAgents.Contains(a.Id)).ToDictionaryAsync(a => a.Id, ct);
        var enCours = (await db.Sorties.Where(x => idsAgents.Contains(x.IdAgent) && x.Jour == s.Jour && x.Retour == null && !x.EstSupprime)
            .Select(x => x.IdAgent).ToListAsync(ct)).ToHashSet();
        if (s.Membres.Count == 0) return "Choisissez l'agent qui sort.";
        foreach (var m in s.Membres)
            if (ReglesRegistre.RaisonRefusSortie(s, agents.GetValueOrDefault(m.IdAgent), enCours.Contains(m.IdAgent)) is { } refus) return refus;

        db.Sorties.AddRange(ReglesRegistre.Creer(s, agents.ToDictionary(a => a.Key, a => a.Value.NomComplet), session.Utilisateur?.NomComplet));
        return await Outils.EnfilerAsync(db, OperationsPresence.EnregistrerSortie, s.IdGroupe, s, ct, Module);
    }

    /// <summary>Retour de l'agent, à l'heure du poste. groupe = true : tout le groupe encore sorti rentre.</summary>
    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> NoterRetourAsync(Guid idSortie, bool groupe = false, string? observation = null, CancellationToken ct = default)
    {
        if (!PeutNoterSorties) return "Vous n'avez pas la permission de noter les sorties.";
        var sortie = await db.Sorties.FirstOrDefaultAsync(x => x.Id == idSortie, ct);
        var aRentrer = groupe && sortie?.IdGroupe is { } idGroupe
            ? await db.Sorties.Where(x => x.IdGroupe == idGroupe && x.Retour == null && !x.EstSupprime).ToListAsync(ct)
            : sortie is null ? [] : [sortie];
        if (aRentrer.Count == 0) return ReglesRegistre.RaisonRefusRetour(new RetourSortie(idSortie, Heure, observation), sortie) ?? "Sortie déjà terminée.";
        foreach (var x in aRentrer)
        {
            var r = new RetourSortie(x.Id, Heure < x.Depart ? x.Depart : Heure, observation);
            if (ReglesRegistre.RaisonRefusRetour(r, x) is { } refus) return refus;
            ReglesRegistre.Appliquer(r, x);
            db.OperationsEnAttente.Add(Operation(OperationsPresence.NoterRetourSortie, x.Id, r));
        }
        await db.SaveChangesAsync(ct);
        return null;
    }

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> CorrigerSortieAsync(Guid idSortie, bool annuler, TimeOnly depart, TimeOnly? retour, string motif, CancellationToken ct = default)
    {
        if (!PeutCorriger) return "Vous n'avez pas la permission de corriger le registre.";
        var c = new CorrectionSortie(idSortie, annuler, depart, retour, motif);
        var sortie = await db.Sorties.FirstOrDefaultAsync(x => x.Id == idSortie && !x.EstSupprime, ct);
        if (ReglesRegistre.RaisonRefusCorrection(c, sortie) is { } refus) return refus;
        ReglesRegistre.Appliquer(c, sortie!, session.Utilisateur?.NomComplet);
        return await Outils.EnfilerAsync(db, OperationsPresence.CorrigerSortie, idSortie, c, ct, Module);
    }

    // ======================================================================== visites

    public async Task<List<LigneVisite>> VisitesAsync(DateOnly du, DateOnly au, CancellationToken ct = default)
    {
        var noms = await NomsAsync(ct);
        return [.. (await db.Visites.AsNoTracking().Where(x => !x.EstSupprime && x.Jour >= du && x.Jour <= au).ToListAsync(ct))
            .OrderBy(x => x.Depart is not null).ThenByDescending(x => x.Jour).ThenByDescending(x => x.Arrivee)
            .Select(x => new LigneVisite(x, noms.GetValueOrDefault(x.IdAgent, "Agent inconnu")))];
    }

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> EnregistrerVisiteAsync(Guid idAgent, string visiteur, string? telephone, string? raison, CancellationToken ct = default)
    {
        if (!PeutNoterVisites) return "Vous n'avez pas la permission de noter les visites.";
        var v = new SaisieVisite(Guid.CreateVersion7(), idAgent, Aujourdhui, Heure, visiteur, telephone, raison);
        var agent = await db.Agents.FirstOrDefaultAsync(a => a.Id == idAgent, ct);
        if (ReglesRegistre.RaisonRefusVisite(v, agent) is { } refus) return refus;
        db.Visites.Add(ReglesRegistre.Creer(v, session.Utilisateur?.NomComplet));
        return await Outils.EnfilerAsync(db, OperationsPresence.EnregistrerVisite, v.IdVisite, v, ct, Module);
    }

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> NoterDepartVisiteurAsync(Guid idVisite, string? observation = null, CancellationToken ct = default)
    {
        if (!PeutNoterDepartsVisiteurs) return "Vous n'avez pas la permission de noter le départ d'un visiteur.";
        var visite = await db.Visites.FirstOrDefaultAsync(x => x.Id == idVisite, ct);
        var d = new DepartVisiteur(idVisite, visite is not null && Heure < visite.Arrivee ? visite.Arrivee : Heure, observation);
        if (ReglesRegistre.RaisonRefusDepart(d, visite) is { } refus) return refus;
        ReglesRegistre.Appliquer(d, visite!);
        return await Outils.EnfilerAsync(db, OperationsPresence.NoterDepartVisiteur, idVisite, d, ct, Module);
    }

    // ======================================================================== clôture de la journée

    /// <summary>
    /// Ce que fera la clôture (règle de la Suite, fin de garde « Clôture de la journée ») :
    /// départ des agents encore présents, retour des sorties non revenues (« N'est jamais revenu »),
    /// absence non justifiée pour les agents attendus qui ne sont pas venus.
    /// </summary>
    public async Task<ApercuCloture> ApercuClotureAsync(CancellationToken ct = default)
    {
        var lignes = await presence.PresencesDuJourAsync(Aujourdhui, ct: ct);
        return new ApercuCloture(
            [.. lignes.Where(l => l.Etat is EtatJourAgent.Present or EtatJourAgent.EnSortie)],
            [.. lignes.Where(l => l.SortieEnCours is not null)],
            [.. lignes.Where(l => ReglesRegistre.EstAbsentALaCloture(l.Agent.EstActif, l.Etat != EtatJourAgent.NonArrive,
                aDejaUneAbsence: l.Absence is not null && !l.EnMission, enMission: l.EnMission, estGardien: l.EstGardien))]);
    }

    /// <summary>Clôture la journée : chaque action passe par les règles habituelles. Renvoie le bilan ou la raison du refus.</summary>
    public async Task<(bool Reussi, string Message)> CloturerJourneeAsync(CancellationToken ct = default)
    {
        if (!PeutCloturer) return (false, "Vous n'avez pas la permission de clôturer la journée.");
        var apercu = await ApercuClotureAsync(ct);
        var erreurs = new List<string>();

        foreach (var l in apercu.SortiesNonRevenues)
            if (await NoterRetourAsync(l.SortieEnCours!.Id, observation: ReglesRegistre.ObservationSortieNonRevenue, ct: ct) is { } refus)
                erreurs.Add($"{l.Agent.NomComplet} : {refus}");
        foreach (var l in apercu.Departs)
            if (await presence.PointerAsync(l.Agent.Id, TypePointage.Sortie, ReglesRegistre.ObservationDepartALaCloture, ct) is { } refus)
                erreurs.Add($"{l.Agent.NomComplet} : {refus}");
        foreach (var l in apercu.Absents)
        {
            var s = new SaisieAbsence(Guid.CreateVersion7(), l.Agent.Id, TypeAbsence.NonJustifiee, Aujourdhui, Aujourdhui,
                ReglesRegistre.MotifAbsenceALaCloture(Aujourdhui));
            if (await EnregistrerAbsenceAsync(s, ct) is { } refus) erreurs.Add($"{l.Agent.NomComplet} : {refus}");
        }

        var message = $"Journée du {Aujourdhui:dd/MM/yyyy} clôturée : {apercu.Departs.Count} départ(s), "
                      + $"{apercu.SortiesNonRevenues.Count} sortie(s) fermée(s), {apercu.Absents.Count} absence(s) non justifiée(s).";
        return erreurs.Count == 0 ? (true, message) : (false, message + " Refus : " + string.Join(" ", erreurs));
    }

    // ======================================================================== outils

    private Task<Dictionary<Guid, string>> NomsAsync(CancellationToken ct)
        => db.Agents.AsNoTracking().ToDictionaryAsync(a => a.Id, a => a.NomComplet, ct);

    private static OperationEnAttente Operation<T>(string type, Guid id, T donnees) => new()
    {
        Module = Module,
        TypeOperation = type,
        EntiteId = id,
        DonneesJson = System.Text.Json.JsonSerializer.Serialize(donnees),
    };
}
