using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Factures;

namespace Eupfass.Domaine.Prestations.Missions;

/// <summary>
/// Mission de vérification (décision du 15/12/2026 : Lite ne garde que celles-ci).
/// Elle dit quel(s) vérificateur(s) ont vérifié dans quelle zone de santé, et à quelles dates.
/// Plus de réservation d'engins : le module Parc n'existe plus.
/// </summary>
public class Mission : Entite
{
    public string Objet { get; set; } = string.Empty;
    public string? Lieu { get; set; }
    public DateOnly DateDebut { get; set; }
    public DateOnly DateFin { get; set; }
    public StatutMission Statut { get; set; } = StatutMission.Brouillon;
    public Guid IdZoneSante { get; set; }
    public Guid? IdProjet { get; set; }

    /// <summary>Compte qui a créé la mission.</summary>
    public Guid IdDemandeur { get; set; }

    /// <summary>Qui a approuvé ou refusé, quand, et pourquoi (le motif est obligatoire pour refuser).</summary>
    public Guid? IdDecideur { get; set; }
    public DateTime? DateDecision { get; set; }
    public string? MotifDecision { get; set; }

    /// <summary>Compte rendu saisi à la clôture.</summary>
    public string? CompteRendu { get; set; }

    public List<ParticipantMission> Participants { get; set; } = [];
}

/// <summary>Un vérificateur de la mission (un agent du socle).</summary>
public class ParticipantMission : Entite
{
    public Guid IdMission { get; set; }
    public Guid IdAgent { get; set; }
}

public enum StatutMission
{
    Brouillon = 0,
    Soumise = 1,
    Approuvee = 2,
    Refusee = 3,
    Cloturee = 4,
}

/// <summary>Un vérificateur dans le formulaire : l'Id du participant est choisi par le poste (même Id sur le serveur).</summary>
public sealed record ParticipantSaisi(Guid IdParticipant, Guid IdAgent);

/// <summary>Contenu de l'opération « EnregistrerMission » : création, ou modification d'un brouillon.</summary>
public sealed record SaisieMission(Guid IdMission, string Objet, string? Lieu, DateOnly DateDebut, DateOnly DateFin,
    Guid IdZoneSante, Guid? IdProjet, List<ParticipantSaisi> Participants);

/// <summary>Contenu de l'opération « ChangerStatutMission ». Commentaire = motif (refus) ou compte rendu (clôture).</summary>
public sealed record ChangementStatutMission(Guid IdMission, StatutMission Vers, string? Commentaire);

public static class ReglesMissions
{
    /// <summary>
    /// Le circuit d'une mission, écrit comme une table : « depuis tel statut, on peut aller vers... ».
    /// Une table se lit plus facilement qu'une suite de if.
    /// </summary>
    private static readonly Dictionary<StatutMission, StatutMission[]> Transitions = new()
    {
        [StatutMission.Brouillon] = [StatutMission.Soumise],
        [StatutMission.Soumise] = [StatutMission.Approuvee, StatutMission.Refusee, StatutMission.Brouillon],
        [StatutMission.Approuvee] = [StatutMission.Cloturee],
        [StatutMission.Refusee] = [],
        [StatutMission.Cloturee] = [],
    };

    public static bool PeutPasser(StatutMission de, StatutMission vers) =>
        Transitions.TryGetValue(de, out var possibles) && possibles.Contains(vers);

    /// <summary>La permission de la Suite pour chaque passage : approuver, refuser, soumettre (ou reprendre en brouillon), clôturer.</summary>
    public static string PermissionPour(StatutMission vers) => vers switch
    {
        StatutMission.Approuvee => CatalogueDroits.Missions.ApprouverMission,
        StatutMission.Refusee => CatalogueDroits.Missions.RefuserMission,
        StatutMission.Cloturee => CatalogueDroits.Missions.CloturerMission,
        _ => CatalogueDroits.Missions.SoumettreMission, // soumettre, ou reprendre en brouillon
    };

