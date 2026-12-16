using System.Security.Cryptography;
using System.Text;
using Eupfass.Domaine.Commun;

namespace Eupfass.Domaine.Prestations.Plaintes;

// =====================================================================================
// Registre des plaintes (repris de la Suite, module Registres réduit aux plaintes).
// - Une plainte arrive par le SITE (le plaignant reçoit un numéro et un code de suivi montré une seule fois ;
//   le serveur n'en garde que l'empreinte) ou est saisie par un agent (téléphone, courrier...).
// - Elle ne se supprime jamais : elle change de statut, jusqu'à Clôturée ou Annulée (avec un motif).
// - Le site ne montre au plaignant que le statut, les dates et la réponse écrite pour lui.
// - Les plaintes EAS/HS (exploitation, abus et harcèlement sexuels) sont réservées aux comptes habilités.
// =====================================================================================

public enum CanalPlainte
{
    SiteWeb = 0,
    Telephone = 1,
    Email = 2,
    Courrier = 3,
    EnPersonne = 4,
    BoiteSuggestions = 5,
    Verificateur = 6,
    NumeroVert = 7,
    Autre = 9,
}

public enum CategoriePlainte
{
    FacturationPaiement = 0,
    Verification = 1,
    QualiteSoins = 2,
    ComportementPersonnel = 3,
    FraudeCorruption = 4,
    /// <summary>Exploitation, abus et harcèlement sexuels : plainte SENSIBLE.</summary>
    EasHs = 5,
    MarcheRecrutement = 6,
    Autre = 9,
}

public enum TypePlaignant
{
    Usager = 0,
    Communaute = 1,
    Structure = 2,
    Prestataire = 3,
    Partenaire = 4,
    Agent = 5,
    Anonyme = 8,
    Autre = 9,
}

public enum GravitePlainte
{
    Faible = 0,
    Moyenne = 1,
    Elevee = 2,
    Critique = 3,
}

/// <summary>Les nombres sont ceux de la Suite : ne jamais les renuméroter.</summary>
public enum StatutPlainte
{
    Recue = 0,
    EnCours = 1,
    ReponseDonnee = 2,
    Escaladee = 3,
    Cloturee = 4,
    /// <summary>Saisie par erreur : une plainte ne se supprime pas, elle s'annule avec un motif.</summary>
    Annulee = 5,
}

/// <summary>Une plainte du registre.</summary>
public class Plainte : Entite
{
    /// <summary>« PL-2026-001 », donné par le serveur (vide sur le poste tant que la plainte n'est pas synchronisée).</summary>
    public string Numero { get; set; } = string.Empty;
    public DateOnly DateReception { get; set; }
    public CanalPlainte Canal { get; set; }
    public CategoriePlainte Categorie { get; set; }
    public TypePlaignant TypePlaignant { get; set; }
    public GravitePlainte Gravite { get; set; } = GravitePlainte.Moyenne;
    public StatutPlainte Statut { get; set; } = StatutPlainte.Recue;

    /// <summary>Entité concernée : une structure de la liste, ou à défaut un texte libre.</summary>
    public Guid? IdStructure { get; set; }
    public string? EntiteLibre { get; set; }
    public string? Province { get; set; }
    public string Description { get; set; } = string.Empty;

    /// <summary>Le plaignant a demandé l'anonymat : son nom et son contact ne sont pas gardés.</summary>
    public bool Anonyme { get; set; }
    public string? NomPlaignant { get; set; }
    public string? ContactPlaignant { get; set; }

    /// <summary>Réception + délai de réponse, fixé à la création.</summary>
    public DateOnly DateLimiteReponse { get; set; }
    public DateOnly? DateReponse { get; set; }

    /// <summary>Décision interne (jamais montrée sur le site).</summary>
    public string? Decision { get; set; }

    /// <summary>Texte communiqué au plaignant (visible sur le site avec son code de suivi).</summary>
    public string? ReponseAuPlaignant { get; set; }
    public bool? PlaignantSatisfait { get; set; }
    public string? Observations { get; set; }

