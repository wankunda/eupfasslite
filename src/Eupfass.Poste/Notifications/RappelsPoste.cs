using Eupfass.Domaine.Administration;
using Eupfass.Domaine.Prestations.Factures;
using Eupfass.Domaine.Prestations.Missions;
using Eupfass.Poste.Donnees;
using Eupfass.Poste.Session;
using Microsoft.EntityFrameworkCore;

namespace Eupfass.Poste.Notifications;

/// <summary>
/// Les rappels des modules, repris de ServiceRappelsVerification de la Suite et recalculés après chaque
/// synchronisation. Chacun n'est publié qu'UNE FOIS (clé unique) :
/// <list type="bullet">
/// <item>facture affectée : au vérificateur choisi ;</item>
/// <item>facture passée à « Vérifiée » : à ceux qui valident (sauf son vérificateur) ;</item>
/// <item>facture validée : à son vérificateur ;</item>
/// <item>mission soumise : à ceux qui approuvent (sauf le demandeur) ; mission approuvée ou refusée : au demandeur.</item>
/// </list>
/// Seuls les changements des 14 derniers jours comptent : la première synchronisation d'un poste
/// ne déclenche pas une notification pour chaque facture de l'historique.
/// </summary>
public sealed class RappelsPoste(BaseLocale db, SessionPoste session, CentreNotifications notifications, TimeProvider horloge)
{
    public const int JoursRecents = 14;

    public async Task VerifierAsync(CancellationToken ct = default)
    {
        if (session.Utilisateur is not { } u) return;
        var moi = u.Id;
        var limite = horloge.GetUtcNow().UtcDateTime.AddDays(-JoursRecents);
        var valideur = session.APermission(CatalogueDroits.Validation.ValiderFacture);
        var approbateur = session.APermission(CatalogueDroits.Missions.ApprouverMission);

        var factures = await db.Factures.AsNoTracking()
            .Where(f => ((f.Etat == EtatFacture.Affectee || f.Etat == EtatFacture.Ouverte) && f.IdVerificateur == moi)
                        || (valideur && f.Etat == EtatFacture.Verifiee && f.DateVerification >= limite && f.IdVerificateur != moi)
                        || (f.Etat == EtatFacture.Validee && f.DateValidation >= limite && f.IdVerificateur == moi))
            .ToListAsync(ct);

        foreach (var f in factures)
        {
            var nom = $"{f.NumFacture} ({f.Periode})";
            var lien = $"prestations/factures/{f.Id}";
            switch (f.Etat)
            {
                case EtatFacture.Affectee or EtatFacture.Ouverte:
                    // Clé avec le vérificateur : une nouvelle affectation à la même personne après un retrait renotifie
                    await notifications.NotifierUneFoisAsync($"verif.affectee.{f.Id:N}.{moi:N}", NiveauNotification.Rappel,
                        "Facture affectée", $"La facture {nom} vous est confiée pour vérification.", "ACHAT", lien, ct);
                    break;
                case EtatFacture.Verifiee:
                    await notifications.NotifierUneFoisAsync($"verif.verifiee.{f.Id:N}", NiveauNotification.Rappel,
                        "Facture à valider", $"La facture {nom} a été vérifiée : elle attend la validation.", "ACHAT", lien, ct);
                    break;
                case EtatFacture.Validee:
                    await notifications.NotifierUneFoisAsync($"verif.validee.{f.Id:N}", NiveauNotification.Info,
                        "Facture validée", $"La facture {nom} que vous avez vérifiée a été validée.", "ACHAT", lien, ct);
                    break;
            }
        }

        var missions = await db.Missions.AsNoTracking()
            .Where(m => (approbateur && m.Statut == StatutMission.Soumise && m.IdDemandeur != moi)
                        || ((m.Statut == StatutMission.Approuvee || m.Statut == StatutMission.Refusee)
                            && m.IdDemandeur == moi && m.DateDecision >= limite && m.IdDecideur != moi))
            .ToListAsync(ct);

        foreach (var m in missions)
        {
            var lien = $"prestations/missions/{m.Id}";
            if (m.Statut == StatutMission.Soumise)
                await notifications.NotifierUneFoisAsync($"mission.soumise.{m.Id:N}", NiveauNotification.Rappel,
                    "Mission à approuver", $"La mission « {m.Objet} » attend votre décision.", "ACHAT", lien, ct);
            else
                await notifications.NotifierUneFoisAsync($"mission.decision.{m.Id:N}", NiveauNotification.Info,
                    m.Statut == StatutMission.Approuvee ? "Mission approuvée" : "Mission refusée",
                    $"Votre mission « {m.Objet} » a été {(m.Statut == StatutMission.Approuvee ? "approuvée" : "refusée")}.", "ACHAT", lien, ct);
        }
    }
}
