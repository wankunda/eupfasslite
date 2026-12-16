using D = Eupfass.Domaine.Administration.CatalogueDroits;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using Eupfass.Domaine.Commun;

namespace Eupfass.Domaine.Presence;

// Module Présence, partie 2 : absences, sorties et visites (règles reprises de la Suite, ReglesPersonnel).
// Comme pour les pointages, c'est l'accueil qui tient le registre (décision du 16/12/2026) ; la RH saisit
// et décide les absences.

/// <summary>Nature d'une absence (valeurs de la Suite, sans « mise à pied » ni « congé collectif » : pas de RH/paie dans Lite).</summary>
public enum TypeAbsence
{
    [Description("Congé annuel")] Conge = 0,
    [Description("Maladie")] Maladie = 1,
    [Description("Maternité")] Maternite = 2,
    [Description("Formation")] Formation = 3,
    [Description("Raison familiale")] RaisonFamiliale = 4,
    [Description("Autre")] Autre = 5,
    /// <summary>Notée par l'accueil à la clôture de la journée : l'agent n'a pas pointé son arrivée.</summary>
    [Description("Absence non justifiée")] NonJustifiee = 6,
}

public enum StatutAbsence
{
    [Description("Demandée")] Demandee = 0,
    [Description("Approuvée")] Approuvee = 1,
    [Description("Refusée")] Refusee = 2,
    [Description("Annulée")] Annulee = 3,
}

public enum DecisionAbsence { Approuver, Refuser }

/// <summary>
/// Absence d'un agent. Saisie par la RH : approuvée d'office (l'agent a justifié auprès d'elle).
/// « Non justifiée » (clôture de la journée) : attend la décision de la RH.
/// </summary>
public class Absence : Entite
{
    public Guid IdAgent { get; set; }
    public TypeAbsence Type { get; set; }
    public DateOnly DateDebut { get; set; }
    public DateOnly DateFin { get; set; }
    public string? Motif { get; set; }
    public StatutAbsence Statut { get; set; }

    public Guid IdDemandeur { get; set; }
    public string? NomDemandeur { get; set; }
    public DateTime DemandeeLe { get; set; }

    public Guid? IdDecideur { get; set; }
    public string? NomDecideur { get; set; }
    public DateTime? DecideeLe { get; set; }
    public string? CommentaireDecision { get; set; }

    public int NombreJours => DateFin.DayNumber - DateDebut.DayNumber + 1;
}

/// <summary>Sortie d'un agent pendant le service (mission, course...). Sortie de groupe : une sortie par agent, même IdGroupe.</summary>
public class Sortie : Entite
{
    public Guid IdAgent { get; set; }
    public DateOnly Jour { get; set; }
    public TimeOnly Depart { get; set; }
    /// <summary>Vide tant que l'agent n'est pas rentré.</summary>
    public TimeOnly? Retour { get; set; }
    public string? Destination { get; set; }
    public string? MoyenTransport { get; set; }
    /// <summary>Véhicule utilisé (texte libre, ex. « Toyota 1234AB01 ») : pas de module Parc dans Lite.</summary>
    public string? Engin { get; set; }
    /// <summary>Les autres membres du groupe (texte), ou un accompagnateur extérieur.</summary>
    public string? Accompagnateur { get; set; }
    public Guid? IdGroupe { get; set; }
    public string? Observation { get; set; }
    public string? SaisiPar { get; set; }
}

/// <summary>Registre des visiteurs : un visiteur reçu par un agent.</summary>
public class Visite : Entite
{
    public Guid IdAgent { get; set; }
    public DateOnly Jour { get; set; }
    public TimeOnly Arrivee { get; set; }
    /// <summary>Vide tant que le visiteur n'est pas reparti.</summary>
    public TimeOnly? Depart { get; set; }
    public string Visiteur { get; set; } = string.Empty;
    public string? Telephone { get; set; }
    public string? Raison { get; set; }
    public string? Observation { get; set; }
    public string? SaisiPar { get; set; }
}