    /// <summary>Motif du dernier changement de statut (annulation, escalade, recours).</summary>
    public string? MotifStatut { get; set; }

    /// <summary>Empreinte SHA-256 du code de suivi remis au plaignant du site ; vide pour une plainte saisie par un agent.</summary>
    public string? CodeSuiviEmpreinte { get; set; }
    public Guid? IdCreePar { get; set; }
}

/// <summary>Plainte déposée sur le site, sans compte.</summary>
public sealed class DepotPlaintePublique
{
    public CategoriePlainte Categorie { get; set; }
    public TypePlaignant TypePlaignant { get; set; } = TypePlaignant.Usager;

    /// <summary>Type « Structure de santé » : la structure choisie dans la liste.</summary>
    public Guid? IdStructure { get; set; }

    /// <summary>Les autres types : l'entité écrite à la main.</summary>
    public string? Entite { get; set; }
    public string? Province { get; set; }
    public string Description { get; set; } = string.Empty;
    public bool Anonyme { get; set; }
    public string? Nom { get; set; }
    public string? Contact { get; set; }
}

/// <summary>Accusé de réception montré tout de suite au plaignant.</summary>
/// <param name="CodeSuivi">Montré une seule fois : le serveur n'en garde que l'empreinte.</param>
public sealed record ResultatDepotPlainte(string Numero, string CodeSuivi, DateOnly DateLimiteReponse);

/// <summary>Ce que le site montre au plaignant (jamais la décision interne).</summary>
public sealed record SuiviPlaintePublique(string Numero, DateOnly DateReception, string Statut, DateOnly DateLimiteReponse, DateOnly? DateReponse, string? Reponse);

/// <summary>Saisie d'une plainte par un agent, ou correction de sa fiche (contenu de l'opération « EnregistrerPlainte »).</summary>
/// <param name="IdPlainte">Choisi par le poste pour une nouvelle plainte.</param>
public sealed record SaisiePlainte(Guid IdPlainte, DateOnly? DateReception, CanalPlainte Canal, CategoriePlainte Categorie, TypePlaignant TypePlaignant,
    GravitePlainte Gravite, Guid? IdStructure, string? EntiteLibre, string? Province, string Description, bool Anonyme, string? NomPlaignant,
    string? ContactPlaignant, string? Observations);

/// <summary>Changement de statut (contenu de l'opération « ChangerStatutPlainte »).</summary>
/// <param name="Motif">Obligatoire pour Annulée, Escaladée et pour une réouverture (recours).</param>
public sealed record ChangementStatutPlainte(Guid IdPlainte, StatutPlainte Statut, string? Motif, DateOnly? DateReponse, string? Decision,
    string? ReponseAuPlaignant, bool? PlaignantSatisfait);

/// <summary>Règles pures du registre des plaintes, partagées par le site, le serveur et le poste.</summary>
public static class ReglesPlaintes
{
    public const int LongueurDescription = 4000, LongueurTexte = 2000, LongueurEntite = 200, LongueurProvince = 100,
        LongueurNom = 150, LongueurContact = 150, LongueurMotif = 500;

    /// <summary>Délai de réponse standard (paramètre de la Suite, 15 jours par défaut).</summary>
    public const int DelaiReponseJours = 15;

    /// <summary>Description minimale d'une plainte du site (un agent peut saisir plus court : il connaît le contexte).</summary>
    public const int DescriptionMinimalePublique = 20, DescriptionMinimale = 10;

    public static bool EstSensible(CategoriePlainte c) => c == CategoriePlainte.EasHs;

    public static DateOnly DateLimiteReponse(DateOnly reception) => reception.AddDays(DelaiReponseJours);

    /// <summary>
    /// « Hors délai » : la réponse est arrivée après la date limite, ou il n'y en a pas encore et la date limite est passée
    /// (sauf plainte clôturée ou annulée).
    /// </summary>
    public static bool HorsDelai(Plainte p, DateOnly aujourdhui)
    {
        if (p.DateReponse is { } r) return r > p.DateLimiteReponse;
        if (p.Statut is StatutPlainte.Cloturee or StatutPlainte.Annulee) return false;
        return aujourdhui > p.DateLimiteReponse;
    }

