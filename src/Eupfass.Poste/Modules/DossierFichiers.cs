namespace Eupfass.Poste.Modules;

/// <summary>
/// Où le poste range les fichiers qu'il fabrique (modèles Excel, exports, PDF) :
/// « Documents\EUPFASS Lite » de l'utilisateur Windows. L'écran affiche ensuite le chemin.
/// </summary>
public class DossierFichiers
{
    public virtual string Dossier { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "EUPFASS Lite");

    /// <returns>Le chemin complet du fichier écrit.</returns>
    public async Task<string> EnregistrerAsync(string nom, byte[] contenu, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Dossier);
        var chemin = Path.Combine(Dossier, nom);
        await File.WriteAllBytesAsync(chemin, contenu, ct);
        return chemin;
    }
}
