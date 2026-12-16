using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Plaintes;
using Eupfass.Domaine.Synchro;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Modules.Prestations;

/// <summary>
/// Le registre des plaintes sur le poste (hors ligne). Les plaintes du site arrivent par la synchronisation ;
/// un agent peut aussi en saisir (téléphone, courrier...). Le numéro est donné par le serveur à la synchronisation.
/// </summary>
public sealed class ServicePlaintesPoste(BaseLocale db, SessionPoste session, TimeProvider horloge)
{
    public DateOnly Aujourdhui => DateOnly.FromDateTime(horloge.GetLocalNow().DateTime);

    public bool VoitSensibles => session.APermission(CatalogueDroits.Registres.ConsulterPlaintesSensibles);

    /// <summary>Les plaintes, les plus récentes d'abord. Les plaintes EAS/HS n'apparaissent qu'aux comptes habilités.</summary>
    public async Task<List<Plainte>> ListerAsync(CancellationToken ct = default)
    {
        var liste = await db.Plaintes.AsNoTracking().Where(p => !p.EstSupprime).ToListAsync(ct);
        return [.. liste.Where(p => VoitSensibles || !ReglesPlaintes.EstSensible(p.Categorie))
            .OrderByDescending(p => p.DateReception).ThenByDescending(p => p.Numero)];
    }

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> EnregistrerAsync(SaisiePlainte s, CancellationToken ct = default)
    {
        if (!session.APermission(CatalogueDroits.Registres.SaisirPlainte)) return "Vous n'avez pas la permission de saisir les plaintes.";
        var existante = await db.Plaintes.FirstOrDefaultAsync(p => p.Id == s.IdPlainte, ct);
        if (ReglesPlaintes.EstSensible(existante?.Categorie ?? s.Categorie) && !VoitSensibles)
            return "Les plaintes EAS/HS sont réservées aux comptes habilités.";

        var refus = ReglesPlaintes.RaisonRefusSaisie(s, existante, Aujourdhui);
        if (refus is not null) return refus;

        if (ReglesPlaintes.Appliquer(s, existante, session.Utilisateur?.Id ?? Guid.Empty) is { } nouvelle) db.Plaintes.Add(nouvelle);
        return await Outils.EnfilerAsync(db, OperationsPlaintes.EnregistrerPlainte, s.IdPlainte, s, ct);
    }

    /// <returns>null si c'est fait, sinon la raison du refus.</returns>
    public async Task<string?> ChangerStatutAsync(ChangementStatutPlainte c, CancellationToken ct = default)
    {
        if (!session.APermission(CatalogueDroits.Registres.TraiterPlainte)) return "Vous n'avez pas la permission de traiter les plaintes.";
        var plainte = await db.Plaintes.FirstOrDefaultAsync(p => p.Id == c.IdPlainte, ct);
        if (plainte is not null && ReglesPlaintes.EstSensible(plainte.Categorie) && !VoitSensibles)
            return "Les plaintes EAS/HS sont réservées aux comptes habilités.";

        var refus = ReglesPlaintes.RaisonRefusChangement(plainte, c, Aujourdhui);
        if (refus is not null) return refus;

        ReglesPlaintes.Appliquer(plainte!, c, Aujourdhui);
        return await Outils.EnfilerAsync(db, OperationsPlaintes.ChangerStatutPlainte, plainte!.Id, c, ct);
    }
}