    /// <summary>Statuts vers lesquels une plainte peut passer. Clôturée et Annulée sont définitifs.</summary>
    public static IReadOnlyList<StatutPlainte> Transitions(StatutPlainte statut) => statut switch
    {
        StatutPlainte.Recue => [StatutPlainte.EnCours, StatutPlainte.Escaladee, StatutPlainte.ReponseDonnee, StatutPlainte.Annulee],
        StatutPlainte.EnCours => [StatutPlainte.ReponseDonnee, StatutPlainte.Escaladee, StatutPlainte.Annulee],
        StatutPlainte.Escaladee => [StatutPlainte.EnCours, StatutPlainte.ReponseDonnee],
        // Recours : le plaignant n'est pas d'accord, la plainte repart en traitement
        StatutPlainte.ReponseDonnee => [StatutPlainte.Cloturee, StatutPlainte.EnCours, StatutPlainte.Escaladee],
        _ => [],
    };

    /// <summary>Libellé montré au plaignant sur le site (on ne détaille pas l'escalade).</summary>
    public static string StatutPublic(StatutPlainte s) => s switch
    {
        StatutPlainte.Recue => "Reçue",
        StatutPlainte.EnCours or StatutPlainte.Escaladee => "En cours de traitement",
        StatutPlainte.ReponseDonnee => "Réponse donnée",
        StatutPlainte.Cloturee => "Clôturée",
        _ => "Annulée",
    };

    public static string Libelle(StatutPlainte s) => s switch
    {
        StatutPlainte.Recue => "Reçue",
        StatutPlainte.EnCours => "En cours",
        StatutPlainte.ReponseDonnee => "Réponse donnée",
        StatutPlainte.Escaladee => "Escaladée",
        StatutPlainte.Cloturee => "Clôturée",
        _ => "Annulée",
    };

    public static string Libelle(CategoriePlainte c) => c switch
    {
        CategoriePlainte.FacturationPaiement => "Facturation et paiement",
        CategoriePlainte.Verification => "Résultat de la vérification",
        CategoriePlainte.QualiteSoins => "Qualité des soins",
        CategoriePlainte.ComportementPersonnel => "Comportement du personnel",
        CategoriePlainte.FraudeCorruption => "Fraude ou corruption",
        CategoriePlainte.EasHs => "Exploitation, abus ou harcèlement sexuels (EAS/HS)",
        CategoriePlainte.MarcheRecrutement => "Marché ou recrutement",
        _ => "Autre",
    };

    public static string Libelle(TypePlaignant t) => t switch
    {
        TypePlaignant.Usager => "Patient ou usager",
        TypePlaignant.Communaute => "Communauté ou société civile",
        TypePlaignant.Structure => "Structure de santé",
        TypePlaignant.Prestataire => "Prestataire ou fournisseur",
        TypePlaignant.Partenaire => "Partenaire ou bailleur",
        TypePlaignant.Agent => "Agent de l'EUP FASS",
        TypePlaignant.Anonyme => "Anonyme",
        _ => "Autre",
    };

    public static string Libelle(CanalPlainte c) => c switch
    {
        CanalPlainte.SiteWeb => "Site web",
        CanalPlainte.Telephone => "Téléphone",
        CanalPlainte.NumeroVert => "Numéro vert",
        CanalPlainte.Email => "E-mail",
        CanalPlainte.Courrier => "Courrier",
        CanalPlainte.EnPersonne => "En personne",
        CanalPlainte.BoiteSuggestions => "Boîte à suggestions",
        CanalPlainte.Verificateur => "Constat d'un vérificateur",
        _ => "Autre",
    };

    public static string Libelle(GravitePlainte g) => g switch
    {
        GravitePlainte.Faible => "Faible",
        GravitePlainte.Moyenne => "Moyenne",
        GravitePlainte.Elevee => "Élevée",
        _ => "Critique",
    };