// ----- Contenus des opérations -----

public sealed record SaisieAbsence(Guid IdAbsence, Guid IdAgent, TypeAbsence Type, DateOnly DateDebut, DateOnly DateFin, string? Motif);
public sealed record AnnulationAbsence(Guid IdAbsence, string? Motif);
public sealed record DecisionSurAbsence(Guid IdAbsence, DecisionAbsence Decision, string? Commentaire);

/// <summary>Une sortie (de groupe si plusieurs agents) : une sortie par agent, identifiants créés sur le poste.</summary>
public sealed record SaisieSortie(Guid IdGroupe, IReadOnlyList<SortieMembre> Membres, DateOnly Jour, TimeOnly Depart,
    string? Destination, string? MoyenTransport, string? Engin, string? AccompagnateurExterieur, string? Observation);
public sealed record SortieMembre(Guid IdSortie, Guid IdAgent);
public sealed record RetourSortie(Guid IdSortie, TimeOnly Retour, string? Observation);
/// <summary>La RH annule (Annuler) ou corrige les heures d'une sortie notée par erreur.</summary>
public sealed record CorrectionSortie(Guid IdSortie, bool Annuler, TimeOnly Depart, TimeOnly? Retour, string Motif);

public sealed record SaisieVisite(Guid IdVisite, Guid IdAgent, DateOnly Jour, TimeOnly Arrivee, string Visiteur, string? Telephone, string? Raison);
public sealed record DepartVisiteur(Guid IdVisite, TimeOnly Depart, string? Observation);

/// <summary>Règles des absences, sorties et visites, les MÊMES sur le poste et sur le serveur.</summary>
public static class ReglesRegistre
{
    /// <summary>Codes de la Suite : approuver (PRES.ApprouverAbsence) ou refuser (PRES.RefuserAbsence) une absence.</summary>
    public static string PermissionDecision(DecisionAbsence decision) =>
        decision == DecisionAbsence.Approuver ? D.Presence.ApprouverAbsence : D.Presence.RefuserAbsence;

    /// <summary>
    /// Saisir une absence : la RH (PRES.SaisirAbsenceApprouvee) ; une absence « non justifiée » est notée par l'accueil
    /// à la clôture de la journée (PRES.PointerDepart, comme les départs de ce moment-là).
    /// </summary>
    public static string PermissionSaisie(TypeAbsence type) =>
        type == TypeAbsence.NonJustifiee ? D.Presence.PointerDepart : D.Presence.SaisirAbsenceApprouvee;

    public const int LongueurMaxMotif = 500;
    public const int LongueurMaxTexte = 250;
    public const string MoyenPersonnel = "Moyen personnel";
    public const string MoyenService = "Véhicule du service";
    public const string APied = "À pied";
    public const string CommentaireApprouveeALaSaisie = "Saisie et approuvée par la RH";
    public const string ObservationSortieNonRevenue = "N'est jamais revenu";
    public const string ObservationDepartALaCloture = "Départ noté à la clôture de la journée";

    // ======================================================================== absences

    /// <summary>Saisie par la RH = approuvée d'office ; non justifiée (clôture) = en attente de la RH.</summary>
    public static StatutAbsence StatutALaSaisie(TypeAbsence type) => type == TypeAbsence.NonJustifiee ? StatutAbsence.Demandee : StatutAbsence.Approuvee;

    public static bool PeutModifier(StatutAbsence s) => s == StatutAbsence.Demandee;
    /// <summary>Une absence approuvée s'annule encore (erreur de saisie, congé reporté).</summary>
    public static bool PeutAnnuler(StatutAbsence s) => s is StatutAbsence.Demandee or StatutAbsence.Approuvee;
    public static bool PeutDecider(StatutAbsence s) => s == StatutAbsence.Demandee;
    public static bool Bloquante(StatutAbsence s) => s is StatutAbsence.Demandee or StatutAbsence.Approuvee;

