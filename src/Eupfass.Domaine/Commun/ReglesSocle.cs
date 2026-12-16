using D = Eupfass.Domaine.Administration.CatalogueDroits;
using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Performances;

namespace Eupfass.Domaine.Commun;

/// <summary>Les contrôles avant d'enregistrer une ligne du socle (null = permis, sinon la raison).</summary>
public static class ReglesSocle
{
    /// <summary>Les types du socle, par nom : sert au poste, au serveur et à l'import Excel.</summary>
    public static readonly IReadOnlyDictionary<string, Type> Types = new Dictionary<string, Type>
    {
        [nameof(Bailleur)] = typeof(Bailleur),
        [nameof(Projet)] = typeof(Projet),
        [nameof(ZoneSante)] = typeof(ZoneSante),
        [nameof(Structure)] = typeof(Structure),
        [nameof(Succursale)] = typeof(Succursale),
        [nameof(Fonction)] = typeof(Fonction),
        [nameof(Agent)] = typeof(Agent),
        // Contrats et tarifs : saisis dans le référentiel d'Achat, utilisés par l'import des factures
        [nameof(Contrat)] = typeof(Contrat),
        [nameof(Tarif)] = typeof(Tarif),
        // Contrats de performance : catalogue d'indicateurs et paliers de paiement, par projet
        [nameof(Indicateur)] = typeof(Indicateur),
        [nameof(PalierPerformance)] = typeof(PalierPerformance),
    };

    public static string? RaisonRefus(Entite entite) => entite switch
    {
        Bailleur b when string.IsNullOrWhiteSpace(b.Nom) => "Donnez un nom au bailleur.",
        Fonction f when string.IsNullOrWhiteSpace(f.Nom) => "Donnez un nom à la fonction.",
        Projet p when string.IsNullOrWhiteSpace(p.Nom) => "Donnez un nom au projet.",
        Projet p when p.TauxFondsEquite is < 0 or > 100 => "Le taux du fonds d'équité doit être entre 0 et 100 %.",
        ZoneSante z when string.IsNullOrWhiteSpace(z.Nom) => "Donnez un nom à la zone de santé.",
        Structure s when string.IsNullOrWhiteSpace(s.Nom) => "Donnez un nom à la structure.",
        Succursale s when string.IsNullOrWhiteSpace(s.Nom) => "La désignation de la succursale est obligatoire.",
        Succursale s when (s.Code?.Length ?? 0) > 20 => "Le code ne doit pas dépasser 20 caractères.",
        Succursale s when !Enum.IsDefined(s.Type) => "Type de succursale inconnu (Siège ou Antenne).",
        Agent a when string.IsNullOrWhiteSpace(NomCompletDe(a)) => "Saisissez le nom de l'agent.",
        Contrat c when string.IsNullOrWhiteSpace(c.Numero) => "Saisissez le numéro du contrat.",
        Contrat c when c.IdStructure == Guid.Empty => "Choisissez la structure du contrat.",
        Contrat c when c.ValeurContrat < 0 => "La valeur du contrat ne peut pas être négative.",
        Contrat c when c.DateFin < c.DateDebut => "La fin du contrat est avant son début.",
        Contrat c when !Enum.IsDefined(c.TypeContrat) => "Choisissez le type du contrat.",
        Contrat c when c.TypeContrat == TypeContrat.Performance && !ReglesPerformance.PeriodesPossibles.Contains(c.PeriodeEvaluation)
            => "La période d'évaluation d'un contrat de performance : 1 mois, 3 mois (trimestre) ou 6 mois (semestre).",
        Tarif t when t.IdContrat == Guid.Empty => "Choisissez le contrat du tarif.",
        Tarif t when string.IsNullOrWhiteSpace(t.Service) => "Saisissez le service du tarif.",
        Tarif t when t.Tp < 0 || t.TmContractuel < 0 => "Le TP et le TM ne peuvent pas être négatifs.",
        Tarif t when t.DateDebut is { } d && t.DateFin is { } f && f < d => "La fin du tarif est avant son début.",
        Indicateur i when i.IdProjet == Guid.Empty => "Choisissez le projet de l'indicateur.",
        Indicateur i when string.IsNullOrWhiteSpace(i.Code) || string.IsNullOrWhiteSpace(i.Libelle) => "Saisissez le code et le libellé de l'indicateur.",
        Indicateur i when i.Cible is <= 0 => "La cible doit être plus grande que 0 (laissez-la vide si l'indicateur n'en a pas).",
        PalierPerformance p when ReglesPerformance.RaisonRefusPalier(p) is { } refus => refus,
        Bailleur or Fonction or Projet or ZoneSante or Structure or Succursale or Agent or Contrat or Tarif or Indicateur or PalierPerformance => null,
        _ => $"« {entite.GetType().Name} » ne fait pas partie du socle.",
    };

