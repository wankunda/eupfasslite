namespace Eupfass.Domaine.Synchro;

/// <summary>
/// Les opérations du module Présence (pointages). Contenus : <c>SaisiePointage</c>, <c>CorrectionDepart</c>,
/// <c>AjoutDepartOublie</c> et <c>SuppressionIncomplet</c> (Domaine/Presence/Pointage.cs).
/// </summary>
public static class OperationsPresence
{
    public const string Pointer = "Pointer";
    public const string CorrigerDepart = "CorrigerDepart";
    public const string AjouterDepartOublie = "AjouterDepartOublie";
    public const string SupprimerPointageIncomplet = "SupprimerPointageIncomplet";

    // Partie 2 : absences, sorties, visites (contenus dans Domaine/Presence/Registre.cs)
    public const string EnregistrerAbsence = "EnregistrerAbsence";
    public const string ModifierAbsence = "ModifierAbsence";
    public const string AnnulerAbsence = "AnnulerAbsence";
    public const string DeciderAbsence = "DeciderAbsence";
    public const string EnregistrerSortie = "EnregistrerSortie";
    public const string NoterRetourSortie = "NoterRetourSortie";
    public const string CorrigerSortie = "CorrigerSortie";
    public const string EnregistrerVisite = "EnregistrerVisite";
    public const string NoterDepartVisiteur = "NoterDepartVisiteur";

    // Partie 3 : planning de garde et arbitrage (contenus dans Domaine/Presence/GardeEtArbitrage.cs)
    public const string PlanifierGardes = "PlanifierGardes";
    public const string RetirerGarde = "RetirerGarde";
    public const string ArbitrerJournee = "ArbitrerJournee";
}
