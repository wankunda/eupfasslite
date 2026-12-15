namespace Eupfass.Domaine.Administration;

// Les messages de l'API d'administration (comptes, rôles, postes).
// Ces actions se font EN LIGNE uniquement : elles touchent à la sécurité, le serveur doit répondre tout de suite.

public sealed record CompteResume(
    Guid Id,
    string Identifiant,
    string NomComplet,
    bool EstActif,
    bool EstBloque,
    List<string> Roles);

public sealed record DemandeCreationCompte(string Identifiant, string NomComplet, string MotDePasseProvisoire, List<string> Roles);

public sealed record DemandeModificationCompte(string NomComplet, bool EstActif, List<string> Roles);

public sealed record DemandeMotDePasse(string NouveauMotDePasse);

public sealed record RoleResume(Guid Id, string Nom, string? Description, List<string> Permissions, int NombreComptes);

public sealed record DemandeRole(string Nom, string? Description, List<string> Permissions);

public sealed record PosteResume(Guid Id, string Nom, bool EstAutorise, DateTime DeclareLe, DateTime? DerniereConnexion);

public sealed record DemandeAutorisationPoste(bool EstAutorise);
