/* ===========================
   Thème clair / sombre EUPFASS
   ===========================
   Ce fichier est chargé dans le <head>, AVANT l'affichage de la page,
   pour que le bon thème soit appliqué tout de suite (pas de « flash » blanc).

   - Le choix de l'utilisateur est mémorisé dans localStorage ("fass-theme") :
       "auto"  -> suit le thème de Windows / du navigateur (prefers-color-scheme)
       "light" -> toujours clair
       "dark"  -> toujours sombre
   - Le thème réellement affiché est posé sur <html data-theme="light|dark">.
     Le fichier Style.css redéfinit ses variables de couleur pour [data-theme="dark"].
   - Le composant Blazor FassThemeToggle appelle window.fassTheme.getMode / setMode.

   Style (Ardoise, Clinique, Institution, Lavande) : APPLICATION DE BUREAU SEULEMENT.
   - Le style est posé sur <html data-style="ardoise|clinique|lavande"> ; Institution (le style de base)
     n'a pas d'attribut. Les couleurs de chaque style sont dans StylesApplication.css.
   - Il n'est appliqué que si la page porte <html data-app="fass-app"> (index.html de Fass.App) :
     le site public reste toujours en Institution.
   - Dernier style choisi mémorisé dans localStorage ("fass-style") pour l'afficher dès le démarrage ;
     le choix qui fait foi est celui du compte (Paramètres › Mes préférences), appliqué par setStyle.
*/
(function () {
    const CLE = 'fass-theme';
    const CLE_STYLE = 'fass-style';
    const STYLES = ['ardoise', 'clinique', 'institution', 'lavande'];
    const STYLE_DE_BASE = 'institution';
    const estApplication = document.documentElement.getAttribute('data-app') === 'fass-app';
    const requeteSombre = window.matchMedia('(prefers-color-scheme: dark)');

    // Lecture protégée : localStorage peut être indisponible (navigation privée, WebView)
    function lireMode() {
        try {
            const mode = localStorage.getItem(CLE);
            return mode === 'light' || mode === 'dark' ? mode : 'auto';
        } catch {
            return 'auto';
        }
    }

    function ecrireMode(mode) {
        try {
            if (mode === 'auto') localStorage.removeItem(CLE);
            else localStorage.setItem(CLE, mode);
        } catch { /* rien : le choix ne sera simplement pas mémorisé */ }
    }

    function lireStyle() {
        if (!estApplication) return STYLE_DE_BASE;
        try {
            const style = localStorage.getItem(CLE_STYLE);
            return STYLES.includes(style) ? style : STYLE_DE_BASE;
        } catch {
            return STYLE_DE_BASE;
        }
    }

    // Pose (ou retire) data-style sur <html> : StylesApplication.css fait le reste
    function appliquerStyle(style) {
        if (!estApplication || !STYLES.includes(style) || style === STYLE_DE_BASE)
            document.documentElement.removeAttribute('data-style');
        else
            document.documentElement.setAttribute('data-style', style);
        return estApplication && STYLES.includes(style) ? style : STYLE_DE_BASE;
    }

    // Calcule le thème à afficher et le pose sur <html>
    function appliquer() {
        const mode = lireMode();
        const theme = mode === 'auto' ? (requeteSombre.matches ? 'dark' : 'light') : mode;
        document.documentElement.setAttribute('data-theme', theme);
        document.documentElement.setAttribute('data-theme-mode', mode);
        return theme;
    }

    // Si l'utilisateur change le thème de Windows pendant que l'application est ouverte
    requeteSombre.addEventListener('change', () => {
        if (lireMode() === 'auto') appliquer();
    });

    window.fassTheme = {
        getMode: lireMode,
        getTheme: () => document.documentElement.getAttribute('data-theme') || 'light',
        setMode: function (mode) {
            ecrireMode(mode);
            return appliquer();
        },
        getStyle: lireStyle,
        // Applique un style ; memoriser = false pour un simple aperçu (Paramètres, avant d'enregistrer)
        setStyle: function (style, memoriser) {
            const applique = appliquerStyle(style);
            if (estApplication && memoriser !== false) {
                try {
                    if (applique === STYLE_DE_BASE) localStorage.removeItem(CLE_STYLE);
                    else localStorage.setItem(CLE_STYLE, applique);
                } catch { /* rien : le style du compte sera réappliqué à la connexion */ }
            }
            return applique;
        }
    };

    appliquer();
    appliquerStyle(lireStyle());

    // La navigation améliorée de Blazor (filtre, page suivante…) remplace les attributs de <html> par ceux
    // de la page reçue du serveur, qui n'a pas data-theme : le mode sombre disparaissait.
    // On surveille <html> et on remet aussitôt le thème (sans « flash »).
    new MutationObserver(function () {
        const html = document.documentElement;
        if (!html.hasAttribute('data-theme') || !html.hasAttribute('data-theme-mode')) appliquer();
    }).observe(document.documentElement, { attributes: true, attributeFilter: ['data-theme', 'data-theme-mode'] });
})();