    public static bool Chevauche(DateOnly debut1, DateOnly fin1, DateOnly debut2, DateOnly fin2) => debut1 <= fin2 && debut2 <= fin1;

    /// <summary>Contrôle d'une saisie (création ou modification). autres = les absences de l'agent (sauf celle-ci).</summary>
    public static string? RaisonRefusSaisie(SaisieAbsence s, Agent? agent, IEnumerable<Absence> autres)
    {
        if (agent is null || agent.EstSupprime) return "Agent introuvable.";
        if (!Enum.IsDefined(s.Type)) return "Type d'absence inconnu.";
        if (s.DateFin < s.DateDebut) return "La date de fin est avant la date de début.";
        if (s.DateFin.DayNumber - s.DateDebut.DayNumber > 366) return "Une absence ne peut pas dépasser un an.";
        if (s.Type == TypeAbsence.NonJustifiee && s.DateDebut != s.DateFin) return "Une absence non justifiée ne couvre qu'une journée.";
        if (s.Motif?.Length > LongueurMaxMotif) return $"Le motif dépasse {LongueurMaxMotif} caractères.";
        var autre = autres.FirstOrDefault(a => a.Id != s.IdAbsence && !a.EstSupprime && Bloquante(a.Statut) && Chevauche(s.DateDebut, s.DateFin, a.DateDebut, a.DateFin));
        return autre is null ? null : $"L'agent a déjà une absence du {autre.DateDebut:dd/MM/yyyy} au {autre.DateFin:dd/MM/yyyy} sur ces jours.";
    }

    public static Absence Creer(SaisieAbsence s, Guid idCompte, string? nom, DateTime maintenant)
    {
        var a = new Absence
        {
            Id = s.IdAbsence, IdAgent = s.IdAgent, Type = s.Type, DateDebut = s.DateDebut, DateFin = s.DateFin,
            Motif = Nettoyer(s.Motif), Statut = StatutALaSaisie(s.Type),
            IdDemandeur = idCompte, NomDemandeur = nom, DemandeeLe = maintenant,
        };
        if (a.Statut == StatutAbsence.Approuvee)
        {
            a.IdDecideur = idCompte;
            a.NomDecideur = nom;
            a.DecideeLe = maintenant;
            a.CommentaireDecision = CommentaireApprouveeALaSaisie;
        }
        return a;
    }

    /// <summary>
    /// Modifier : seulement tant qu'elle n'est pas décidée. Changer une absence non justifiée en absence justifiée
    /// s'appelle « requalifier » (l'agent a apporté un justificatif) : voir <see cref="EstRequalification"/>.
    /// </summary>
    public static string? RaisonRefusModification(SaisieAbsence s, Absence? existante, Agent? agent, IEnumerable<Absence> autres)
    {
        if (existante is null || existante.EstSupprime) return "Absence introuvable.";
        if (existante.IdAgent != s.IdAgent) return "On ne change pas l'agent d'une absence : annulez-la et saisissez-en une autre.";
        if (!PeutModifier(existante.Statut)) return $"Cette absence est déjà « {Libelle(existante.Statut)} » : elle ne se modifie plus.";
        return RaisonRefusSaisie(s, agent, autres);
    }

    public static bool EstRequalification(Absence existante, SaisieAbsence s) => existante.Type == TypeAbsence.NonJustifiee && s.Type != TypeAbsence.NonJustifiee;

