<p align="center">
  <img src="docs/banniere.svg" alt="Leonida Nights" width="100%">
</p>

<p align="center">
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-1a0b2e?style=for-the-badge&logo=windows&logoColor=white">
  <img alt="Licence GPL-3.0" src="https://img.shields.io/badge/licence-GPL--3.0-ff4fa3?style=for-the-badge">
  <img alt="Moteurs" src="https://img.shields.io/badge/moteurs-mandy%20%C2%B7%20victory--amd%20%C2%B7%20edupode-5b2dff?style=for-the-badge">
  <img alt="Testé sur RX 6600" src="https://img.shields.io/badge/test%C3%A9%20sur-RX%206600%208%20Go-ffb347?style=for-the-badge&logo=amd&logoColor=white">
  <img alt="Compatible NVIDIA RTX" src="https://img.shields.io/badge/compatible-NVIDIA%20RTX%20%C2%B7%20DLSS-76b900?style=for-the-badge&logo=nvidia&logoColor=white">
</p>

<p align="center">
  <b>Un seul lanceur, trois moteurs, une interface pensée comme un menu de jeu.</b><br>
  On choisit son moteur, on règle l'image, on appuie sur <kbd>Entrée</kbd>. C'est tout.
</p>

<p align="center">
  <img src="docs/capture.png" alt="Leonida Nights : page Jouer avec le moteur mandy" width="85%">
</p>

---

## Sommaire

