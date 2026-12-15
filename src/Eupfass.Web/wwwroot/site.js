// Le site est en rendu statique (pas de connexion permanente avec le serveur) : les deux petits comportements
// ci-dessous sont donc écrits en JavaScript simple, sans Blazor.

// 1. Menu « hamburger » sur petit écran : l'attribut data-menu-open sur <html> l'affiche (voir app.css)
document.addEventListener('click', e => {
    if (e.target.closest('[data-menu-toggle]')) document.documentElement.toggleAttribute('data-menu-open');
});

// 2. Formulaire de plainte : montre seulement la zone qui correspond à « Vous êtes » (sans script, tout reste visible)
function zonesPlainte() {
    const type = document.getElementById('type');
    if (!type) return;
    document.querySelectorAll('[data-pour]').forEach(z => {
        z.style.display = z.dataset.pour.split(' ').includes(type.value) ? '' : 'none';
    });
}
document.addEventListener('change', e => { if (e.target.id === 'type') zonesPlainte(); });
document.addEventListener('DOMContentLoaded', zonesPlainte);
// Après une navigation « améliorée » de Blazor (la page change sans rechargement complet)
if (window.Blazor) Blazor.addEventListener('enhancedload', () => { zonesPlainte(); document.documentElement.removeAttribute('data-menu-open'); });
