<p align="center">
  <img src="docs/banniere.svg" alt="Leonida Nights" width="100%">
</p>

<p align="center">
  <strong>Ton lanceur Windows pour LarpCity, dans une interface façon menu de jeu.</strong><br>
  Choisis ton dossier de jeu, règle l’image et lance ta partie avec Entrée.
</p>

<p align="center">
  <a href="LICENSE">GPL-3.0</a> · Windows 10/11 · Interface française · Lanceur 1.0.24
</p>

## Ce qui change

Cette version intègre **LARP / LarpCity** dans Leonida Nights. Le lanceur conserve son interface et utilise directement le moteur installé séparément. La configuration locale a été migrée vers **LarpCity 1.2.4-amd** ; le lanceur ne télécharge pas cette version automatiquement.

- **Options LARP** : console Series S/X, upscaler, netteté, génération d’images, limite de FPS, textures et budget de streaming.
- **Radeon et 2×** : choisir 2× active aussi FSR et son générateur pour éviter une combinaison qui bloque le lancement.
- **Manette PS5** : sélection du mode manette, des symboles PlayStation et des gâchettes DualSense. Leur fonctionnement dépend du moteur, de la connexion et de ses bibliothèques d’entrée.
- **Sauvegardes** : les sauvegardes et copies de sécurité suivent le dossier du moteur sélectionné.
- **Menu Argent F7** : interface Leonida Nights pour envoyer une demande au module optionnel Xbox Game Trainer d’edupode.
- **Journaux** : accès au dossier LARP et lecture des journaux actifs sans bloquer leur écriture.

**Pas de promesse de FPS :** les performances dépendent du moteur, de la scène, du processeur, du GPU et des réglages. Le mode 2× augmente les images affichées ; il ne double pas la vitesse de simulation du jeu.

## Démarrer

### 1. Préparer LarpCity