    /// <summary>Types que le public peut choisir (pas « Agent » ni « Anonyme » : l'anonymat est une case à cocher).</summary>
    public static IReadOnlyList<TypePlaignant> TypesPublics { get; } =
        [TypePlaignant.Usager, TypePlaignant.Communaute, TypePlaignant.Structure, TypePlaignant.Prestataire, TypePlaignant.Partenaire, TypePlaignant.Autre];

    /// <summary>Contrôle d'un dépôt du site (null = permis). <paramref name="structureExiste"/> : la structure choisie est connue.</summary>
    public static string? RaisonRefusDepot(DepotPlaintePublique d, bool structureExiste)
    {
        var description = (d.Description ?? "").Trim();
        if (description.Length < DescriptionMinimalePublique) return $"Décrivez votre plainte ({DescriptionMinimalePublique} caractères au moins).";
        if (description.Length > LongueurDescription) return $"La description est trop longue ({LongueurDescription} caractères au maximum).";
        if (!Enum.IsDefined(d.Categorie) || !TypesPublics.Contains(d.TypePlaignant))
            return "Choisissez le sujet et le type de plaignant dans les listes.";
        if (d.TypePlaignant == TypePlaignant.Structure)
        {
            if (d.IdStructure is null) return "Choisissez la structure concernée dans la liste.";
            if (!structureExiste) return "Structure inconnue : choisissez-la dans la liste.";
        }
        else if (string.IsNullOrWhiteSpace(d.Entite)) return "Indiquez l'entité concernée.";
        if ((d.Entite?.Length ?? 0) > LongueurEntite || (d.Province?.Length ?? 0) > LongueurProvince
            || (d.Nom?.Length ?? 0) > LongueurNom || (d.Contact?.Length ?? 0) > LongueurContact)
            return "Un des champs est trop long.";
        // Sans anonymat, il faut un moyen de rejoindre le plaignant (sinon on ne pourrait pas lui répondre)
        if (!d.Anonyme && string.IsNullOrWhiteSpace(d.Contact))
            return "Indiquez un téléphone ou une adresse e-mail pour vous répondre, ou cochez « Je souhaite rester anonyme ».";
        return null;
    }

    /// <summary>La plainte créée par un dépôt du site (le numéro est donné ensuite par le serveur).</summary>
    public static Plainte Creer(DepotPlaintePublique d, string codeSuivi, DateOnly aujourdhui) => new()
    {
        DateReception = aujourdhui, Canal = CanalPlainte.SiteWeb, Statut = StatutPlainte.Recue, Categorie = d.Categorie,
        TypePlaignant = d.Anonyme ? TypePlaignant.Anonyme : d.TypePlaignant,
        // Gravité provisoire : l'agent qui trie la plainte la corrige (EAS/HS et fraude partent en « Élevée »)
        Gravite = d.Categorie is CategoriePlainte.EasHs or CategoriePlainte.FraudeCorruption ? GravitePlainte.Elevee : GravitePlainte.Moyenne,
        IdStructure = d.TypePlaignant == TypePlaignant.Structure ? d.IdStructure : null,
        EntiteLibre = d.TypePlaignant == TypePlaignant.Structure ? null : Nettoyer(d.Entite),
        Province = Nettoyer(d.Province), Description = d.Description.Trim(), Anonyme = d.Anonyme,
        NomPlaignant = d.Anonyme ? null : Nettoyer(d.Nom), ContactPlaignant = d.Anonyme ? null : Nettoyer(d.Contact),
        DateLimiteReponse = DateLimiteReponse(aujourdhui), CodeSuiviEmpreinte = Empreinte(codeSuivi),
    };

