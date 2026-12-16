namespace Eupfass.Web;

/// <summary>
/// Les valeurs de l'adresse à garder dans un formulaire GET du site (filtres, recherche, taille de page),
/// comme ListeSite.Garder dans la Suite : une valeur vide n'est pas recopiée.
/// </summary>
public static class Garder
{
    public static IReadOnlyDictionary<string, string?> Valeurs(params (string Nom, string? Valeur)[] valeurs) =>
        valeurs.Where(v => !string.IsNullOrWhiteSpace(v.Valeur)).ToDictionary(v => v.Nom, v => v.Valeur);
}
