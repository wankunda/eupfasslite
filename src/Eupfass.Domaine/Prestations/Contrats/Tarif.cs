using Eupfass.Domaine.Commun;

namespace Eupfass.Domaine.Prestations.Contrats;

/// <summary>
/// Le prix d'un service dans un contrat : part du projet (TP) et ticket modérateur prévu (TM), pour UN épisode.
/// Une période vide veut dire « depuis le début du contrat » / « jusqu'à nouvel ordre » : un avenant (lot 4)
/// fermera l'ancien tarif et en ouvrira un nouveau.
/// </summary>
public class Tarif : Entite
{
    public Guid IdContrat { get; set; }

    /// <summary>Service utilisé / prestation, tel qu'il apparaît dans la liste déroulante du modèle Excel.</summary>
    public string Service { get; set; } = string.Empty;

    public decimal Tp { get; set; }
    public decimal TmContractuel { get; set; }

    public DateOnly? DateDebut { get; set; }
    public DateOnly? DateFin { get; set; }
}

/// <summary>Règles pures des tarifs, partagées par le poste et le serveur.</summary>
public static class ReglesTarifs
{
    /// <summary>
    /// Le tarif est-il valable pour le mois déclaré (« 2026-09 ») ? Oui s'il couvre au moins un jour du mois.
    /// </summary>
    public static bool ValablePour(Tarif tarif, string periode)
    {
        if (!DateOnly.TryParseExact(periode + "-01", "yyyy-MM-dd", out var debutMois)) return false;
        var finMois = debutMois.AddMonths(1).AddDays(-1);
        return (tarif.DateDebut is null || tarif.DateDebut <= finMois) && (tarif.DateFin is null || tarif.DateFin >= debutMois);
    }

    /// <summary>Le tarif d'un service (sans tenir compte des majuscules ni des espaces autour), ou null.</summary>
    public static Tarif? Trouver(IEnumerable<Tarif> tarifs, string service) =>
        tarifs.FirstOrDefault(t => !t.EstSupprime && string.Equals(t.Service.Trim(), service.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Les services proposés pour un contrat et un mois : un par nom, triés.</summary>
    public static List<Tarif> Valables(IEnumerable<Tarif> tarifs, Guid idContrat, string periode) =>
        tarifs.Where(t => !t.EstSupprime && t.IdContrat == idContrat && ValablePour(t, periode))
            .GroupBy(t => t.Service.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(t => t.Service)
            .ToList();
}
