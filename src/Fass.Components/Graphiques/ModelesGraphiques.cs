using System.Globalization;

namespace Fass.Components.Graphiques
{
    /// <summary>
    /// Une série d'un graphique en barres : son nom (pour la légende), sa couleur et une valeur par catégorie.
    /// Couleur = numéro de la teinte (1, 2) des variables CSS --viz-serie-1, --viz-serie-2, définies en clair et en sombre.
    /// </summary>
    public sealed record SerieGraphique(string Nom, int Couleur, IReadOnlyList<decimal> Valeurs);

    /// <summary>Une courbe : une valeur par catégorie, ou null quand elle s'arrête (ex. le réel d'un mois à venir).</summary>
    public sealed record SerieCourbe(string Nom, int Couleur, IReadOnlyList<decimal?> Valeurs);

    /// <summary>Un morceau d'une barre découpée : libellé, nombre, et classe CSS de sa couleur.</summary>
    public sealed record SegmentGraphique(string Libelle, decimal Valeur, string ClasseCouleur);

    /// <summary>Une ligne d'un classement : libellé, valeur (longueur de la barre) et texte affiché au bout.</summary>
    public sealed record ElementClassement(string Libelle, decimal Valeur, string Texte, string? Lien = null);

    /// <summary>Petits calculs communs aux graphiques (échelle, nombres courts), sans affichage : faciles à tester.</summary>
    public static class CalculsGraphiques
    {
        private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

        /// <summary>
        /// Échelle « ronde » de l'axe vertical : un maximum un peu au-dessus de la plus grande valeur, coupé en
        /// <paramref name="graduations"/> à <paramref name="graduations"/> + 2 pas égaux de 1, 2, 2,5 ou 5 × 10ⁿ.
        /// On garde le maximum le plus serré (ex. max 47 → 0, 10, 20… 50 plutôt que 0, 20… 80).
        /// Le nombre de pas est Maximum / Pas.
        /// </summary>
        public static (decimal Maximum, decimal Pas) Echelle(decimal plusGrand, int graduations = 4)
        {
            if (plusGrand <= 0)
                return (graduations, 1);
            return Enumerable.Range(graduations, 3)
                .Select(n =>
                {
                    var brut = (double)plusGrand / n;
                    var puissance = Math.Pow(10, Math.Floor(Math.Log10(brut)));
                    var pas = new[] { 1, 2, 2.5, 5, 10 }.Select(m => m * puissance).First(p => p >= brut);
                    return (Maximum: (decimal)(pas * n), Pas: (decimal)pas);
                })
                .OrderBy(e => e.Maximum)
                .First();
        }

        /// <summary>Nombre court pour un axe ou une étiquette : 950, 12,5 k, 3,4 M, 1,2 Md.</summary>
        public static string Court(decimal valeur)
        {
            var absolu = Math.Abs(valeur);
            return absolu switch
            {
                >= 1_000_000_000m => (valeur / 1_000_000_000m).ToString("0.#", Fr) + " Md",
                >= 1_000_000m => (valeur / 1_000_000m).ToString("0.#", Fr) + " M",
                >= 1_000m => (valeur / 1_000m).ToString("0.#", Fr) + " k",
                _ => valeur.ToString("0.#", Fr)
            };
        }

        /// <summary>Nombre en entier avec séparateur des milliers (« 1 250 000 »), pour les info-bulles.</summary>
        public static string Complet(decimal valeur) => valeur.ToString("#,0.##", Fr);

        /// <summary>Écrit un nombre dans le SVG avec un point décimal, quelle que soit la langue du poste.</summary>
        public static string Svg(double valeur) => valeur.ToString("0.##", CultureInfo.InvariantCulture);
    }
}

namespace Fass.Components.Graphiques
{
    /// <summary>
    /// Un état possible d'une case de matrice (ex. « Payé », « En retard ») : son code (clé interne), son libellé
    /// (légende) et la classe CSS de sa couleur (ex. « mat-ok »). Les classes de base sont définies dans Style.css.
    /// </summary>
    public sealed record EtatMatrice(string Code, string Libelle, string ClasseCouleur);

    /// <summary>
    /// Une case de matrice : la colonne (ex. « sept. 26 »), son état, le texte court affiché dedans, l'info-bulle
    /// et si un clic doit être transmis à la page (case « cliquable »).
    /// </summary>
    public sealed record CaseMatrice(string Colonne, string EtatCode, string Texte = "", string? Infobulle = null, bool Cliquable = false);

    /// <summary>Une ligne de matrice (ex. une structure) : un identifiant, un libellé et une case par colonne, dans l'ordre des colonnes.</summary>
    public sealed record LigneMatrice(string Id, string Libelle, IReadOnlyList<CaseMatrice> Cases);
}
