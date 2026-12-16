using Eupfass.Domaine.Site;
using Eupfass.Poste.Donnees;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Modules.Administration;

/// <summary>Ce que l'écran montre avant l'envoi : l'historique lu et TOUTES les erreurs (lecture + contrôles).</summary>
public sealed record ApercuImportHistorique(Historique Historique, List<string> Erreurs)
{
    public bool PeutEtreEnvoye => Erreurs.Count == 0 && Historique.NombreLignes > 0;
}

/// <summary>
/// Import de l'historique du site, depuis le poste : lire le fichier, contrôler avec la même règle que le serveur
/// (les projets de Lite sont ceux du poste), puis envoyer EN LIGNE. Le serveur refait les contrôles.
/// </summary>
public sealed class ImportHistoriquePoste(BaseLocale db, ClientAdministration api)
{
    public async Task<ApercuImportHistorique> LireAsync(Stream fichier, CancellationToken ct = default)
    {
        var lu = FichierHistoriqueExcel.Lire(fichier);
        if (lu.Erreurs.Count > 0) return new(lu.Historique, lu.Erreurs);
        var projetsLite = await db.Projets.Where(p => !p.EstSupprime).Select(p => p.Nom).ToListAsync(ct);
        return new(lu.Historique, ReglesHistorique.Controler(lu.Historique, projetsLite));
    }

    public Task<ResultatApi<bool>> EnvoyerAsync(string? nomFichier, Historique historique) =>
        api.ImporterHistoriqueAsync(new DemandeImportHistorique(nomFichier, historique));
}
