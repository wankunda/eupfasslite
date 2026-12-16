window.datepickerHelpers = {
    registerClickOutside: function (element, dotnetHelper) {
        window.eventListeners = window.eventListeners || {};

        const listener = (event) => {
            if (!element || !element.isConnected) { document.removeEventListener('click', listener); return; }
            if (!element.contains(event.target)) {
                dotnetHelper.invokeMethodAsync('CloseCalendar').catch(() => document.removeEventListener('click', listener));
            }
        };

        // Store listener to remove it later if needed (though usually Blazor handles cleanup with dispose, 
        // explicit cleanup is better for single-page apps).
        // For simplicity in this functional component:
        document.addEventListener('click', listener);

        return {
            dispose: () => document.removeEventListener('click', listener)
        };
    }
};

/* ===========================
   Fenêtres flottantes EUPFASS (calendrier de FassInputDate)
   Reprises de ui-interop.js (WaesesUI).
   =========================== */
window.fassOverlay = {
    // Ferme la fenêtre sur un clic en dehors ou sur la touche Échap.
    // Les écouteurs sont sur le document : si le composant .NET a été détruit sans que teardown puisse les retirer
    // (l'élément avait déjà disparu), ils se retirent eux-mêmes au premier appel (élément absent de la page, ou
    // référence .NET libérée) au lieu de répéter « no tracked object » à chaque clic ou touche.
    setup: function (racine, dotNetRef) {
        if (!racine) return;
        const retirer = function () {
            document.removeEventListener('mousedown', racine._fassClicExterieur);
            document.removeEventListener('keydown', racine._fassEchap);
        };
        const appeler = function () {
            if (!racine.isConnected) { retirer(); return; }
            dotNetRef.invokeMethodAsync('CloseOverlay').catch(retirer);
        };
        racine._fassClicExterieur = function (event) {
            if (!racine.contains(event.target)) appeler();
        };
        racine._fassEchap = function (event) {
            if (event.key === 'Escape') appeler();
        };
        document.addEventListener('mousedown', racine._fassClicExterieur);
        document.addEventListener('keydown', racine._fassEchap);
    },

    teardown: function (racine) {
        if (!racine) return;
        window.fassOverlay.hide(racine);
        if (racine._fassClicExterieur) document.removeEventListener('mousedown', racine._fassClicExterieur);
        if (racine._fassEchap) document.removeEventListener('keydown', racine._fassEchap);
        delete racine._fassClicExterieur;
        delete racine._fassEchap;
    },

    // Affiche la fenêtre (couche « popover » au-dessus de tout) sous le champ, ou au-dessus s'il manque de place
    // memeLargeur = vrai : la fenêtre est au moins aussi large que le champ (liste déroulante)
    show: function (racine, declencheur, fenetre, memeLargeur) {
        if (!racine || !declencheur || !fenetre) return;
        if (memeLargeur) fenetre.style.minWidth = declencheur.getBoundingClientRect().width + 'px';
        if (fenetre.showPopover && !fenetre.matches(':popover-open')) fenetre.showPopover();

        racine._fassPlacer = function () {
            if (!fenetre.isConnected) return;
            const champ = declencheur.getBoundingClientRect();
            const taille = fenetre.getBoundingClientRect();
            const marge = 8, ecart = 4;
            const gauche = Math.max(marge, Math.min(champ.left, window.innerWidth - taille.width - marge));
            const haut = champ.bottom + ecart + taille.height <= window.innerHeight - marge
                ? champ.bottom + ecart
                : Math.max(marge, champ.top - taille.height - ecart);
            fenetre.style.left = gauche + 'px';
            fenetre.style.top = haut + 'px';
        };

        if (!racine._fassSuivre) {
            racine._fassSuivre = function () { if (racine._fassPlacer) racine._fassPlacer(); };
            window.addEventListener('scroll', racine._fassSuivre, true);
            window.addEventListener('resize', racine._fassSuivre);
        }
        racine._fassPlacer();
        requestAnimationFrame(racine._fassPlacer);
    },

    hide: function (racine) {
        if (!racine || !racine._fassSuivre) return;
        window.removeEventListener('scroll', racine._fassSuivre, true);
        window.removeEventListener('resize', racine._fassSuivre);
        delete racine._fassSuivre;
        delete racine._fassPlacer;
    },

    focusElement: function (element) {
        if (element && typeof element.focus === 'function') element.focus();
    },

    focusInside: function (conteneur, selecteur) {
        if (!conteneur) return;
        const element = conteneur.querySelector(selecteur);
        if (element && typeof element.focus === 'function') element.focus();
    },

    // Les flèches, Début, Fin, Page préc./suiv. déplacent le jour choisi : on empêche la page de défiler
    setupCalendar: function (racine) {
        if (!racine || racine._fassTouches) return;
        const touches = ['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Home', 'End', 'PageUp', 'PageDown'];
        racine._fassTouches = function (event) {
            if (touches.indexOf(event.key) >= 0 && event.target.closest && event.target.closest('.fass-cal-grid')) {
                event.preventDefault();
            }
        };
        racine.addEventListener('keydown', racine._fassTouches);
    },

    teardownCalendar: function (racine) {
        if (!racine || !racine._fassTouches) return;
        racine.removeEventListener('keydown', racine._fassTouches);
        delete racine._fassTouches;
    }
};

