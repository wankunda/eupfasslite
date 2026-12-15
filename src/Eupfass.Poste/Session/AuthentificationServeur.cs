using Eupfass.Domaine.Connexion;
using Eupfass.Poste.Donnees;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Session;

/// <summary>
/// La vraie connexion du poste (lot 1). Elle essaie d'abord le serveur ; s'il est injoignable,
/// elle vérifie le mot de passe avec le profil gardé lors de la dernière connexion en ligne.
/// <code>
///   en ligne   : serveur OK   → on met à jour le profil local → connecté (avec badge)
///                serveur NON  → message du serveur (mauvais mot de passe, poste non autorisé...)
///   hors ligne : profil local + bon mot de passe + pas trop ancien → connecté (sans badge)
/// </code>
/// </summary>
public sealed class AuthentificationServeur(
    BaseLocale db,
    ClientConnexion client,
    IdentitePoste poste,
    JetonsSession jetons,
    TimeProvider horloge) : IAuthentification
{
    /// <summary>Au-delà, il faut repasser par le serveur (pour qu'un compte désactivé ne serve pas indéfiniment).</summary>
    public static readonly TimeSpan DureeMaxHorsLigne = TimeSpan.FromDays(30);

    public async Task<ResultatConnexion> ConnecterAsync(string identifiant, string motDePasse, CancellationToken ct = default)
    {
        var cle = identifiant.Trim().ToLowerInvariant();
        var idPoste = await poste.ObtenirIdAsync(ct);
        var reponse = await client.ConnecterAsync(new DemandeConnexion(identifiant.Trim(), motDePasse, idPoste, poste.Nom), ct);

        if (reponse.Reponse is { } ok)
        {
            await EnregistrerProfilAsync(cle, motDePasse, ok, ct);
            jetons.Definir(ok.Jeton, ok.JetonExpireLe);
            return ResultatConnexion.Reussie(new UtilisateurConnecte(ok.IdUtilisateur, ok.NomComplet, ok.Permissions.ToHashSet(),
                ok.DoitChangerMotDePasse));
        }

        if (reponse.Refus is { } refus)
        {
            // Le serveur a dit non : l'empreinte gardée ne doit plus permettre d'entrer hors ligne
            // (le mot de passe a peut-être changé, ou le compte a été désactivé).
            var ancien = await db.ProfilsLocaux.SingleOrDefaultAsync(p => p.Identifiant == cle, ct);
            if (ancien is not null)
            {
                ancien.EmpreinteMotDePasse = null;
                await db.SaveChangesAsync(ct);
            }
            return ResultatConnexion.Echouee(refus);
        }

        return await ConnecterHorsLigneAsync(cle, motDePasse, ct);
    }

    private async Task<ResultatConnexion> ConnecterHorsLigneAsync(string cle, string motDePasse, CancellationToken ct)
    {
        var profil = await db.ProfilsLocaux.SingleOrDefaultAsync(p => p.Identifiant == cle, ct);
        if (profil?.EmpreinteMotDePasse is null)
            return ResultatConnexion.Echouee(
                "Serveur injoignable. La première connexion sur ce poste doit se faire avec le réseau.");

        if (!EmpreinteMotDePasse.Verifier(motDePasse, profil.Sel, profil.EmpreinteMotDePasse))
            return ResultatConnexion.Echouee("Identifiant ou mot de passe incorrect.");

        if (profil.DoitChangerMotDePasse)
            return ResultatConnexion.Echouee(
                "Votre mot de passe est provisoire : connectez-vous avec le réseau pour en choisir un nouveau.");

        if (horloge.GetUtcNow().UtcDateTime - profil.DerniereConnexionEnLigne > DureeMaxHorsLigne)
            return ResultatConnexion.Echouee(
                $"Pas de connexion en ligne depuis plus de {DureeMaxHorsLigne.Days} jours. Connectez-vous avec le réseau.");

        jetons.Oublier(); // pas de badge : il sera demandé à la prochaine synchronisation
        return ResultatConnexion.Reussie(new UtilisateurConnecte(profil.IdUtilisateur, profil.NomComplet, profil.ListePermissions()));
    }

    private async Task EnregistrerProfilAsync(string cle, string motDePasse, ReponseConnexion ok, CancellationToken ct)
    {
        var profil = await db.ProfilsLocaux.FindAsync([ok.IdUtilisateur], ct);
        if (profil is null)
        {
            profil = new ProfilLocal { IdUtilisateur = ok.IdUtilisateur };
            db.ProfilsLocaux.Add(profil);
        }

        profil.Identifiant = cle;
        profil.NomComplet = ok.NomComplet;
        profil.Permissions = string.Join('\n', ok.Permissions);
        profil.Sel = EmpreinteMotDePasse.NouveauSel();
        profil.EmpreinteMotDePasse = EmpreinteMotDePasse.Calculer(motDePasse, profil.Sel);
        profil.JetonRenouvellement = ok.JetonRenouvellement;
        profil.DerniereConnexionEnLigne = horloge.GetUtcNow().UtcDateTime;
        profil.DoitChangerMotDePasse = ok.DoitChangerMotDePasse;
        await db.SaveChangesAsync(ct);
    }
}
