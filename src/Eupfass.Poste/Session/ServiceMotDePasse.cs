using Eupfass.Domaine.Connexion;
using Eupfass.Poste.Donnees;

namespace Eupfass.Poste.Session;

/// <summary>
/// « Changer mon mot de passe » : obligatoire après un mot de passe provisoire, possible à tout moment.
/// Demande le réseau (le serveur doit vérifier l'ancien mot de passe), puis met à jour le profil local
/// pour que la connexion hors ligne marche avec le NOUVEAU mot de passe.
/// </summary>
public sealed class ServiceMotDePasse(
    BaseLocale db,
    ClientConnexion client,
    FournisseurBadge badge,
    JetonsSession jetons,
    SessionPoste session,
    TimeProvider horloge)
{
    /// <returns>null si c'est fait, sinon le message à afficher.</returns>
    /// <param name="deconnecterAutres">« Déconnecter mes autres postes » de l'écran Mon profil (toujours vrai ailleurs).</param>
    public async Task<string?> ChangerAsync(string ancien, string nouveau, string confirmation, bool deconnecterAutres = true,
        CancellationToken ct = default)
    {
        if (nouveau != confirmation) return "La confirmation ne correspond pas au nouveau mot de passe.";
        if (session.Utilisateur is not { } utilisateur) return "Vous n'êtes pas connecté.";

        string? jeton;
        try { jeton = await badge.ObtenirAsync(ct); }
        catch (SessionExpireeException e) { return e.Message; }
        if (jeton is null) return "Le changement de mot de passe demande une connexion au serveur.";

        var reponse = await client.ChangerMotDePasseAsync(new DemandeChangementMotDePasse(ancien, nouveau, deconnecterAutres), jeton, ct);
        if (reponse.HorsLigne) return "Le changement de mot de passe demande une connexion au serveur.";
        if (reponse.Reponse is not { } ok) return reponse.Refus;

        // Le profil local suit : nouvelle empreinte, nouveaux jetons, plus de mot de passe provisoire
        var profil = await db.ProfilsLocaux.FindAsync([utilisateur.Id], ct);
        if (profil is not null)
        {
            profil.Sel = EmpreinteMotDePasse.NouveauSel();
            profil.EmpreinteMotDePasse = EmpreinteMotDePasse.Calculer(nouveau, profil.Sel);
            profil.JetonRenouvellement = ok.JetonRenouvellement;
            profil.Permissions = string.Join('\n', ok.Permissions);
            profil.DoitChangerMotDePasse = false;
            profil.DerniereConnexionEnLigne = horloge.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct);
        }

        jetons.Definir(ok.Jeton, ok.JetonExpireLe);
        session.Ouvrir(new UtilisateurConnecte(ok.IdUtilisateur, ok.NomComplet, ok.Permissions.ToHashSet()));
        return null;
    }
}