Télécharge une version adaptée à ta carte sur les [releases officielles de LarpCity](https://github.com/larpcity/larp/releases). Les versions Windows AMD portent un suffixe `-amd` et peuvent être marquées **Test**.

Extrais l’archive dans un dossier dédié. Le dossier à sélectionner dans Leonida Nights est celui qui contient **`bin\larp.exe`**.

```text
Larp\
├── bin\
│   └── larp.exe
├── data\       # sauvegardes et réglages, créés par le moteur
├── cache\      # shaders et pipelines
└── options.ini
```

LarpCity est un projet distinct. Aucun moteur, fichier de jeu, sauvegarde ou cache personnel n’est inclus dans ce dépôt. Utilise tes propres fichiers de jeu.

### 2. Installer ou compiler Leonida Nights

La [release 1.0.24](https://github.com/lerapeurdu62280-debug/leonida-nights/releases/tag/v1.0.24) fournit **Leonida-Nights.exe**, prêt à lancer, et une archive portable. Place l’exécutable dans ton dossier habituel ; conserve ton éventuel `fond.png`. Le moteur LarpCity reste à installer séparément.

Pour compiler les sources toi-même, le compilateur C# du .NET Framework fourni avec Windows suffit ; aucun SDK Rust n’est nécessaire pour compiler **le lanceur**.

Depuis une invite de commandes à la racine du dépôt :

```bat
launcher\build-launcher.cmd
```

Le résultat est `Leonida Nights.exe` à la racine du dépôt. Pour choisir une autre destination :

```bat
launcher\build-launcher.cmd "C:\Mon dossier\Leonida Nights.exe"
```

Tu peux placer ton propre `fond.png` à côté de l’exécutable pour personnaliser le fond. Ce fichier est ignoré par Git.

### 3. Choisir les dossiers

1. Ouvre **Leonida Nights.exe**.
2. Dans **Options LARP** (`P`), clique sur **Dossier LARP…** et sélectionne le dossier contenant `bin\larp.exe`.
3. Choisis ton dossier de jeu, celui qui contient `game_scarlett_master.exe`.
4. Ajuste les options puis enregistre.
5. Appuie sur **Entrée** pour démarrer.

Les nouvelles installations choisissent LARP par défaut. Les anciens choix de moteur explicitement enregistrés restent reconnus pour compatibilité ; cette documentation décrit le parcours LARP.

## Commandes utiles

| Touche | Action dans la page Jouer |
|---|---|
| **Entrée** | Lancer le jeu |
| **P** | Ouvrir les options LARP, jeu fermé |
| **F7** | Ouvrir le menu Argent |
| **S** | Demander l’arrêt du jeu |
| **R** | Ouvrir les outils de rapport |
| **Échap** | Quitter le lanceur |

**F10 en jeu** ouvre les réglages de LarpCity. Pour revenir au lanceur sans quitter le jeu, utilise **Alt+Tab**. Les options historiques d’autres moteurs peuvent encore apparaître dans certaines pages ; elles ne sont pas appliquées au lancement LARP.

## Image et génération d’images

Pour une Radeon, commence avec **Upscaler : FSR**, puis choisis la qualité selon ta carte. Compare la netteté et les performances sur une même scène avant d’ajouter d’autres changements.

Dans les options du lanceur, **Génération d’images : 2×** sélectionne automatiquement FSR et le générateur FSR sur Radeon. Si tu désactives ensuite l’upscaler, le lancement rétablit l’upscaler nécessaire au mode 2×.

La génération d’images peut améliorer la fluidité visuelle, mais elle ne supprime pas les ralentissements de compilation, les limites du processeur ou les problèmes de mémoire. À faible fréquence réelle, des saccades et des artefacts peuvent rester visibles.

## Manette PS5

Dans **Options LARP** :

| Option | Valeur pour une DualSense |
|---|---|
| Mode de contrôle | `pad` |
| Boutons affichés | `playstation` |
| Gâchettes DualSense | `1` ou `auto` |

Si la manette n’est pas détectée, vérifie d’abord sa connexion dans Windows puis les journaux du moteur. La présence de SDL3 peut modifier le chemin d’entrée et les effets disponibles : suis les indications de la version de LarpCity utilisée. Leonida Nights ne fournit pas de pilote ni de remappeur de manette.

## Menu Argent

Le menu F7 est une **interface personnalisée**. L’application de l’argent repose sur **[Xbox Game Trainer, par edupode](https://github.com/edupode/Xbox-game-trainer)**, distribué séparément. Le menu n’est pas fonctionnel sans un module compatible chargé par LARP.

1. Installe le module compatible selon sa documentation ; l’intégration locale utilise `mods\victory_cheats.dll` dans le dossier LARP.
2. Lance le jeu **depuis Leonida Nights** et charge ta partie.
3. Reviens au lanceur avec **Alt+Tab**, puis appuie sur **F7**.
4. Choisis une somme et clique sur **Ajouter l’argent**.
5. Vérifie le résultat en jeu, puis sauvegarde pour le conserver.

Le montant demandé est compris entre **1 et 50 000 000**. « Demande envoyée » indique l’envoi de la commande, pas la confirmation du nouveau solde. Le module doit reconnaître la version du jeu et être prêt.

**Le compteur à l’écran peut rester ancien.** Lors des essais locaux, le journal du module confirmait une augmentation de l’inventaire avant l’actualisation du HUD. Un achat ou le rechargement d’une sauvegarde peut actualiser le compteur. Vérifie avant de répéter l’ajout pour éviter de cumuler les demandes.

## Mettre LarpCity à jour sans perdre sa progression

1. Ferme le jeu et garde ton ancien dossier LARP.
2. Extrais la nouvelle version dans **un autre dossier**.
3. Utilise l’outil de migration fourni par cette version et choisis **Copy** pour conserver les données dans l’ancien dossier. Vérifie le transfert de `data\`, des réglages, des contrôles et des modules nécessaires.
4. Dans Leonida Nights, ouvre **Options LARP → Dossier LARP…** et sélectionne le nouveau dossier.
5. Ferme puis rouvre le lanceur avant le prochain essai.

**Copier le cache ne garantit pas sa réutilisation.** Consulte la ligne **Shader Cache Impact** du `BUILD.txt` : `FULL` signifie qu’une reconstruction est attendue. LarpCity **1.2.4-amd annonce FULL par rapport à 1.2.3-amd.2**. Laisse la préparation se terminer ; aucune durée n’est garantie sur ta machine.

Pour revenir en arrière, sélectionne l’ancien dossier. Si tu as progressé entre-temps dans la nouvelle version, copie d’abord ses sauvegardes de côté : l’ancien dossier contient encore la progression au moment de la migration.

## Dépannage

| Symptôme | À vérifier |
|---|---|
| Entrée ne lance rien | Jeu déjà ouvert ou préparation en cours, dossier LARP, dossier du jeu et messages d’activité du lanceur. |
| 2× empêche le démarrage | Utiliser cette version du lanceur ; vérifier FSR et le générateur FSR sur Radeon. |
| Premier lancement très long | Regarder la progression des pipelines et le `BUILD.txt` ; une mise à jour peut imposer une reconstruction. |
| Argent inchangé à l’écran | Module chargé, partie chargée, journal du trainer et actualisation du compteur. Ne pas répéter à l’aveugle. |
| Fermeture avec « device removed » | Conserver le journal et le code exact ; le code seul ne prouve pas une cause unique. |
| Manette non reconnue | Connexion Windows, réglages `pad` et chemin d’entrée utilisé par cette version du moteur. |

Les journaux LARP sont accessibles dans **Options LARP → Journaux LARP**, sous `logs\` dans le dossier sélectionné. Les réglages du lanceur sont conservés dans `%LOCALAPPDATA%\VIctory\launcher.ini` pour compatibilité avec sa base d’origine.

## Sources et validation

- [`launcher/Larp.cs`](launcher/Larp.cs) : options, construction de la commande de lancement et menu Argent.
- [`launcher/LeonidaShell.cs`](launcher/LeonidaShell.cs) : interface et raccourcis.
- [`launcher/Saves.cs`](launcher/Saves.cs) : sauvegardes et copies de sécurité.
- [`tests/`](tests/) : contrôles d’intégration et du protocole du menu Argent.

Pour lancer les contrôles depuis PowerShell :

```powershell
.\tests\run-tests.ps1
```

Les contrôles utilisent des fichiers de test et la réflexion .NET, sans lancer le jeu. **Donne toujours un dossier moteur de test isolé à `TestLarp`** : il y écrit des réglages. Les tests de cohérence ne prouvent pas les performances ni la compatibilité en jeu de chaque version du moteur.

## Crédits et licence

Leonida Nights est une **version modifiée du lanceur d’edupode**, issue de [cold-project-vi](https://github.com/edupode/cold-project-vi), historiquement appelé lanceur de Julia. La base initiale documentée est la version 0.3.56, commit `8439c60c0332bcebfee0044a41fa5837e6e6c01f`.

Merci aux auteurs de **LARP / LarpCity**, à **CNF** pour la base d’origine du moteur, à **edupode** pour le lanceur et Xbox Game Trainer, ainsi qu’aux projets Mandy et jaxe utilisés dans les versions précédentes. Le code historique de ces intégrations reste présent ; il n’est plus le parcours principal présenté ici.

Distribué sous **GPL-3.0**. Voir [`LICENSE`](LICENSE). Leonida Nights est un projet de fans, ni affilié à Rockstar Games ni approuvé par eux.

<p align="center"><sub>EI S.O.S INFO LUDO</sub></p>
