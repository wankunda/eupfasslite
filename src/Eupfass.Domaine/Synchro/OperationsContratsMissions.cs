namespace Eupfass.Domaine.Synchro;

/// <summary>
/// Les opérations des rubriques Suivi de contrats et Missions. Le contenu de chacune est un record du Domaine :
/// <c>SaisieAvenant</c>, <c>SaisieMission</c> et <c>ChangementStatutMission</c>.
/// </summary>
public static class OperationsContratsMissions
{
    public const string EnregistrerAvenant = "EnregistrerAvenant";
    public const string EnregistrerMission = "EnregistrerMission";
    public const string ChangerStatutMission = "ChangerStatutMission";
}
