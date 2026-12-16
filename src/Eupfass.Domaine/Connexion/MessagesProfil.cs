namespace Eupfass.Domaine.Connexion;

// « Mon profil » (comme ProfilPage de la Suite) : ce que chaque utilisateur règle lui-même, pour SON compte.
// Tout passe en ligne : c'est le serveur qui garde les comptes.

/// <summary>Le compte de l'utilisateur connecté, tel que le serveur le connaît.</summary>
public sealed record ProfilUtilisateur(
    string Identifiant,
    string NomComplet,
    string? Email,
    string? Telephone,
    List<string> Roles);

/// <summary>Les coordonnées que l'utilisateur peut changer lui-même.</summary>
public sealed record CoordonneesProfil(string? Email, string? Telephone);

/// <summary>
/// Un poste où le compte a été utilisé (« Mes appareils »). Actif = le poste peut encore se reconnecter
/// sans redemander le mot de passe ; retiré = il devra le redemander.
/// </summary>
public sealed record MonPoste(
    Guid IdPoste,
    string NomPoste,
    DateTime PremiereConnexion,
    DateTime DerniereUtilisation,
    bool EstActif,
    bool EstCePoste);

/// <summary>Les règles des coordonnées, partagées par l'écran et le serveur.</summary>
public static class ReglesProfil
{
    public const int LongueurMaximaleEmail = 256;
    public const int LongueurMaximaleTelephone = 30;

    /// <returns>null si les coordonnées sont acceptables, sinon le message à afficher.</returns>
    public static string? Probleme(CoordonneesProfil c)
    {
        var email = c.Email?.Trim();
        if (!string.IsNullOrEmpty(email))
        {
            if (email.Length > LongueurMaximaleEmail) return "L'adresse e-mail est trop longue.";
            var arobase = email.IndexOf('@');
            if (arobase <= 0 || arobase != email.LastIndexOf('@') || !email[(arobase + 1)..].Contains('.') || email.Contains(' '))
                return "L'adresse e-mail n'est pas valide (exemple : nom@domaine.org).";
        }
        var telephone = c.Telephone?.Trim();
        if (!string.IsNullOrEmpty(telephone))
        {
            if (telephone.Length > LongueurMaximaleTelephone) return "Le numéro de téléphone est trop long.";
            if (!telephone.All(ch => char.IsDigit(ch) || ch is '+' or ' ' or '-' or '.' or '(' or ')'))
                return "Le numéro de téléphone ne doit contenir que des chiffres (et éventuellement +, espaces, tirets).";
        }
        return null;
    }
}
