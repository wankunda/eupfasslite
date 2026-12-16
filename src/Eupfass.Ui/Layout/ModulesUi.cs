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

    // Les 3 modules de l'écran, dans l'ordre d'affichage
    private static readonly InfosModule[] Infos =
    [
        new(Modules.AchatPrestations, "Achat de prestations", "prestations", Icons.Material.Filled.ShoppingCart, "Factures, missions, contrats, enquêtes et plaintes"),
        new(Modules.Presence, "Présence", "presence", Icons.Material.Filled.AccessTime, "Registre de présence, absences, sorties, visites et gardes"),
        new(Modules.Administration, "Administration", "administration", Icons.Material.Filled.Settings, "Comptes, rôles, postes et chiffres du site"),
    ];

    /// <summary>
    /// Les modules que l'utilisateur peut ouvrir : ceux dont il a la permission « Acceder » d'au moins un module
    /// de la Suite qu'ils regroupent (voir <see cref="CatalogueDroits.PeutOuvrir"/>).
    /// </summary>
    public static IReadOnlyList<InfosModule> Accessibles(Func<string, bool> aPermission) =>
        Infos.Where(m => CatalogueDroits.PeutOuvrir(m.Code, aPermission)).ToList();
}
