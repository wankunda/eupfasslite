using Microsoft.AspNetCore.Components.Forms;

namespace Fass.Components
{
    /// <summary>
    /// Aide à la manipulation des images côté client.
    /// </summary>
    public static class ImageHelper
    {
        /// <summary>
        /// Compresse et redimensionne une image IBrowserFile.
        /// </summary>
        /// <param name="file">Le fichier original</param>
        /// <param name="maxWidth">Largeur maximale</param>
        /// <param name="maxHeight">Hauteur maximale</param>
        /// <param name="contentType">Type MIME de sortie</param>
        /// <returns>Le fichier image compressé</returns>
        public static async Task<IBrowserFile> CompressImageAsync(IBrowserFile file, int maxWidth, int maxHeight, string contentType)
        {
            if (!file.ContentType.StartsWith("image/"))
            {
                throw new System.ArgumentException("Le fichier fourni n'est pas une image.", nameof(file));
            }

            // RequestImageFileAsync effectue le redimensionnement et la conversion de format dans le navigateur
            // et retourne directement un nouvel IBrowserFile.
            return await file.RequestImageFileAsync(contentType, maxWidth, maxHeight);
        }
    }
}
