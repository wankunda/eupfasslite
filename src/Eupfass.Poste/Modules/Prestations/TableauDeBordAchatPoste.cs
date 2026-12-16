using Eupfass.Domaine.Prestations.Contrats;
using Eupfass.Domaine.Prestations.Enquetes;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Missions;
using Eupfass.Domaine.Prestations.Plaintes;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Modules.Prestations;

/// <summary>
/// Les chiffres du tableau de bord « Achat de prestations » (repris de la Suite : accueils Vérification, Validation,
/// Missions, Suivi de contrats, Registres). Tout est compté sur le poste, donc hors ligne aussi.
/// </summary>
public sealed record TableauDeBordAchat(
    // Vérification
    int MesFactures, int MesDossiersAVerifier, int FacturesAAffecter, int FacturesEnVerification, int DossiersAjournes,
    // Validation et paiement
    int FacturesAValider, int FacturesAPayer, int FacturesPayeesCeMois,
    // Missions de vérification
    int MissionsAApprouver, int MissionsEnCours, int MissionsAVenir, int ComptesRendusEnRetard,
    // Suivi de contrats
    int ContratsEnCours, int ContratsFinProche, int ContratsAuSeuil, int ContratsDepasses, int MensualitesImpayees, int MensualitesAEvaluer,
    // Enquêtes et plaintes
    int EchantillonsEnCours, int FichesASaisir, int PlaintesOuvertes, int PlaintesHorsDelai);

public sealed class TableauDeBordAchatPoste(BaseLocale db, SessionPoste session, TimeProvider horloge,
    ServiceContratsPoste contrats, ServicePlaintesPoste plaintes)
{
    public DateOnly Aujourdhui => DateOnly.FromDateTime(horloge.GetLocalNow().DateTime);

    public async Task<TableauDeBordAchat> CalculerAsync(CancellationToken ct = default)
    {
        var aujourdhui = Aujourdhui;
        var moi = session.Utilisateur?.Id;

        // Factures : on ne charge que l'état et les dossiers non décidés (pas les montants)
        var factures = await db.Factures.AsNoTracking().Where(f => !f.EstSupprime)
            .Select(f => new
            {
                f.Etat, f.IdVerificateur, f.DatePaiement,
                Declares = f.Dossiers.Count(d => !d.EstSupprime && d.Etat == EtatDossier.Declare),
                Ajournes = f.Dossiers.Count(d => !d.EstSupprime && d.Etat == EtatDossier.Ajourne),
            })
            .ToListAsync(ct);
        bool EnVerification(EtatFacture e) => e is EtatFacture.Affectee or EtatFacture.Ouverte;
        var mes = factures.Where(f => f.IdVerificateur == moi && EnVerification(f.Etat)).ToList();

        var missions = await db.Missions.AsNoTracking().Where(m => !m.EstSupprime)
            .Select(m => new { m.Statut, m.DateDebut, m.DateFin }).ToListAsync(ct);
        var approuvees = missions.Where(m => m.Statut == StatutMission.Approuvee).ToList();

        var suivis = await contrats.SuivisAsync(ct);
        var actifs = suivis.Where(s => s.Contrat.DateDebut <= aujourdhui && s.Contrat.DateFin >= aujourdhui).ToList();
        var alertes = suivis.Select(s => ReglesContrats.Alertes(s, aujourdhui)).ToList();
        var mensualites = suivis.Where(s => s.Mensualites is not null).SelectMany(s => s.Mensualites!).Where(l => l.EstEchue).ToList();

        var fiches = await db.FichesEnquete.AsNoTracking().Where(f => !f.EstSupprime)
            .Join(db.Echantillons.Where(e => !e.EstSupprime && e.Statut == StatutEchantillon.EnCours), f => f.IdEchantillon, e => e.Id, (f, e) => f.Statut)
            .ToListAsync(ct);

        var ouvertes = (await plaintes.ListerAsync(ct)).Where(p => p.Statut is not (StatutPlainte.Cloturee or StatutPlainte.Annulee)).ToList();

        return new TableauDeBordAchat(
            mes.Count, mes.Sum(f => f.Declares),
            factures.Count(f => f.Etat == EtatFacture.Normal),
            factures.Count(f => EnVerification(f.Etat)),
            factures.Where(f => EnVerification(f.Etat) || f.Etat == EtatFacture.Verifiee).Sum(f => f.Ajournes),
            factures.Count(f => f.Etat == EtatFacture.Verifiee),
            factures.Count(f => f.Etat == EtatFacture.Validee),
            factures.Count(f => f.Etat == EtatFacture.Payee && f.DatePaiement is { } d && d.Year == aujourdhui.Year && d.Month == aujourdhui.Month),
            missions.Count(m => m.Statut == StatutMission.Soumise),
            approuvees.Count(m => m.DateDebut <= aujourdhui && m.DateFin >= aujourdhui),
            approuvees.Count(m => m.DateDebut > aujourdhui),
            approuvees.Count(m => m.DateFin < aujourdhui), // finie mais pas clôturée : le compte rendu manque
            actifs.Count,
            alertes.Count(a => a.Contains(AlerteContrat.FinProche)),
            alertes.Count(a => a.Contains(AlerteContrat.Seuil80)),
            alertes.Count(a => a.Contains(AlerteContrat.Depasse)),
            mensualites.Count(l => l.Etat is EtatMensualite.Impayee or EtatMensualite.Partielle),
            mensualites.Count(l => l.Etat == EtatMensualite.AEvaluer),
            await db.Echantillons.CountAsync(e => !e.EstSupprime && e.Statut == StatutEchantillon.EnCours, ct),
            fiches.Count(s => s != StatutFiche.Repondue),
            ouvertes.Count,
            ouvertes.Count(p => ReglesPlaintes.HorsDelai(p, aujourdhui)));
    }
}
