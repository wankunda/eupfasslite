using D = Eupfass.Domaine.Administration.CatalogueDroits;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Eupfass.Domaine.Commun;
using Eupfass.Domaine.Prestations.Factures;

namespace Eupfass.Domaine.Prestations.Enquetes;

// L'enquête communautaire (reprise de la Suite, simplifiée pour l'étape 1 « bureau ») :
//   1. un QUESTIONNAIRE est rédigé puis publié (il est alors figé) ;
//   2. sur une facture vérifiée, on TIRE au hasard un ÉCHANTILLON de dossiers validés (30 par défaut) ;
//   3. chaque dossier tiré devient une FICHE : on complète l'identité du patient, on imprime, l'enquêteur va le voir ;
//   4. on saisit les RÉPONSES, on CLÔTURE l'échantillon ;
//   5. les résultats (totaux seulement) peuvent être PUBLIÉS sur le site quand au moins 10 fiches clôturées sont répondues ;
//   6. 12 mois après la clôture, on ANONYMISE : les identités sont effacées, les réponses restent.
// Attention : toute la base descend sur chaque poste (décision du 15/12/2026), donc les identités des patients aussi,
// dans la base locale chiffrée (SQLCipher). L'anonymisation les efface partout à la synchronisation suivante.

public enum StatutQuestionnaire
{
    /// <summary>En rédaction : modifiable.</summary>
    Brouillon = 0,
    /// <summary>Figé : on peut tirer des échantillons avec.</summary>
    Publie = 1,
    /// <summary>Plus proposé pour de nouveaux échantillons ; ses résultats restent consultables.</summary>
    Archive = 2,
}

/// <summary>Type d'une question (mêmes valeurs que la Suite).</summary>
public enum TypeQuestion
{
    TexteLibre = 0,
    OuiNon = 1,
    ChoixUnique = 2,
    ChoixMultiple = 3,
    Echelle = 4,
    Nombre = 5,
    Date = 6,
}

public enum StatutEchantillon
{
    /// <summary>Tiré : on complète les fiches et on saisit les réponses.</summary>
    EnCours = 0,
    /// <summary>Terminé : ses fiches répondues comptent pour la publication.</summary>
    Cloture = 1,
    /// <summary>Abandonné (motif obligatoire) : la facture peut recevoir un nouvel échantillon.</summary>
    Annule = 2,
}

public enum StatutFiche
{
    /// <summary>Identité du patient à compléter.</summary>
    AComplete = 0,
    /// <summary>Identité complète : la fiche peut être imprimée.</summary>
    Complete = 1,
    /// <summary>Réponses saisies, toutes les questions obligatoires répondues.</summary>
    Repondue = 2,
}

/// <summary>
/// Une question. Les options d'un choix sont de simples textes : une réponse retient leur POSITION (0, 1, 2...).
/// C'est sans risque car un questionnaire publié ne change plus.
/// </summary>
public sealed record QuestionEnquete(Guid Id, string? Section, string Libelle, TypeQuestion Type, bool Obligatoire,
    int? EchelleMin = null, int? EchelleMax = null, string? LibelleMin = null, string? LibelleMax = null, string? Aide = null,
    List<string>? Options = null)
{
    public List<string> LesOptions => Options ?? [];
}

/// <summary>Un questionnaire. Ses questions sont rangées en JSON dans une seule colonne : une seule ligne à synchroniser.</summary>
public class Questionnaire : Entite
{
    public string Intitule { get; set; } = string.Empty;
    public string? Description { get; set; }
    public StatutQuestionnaire Statut { get; set; } = StatutQuestionnaire.Brouillon;
    public string QuestionsJson { get; set; } = "[]";

    /// <summary>Résultats visibles sur le site public (page « Résultats de l'enquête »).</summary>
    public bool ResultatsPublics { get; set; }
    public DateTime? DatePublicationResultats { get; set; }
}

/// <summary>Un échantillon : les dossiers d'une facture tirés au sort pour l'enquête.</summary>
public class Echantillon : Entite
{
    public Guid IdFacture { get; set; }
    public string NumFacture { get; set; } = string.Empty;
    public Guid IdStructure { get; set; }
    public string Periode { get; set; } = string.Empty;
    public Guid IdQuestionnaire { get; set; }

    // ---- Le tirage, gardé pour pouvoir le REFAIRE et le contrôler ----
    public int NbEligibles { get; set; }
    public int NbTires { get; set; }
    public long Graine { get; set; }
    public string Algorithme { get; set; } = ReglesEnquete.Algorithme;
    public DateTime DateTirage { get; set; }
    public Guid IdTireur { get; set; }

    public StatutEchantillon Statut { get; set; } = StatutEchantillon.EnCours;

