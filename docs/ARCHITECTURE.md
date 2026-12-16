# Architecture d'EUPFASS Lite, expliquée pas à pas

Ce guide explique **pourquoi** la solution est découpée ainsi et **comment** le code circule,
du bouton de l'écran jusqu'au serveur. Il suppose que vous connaissez C#, Blazor et MAUI,
sans forcément connaître l'architecture d'une application hors ligne.

---

## 1. L'idée en une phrase

> Chaque poste travaille **dans sa propre base SQLite**, même sans réseau. Chaque action de l'utilisateur
> est **appliquée tout de suite sur le poste** et **mise dans une file d'attente**. À la synchronisation,
> le poste **envoie la file** au serveur, puis **reçoit** tout ce qui a changé depuis sa dernière visite.

C'est exactement le principe de la Suite. Lite garde le principe et enlève tout le reste.

---

## 2. Les 3 modules

| Module | Code | Rubriques (onglets) |
| --- | --- | --- |
| Achat de prestations | `ACHAT` | Vérification, Validation et paiement, Missions de vérification, Enquêtes, Suivi de contrats, Plaintes |
| Présence | `PRES` | Règles de la Suite reprises telles quelles ; seuls les écrans changent de style |
| Administration | `ADMIN` | Comptes, rôles, postes, import Excel des données de départ (les données de référence se gèrent dans Achat et Présence) |

Dans le code, chaque module a **le même nom de dossier** dans chaque projet : `Prestations/`, `Presence/`,
`Administration/`. Dans `Prestations/`, un sous-dossier par rubrique (`Factures/`, `Missions/`, `Contrats/`,
`Enquetes/`, `Plaintes/`).

**Permissions : les codes de la Suite.** Depuis le 16/12/2026, Lite reprend les codes de permission de la Suite
(`Fass.CoreDTO/Securite/Permissions.cs`), une permission par action : `VERIF.ValiderDossier`, `VALID.ValiderFacture`,
`PAIEM.MarquerPaiementPaye`, `MISS.ApprouverMission`, `CONTR.AjouterAvenant`, `ENQ.SaisirReponses`, `REG.TraiterPlainte`,
`PROJ.AjouterStructure`, `PERS.AjouterAgent`, `PRES.PointerArrivee`, `ADMIN.AjouterCompte`... Elles sont listées dans
`Eupfass.Domaine/Administration/CatalogueDroits.cs`. L'écran garde ses 3 modules : chaque module de la Suite y est
rangé dans un module de Lite (`DefinitionModule.ModuleLite`), et un module de Lite s'ouvre dès qu'on a le
`<CODE>.Acceder` d'un des modules de la Suite qu'il regroupe (`CatalogueDroits.PeutOuvrir`). Un lien de menu ou une
carte s'affiche si l'on peut faire au moins une action de la rubrique (`Eupfass.Ui/Layout/DroitsEcrans.cs`) ; chaque
bouton vérifie sa permission exacte, et le serveur refait le contrôle. Ainsi, intégrer plus tard un autre module de la
Suite ne demande ni de renommer des droits, ni de refaire les rôles.

Les anciens codes de Lite (`ACHAT.Verification.Decider`, `PRES.Pointer`...) sont convertis tout seuls au démarrage
du serveur (`ServiceInitialisation.RemplacerAnciensCodesAsync`, table `CatalogueDroits.AnciensCodes`).

**Pourquoi fusionner ?** Ces six anciens modules travaillent sur les mêmes données (une structure, son contrat,
ses factures, les missions qui la vérifient, ses enquêtes, ses plaintes). Les séparer obligeait la Suite à
synchroniser deux modules ensemble et à accepter deux permissions pour une même action. Un seul module
supprime ces cas particuliers.

## 2 ter. Les écrans : connexion, puis un layout par module

L'application s'ouvre sur la **page de connexion** (`Pages/Connexion.razor`, layout `LayoutConnexion`).
Une fois connecté, l'accueil montre une tuile par module auquel l'utilisateur a accès.

Chaque module a **son propre layout** (dossier `Eupfass.Ui/Layout`) :

| Layout | Pages | Menu de gauche |
| --- | --- | --- |
| `LayoutConnexion` | `/connexion` | aucun |
| `LayoutAccueil` | `/`, `/synchronisation` | aucun |
| `LayoutAchat` | `/prestations/...` | les 6 rubriques |
| `LayoutPresence` | `/presence/...` | écrans de présence |
| `LayoutAdministration` | `/administration/...` | écrans d'administration |

Les quatre derniers s'appuient sur un composant commun, `CadreModule.razor`, qui dessine la barre du haut
et **garde l'entrée** : pas connecté, retour à la connexion ; pas la permission `MODULE.Acceder`, message.

**Comment une page choisit son layout ?** Par le fichier `_Imports.razor` de son dossier : par exemple
`Pages/Prestations/_Imports.razor` contient `@layout LayoutAchat`, et toutes les pages de ce dossier l'utilisent.
Une nouvelle page placée dans le bon dossier a donc le bon layout sans rien écrire.