    /// <summary>Applique la modification. Une absence requalifiée est approuvée par la RH qui la requalifie.</summary>
    public static void Appliquer(SaisieAbsence s, Absence a, Guid idCompte, string? nom, DateTime maintenant)
    {
        var requalifiee = EstRequalification(a, s);
        a.Type = s.Type;
        a.DateDebut = s.DateDebut;
        a.DateFin = s.DateFin;
        a.Motif = Nettoyer(s.Motif);
        if (requalifiee)
        {
            a.Statut = StatutAbsence.Approuvee;
            a.IdDecideur = idCompte;
            a.NomDecideur = nom;
            a.DecideeLe = maintenant;
            a.CommentaireDecision = "Requalifiée par la RH (justificatif reçu)";
        }
    }

    public static string? RaisonRefusAnnulation(Absence? a)
    {
        if (a is null || a.EstSupprime) return "Absence introuvable.";
        if (a.Statut == StatutAbsence.Annulee) return null; // déjà annulée : rien à faire
        return PeutAnnuler(a.Statut) ? null : $"Cette absence est déjà « {Libelle(a.Statut)} » : elle ne s'annule plus.";
    }

    public static void Appliquer(AnnulationAbsence c, Absence a)
    {
        a.Statut = StatutAbsence.Annulee;
        if (!string.IsNullOrWhiteSpace(c.Motif)) a.CommentaireDecision = Couper($"Annulée : {c.Motif.Trim()}", LongueurMaxMotif);
    }

    /// <summary>
    /// Décider (approuver ou refuser) : seulement une absence demandée, un commentaire pour refuser,
    /// et jamais par celui qui l'a enregistrée (séparation des tâches).
    /// </summary>
    public static string? RaisonRefusDecision(DecisionSurAbsence d, Absence? a, Guid idCompte)
    {
        if (a is null || a.EstSupprime) return "Absence introuvable.";
        if (!Enum.IsDefined(d.Decision)) return "Décision illisible.";
        if (a.IdDemandeur == idCompte) return "Vous ne pouvez pas décider d'une absence que vous avez enregistrée vous-même.";
        if (d.Decision == DecisionAbsence.Refuser && string.IsNullOrWhiteSpace(d.Commentaire)) return "Un commentaire est obligatoire pour refuser une absence.";
        if (a.Statut == StatutApres(d.Decision)) return null; // même décision déjà prise (rejeu)
        return PeutDecider(a.Statut) ? null : $"Cette absence est déjà « {Libelle(a.Statut)} »{(a.NomDecideur is null ? "" : $" ({a.NomDecideur})")}.";
    }

    public static StatutAbsence StatutApres(DecisionAbsence d) => d == DecisionAbsence.Approuver ? StatutAbsence.Approuvee : StatutAbsence.Refusee;

    public static void Appliquer(DecisionSurAbsence d, Absence a, Guid idCompte, string? nom, DateTime maintenant)
    {
        a.Statut = StatutApres(d.Decision);
        a.IdDecideur = idCompte;
        a.NomDecideur = nom;
        a.DecideeLe = maintenant;
        a.CommentaireDecision = Couper(Nettoyer(d.Commentaire), LongueurMaxMotif);
    }

    // ======================================================================== sorties

    /// <summary>Le gardien tient l'accueil : il ne sort pas pendant le service. Gardien = fonction « gardien » ou « sentinelle ».</summary>
    public static bool EstGardien(Agent agent) => EstFonctionDeGardien(agent.Fonction);

    public static bool EstFonctionDeGardien(string? fonction)
    {
        if (string.IsNullOrWhiteSpace(fonction)) return false;
        var texte = SansAccents(fonction).ToLowerInvariant();
        return texte.Contains("gardien") || texte.Contains("sentinelle");
    }

