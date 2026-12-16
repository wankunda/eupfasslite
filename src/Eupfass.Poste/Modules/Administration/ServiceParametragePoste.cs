using ClosedXML.Excel;
using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Presence;
using Eupfass.Poste.Donnees;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Modules.Administration;

/// <summary>
/// Le tableau de bord d'Administration (repris de l'accueil Administration de la Suite). Les nombres null sont
/// inconnus : ils viennent du serveur, qui ne répond pas hors ligne (ou le compte n'a pas la permission).
/// </summary>
public sealed record TableauDeBordAdministration(EtatParametrage Parametrage, int? ComptesActifs, int? ComptesBloques,
    int? PostesEnAttente, int OperationsAEnvoyer, int AgentsActifs);

/// <summary>
/// Lot 7 : aider l'administrateur à remplir une base vide. La mise en route (ce qui est déjà saisi), la création
/// des rôles types et les modèles Excel vides du socle.
/// </summary>
public sealed class ServiceParametragePoste(BaseLocale db, ClientAdministration api, DossierFichiers dossier)
{
    /// <summary>
    /// Compte ce que contient la base. Le socle est compté sur le poste (il est synchronisé) ; les rôles, comptes
    /// et postes sont demandés au serveur : hors ligne (ou sans la permission) ils restent inconnus (null).
    /// </summary>
    public async Task<EtatParametrage> EtatAsync(CancellationToken ct = default) => (await TableauDeBordAsync(ct)).Parametrage;

    /// <summary>Les chiffres de l'accueil Administration et l'état de la mise en route, en un seul passage au serveur.</summary>
    public async Task<TableauDeBordAdministration> TableauDeBordAsync(CancellationToken ct = default)
    {
        var roles = await api.ListerRolesAsync();
        var comptes = await api.ListerComptesAsync();
        var postes = await api.ListerPostesAsync();
        var etat = await EtatAsync(roles, comptes, postes, ct);
        return new TableauDeBordAdministration(etat,
            comptes.Valeur?.Count(c => c.EstActif), comptes.Valeur?.Count(c => c.EstBloque),
            postes.Valeur?.Count(p => !p.EstAutorise),
            await db.OperationsEnAttente.CountAsync(ct),
            await db.Agents.CountAsync(a => !a.EstSupprime && a.EstActif, ct));
    }

    private async Task<EtatParametrage> EtatAsync(ResultatApi<List<RoleResume>> roles, ResultatApi<List<CompteResume>> comptes,
        ResultatApi<List<PosteResume>> postes, CancellationToken ct)
    {
        var gardiens = (await db.Agents.AsNoTracking().Where(a => !a.EstSupprime && a.EstActif).ToListAsync(ct)).Count(ReglesRegistre.EstGardien);
        return new EtatParametrage(
            roles.Valeur?.Count, comptes.Valeur?.Count, postes.Valeur?.Count(p => p.EstAutorise),
            await db.Projets.CountAsync(x => !x.EstSupprime, ct),
            await db.ZonesSante.CountAsync(x => !x.EstSupprime, ct),
            await db.Succursales.CountAsync(x => !x.EstSupprime, ct),
            await db.Structures.CountAsync(x => !x.EstSupprime, ct),
            await db.Agents.CountAsync(x => !x.EstSupprime, ct),
            await db.Contrats.CountAsync(x => !x.EstSupprime, ct),
            await db.Tarifs.CountAsync(x => !x.EstSupprime, ct),
            gardiens,
            await db.GardesPlanifiees.CountAsync(x => !x.EstSupprime, ct));
    }

    /// <summary>Crée sur le serveur les rôles types qui manquent (en ligne). Renvoie un message pour l'écran.</summary>
    public async Task<(bool Reussi, string Message)> CreerRolesTypesAsync()
    {
        var existants = await api.ListerRolesAsync();
        if (existants.Erreur is not null) return (false, existants.Erreur);

        var manquants = RolesTypes.Manquants(existants.Valeur!.Select(r => r.Nom));
        if (manquants.Count == 0) return (true, "Les rôles types existent déjà.");
        var crees = new List<string>();
        foreach (var r in manquants)
        {
            var resultat = await api.CreerRoleAsync(new DemandeRole(r.Nom, r.Description, [.. r.Permissions]));
            if (!resultat.EstReussi)
                return (false, $"{(crees.Count > 0 ? $"Créés : {string.Join(", ", crees)}. " : "")}Arrêt sur « {r.Nom} » : {resultat.Erreur}");
            crees.Add(r.Nom);
        }
        return (true, $"Rôles créés : {string.Join(", ", crees)}. Vous pouvez ajuster leurs permissions.");
    }

    /// <summary>
    /// Le modèle Excel vide d'un type du socle : les titres attendus en ligne 1 (ceux que lit l'import), une ligne
    /// d'aide en commentaire. Enregistré dans « Documents\EUPFASS Lite ».
    /// </summary>
    /// <returns>Le chemin complet du fichier.</returns>
    public Task<string> EnregistrerModeleAsync(string typeEntite, CancellationToken ct = default)
        => dossier.EnregistrerAsync($"Modele {typeEntite}.xlsx", Modele(typeEntite), ct);

    public static byte[] Modele(string typeEntite)
    {
        if (!ImportSocle.Colonnes.TryGetValue(typeEntite, out var colonnes))
            throw new ArgumentException($"Type inconnu : {typeEntite}.", nameof(typeEntite));

        using var classeur = new XLWorkbook();
        var feuille = classeur.AddWorksheet(typeEntite);
        for (var i = 0; i < colonnes.Length; i++)
        {
            var cellule = feuille.Cell(1, i + 1);
            cellule.Value = colonnes[i];
            cellule.Style.Font.Bold = true;
            cellule.Style.Fill.BackgroundColor = XLColor.FromHtml("#E8E4F3");
            if (Aide(colonnes[i]) is { } aide) cellule.CreateComment().AddText(aide);
        }
        feuille.SheetView.FreezeRows(1);
        feuille.Columns(1, colonnes.Length).Width = 24;

        using var flux = new MemoryStream();
        classeur.SaveAs(flux);
        return flux.ToArray();
    }

    /// <summary>Ce qu'il faut mettre dans une colonne (commentaire sur le titre).</summary>
    private static string? Aide(string colonne) => colonne switch
    {
        "TauxFondsEquite" => "Pourcentage, ex. 10 pour 10 %.",
        "Projet" => "Nom exact d'un projet déjà saisi.",
        "Bailleur" => "Sigle ou nom exact d'un bailleur déjà saisi (peut rester vide).",
        "Sigle" => "Sigle court, ex. BM (peut rester vide).",
        "ZoneSante" => "Nom exact d'une zone de santé déjà saisie.",
        "Succursale" => "Nom exact d'une succursale déjà saisie (peut rester vide).",
        "Structure" => "Nom exact d'une structure déjà saisie.",
        "Contrat" => "Numéro exact d'un contrat déjà saisi.",
        "Actif" => "Oui ou Non (vide = Oui).",
        "Fonction" => "Nom exact d'une fonction déjà saisie (peut rester vide). Gardien ou Sentinelle pour les gardiens.",
        "DateDebut" or "DateFin" => "Date, ex. 01/01/2027.",
        "TP" or "TM" => "Montants pour un épisode : TP = part payée par le projet, TM = ticket modérateur prévu.",
        _ => null,
    };
}
