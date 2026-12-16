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
/// Au lancement, <see cref="RestaurerAsync"/> reprend la session si « Se souvenir de moi » était coché
/// (même logique que ServiceSession.RestaurerAsync de la Suite).
/// </summary>
public sealed class AuthentificationServeur(
    BaseLocale db,
    ClientConnexion client,
    IdentitePoste poste,
    JetonsSession jetons,
    StockageParametresLocaux parametres,
    TimeProvider horloge) : IAuthentification
{
    /// <summary>Au-delà, il faut repasser par le serveur (pour qu'un compte désactivé ne serve pas indéfiniment).</summary>
    public static readonly TimeSpan DureeMaxHorsLigne = TimeSpan.FromDays(30);

    public async Task<ResultatConnexion> ConnecterAsync(string identifiant, string motDePasse, bool seSouvenir = false, CancellationToken ct = default)
    {
        var resultat = await VerifierAsync(identifiant, motDePasse, ct);
        if (resultat.Utilisateur is { } u)
        {
            // Comme la Suite : on retient le compte et le choix « Se souvenir de moi » (aucun secret dans ce fichier)
            var p = parametres.Lire();
            p.DernierUtilisateurId = u.Id;
            p.SeSouvenir = seSouvenir;
            parametres.Enregistrer(p);
        }
        return resultat;
    }

    public async Task<UtilisateurConnecte?> RestaurerAsync(CancellationToken ct = default)
    {
        var p = parametres.Lire();
        if (!p.SeSouvenir || p.DernierUtilisateurId is not Guid idUtilisateur)
            return null;

        var profil = await db.ProfilsLocaux.FindAsync([idUtilisateur], ct);
        if (profil?.JetonRenouvellement is null)
            return null;

        var reponse = await client.RenouvelerAsync(
            new DemandeRenouvellement(profil.JetonRenouvellement, await poste.ObtenirIdAsync(ct)), ct);

        if (reponse.Reponse is { } ok)
        {
            // En ligne : nouveau badge, et les permissions à jour (l'administrateur a pu les changer)
            profil.JetonRenouvellement = ok.JetonRenouvellement;
            profil.NomComplet = ok.NomComplet;
            profil.Permissions = string.Join('\n', ok.Permissions);
            profil.DoitChangerMotDePasse = ok.DoitChangerMotDePasse;
            profil.DerniereConnexionEnLigne = horloge.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct);
            jetons.Definir(ok.Jeton, ok.JetonExpireLe);
            return new UtilisateurConnecte(ok.IdUtilisateur, ok.NomComplet, ok.Permissions.ToHashSet(), ok.DoitChangerMotDePasse);
        }

        if (reponse.Refus is not null)
        {
            // Jeton expiré ou révoqué, compte désactivé, poste plus autorisé... : il faudra se reconnecter en ligne,
            // et l'ancien mot de passe ne doit plus ouvrir la session hors ligne (comme dans la Suite).
            profil.JetonRenouvellement = null;
            profil.EmpreinteMotDePasse = null;
            await db.SaveChangesAsync(ct);
            jetons.Oublier();
            p.SeSouvenir = false;
            parametres.Enregistrer(p);
            return null;
        }

        // Serveur injoignable : démarrage hors ligne avec les droits gardés, mêmes limites qu'à la connexion
        if (profil.EmpreinteMotDePasse is null || profil.DoitChangerMotDePasse
            || horloge.GetUtcNow().UtcDateTime - profil.DerniereConnexionEnLigne > DureeMaxHorsLigne)
            return null;

        jetons.Oublier(); // le badge sera demandé au retour du réseau (FournisseurBadge)
        return new UtilisateurConnecte(profil.IdUtilisateur, profil.NomComplet, profil.ListePermissions());
    }

    public async Task<(bool Envoyee, string Message)> DemanderMotDePasseOublieAsync(string identifiant, CancellationToken ct = default)
    {
        var message = await client.DemanderMotDePasseOublieAsync(
            new DemandeMotDePasseOublie(identifiant.Trim(), await poste.ObtenirIdAsync(ct), poste.Nom), ct);
        return message is null
            ? (false, "Serveur injoignable. La demande doit se faire avec le réseau.")
            : (message != MotDePasseOublie.MessageTropDeDemandes, message);
    }

    public void Deconnecter()
    {
        jetons.Oublier(); // le badge JWT ne doit pas servir au compte suivant
        var p = parametres.Lire();
        p.SeSouvenir = false;
        parametres.Enregistrer(p);
    }

    private async Task<ResultatConnexion> VerifierAsync(string identifiant, string motDePasse, CancellationToken ct)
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
