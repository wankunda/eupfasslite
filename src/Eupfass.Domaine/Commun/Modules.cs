namespace Eupfass.Domaine.Commun;

/// <summary>
/// Codes des modules de EUPFASS Lite. Mêmes codes que la Suite, pour pouvoir reprendre
/// les permissions existantes (ex. « VERIF.Valider ») sans les renommer.
/// </summary>
public static class Modules
{
    // Les 6 modules métier
    public const string Verification = "VERIF";
    public const string Validation = "VALID";
    public const string Presence = "PRES";
    public const string Missions = "MISS";
    public const string Contrats = "CONTR";
    public const string Enquete = "ENQ";

    // Réduit aux plaintes déposées sur le site public
    public const string Registres = "REG";

    // Le socle commun
    public const string Administration = "ADMIN";
    public const string Projets = "PROJ";
    public const string Personnel = "PERS";
}