**Un thème de la Suite par module (décision du 16/12/2026).** La Suite laissait chaque utilisateur choisir
un style. Lite reprend les 4 styles de la Suite, mais chaque module a le SIEN, fixé (l'utilisateur ne choisit rien) :

| Écrans | Thème | Allure |
|---|---|---|
| Connexion, accueil, synchronisation | Institution | marine et or, IBM Plex Sans |
| Achat de prestations | Ardoise | gris et bleu, menu blanc, Inter |
| Présence | Clinique | vert d'eau, menu vert foncé, Plus Jakarta Sans |
| Administration | Lavande | violet doux, coins arrondis, Manrope |

Comment ça marche :
- on utilise le mécanisme de la Suite, sans copie : `Fass.Components/wwwroot/Style.css` (Institution) et
  `StylesApplication.css` (Ardoise, Clinique, Lavande) définissent les **jetons** (variables CSS comme
  `--accent-color`, `--sidebar-bg`, `--radius-md`), et `Theme.js` pose `data-style="..."` sur `<html>` ;
- le layout du module donne son style au cadre : `<CadreModule Theme="clinique" ...>` ; le composant
  `StyleSuite` appelle `fassTheme.setStyle("clinique", false)` (dans la Suite, c'est l'utilisateur qui choisit) ;
- Lite reste en mode clair : `index.html` fixe `fass-theme = light` avant de charger `Theme.js` ;
- les `.razor.css` n'écrivent **jamais** une couleur en dur, seulement `var(--jeton)`. Changer le style
  d'un module = changer un mot dans son layout.

**La connexion.** La page ne connaît que l'interface `IAuthentification` (`Eupfass.Poste/Session`).
La version branchée est `AuthentificationServeur` : voir la section 5 bis. Pour travailler sur les écrans
sans serveur, `AuthentificationDeveloppement` (identifiant `dev`, toutes les permissions) peut être activée
en mode DEBUG en décommentant une ligne de `MauiProgram.cs`.

## 2 bis. Les 7 projets (au lieu de 19)

```mermaid
flowchart LR
    App[Eupfass.App<br/>coquille MAUI Windows] --> Ui[Eupfass.Ui<br/>écrans des 3 modules]
    Ui --> Poste[Eupfass.Poste<br/>base SQLite, file, synchro]
    Poste --> Domaine[Eupfass.Domaine<br/>entités + règles métier]
    Web[Eupfass.Web<br/>site public + API] --> Serveur[Eupfass.Serveur<br/>SQL Server, synchro, modules]
    Serveur --> Domaine
    Poste -. HTTP /api/synchro .-> Web
    Tests[Eupfass.Tests] --> Serveur
    Tests --> Poste
```

| Projet | Type | Rôle | Remplace dans la Suite |
| --- | --- | --- | --- |
| `Eupfass.Domaine` | Bibliothèque | Les entités (Facture, Dossier, Pointage, Mission, Contrat...) et les **règles métier pures** | Fass.Core + Fass.CoreDTO |
| `Eupfass.Serveur` | Bibliothèque | Base SQL Server (EF Core), synchronisation côté serveur, API | Fass.Data, Fass.Services, Fass.Repositories, Fass.Api, Fass.Extensions, Fass.Seeder |
| `Eupfass.Web` | Site ASP.NET Core | Héberge le site vitrine et l'API | Fass.Site |
| `Eupfass.Poste` | Bibliothèque | Base locale SQLite, file d'attente, moteur de synchro, services des écrans | Fass.Client.Core |
| `Eupfass.Ui` | Razor Class Library | Les écrans des 3 modules | Écrans de Fass.App + Fass.Components |
| `Eupfass.App` | MAUI (Windows) | La fenêtre et la BlazorWebView, rien d'autre | Fass.App, Fass.Client.Windows, Fass.SyncAgent |
| `Eupfass.Tests` | xUnit | Règles, synchro, architecture | Les 4 projets de tests |

### La règle d'or des flèches

Une flèche veut dire « connaît ». **Les flèches ne vont que dans un sens**, vers `Eupfass.Domaine` :

- le **Domaine** ne connaît personne (ni EF Core, ni le réseau, ni l'écran) ;
- le **Poste** ne connaît pas le **Serveur** (ils se parlent seulement par HTTP, en JSON) ;
- les **écrans** ne connaissent que le **Poste**.

Un test (`ArchitectureTests.cs`) vérifie les deux premières règles : si quelqu'un les casse, le test échoue.

**Pourquoi c'est important ?** Parce que la même règle métier (par exemple « on ne peut pas écarter un dossier
sans motif ») est écrite **une seule fois**, dans le Domaine, et utilisée à la fois par le poste et par le
serveur. Dans la Suite, beaucoup de règles existaient en deux ou trois exemplaires.

---

## 3. Le Domaine : des classes simples et des règles pures

Ouvrez `src/Eupfass.Domaine/Commun/Entite.cs`. Toutes les tables héritent de cette classe :

```csharp
public abstract class Entite
{
    public Guid Id { get; set; } = Guid.CreateVersion7(); // inventé sur le poste, même hors ligne
    public long Version { get; set; }                      // donné par le serveur à chaque modification
    public DateTime ModifieLe { get; set; }
    public bool EstSupprime { get; set; }                  // suppression « logique »
}
```

- **Pourquoi un `Guid` ?** Un poste hors ligne ne peut pas demander au serveur « quel est le prochain numéro ? ».
  Avec un Guid, il crée l'identifiant lui-même, sans risque de doublon. `CreateVersion7` donne des Guid
  qui se suivent dans le temps, ce qui est plus efficace pour les index SQL Server.
- **Pourquoi `Version` ?** C'est la mémoire de la synchronisation (étape 5).
- **Pourquoi `EstSupprime` ?** Si on effaçait vraiment la ligne, les postes ne sauraient jamais qu'elle a disparu.

Ensuite, ouvrez `Prestations/Factures/ReglesFactures.cs`. Les règles sont des **méthodes `static`** qui reçoivent
des objets et renvoient un résultat, sans base de données :

```csharp
public static string? RaisonRefusOuverture(Facture facture, Acteur acteur)
{
    if (facture.Etat != EtatFacture.Affectee) return "Seule une facture affectée, pas encore ouverte, peut être ouverte.";
    return facture.IdVerificateur == acteur.Id ? null : "Cette facture est confiée à un autre vérificateur.";
}
```

Convention utilisée partout dans Lite : une méthode `RaisonRefus...` renvoie **`null` si c'est permis**, sinon
**le texte à afficher** à l'utilisateur. `Acteur` dit **qui** agit (son Id et ses permissions) : le serveur le
fabrique à partir du badge, le poste à partir de la session ; la règle, elle, ne sait pas d'où il vient. C'est plus simple qu'une exception pour un cas normal (« ce n'est pas permis »).

---

## 4. Le poste : agir hors ligne

