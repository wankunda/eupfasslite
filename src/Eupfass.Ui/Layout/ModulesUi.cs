using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;
using Fass.Components;

namespace Eupfass.Ui.Layout;

/// <summary>
/// Ce que l'écran doit savoir de chaque module : son adresse d'accueil et son icône.
/// Utilisé par l'accueil (tuiles) et par le menu latéral (section « Modules »).
/// </summary>
public static class ModulesUi
{
    public sealed record InfosModule(string Code, string Nom, string Adresse, string Icone, string Description);

    private static readonly Dictionary<string, (string Adresse, string Icone, string Description)> Infos = new()
    {
        [Modules.AchatPrestations] = ("prestations", Icons.Material.Filled.ShoppingCart, "Factures, missions, contrats, enquêtes et plaintes"),
        [Modules.Presence] = ("presence", Icons.Material.Filled.AccessTime, "Registre de présence, absences, sorties, visites et gardes"),
        [Modules.Administration] = ("administration", Icons.Material.Filled.Settings, "Comptes, rôles, postes et chiffres du site"),
    };

    /// <summary>Les modules que l'utilisateur peut ouvrir (permission MODULE.Acceder), dans l'ordre du catalogue.</summary>
    public static IReadOnlyList<InfosModule> Accessibles(Func<string, bool> aPermission) =>
        CatalogueDroits.Modules
            .OrderBy(m => m.Ordre)
            .Where(m => Infos.ContainsKey(m.Code) && aPermission(m.Code + ".Acceder"))
            .Select(m => new InfosModule(m.Code, m.Nom, Infos[m.Code].Adresse, Infos[m.Code].Icone, Infos[m.Code].Description))
            .ToList();
}
