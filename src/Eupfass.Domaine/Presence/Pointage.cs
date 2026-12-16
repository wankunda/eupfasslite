using D = Eupfass.Domaine.Administration.CatalogueDroits;
using System.ComponentModel;
using Eupfass.Domaine.Commun;

namespace Eupfass.Domaine.Presence;

// Module Présence, partie 1 : les pointages (règles reprises de la Suite, ReglesPersonnel).
// Décision du 16/12/2026 : le registre est tenu par l'accueil. Un compte qui a le droit de pointer choisit
// l'agent dans la liste (gardien compris) : pas de pointage automatique à la connexion, pas de « Je suis arrivé »,
// et pas de règle « jamais pour soi-même » (les comptes ne sont pas liés aux agents).

/// <summary>Sens d'un pointage (mêmes valeurs que la Suite).</summary>
public enum TypePointage
{
    [Description("Arrivée")] Entree = 1,
    [Description("Départ")] Sortie = 2,
}

/// <summary>Où se trouve un agent aujourd'hui, d'après ses pointages.</summary>
public enum EtatJourAgent
{
    [Description("Pas encore arrivé")] NonArrive,
    [Description("Présent")] Present,
    [Description("Parti")] Parti,
    /// <summary>Présent, mais sorti pendant le service (sortie sans retour) : calculé avec les sorties.</summary>
    [Description("En sortie")] EnSortie,
}

/// <summary>
/// Un pointage (arrivée OU départ). Règle « ajout seul » de la Suite : un pointage n'est jamais modifié.
/// Une correction de la RH supprime (logiquement) l'ancien et en ajoute un nouveau, avec la trace dans l'observation.
/// </summary>
public class Pointage : Entite
{
    public Guid IdAgent { get; set; }
    public TypePointage Type { get; set; }

    /// <summary>Heure locale du POSTE au moment du pointage (même hors ligne).</summary>
    public DateTime HeurePoste { get; set; }

    /// <summary>Jour de rattachement : celui de l'heure, ou la veille pour un départ après minuit (garde de nuit).</summary>
    public DateOnly Jour { get; set; }

    /// <summary>Heure de réception par le serveur (UTC). Vide tant que le pointage n'est pas synchronisé.</summary>
    public DateTime? RecuLe { get; set; }

    /// <summary>Compte qui a noté le pointage, et son nom (pour l'afficher sans liste des comptes sur le poste).</summary>
    public Guid IdSaisiPar { get; set; }
    public string? NomSaisiPar { get; set; }

    public string? Observation { get; set; }

    /// <summary>
    /// Arrivée d'un gardien un jour où il n'est pas planifié (alors que son planning est tenu) : sa journée n'est
    /// pas validée d'office, elle attend l'arbitrage (règle de la Suite). Calculé par le poste ET par le serveur.
    /// </summary>
    public bool HorsPlanning { get; set; }
}

// ----- Contenus des opérations (ce qui voyage du poste au serveur) -----

/// <summary>Pointer une arrivée ou un départ. Jour : facultatif, la veille seulement pour un départ après minuit.</summary>
public sealed record SaisiePointage(Guid IdPointage, Guid IdAgent, TypePointage Type, DateTime HeurePoste, DateOnly? Jour, string? Observation);

/// <summary>
/// La RH annule (NouvelleHeure vide) ou corrige l'heure d'un départ noté par erreur.
/// IdRemplacement : identifiant du nouveau départ, créé sur le poste (obligatoire si NouvelleHeure est donnée).
/// </summary>
public sealed record CorrectionDepart(Guid IdPointage, DateTime? NouvelleHeure, Guid? IdRemplacement, string Motif);

/// <summary>La RH ajoute le départ oublié d'une journée passée restée incomplète.</summary>
public sealed record AjoutDepartOublie(Guid IdPointage, Guid IdAgent, DateOnly Jour, DateTime Heure, string Motif);

/// <summary>La RH supprime les pointages d'une journée passée restée incomplète : la journée compte 0.</summary>
public sealed record SuppressionIncomplet(Guid IdAgent, DateOnly Jour, string Motif);

