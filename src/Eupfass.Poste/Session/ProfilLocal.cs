using System.Security.Cryptography;

namespace Eupfass.Poste.Session;

/// <summary>
/// Ce que le poste garde d'un utilisateur après une connexion EN LIGNE réussie,
/// pour qu'il puisse se reconnecter plus tard SANS réseau.
/// Le mot de passe lui-même n'est jamais gardé : seulement une empreinte (voir <see cref="EmpreinteMotDePasse"/>).
/// </summary>
public class ProfilLocal
{
    public Guid IdUtilisateur { get; set; }

    /// <summary>En minuscules, pour que « Jean » et « jean » soient le même compte.</summary>
    public string Identifiant { get; set; } = string.Empty;
    public string NomComplet { get; set; } = string.Empty;

    /// <summary>Les permissions, une par ligne (SQLite n'a pas de colonne « liste »).</summary>
    public string Permissions { get; set; } = string.Empty;

    public byte[]? EmpreinteMotDePasse { get; set; }
    public byte[] Sel { get; set; } = [];

    /// <summary>Sert à obtenir un nouveau badge auprès du serveur sans retaper le mot de passe.</summary>
    public string? JetonRenouvellement { get; set; }

    public DateTime DerniereConnexionEnLigne { get; set; }

    /// <summary>Mot de passe provisoire pas encore changé : la connexion hors ligne est refusée.</summary>
    public bool DoitChangerMotDePasse { get; set; }

    public IReadOnlySet<string> ListePermissions() =>
        Permissions.Split('\n', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
}

/// <summary>Une valeur propre à ce poste (ex. son identifiant). Table clé → valeur.</summary>
public class ParametrePoste
{
    public string Cle { get; set; } = string.Empty;
    public string Valeur { get; set; } = string.Empty;
}

/// <summary>
/// Transforme un mot de passe en empreinte avec PBKDF2 : un calcul volontairement lent (100 000 tours),
/// pour qu'un voleur du fichier SQLite ne puisse pas essayer des millions de mots de passe.
/// Le « sel » (aléatoire, différent pour chaque profil) empêche d'utiliser des tables toutes faites.
/// </summary>
public static class EmpreinteMotDePasse
{
    private const int Tours = 100_000;

    public static byte[] NouveauSel() => RandomNumberGenerator.GetBytes(16);

    public static byte[] Calculer(string motDePasse, byte[] sel) =>
        Rfc2898DeriveBytes.Pbkdf2(motDePasse, sel, Tours, HashAlgorithmName.SHA256, 32);

    /// <summary>Comparaison « en temps constant » : la durée ne révèle pas combien d'octets sont justes.</summary>
    public static bool Verifier(string motDePasse, byte[] sel, byte[] empreinte) =>
        CryptographicOperations.FixedTimeEquals(Calculer(motDePasse, sel), empreinte);
}