    /// <summary>L'enquêteur qui va voir les patients (un agent du socle).</summary>
    public Guid? IdEnqueteur { get; set; }
    public DateOnly? DateCloture { get; set; }
    public string? Motif { get; set; }
    public bool EstAnonymise { get; set; }
}

/// <summary>La fiche d'un dossier tiré : l'identité du patient (pour le retrouver) et ses réponses.</summary>
public class FicheEnquete : Entite
{
    public Guid IdEchantillon { get; set; }
    public Guid IdDossier { get; set; }
    public int Rang { get; set; }
    public string Numero { get; set; } = string.Empty;
    public string NumDossier { get; set; } = string.Empty;

    public string? NomPatient { get; set; }
    /// <summary>« M » ou « F ».</summary>
    public string? Sexe { get; set; }
    public DateOnly? DateNaissance { get; set; }
    public int? AgeEstime { get; set; }
    public string? Adresse { get; set; }
    public string? Repere { get; set; }
    public string? Telephone { get; set; }

    /// <summary>Tranche d'âge, calculée à la saisie : elle reste après l'anonymisation (les résultats s'en servent).</summary>
    public string? TrancheAge { get; set; }

    public string? ReponsesJson { get; set; }
    public DateOnly? DateReponse { get; set; }
    public StatutFiche Statut { get; set; } = StatutFiche.AComplete;
}

/// <summary>La réponse à une question : un texte (oui/non, nombre, date, échelle, texte libre) ou des positions d'options.</summary>
public sealed record ReponseFiche(string? Texte, List<int>? Choix = null)
{
    public bool EstVide => string.IsNullOrWhiteSpace(Texte) && (Choix is null || Choix.Count == 0);
}

// ======================== Contenus des opérations ========================

public sealed record SaisieQuestionnaire(Guid IdQuestionnaire, string Intitule, string? Description, List<QuestionEnquete> Questions);

public enum ActionQuestionnaire { Publier, Archiver }
public sealed record ChangementQuestionnaire(Guid IdQuestionnaire, ActionQuestionnaire Action);

public sealed record PublicationResultats(Guid IdQuestionnaire, bool Publier);

/// <summary>Le tirage fait sur le poste. Le serveur le REFAIT avec la même graine et refuse s'il ne trouve pas les mêmes dossiers.</summary>
public sealed record TirageEchantillon(Guid IdEchantillon, Guid IdFacture, Guid IdQuestionnaire, int Effectif, long Graine, List<Guid> DossiersTires);

public enum ActionEchantillon { Affecter, Cloturer, Rouvrir, Annuler, Anonymiser }
public sealed record ChangementEchantillon(Guid IdEchantillon, ActionEchantillon Action, Guid? IdEnqueteur = null, string? Motif = null);

public sealed record SaisieIdentite(Guid IdFiche, string? NomPatient, string? Sexe, DateOnly? DateNaissance, int? AgeEstime,
    string? Adresse, string? Repere, string? Telephone);

public sealed record SaisieReponses(Guid IdFiche, Dictionary<Guid, ReponseFiche> Reponses, DateOnly? DateReponse);

// ======================== Les règles ========================

public static class ReglesQuestionnaire
{
    public const int MaxQuestions = 100, MaxOptions = 20;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static List<QuestionEnquete> Questions(Questionnaire q) =>
        JsonSerializer.Deserialize<List<QuestionEnquete>>(q.QuestionsJson, Json) ?? [];

    public static string EnJson(List<QuestionEnquete> questions) => JsonSerializer.Serialize(questions, Json);

    public static bool AvecOptions(TypeQuestion t) => t is TypeQuestion.ChoixUnique or TypeQuestion.ChoixMultiple;

    public static string Libelle(TypeQuestion t) => t switch
    {
        TypeQuestion.TexteLibre => "Texte libre", TypeQuestion.OuiNon => "Oui / Non", TypeQuestion.ChoixUnique => "Choix unique",
        TypeQuestion.ChoixMultiple => "Choix multiple", TypeQuestion.Echelle => "Échelle", TypeQuestion.Nombre => "Nombre", _ => "Date",
    };

    public static string Libelle(StatutQuestionnaire s) => s switch
    {
        StatutQuestionnaire.Brouillon => "Brouillon", StatutQuestionnaire.Publie => "Publié", _ => "Archivé",
    };

