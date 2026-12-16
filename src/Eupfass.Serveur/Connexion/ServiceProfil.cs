using Eupfass.Domaine.Connexion;
using Eupfass.Serveur.Donnees;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Connexion;

/// <summary>
/// « Mon profil » côté serveur (comme ServiceProfil de la Suite, sans la photo ni la fiche agent :
/// dans Lite un compte n'est lié à aucun agent). Chaque méthode ne touche QUE le compte de l'appelant.
/// </summary>
public sealed class ServiceProfil(EupfassDbContext db, UserManager<Utilisateur> comptes, TimeProvider horloge)
{
    public async Task<ProfilUtilisateur?> LireAsync(Guid idUtilisateur, CancellationToken ct = default)
    {
        var compte = await comptes.FindByIdAsync(idUtilisateur.ToString());
        if (compte is null || !compte.EstActif) return null;
        var roles = (await comptes.GetRolesAsync(compte)).OrderBy(r => r).ToList();
        return new ProfilUtilisateur(compte.UserName ?? "", compte.NomComplet, compte.Email, compte.PhoneNumber, roles);
    }

    /// <returns>Le profil à jour, ou le message d'erreur.</returns>
    public async Task<(ProfilUtilisateur? Profil, string? Erreur)> ModifierCoordonneesAsync(Guid idUtilisateur,
        CoordonneesProfil coordonnees, CancellationToken ct = default)
    {
        if (ReglesProfil.Probleme(coordonnees) is { } probleme) return (null, probleme);
        var compte = await comptes.FindByIdAsync(idUtilisateur.ToString());
        if (compte is null || !compte.EstActif) return (null, "Compte introuvable.");

        // Vide = on efface la coordonnée
        compte.Email = string.IsNullOrWhiteSpace(coordonnees.Email) ? null : coordonnees.Email.Trim();
        compte.NormalizedEmail = compte.Email is null ? null : comptes.NormalizeEmail(compte.Email);
        compte.PhoneNumber = string.IsNullOrWhiteSpace(coordonnees.Telephone) ? null : coordonnees.Telephone.Trim();
        var resultat = await comptes.UpdateAsync(compte);
        if (!resultat.Succeeded) return (null, TraductionIdentity.Traduire(resultat));
        return (await LireAsync(idUtilisateur, ct), null);
    }

    /// <summary>
    /// « Mes appareils » : les postes où ce compte a reçu des jetons. Comme un jeton est remplacé à chaque
    /// renouvellement, le plus récent dit quand le poste a servi pour la dernière fois.
    /// </summary>
    public async Task<List<MonPoste>> PostesAsync(Guid idUtilisateur, Guid idPosteCourant, CancellationToken ct = default)
    {
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var parPoste = await db.JetonsRenouvellement
            .Where(j => j.IdUtilisateur == idUtilisateur)
            .GroupBy(j => j.IdPoste)
            .Select(g => new
            {
                IdPoste = g.Key,
                Premiere = g.Min(j => j.CreeLe),
                Derniere = g.Max(j => j.CreeLe),
                Actif = g.Any(j => j.UtiliseLe == null && j.ExpireLe > maintenant),
            })
            .ToListAsync(ct);

        var ids = parPoste.Select(p => p.IdPoste).ToList();
        var noms = await db.Postes.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Nom, ct);

        return parPoste
            .Select(p => new MonPoste(p.IdPoste, noms.GetValueOrDefault(p.IdPoste, "Poste inconnu"), p.Premiere, p.Derniere,
                p.Actif, p.IdPoste == idPosteCourant))
            .OrderByDescending(p => p.EstCePoste)
            .ThenByDescending(p => p.DerniereUtilisation)
            .ToList();
    }

    /// <summary>
    /// « Retirer » un poste (perdu, volé, rendu) : ses jetons ne marchent plus, il devra redemander le mot de passe.
    /// On ne retire pas le poste où l'on est : pour lui, il y a « Se déconnecter ».
    /// </summary>
    /// <returns>null si c'est fait, sinon le message à afficher.</returns>
    public async Task<string?> RetirerPosteAsync(Guid idUtilisateur, Guid idPoste, Guid idPosteCourant, CancellationToken ct = default)
    {
        if (idPoste == idPosteCourant) return "Vous ne pouvez pas retirer le poste sur lequel vous travaillez : utilisez « Se déconnecter ».";
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        var jetons = await db.JetonsRenouvellement
            .Where(j => j.IdUtilisateur == idUtilisateur && j.IdPoste == idPoste && j.UtiliseLe == null)
            .ToListAsync(ct);
        foreach (var jeton in jetons) jeton.UtiliseLe = maintenant;
        await db.SaveChangesAsync(ct);
        return null;
    }
}
