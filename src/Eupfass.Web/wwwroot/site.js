// Le site est en rendu statique (pas de connexion permanente avec le serveur) : le petit comportement
// ci-dessous est donc écrit en JavaScript simple, sans Blazor. Le menu « hamburger » et le bouton de thème
// sont gérés par Script.js de Fass.Components, comme sur le site de la Suite.

// Formulaire de plainte : montre seulement la zone qui correspond à « Vous êtes » (sans script, tout reste visible)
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
if (window.Blazor) Blazor.addEventListener('enhancedload', zonesPlainte);
