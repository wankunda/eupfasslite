using Eupfass.Domaine.Connexion;
using Eupfass.Poste.Donnees;

namespace Eupfass.Poste.Session;

/// <summary>Levée quand le poste n'a plus de badge valide et ne peut pas en obtenir un nouveau.</summary>
public sealed class SessionExpireeException(string message) : Exception(message);

/// <summary>
/// Donne un badge valide à ClientSynchro. Si celui en mémoire est périmé (ou absent après une connexion
/// hors ligne), il en demande un nouveau au serveur avec le jeton de renouvellement du profil local.
/// </summary>
public sealed class FournisseurBadge(
    BaseLocale db,
    ClientConnexion client,
    IdentitePoste poste,
    JetonsSession jetons,
    SessionPoste session,
    TimeProvider horloge)
{
    /// <returns>Le badge, ou null si le serveur est injoignable (on réessaiera plus tard).</returns>
    /// <exception cref="SessionExpireeException">Le serveur refuse : il faut se reconnecter en ligne.</exception>
    public async Task<string?> ObtenirAsync(CancellationToken ct = default)
    {
        if (jetons.EstValide(horloge.GetUtcNow().UtcDateTime))
            return jetons.Badge;

        var profil = session.Utilisateur is { } u ? await db.ProfilsLocaux.FindAsync([u.Id], ct) : null;
        if (profil?.JetonRenouvellement is null)
            throw new SessionExpireeException("Reconnectez-vous avec le réseau pour synchroniser.");

        var reponse = await client.RenouvelerAsync(
            new DemandeRenouvellement(profil.JetonRenouvellement, await poste.ObtenirIdAsync(ct)), ct);

        if (reponse.HorsLigne)
            return null;

        if (reponse.Reponse is not { } ok)
        {
            profil.JetonRenouvellement = null; // il ne marchera plus
            await db.SaveChangesAsync(ct);
            jetons.Oublier();
            throw new SessionExpireeException(reponse.Refus ?? "Reconnectez-vous avec le réseau pour synchroniser.");
        }

        // Le serveur a pu changer les permissions depuis : on garde les nouvelles pour le hors ligne
        profil.JetonRenouvellement = ok.JetonRenouvellement;
        profil.Permissions = string.Join('\n', ok.Permissions);
        profil.DerniereConnexionEnLigne = horloge.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        jetons.Definir(ok.Jeton, ok.JetonExpireLe);
        return ok.Jeton;
    }
}
