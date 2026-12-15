<div align="center">

<img src="assets/logo.svg" width="96" height="96" alt="Logo DualSense Drift Lab">

# DualSense Drift Lab

**Mesurer le drift de sa DualSense à 250 Hz, comprendre *pourquoi* elle dérive, et la corriger avec des données plutôt qu'au hasard.**

[🇬🇧 English](README.md)

<img src="assets/drift-before-after.svg" width="820" alt="Stick gauche : 21,6 % avant, 0,6 % après recentrage">

</div>

## L'histoire

Dans tous les jeux PC (The Last of Us I et II, GTA V, Rocket League), le personnage partait **tout seul vers la droite**. Plutôt que d'augmenter la zone morte, le laboratoire a d'abord mesuré.

1. **Rapports USB bruts, 97 500 échantillons au repos.** L'axe X du stick gauche restait à **155** au lieu de **127,5**, soit environ 22 % de course. Le signal était presque immobile : c'est un décalage fixe, pas du bruit d'usure.
2. **Le décalage est stocké dans la manette.** Il revient identique après une extinction complète. Le centre X gauche enregistré vaut **1522**, alors que le milieu de ses propres bornes est **2033**. Un ancien outil de calibration avait mémorisé un mauvais centre.
3. **Essai en RAM d'abord**, sans rien enregistrer : la déviation au repos est passée de **21,7 % à 0,55 %**.
4. **Validation par parcours guidé.** Huit directions, retours rapides et lents, et **R1** pressé une fois les pouces retirés, pour ne jamais compter ses propres doigts comme du drift.
5. **Seulement ensuite, sauvegarde permanente**, en un seul cycle protégé, avec une copie des valeurs d'origine. Après une extinction complète, les 12 valeurs relues sont identiques : **la correction tient**.

<div align="center">
<img src="assets/stick-map.svg" width="820" alt="Position de repos du stick gauche, avant et après">
</div>

| Stick gauche, écart au centre | Avant | Après |
|---|---:|---:|
| Manette posée | 21,6 % | **0,6 %** |
| 30 s de repos après 3 min d'utilisation | 19,8 % | **2,8 %** |
| 16 retours confirmés par R1 (RMS) | 20,3 % | **2,0 %** |
| Au repos après sauvegarde **et extinction complète** | 21,6 % | **1,7 %** |

**Ce que ça ne corrige pas :** la position de repos varie encore un peu selon la direction du relâchement (±3 unités), et de brèves pointes subsistent. C'est mécanique, et aucune calibration ne peut l'effacer.

## Démarrage rapide

Il faut Windows 10/11, une DualSense branchée **en USB** et Python 3. Il n'y a rien à installer : `build.cmd` utilise le compilateur C# fourni avec Windows.

```bat
cd DualSense-Drift-Lab
build.cmd
bin\Recorder.exe probe
bin\Recorder.exe rest
bin\Parcours.exe
python src\analyze.py captures\<capture>.csv
```

Les outils d'écriture (`CenterTrial`, `FlashCenter`) sont **volontairement verrouillés sur la manette mesurée**. Ils servent d'étude de cas documentée, pas de correcteur en un clic. Voir [la section sécurité](README.md#%EF%B8%8F-safety-first) et la documentation détaillée dans [`DualSense-Drift-Lab/`](DualSense-Drift-Lab).

*DualSense et PlayStation sont des marques de Sony Interactive Entertainment. Projet non affilié à Sony.* Licence [MIT](LICENSE).
