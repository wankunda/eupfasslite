using Eupfass.Domaine.Commun;

namespace Eupfass.Domaine.Presence;

/// <summary>Arrivée et départ d'un agent pour une journée.</summary>
public class Pointage : Entite
{
    public Guid IdAgent { get; set; }
    public DateOnly Jour { get; set; }
    public TimeOnly? Arrivee { get; set; }
    public TimeOnly? Depart { get; set; }
}

public static class ReglesPresence
{
    /// <summary>Durée d'une journée complète (règle de la Suite : 8 h).</summary>
    public static readonly TimeSpan JourneeComplete = TimeSpan.FromHours(8);

    /// <summary>Temps passé au travail, ou null si le départ n'est pas encore pointé.</summary>
    public static TimeSpan? DureeTravaillee(Pointage p) =>
        p.Arrivee is { } arrivee && p.Depart is { } depart && depart > arrivee
            ? depart - arrivee
            : null;

    /// <summary>Une journée de moins de 8 h part en arbitrage RH.</summary>
    public static bool DemandeArbitrage(Pointage p) =>
        DureeTravaillee(p) is { } duree && duree < JourneeComplete;
}
