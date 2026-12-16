using Eupfass.Domaine.Connexion;
using Eupfass.Serveur.Donnees;
using Eupfass.Serveur.Modules.Prestations;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Serveur.Connexion;

public enum StatutDemandeReinitialisation { EnAttente = 0, Traitee = 1, Refusee = 2 }

/// <summary>Une demande « Mot de passe oublié » (table du serveur seulement).</summary>
public class DemandeReinitialisation
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid IdUtilisateur { get; set; }
    public Guid? IdPoste { get; set; }
    public string? NomPoste { get; set; }
    public DateTime DateDemande { get; set; }
    public StatutDemandeReinitialisation Statut { get; set; }
    public DateTime? TraiteeLe { get; set; }
    public Guid? TraiteePar { get; set; }
}

/// <summary>
/// « Mot de passe oublié ? », comme dans la Suite : la demande est enregistrée pour les administrateurs des comptes.
/// La réponse est toujours la même (on ne dit pas si le compte existe) et le nombre de demandes est limité.
/// </summary>
public sealed class ServiceMotDePasseOublie(EupfassDbContext db, LimiteurDepots limiteur, TimeProvider horloge)
{
    /// <returns>Le message à afficher (toujours le même), ou celui du limiteur si trop de demandes.</returns>
    public async Task<(bool Acceptee, string Message)> DemanderAsync(DemandeMotDePasseOublie demande, string? adresseIp,
        CancellationToken ct = default)
    {
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        if (!limiteur.Autoriser("mdp-ip:" + adresseIp, maintenant, MotDePasseOublie.DemandesMaximumParHeure)
            || !limiteur.Autoriser("mdp-poste:" + demande.IdPoste, maintenant, MotDePasseOublie.DemandesMaximumParHeure))
            return (false, MotDePasseOublie.MessageTropDeDemandes);

        var cle = (demande.Identifiant ?? "").Trim().ToUpperInvariant();
        var compte = cle.Length == 0 ? null : await db.Users.FirstOrDefaultAsync(
            u => (u.NormalizedUserName == cle || u.NormalizedEmail == cle) && u.EstActif, ct);

        // Une seule demande en attente par compte : les suivantes ne font rien (même réponse)
        if (compte is not null && !await db.DemandesReinitialisation.AnyAsync(
                d => d.IdUtilisateur == compte.Id && d.Statut == StatutDemandeReinitialisation.EnAttente, ct))
        {
            db.DemandesReinitialisation.Add(new DemandeReinitialisation
            {
                IdUtilisateur = compte.Id,
                IdPoste = demande.IdPoste == Guid.Empty ? null : demande.IdPoste,
                NomPoste = demande.NomPoste?.Trim() is { Length: > 0 } n ? n[..Math.Min(n.Length, 100)] : null,
                DateDemande = maintenant
            });
            await db.SaveChangesAsync(ct);
        }
        return (true, MotDePasseOublie.MessageDemandeEnvoyee);
    }

    public async Task<List<DemandeReinitialisationResume>> EnAttenteAsync(CancellationToken ct = default) =>
        await (from d in db.DemandesReinitialisation
               join u in db.Users on d.IdUtilisateur equals u.Id
               where d.Statut == StatutDemandeReinitialisation.EnAttente
               orderby d.DateDemande
               select new DemandeReinitialisationResume(d.Id, u.Id, u.UserName ?? "", u.NomComplet, d.NomPoste, d.DateDemande))
            .ToListAsync(ct);

    /// <summary>Un administrateur refuse (demande suspecte, personne inconnue...).</summary>
    public async Task<string?> RefuserAsync(Guid id, Guid idAdministrateur, CancellationToken ct = default)
    {
        var demande = await db.DemandesReinitialisation.FindAsync([id], ct);
        if (demande is null || demande.Statut != StatutDemandeReinitialisation.EnAttente)
            return "Cette demande n'est plus en attente.";
        demande.Statut = StatutDemandeReinitialisation.Refusee;
        demande.TraiteeLe = horloge.GetUtcNow().UtcDateTime;
        demande.TraiteePar = idAdministrateur;
        await db.SaveChangesAsync(ct);
        return null;
    }

    /// <summary>Appelé quand un administrateur donne un mot de passe provisoire au compte : ses demandes sont traitées.</summary>
    public async Task MarquerTraiteesAsync(Guid idUtilisateur, Guid idAdministrateur, CancellationToken ct = default)
    {
        var maintenant = horloge.GetUtcNow().UtcDateTime;
        // Une ou deux lignes au plus : on les charge et on les modifie (marche avec toutes les bases, tests compris)
        var demandes = await db.DemandesReinitialisation
            .Where(d => d.IdUtilisateur == idUtilisateur && d.Statut == StatutDemandeReinitialisation.EnAttente)
            .ToListAsync(ct);
        foreach (var d in demandes)
        {
            d.Statut = StatutDemandeReinitialisation.Traitee;
            d.TraiteeLe = maintenant;
            d.TraiteePar = idAdministrateur;
        }
        await db.SaveChangesAsync(ct);
    }
}