/* ===========================
   Aperçu PDF : le PDF (en base64) devient une adresse « blob: » affichable dans un <iframe>
   =========================== */
window.fassPdf = {
    creer: function (base64) {
        var binaire = atob(base64);
        var octets = new Uint8Array(binaire.length);
        for (var i = 0; i < binaire.length; i++) octets[i] = binaire.charCodeAt(i);
        return URL.createObjectURL(new Blob([octets], { type: 'application/pdf' }));
    },
    liberer: function (url) { if (url) URL.revokeObjectURL(url); }
};

/* ===========================
   FassInputSelect : clavier, recherche et choix mis en avant
   =========================== */
// Tout se passe dans le navigateur (pas d'aller-retour serveur à chaque touche) ;
// Blazor n'est appelé que pour ouvrir la liste et enregistrer le choix.
window.fassSelect = (function () {
    function options(racine) {
        return Array.prototype.slice.call(racine.querySelectorAll('.fass-select-option'));
    }

    function choisissables(racine) {
        return options(racine).filter(function (o) { return !o.hidden && o.getAttribute('aria-disabled') !== 'true'; });
    }

    function elementFocus(racine) {
        return racine.querySelector('.fass-select-search-input') || racine.querySelector('.fass-select-trigger');
    }

    function activer(racine, option, defiler) {
        options(racine).forEach(function (o) { o.classList.toggle('fass-select-option-active', o === option); });
        const focus = elementFocus(racine);
        if (focus) {
            if (option) focus.setAttribute('aria-activedescendant', option.id);
            else focus.removeAttribute('aria-activedescendant');
        }
        if (option && defiler) option.scrollIntoView({ block: 'nearest' });
    }

    function actif(racine) {
        return racine.querySelector('.fass-select-option-active');
    }

    function deplacer(racine, pas) {
        const liste = choisissables(racine);
        if (liste.length === 0) return;
        let i = liste.indexOf(actif(racine));
        i = i < 0 ? (pas > 0 ? 0 : liste.length - 1) : Math.max(0, Math.min(liste.length - 1, i + pas));
        activer(racine, liste[i], true);
    }

    // Compare sans accents ni majuscules : « equateur » trouve « Équateur »
    function normaliser(texte) {
        return (texte || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().trim();
    }

    function filtrer(racine, recherche) {
        const cherche = normaliser(recherche);
        let visibles = 0;
        options(racine).forEach(function (o) {
            const garde = cherche === '' || normaliser(o.textContent).indexOf(cherche) >= 0;
            o.hidden = !garde;
            if (garde) visibles++;
        });
        // Un titre de groupe reste visible seulement s'il a au moins un choix visible
        racine.querySelectorAll('.fass-select-group').forEach(function (g) {
            let suivant = g.nextElementSibling, garde = false;
            while (suivant && !suivant.classList.contains('fass-select-group')) {
                if (suivant.classList.contains('fass-select-option') && !suivant.hidden) { garde = true; break; }
                suivant = suivant.nextElementSibling;
            }
            g.hidden = !garde;
        });
        const vide = racine.querySelector('.fass-select-no-result');
        if (vide) vide.hidden = visibles > 0 || options(racine).length === 0;

        const courant = actif(racine);
        if (!courant || courant.hidden) activer(racine, choisissables(racine)[0] || null, true);
    }

    // Lettre tapée sans zone de recherche : va au choix suivant qui commence par ces lettres
    function rechercheRapide(racine, touche) {
        const maintenant = Date.now();
        racine._fassFrappe = (maintenant - (racine._fassFrappeHeure || 0) > 700 ? '' : racine._fassFrappe || '') + touche;
        racine._fassFrappeHeure = maintenant;
        const cherche = normaliser(racine._fassFrappe);
        const liste = choisissables(racine);
        const depart = liste.indexOf(actif(racine));
        for (let n = 1; n <= liste.length; n++) {
            const o = liste[(depart + n + (cherche.length > 1 ? -1 : 0) + liste.length) % liste.length];
            if (normaliser(o.textContent).indexOf(cherche) === 0) { activer(racine, o, true); return; }
        }
    }

    return {
        setup: function (racine, dotNetRef) {
            if (!racine || racine._fassSelect) return;
            const sel = racine._fassSelect = {};

            sel.clavier = function (e) {
                const ouvert = racine.classList.contains('fass-select-open');
                const surRecherche = e.target.classList && e.target.classList.contains('fass-select-search-input');

                if (!ouvert) {
                    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
                        e.preventDefault();
                        dotNetRef.invokeMethodAsync('OpenList').catch(function () { });
                    }
                    return;
                }

                switch (e.key) {
                    case 'ArrowDown': e.preventDefault(); deplacer(racine, 1); break;
                    case 'ArrowUp': e.preventDefault(); deplacer(racine, -1); break;
                    case 'PageDown': e.preventDefault(); deplacer(racine, 8); break;
                    case 'PageUp': e.preventDefault(); deplacer(racine, -8); break;
                    case 'Home':
                    case 'End':
                        if (surRecherche) return;
                        e.preventDefault();
                        deplacer(racine, e.key === 'Home' ? -100000 : 100000);
                        break;
                    case 'Enter':
                    case ' ':
                        if (e.key === ' ' && surRecherche) return;
                        e.preventDefault();
                        const choix = actif(racine);
                        if (choix) dotNetRef.invokeMethodAsync('SelectKey', choix.getAttribute('data-cle') || '').catch(function () { });
                        break;
                    case 'Escape':
                        // Ferme et rend le focus au champ (le gestionnaire général de fassOverlay ne le fait pas)
                        e.stopPropagation();
                        dotNetRef.invokeMethodAsync('CloseList').catch(function () { });
                        break;
                    case 'Tab':
                        dotNetRef.invokeMethodAsync('CloseOverlay').catch(function () { });
                        break;
                    default:
                        if (!surRecherche && e.key.length === 1 && !e.ctrlKey && !e.metaKey && !e.altKey) {
                            rechercheRapide(racine, e.key);
                        }
                }
            };

            sel.saisie = function (e) {
                if (e.target.classList && e.target.classList.contains('fass-select-search-input')) filtrer(racine, e.target.value);
            };

            sel.survol = function (e) {
                const o = e.target.closest ? e.target.closest('.fass-select-option') : null;
                if (o && o.getAttribute('aria-disabled') !== 'true' && !o.classList.contains('fass-select-option-active')) activer(racine, o, false);
            };

            racine.addEventListener('keydown', sel.clavier);
            racine.addEventListener('input', sel.saisie);
            racine.addEventListener('mousemove', sel.survol);
        },

        teardown: function (racine) {
            if (!racine || !racine._fassSelect) return;
            racine.removeEventListener('keydown', racine._fassSelect.clavier);
            racine.removeEventListener('input', racine._fassSelect.saisie);
            racine.removeEventListener('mousemove', racine._fassSelect.survol);
            delete racine._fassSelect;
        },

        // Appelé à l'ouverture : met en avant le choix actuel (ou le premier) et place le focus
        open: function (racine) {
            if (!racine) return;
            const choisi = racine.querySelector('.fass-select-option-selected');
            activer(racine, choisi && choisi.getAttribute('aria-disabled') !== 'true' ? choisi : choisissables(racine)[0] || null, true);
            const recherche = racine.querySelector('.fass-select-search-input');
            if (recherche) recherche.focus();
        }
    };
})();

