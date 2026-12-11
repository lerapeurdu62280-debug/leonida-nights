<p align="center">
  <img src="docs/banniere.svg" alt="Leonida Nights" width="100%">
</p>

<p align="center">
  <strong>Le lanceur Windows de LarpCity pour cartes NVIDIA et AMD.</strong><br>
  Il installe le moteur, règle l'image, surveille la machine en direct, pilote le ventilateur et diagnostique les lenteurs.<br>
  Une interface façon menu de jeu. <kbd>Entrée</kbd> pour jouer.
</p>

<p align="center">
  <a href="https://github.com/lerapeurdu62280-debug/leonida-nights/releases/latest"><img alt="Dernière version" src="https://img.shields.io/github/v/release/lerapeurdu62280-debug/leonida-nights?style=for-the-badge&color=ff4fa3&labelColor=1a0b2e&label=version"></a>
  <img alt="Windows 10 / 11" src="https://img.shields.io/badge/Windows-10%20%2F%2011-ffb347?style=for-the-badge&labelColor=1a0b2e">
  <img alt="NVIDIA et AMD" src="https://img.shields.io/badge/GPU-NVIDIA%20%C2%B7%20AMD-8a6bff?style=for-the-badge&labelColor=1a0b2e">
  <a href="LICENSE"><img alt="GPL-3.0" src="https://img.shields.io/badge/licence-GPL--3.0-38e8c6?style=for-the-badge&labelColor=1a0b2e"></a>
</p>

<p align="center">
  <a href="#-installation-en-3-minutes">Installation</a> ·
  <a href="#-le-tableau-de-bord">Tableau de bord</a> ·
  <a href="#-ventilation-sans-msi-afterburner">Ventilation</a> ·
  <a href="#-pipelines-de-shaders">Pipelines</a> ·
  <a href="#-diagnostic-des-fps">Diagnostic</a> ·
  <a href="#-boîte-à-outils">Outils</a> ·
  <a href="#-dépannage">Dépannage</a>
</p>

---

## ✦ L'essentiel

