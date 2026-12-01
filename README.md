# Leonida Nights

Un lanceur Windows pour Leonida, avec un habillage façon menu de jeu et trois moteurs au choix :

- **mandy** ([ProjectLeonida/mandy](https://github.com/ProjectLeonida/mandy)) — la meilleure image ;
- **victory-amd** ([eikkapine/victory-amd](https://github.com/eikkapine/victory-amd)) — le fork de VIctory pour cartes Radeon ;
- **edupode** — le moteur d'origine du launcher de Julia.

Raccourcis : `Entrée` jouer, `P` paramètres, `M` mettre à jour mandy, `Échap` retour.

## D'où vient ce code

Leonida Nights est une **version modifiée** du launcher de Julia, par **edupode** :
[edupode/cold-project-vi](https://github.com/edupode/cold-project-vi), dossier `launcher/`,
au commit `8439c60c0332bcebfee0044a41fa5837e6e6c01f` (version 0.3.56). Merci à lui.

Ce qui a changé par rapport à l'original :

- nouveau thème « Leonida » (fenêtre façon menu de jeu, logo, textes nets) : `Leonida.cs`, `LeonidaShell.cs`, `Widgets.cs` ;
- moteurs **mandy** (`Mandy.cs`) et **victory-amd** (`VictoryAmd.cs`) ajoutés ;
- moteur Belobug retiré (son dépôt n'existe plus) ;
- mises à jour automatiques depuis GitHub coupées : le lanceur se recompile depuis ses sources ;
- script `Mettre-a-jour-mandy.ps1` : récupère mandy, y applique nos correctifs, le compile et l'installe.

## Compiler

Windows avec .NET Framework 4 (le compilateur `csc.exe` est fourni avec Windows) :

```
launcher\build-launcher.cmd
```

Image de fond : placez votre propre capture du jeu dans `Notre lanceur\fond.png` (aucune n'est fournie).

## Licence

GPL-3.0, comme l'original (voir `LICENSE`). Ce projet n'est ni affilié à Rockstar Games ni approuvé par eux.

---

EI S.O.S INFO LUDO
