namespace Eupfass.Domaine.Commun;

/// <summary>
/// Les 3 modules d'EUPFASS Lite (décision du 15/12/2026).
/// Un module = une tuile dans l'application et un préfixe de permission.
/// </summary>
public static class Modules
{
    /// <summary>
    /// Achat de prestations : fusion des anciens modules Vérification, Validation, Missions,
    /// Enquête, Suivi de contrats et Registres (plaintes). Ses parties sont des « rubriques ».
    /// </summary>
    public const string AchatPrestations = "ACHAT";

    /// <summary>Présence : mêmes règles que la Suite (pointages, absences, garde, registre d'accueil), nouveau style d'écrans.</summary>
    public const string Presence = "PRES";

    /// <summary>Administration : comptes, rôles, permissions, postes autorisés, données du socle.</summary>
    public const string Administration = "ADMIN";
}

/// <summary>Les rubriques du module Achat de prestations : chacune devient un onglet de l'écran.</summary>
public static class Rubriques
{
    public const string Verification = "Verification";
    public const string Validation = "Validation";
    public const string Missions = "Missions";
    public const string Enquetes = "Enquetes";
    public const string Contrats = "Contrats";
    public const string Plaintes = "Plaintes";
}