/// <summary>
/// Un « passage » = une arrivée et son départ, affichés sur UNE ligne (le journal garde deux pointages).
/// Repris de PassagesPointage de la Suite.
/// </summary>
public sealed record PassagePointage(Guid IdAgent, Pointage? Entree, Pointage? Sortie)
{
    public DateOnly Jour => (Entree ?? Sortie)!.Jour;
    public bool DepartManquant => Entree is not null && Sortie is null;
    public bool ArriveeManquante => Entree is null && Sortie is not null;
    public bool DepartLendemain => Entree is not null && Sortie is not null && Sortie.HeurePoste.Date > Entree.HeurePoste.Date;
    public TimeSpan? Duree => Entree is not null && Sortie is not null ? Sortie.HeurePoste - Entree.HeurePoste : null;
}

/// <summary>
/// Règles des pointages, les MÊMES sur le poste (réponse immédiate, hors ligne) et sur le serveur (qui fait foi).
/// Chaque « RaisonRefus... » renvoie null si c'est permis, sinon la phrase à afficher.
/// </summary>
public static class ReglesPresence
{
    /// <summary>Codes de la Suite : noter une arrivée (PRES.PointerArrivee) ou un départ (PRES.PointerDepart).</summary>
    public static string PermissionPointage(TypePointage type) =>
        type == TypePointage.Entree ? D.Presence.PointerArrivee : D.Presence.PointerDepart;

    /// <summary>Durée d'une journée complète (règle de la Suite : 8 h ; servira à l'arbitrage).</summary>
    public static readonly TimeSpan JourneeComplete = TimeSpan.FromHours(8);

    /// <summary>Au-delà de cet écart, un départ n'est plus rattaché à l'arrivée (garde de 24 h + marge).</summary>
    public static readonly TimeSpan EcartMaximal = TimeSpan.FromHours(36);

    public const int LongueurMaxObservation = 250;

    // ----- Pointer -----

    /// <summary>Le pointage ne peut pas être daté de plus d'un jour dans le futur, ni de plus d'un an (horloge du poste fausse).</summary>
    public static bool HeurePlausible(DateTime heurePoste, DateTime maintenant)
        => heurePoste <= maintenant.AddDays(1) && heurePoste >= maintenant.AddYears(-1);

    /// <summary>
    /// Jour auquel rattacher un pointage : la date de l'heure du poste, ou la veille pour un départ noté après minuit
    /// (garde de nuit). Null = jour refusé.
    /// </summary>
    public static DateOnly? JourDuPointage(DateTime heurePoste, DateOnly? jourDemande, TypePointage type)
    {
        var jourHeure = DateOnly.FromDateTime(heurePoste);
        if (jourDemande is not { } jour || jour == jourHeure) return jourHeure;
        return type == TypePointage.Sortie && jour == jourHeure.AddDays(-1) ? jour : null;
    }

    /// <summary>
    /// Contrôle d'un pointage. aDejaUnDepart : l'agent a déjà un départ ce jour-là, avant cette heure.
    /// Règle de la Suite : un agent parti ne revient pas le même jour.
    /// </summary>
    public static string? RaisonRefusPointage(SaisiePointage s, Agent? agent, bool aDejaUnDepart, DateTime maintenant)
    {
        if (agent is null || agent.EstSupprime) return "Agent introuvable.";
        if (!agent.EstActif) return "Cet agent n'est plus actif.";
        if (!Enum.IsDefined(s.Type)) return "Pointage illisible.";
        if (!HeurePlausible(s.HeurePoste, maintenant)) return "L'heure du pointage n'est pas plausible (vérifiez l'horloge du poste).";
        if (JourDuPointage(s.HeurePoste, s.Jour, s.Type) is null) return "Le jour du pointage ne correspond pas à son heure.";
        if (s.Observation?.Length > LongueurMaxObservation) return $"L'observation dépasse {LongueurMaxObservation} caractères.";
        if (s.Type == TypePointage.Entree && aDejaUnDepart) return "Cet agent est déjà parti aujourd'hui : il ne peut pas revenir le même jour.";
        return null;
    }

    /// <summary>A-t-il déjà un départ ce jour-là, avant (ou à) cette heure ? Sert à RaisonRefusPointage.</summary>
    public static bool ADejaUnDepart(IEnumerable<Pointage> duJour, DateTime heure)
        => duJour.Any(p => !p.EstSupprime && p.Type == TypePointage.Sortie && p.HeurePoste <= heure);

    public static Pointage Creer(SaisiePointage s, Guid idSaisiPar, string? nomSaisiPar, bool horsPlanning = false) => new()
    {
        HorsPlanning = horsPlanning && s.Type == TypePointage.Entree,
        Id = s.IdPointage,
        IdAgent = s.IdAgent,
        Type = s.Type,
        HeurePoste = s.HeurePoste,
        Jour = JourDuPointage(s.HeurePoste, s.Jour, s.Type)!.Value,
        IdSaisiPar = idSaisiPar,
        NomSaisiPar = nomSaisiPar,
        Observation = Nettoyer(s.Observation),
    };