    /// <summary>Contrôle le contenu (null = valable). Pour PUBLIER, il faut au moins une question.</summary>
    public static string? Controler(string intitule, string? description, IReadOnlyList<QuestionEnquete> questions, bool pourPublication = false)
    {
        if (string.IsNullOrWhiteSpace(intitule) || intitule.Trim().Length < 3) return "L'intitulé est obligatoire (3 caractères au moins).";
        if (intitule.Trim().Length > 150) return "L'intitulé : 150 caractères au plus.";
        if (description is { Length: > 500 }) return "La description : 500 caractères au plus.";
        if (questions.Count > MaxQuestions) return $"Un questionnaire compte {MaxQuestions} questions au plus.";
        if (pourPublication && questions.Count == 0) return "Ajoutez au moins une question avant de publier.";
        if (questions.Select(q => q.Id).Distinct().Count() != questions.Count) return "Deux questions portent le même identifiant.";
        for (var i = 0; i < questions.Count; i++)
        {
            var q = questions[i];
            var n = $"Question {i + 1} : ";
            if (string.IsNullOrWhiteSpace(q.Libelle)) return n + "le texte est obligatoire.";
            if (q.Libelle.Trim().Length > 300) return n + "300 caractères au plus.";
            if (!Enum.IsDefined(q.Type)) return n + "type inconnu.";
            if (q.Section is { Length: > 80 }) return n + "la section : 80 caractères au plus.";
            if (q.Aide is { Length: > 250 }) return n + "la consigne : 250 caractères au plus.";
            if (AvecOptions(q.Type))
            {
                var options = q.LesOptions.Select(o => o?.Trim() ?? "").ToList();
                if (options.Count < 2) return n + "un choix demande au moins 2 options.";
                if (options.Count > MaxOptions) return n + $"{MaxOptions} options au plus.";
                if (options.Any(o => o.Length == 0 || o.Length > 150)) return n + "chaque option doit avoir un texte (150 caractères au plus).";
                if (options.Distinct(StringComparer.OrdinalIgnoreCase).Count() != options.Count) return n + "deux options ont le même texte.";
            }
            else if (q.LesOptions.Count > 0) return n + "ce type de question n'a pas d'options.";
            if (q.Type == TypeQuestion.Echelle)
            {
                if (q.EchelleMin is not int min || q.EchelleMax is not int max) return n + "indiquez le minimum et le maximum de l'échelle.";
                if (min < 0 || max > 10 || min >= max) return n + "l'échelle va de 0 à 10 au plus, et le minimum doit être inférieur au maximum.";
            }
        }
        return null;
    }

    /// <summary>Raison de refuser l'enregistrement (null = permis). Seul un brouillon se modifie.</summary>
    public static string? RaisonRefusSaisie(SaisieQuestionnaire s, Questionnaire? existant) =>
        existant is { Statut: not StatutQuestionnaire.Brouillon }
            ? "Ce questionnaire est publié : il ne change plus. Dupliquez-le pour en faire une nouvelle version."
            : Controler(s.Intitule, s.Description, s.Questions);

    /// <returns>Le nouveau questionnaire à ajouter, ou null si on a modifié l'existant.</returns>
    public static Questionnaire? Appliquer(SaisieQuestionnaire s, Questionnaire? existant)
    {
        var q = existant ?? new Questionnaire { Id = s.IdQuestionnaire };
        q.Intitule = s.Intitule.Trim();
        q.Description = string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim();
        q.QuestionsJson = EnJson([.. s.Questions.Select(Nettoyer)]);
        return existant is null ? q : null;
    }

    private static QuestionEnquete Nettoyer(QuestionEnquete q) => q with
    {
        Libelle = q.Libelle.Trim(),
        Section = string.IsNullOrWhiteSpace(q.Section) ? null : q.Section.Trim(),
        Aide = string.IsNullOrWhiteSpace(q.Aide) ? null : q.Aide.Trim(),
        Options = AvecOptions(q.Type) ? [.. q.LesOptions.Select(o => o.Trim())] : null,
        EchelleMin = q.Type == TypeQuestion.Echelle ? q.EchelleMin : null,
        EchelleMax = q.Type == TypeQuestion.Echelle ? q.EchelleMax : null,
        LibelleMin = q.Type == TypeQuestion.Echelle ? q.LibelleMin?.Trim() : null,
        LibelleMax = q.Type == TypeQuestion.Echelle ? q.LibelleMax?.Trim() : null,
    };

    public static string? RaisonRefusChangement(Questionnaire? q, ChangementQuestionnaire c) => (q, c.Action) switch
    {
        (null, _) => "Questionnaire introuvable.",
        ({ Statut: StatutQuestionnaire.Brouillon }, ActionQuestionnaire.Publier) =>
            Controler(q.Intitule, q.Description, Questions(q), pourPublication: true),
        ({ Statut: StatutQuestionnaire.Publie }, ActionQuestionnaire.Archiver) => null,
        (_, ActionQuestionnaire.Publier) => "Seul un brouillon se publie.",
        _ => "Seul un questionnaire publié s'archive.",
    };