    /// <summary>
    /// Contrôle d'une sortie pour UN membre. sortieEnCours : l'agent a déjà une sortie sans retour ce jour-là.
    /// </summary>
    public static string? RaisonRefusSortie(SaisieSortie s, Agent? agent, bool sortieEnCours)
    {
        if (agent is null || agent.EstSupprime) return "Agent introuvable.";
        if (!agent.EstActif) return $"{agent.NomComplet} n'est plus actif.";
        if (EstGardien(agent)) return "Le gardien ne peut pas sortir : il tient l'accueil pendant le service.";
        if (sortieEnCours) return $"{agent.NomComplet} est déjà en sortie.";
        if (string.IsNullOrWhiteSpace(s.Destination)) return "Indiquez la destination.";
        if (s.Membres.Count == 0) return "Choisissez l'agent qui sort.";
        if (s.Membres.Select(m => m.IdAgent).Distinct().Count() != s.Membres.Count) return "Un agent est en double dans le groupe.";
        if (new[] { s.Destination, s.MoyenTransport, s.Engin, s.AccompagnateurExterieur, s.Observation }.Any(t => t?.Length > LongueurMaxTexte))
            return $"Un des textes dépasse {LongueurMaxTexte} caractères.";
        return null;
    }

    /// <summary>Crée une sortie par membre. « Accompagné par » = les autres membres (et l'accompagnateur extérieur).</summary>
    public static List<Sortie> Creer(SaisieSortie s, IReadOnlyDictionary<Guid, string> noms, string? saisiPar)
        => [.. s.Membres.Select(m => new Sortie
        {
            Id = m.IdSortie, IdAgent = m.IdAgent, Jour = s.Jour, Depart = s.Depart,
            Destination = Nettoyer(s.Destination), MoyenTransport = Nettoyer(s.MoyenTransport), Engin = Nettoyer(s.Engin),
            Accompagnateur = Accompagnateurs(s, m.IdAgent, noms),
            IdGroupe = s.Membres.Count > 1 ? s.IdGroupe : null,
            Observation = Nettoyer(s.Observation), SaisiPar = saisiPar,
        })];

    private static string? Accompagnateurs(SaisieSortie s, Guid idAgent, IReadOnlyDictionary<Guid, string> noms)
    {
        var autres = s.Membres.Where(m => m.IdAgent != idAgent).Select(m => noms.GetValueOrDefault(m.IdAgent, "?")).ToList();
        if (!string.IsNullOrWhiteSpace(s.AccompagnateurExterieur)) autres.Add(s.AccompagnateurExterieur.Trim());
        return autres.Count == 0 ? null : Couper(string.Join(", ", autres), LongueurMaxTexte);
    }

    /// <summary>Retour : règle « premier arrivé » de la Suite (un retour déjà noté à une autre heure fait foi).</summary>
    public static string? RaisonRefusRetour(RetourSortie r, Sortie? s)
    {
        if (s is null || s.EstSupprime) return "Sortie introuvable.";
        if (s.Retour is { } deja) return deja == r.Retour ? null : $"Le retour de l'agent a déjà été noté à {deja:HH\\:mm}.";
        return r.Retour < s.Depart ? "L'heure de retour est avant l'heure de départ." : null;
    }

    public static void Appliquer(RetourSortie r, Sortie s)
    {
        s.Retour = r.Retour;
        if (!string.IsNullOrWhiteSpace(r.Observation)) s.Observation = Trace(s.Observation, r.Observation.Trim());
    }

    public static string? RaisonRefusCorrection(CorrectionSortie c, Sortie? s)
    {
        if (s is null) return "Sortie introuvable.";
        if (string.IsNullOrWhiteSpace(c.Motif)) return "Indiquez le motif de la correction.";
        if (c.Annuler) return null;
        return c.Retour is { } r && r < c.Depart ? "L'heure de retour est avant l'heure de départ." : null;
    }

    public static void Appliquer(CorrectionSortie c, Sortie s, string? nomRh)
    {
        var qui = string.IsNullOrWhiteSpace(nomRh) ? "" : $" ({nomRh.Trim()})";
        s.Observation = Trace(s.Observation, $"{(c.Annuler ? "Annulée" : "Corrigée")} par la RH{qui} : {c.Motif.Trim()}");
        if (c.Annuler) { s.EstSupprime = true; return; }
        s.Depart = c.Depart;
        s.Retour = c.Retour;
    }