    /// <summary>Contrôle du formulaire. <paramref name="existante"/> : la mission avant modification (null pour une création).</summary>
    public static string? RaisonRefusSaisie(SaisieMission s, Mission? existante)
    {
        if (existante is not null && existante.Statut != StatutMission.Brouillon)
            return "Seule une mission en brouillon se modifie.";
        if (string.IsNullOrWhiteSpace(s.Objet)) return "Indiquez l'objet de la mission.";
        if (s.IdZoneSante == Guid.Empty) return "Choisissez la zone de santé vérifiée.";
        if (s.DateFin < s.DateDebut) return "La date de fin est avant la date de début.";
        if (s.Participants.Count == 0) return "Ajoutez au moins un vérificateur.";
        if (s.Participants.GroupBy(p => p.IdAgent).Any(g => g.Count() > 1)) return "Un vérificateur apparaît deux fois.";
        return null;
    }

    public static string? RaisonRefusChangement(Mission m, ChangementStatutMission c, Acteur acteur)
    {
        if (!PeutPasser(m.Statut, c.Vers)) return $"Une mission « {Libelle(m.Statut)} » ne peut pas passer « {Libelle(c.Vers)} ».";
        if (!acteur.APermission(PermissionPour(c.Vers))) return "Vous n'avez pas la permission de faire ce changement.";
        if (c.Vers == StatutMission.Soumise && m.Participants.All(p => p.EstSupprime)) return "Ajoutez au moins un vérificateur.";
        if (c.Vers == StatutMission.Refusee && string.IsNullOrWhiteSpace(c.Commentaire)) return "Un motif est obligatoire pour refuser une mission.";
        return null;
    }

    /// <summary>Applique le changement (après le contrôle).</summary>
    public static void Appliquer(Mission m, ChangementStatutMission c, Acteur acteur, DateTime maintenant)
    {
        var commentaire = string.IsNullOrWhiteSpace(c.Commentaire) ? null : c.Commentaire.Trim();
        if (c.Vers is StatutMission.Approuvee or StatutMission.Refusee)
            (m.IdDecideur, m.DateDecision, m.MotifDecision) = (acteur.Id, maintenant, commentaire);
        else if (c.Vers == StatutMission.Brouillon)
            (m.IdDecideur, m.DateDecision, m.MotifDecision) = (null, null, null);
        else if (c.Vers == StatutMission.Cloturee)
            m.CompteRendu = commentaire;
        m.Statut = c.Vers;
    }

    /// <summary>
    /// Recopie le formulaire dans la mission : champs, participants retirés (supprimés logiquement) et ajoutés.
    /// </summary>
    /// <returns>Les participants ajoutés (à enregistrer).</returns>
    public static List<ParticipantMission> AppliquerSaisie(Mission m, SaisieMission s)
    {
        (m.Objet, m.Lieu, m.DateDebut, m.DateFin, m.IdZoneSante, m.IdProjet) =
            (s.Objet.Trim(), string.IsNullOrWhiteSpace(s.Lieu) ? null : s.Lieu.Trim(), s.DateDebut, s.DateFin, s.IdZoneSante, s.IdProjet);

        var gardes = s.Participants.Select(p => p.IdAgent).ToHashSet();
        foreach (var p in m.Participants.Where(p => !p.EstSupprime && !gardes.Contains(p.IdAgent))) p.EstSupprime = true;

        var presents = m.Participants.Where(p => !p.EstSupprime).Select(p => p.IdAgent).ToHashSet();
        var ajoutes = s.Participants.Where(p => !presents.Contains(p.IdAgent))
            .Select(p => new ParticipantMission { Id = p.IdParticipant, IdMission = m.Id, IdAgent = p.IdAgent }).ToList();
        m.Participants.AddRange(ajoutes);
        return ajoutes;
    }

    public static string Libelle(StatutMission s) => s switch
    {
        StatutMission.Brouillon => "Brouillon",
        StatutMission.Soumise => "Soumise",
        StatutMission.Approuvee => "Approuvée",
        StatutMission.Refusee => "Refusée",
        _ => "Clôturée",
    };
}