    public static void Appliquer(Questionnaire q, ChangementQuestionnaire c) =>
        q.Statut = c.Action == ActionQuestionnaire.Publier ? StatutQuestionnaire.Publie : StatutQuestionnaire.Archive;

    /// <summary>Copie d'un questionnaire (nouvelle version) : nouveaux identifiants de questions, en brouillon.</summary>
    public static SaisieQuestionnaire Dupliquer(Questionnaire q, Guid idNouveau) =>
        new(idNouveau, q.Intitule + " (copie)", q.Description, [.. Questions(q).Select(x => x with { Id = Guid.CreateVersion7() })]);

    /// <summary>Questionnaire exemple, à modifier avant de publier (aucune question n'est écrite en dur ailleurs).</summary>
    public static SaisieQuestionnaire Exemple(Guid id) => new(id, "Satisfaction des patients (exemple)", "Questionnaire exemple : modifiez-le avant de le publier.",
    [
        new(Guid.CreateVersion7(), "Accueil", "Avez-vous été reçu(e) dans cette structure à la date indiquée ?", TypeQuestion.OuiNon, true),
        new(Guid.CreateVersion7(), "Accueil", "Comment avez-vous été accueilli(e) ?", TypeQuestion.Echelle, true, 1, 5, "Très mal", "Très bien"),
        new(Guid.CreateVersion7(), "Paiement", "Qui a payé les soins ?", TypeQuestion.ChoixUnique, true,
            Options: ["Le patient lui-même", "Un membre de la famille", "Personne (gratuit)"]),
        new(Guid.CreateVersion7(), "Paiement", "Combien avez-vous payé ?", TypeQuestion.Nombre, false, Aide: "Montant en francs congolais, 0 si rien n'a été payé."),
        new(Guid.CreateVersion7(), "Remarques", "Avez-vous une remarque sur la qualité des soins ?", TypeQuestion.TexteLibre, false),
    ]);
}

public static class ReglesEnquete
{
    /// <summary>Codes de la Suite pour chaque action sur un échantillon.</summary>
    public static string PermissionPour(ActionEchantillon action) => action switch
    {
        ActionEchantillon.Affecter => D.Enquete.ConfierEchantillonsOps,
        ActionEchantillon.Anonymiser => D.Enquete.AnonymiserEnquete,
        _ => D.Enquete.CloturerEnquete, // clôturer, annuler, rouvrir
    };

    public const int EffectifParDefaut = 30, EffectifMax = 500;

    /// <summary>Le calcul du tirage (gardé avec l'échantillon : on sait lequel rejouer).</summary>
    public const string Algorithme = "SplitMix64+Fisher-Yates v1";

    /// <summary>Seuil de publication : sous 10 réponses, un résultat pourrait désigner un patient.</summary>
    public const int SeuilPublication = 10;

    /// <summary>Délai avant d'effacer les identités, après la clôture.</summary>
    public const int MoisAvantAnonymisation = 12;

    public static string Libelle(StatutEchantillon s) => s switch
    {
        StatutEchantillon.EnCours => "En cours", StatutEchantillon.Cloture => "Clôturé", _ => "Annulé",
    };

    public static string Libelle(StatutFiche s) => s switch
    {
        StatutFiche.AComplete => "Identité à compléter", StatutFiche.Complete => "Prête à imprimer", _ => "Répondue",
    };

    // ---------------------------------------------------------------- tirage

    /// <summary>Les dossiers tirables d'une facture : les dossiers validés (pas les ajournés, encore suspects).</summary>
    public static List<Dossier> Eligibles(Facture f) => [.. f.Dossiers.Where(d => !d.EstSupprime && d.Etat == EtatDossier.Valide)];

    public static string? RaisonRefusTirage(Facture? facture, Questionnaire? questionnaire, int effectif, bool echantillonExistant)
    {
        if (facture is null) return "Facture introuvable.";
        if (facture.Etat is not (EtatFacture.Verifiee or EtatFacture.Validee or EtatFacture.Payee))
            return "On tire un échantillon sur une facture vérifiée (tous ses dossiers sont décidés).";
        if (echantillonExistant) return "Cette facture a déjà un échantillon (annulez-le d'abord pour en tirer un autre).";
        if (questionnaire is not { Statut: StatutQuestionnaire.Publie }) return "Choisissez un questionnaire publié.";
        if (effectif is < 1 or > EffectifMax) return $"L'effectif doit être entre 1 et {EffectifMax} dossiers.";
        if (Eligibles(facture).Count == 0) return "Cette facture n'a aucun dossier validé à tirer.";
        return null;
    }

