namespace Eupfass.Serveur.Connexion;

/// <summary>
/// Réglages des jetons, lus dans appsettings.json (section « Jetons »).
/// La clé de signature est un SECRET : en développement elle va dans les « user secrets »,
/// en production dans une variable d'environnement. Jamais dans le dépôt Git.
/// </summary>
public sealed class OptionsJetons
{
    public const string Section = "Jetons";

    public string Emetteur { get; set; } = "eupfass-lite";
    public string Audience { get; set; } = "eupfass-lite-postes";

    /// <summary>Au moins 32 caractères (256 bits) pour l'algorithme HMAC-SHA256.</summary>
    public string CleSignature { get; set; } = string.Empty;

    /// <summary>Durée du badge JWT. Court : si un badge est volé, il ne sert pas longtemps.</summary>
    public TimeSpan DureeJeton { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>Durée du jeton de renouvellement : au-delà, il faut retaper son mot de passe en ligne.</summary>
    public TimeSpan DureeRenouvellement { get; set; } = TimeSpan.FromDays(30);

    /// <summary>
    /// En développement seulement : un nouveau poste est autorisé tout de suite.
    /// En production, laisser à false : un administrateur autorise chaque poste.
    /// </summary>
    public bool AutoriserNouveauxPostes { get; set; }
}