    /// <summary>Contrôle de la saisie d'un agent (null = permis). <paramref name="existante"/> : la plainte corrigée, null pour une nouvelle.</summary>
    public static string? RaisonRefusSaisie(SaisiePlainte s, Plainte? existante, DateOnly aujourdhui)
    {
        if (existante is { Statut: StatutPlainte.Cloturee or StatutPlainte.Annulee }) return "Une plainte clôturée ou annulée ne se modifie plus.";
        if (existante is null && s.DateReception is null) return "Indiquez la date de réception.";
        if (s.DateReception > aujourdhui) return "La date de réception ne peut pas être dans le futur.";
        var description = (s.Description ?? "").Trim();
        if (description.Length < DescriptionMinimale) return $"Décrivez la plainte ({DescriptionMinimale} caractères au moins).";
        if (description.Length > LongueurDescription) return $"La description est trop longue ({LongueurDescription} caractères au maximum).";
        if (!Enum.IsDefined(s.Canal) || !Enum.IsDefined(s.Categorie) || !Enum.IsDefined(s.TypePlaignant) || !Enum.IsDefined(s.Gravite))
            return "Choisissez le canal, la catégorie, le type de plaignant et la gravité dans les listes.";
        if (s.IdStructure is null && string.IsNullOrWhiteSpace(s.EntiteLibre)) return "Indiquez l'entité concernée (structure de la liste, ou texte libre).";
        if ((s.EntiteLibre?.Length ?? 0) > LongueurEntite || (s.Province?.Length ?? 0) > LongueurProvince || (s.NomPlaignant?.Length ?? 0) > LongueurNom
            || (s.ContactPlaignant?.Length ?? 0) > LongueurContact || (s.Observations?.Length ?? 0) > LongueurTexte)
            return "Un des champs est trop long.";
        return null;
    }

    /// <summary>
    /// Applique la saisie d'un agent. Nouvelle plainte : renvoie la plainte à ajouter. Correction : modifie <paramref name="existante"/>
    /// (le canal et la date de réception d'une plainte du site ne changent pas).
    /// </summary>
    public static Plainte? Appliquer(SaisiePlainte s, Plainte? existante, Guid idActeur)
    {
        var p = existante ?? new Plainte
        {
            Id = s.IdPlainte, DateReception = s.DateReception!.Value, Canal = s.Canal, DateLimiteReponse = DateLimiteReponse(s.DateReception!.Value),
            IdCreePar = idActeur,
        };
        if (existante is { Canal: not CanalPlainte.SiteWeb })
        {
            p.Canal = s.Canal;
            if (s.DateReception is { } d && d != p.DateReception) (p.DateReception, p.DateLimiteReponse) = (d, DateLimiteReponse(d));
        }
        p.Categorie = s.Categorie;
        p.TypePlaignant = s.Anonyme ? TypePlaignant.Anonyme : s.TypePlaignant;
        p.Gravite = s.Gravite;
        p.IdStructure = s.IdStructure;
        p.EntiteLibre = s.IdStructure is null ? Nettoyer(s.EntiteLibre) : null;
        p.Province = Nettoyer(s.Province);
        p.Description = s.Description.Trim();
        p.Anonyme = s.Anonyme;
        p.NomPlaignant = s.Anonyme ? null : Nettoyer(s.NomPlaignant);
        p.ContactPlaignant = s.Anonyme ? null : Nettoyer(s.ContactPlaignant);
        p.Observations = Nettoyer(s.Observations);
        return existante is null ? p : null;
    }