    /// <summary>
    /// Tire <paramref name="n"/> dossiers au hasard de façon REPRODUCTIBLE : mêmes dossiers + même graine = même résultat,
    /// sur n'importe quel poste (on n'utilise pas System.Random, dont le résultat peut changer d'une version de .NET à l'autre).
    /// Les dossiers sont triés (numéro puis identifiant), puis mélangés par Fisher-Yates avec le générateur SplitMix64.
    /// </summary>
    public static List<Guid> Tirer(IEnumerable<Dossier> eligibles, int n, long graine)
    {
        var liste = eligibles.OrderBy(d => d.NumDossier, StringComparer.Ordinal).ThenBy(d => d.Id).Select(d => d.Id).ToArray();
        n = Math.Clamp(n, 0, liste.Length);
        var etat = unchecked((ulong)graine);
        for (var i = 0; i < n; i++)
        {
            var j = i + (int)(Suivant(ref etat) % (ulong)(liste.Length - i));
            (liste[i], liste[j]) = (liste[j], liste[i]);
        }
        return [.. liste.Take(n)];
    }

    private static ulong Suivant(ref ulong etat)
    {
        unchecked
        {
            etat += 0x9E3779B97F4A7C15UL;
            var z = etat;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    public static long NouvelleGraine() => BitConverter.ToInt64(RandomNumberGenerator.GetBytes(8));

    /// <summary>Identifiant d'une fiche, calculé : le poste et le serveur créent la MÊME fiche sans se parler.</summary>
    public static Guid IdFiche(Guid idEchantillon, int rang) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"fiche|{idEchantillon}|{rang}")).AsSpan(0, 16));

    /// <summary>Crée l'échantillon et ses fiches (rang 1 = premier tiré). Le serveur appelle la même méthode.</summary>
    public static (Echantillon Echantillon, List<FicheEnquete> Fiches) Creer(TirageEchantillon t, Facture facture, Guid idTireur, DateTime maintenant)
    {
        var dossiers = facture.Dossiers.ToDictionary(d => d.Id);
        var e = new Echantillon
        {
            Id = t.IdEchantillon, IdFacture = facture.Id, NumFacture = facture.NumFacture, IdStructure = facture.IdStructure,
            Periode = facture.Periode, IdQuestionnaire = t.IdQuestionnaire, NbEligibles = Eligibles(facture).Count,
            NbTires = t.DossiersTires.Count, Graine = t.Graine, DateTirage = maintenant, IdTireur = idTireur,
        };
        var fiches = t.DossiersTires.Select((id, i) => new FicheEnquete
        {
            Id = IdFiche(e.Id, i + 1), IdEchantillon = e.Id, IdDossier = id, Rang = i + 1,
            Numero = $"EC-{facture.NumFacture}-{i + 1:00}", NumDossier = dossiers[id].NumDossier,
        }).ToList();
        return (e, fiches);
    }

    /// <summary>Le serveur refait le tirage : il doit trouver exactement les mêmes dossiers, dans le même ordre.</summary>
    public static bool TirageConforme(TirageEchantillon t, Facture facture) =>
        Tirer(Eligibles(facture), t.Effectif, t.Graine).SequenceEqual(t.DossiersTires);

    // ---------------------------------------------------------------- vie de l'échantillon

    public static string? RaisonRefusChangement(Echantillon? e, ChangementEchantillon c, DateOnly aujourdhui, bool enqueteurExiste) => (e, c.Action) switch
    {
        (null, _) => "Échantillon introuvable.",
        ({ EstAnonymise: true }, _) => "Cet échantillon est anonymisé : il ne change plus.",
        ({ Statut: StatutEchantillon.EnCours }, ActionEchantillon.Affecter) => enqueteurExiste || c.IdEnqueteur is null ? null : "Enquêteur inconnu.",
        ({ Statut: StatutEchantillon.EnCours }, ActionEchantillon.Cloturer) => null,
        ({ Statut: StatutEchantillon.EnCours }, ActionEchantillon.Annuler) => MotifObligatoire(c.Motif),
        ({ Statut: StatutEchantillon.Cloture }, ActionEchantillon.Rouvrir) => MotifObligatoire(c.Motif),
        ({ Statut: StatutEchantillon.Cloture }, ActionEchantillon.Anonymiser) =>
            e.DateCloture is { } d && d.AddMonths(MoisAvantAnonymisation) <= aujourdhui
                ? null : $"On anonymise {MoisAvantAnonymisation} mois après la clôture.",
        _ => "Cette action n'est pas possible dans l'état actuel de l'échantillon.",
    };

    private static string? MotifObligatoire(string? motif) =>
        string.IsNullOrWhiteSpace(motif) || motif.Trim().Length < 5 ? "Le motif est obligatoire (5 caractères au moins)."
        : motif.Length > 250 ? "Le motif : 250 caractères au plus." : null;

    public static void Appliquer(Echantillon e, IEnumerable<FicheEnquete> fiches, ChangementEchantillon c, DateOnly aujourdhui)
    {
        switch (c.Action)
        {
            case ActionEchantillon.Affecter: e.IdEnqueteur = c.IdEnqueteur; break;
            case ActionEchantillon.Cloturer: (e.Statut, e.DateCloture) = (StatutEchantillon.Cloture, aujourdhui); break;
            case ActionEchantillon.Rouvrir: (e.Statut, e.DateCloture, e.Motif) = (StatutEchantillon.EnCours, null, c.Motif!.Trim()); break;
            case ActionEchantillon.Annuler: (e.Statut, e.Motif) = (StatutEchantillon.Annule, c.Motif!.Trim()); break;
            case ActionEchantillon.Anonymiser:
                e.EstAnonymise = true;
                foreach (var f in fiches)
                    (f.NomPatient, f.DateNaissance, f.AgeEstime, f.Adresse, f.Repere, f.Telephone) = (null, null, null, null, null, null);
                break;
        }
    }

    // ---------------------------------------------------------------- fiches

    public static string? RaisonRefusFiche(Echantillon? e) => e switch
    {
        null => "Échantillon introuvable.",
        { EstAnonymise: true } => "Cet échantillon est anonymisé.",
        { Statut: not StatutEchantillon.EnCours } => "L'échantillon n'est pas en cours : rouvrez-le pour modifier une fiche.",
        _ => null,
    };

    /// <summary>
    /// Contrôle l'identité (null = valable). Obligatoires : nom, sexe, adresse, et la date de naissance OU l'âge estimé
    /// (beaucoup de patients ne connaissent pas leur date de naissance). Le téléphone est facultatif.
    /// </summary>
    public static string? ControlerIdentite(SaisieIdentite i, DateOnly aujourdhui)
    {
        if (string.IsNullOrWhiteSpace(i.NomPatient) || i.NomPatient.Trim().Length < 3) return "Le nom complet du patient est obligatoire.";
        if (i.NomPatient.Trim().Length > 100) return "Le nom : 100 caractères au plus.";
        if (i.Sexe is not ("M" or "F")) return "Le sexe est obligatoire (M ou F).";
        if (i.DateNaissance is null && i.AgeEstime is null) return "Indiquez la date de naissance ou, si elle est inconnue, l'âge estimé.";
        if (i.DateNaissance is { } n && (n > aujourdhui || n.Year < 1900)) return "La date de naissance n'est pas valable.";
        if (i.AgeEstime is < 0 or > 120) return "L'âge estimé doit être entre 0 et 120 ans.";
        if (string.IsNullOrWhiteSpace(i.Adresse)) return "L'adresse est obligatoire.";
        if (i.Adresse.Trim().Length > 250) return "L'adresse : 250 caractères au plus.";
        if (i.Repere is { Length: > 150 }) return "Le point de repère : 150 caractères au plus.";
        if (!string.IsNullOrWhiteSpace(i.Telephone))
        {
            var t = i.Telephone.Trim();
            var chiffres = t.Count(char.IsDigit);
            if (t.Length > 25 || chiffres is < 8 or > 15 || t.Any(c => !(char.IsDigit(c) || " +-().".Contains(c))))
                return "Le numéro de téléphone n'est pas valable (8 à 15 chiffres).";
        }
        return null;
    }

    public static void Appliquer(FicheEnquete f, SaisieIdentite i, DateOnly aujourdhui)
    {
        f.NomPatient = i.NomPatient!.Trim();
        f.Sexe = i.Sexe;
        f.DateNaissance = i.DateNaissance;
        f.AgeEstime = i.AgeEstime;
        f.Adresse = i.Adresse!.Trim();
        f.Repere = string.IsNullOrWhiteSpace(i.Repere) ? null : i.Repere.Trim();
        f.Telephone = string.IsNullOrWhiteSpace(i.Telephone) ? null : i.Telephone.Trim();
        f.TrancheAge = Tranche(i.DateNaissance, i.AgeEstime, aujourdhui);
        if (f.Statut == StatutFiche.AComplete) f.Statut = StatutFiche.Complete;
    }

    public static string Tranche(DateOnly? naissance, int? ageEstime, DateOnly aujourdhui)
    {
        int? age = naissance is { } n ? aujourdhui.Year - n.Year - (aujourdhui < n.AddYears(aujourdhui.Year - n.Year) ? 1 : 0) : ageEstime;
        return age switch { null => "—", < 5 => "0-4 ans", < 15 => "5-14 ans", < 25 => "15-24 ans", < 45 => "25-44 ans", < 65 => "45-64 ans", _ => "65 ans et plus" };
    }

    // ---------------------------------------------------------------- réponses

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static Dictionary<Guid, ReponseFiche> Reponses(FicheEnquete f) =>
        string.IsNullOrEmpty(f.ReponsesJson) ? [] : JsonSerializer.Deserialize<Dictionary<Guid, ReponseFiche>>(f.ReponsesJson, Json) ?? [];

    /// <summary>Contrôle et nettoie une réponse selon le type de la question. Réponse vide = (null, null).</summary>
    public static (string? Erreur, ReponseFiche? Reponse) Normaliser(QuestionEnquete q, ReponseFiche r, DateOnly aujourdhui)
    {
        if (r.EstVide) return (null, null);
        var v = r.Texte?.Trim();
        var nom = $"« {q.Libelle} » : ";
        switch (q.Type)
        {
            case TypeQuestion.TexteLibre:
                return v is { Length: > 2000 } ? (nom + "2000 caractères au plus.", null) : (null, new(v));
            case TypeQuestion.OuiNon:
                return v is "Oui" or "Non" ? (null, new(v)) : (nom + "répondez Oui ou Non.", null);
            case TypeQuestion.ChoixUnique or TypeQuestion.ChoixMultiple:
                var choix = (r.Choix ?? []).Distinct().Order().ToList();
                if (q.Type == TypeQuestion.ChoixUnique && choix.Count > 1) return (nom + "une seule réponse est permise.", null);
                if (choix.Any(c => c < 0 || c >= q.LesOptions.Count)) return (nom + "choix inconnu.", null);
                return (null, new(null, choix));
            case TypeQuestion.Echelle:
                return int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= (q.EchelleMin ?? 0) && n <= (q.EchelleMax ?? 10)
                    ? (null, new(n.ToString(CultureInfo.InvariantCulture)))
                    : (nom + $"un nombre entre {q.EchelleMin} et {q.EchelleMax}.", null);
            case TypeQuestion.Nombre:
                return decimal.TryParse(v?.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) && Math.Abs(d) <= 1_000_000_000m
                    ? (null, new(d.ToString(CultureInfo.InvariantCulture)))
                    : (nom + "un nombre valable.", null);
            default:
                return DateOnly.TryParseExact(v, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) && date.Year >= 1900 && date <= aujourdhui
                    ? (null, new(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)))
                    : (nom + "une date valable, pas dans le futur.", null);
        }
    }

    public static string? RaisonRefusReponses(FicheEnquete? f, IReadOnlyList<QuestionEnquete> questions, SaisieReponses s, DateOnly aujourdhui)
    {
        if (f is null) return "Fiche introuvable.";
        if (f.Statut == StatutFiche.AComplete) return "Complétez d'abord l'identité du patient.";
        foreach (var (idQuestion, reponse) in s.Reponses)
        {
            var q = questions.FirstOrDefault(x => x.Id == idQuestion);
            if (q is null) return "Une réponse porte sur une question qui n'est pas dans le questionnaire.";
            if (Normaliser(q, reponse, aujourdhui).Erreur is { } erreur) return erreur;
        }
        if (s.DateReponse is { } jour && (jour > aujourdhui || jour.Year < 1900)) return "La date de réponse n'est pas valable.";
        return null;
    }

    /// <summary>Questions obligatoires sans réponse : la fiche reste « prête » tant qu'il en manque.</summary>
    public static List<string> ObligatoiresManquantes(IReadOnlyList<QuestionEnquete> questions, IReadOnlyDictionary<Guid, ReponseFiche> reponses) =>
        [.. questions.Where(q => q.Obligatoire && (!reponses.TryGetValue(q.Id, out var r) || r.EstVide)).Select(q => q.Libelle)];

    public static void Appliquer(FicheEnquete f, IReadOnlyList<QuestionEnquete> questions, SaisieReponses s, DateOnly aujourdhui)
    {
        var propres = new Dictionary<Guid, ReponseFiche>();
        foreach (var (id, r) in s.Reponses)
            if (Normaliser(questions.First(q => q.Id == id), r, aujourdhui).Reponse is { } n) propres[id] = n;
        f.ReponsesJson = JsonSerializer.Serialize(propres, Json);
        f.DateReponse = s.DateReponse;
        f.Statut = propres.Count > 0 && ObligatoiresManquantes(questions, propres).Count == 0 ? StatutFiche.Repondue : StatutFiche.Complete;
    }

    // ---------------------------------------------------------------- publication

    /// <summary>Les fiches qui comptent pour le site : répondues, dans un échantillon clôturé.</summary>
    public static List<FicheEnquete> FichesPubliables(IEnumerable<Echantillon> echantillons, IEnumerable<FicheEnquete> fiches)
    {
        var clotures = echantillons.Where(e => !e.EstSupprime && e.Statut == StatutEchantillon.Cloture).Select(e => e.Id).ToHashSet();
        return [.. fiches.Where(f => !f.EstSupprime && f.Statut == StatutFiche.Repondue && clotures.Contains(f.IdEchantillon))];
    }

    public static string? RaisonRefusPublication(Questionnaire? q, PublicationResultats p, int nbFichesPubliables) =>
        q is null ? "Questionnaire introuvable."
        : p.Publier && q.Statut == StatutQuestionnaire.Brouillon ? "Un brouillon n'a pas de résultats."
        : p.Publier && nbFichesPubliables < SeuilPublication
            ? $"Il faut au moins {SeuilPublication} fiches répondues dans des échantillons clôturés (il y en a {nbFichesPubliables})."
        : null;

    public static void Appliquer(Questionnaire q, PublicationResultats p, DateTime maintenant) =>
        (q.ResultatsPublics, q.DatePublicationResultats) = (p.Publier, p.Publier ? maintenant : null);
}