/* ===========================
   Info-bulles EUPFASS (composant FassTooltip)
   Un seul gestionnaire pour toute la page (délégation d'événements) : il marche aussi pour les éléments
   ajoutés plus tard par Blazor et pour les pages du site rendues côté serveur.
   - survol ou focus d'un élément dans <span class="fass-tooltip"> : la bulle est placée en position fixe
     du côté demandé (data-position), ou de l'autre côté s'il manque de place dans la fenêtre ;
   - touche Échap : cache la bulle affichée (règle d'accessibilité : une info-bulle doit pouvoir être fermée) ;
   - défilement ou redimensionnement : la bulle affichée est replacée.
   L'affichage lui-même (survol, délai, focus clavier) est fait en CSS dans Style.css.
   =========================== */
window.fassTooltip = (function () {
    const MARGE = 8;   // distance minimale avec le bord de la fenêtre
    const ECART = 8;   // distance entre l'élément et la bulle (place de la flèche)
    const OPPOSES = { haut: 'bas', bas: 'haut', gauche: 'droite', droite: 'gauche' };
    let actif = null;  // enveloppe .fass-tooltip dont la bulle est affichée

    function bulleDe(enveloppe) {
        return enveloppe ? enveloppe.querySelector(':scope > .fass-tooltip-bulle') : null;
    }

    // L'élément visible qui déclenche la bulle (l'enveloppe en display: contents n'a pas de taille)
    function declencheurDe(enveloppe) {
        for (const enfant of enveloppe.children) {
            if (!enfant.classList.contains('fass-tooltip-bulle')) return enfant;
        }
        return null;
    }

    // Position (top/left) de la bulle pour un côté donné
    function calculer(cote, r, l, h) {
        switch (cote) {
            case 'bas': return { top: r.bottom + ECART, left: r.left + r.width / 2 - l / 2 };
            case 'gauche': return { top: r.top + r.height / 2 - h / 2, left: r.left - ECART - l };
            case 'droite': return { top: r.top + r.height / 2 - h / 2, left: r.right + ECART };
            default: return { top: r.top - ECART - h, left: r.left + r.width / 2 - l / 2 };
        }
    }

    function tientDansLaFenetre(p, l, h) {
        return p.top >= MARGE && p.left >= MARGE
            && p.top + h <= window.innerHeight - MARGE && p.left + l <= window.innerWidth - MARGE;
    }

    function placer(enveloppe) {
        const bulle = bulleDe(enveloppe);
        const declencheur = declencheurDe(enveloppe);
        if (!bulle || !declencheur) return;

        const r = declencheur.getBoundingClientRect();
        const l = bulle.offsetWidth, h = bulle.offsetHeight;
        const prefere = enveloppe.dataset.position || 'haut';

        // Côté demandé, sinon le côté opposé, sinon le côté demandé quand même (puis recadré)
        let cote = prefere;
        let p = calculer(cote, r, l, h);
        if (!tientDansLaFenetre(p, l, h)) {
            const autre = calculer(OPPOSES[prefere], r, l, h);
            if (tientDansLaFenetre(autre, l, h)) { cote = OPPOSES[prefere]; p = autre; }
        }

        // Recadrage pour rester entièrement visible
        p.left = Math.min(Math.max(p.left, MARGE), Math.max(MARGE, window.innerWidth - MARGE - l));
        p.top = Math.min(Math.max(p.top, MARGE), Math.max(MARGE, window.innerHeight - MARGE - h));

        bulle.dataset.cote = cote;
        bulle.style.left = p.left + 'px';
        bulle.style.top = p.top + 'px';

        // Si un parent a une transformation CSS (fenêtre animée…), « fixed » ne part plus du coin de la fenêtre :
        // on mesure l'écart réel et on le corrige
        const reel = bulle.getBoundingClientRect();
        const dx = reel.left - p.left, dy = reel.top - p.top;
        if (Math.abs(dx) > 0.5 || Math.abs(dy) > 0.5) {
            bulle.style.left = (p.left - dx) + 'px';
            bulle.style.top = (p.top - dy) + 'px';
        }

        // La flèche pointe toujours vers le milieu de l'élément, même après recadrage
        if (cote === 'haut' || cote === 'bas') {
            bulle.style.setProperty('--fleche', Math.min(Math.max(r.left + r.width / 2 - p.left, 10), l - 10) + 'px');
        } else {
            bulle.style.setProperty('--fleche', Math.min(Math.max(r.top + r.height / 2 - p.top, 10), h - 10) + 'px');
        }
    }

    function activer(enveloppe) {
        if (actif && actif !== enveloppe) actif.classList.remove('fass-tooltip-ferme');
        actif = enveloppe;
        enveloppe.classList.remove('fass-tooltip-ferme');
        placer(enveloppe);
    }

    function enveloppeDe(cible) {
        return cible && cible.closest ? cible.closest('.fass-tooltip') : null;
    }

    // Survol : on place la bulle en entrant ; en sortant, on oublie un éventuel « Échap »
    document.addEventListener('mouseover', function (e) {
        const enveloppe = enveloppeDe(e.target);
        if (enveloppe && enveloppe !== actif) activer(enveloppe);
    });
    document.addEventListener('mouseout', function (e) {
        const enveloppe = enveloppeDe(e.target);
        if (enveloppe && !enveloppe.contains(e.relatedTarget)) enveloppe.classList.remove('fass-tooltip-ferme');
        if (enveloppe && enveloppe === actif && !enveloppe.contains(e.relatedTarget)) actif = null;
    });

    // Focus clavier (touche Tab)
    document.addEventListener('focusin', function (e) {
        const enveloppe = enveloppeDe(e.target);
        if (enveloppe) activer(enveloppe);
    });
    document.addEventListener('focusout', function (e) {
        const enveloppe = enveloppeDe(e.target);
        if (enveloppe) enveloppe.classList.remove('fass-tooltip-ferme');
    });

    // Échap : cache la bulle affichée sans déplacer le focus
    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Escape') return;
        const enveloppe = enveloppeDe(document.activeElement) || actif;
        if (enveloppe) enveloppe.classList.add('fass-tooltip-ferme');
    });

    // Défilement (de la page ou d'un tableau) et redimensionnement : replace la bulle affichée
    function replacer() {
        if (actif && actif.isConnected) placer(actif);
    }
    window.addEventListener('scroll', replacer, true);
    window.addEventListener('resize', replacer);

    return { placer: placer };
})();

