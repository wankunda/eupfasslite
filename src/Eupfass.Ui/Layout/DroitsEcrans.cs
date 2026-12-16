using Eupfass.Domaine.Commun;
using D = Eupfass.Domaine.Administration.CatalogueDroits;

namespace Eupfass.Ui.Layout;

/// <summary>
/// Les permissions de la Suite sont « une par action » (VERIF.ValiderDossier, MISS.AjouterMission...).
/// Un lien du menu ou une carte du tableau de bord s'affiche dès que l'utilisateur peut faire UNE des actions
/// de la rubrique : ces regroupements sont écrits une seule fois ici. Chaque bouton, lui, vérifie sa permission exacte,
/// et le serveur refait le contrôle.
/// </summary>
public static class DroitsEcrans
{
    private static bool L_un(Func<string, bool> a, params string[] permissions) => permissions.Any(a);

    // ---- Achat de prestations
    public static bool VerifieDesDossiers(Func<string, bool> a) => a(D.Verification.ConsulterMesFactures);
    public static bool AffecteDesFactures(Func<string, bool> a) => L_un(a, D.Verification.AffecterFacture, D.Verification.VoirFacturesNonAffectees);
    public static bool VoitLesFactures(Func<string, bool> a) => L_un(a, D.Verification.ConsulterMesFactures, D.Verification.AffecterFacture,
        D.Verification.VoirFacturesNonAffectees, D.Validation.ConsulterToutesFactures, D.Validation.ValiderFacture, D.Paiement.MarquerPaiementPaye);
    public static bool ValideOuPaie(Func<string, bool> a) => L_un(a, D.Validation.ConsulterToutesFactures, D.Validation.ValiderFacture, D.Paiement.MarquerPaiementPaye);
    public static bool GereDesMissions(Func<string, bool> a) => L_un(a, D.Missions.ConsulterMissions, D.Missions.AjouterMission,
        D.Missions.ModifierMission, D.Missions.SoumettreMission, D.Missions.CloturerMission);
    public static bool DecideDesMissions(Func<string, bool> a) => L_un(a, D.Missions.ApprouverMission, D.Missions.RefuserMission);
    public static bool TravailleSurLesEnquetes(Func<string, bool> a) => L_un(a, D.Enquete.GererQuestionnairesEnquete, D.Enquete.GenererFichesEnquete,
        D.Enquete.ConfierEchantillonsOps, D.Enquete.CloturerEnquete, D.Enquete.AnonymiserEnquete, D.Enquete.ConsulterResultatsEnquete,
        D.Enquete.SaisirReponses, D.Enquete.CorrigerIdentiteEnquete);
    public static bool TraiteDesPlaintes(Func<string, bool> a) => L_un(a, D.Registres.ConsulterPlaintes, D.Registres.SaisirPlainte, D.Registres.TraiterPlainte);
    public static bool SaisitDesIndicateurs(Func<string, bool> a) => L_un(a, D.Validation.SaisirPrestationsCS, D.Verification.SaisirPrestationsVerifiees);

    /// <summary>Les données communes de l'achat : bailleurs, projets, zones, structures, contrats, tarifs, indicateurs.</summary>
    public static bool GereLeReferentielAchat(Func<string, bool> a) =>
        new[] { "Bailleur", "Projet", "ZoneSante", "Structure", "Contrat", "Tarif", "Indicateur", "PalierPerformance" }
            .Any(t => ReglesSocle.PeutGerer(t, a));

    // ---- Présence
    public static bool GereLeReferentielPresence(Func<string, bool> a) =>
        new[] { "Agent", "Fonction", "Succursale" }.Any(t => ReglesSocle.PeutGerer(t, a));

    // ---- Administration
    public static bool GereLesComptes(Func<string, bool> a) => L_un(a, D.Admin.AjouterCompte, D.Admin.ModifierCompte, D.Admin.ReinitialiserMotDePasse);
    public static bool GereLesRoles(Func<string, bool> a) => L_un(a, D.Admin.ConsulterRoles, D.Admin.AjouterRole, D.Admin.ModifierRole, D.Admin.SupprimerRole);
    public static bool ImporteDesDonnees(Func<string, bool> a) => a(D.Admin.ImporterDonneesBase);
}
