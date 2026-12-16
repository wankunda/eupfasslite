using System.Text.Json;

namespace Eupfass.Poste.Session;

/// <summary>
/// Les réglages de CE poste, comme le fichier parametres.json de la Suite. Aucune valeur secrète ici :
/// ni mot de passe ni jeton (le jeton de renouvellement reste dans la base locale chiffrée).
/// </summary>
public sealed class ParametresLocaux
{
    /// <summary>Adresse du serveur, toujours terminée par « / » (ex. https://eupfasskor.com/).</summary>
    public string AdresseServeur { get; set; } = string.Empty;

    /// <summary>« Se souvenir de moi sur ce poste » : la session reprend seule au prochain lancement.</summary>
    public bool SeSouvenir { get; set; }

    /// <summary>Le dernier compte connecté (celui que l'on reconnecte au lancement).</summary>
    public Guid? DernierUtilisateurId { get; set; }

    /// <summary>Paramètres › Notifications : les rappels et alertes s'affichent aussi en bulle Windows.</summary>
    public bool BullesWindows { get; set; } = true;
}

/// <summary>
/// Lit et enregistre <see cref="ParametresLocaux"/> dans un petit fichier JSON du dossier de l'application.
/// Un seul objet pour toute l'application (Singleton). Sans chemin (tests), tout reste en mémoire.
/// </summary>
public sealed class StockageParametresLocaux
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private readonly string? _chemin;
    private readonly string _adresseParDefaut;
    private readonly Lock _verrou = new();
    private ParametresLocaux? _enMemoire;

    /// <param name="chemin">Fichier JSON (null : rien sur le disque).</param>
    /// <param name="adresseParDefaut">Adresse utilisée tant que personne n'en a enregistré une autre.</param>
    public StockageParametresLocaux(string? chemin, string adresseParDefaut)
    {
        _chemin = chemin;
        _adresseParDefaut = AdresseServeur.Normaliser(adresseParDefaut)
            ?? throw new ArgumentException(AdresseServeur.Probleme(adresseParDefaut), nameof(adresseParDefaut));
    }

    /// <summary>Une COPIE des réglages : la modifier ne change rien tant qu'on n'appelle pas <see cref="Enregistrer"/>.</summary>
    public ParametresLocaux Lire()
    {
        lock (_verrou)
        {
            _enMemoire ??= Charger();
            return Copier(_enMemoire);
        }
    }

    public void Enregistrer(ParametresLocaux parametres)
    {
        lock (_verrou)
        {
            _enMemoire = Copier(parametres);
            if (_chemin is null) return;
            Directory.CreateDirectory(Path.GetDirectoryName(_chemin)!);
            File.WriteAllText(_chemin, JsonSerializer.Serialize(_enMemoire, Options));
        }
    }

    /// <summary>Le dossier des données du poste (base locale, parametres.json), affiché dans Paramètres.</summary>
    public string? Dossier => _chemin is null ? null : Path.GetDirectoryName(_chemin);

    /// <summary>L'adresse à utiliser pour parler au serveur (celle du fichier si elle est valable, sinon celle par défaut).</summary>
    public Uri Adresse() => new(Lire().AdresseServeur);

    private ParametresLocaux Charger()
    {
        ParametresLocaux? lus = null;
        if (_chemin is not null && File.Exists(_chemin))
        {
            try { lus = JsonSerializer.Deserialize<ParametresLocaux>(File.ReadAllText(_chemin)); }
            catch (JsonException) { /* fichier abîmé : on repart des valeurs par défaut */ }
        }
        lus ??= new ParametresLocaux();
        // Une adresse vide ou refusée (fichier modifié à la main) est remplacée par celle par défaut
        lus.AdresseServeur = AdresseServeur.Normaliser(lus.AdresseServeur) ?? _adresseParDefaut;
        return lus;
    }

    private static ParametresLocaux Copier(ParametresLocaux p) => new()
    {
        AdresseServeur = p.AdresseServeur,
        SeSouvenir = p.SeSouvenir,
        DernierUtilisateurId = p.DernierUtilisateurId,
        BullesWindows = p.BullesWindows
    };
}
