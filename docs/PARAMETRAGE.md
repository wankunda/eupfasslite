# Paramétrage de départ d'EUPFASS Lite (lot 7)

La Suite n'a jamais servi en production : **aucune donnée n'est reprise**. La base Lite démarre vide et on la
remplit dans l'ordre ci-dessous. Le **tableau de bord de l'Administration** montre ce qui est déjà saisi
(comptes, rôles, agents, structures, contrats...), avec un lien vers chaque écran.

## 1. Le premier administrateur (sur le serveur, une seule fois)

Avant le premier démarrage du serveur, renseignez dans sa configuration (variables d'environnement en
production, jamais dans le dépôt) :

| Réglage | Exemple |
|---|---|
| `Jetons__CleSignature` | une phrase longue d'au moins 32 caractères |
| `PremierAdministrateur__Identifiant` | `admin` |
| `PremierAdministrateur__MotDePasse` | un mot de passe solide |

Au démarrage, le serveur crée le rôle **Administrateur** (toutes les permissions) et, si la base n'a aucun
compte, ce premier compte. Connectez-vous avec lui depuis l'application Windows, puis changez son mot de passe
(cliquez sur votre nom dans la barre du haut) et retirez `PremierAdministrateur__MotDePasse` de la configuration.

## 2. Les rôles

**Administration › Rôles et permissions › Créer les rôles types** crée en un clic les rôles qui manquent :

| Rôle type | Ce qu'il permet |
|---|---|
| Vérificateur | décider les dossiers, passer une facture à Vérifiée, remplir les fiches d'enquête |
| Chef de cellule Achat | affecter, importer, valider les factures ; contrats, missions, enquêtes, performance |
| Comptable | payer les factures validées et les mensualités |
| Gestionnaire des plaintes | traiter les plaintes, y compris les sensibles |
| Accueil | tenir le registre de présence (arrivées, départs, sorties, visites, clôture) |
| Ressources humaines | absences, corrections, planning de garde, arbitrage des journées |

Ce sont des propositions : modifiez-les librement (cases à cocher). Aucun ne donne de droit d'Administration.
Les tâches restent séparées : celui qui vérifie ne valide pas, celui qui valide ne paie pas.

## 3. Le socle (saisi à l'écran ou importé depuis Excel)

Chaque donnée de référence se gère dans le module qui s'en sert, dans la section **Référentiel** de son menu :

- **Achat de prestations › Référentiel** (permissions de la Suite `PROJ.Ajouter…`/`PROJ.Modifier…`, `CONTR.AjouterContrat`, `CONTR.AjouterTarif`...) : bailleurs, projets, zones de
  santé, structures, contrats et tarifs, indicateurs et paliers ;
- **Présence › Référentiel** (`PERS.AjouterAgent`, `PERS.AjouterFonction`, `ADMIN.AjouterSuccursale` et leurs « Modifier ») : agents, fonctions, succursales.

Ordre obligatoire, car chaque liste cite la précédente **par son nom exact** :

1. **Bailleurs** (sigle et nom)
2. **Projets** (citent un bailleur, par son sigle ou son nom ; taux du fonds d'équité : `10` = 10 %)
3. **Zones de santé**
4. **Succursales** et **Fonctions** (les gardiens ont la fonction « Gardien » ou « Sentinelle »)
5. **Structures** (citent un projet et une zone de santé)
6. **Agents** (citent une succursale et une fonction de la liste)
7. **Contrats** (citent une structure), puis leurs **tarifs** (citent le numéro du contrat)

Pour une longue liste : **Administration › Import Excel** (on n'y voit que les types que l'on a le droit de
gérer), choisissez le type, cliquez sur **Enregistrer le
modèle Excel vide** (le fichier arrive dans `Documents\EUPFASS Lite`), remplissez-le (une aide est en
commentaire sur certains titres), puis importez-le. L'écran montre les lignes prêtes et les lignes refusées
avant d'enregistrer. Réimporter un fichier corrige les lignes déjà présentes (même nom) sans doublon.

Le socle se saisit même **hors ligne** : il part au serveur à la synchronisation suivante, puis vers tous les postes.

## 4. Les comptes et les postes (en ligne)

- **Comptes** : un par utilisateur, avec un ou plusieurs rôles et un mot de passe provisoire, que
  l'utilisateur change à sa première connexion. Un compte n'est lié ni à un agent ni à une succursale.
- **Postes** : chaque ordinateur se déclare à sa première connexion ; l'administrateur l'autorise ici.

## 5. Facultatif

- **Planning de garde** (Présence) : sans planning, un gardien n'est jamais noté « hors planning ».
- **Indicateurs et paliers** (contrats à la performance), **chiffres du site** (historique Excel).

Les données d'essai de la recette ne sont pas recopiées : on refait ce paramétrage sur le serveur de production.