    /// <summary>
    /// Les permissions de la Suite pour chaque type du socle : (ajouter, modifier). Chaque donnée de référence se gère
    /// dans le module qui s'en sert : agents, fonctions et succursales dans Présence ; tout le reste dans Achat.
    /// </summary>
    private static readonly Dictionary<string, (string Ajouter, string Modifier)> Droits = new()
    {
        [nameof(Bailleur)] = (D.Projets.AjouterBailleur, D.Projets.ModifierBailleur),
        [nameof(Projet)] = (D.Projets.AjouterProjet, D.Projets.ModifierProjet),
        [nameof(ZoneSante)] = (D.Projets.AjouterZone, D.Projets.ModifierZone),
        [nameof(Structure)] = (D.Projets.AjouterStructure, D.Projets.ModifierStructure),
        [nameof(Indicateur)] = (D.Projets.AjouterIndicateur, D.Projets.ModifierIndicateur),
        [nameof(PalierPerformance)] = (D.Projets.GererPaliers, D.Projets.GererPaliers),
        [nameof(Contrat)] = (D.Contrats.AjouterContrat, D.Contrats.ModifierContrat),
        [nameof(Tarif)] = (D.Contrats.AjouterTarif, D.Contrats.ModifierTarif),
        [nameof(Agent)] = (D.Personnel.AjouterAgent, D.Personnel.ModifierAgent),
        [nameof(Fonction)] = (D.Personnel.AjouterFonction, D.Personnel.ModifierFonction),
        [nameof(Succursale)] = (D.Admin.AjouterSuccursale, D.Admin.ModifierSuccursale),
    };

    /// <summary>
    /// La permission qu'il faut pour enregistrer une ligne de ce type : « Ajouter » pour une nouvelle ligne,
    /// « Modifier » pour une ligne existante. Le serveur refait ce contrôle (GestionnaireEnregistrerSocle).
    /// </summary>
    public static string PermissionPour(string typeEntite, bool creation) =>
        Droits.TryGetValue(typeEntite, out var d) ? (creation ? d.Ajouter : d.Modifier) : D.Admin.ImporterDonneesBase;

    /// <summary>Peut-on ajouter OU modifier des lignes de ce type ? (pour afficher les boutons et l'import Excel)</summary>
    public static bool PeutGerer(string typeEntite, Func<string, bool> aPermission) =>
        Droits.TryGetValue(typeEntite, out var d) && (aPermission(d.Ajouter) || aPermission(d.Modifier));

    /// <summary>Le module de Lite qui gère ce type : Présence pour agents, fonctions et succursales ; Achat pour le reste.</summary>
    public static string ModuleLite(string typeEntite) =>
        typeEntite is nameof(Agent) or nameof(Fonction) or nameof(Succursale) ? Modules.Presence : Modules.AchatPrestations;

    /// <summary>Texte affiché dans les listes : « Antenne de Kabinda (KAB) » (ReglesSuccursales.Affichage de la Suite).</summary>
    public static string Affichage(Succursale s) => string.IsNullOrWhiteSpace(s.Code) ? s.Nom : $"{s.Nom} ({s.Code})";

    /// <summary>
    /// « Nom Postnom Prénom » comme dans la Suite (ApplicationUser.NomComplet). Une fiche ancienne ou importée
    /// sans ces trois champs garde son NomComplet.
    /// </summary>
    public static string NomCompletDe(Agent a)
    {
        var noms = string.Join(' ', new[] { a.Nom, a.Postnom, a.Prenom }.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!.Trim()));
        return noms.Length > 0 ? noms : a.NomComplet.Trim();
    }

    /// <summary>
    /// Met la fiche en forme avant de l'enregistrer (poste et serveur) : NomComplet recalculé, champs cachés vidés
    /// (pas de conjoint si l'agent n'est pas marié, pas de numéro sans pièce), comme le formulaire de la Suite.
    /// </summary>
    public static void Preparer(Entite entite)
    {
        // Code de succursale normalisé comme dans la Suite : « kab » devient « KAB »
        if (entite is Succursale s) s.Code = string.IsNullOrWhiteSpace(s.Code) ? null : s.Code.Trim().ToUpperInvariant();
        if (entite is not Agent a) return;
        a.NomComplet = NomCompletDe(a);
        if (a.EtatCivil != EtatCivil.Marie) a.NomConjoint = null;
        if (a.TypePieceIdentite == TypePieceIdentite.Aucune) (a.NumeroPieceIdentite, a.ExpirationPieceIdentite) = (null, null);
    }
}