- [Pourquoi Leonida Nights](#pourquoi-leonida-nights)
- [Les trois moteurs](#les-trois-moteurs)
- [Nos mesures](#nos-mesures)
- [Cartes NVIDIA (RTX 3050 et autres)](#cartes-nvidia-rtx-3050-et-autres)
- [Installation](#installation)
- [Utilisation](#utilisation)
- [Mettre à jour mandy](#mettre-à-jour-mandy)
- [Dépannage](#dépannage)
- [D'où vient ce code](#doù-vient-ce-code)
- [Licence](#licence)

---

## Pourquoi Leonida Nights

Les moteurs qui font tourner Leonida sur PC avancent vite, mais chacun arrive avec son propre lanceur, ses scripts et ses réglages cachés dans des variables d'environnement. Leonida Nights les rassemble :

| | |
|---|---|
| 🎮 **Une interface façon menu de jeu** | Grand titre, fond personnalisable, réglages en lignes `‹ valeur ›`, tout au clavier ou à la manette. |
| 🔀 **Trois moteurs, un bouton** | mandy, jaxe (ex victory-amd) ou edupode : on change de moteur sans toucher à un script. |
| 🛠️ **Mise à jour de mandy intégrée** | La touche <kbd>M</kbd> récupère mandy, y ajoute nos correctifs, compile et installe, en gardant l'ancienne version de côté. |
| 🔒 **Aucune mise à jour forcée** | Le lanceur ne se remplace jamais tout seul depuis Internet : il se recompile depuis ses sources. |
| 🇫🇷 **En français** | Interface, messages et documentation. |

---

## Les trois moteurs

| Moteur | Auteur | Points forts | Limites connues |
|---|---|---|---|
| **mandy** | [ProjectLeonida/mandy](https://github.com/ProjectLeonida/mandy) | Meilleure image : textures nettes, éclairage cohérent jour comme nuit. Le plus actif. AMD **et NVIDIA** (DLSS). | Limité par le processeur sur les configurations moyennes. |
| **jaxe** (ex victory-amd) | [eikkapine/jaxe](https://github.com/eikkapine/jaxe) | Fork de VIctory pour Radeon (**AMD uniquement**). FSR 3 et génération d'images : environ deux fois plus d'images affichées. | Sur les cartes 8 Go, la mémoire vidéo sature et les textures restent floues. Intérieurs sombres. |
| **edupode** | [edupode/cold-project-vi](https://github.com/edupode/cold-project-vi) | Le moteur d'origine du launcher de Julia. | Moins suivi dans ce lanceur. |

**Notre conseil :** mandy pour profiter de l'image, victory-amd si la fluidité passe avant tout et que votre carte a plus de 8 Go.

---

## Nos mesures

Mesurées en jeu le 1er décembre 2026 sur **Ryzen 5 3600 · Radeon RX 6600 8 Go · 32 Go de RAM**, à partir des journaux des moteurs.

| Configuration | Images par seconde | Images de plus de 100 ms | Image |
|---|---|---|---|
| **mandy + génération d'images FSR 3 x2** (Series S, FSR 3.1) | **15** réelles · **~30** affichées | **4,0 %** | ✅ nette · **notre réglage conseillé** |
| mandy à jour (Series S, FSR 3.1) | **13,6** en moyenne | **8,2 %** | ✅ nette |
| victory-amd, FSR 3 + génération d'images | ~14 réelles · ~28 affichées | 6 % | ⚠️ textures floues (mémoire vidéo saturée) |
| victory-amd, FSR 3 seul | ~14 | 15 % | ⚠️ textures floues |

Sur cette machine, c'est le **processeur** qui limite (près de 50 ms pour préparer chaque image), pas la carte graphique.

---

## Cartes NVIDIA (RTX 3050 et autres)

Leonida Nights détecte la carte et adapte les choix du moteur **mandy** :

| Réglage | RTX 20 et 30 (dont **RTX 3050**) | RTX 40 et 50 | Radeon |
|---|---|---|---|
| Upscaler | **DLSS** (par défaut), FSR 3.1, Aucun | **DLSS** (par défaut), FSR 3.1, Aucun | FSR 3.1, Aucun |
| Génération d'images | Aucune, **FSR 3 x2** | Aucune, FSR 3 x2, **DLSS x2** | Aucune, FSR 3 x2 |

La génération d'images DLSS n'existe que sur les RTX 40 et 50 : sur une RTX 3050, c'est **FSR 3** qui double les images affichées.

**Réglage conseillé pour une RTX 3050 8 Go** (moteur mandy) :

| Ligne | Valeur | Pourquoi |
|---|---|---|
| Console simulée | **Series S** | Le jeu calcule en 720p et DLSS l'agrandit en 1080p : le plus léger pour 8 Go |
| Upscaler | **DLSS** | Plus net que FSR sur une RTX, mêmes performances |
| Génération d'images | **FSR 3 x2** si moins de 30 images par seconde, sinon Aucune | Double la fluidité affichée ; en dessous d'environ 25 images réelles, les objets rapides peuvent baver |
| Images d'avance | **0** | Moins de latence |

**À faire une seule fois pour le DLSS :** lancez `d3d12\Get-NVIDIA-DLSS.cmd` dans le dossier de mandy (`%LOCALAPPDATA%\AmericasLauncher\sources\mandy`). Il récupère environ 70 Mo de fichiers chez NVIDIA, que personne n'a le droit de redistribuer. Sans eux, le lanceur l'indique et l'image est simplement étirée.

**Pour FSR 3 x2 :** les fichiers AMD `amd_fidelityfx_loader_dx12.dll` et `amd_fidelityfx_framegeneration_dx12.dll` doivent être dans `d3d12\amd-sdk\FidelityFX\bin` : ils viennent du [SDK FidelityFX d'AMD](https://github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK) (dossier `bin`).

> ℹ️ Le support NVIDIA du lanceur n'a pas encore été testé sur une vraie carte NVIDIA par nous : vos retours (issue GitHub) sont les bienvenus.

---

## Installation

**Pour un débutant : rien à installer à la main.**

1. Téléchargez `Leonida-Nights-vX.Y.Z.zip` dans les [Releases](https://github.com/lerapeurdu62280-debug/leonida-nights/releases/latest) et dézippez-le, par exemple dans `C:\Games\VI`.
2. Lancez `Leonida Nights.exe`. Choisissez le **dossier du jeu** (celui qui contient `game_scarlett_master.exe`, votre propre copie, version Xbox Series 1.0.2.1).
3. Moteur **mandy** → appuyez sur <kbd>Entrée</kbd> (le bouton affiche **INSTALLER MANDY**). Une fenêtre explique chaque étape et installe tout :
   - Rust et les outils de compilation C++ de Microsoft (s'ils manquent ; Windows demande une autorisation) ;
   - mandy, depuis GitHub ;
   - les fichiers DLSS de NVIDIA (cartes NVIDIA) ou Direct3D 12 récent (Windows 10) ;
   - FSR 3 d'AMD (génération d'images), vérifié par empreinte SHA-256.
4. Le lanceur enchaîne seul : compilation de mandy puis préparation des shaders (**30 min à 1 h la première fois**, sans fenêtre de jeu).
5. <kbd>Entrée</kbd> pour jouer.

> ⚠️ mandy est un projet de fans en développement, non affilié à Rockstar Games. Il faut votre propre copie du jeu. Rien n'est garanti : le jeu peut planter.

**R · Rapport :** au premier lancement, le lanceur demande une fois si vous acceptez les **rapports automatiques**. Si oui, il envoie tout seul sur ce dépôt, sans votre nom d'utilisateur Windows : votre configuration une fois, et les derniers journaux quand un moteur s'arrête avec une erreur. R permet aussi de signaler un problème ou d'envoyer son matériel à tout moment. Les envois passent par notre relais (`relay/`), qui seul détient la clé GitHub et limite les abus. Rien n'est jamais envoyé aux serveurs d'edupode.

**S · Arrêter le jeu :** pendant une partie, copie les sauvegardes puis ferme le jeu normalement (forcé seulement s'il ne répond plus après 20 secondes). Pendant le jeu, les sauvegardes sont aussi copiées toutes les 5 minutes si elles ont changé (les 15 dernières copies sont gardées, par moteur).

**Premier lancement :** tant que les shaders du moteur ne sont pas préparés, Entrée prévient d'abord (latence, saccades, parfois 1 fps pendant plusieurs minutes) et propose *Tout préparer*.

**Langue :** français ou anglais, dans le menu en bas à gauche (*langue*). Leonida Nights n'a qu'un thème : les autres thèmes de Julia montraient les options d'edupode avec tous les moteurs.

**Pour compiler le lanceur vous-même :** `launcher\build-launcher.cmd` (le compilateur C# de Windows suffit).

**jaxe** (le nouveau nom de victory-amd depuis le 01/12/2026) : rien à installer à la main. Choisissez-le puis Entrée (**INSTALLER JAXE**), ou **M** pour passer de victory-amd à jaxe ou le mettre à jour. Le lanceur télécharge la dernière release d'eikkapine, vérifie son SHA-256 et l'installe dans `C:\Games\VI\jaxe` en reprenant vos réglages et sauvegardes de victory-amd. Un ancien dossier `victory-amd` à côté de l'exe marche toujours.

---

## Utilisation

| Touche | Action |
|---|---|
| <kbd>Entrée</kbd> | **Jouer** avec le moteur et les réglages affichés |
| <kbd>↑</kbd> <kbd>↓</kbd> | Choisir une ligne de réglage |
| <kbd>←</kbd> <kbd>→</kbd> | Changer la valeur (`‹ valeur ›`) |
| <kbd>P</kbd> | **Tout préparer** pour le moteur choisi (compilation, shaders, pipelines), sans lancer la partie |
| <kbd>M</kbd> | Mettre à jour mandy (seulement avec mandy) |
| <kbd>C</kbd> | **Caches** : la taille de chaque cache, avec une notice, puis (après un avertissement) la suppression de ceux des moteurs non choisis. Jamais celui du moteur choisi ni celui du pilote |
| <kbd>Échap</kbd> | Retour |

**Chaque moteur a son propre lanceur, sans mélange :**

| | mandy | victory-amd | edupode |
|---|---|---|---|
| Onglets | Jouer · Performances · Matériel | Jouer · Performances · Matériel | Tous (Shaders, Commandes, Installation, Aide...) |
| <kbd>P</kbd> Tout préparer | Script de mandy, arrêté dès que le jeu est prêt | `VIctory.ps1 -Warm` | Page Installation |
| Sauvegardes (onglet Matériel) | Les siennes | Les siennes | Les siennes + galerie |
| Copies de sécurité | `save-backups-mandy` | `save-backups-victory-amd` | `save-backups` |
| Vérifications de la fiche | `leonida.exe` et le cache de mandy | `victory.exe` de victory-amd et son cache | VIctory |

Pour passer une partie d'un moteur à l'autre : *Exporter ma sauvegarde* avec le premier moteur choisi, changez de moteur, puis *Importer une sauvegarde*. Les sauvegardes du moteur d'arrivée sont gardées dans une copie de sécurité avant.

**Réglages proposés selon le moteur :**

- **mandy** : génération d'images (FSR 3, ou DLSS sur RTX 40/50), upscaler (DLSS sur RTX, FSR 3.1 ou aucun), console simulée (Series S ou Series X), images d'avance.
- **victory-amd** : qualité, upscaler, console simulée, génération d'images. Les réglages avancés passent par la ligne `Extra=` de `victory.ini`.

**Réglage conseillé pour victory-amd sur carte 8 Go**, qui éclaircit les ombres trop noires :

```ini
Upscaler=FSR 3
FrameGen=FSR 3 FG
Extra=VICTORY_PRESENT_PACE=1;VICTORY_AMBIENT=constant:0.35
```

---

## Mettre à jour mandy

Pour tous les joueurs, depuis la 1.0.16 : l'installation de mandy, la touche <kbd>M</kbd> et, une seule fois, le premier démarrage d'un mandy compilé sans nos correctifs passent par `Mettre-a-jour-mandy.ps1` (intégré au lanceur), qui :

1. récupère la dernière version de mandy ;
2. y fusionne nos correctifs (conflits de documentation résolus automatiquement) ;
3. compile `leonida.exe` ;
4. l'installe, **en gardant l'ancien exe de côté** (`leonida.exe.avant-maj-AAAAMMJJ-HHMM`).

Nos correctifs ajoutés par-dessus mandy (au 02/12/2026) :

| Correctif | Ce qu'il règle |
|---|---|
| [#2670](https://github.com/ProjectLeonida/mandy/pull/2670) segment aperture RDNA2 | « device lost » sur les Radeon RX 6000 |
| unjitter | l'image qui tremble quand elle est étirée à l'écran |
| #2774 dossier des pipelines | plantage au tout premier lancement |
| FSR 3.1 | redirection FidelityFX et `LEONIDA_FSR_VERSION` |

Un correctif déjà repris dans mandy est sauté. Un conflit dans le code arrête tout : rien n'est installé et l'exe en place ne change pas.

Le journal de la dernière mise à jour se trouve dans `%TEMP%\maj-mandy.log`.

> ℹ️ Rien à régler : le script compile dans `%LOCALAPPDATA%\AmericasLauncher\sources\mandy-notre`, à côté du clone de mandy (prévoir environ 2 Go). Il lui faut Rust et git, que l'installation de mandy par Leonida Nights met en place.

---

## Dépannage

<details>
<summary><b>J'appuie sur Entrée et rien ne s'affiche</b></summary>

Après une mise à jour, mandy prépare d'abord ses shaders, **sans fenêtre**, pendant plusieurs minutes (environ 8 min sur un Ryzen 5 3600). **N'appuyez pas une deuxième fois sur Entrée** : chaque appui lance une préparation de plus et elles se gênent. Les lancements suivants sont immédiats.
</details>

<details>
<summary><b>Processeur à 100 % et carte graphique à 0 %</b></summary>

C'est normal **pendant la préparation des shaders** (au premier lancement ou après une mise à jour) : c'est le processeur qui traduit les shaders, la carte attend. Si ça dure **pendant le jeu** lui-même, vérifiez que le jeu tourne sur la bonne carte (*Paramètres Windows → Affichage → Graphiques*), surtout sur un PC portable avec deux cartes. Un cas sur RTX 3050 est suivi chez mandy ([#2914](https://github.com/ProjectLeonida/mandy/issues/2914)).
</details>

<details>
<summary><b>DLSS affiché « fichiers manquants »</b></summary>

Lancez une fois `d3d12\Get-NVIDIA-DLSS.cmd` dans le dossier de mandy, puis relancez le jeu : la première fois, mandy recompile avec DLSS (environ une minute).
</details>

<details>
<summary><b>victory-amd : textures floues ou en gros pixels</b></summary>

C'est la mémoire vidéo saturée sur les cartes 8 Go : le moteur charge les textures en version réduite et ne les remet jamais en pleine qualité. Aucun réglage ne corrige ce problème pour l'instant. Il est suivi chez victory-amd (issue #101). Préférez mandy sur ces cartes.
</details>

<details>
<summary><b>victory-amd : intérieurs très sombres, rambardes noires</b></summary>

Il manque au moteur une partie de la lumière indirecte. `VICTORY_AMBIENT=constant:0.35` dans la ligne `Extra=` aide nettement en extérieur. En dessous de 0,35, les ombres redeviennent noires.
</details>

<details>
<summary><b>Le jeu tourne dans une fenêtre</b></summary>

Essayez <kbd>Alt</kbd>+<kbd>Entrée</kbd>.
</details>

---

## D'où vient ce code

Leonida Nights est une **version modifiée** du launcher de Julia, créé par **edupode** :
[edupode/cold-project-vi](https://github.com/edupode/cold-project-vi), dossier `launcher/`, version 0.3.56
(commit `8439c60c0332bcebfee0044a41fa5837e6e6c01f`). Un grand merci à lui : tout le socle vient de son travail.

**Nos modifications :**

| Fichier | Changement |
|---|---|
| `Leonida.cs`, `LeonidaShell.cs`, `Widgets.cs` | Thème « Leonida » : fenêtre façon menu de jeu, logo, textes nets |
| `Mandy.cs` | Moteur mandy |
| `VictoryAmd.cs` | Moteur jaxe / victory-amd, et son installation depuis GitHub |
| `Hardware.cs`, `Setup.cs`, `VIctoryLauncher.cs` | Choix du moteur, retrait de Belobug (dépôt disparu) |
| `Updater.cs` | Mises à jour automatiques coupées |
| `Mettre-a-jour-mandy.ps1` | Mise à jour de mandy avec nos correctifs |

**Merci aussi** aux équipes de [mandy](https://github.com/ProjectLeonida/mandy) et de [jaxe, ex victory-amd](https://github.com/eikkapine/jaxe), dont les moteurs font tout le travail.

---

## Licence

Distribué sous **GPL-3.0**, comme le projet d'origine. Voir [`LICENSE`](LICENSE).

Leonida Nights est un projet de fans, **ni affilié à Rockstar Games ni approuvé par eux**. Aucun fichier du jeu n'est inclus.

<p align="center"><sub>EI S.O.S INFO LUDO</sub></p>
