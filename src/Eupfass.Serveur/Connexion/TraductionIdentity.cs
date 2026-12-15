using Microsoft.AspNetCore.Identity;

namespace Eupfass.Serveur.Connexion;

/// <summary>Les messages d'Identity sont en anglais : on traduit les plus courants.</summary>
public static class TraductionIdentity
{
    public static string Traduire(IdentityResult resultat) => string.Join(" ", resultat.Errors.Select(e => e.Code switch
    {
        "DuplicateUserName" => "Cet identifiant est déjà pris.",
        "DuplicateRoleName" => "Un rôle porte déjà ce nom.",
        "PasswordTooShort" => "Le mot de passe doit faire au moins 8 caractères.",
        "PasswordRequiresDigit" => "Le mot de passe doit contenir au moins un chiffre.",
        "PasswordRequiresLower" => "Le mot de passe doit contenir au moins une minuscule.",
        "PasswordRequiresUpper" => "Le mot de passe doit contenir au moins une majuscule.",
        "PasswordMismatch" => "Mot de passe actuel incorrect.",
        "InvalidUserName" => "L'identifiant contient des caractères non permis (lettres, chiffres, - . _ @ seulement).",
        _ => e.Description,
    }));
}
