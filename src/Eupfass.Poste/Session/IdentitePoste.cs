using Eupfass.Poste.Donnees;

namespace Eupfass.Poste.Session;

/// <summary>
/// L'identité de CE poste : un Guid tiré au hasard la première fois, puis gardé dans la base locale.
/// Le serveur s'en sert pour savoir si le poste est autorisé.
/// </summary>
public sealed class IdentitePoste(BaseLocale db)
{
    private const string Cle = "IdPoste";

    public string Nom => Environment.MachineName;

    public async Task<Guid> ObtenirIdAsync(CancellationToken ct = default)
    {
        var parametre = await db.ParametresPoste.FindAsync([Cle], ct);
        if (parametre is not null)
            return Guid.Parse(parametre.Valeur);

        var id = Guid.NewGuid();
        db.ParametresPoste.Add(new ParametrePoste { Cle = Cle, Valeur = id.ToString() });
        await db.SaveChangesAsync(ct);
        return id;
    }
}