Ouvrez `src/Eupfass.Poste/Modules/Prestations/ServiceFacturesPoste.cs`, méthode `DeciderDossierAsync`.
C'est **le modèle à recopier pour toute action** de tous les modules :

1. **Vérifier** avec la règle partagée : `ReglesFactures.RaisonRefusDecision(...)`.
2. **Modifier la base locale** tout de suite : `dossier.Etat = ReglesFactures.EtatApres(decision);`. L'utilisateur voit le résultat
   sans attendre le réseau.
3. **Ajouter une opération** dans la file `OperationsEnAttente`, avec le détail en JSON
   (`OperationsFactures.DonneesDeciderDossier`).
4. **Un seul `SaveChangesAsync()`** pour les deux : soit tout est enregistré, soit rien. On ne peut pas avoir
   un dossier modifié sans opération à envoyer, ni l'inverse.

L'écran (`Eupfass.Ui/Pages/Prestations/Factures/DetailFacture.razor`) ne fait qu'appeler ce service et afficher
la réponse.

---

## 5. La synchronisation, en deux temps

### 5.1 Envoyer (poste → serveur)

`MoteurSynchro.EnvoyerAsync` lit la file et l'envoie à `POST /api/synchro/envoyer`.
Côté serveur, `ServiceSynchro.EnvoyerAsync` traite chaque opération :

1. **Déjà reçue ?** (table `OperationsTraitees`). Si oui, il renvoie la même réponse **sans rien refaire**.
   C'est l'**idempotence** : si le réseau coupe juste après l'envoi, le poste renverra la même opération,
   et elle ne sera pas appliquée deux fois.
2. **Permission ?** Chaque gestionnaire déclare la sienne (ex. `CatalogueDroits.Achat.DeciderDossier`).
3. **Appliquer** : le gestionnaire (ex. `GestionnaireDeciderDossier`, dans `Modules/Prestations/GestionnairesFactures.cs`)
   **refait la vérification** avec la même règle.
   On ne fait jamais confiance aveuglément à un poste.
4. **Enregistrer** le changement et la trace de l'opération ensemble.