| | |
|---|---|
| **🎮 Jouer sans friction** | Choisis ton dossier de jeu, règle l'upscaler, la génération d'images, la limite de FPS et le budget de streaming, puis lance. Les réglages adaptés à ta carte sont proposés d'emblée. |
| **📦 Le moteur, installé pour toi** | Leonida Nights télécharge le moteur officiel [LarpCity](https://github.com/larpcity/larp/releases) qui convient à ta carte (build NVIDIA ou AMD), vérifie l'archive et la met à jour. Tes sauvegardes, réglages et caches ne sont jamais touchés. |
| **📊 Un tableau de bord vivant** | Processeur, carte, mémoire vidéo, RAM, température et puissance en tuiles néon sur l'accueil, et en jauges dans le jeu (<kbd>F4</kbd> pour les masquer). |
| **🌀 Ventilation intégrée** | Cinq modes pour le ventilateur de ta carte, avec garde-fous. Plus besoin d'ouvrir MSI Afterburner. |
| **🧪 Pipelines sous contrôle** | Préparation des pipelines de shaders avec notification « prêt », et avertissement avant de jouer s'il en reste à fabriquer. |
| **🔎 Diagnostic des lenteurs** | Test de 2 minutes, recherche de la cause des FPS bas, rapport de performances détaillé (envoi uniquement si tu l'acceptes). |
| **🧰 Une boîte à outils** | Vérification et installation des DLL nécessaires, compilateur de shaders, installation de logiciels utiles par winget. |

> **Pas de promesse de FPS.** Les performances dépendent du moteur, de la scène, du processeur, de la carte et des réglages. Leonida Nights règle, mesure et explique ; il ne change pas ce que le moteur peut faire. À titre de repère, les développeurs de LarpCity mesurent environ 20 à 22 FPS de médiane sur une RTX 3070 Ti en conduite.

---

## ✦ Installation en 3 minutes

1. **Télécharge** `Leonida-Nights.exe` sur la [page des releases](https://github.com/lerapeurdu62280-debug/leonida-nights/releases/latest) et place-le dans le dossier de ton choix. Il se met ensuite à jour tout seul (mises à jour signées et vérifiées).
2. **Ouvre-le**, puis laisse-lui installer le moteur : le bouton d'installation choisit le bon build pour ta carte. Dans **Outils → Version de LARP à installer**, tu règles le canal :
   - *La plus récente* (candidates comprises), par défaut ;
   - *Stable seulement*.
3. **Indique ton dossier de jeu**, celui qui contient `game_scarlett_master.exe`, puis appuie sur <kbd>Entrée</kbd>.

Le premier démarrage d'un nouveau moteur construit les shaders et les pipelines : c'est long, une seule fois (voir [Pipelines](#-pipelines-de-shaders)).

> Leonida Nights ne fournit aucun fichier de jeu. Utilise les tiens. LarpCity est un projet distinct, installé à côté.

### Commandes de la page Jouer

| Touche | Action |
|---|---|
| <kbd>Entrée</kbd> | Lancer le jeu |
| <kbd>P</kbd> | Options LARP (jeu fermé) |
| <kbd>F7</kbd> | Menu Argent |
| <kbd>S</kbd> | Demander l'arrêt du jeu |
| <kbd>R</kbd> | Outils de rapport |
| <kbd>Échap</kbd> | Quitter le lanceur |
| <kbd>F4</kbd> (en jeu) | Afficher / masquer les jauges néon |
| <kbd>F10</kbd> (en jeu) | Menu de réglages de LarpCity |

---

## ✦ Le tableau de bord

Sur l'accueil, des **tuiles de verre** affichent des mesures réelles, rafraîchies toutes les 2 secondes : charge du processeur, charge de la carte, mémoire vidéo, RAM, et sur NVIDIA température et puissance. Chaque tuile a son anneau néon et son historique.

En jeu, les mêmes mesures s'affichent en **jauges colorées** par-dessus l'image, sans capturer la souris. La touche <kbd>F4</kbd> les masque ; si le jeu l'utilise déjà, le lanceur prend la première touche libre parmi <kbd>F6</kbd>, <kbd>F8</kbd> et <kbd>F12</kbd>. Menu **Outils → Jauges néon dans le jeu**.

---

## ✦ Ventilation, sans MSI Afterburner

**Outils → Ventilation de la carte graphique…** affiche la carte, sa température et son ventilateur, et propose cinq modes.

<p align="center">
  <img src="docs/ventilation.svg" alt="Courbes de ventilation des modes Silencieux, Équilibré, Performance et Maximum" width="760">
</p>

| Mode | Principe |
|---|---|
| **Automatique** | Le pilote décide, comme d'origine. |
| **Silencieux** | 30 % à 40 °C, 100 % dès 80 °C. |
| **Équilibré** | 35 % à 40 °C, 100 % dès 78 °C. |
| **Performance** | 50 % à 40 °C, 100 % dès 78 °C. |
| **Maximum** | 100 % tout le temps. |

**Garde-fous, toujours actifs :** jamais sous 30 %, au moins 90 % dès 80 °C, retour au mode automatique si le réglage échoue, et à la fermeture du lanceur sur NVIDIA.

| Carte | Fonctionnement |
|---|---|
| **NVIDIA** | Le lanceur lit la température et règle le ventilateur toutes les 3 secondes (NVAPI). Le pilote exige en général les droits administrateur : en cas de refus, le lanceur le dit avec les codes du pilote et propose de se relancer en administrateur. Fonction **expérimentale**. |
| **AMD Radeon RX 5000 et plus** | Le lanceur écrit la courbe du mode dans la carte (Overdrive 8), qui la suit seule. La courbe d'origine est rétablie en mode Automatique. Vérifié sur une RX 6600. |
| **Radeon plus anciennes** | Réglage direct du pourcentage (Overdrive 5) quand la carte le permet. |

Si ta carte ne laisse pas le lanceur régler son ventilateur, la fenêtre l'indique et ne modifie rien.

---

## ✦ Pipelines de shaders

Le moteur traduit les shaders puis fabrique des pipelines. Tant qu'il en reste, le processeur est occupé et les FPS sont faussés.

- **Préparer les pipelines** (menu Outils) lance la préparation, suit sa progression et **te prévient quand c'est prêt**.
- **Avant de jouer**, si la dernière partie s'est arrêtée avec des pipelines encore en fabrication, le lanceur t'avertit. Tu peux jouer quand même ou annuler.
- Chaque mise à jour du moteur indique son **impact sur le cache** (`BUILD.txt`) : *FULL* veut dire reconstruction, une fois. Garde ton dossier `cache\`, il est remplacé automatiquement.

---

## ✦ Diagnostic des FPS

- **Test de 2 minutes** : mesure puis règle.
- **Chercher la cause des FPS bas** : deux mesures comparées.
- **Trouver quels effets ralentissent** : jeu lancé et immobile, le lanceur coupe un groupe d'effets à la fois (lancer de rayons, reflets, éclairage global, volumétrique, eau, particules, ombres), mesure le gain et remet tes réglages d'origine, même si le jeu se ferme.
- **Rapport de performances** : analyse du journal du jeu, mesures de la machine (processeur, mémoire, disque, carte) et vérifications (Resizable BAR, vitesse de la RAM, DLL, pilote).

**Confidentialité.** Aucun envoi sans ton accord. Le rapport contient le matériel, l'analyse des mesures et l'activité du lanceur ; les chemins de dossiers ne sont pas envoyés et seuls quelques programmes connus (Afterburner, Discord, etc.) sont nommés, jamais les autres.

---

## ✦ Boîte à outils

| Outil | À quoi ça sert |
|---|---|
| **Vérifier / installer les DLL nécessaires** | Détecte les DLL du moteur, de DLSS, de Streamline et de FSR manquantes, le runtime Visual C++ et les fichiers bloqués par Windows, puis répare. |
| **Compilateur de shaders** | Installe le Vulkan SDK (glslc et DXC) et compile un shader depuis le lanceur. |
| **Logiciels (winget)** | Fenêtre séparée pour installer ou mettre à jour des logiciels utiles, avec vérification de ce qui est déjà présent. |
| **Vérifier l'installation de LARP** | Contrôle le moteur sans toucher aux sauvegardes. |
| **Sauvegardes** | Copies de sécurité avant chaque partie, restauration et export. |

---

## ✦ Image, manette, argent

<details>
<summary><strong>Image et génération d'images</strong></summary>

Sur Radeon, commence avec **Upscaler : FSR**. Choisir **Génération d'images : 2×** active aussi FSR et son générateur pour éviter une combinaison qui bloque le lancement. La génération d'images améliore la fluidité visuelle ; elle ne supprime ni les ralentissements de compilation, ni les limites du processeur, ni les problèmes de mémoire. Si tu actives la génération d'images avec une résolution de sortie plus grande que ton écran, les images générées coûtent des FPS : règle `LARP_RESOLUTION` sur la taille de ta fenêtre.
</details>

<details>
<summary><strong>Manette PS5</strong></summary>

Dans **Options LARP** : mode de contrôle `pad`, boutons affichés `playstation`, gâchettes DualSense `1` ou `auto`. Si la manette n'est pas détectée, vérifie sa connexion dans Windows, puis la présence de `bin\SDL3.dll` (Outils → Vérifier / installer les DLL) et les journaux du moteur.
</details>

<details>
<summary><strong>Menu Argent (<kbd>F7</kbd>)</strong></summary>

Interface personnalisée : l'application de l'argent repose sur le module **[Xbox Game Trainer d'edupode](https://github.com/edupode/Xbox-game-trainer)**, distribué séparément. Sans module compatible chargé par LARP, le menu ne fait rien.

1. Installe le module (`mods\victory_cheats.dll` dans le dossier LARP).
2. Lance le jeu depuis Leonida Nights et charge ta partie.
3. <kbd>Alt</kbd>+<kbd>Tab</kbd> vers le lanceur, <kbd>F7</kbd>, choisis une somme (de 1 à 50 000 000) et valide.

« Demande envoyée » confirme l'envoi, pas le nouveau solde : le compteur à l'écran peut se mettre à jour plus tard. Ne répète pas à l'aveugle.
</details>

---

## ✦ Mettre LarpCity à jour sans perdre sa progression

Le lanceur le fait pour toi (bouton d'installation, canal au choix) et garde `data\`, `cache\`, `mods\`, `logs\`, `options.ini` et `controls.ini`. Pour le faire à la main : extrais la nouvelle version dans un autre dossier, migre avec l'outil fourni en choisissant **Copy**, puis sélectionne le nouveau dossier. Pour revenir en arrière, sélectionne l'ancien.

---

## ✦ Dépannage

| Symptôme | À vérifier |
|---|---|
| <kbd>Entrée</kbd> ne lance rien | Jeu déjà ouvert ou préparation en cours, dossier LARP, dossier du jeu, messages d'activité du lanceur. |
| Premier lancement très long | Progression des pipelines, `BUILD.txt` : une mise à jour peut imposer une reconstruction. |
| FPS bas, carte à 99 % | Pipelines terminés ? RAM à sa vitesse annoncée (XMP/EXPO) ? Resizable BAR actif ? Overlays fermés ? Lance « Chercher la cause des FPS bas ». |
| Fermeture avec « device removed » | Conserver le journal et le code exact ; le code seul ne prouve pas une cause unique. |
| Manette non reconnue | Connexion Windows, réglages `pad`, `bin\SDL3.dll`. |
| Ventilation refusée | Lire le message (codes du pilote) ; sur NVIDIA, accepter la relance en administrateur. |

Les journaux sont dans **Options LARP → Journaux LARP** (`logs\` du dossier moteur). Les réglages du lanceur sont dans `%LOCALAPPDATA%\VIctory\launcher.ini`.

---

## ✦ Compiler et tester

Le compilateur C# du .NET Framework fourni avec Windows suffit ; aucun SDK Rust n'est nécessaire pour le **lanceur**.

```bat
launcher\build-launcher.cmd
launcher\build-launcher.cmd "C:\Mon dossier\Leonida Nights.exe"
```

```powershell
.\tests\run-tests.ps1
```

Les contrôles utilisent des fichiers de test et la réflexion .NET, sans lancer le jeu. Ils ne prouvent ni les performances, ni la compatibilité en jeu de chaque version du moteur. Pour personnaliser le fond, place un `fond.png` à côté de l'exécutable (ignoré par Git).

Fichiers clés : [`launcher/Larp.cs`](launcher/Larp.cs) (options et lancement), [`launcher/LeonidaShell.cs`](launcher/LeonidaShell.cs) (interface), [`launcher/Fans.cs`](launcher/Fans.cs) (ventilation), [`launcher/LiveTiles.cs`](launcher/LiveTiles.cs) (tuiles et pipelines), [`launcher/OverlayHud.cs`](launcher/OverlayHud.cs) (jauges), [`launcher/Dlls.cs`](launcher/Dlls.cs) (DLL), [`tests/`](tests/).

---

## ✦ Crédits et licence

Leonida Nights est une **version modifiée du lanceur d'edupode**, issue de [cold-project-vi](https://github.com/edupode/cold-project-vi), historiquement le lanceur de Julia (base 0.3.56, commit `8439c60c0332bcebfee0044a41fa5837e6e6c01f`).

Merci aux auteurs de **LARP / LarpCity**, à **CNF** pour la base d'origine du moteur, à **edupode** pour le lanceur et Xbox Game Trainer, aux projets Mandy et jaxe des versions précédentes, à **worldsmith by worldsmithh** (WorldSmithTrainerVI) pour la méthode de levée des plafonds de 20 000 $ du mod Leonida Menu, à **GhostX** et **Kerosene** pour les adresses du jeu (argent, armure, véhicules), et aux projets publics dont les interfaces ont servi de référence pour la ventilation (LibreHardwareMonitor, TempMonitor).

Distribué sous **GPL-3.0**, voir [`LICENSE`](LICENSE). Leonida Nights est un projet de fans, ni affilié à Rockstar Games ni approuvé par eux.

<p align="center"><sub>EI S.O.S INFO LUDO</sub></p>