// ======================== Résultats ========================

public sealed record ResultatChoix(string Libelle, int Nombre);

public sealed record ResultatQuestion(QuestionEnquete Question, int NbReponses, int NbFiches, List<ResultatChoix> Repartition,
    decimal? Moyenne, decimal? Minimum, decimal? Maximum, List<string> Textes);

public sealed record ResultatsQuestionnaire(Questionnaire Questionnaire, int NbFiches, int NbEchantillons, List<ResultatQuestion> Questions,
    List<ResultatChoix> ParSexe, List<ResultatChoix> ParTranche);

public static class ResultatsEnquete
{
    /// <summary>
    /// Dépouille les réponses d'un questionnaire. Aucune identité n'en sort : seulement des comptes, le sexe et la tranche d'âge.
    /// <paramref name="avecTextes"/> = false pour le site public : jamais de texte libre (un patient a pu y écrire un nom).
    /// </summary>
    public static ResultatsQuestionnaire Calculer(Questionnaire q, IReadOnlyList<FicheEnquete> fiches, bool avecTextes)
    {
        var reponses = fiches.Select(ReglesEnquete.Reponses).ToList();
        var lignes = new List<ResultatQuestion>();
        foreach (var question in ReglesQuestionnaire.Questions(q))
        {
            var rs = reponses.Select(r => r.GetValueOrDefault(question.Id)).Where(r => r is { EstVide: false }).Select(r => r!).ToList();
            var repartition = new List<ResultatChoix>();
            decimal? moyenne = null, min = null, max = null;
            var textes = new List<string>();
            switch (question.Type)
            {
                case TypeQuestion.OuiNon:
                    repartition.AddRange(new[] { "Oui", "Non" }.Select(v => new ResultatChoix(v, rs.Count(r => r.Texte == v))));
                    break;
                case TypeQuestion.ChoixUnique or TypeQuestion.ChoixMultiple:
                    repartition.AddRange(question.LesOptions.Select((o, i) => new ResultatChoix(o, rs.Count(r => r.Choix?.Contains(i) == true))));
                    break;
                case TypeQuestion.Echelle:
                    var notes = rs.Select(r => int.Parse(r.Texte!, CultureInfo.InvariantCulture)).ToList();
                    for (var v = question.EchelleMin ?? 0; v <= (question.EchelleMax ?? 10); v++)
                        repartition.Add(new(v.ToString(CultureInfo.InvariantCulture), notes.Count(x => x == v)));
                    if (notes.Count > 0) moyenne = Math.Round((decimal)notes.Average(), 2);
                    break;
                case TypeQuestion.Nombre:
                    var nombres = rs.Select(r => decimal.Parse(r.Texte!, CultureInfo.InvariantCulture)).ToList();
                    if (nombres.Count > 0) (moyenne, min, max) = (Math.Round(nombres.Average(), 2), nombres.Min(), nombres.Max());
                    break;
                case TypeQuestion.TexteLibre when avecTextes:
                    textes.AddRange(rs.Select(r => r.Texte!).Take(200));
                    break;
            }
            lignes.Add(new(question, rs.Count, fiches.Count, repartition, moyenne, min, max, textes));
        }
        return new(q, fiches.Count, fiches.Select(f => f.IdEchantillon).Distinct().Count(), lignes,
            [new("Hommes", fiches.Count(f => f.Sexe == "M")), new("Femmes", fiches.Count(f => f.Sexe == "F"))],
            [.. fiches.GroupBy(f => f.TrancheAge ?? "—").OrderBy(g => g.Key).Select(g => new ResultatChoix(g.Key, g.Count()))]);
    }
}
