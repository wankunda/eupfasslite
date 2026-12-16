using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Commun;

namespace Eupfass.Ui.Layout;

/// <summary>
/// Ce que l'écran doit savoir de chaque module : son adresse d'accueil et son icône.
/// Utilisé par l'accueil (tuiles) et par le menu latéral (section « Modules »).
/// </summary>
public static class ModulesUi
{
    public sealed record InfosModule(string Code, string Nom, string Adresse, string Icone);

    private static readonly Dictionary<string, (string Adresse, string Icone)> Infos = new()
    {
        [Modules.AchatPrestations] = ("prestations", Icones.ShoppingCart),
        [Modules.Presence] = ("presence", Icones.AccessTime),
        [Modules.Administration] = ("administration", Icones.Settings),
    };

    /// <summary>Les modules que l'utilisateur peut ouvrir (permission MODULE.Acceder), dans l'ordre du catalogue.</summary>
    public static IReadOnlyList<InfosModule> Accessibles(Func<string, bool> aPermission) =>
        CatalogueDroits.Modules
            .OrderBy(m => m.Ordre)
            .Where(m => Infos.ContainsKey(m.Code) && aPermission(m.Code + ".Acceder"))
            .Select(m => new InfosModule(m.Code, m.Nom, Infos[m.Code].Adresse, Infos[m.Code].Icone))
            .ToList();
}