/* ===========================
   Site public rendu « statique » (Fass.Site)
   ===========================
   Le site n'ouvre plus de connexion permanente avec le serveur : ses pages sont du HTML simple. Ce qui bougeait avant
   grâce à Blazor est fait ici, avec des attributs data-… posés dans le HTML (NavMenu.razor) :
   - data-menu-toggle : bouton « hamburger » ; le menu ouvert est signalé par <html data-menu-open> (règles dans Style.css) ;
   - data-menu-close : fond sombre derrière le menu (un clic le ferme) ; un clic sur un lien du menu le ferme aussi ;
   - data-theme-toggle : bouton de thème, Automatique → Clair → Sombre → Automatique (Theme.js mémorise le choix) ;
   - après un changement de page « amélioré » (Blazor), le focus va sur le titre h1 : le lecteur d'écran l'annonce.
   Sans effet dans l'application de bureau (ces attributs n'y existent pas).
   =========================== */
window.fassSite = (function () {
    const racine = document.documentElement;

    function menuOuvert() {
        return racine.hasAttribute('data-menu-open');
    }

    function definirMenu(ouvert) {
        if (ouvert) racine.setAttribute('data-menu-open', ''); else racine.removeAttribute('data-menu-open');
        const bouton = document.querySelector('[data-menu-toggle]');
        if (bouton) bouton.setAttribute('aria-expanded', ouvert ? 'true' : 'false');
    }

    document.addEventListener('click', function (e) {
        const cible = e.target;
        if (!cible || !cible.closest) return;
        if (cible.closest('[data-menu-toggle]')) {
            definirMenu(!menuOuvert());
        } else if (menuOuvert() && (cible.closest('[data-menu-close]') || cible.closest('.nav-links a'))) {
            definirMenu(false);
        }
        if (cible.closest('[data-theme-toggle]') && window.fassTheme) {
            const suivant = { auto: 'light', light: 'dark', dark: 'auto' };
            window.fassTheme.setMode(suivant[window.fassTheme.getMode()] || 'auto');
        }
    });

    // Échap ferme le menu ouvert
    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape' && menuOuvert()) definirMenu(false);
    });

    // Changement de page sans rechargement complet : menu fermé, focus sur le titre de la nouvelle page
    function apresNavigation() {
        definirMenu(false);
        const titre = document.querySelector('main h1');
        if (titre) {
            titre.setAttribute('tabindex', '-1');
            titre.focus({ preventScroll: true });
        }
    }
    if (window.Blazor && typeof window.Blazor.addEventListener === 'function')
        window.Blazor.addEventListener('enhancednavigationend', apresNavigation);

    // Barre d'onglets (.site-tabs) : l'onglet actif est ramené dans la zone visible quand la barre défile
    function montrerOngletActif() {
        document.querySelectorAll('.site-tabs:not(.parametres-onglets) .site-tab.active').forEach(function (onglet) {
            const barre = onglet.parentElement;
            if (barre.scrollWidth <= barre.clientWidth) return;
            // déjà entièrement visible : on ne touche pas au défilement de l'utilisateur
            if (onglet.offsetLeft >= barre.scrollLeft && onglet.offsetLeft + onglet.offsetWidth <= barre.scrollLeft + barre.clientWidth) return;
            barre.scrollLeft = onglet.offsetLeft - (barre.clientWidth - onglet.offsetWidth) / 2;
        });
    }
    montrerOngletActif();
    if (window.Blazor && typeof window.Blazor.addEventListener === 'function')
        window.Blazor.addEventListener('enhancednavigationend', montrerOngletActif);
    new MutationObserver(montrerOngletActif).observe(document.body, { subtree: true, attributes: true, attributeFilter: ['class'] });

    return { definirMenu: definirMenu };
})();