    // ----- État du jour, journal -----

    /// <summary>Où en est l'agent ce jour-là : son dernier pointage décide (arrivée = présent, départ = parti).</summary>
    public static EtatJourAgent Etat(IEnumerable<Pointage> duJour)
    {
        var dernier = duJour.Where(p => !p.EstSupprime).OrderBy(p => p.HeurePoste).ThenBy(p => p.Type).LastOrDefault();
        return dernier is null ? EtatJourAgent.NonArrive
            : dernier.Type == TypePointage.Entree ? EtatJourAgent.Present : EtatJourAgent.Parti;
    }

    /// <summary>Une journée est « incomplète » si son dernier pointage est une arrivée (arrivée sans départ).</summary>
    public static bool JourneeIncomplete(IEnumerable<Pointage> duJour) => Etat(duJour) == EtatJourAgent.Present;

    /// <summary>
    /// Associe, pour chaque agent et dans l'ordre des heures, chaque arrivée au départ qui la suit (même le lendemain,
    /// tant que l'écart ne dépasse pas 36 h). Une arrivée sans départ ou un départ sans arrivée donne une ligne
    /// incomplète. Résultat : le plus récent d'abord.
    /// </summary>
    public static List<PassagePointage> Regrouper(IEnumerable<Pointage> pointages)
    {
        var resultat = new List<PassagePointage>();
        foreach (var groupe in pointages.Where(p => !p.EstSupprime).GroupBy(p => p.IdAgent))
        {
            Pointage? ouverte = null;
            foreach (var p in groupe.OrderBy(x => x.HeurePoste).ThenBy(x => x.Type))
            {
                if (p.Type == TypePointage.Entree)
                {
                    if (ouverte is not null) resultat.Add(new(p.IdAgent, ouverte, null));
                    ouverte = p;
                }
                else if (ouverte is not null && p.HeurePoste - ouverte.HeurePoste <= EcartMaximal)
                {
                    resultat.Add(new(p.IdAgent, ouverte, p));
                    ouverte = null;
                }
                else
                {
                    if (ouverte is not null) resultat.Add(new(p.IdAgent, ouverte, null));
                    ouverte = null;
                    resultat.Add(new(p.IdAgent, null, p));
                }
            }
            if (ouverte is not null) resultat.Add(new(ouverte.IdAgent, ouverte, null));
        }
        return [.. resultat.OrderByDescending(r => (r.Entree ?? r.Sortie)!.HeurePoste)];
    }

    // ----- Corrections par la RH (motif obligatoire, trace dans l'observation) -----

    /// <summary>
    /// Correction d'un pointage : seulement un départ, motif obligatoire ; la nouvelle heure éventuelle reste le même
    /// jour, n'est pas dans le futur et vient après l'arrivée de l'agent ce jour-là.
    /// </summary>
    public static string? RaisonRefusCorrection(CorrectionDepart c, Pointage? depart, DateTime? arriveeDuJour, DateTime maintenant)
    {
        if (depart is null) return "Départ introuvable.";
        if (depart.Type != TypePointage.Sortie) return "Seul un départ noté par erreur peut être corrigé.";
        if (string.IsNullOrWhiteSpace(c.Motif)) return "Indiquez le motif de la correction.";
        if (c.NouvelleHeure is not { } heure) return null;
        if (c.IdRemplacement is null) return "Correction illisible.";
        if (heure.Date != depart.HeurePoste.Date) return "La nouvelle heure de départ doit rester le même jour que le départ corrigé.";
        if (heure > maintenant.AddMinutes(5)) return "La nouvelle heure de départ ne peut pas être dans le futur.";
        if (arriveeDuJour is { } arrivee && heure < arrivee) return $"La nouvelle heure de départ est avant l'arrivée de l'agent ({arrivee:HH:mm}).";
        return null;
    }

