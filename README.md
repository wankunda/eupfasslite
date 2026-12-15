# EUPFASS Lite

Version allégée d'EUPFASS Suite : le **site web public** et **3 modules**, avec le **mode hors ligne**
(application MAUI + synchronisation).

| Module | Code | Contenu |
| --- | --- | --- |
| Achat de prestations | `ACHAT` | Fusion de Vérification, Validation (avec le paiement des factures), Missions de vérification, Enquête, Suivi de contrats et Registres (plaintes). Chaque ancien module devient une **rubrique** |
| Présence | `PRES` | Même logique que la Suite (pointages, absences, garde, registre d'accueil), avec un **nouveau style** d'écrans |
| Administration | `ADMIN` | Comptes, rôles, permissions, postes autorisés, données du socle (projets, zones, structures, agents) |

Le site public garde Plaintes et Résultats d'enquête, et retire Offres et Transparence.

- 19 projets dans la Suite, **7** ici.
- Le guide expliqué pas à pas : [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Démarrer

| Je veux... | Commande  |
| --- | --- |
| Lancer les tests | `dotnet test tests/Eupfass.Tests` |
| Lancer le site + l'API | d'abord les secrets (clé des jetons, premier administrateur : voir le guide, section 5 bis), puis `dotnet run --project src/Eupfass.Web` |
| Lancer l'application de bureau (Windows) | ouvrir `EupfassLite.slnx` dans Visual Studio, projet de démarrage `Eupfass.App`, puis se connecter avec le compte administrateur |

L'application MAUI ne se compile que sous Windows, avec `dotnet workload install maui-windows`.
Sous Linux ou macOS, compilez les autres projets un par un (comme le fait `.github/workflows/ci.yml`).

## État

Squelette : la structure, la synchronisation de bout en bout et UNE action complète
(« décider un dossier » dans Vérification, du bouton jusqu'au serveur) avec ses tests.
Lot 1 : connexion réelle (comptes, rôles, badge JWT, postes autorisés, connexion hors ligne) et migrations.
Lot 2 : module Administration (comptes, rôles, postes, données du socle, import Excel).
Le reste des modules se construit en suivant ce même modèle (voir le guide, étape 8).
