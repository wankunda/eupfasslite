using Eupfass.Domaine.Connexion;
using Eupfass.Serveur.Donnees;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Eupfass.Serveur.Connexion;

/// <summary>Pourquoi une connexion est refusée : l'API en déduit le code HTTP à renvoyer.</summary>
public enum MotifRefus { Identifiants, PosteNonAutorise, JetonInvalide }

/// <summary>La réponse, ou le refus avec son message. Jamais les deux.</summary>
public sealed record ResultatConnexionServeur(ReponseConnexion? Reponse, MotifRefus? Motif, string? Message)
{
    public static ResultatConnexionServeur Reussie(ReponseConnexion r) => new(r, null, null);
    public static ResultatConnexionServeur Refusee(MotifRefus motif, string message) => new(null, motif, message);
}

/// <summary>
/// La logique de connexion du serveur : vérifier le mot de passe, le poste, puis donner les jetons.
/// UserManager (fourni par Identity) fait le travail délicat : comparer le mot de passe à son hash,
/// compter les erreurs et bloquer le compte quelques minutes après trop d'essais.
/// </summary>
public sealed class ServiceConnexion(
    EupfassDbContext db,
    UserManager<Utilisateur> comptes,
    ServiceJetons jetons,
    IOptions<OptionsJetons> options,
    TimeProvider horloge)
{
    // Même message que l'identifiant existe ou non : on ne dit pas à un curieux quels comptes existent.
    private const string MessageIdentifiants = "Identifiant ou mot de passe incorrect.";

    public async Task<ResultatConnexionServeur> ConnecterAsync(DemandeConnexion demande, CancellationToken ct = default)
    {
        var utilisateur = await comptes.FindByNameAsync(demande.Identifiant);
        if (utilisateur is null || !utilisateur.EstActif)
            return ResultatConnexionServeur.Refusee(MotifRefus.Identifiants, MessageIdentifiants);

        if (await comptes.IsLockedOutAsync(utilisateur))
            return ResultatConnexionServeur.Refusee(MotifRefus.Identifiants,
                "Trop d'essais : ce compte est bloqué quelques minutes. Réessayez plus tard.");

        if (!await comptes.CheckPasswordAsync(utilisateur, demande.MotDePasse))
        {
            await comptes.AccessFailedAsync(utilisateur); // compte l'erreur (et bloque après 5)
            return ResultatConnexionServeur.Refusee(MotifRefus.Identifiants, MessageIdentifiants);
        }
        await comptes.ResetAccessFailedCountAsync(utilisateur);

        var refusPoste = await VerifierPosteAsync(demande.IdPoste, demande.NomPoste, ct);
        if (refusPoste is not null)
            return ResultatConnexionServeur.Refusee(MotifRefus.PosteNonAutorise, refusPoste);

        return ResultatConnexionServeur.Reussie(await DonnerJetonsAsync(utilisateur, demande.IdPoste, ct));
    }

    /// <summary>
    /// Le poste demande un nouveau badge avec son jeton de renouvellement (sans mot de passe).
    /// Le vieux jeton est « consommé » : il ne marchera plus jamais.
    /// </summary>
    public async Task<ResultatConnexionServeur> RenouvelerAsync(DemandeRenouvellement demande, CancellationToken ct = default)
    {
        const string message = "Votre session a expiré. Reconnectez-vous.";
        var empreinte = ServiceJetons.Empreinte(demande.JetonRenouvellement);
        var maintenant = horloge.GetUtcNow().UtcDateTime;

        var jeton = await db.JetonsRenouvellement.SingleOrDefaultAsync(j => j.Empreinte == empreinte, ct);
        if (jeton is null || jeton.IdPoste != demande.IdPoste || jeton.ExpireLe <= maintenant)
            return ResultatConnexionServeur.Refusee(MotifRefus.JetonInvalide, message);

        if (jeton.UtiliseLe is not null)
        {
            // Un jeton déjà utilisé qui revient : il a peut-être été copié. Par prudence, on annule
            // tous les jetons de cet utilisateur sur ce poste ; il devra retaper son mot de passe.
            await db.JetonsRenouvellement
                .Where(j => j.IdUtilisateur == jeton.IdUtilisateur && j.IdPoste == jeton.IdPoste && j.UtiliseLe == null)
                .ForEachAsync(j => j.UtiliseLe = maintenant, ct);
            await db.SaveChangesAsync(ct);
            return ResultatConnexionServeur.Refusee(MotifRefus.JetonInvalide, message);
        }

        var utilisateur = await comptes.FindByIdAsync(jeton.IdUtilisateur.ToString());
        if (utilisateur is null || !utilisateur.EstActif)
            return ResultatConnexionServeur.Refusee(MotifRefus.JetonInvalide, message);

        var poste = await db.Postes.FindAsync([demande.IdPoste], ct);
        if (poste is null || !poste.EstAutorise)
            return ResultatConnexionServeur.Refusee(MotifRefus.PosteNonAutorise, "Ce poste n'est plus autorisé.");

        jeton.UtiliseLe = maintenant;
        poste.DerniereConnexion = maintenant;
        return ResultatConnexionServeur.Reussie(await DonnerJetonsAsync(utilisateur, demande.IdPoste, ct));
    }

    /// <summary>
    /// L'utilisateur connecté choisit un nouveau mot de passe. Les anciens jetons de renouvellement sont
    /// annulés (un autre poste resté connecté devra se reconnecter) et de nouveaux jetons sont donnés à ce poste.
    /// </summary>
    public async Task<ResultatConnexionServeur> ChangerMotDePasseAsync(Guid idUtilisateur, Guid idPoste,
        DemandeChangementMotDePasse demande, CancellationToken ct = default)
    {
        var utilisateur = await comptes.FindByIdAsync(idUtilisateur.ToString());
        if (utilisateur is null || !utilisateur.EstActif)
            return ResultatConnexionServeur.Refusee(MotifRefus.Identifiants, MessageIdentifiants);
        if (demande.Ancien == demande.Nouveau)
            return ResultatConnexionServeur.Refusee(MotifRefus.Identifiants, "Le nouveau mot de passe doit être différent de l'ancien.");

        var resultat = await comptes.ChangePasswordAsync(utilisateur, demande.Ancien, demande.Nouveau);
        if (!resultat.Succeeded)
            return ResultatConnexionServeur.Refusee(MotifRefus.Identifiants, resultat.Errors.Any(e => e.Code == "PasswordMismatch")
                ? "Mot de passe actuel incorrect."
                : TraductionIdentity.Traduire(resultat));

        utilisateur.DoitChangerMotDePasse = false;
        await comptes.UpdateAsync(utilisateur);

        var maintenant = horloge.GetUtcNow().UtcDateTime;
        // Les jetons de CE poste sont toujours remplacés ; ceux des autres postes seulement si l'utilisateur le demande
        await db.JetonsRenouvellement
            .Where(j => j.IdUtilisateur == idUtilisateur && j.UtiliseLe == null && (demande.DeconnecterAutresPostes || j.IdPoste == idPoste))
            .ForEachAsync(j => j.UtiliseLe = maintenant, ct);
        return ResultatConnexionServeur.Reussie(await DonnerJetonsAsync(utilisateur, idPoste, ct));
    }

    /// <summary>Les permissions d'un utilisateur = toutes celles de ses rôles, sans doublon.</summary>
    public async Task<List<string>> LirePermissionsAsync(Guid idUtilisateur, CancellationToken ct = default) =>
        await (from lien in db.UserRoles
               join permission in db.RoleClaims on lien.RoleId equals permission.RoleId
               where lien.UserId == idUtilisateur && permission.ClaimType == ConstantesConnexion.TypePermission
               select permission.ClaimValue!)
            .Distinct()
            .OrderBy(p => p)
            .ToListAsync(ct);

    /// <returns>null si le poste peut travailler, sinon le message à afficher.</returns>
    private async Task<string?> VerifierPosteAsync(Guid idPoste, string nomPoste, CancellationToken ct)
    {
        var poste = await db.Postes.FindAsync([idPoste], ct);
        if (poste is null)
        {
            // Premier passage de ce poste : on l'enregistre pour que l'administrateur le voie
            poste = new PosteTravail { Id = idPoste, Nom = nomPoste, EstAutorise = options.Value.AutoriserNouveauxPostes };
            db.Postes.Add(poste);
        }
        poste.Nom = nomPoste;

        if (poste.EstAutorise)
            poste.DerniereConnexion = horloge.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);

        return poste.EstAutorise
            ? null
            : $"Ce poste (« {nomPoste} ») n'est pas encore autorisé. Demandez à un administrateur de l'autoriser.";
    }

    private async Task<ReponseConnexion> DonnerJetonsAsync(Utilisateur utilisateur, Guid idPoste, CancellationToken ct)
    {
        var permissions = await LirePermissionsAsync(utilisateur.Id, ct);
        var (badge, expireLe) = jetons.CreerBadge(utilisateur, idPoste, permissions);

        var renouvellement = ServiceJetons.NouveauJetonRenouvellement();
        db.JetonsRenouvellement.Add(new JetonRenouvellement
        {
            IdUtilisateur = utilisateur.Id,
            IdPoste = idPoste,
            Empreinte = ServiceJetons.Empreinte(renouvellement),
            ExpireLe = horloge.GetUtcNow().UtcDateTime + options.Value.DureeRenouvellement,
        });
        await db.SaveChangesAsync(ct);

        return new ReponseConnexion(badge, expireLe, renouvellement, utilisateur.Id, utilisateur.NomComplet, permissions,
            utilisateur.DoitChangerMotDePasse);
    }
}