    /// <summary>Applique la correction : l'ancien départ est supprimé (logiquement), le nouveau éventuel est renvoyé.</summary>
    public static Pointage? Appliquer(CorrectionDepart c, Pointage depart, Guid idRh, string? nomRh)
    {
        depart.EstSupprime = true;
        depart.Observation = Trace(depart.Observation, $"{(c.NouvelleHeure is null ? "Annulé" : "Corrigé")} par la RH{Qui(nomRh)} : {c.Motif.Trim()}");
        if (c.NouvelleHeure is not { } heure) return null;
        return new Pointage
        {
            Id = c.IdRemplacement!.Value,
            IdAgent = depart.IdAgent,
            Type = TypePointage.Sortie,
            HeurePoste = heure,
            Jour = depart.Jour,
            IdSaisiPar = idRh,
            NomSaisiPar = nomRh,
            Observation = Trace(null, $"Corrigé par la RH{Qui(nomRh)} : heure du départ ({depart.HeurePoste:HH:mm}) corrigée — {c.Motif.Trim()}"),
        };
    }

    /// <summary>
    /// Ajout du départ oublié : motif obligatoire, journée passée et incomplète, heure le même jour, après la
    /// dernière arrivée.
    /// </summary>
    public static string? RaisonRefusAjout(AjoutDepartOublie a, Agent? agent, IReadOnlyCollection<Pointage> duJour, DateTime maintenant)
    {
        if (agent is null || agent.EstSupprime) return "Agent introuvable.";
        if (string.IsNullOrWhiteSpace(a.Motif)) return "Indiquez le motif : pourquoi le départ n'a pas été pointé.";
        var derniereArrivee = duJour.Where(p => !p.EstSupprime && p.Type == TypePointage.Entree).Select(p => (DateTime?)p.HeurePoste).Max();
        if (!JourneeIncomplete(duJour) || derniereArrivee is not { } arrivee)
            return "Cette journée n'est pas incomplète : l'agent a déjà un départ pointé après sa dernière arrivée.";
        if (a.Jour >= DateOnly.FromDateTime(maintenant)) return "La journée en cours n'est pas finie : l'accueil notera le départ lui-même.";
        if (DateOnly.FromDateTime(a.Heure) != a.Jour) return "L'heure du départ doit rester le même jour que l'arrivée.";
        if (a.Heure <= arrivee) return $"L'heure du départ doit être après la dernière arrivée de l'agent ({arrivee:HH:mm}).";
        return null;
    }

    public static Pointage Creer(AjoutDepartOublie a, Guid idRh, string? nomRh) => new()
    {
        Id = a.IdPointage,
        IdAgent = a.IdAgent,
        Type = TypePointage.Sortie,
        HeurePoste = a.Heure,
        Jour = a.Jour,
        IdSaisiPar = idRh,
        NomSaisiPar = nomRh,
        Observation = Trace(null, $"Départ oublié ajouté par la RH{Qui(nomRh)} : {a.Motif.Trim()}"),
    };

    /// <summary>Supprimer les pointages d'une journée : motif obligatoire, journée vraiment incomplète et finie.</summary>
    public static string? RaisonRefusSuppression(SuppressionIncomplet s, IReadOnlyCollection<Pointage> duJour, DateTime maintenant, bool dejaArbitree = false)
    {
        if (dejaArbitree) return "Cette journée a déjà été arbitrée : ses pointages ne se suppriment plus.";
        if (string.IsNullOrWhiteSpace(s.Motif)) return "Indiquez le motif : pourquoi ce pointage incomplet est supprimé.";
        if (!JourneeIncomplete(duJour)) return "Cette journée n'est pas incomplète : elle a déjà un départ pointé après sa dernière arrivée.";
        if (s.Jour >= DateOnly.FromDateTime(maintenant)) return "La journée en cours n'est pas finie : l'accueil notera le départ lui-même.";
        return null;
    }

    public static void Appliquer(SuppressionIncomplet s, IEnumerable<Pointage> duJour, string? nomRh)
    {
        foreach (var p in duJour.Where(p => !p.EstSupprime))
        {
            p.EstSupprime = true;
            p.Observation = Trace(p.Observation, $"Pointage incomplet supprimé par la RH{Qui(nomRh)} : {s.Motif.Trim()}");
        }
    }

    // ----- Petits outils -----

    private static string Qui(string? nom) => string.IsNullOrWhiteSpace(nom) ? "" : $" ({nom.Trim()})";

    private static string? Nettoyer(string? texte) => string.IsNullOrWhiteSpace(texte) ? null : texte.Trim();

    /// <summary>Ajoute une trace à l'observation existante, coupée à 250 caractères.</summary>
    private static string Trace(string? observation, string trace)
    {
        var texte = string.IsNullOrWhiteSpace(observation) ? trace : $"{observation.Trim()} | {trace}";
        return texte.Length <= LongueurMaxObservation ? texte : texte[..LongueurMaxObservation];
    }
}
