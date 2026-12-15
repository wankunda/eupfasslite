# EUPFASS Lite

Version allégée d'EUPFASS Suite : le **site web public** et **6 modules** (Vérification, Validation,
Présence, Missions de vérification, Suivi de contrats, Enquête), plus les plaintes du site,
avec le **mode hors ligne** (application MAUI + synchronisation).

Décisions du 15/12/2026 : Validation saisit aussi les paiements (une facture passe de Validée à Payée) ;
Missions ne garde que les missions de vérification (vérificateur, zone de santé, dates) ;
le site garde Plaintes et Résultats d'enquête, et retire Offres et Transparence.

- 19 projets dans la Suite, **7** ici.
- Le guide expliqué pas à pas : [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Démarrer

| Je veux... | Commande  |
| --- | --- |
| Lancer les tests | `dotnet test tests/Eupfass.Tests` |
| Lancer le site + l'API | `dotnet run --project src/Eupfass.Web` |
| Lancer l'application de bureau (Windows) | ouvrir `EupfassLite.slnx` dans Visual Studio, projet de démarrage `Eupfass.App` |

L'application MAUI ne se compile que sous Windows, avec `dotnet workload install maui-windows`.
Sous Linux ou macOS, compilez les autres projets un par un (comme le fait `.github/workflows/ci.yml`).

## État

Squelette : la structure, la synchronisation de bout en bout et UNE action complète
(« décider un dossier » dans Vérification, du bouton jusqu'au serveur) avec ses tests.
Le reste des modules se construit en suivant ce même modèle (voir le guide, étape 8).