    // ======================================================================== visites

    public static string? RaisonRefusVisite(SaisieVisite v, Agent? agent)
    {
        if (string.IsNullOrWhiteSpace(v.Visiteur)) return "Le nom du visiteur est obligatoire.";
        if (agent is null || agent.EstSupprime) return "Agent visité introuvable.";
        if (new[] { v.Visiteur, v.Telephone, v.Raison }.Any(t => t?.Length > LongueurMaxTexte)) return $"Un des textes dépasse {LongueurMaxTexte} caractères.";
        return null;
    }

    public static Visite Creer(SaisieVisite v, string? saisiPar) => new()
    {
        Id = v.IdVisite, IdAgent = v.IdAgent, Jour = v.Jour, Arrivee = v.Arrivee,
        Visiteur = v.Visiteur.Trim(), Telephone = Nettoyer(v.Telephone), Raison = Nettoyer(v.Raison), SaisiPar = saisiPar,
    };

    /// <summary>Départ du visiteur : « premier arrivé », comme le retour d'une sortie.</summary>
    public static string? RaisonRefusDepart(DepartVisiteur d, Visite? v)
    {
        if (v is null || v.EstSupprime) return "Visite introuvable.";
        if (v.Depart is { } deja) return deja == d.Depart ? null : $"Le départ du visiteur a déjà été noté à {deja:HH\\:mm}.";
        return d.Depart < v.Arrivee ? "L'heure de départ est avant l'heure d'arrivée." : null;
    }

    public static void Appliquer(DepartVisiteur d, Visite v)
    {
        v.Depart = d.Depart;
        if (!string.IsNullOrWhiteSpace(d.Observation)) v.Observation = Trace(v.Observation, d.Observation.Trim());
    }

    // ======================================================================== clôture de la journée

    /// <summary>
    /// Clôture : un agent actif est noté « absence non justifiée » s'il n'a pas pointé d'arrivée, n'a pas d'absence
    /// active ce jour-là, n'est pas en mission, et n'est pas gardien (les gardiens suivent leur planning).
    /// </summary>
    public static bool EstAbsentALaCloture(bool estActif, bool aPointeArrivee, bool aDejaUneAbsence, bool enMission, bool estGardien)
        => estActif && !aPointeArrivee && !aDejaUneAbsence && !enMission && !estGardien;

    public static string MotifAbsenceALaCloture(DateOnly jour) => $"Clôture de la journée du {jour:dd/MM/yyyy} : pas de pointage d'arrivée.";

    // ======================================================================== outils

    public static string Libelle(StatutAbsence s) => s switch
    {
        StatutAbsence.Approuvee => "approuvée",
        StatutAbsence.Refusee => "refusée",
        StatutAbsence.Annulee => "annulée",
        _ => "demandée",
    };

    public static string Libelle(TypeAbsence t) => t switch
    {
        TypeAbsence.Conge => "Congé annuel",
        TypeAbsence.Maladie => "Maladie",
        TypeAbsence.Maternite => "Maternité",
        TypeAbsence.Formation => "Formation",
        TypeAbsence.RaisonFamiliale => "Raison familiale",
        TypeAbsence.NonJustifiee => "Absence non justifiée",
        _ => "Autre",
    };

    private static string? Nettoyer(string? texte) => string.IsNullOrWhiteSpace(texte) ? null : texte.Trim();

    private static string? Couper(string? texte, int max) => texte is null || texte.Length <= max ? texte : texte[..max];

    private static string Trace(string? observation, string trace)
        => Couper(string.IsNullOrWhiteSpace(observation) ? trace : $"{observation.Trim()} | {trace}", LongueurMaxTexte)!;

    private static string SansAccents(string texte)
    {
        var sb = new StringBuilder();
        foreach (var c in texte.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString();
    }
}