    /// <summary>Contrôle d'un changement de statut (null = permis).</summary>
    public static string? RaisonRefusChangement(Plainte? p, ChangementStatutPlainte c, DateOnly aujourdhui)
    {
        if (p is null || p.EstSupprime) return "Plainte introuvable.";
        if (!Transitions(p.Statut).Contains(c.Statut)) return $"Une plainte « {Libelle(p.Statut)} » ne peut pas passer à « {Libelle(c.Statut)} ».";
        var reouverture = p.Statut == StatutPlainte.ReponseDonnee && c.Statut is StatutPlainte.EnCours or StatutPlainte.Escaladee;
        if ((c.Statut is StatutPlainte.Annulee or StatutPlainte.Escaladee || reouverture) && string.IsNullOrWhiteSpace(c.Motif))
            return c.Statut == StatutPlainte.Annulee ? "Le motif de l'annulation est obligatoire."
                 : reouverture ? "Indiquez le motif du recours (pourquoi la plainte repart en traitement)."
                 : "Indiquez le motif de l'escalade.";
        if (c.Motif is { Length: > LongueurMotif }) return $"Le motif : {LongueurMotif} caractères au plus.";
        if (c.Statut == StatutPlainte.ReponseDonnee)
        {
            if (string.IsNullOrWhiteSpace(c.ReponseAuPlaignant)) return "Écrivez la réponse donnée au plaignant (elle est visible sur le site avec son code de suivi).";
            if (c.DateReponse is { } d && (d > aujourdhui || d < p.DateReception)) return "La date de réponse doit être entre la réception et aujourd'hui.";
        }
        if ((c.Decision?.Length ?? 0) > LongueurTexte || (c.ReponseAuPlaignant?.Length ?? 0) > LongueurTexte) return $"Un texte : {LongueurTexte} caractères au plus.";
        return null;
    }

    public static void Appliquer(Plainte p, ChangementStatutPlainte c, DateOnly aujourdhui)
    {
        p.Statut = c.Statut;
        p.MotifStatut = Nettoyer(c.Motif) ?? p.MotifStatut;
        if (c.Statut == StatutPlainte.ReponseDonnee)
        {
            p.DateReponse = c.DateReponse ?? aujourdhui;
            p.Decision = Nettoyer(c.Decision);
            p.ReponseAuPlaignant = Nettoyer(c.ReponseAuPlaignant);
        }
        if (c.Statut == StatutPlainte.Cloturee) p.PlaignantSatisfait = c.PlaignantSatisfait;
    }

    // ----- Numéro et code de suivi -----

    /// <summary>Le numéro suivant de l'année : PL-2026-001, PL-2026-002... (les numéros existants de l'année sont donnés).</summary>
    public static string NumeroSuivant(IEnumerable<string> numerosDeLAnnee, int annee)
    {
        var prefixe = $"PL-{annee}-";
        var dernier = numerosDeLAnnee.Where(n => n.StartsWith(prefixe, StringComparison.Ordinal))
            .Select(n => int.TryParse(n[prefixe.Length..], out var x) ? x : 0).DefaultIfEmpty(0).Max();
        return $"{prefixe}{dernier + 1:000}";
    }

    // Alphabet sans caractères qui se ressemblent (0/O, 1/I) : le code se recopie à la main
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    /// <summary>Code de suivi aléatoire, ex. « K7MQP-X2HTR ».</summary>
    public static string GenererCode()
    {
        var code = new StringBuilder();
        foreach (var o in RandomNumberGenerator.GetBytes(10)) code.Append(Alphabet[o % Alphabet.Length]);
        return $"{code.ToString(0, 5)}-{code.ToString(5, 5)}";
    }

    /// <summary>Empreinte SHA-256 (hexadécimal) du code, sans tirets ni espaces, en majuscules.</summary>
    public static string Empreinte(string? code)
    {
        var net = new string((code ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(net)));
    }

    /// <summary>Le code va-t-il avec la plainte ? Comparaison en temps constant (on ne devine rien à la durée de la réponse).</summary>
    public static bool CodeValide(Plainte p, string? code) =>
        p.CodeSuiviEmpreinte is { } attendue
        && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(attendue), Encoding.ASCII.GetBytes(Empreinte(code)));

    public static SuiviPlaintePublique Suivi(Plainte p) => new(p.Numero, p.DateReception, StatutPublic(p.Statut), p.DateLimiteReponse, p.DateReponse,
        p.Statut is StatutPlainte.ReponseDonnee or StatutPlainte.Cloturee ? p.ReponseAuPlaignant : null);

    private static string? Nettoyer(string? texte) => string.IsNullOrWhiteSpace(texte) ? null : texte.Trim();
}