Le poste retire de sa file les opérations acceptées, et garde les refusées avec leur raison (à afficher
dans l'écran Synchronisation).

### 5.2 Recevoir (serveur → poste)

Le poste demande `GET /api/synchro/recevoir?depuis=1234`, c'est-à-dire « tout ce qui a une version
supérieure à 1234 ». Le serveur répond par page (500 changements au plus) et donne la `VersionSuivante`.
Le poste recopie chaque ligne (`AppliqueurChangement<T>` : ajoute, met à jour ou supprime) et
**enregistre la nouvelle version en même temps que la page**. Si le réseau coupe, il reprendra au bon endroit.

### 5.3 Qui donne les versions ?

`EupfassDbContext.SaveChangesAsync` : avant chaque enregistrement, il donne une nouvelle version à toute
ligne ajoutée ou modifiée. Vous n'avez donc **jamais** à vous en occuper dans le code des modules.

---

## 5 bis. La connexion : comptes, badge JWT et hors ligne

### Côté serveur (`Eupfass.Serveur/Connexion`)

- **Comptes et rôles** : ASP.NET Core Identity. `Utilisateur` et `RoleUtilisateur` héritent de ses classes ;
  `EupfassDbContext` hérite d'`IdentityDbContext`, qui ajoute les tables `AspNetUsers`, `AspNetRoles`...
  Identity hache les mots de passe et bloque un compte 5 minutes après 5 erreurs.
- **Un rôle = des permissions** `MODULE.Rubrique.Action`, rangées dans `AspNetRoleClaims` (type `permission`).
- **Un compte n'est lié à rien d'autre** : ni à un `Agent`, ni à une `Succursale`. Il porte seulement ses rôles.
- **Postes autorisés** (`PosteTravail`) : chaque poste a un Guid. Un poste inconnu qui se connecte est
  enregistré « en attente » ; un administrateur doit l'autoriser. En développement,
  `Jetons:AutoriserNouveauxPostes = true` les autorise tout de suite.
- **Deux jetons** (`ServiceJetons`, `ServiceConnexion`) :
  - le **badge JWT** (15 min) contient l'utilisateur, le poste et ses permissions. Le serveur le vérifie sans
    lire la base : la signature prouve qu'il l'a écrit lui-même ;
  - le **jeton de renouvellement** (30 jours) donne un nouveau badge sans mot de passe. Il ne sert qu'une fois ;
    s'il revient une deuxième fois (copié ?), tous les jetons de ce compte sur ce poste sont annulés.
- **API** : `POST /api/connexion` et `POST /api/connexion/renouveler` sont ouvertes ; `/api/synchro/...` exige
  le badge (`RequireAuthorization()`), et chaque opération est vérifiée avec les permissions du badge.

```text
Poste                                      Serveur
  │ POST /api/connexion (identifiant, mdp, poste)
  │ ─────────────────────────────────────▶ mot de passe OK ? poste autorisé ?
  │ ◀───────────────────────────────────── badge JWT + jeton de renouvellement + permissions
  │ GET /api/synchro/recevoir   Authorization: Bearer <badge>
  │ ─────────────────────────────────────▶ badge valide → 200   (sinon 401)
  │ ... 15 minutes plus tard ...
  │ POST /api/connexion/renouveler (jeton)
  │ ─────────────────────────────────────▶ nouveau badge + NOUVEAU jeton (l'ancien est usé)
```

### Côté poste (`Eupfass.Poste/Session`)

- `AuthentificationServeur` essaie d'abord le serveur. Si c'est accepté, il garde un **profil local**
  (`ProfilLocal`) : permissions, jeton de renouvellement et une **empreinte** du mot de passe (PBKDF2, jamais
  le mot de passe lui-même).
- **Sans réseau**, il compare le mot de passe à cette empreinte. Conditions : s'être déjà connecté en ligne
  sur ce poste, et il y a moins de 30 jours. Si le serveur refuse un mot de passe, l'empreinte est effacée.
- `FournisseurBadge` donne le badge à `ClientSynchro`, et le renouvelle quand il est périmé (ou absent après une
  connexion hors ligne). Le badge reste en mémoire (`JetonsSession`), jamais sur disque.
- **Base locale chiffrée** (SQLCipher, comme la Suite) : tout le fichier SQLite est illisible sans sa clé.
  La clé est tirée au hasard au premier lancement et rangée dans `SecureStorage` (protégé par le compte
  Windows) : voir `MauiProgram.LireOuCreerCleBase`. Une clé vide est refusée.

### Le mot de passe provisoire

Quand un administrateur crée un compte ou redonne un mot de passe (oubli), ce mot de passe est **provisoire**
(`Utilisateur.DoitChangerMotDePasse`). À la connexion :

- le badge porte la claim `mdp_provisoire` : la synchro et l'administration répondent 403 (`Politiques.Exiger`) ;
- le poste ouvre directement la page **Mot de passe** (`Pages/MotDePasse.razor`), et les layouts y renvoient
  tant que ce n'est pas fait ;
- la connexion **hors ligne** est refusée tant que le mot de passe est provisoire ;
- `POST /api/connexion/mot-de-passe` vérifie l'ancien mot de passe, enlève le drapeau, annule les anciens
  jetons de renouvellement et donne un nouveau badge. Le profil local prend la nouvelle empreinte.

Chacun peut aussi changer son mot de passe à tout moment en cliquant sur son nom dans la barre du haut.
Le premier administrateur (créé depuis la configuration) n'est pas concerné.

### Les secrets

La clé qui signe les badges et le mot de passe du premier administrateur ne sont **jamais** dans le dépôt.
En développement, depuis le dossier `src/Eupfass.Web` :

```bash
dotnet user-secrets set "Jetons:CleSignature" "une-phrase-longue-d-au-moins-32-caracteres"
dotnet user-secrets set "PremierAdministrateur:Identifiant" "admin"
dotnet user-secrets set "PremierAdministrateur:MotDePasse" "UnMotDePasse8"
```

En production, les mêmes valeurs vont dans des variables d'environnement (`Jetons__CleSignature`...).
Le paramétrage complet d'une base vide (rôles types, socle, modèles Excel) est décrit dans
`docs/PARAMETRAGE.md` (lot 7).
Au démarrage, le serveur applique les migrations, crée le rôle **Administrateur** (toutes les permissions, et
celles ajoutées plus tard au catalogue) et, si la base n'a **aucun** compte, le premier administrateur.

---

## 5 ter. Le module Administration : en ligne ou hors ligne ?

Deux familles d'écrans, deux façons de faire :

| Écrans | Comment | Pourquoi |
| --- | --- | --- |
| Comptes, Rôles et permissions, Postes | **En ligne** : `ClientAdministration` (poste) appelle `/api/admin/...` (serveur), qui répond tout de suite | Ce sont des réglages de sécurité : on veut savoir immédiatement si c'est accepté (identifiant déjà pris, mot de passe trop faible...) |
| Données de référence (Achat › Référentiel, Présence › Référentiel), Import Excel | **Hors ligne**, par la synchro : `ServiceSoclePoste` enregistre sur le poste et met l'opération `EnregistrerSocle` en file | Ce sont des données métier comme les factures : on peut les saisir sans réseau |

Côté serveur, chaque groupe d'adresses `/api/admin/...` exige la permission de l'action
(`ADMIN.AjouterCompte`, `ADMIN.ModifierCompte`, `ADMIN.ReinitialiserMotDePasse`, `ADMIN.AjouterRole`, `ADMIN.AutoriserPoste`...) :
sans elle, la réponse est 403. Les règles (rôle Administrateur
intouchable, un administrateur ne peut pas se désactiver lui-même...) sont dans `ReglesAdministration` (Domaine).

**Un seul service pour toutes les tables du socle.** `ServiceSoclePoste` est **générique** :
`EnregistrerAsync<T>(T entite)` marche pour `Bailleur`, `Projet`, `ZoneSante`, `Structure`, `Succursale`,
`Fonction`, `Agent`, `Contrat`, `Tarif`... Côté serveur, `GestionnaireEnregistrerSocle` retrouve le type grâce à
`ReglesSocle.Types` (le nom de la classe est envoyé avec la ligne) et vérifie la permission du module qui gère ce
type (`ReglesSocle.PermissionPour` : la permission « Ajouter » de la Suite pour une nouvelle ligne, « Modifier » pour une
ligne existante, par exemple `PERS.AjouterAgent`, `PROJ.ModifierStructure`, `CONTR.AjouterTarif`, `ADMIN.AjouterSuccursale`). Ajouter une table au socle = une ligne dans `ReglesSocle` et un écran.

**L'import Excel** (`ImportSocle`) lit la première feuille, repère les colonnes par leur titre et relie les
structures aux projets et zones (et les agents aux succursales) **par leur nom**. Une ligne dont le nom existe
déjà modifie la ligne existante : on peut réimporter un fichier corrigé sans créer de doublons. Ordre conseillé :
projets, zones, succursales, puis structures et agents.

**Désactiver un compte, changer son mot de passe ou bloquer un poste** annule les jetons de renouvellement
concernés : le poste perd l'accès au serveur au plus tard 15 minutes après (fin de son badge).

---

## 5 quater. Les factures (lot 3, étape « bureau »)

Le cycle, repris de la Suite (étape 1) avec le paiement en plus :

```
Normal ──affecter──▶ Affectée ──ouvrir──▶ Ouverte ──passer vérifiée──▶ Vérifiée ──valider──▶ Validée ──payer──▶ Payée
                        ▲  (réaffecter tant que pas vérifiée)   ◀──renvoyer──┘          ◀──annuler validation──┘
```

| Qui | Écran | Ce qu'il fait | Permission |
| --- | --- | --- | --- |
| Chef de cellule | Factures (filtre « Pas encore affectées ») → page de la facture | Confie la facture à un vérificateur | `VERIF.AffecterFacture` |
| Vérificateur | Factures (il ne voit que les siennes) → page de la facture | Ouvre, valide / ajourne / écarte chaque dossier, passe « Vérifiée » | `DeciderDossier`, `PasserVerifiee` |
| Data manager | Validation et paiement → page de la facture | Corrige une décision, saisit l'avance, valide, renvoie, annule | `ModifierFactureVerifiee`, `SaisirAvance`, `ValiderFacture`... |
| Comptable / data manager | Idem | Saisit le paiement (montant ≤ solde, date, référence) | `PayerFacture` |

Points à retenir :

- **Une seule page par facture** (`Pages/Prestations/Factures/DetailFacture.razor`) : les boutons affichés
  dépendent de l'état et des permissions. Vérification et Validation ne sont que deux listes différentes.
- **Les montants** : total validé (dossiers validés + ajournés, TP × épisodes de 21 jours) + fonds d'équité
  (taux du projet) − avance = solde. À la validation ils sont **figés** : si le taux du projet change ensuite,
  la facture validée ne bouge plus. C'est le **serveur** qui fige avec son taux, qui fait foi.
- **La liste des vérificateurs** est la seule chose qui demande le réseau (`GET /api/prestations/verificateurs`) :
  les comptes ne descendent pas sur les postes. Le nom du vérificateur est recopié dans la facture
  (`NomVerificateur`) pour être affiché partout, même hors ligne.
- **Les 6 opérations** (`OperationsFactures`) passent toutes par la synchro : affecter, ouvrir, décider,
  changer d'état, saisir l'avance, payer. Elles ont une classe de base commune côté serveur
  (`GestionnaireFacture<TDonnees>`) qui lit le contenu et charge la facture avec ses dossiers.
- **Contrats et tarifs** (Administration → Contrats et tarifs, ou Import Excel) : un tarif = un service, son TP
  et son TM pour un épisode, avec une période facultative. Ils font partie du socle (même synchro générique).
- **L'import Excel des factures** (Achat → Import des factures), repris de la Suite :
  1. le poste **fabrique le modèle** d'une structure pour un mois (`FichierFactureExcel.FabriquerModele`) :
     3 feuilles, liste déroulante des services du contrat, TP et TM remplis par formule ; il est rangé dans
     « Documents\EUPFASS Lite » ;
  2. la structure remplit la « Liste des patients » ;
  3. le poste **lit et contrôle** (`ImportFacturesPoste.LireAsync`) puis, sur confirmation, crée la facture et
     met l'opération `ImporterFacture` en file. **Tout ou rien** : une ligne en erreur et rien n'est importé.
  Le TP de chaque dossier vient **toujours des tarifs**, jamais du fichier (un fichier Excel se modifie
  facilement). La règle est partagée (`ReglesImportFactures.Preparer`) : le serveur la refait avec SES tarifs.
- **Les documents** (page d'une facture, une fois vérifiée) : liste générale, urgences, indigents, PV de
  vérification et, une fois validée, la facture avec le solde en lettres. Les calculs sont dans le Domaine
  (`SyntheseFactures`, testés sans PDF) ; la mise en page dans le poste (`PdfFactures`, bibliothèque QuestPDF,
  licence Community gratuite). **L'export Excel** (Validation et paiement) donne deux feuilles : factures et
  dossiers. Tout est rangé dans « Documents\EUPFASS Lite ».

---

## 5 quinquies. Suivi de contrats et missions (lot 4)

**Suivi de contrats** (Achat → Suivi de contrats) : tout se calcule sur le poste à partir des factures
(`ReglesContrats.Calculer`), donc hors ligne.

| Montant | Ce qu'il compte |
| --- | --- |
| Déclaré | TP de tous les dossiers déclarés |
| Validé | Total validé (figé) des factures validées ou payées |
| En cours | Déclaré des factures pas encore validées |
| Payé | Avances + paiements saisis |

Les alertes portent sur le **payé** (80 % et 100 % de la valeur), comme dans la Suite depuis le 26/11/2026,
plus la fin dans 30 jours et les factures d'un mois après la fin du contrat.

**Avenant** (page d'un contrat) : nouvelle valeur, nouvelle fin et/ou tarifs, à partir d'une date d'effet.
`ValeurContrat` et `DateFin` du contrat deviennent celles en vigueur ; l'ancien tarif est fermé la veille de
l'effet et le nouveau commence ce jour-là, donc les factures des mois précédents gardent l'ancien prix.
Un avenant ne se supprime pas et ne peut pas ramener la valeur sous l'engagé (validé + en cours).
Le serveur donne le numéro définitif de l'avenant. Après un avenant, changez la valeur et la fin par un
nouvel avenant plutôt que dans Administration, pour garder l'historique.

**Missions de vérification** (Achat → Missions) : objet, zone de santé, dates et vérificateurs (agents du socle).
Circuit `Brouillon → Soumise → Approuvée / Refusée → Clôturée` (`ReglesMissions`) ; approuver et refuser
demandent `MISS.ApprouverMission` / `MISS.RefuserMission`, le reste `MISS.AjouterMission`, `MISS.ModifierMission`, `MISS.SoumettreMission`, `MISS.CloturerMission`. Un refus exige un motif ; la clôture
accepte un compte rendu.

---

## 5 sexies. Contrats au forfait et de performance

Un contrat a un **type** (`TypeContrat`, choisi dans Administration → Contrats et tarifs) :

| Type | Comment il est payé |
| --- | --- |
| Achat de prestation | Sur factures validées (lots 3 et 4). Seul type qui a des tarifs et reçoit des factures. |
| Forfaitaire | Mensualités fixes : la valeur étalée sur les mois du contrat. |
| Performance | Mensualités au pourcentage du palier atteint, période d'évaluation de 1, 3 ou 6 mois. |

**Échéancier** (`ReglesEcheancier`, repris de la Suite) : jamais stocké, toujours recalculé à partir de la
valeur et de la fin **d'origine** (celles d'avant le premier avenant) et des avenants. Arrondi au centime, le
dernier mois absorbe le reste. Règle « étaler le reste » : un avenant ne réécrit pas le passé ; à partir de son
**mois d'application** (le mois de la date d'effet, ou le premier mois suivant sans paiement), il étale
« nouvelle valeur − déjà prévu » sur les mois restants. Le formulaire d'avenant montre cet effet
(« Voir l'effet sur les mensualités ») et refuse un avenant qui ne laisserait rien à étaler.

**Mensualités** : seuls les **paiements** sont stockés (`PaiementMensualite`, opération `PayerMensualite`,
permission `PAIEM.MarquerPaiementPaye`). Un paiement ne dépasse jamais le reste de son mois ;
le paiement d'avance d'un forfait est permis. Le suivi utilise les mensualités : « Validé ou dû » = ce qui est dû
à ce jour, et les alertes portent toujours sur le payé.

**Performance** (`ReglesPerformance`) :

1. Administration → Indicateurs et paliers : par projet, les indicateurs (code, cible de la période, saisie du
   mois ou cumul) et les paliers « à partir de X % de score : Y % payé ».
2. Achat → Indicateurs de performance : valeurs d'une structure pour un mois, **déclarées** ou **constatées**
   (`VALID.SaisirPrestationsCS` pour la valeur déclarée, `VERIF.SaisirPrestationsVerifiees` pour la valeur vérifiée). L'identifiant d'une valeur est calculé (structure + indicateur + mois + nature) :
   deux postes hors ligne qui saisissent la même case parlent de la même ligne.
3. Score d'une période = moyenne de « réalisé ÷ cible » plafonné à 100 % (constaté, sinon déclaré, sinon 0).
4. Le chef de cellule **confirme** une période finie (`VERIF.ConfirmerPerformance`) : le serveur recalcule avec
   ses valeurs puis fige score, pourcentage et montant dû (`EvaluationPerformance`). Les mois de la période
   deviennent payables et leurs valeurs ne changent plus.

---

## 5 septies. Les plaintes (lot 5)

Le registre de la Suite est réduit aux **plaintes**. Une plainte arrive de deux façons :

- **Par le site public** (`/plaintes`) : n'importe qui la dépose, **sans compte**. Le serveur la numérote
  (`PL-2026-001`), fixe la date limite de réponse (**15 jours**) et rend un **code de suivi** (`ABCDE-FGHJK`).
  Le serveur ne garde que l'**empreinte** du code (SHA-256), comme pour un mot de passe : même avec la base,
  on ne peut pas retrouver le code. Avec numéro + code, le plaignant suit sa plainte sur `/plaintes/suivi` ;
  la réponse ne s'affiche qu'une fois donnée.
- **Par le poste** (téléphone, courrier, boîte à suggestions...) : `REG.SaisirPlainte` saisit la plainte
  hors ligne ; le numéro définitif est donné par le serveur à la synchronisation.

Le traitement suit `ReglesPlaintes.Transitions` : Reçue → En cours → Réponse donnée → Clôturée (ou Escaladée,
Annulée). Un motif est obligatoire pour annuler, escalader ou rouvrir ; « Réponse donnée » exige le texte de la
réponse au plaignant. Les plaintes **EAS/HS** (exploitation et abus sexuels, harcèlement) sont cachées à qui n'a
pas `REG.ConsulterPlaintesSensibles`, sur le poste **et** au serveur.

Protections du formulaire public : jeton antiforgery, champ piège invisible pour les robots, et au plus
5 dépôts (ou 5 recherches de suivi) par heure et par adresse IP (`LimiteurDepots`).

---

## 5 octies. L'enquête communautaire (lot 5)

But : vérifier auprès des patients eux-mêmes qu'ils ont bien reçu les soins déclarés sur une facture.

1. **Le questionnaire** (`Questionnaire`) : un intitulé et une liste de questions gardée en JSON
   (`QuestionsJson`). Brouillon, puis Publié (alors **figé** : on ne le modifie plus, on le duplique), puis Archivé.
2. **Le tirage** (`Echantillon`) : sur une facture Vérifiée, Validée ou Payée, on tire au hasard
   30 dossiers (au plus 500) parmi les dossiers **validés**. Le tirage utilise une **graine**
   (un nombre) : avec la même graine et la même facture, on retrouve exactement les mêmes dossiers.
   Le serveur **refait** le tirage et refuse un échantillon « fabriqué » à la main.
   Une seule enquête active par facture.
3. **Les fiches** (`FicheEnquete`) : une par dossier tiré, numéro `EC-{facture}-{rang}`.
   On imprime les fiches en PDF, l'enquêteur va sur le terrain, puis on saisit l'identité et les réponses
   (droit `ENQ.SaisirReponses`, identité : `ENQ.CorrigerIdentiteEnquete`). Une fiche est « Répondue » quand toutes les questions obligatoires le sont.
4. **Clôture et résultats** : on clôture l'échantillon (ou on l'annule avec un motif).
   Les résultats agrègent les fiches répondues des échantillons clôturés, par sexe et par tranche d'âge.
5. **Page publique** `/resultats-enquete` : seulement si le questionnaire est publié côté résultats
   et a **au moins 10 fiches** ; les réponses en texte libre ne sortent jamais sur le site.
6. **Vie privée** : les identités des patients sont copiées sur chaque poste (base chiffrée SQLCipher).
   12 mois après la clôture, l'action « Anonymiser » efface nom, date de naissance, adresse et téléphone ;
   on garde seulement le sexe et la tranche d'âge pour les statistiques.

Fichiers : règles dans `Domaine/Prestations/Enquetes/Enquete.cs`, 7 opérations dans
`Serveur/Modules/Prestations/GestionnairesEnquetes.cs`, service poste `ServiceEnquetesPoste`, écrans
`Ui/Pages/Prestations/Enquetes/`.

## 5 nonies. La Présence (lot 6)

Mêmes règles que la Suite, avec une différence voulue (décision du 16/12/2026) : **le registre est tenu par
l'accueil**. Les comptes ne sont pas liés aux agents, donc le compte qui a `PRES.PointerArrivee` / `PRES.PointerDepart` choisit l'agent
dans la liste (le gardien compris) et clique « Arrivée » ou « Départ ». Pas de pointage automatique à la
connexion, pas de bouton « Je suis arrivé ».

Les pointages (`Domaine/Presence/Pointage.cs`) :
- **ajout seul** : un pointage n'est jamais modifié. On garde l'heure du POSTE (moment réel, même hors
  ligne) et l'heure de réception par le serveur (`RecuLe`) ;
- un agent **parti** ne revient pas le même jour ; un départ après minuit peut compter pour la veille
  (garde de nuit) ;
- l'écran regroupe une arrivée et son départ en un **passage** (`ReglesPresence.Regrouper`) ;
- la RH (`PRES.CorrigerPointages`) peut annuler ou corriger l'heure d'un départ, ajouter le départ oublié
  d'une journée passée, ou supprimer les pointages d'une journée passée restée sans départ. **Motif
  obligatoire** : il est écrit dans l'observation avec le nom de la RH. Une correction supprime
  (logiquement) l'ancien pointage et en ajoute un nouveau.

Le serveur se place à l'heure de Lubumbashi (UTC+2, la plus en avance de la RDC) pour juger « aujourd'hui » :
il ne refuse jamais un pointage qu'un poste a pu noter honnêtement.

**Absences, sorties, visites (partie 2, `Domaine/Presence/Registre.cs`)** :
- **Absences** : la RH (`PRES.SaisirAbsences`) les saisit, elles sont approuvées d'office. L'« absence non
  justifiée » est notée par l'accueil à la clôture et attend la RH (`PRES.ApprouverAbsence`). On ne décide
  jamais une absence qu'on a soi-même enregistrée ; un refus demande un commentaire ; une non justifiée
  « requalifiée » (justificatif reçu) devient approuvée ; une absence approuvée s'annule encore.
  Deux absences actives ne se chevauchent pas.
- **Sorties** : notées depuis « Présences du jour » (l'agent doit être présent). Sortie de groupe : une sortie
  par agent, même `IdGroupe`. Le **gardien ne sort pas** (fonction « gardien » ou « sentinelle »). Le retour
  suit la règle « premier arrivé » : un retour déjà noté à une autre heure fait foi.
- **Visites** : un visiteur reçu par un agent, arrivée puis départ (« premier arrivé » aussi).
- **Absents du jour** : un agent en absence active ou en **mission de vérification approuvée** ce jour-là
  n'est pas attendu.
- **Clôturer la journée** (bouton de l'accueil) : départ noté pour les présents, sorties non revenues fermées
  (« N'est jamais revenu »), absence non justifiée pour les agents attendus qui ne sont pas venus (sauf les
  gardiens, qui suivent leur planning). Un aperçu est montré avant.

**Planning de garde et arbitrage (partie 3, `Domaine/Presence/GardeEtArbitrage.cs`)** :
- **Planning de garde** (`PRES.PlanifierGardes`, écran « Planning de garde ») : un ou deux gardiens par jour,
  à la main (au plus 62 jours d'un coup) ou par **rotation automatique** : la RH choisit les gardiens et le
  premier jour de chacun (« Proposer » reprend la suite du cycle du mois précédent), l'application répète le
  cycle. Un gardien absent ou en mission est remplacé par le suivant libre (« remplaçant »), sinon la place
  reste un « trou ». La rotation ne touche jamais un jour qui a déjà un gardien. Un jour passé ne se modifie plus.
  Chaque garde a un **identifiant fixe** (agent + jour, `ReglesGarde.IdGarde`) : jamais de doublon entre postes.
- **Hors planning** : un gardien dont le planning est tenu, qui arrive un jour où il n'est pas de garde, est
  noté `HorsPlanning` (recalculé par le serveur). Dans « Présences du jour » il apparaît « au repos ».
- **Arbitrage** (`PRES.Arbitrer`, écran « Arbitrage des journées ») : 8 heures pointées = journée validée
  d'office (1,0). Sinon (moins de 8 h, départ manquant, hors planning), un gestionnaire choisit : journée
  complète (1,0), **prorata** (0,5 à 0,9 : à partir de 4 h et seulement si le départ est pointé) ou invalidée
  (0,0). Motif obligatoire. Une seule décision par journée (identifiant fixe, le serveur refuse la seconde) ;
  les pointages d'une journée arbitrée ne se suppriment plus. Lite n'a pas de paie : le **récapitulatif**
  donne le total en jours de chaque agent.

## 6. L'injection de dépendances : un branchement par projet

Chaque projet expose **une** méthode d'extension qui enregistre tous ses services :

```csharp
// Eupfass.Web/Program.cs
builder.Services.AddEupfassServeur(builder.Configuration);
await app.Services.InitialiserEupfassAsync(app.Configuration);
app.MapEupfassApi();

// Eupfass.App/MauiProgram.cs
builder.Services.AddEupfassPoste(cheminBase, cleBase, cheminParametres, adresseParDefaut);
```

L'adresse du serveur n'est plus écrite dans le code : comme dans la Suite, on la change sur l'écran de connexion
(« Adresse du serveur »). Elle est gardée avec « Se souvenir de moi » dans `parametres.json`
(`StockageParametresLocaux`, aucun secret dedans) et relue à chaque appel. `AdresseServeur` (repris de la Suite)
refuse un `http://` qui n'est pas local, et `ConnexionChiffreeHandler` bloque tout envoi en clair vers Internet.
Au lancement, si « Se souvenir de moi » était coché, `IAuthentification.RestaurerAsync` reprend la session :
en ligne avec le jeton de renouvellement, sinon hors ligne avec les droits gardés (30 jours au plus).

La synchronisation est **automatique**, comme dans la Suite (`PlanificateurSynchro`, démarré par MauiProgram) :
3 s après la connexion, 30 s après le retour du réseau, puis toutes les minutes en arrière-plan ; le bouton
« Synchroniser maintenant » passe par le même chemin (une seule synchronisation à la fois). `EtatApplication`
dit aux écrans si le poste est en ligne ; chaque passage utile est noté (`PassageSynchro`) et s'affiche dans
le panneau « Historique » de l'écran Synchronisation.

Ouvrez `ServeurExtensions.cs` : une ligne par opération acceptée, une ligne par table envoyée aux postes.
`ServiceSynchro` reçoit **toutes** les opérations et sources par injection (`IEnumerable<IGestionnaireOperation>`) :
il ne connaît aucun module en particulier. Ajouter un module ne demande donc **aucune modification** de la synchro.

---

## 7. Le site web public

`Eupfass.Web` sert le site en **rendu statique** (chaque page est du HTML simple, sans connexion SignalR
permanente) et l'API `/api/...` des postes. L'apparence est **identique au site de la Suite** : même feuille de style
(`Style.css` de `Fass.Components`, avec le thème clair/sombre de `Theme.js`), même barre du haut (`Layout/MenuSite.razor`),
même pied de page (`Layout/MainLayout.razor`), mêmes pages recopiées puis branchées sur `ServiceVitrine`. Le menu mobile
et le bouton de thème viennent de `Script.js` ; `wwwroot/site.js` ne garde que les zones du formulaire de plainte.
Les pages Offres et Transparence ne sont **pas** reprises ; « Plaintes » prend leur place dans le menu.

### Les chiffres du site (décision du 16/12/2026)

Les pages Expériences, Vérification, Paiement, Structures, Contractualisation et le bandeau de l'accueil
affichent des chiffres qui viennent de **deux sources**, fusionnées par `ReglesStatistiques.Fusionner` (Domaine/Site) :

1. **L'historique importé** (tables `Stat...`, serveur seulement) : Administration > « Chiffres du site ».
   Le poste fabrique le modèle Excel (feuilles PROJET, MISSIONS, PAIEMENTS, CONTRATS), lit le fichier rempli,
   montre les erreurs (`ReglesHistorique.Controler`), puis l'envoie **en ligne** (`/api/admin/statistiques`,
   droit `ADMIN.ImporterStatistiques`). Le serveur refait les contrôles. Un import **remplace** tout l'historique :
   on corrige le fichier et on le réimporte, sans doublon.
2. **Le calcul depuis Lite** (`CalculVitrine.Calculer`) : une facture Validée ou Payée = une mission (dossiers
   déclarés / validés+ajournés) ; une facture Payée = un paiement ; chaque contrat du socle = un contrat.
   Le projet est celui de la structure. La monnaie des montants de Lite se règle dans `Site:MonnaieLite` (CDF par défaut).

Pour une même case (projet + structure + période), **l'historique l'emporte**. Le résultat est gardé 10 minutes en
mémoire (`ServiceVitrine`) ; un import vide ce cache. Le site ne montre que des totaux, jamais un patient.
L'adresse d'une fiche projet est calculée depuis son nom : `/experiences/projet-sante-ue`.

Un formulaire en rendu statique est un vrai `<form method="post">` : Blazor remplit la propriété marquée
`[SupplyParameterFromForm(Name = "Saisie")]`. Le `Name` doit correspondre au préfixe des champs
(`@bind-Value="Saisie.Description"` produit le champ `Saisie.Description`), sinon la propriété reste vide.

---

## 8. Ajouter une action à un module : la recette

Exemple : « soumettre une mission de vérification ».

1. **Domaine** : la règle existe déjà (`ReglesMissions.RaisonRefusSoumission`). Ajoutez dans `Synchro/` un fichier
   `OperationsMissions.cs` avec la constante `SoumettreMission` et le record `DonneesSoumettreMission(Guid IdMission)`.
2. **Poste** : `Modules/Prestations/ServiceMissionsPoste.cs`, méthode `SoumettreAsync`, sur le modèle de
   `DeciderDossierAsync` (vérifier, modifier, mettre en file, enregistrer). Enregistrez le service dans `PosteExtensions`.
3. **Serveur** : `Modules/Prestations/GestionnaireSoumettreMission.cs` qui implémente `IGestionnaireOperation`.
   Enregistrez-le dans `ServeurExtensions`.
4. **Écran** : dans `Eupfass.Ui/Pages/Prestations/Missions/`, un bouton qui appelle `SoumettreAsync` et affiche la réponse.
5. **Tests** : un test de la règle, et un test « hors ligne → serveur » sur le modèle de `SynchroTests`.

Pour une nouvelle **table**, ajoutez aussi son `DbSet` dans les deux DbContext et une ligne dans chacune des
deux listes (`SourceSynchro<T>` et `AppliqueurChangement<T>`).

---

## 9. Ce qui reste volontairement simple dans le squelette

| Sujet | Dans le squelette | À faire ensuite |
| --- | --- | --- |
| Migrations | `Initiale` pour le serveur et le poste | Nouvelle migration à chaque changement de table : `dotnet ef migrations add Nom --project src/Eupfass.Serveur --output-dir Donnees/Migrations` (idem avec `src/Eupfass.Poste`) |
| Permissions sur le poste | Celles de la connexion ; mises à jour dans le profil à chaque renouvellement | Rafraîchir aussi la session ouverte |
| Ce que reçoit chaque poste | Tout (décision du 15/12/2026 : chaque poste reçoit toute la base) | Rien, sauf si le volume devient trop lourd |
| Versions | Horloge du serveur | Séquence SQL Server si plusieurs serveurs |
| Écrans | Administration complète ; Vérification, Validation et paiement (lot 3) ; pages d'attente des autres rubriques et de Présence | Reprendre et revoir les écrans de la Suite, module par module |
| Enquête et plaintes | Entités `Enquete` et `Plainte` synchronisées | Écrans, pages du site et opérations |
| Factures | Cycle complet de l'étape « bureau » | Import Excel des factures, PDF, export Excel ; étapes 2 et 3 de la Suite si besoin |
