using Eupfass.Domaine.Commun;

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
    public Guid IdDemandeur { get; set; }
    public List<ParticipantMission> Participants { get; set; } = [];
}

/// <summary>Un vérificateur de la mission.</summary>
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

    public static string? RaisonRefusSoumission(Mission m)
    {
        if (m.DateFin < m.DateDebut) return "La date de fin est avant la date de début.";
        if (m.IdZoneSante == Guid.Empty) return "Choisissez la zone de santé vérifiée.";
        if (m.Participants.Count == 0) return "Ajoutez au moins un vérificateur.";
        return PeutPasser(m.Statut, StatutMission.Soumise) ? null : "Cette mission ne peut plus être soumise.";
    }
}
