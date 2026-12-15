namespace Eupfass.Domaine.Synchro;

/// <summary>
/// Une seule opération pour les 5 tables du socle (projets, zones, structures, succursales, agents) :
/// « enregistrer cette ligne » (création, modification ou suppression logique avec EstSupprime).
/// Elle passe par la synchro : on peut donc remplir le socle même hors ligne.
/// </summary>
public static class OperationsSocle
{
    public const string EnregistrerSocle = "EnregistrerSocle";

    /// <param name="TypeEntite">Nom de la classe, ex. « Structure ».</param>
    /// <param name="EntiteJson">La ligne complète, en JSON.</param>
    public sealed record DonneesEnregistrerSocle(string TypeEntite, string EntiteJson);
}
