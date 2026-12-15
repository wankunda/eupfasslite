using Eupfass.Domaine.Commun;

namespace Eupfass.Domaine.Prestations.Contrats;

/// <summary>Contrat d'une structure sanitaire (valeur et fin « en vigueur », après avenants).</summary>
public class Contrat : Entite
{
    public string Numero { get; set; } = string.Empty;
    public Guid IdStructure { get; set; }
    public decimal ValeurContrat { get; set; }
    public DateOnly DateDebut { get; set; }
    public DateOnly DateFin { get; set; }
}

public enum AlerteContrat
{
    Aucune,
    ValeurProche,
    ValeurDepassee,
    FinProche,
    Termine,
}

public static class ReglesContrats
{
    public const decimal SeuilValeurProche = 80m; // %
    public const int JoursAvantFin = 30;

    /// <summary>Part de la valeur déjà consommée, en pourcentage (0 si le contrat n'a pas de valeur).</summary>
    public static decimal TauxConsomme(Contrat c, decimal consomme) =>
        c.ValeurContrat <= 0 ? 0 : Math.Round(consomme / c.ValeurContrat * 100m, 1);

    /// <summary>L'alerte la plus grave d'abord : dépassement, puis fin, puis approche.</summary>
    public static AlerteContrat Alerte(Contrat c, decimal consomme, DateOnly aujourdhui)
    {
        var taux = TauxConsomme(c, consomme);
        if (taux >= 100m) return AlerteContrat.ValeurDepassee;
        if (aujourdhui > c.DateFin) return AlerteContrat.Termine;
        if (taux >= SeuilValeurProche) return AlerteContrat.ValeurProche;
        if (c.DateFin.DayNumber - aujourdhui.DayNumber <= JoursAvantFin) return AlerteContrat.FinProche;
        return AlerteContrat.Aucune;
    }
}
