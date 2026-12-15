# Dérive des sticks de la DualSense standard

**La première décision dépend du retour au centre.** Si le stick retrouve le même point après plusieurs relâchements, un recentrage peut conserver les très petits gestes. Si ce point dépend du côté de départ, une translation unique laissera une erreur. Et si le stick produit des sauts, une grande zone morte peut dégrader toute la visée sans supprimer les plus grands à-coups.

Cette note propose des tests et explique comment interpréter leurs résultats. Elle ne contient aucune mesure individuelle. Le [registre des sources](SOURCES.md) précise auteurs, dates, preuves et limites. Le [protocole HID](HID_PROTOCOL.md) traite des opérations sur la manette et [l’inventaire des projets](research/REPOSITORIES.md) compare les outils existants.

## 1. Distinguer quatre niveaux de correction

| Niveau | Ce qu’on peut espérer | Contrôle décisif |
|---|---|---|
| Calibration interne | Déplacer le centre enregistré, ajuster la course si elle a été mesurée. Une correction réellement enregistrée pourrait suivre la manette sur un autre système. | Relire les paramètres accessibles, fermer l’outil et remesurer le HID physique. Vérifier séparément après extinction réelle et reconnexion. |
| Profil local | Compenser les axes indépendamment et étudier une zone morte ciblée. | Comparer les mêmes rapports avant et après calcul. Une courbe dessinée dans un analyseur ne change pas les données reçues par un jeu. |
| Remappage | Fournir au jeu une sortie transformée lorsqu’une voie compatible existe déjà. | Identifier le périphérique reçu par le jeu, vérifier qu’une commande n’est pas reçue deux fois et retester les fonctions Sony. |
| Réglage du jeu | Réduire une dérive visible dans un titre en ajustant séparément les deux sticks si le jeu le permet. | Vérifier le repos et la plus petite action utile dans le titre. L’effet reste propre à ce réglage. |

[PlayStation Accessories](https://controller.dl.playstation.net/controller/lang/fr/2100004.html) réserve la personnalisation à l’Edge. La procédure de [réinitialisation Sony](https://www.playstation.com/fr-fr/support/hardware/troubleshoot-dualsense/) ne promet pas de restituer les paramètres de calibration des sticks. Le projet communautaire [DualShock Calibration GUI](https://github.com/dualshock-tools/dualshock-tools.github.io/blob/f957fccbd37ae508e2c5f7fbf272f26811a131ed/index.html#L431-L444) avertit qu’un réglage sur un stick usé peut aggraver le résultat et être difficile à annuler.

**Priorité pratique** — mesurer d’abord, puis envisager l’essai interne le plus limité dont le caractère temporaire et le retour arrière sont étayés sur la révision concernée. La calibration de course est une expérience distincte. Un historique du navigateur, un instantané des coefficients accessibles et une sauvegarde d’usine ont des portées différentes. Tout risque d’écriture persistante exige validation indépendante et autorisation explicite. Le [ticket 311](https://github.com/dualshock-tools/dualshock-tools.github.io/issues/311) décrit une proposition d’export, sans démonstration de récupération sur cette manette.

## 2. Ce que voit réellement le PC

Le rapport HID arrive après le traitement réalisé dans la manette. Le [pilote Linux](https://github.com/torvalds/linux/blob/v6.12/drivers/hid/hid-playstation.c#L207-L228) distingue les quatre positions de stick, les gâchettes et les mesures inertielles. Il n’expose aucune tension aux bornes des potentiomètres. La calibration inertielle du gyroscope et de l’accéléromètre ne permet pas de déduire le centre des sticks.

### Résolution et convention de centre

Un axe communiqué sur huit bits offre au plus 256 codes. Pour comparer des outils, garder les octets 0 à 255 et préciser la convention de normalisation. Avec la convention symétrique indicative `x = (u − 127,5) / 127,5`, le milieu tombe entre les codes 127 et 128.

| Calcul de référence | Résultat |
|---|---:|
| Un code sur un demi-axe | 0,7843 % |
| Écart absolu d’un code central 127 ou 128 | 0,3922 % |
| Rayon de la paire (127, 128) | 0,5546 % |
| Rayon de la paire (129, 128) | 1,2401 % |

Ce sont des résultats arithmétiques. Un outil prenant 128 comme zéro donnera une autre valeur. [SDL 3.2.0](https://github.com/libsdl-org/SDL/blob/release-3.2.0/src/joystick/hidapi/SDL_hidapi_ps5.c#L1297-L1304) convertit les deux codes centraux en −129 et +128 sur son échelle signée. **Un affichage proche de 0,55 % peut donc découler de la convention seule.** Inversement, « moins de 1 % » et « exactement zéro en sortie » sont des critères distincts. Pour les résultats du projet, conserver la même convention avant et après chaque comparaison.

### Flux et cadence

- Cibler la collection de jeu physique. Le nom commercial et les identifiants seuls ne permettent pas toujours de distinguer deux exemplaires ou une manette émulée. Vérifier transport, parent matériel, usage et format avant de réunir des séries.
- Suivre le flux avec [la lecture HID Windows](https://learn.microsoft.com/en-us/windows-hardware/drivers/hid/obtaining-hid-reports). Horodater à la réception avec une [horloge monotone](https://learn.microsoft.com/en-us/windows/win32/sysinfo/acquiring-high-resolution-time-stamps), garder une origine UTC et sortir le rendu de la boucle de lecture. Deux rapports contenant les mêmes axes comptent bien pour deux arrivées.
- Calculer la cadence reçue par `(N − 1) / (t_fin − t_début)` avec le temps en secondes, si `N ≥ 2` et le délai est positif. Examiner médiane, p95, p99 et maximum des intervalles. Signaler les ruptures du compteur quand le format le permet, en tenant compte du retour à zéro. Un trou d’horodatage peut venir de l’ordonnanceur ou du [tampon Windows](https://learn.microsoft.com/en-us/windows-hardware/drivers/hid/troubleshooting-hid-reports).
- Distinguer cadence de réception, fréquence de variation des valeurs, coût de calcul, retard d’un filtre et latence jusqu’au jeu. Un testeur lisant [Gamepad](https://www.w3.org/TR/2026/WD-gamepad-20261119/) à chaque image peut manquer des transitions. [WebHID](https://developer.chrome.com/docs/capabilities/hid) permet de lire des rapports avec permission. Le débit mesuré par le processus reste celui de sa propre chaîne d’acquisition.

**Exemple de retard.** À une cadence hypothétique régulière de 250 rapports par seconde, un seul rapport de retard représente 4 ms. Une médiane causale de trois valeurs peut donc coûter moins de 1 ms de calcul tout en décalant une rampe de 4 ms. En rejeu, mesurer le décalage temporel avec les horodatages de la trace. Mesurer séparément la durée du calcul sur le PC. [Wimmer, Schmid et Bockes](https://epub.uni-regensburg.de/40182/1/On_the_Latency_of_USB-Connected_Input_Devices_author_version.pdf) montrent aussi pourquoi la cadence USB seule ne détermine pas le délai d’un périphérique.

## 3. Diagnostic différentiel

Le [démontage iFixit](https://fr.ifixit.com/News/49295/pourquoi-les-joysticks-de-la-ps5-driftent-sans-perspective-damelioration-2) montre des contacts sur pistes résistives et un ressort de rappel. La [fiche Alps](https://tech.alpsalpine.com/e/products/detail/RKJXV1224005/) distingue bruit de contact et précision de retour pour une référence donnée. Une étude de [Texas Instruments](https://www.ti.com/lit/ug/slyu064/slyu064.pdf#page=16) illustre aussi de l’hystérésis mécanique avec un autre type de capteur. Ces informations motivent plusieurs hypothèses compatibles avec la même valeur HID.

| Observation répétée | Hypothèses compatibles | Ce qui permet de trancher en partie |
|---|---|---|
| Nuage compact, décentré, indépendant du retour | Centre mal réglé ou point de repos physique déplacé | Mesurer le bénéfice de la translation sur une autre session et sur les retours des huit directions. |
| Plusieurs positions finales selon le côté d’arrivée | Frottement, jeu, rappel imparfait ou relâchement inconstant | Comparer les médianes de plusieurs retours opposés, rapides et lents, à la variabilité dans chaque direction. |
| Pic bref de signe opposé juste après relâchement | Rebond du stick, mouvement de doigt ou artefact | Séparer le transitoire de la position stabilisée. Répéter en accompagnant le stick puis en le lâchant librement. |
| Sauts rares au repos ou au même endroit d’une course lente | Contact intermittent, traitement embarqué, geste involontaire ou défaut de lecture | Comparer durée en rapports, position, autres axes et continuité temporelle. Rechercher la répétition en sens inverse. |
| Centre qui change progressivement | Dérive lente, contexte d’usage ou changement des conditions de mesure | Tracer les médianes par blocs, comparer après usage, sans contact puis après reconnexion. Aucune attribution à la température sans mesure. |
| Butée courte d’un seul côté ou différente après une rotation | Amplitude asymétrique, chemin mécanique ou geste incomplet | Répéter des trajets directs et des tours dans les deux sens. Vérifier les valeurs avant toute limitation au cercle unité. |
| Dérive uniquement dans un jeu | Profil du titre, entrée doublée, autre dispositif, visée gyroscopique ou transformation logicielle | Comparer le HID physique et la commande du jeu en ne changeant qu’un facteur. Vérifier notamment quelle entrée dirige la caméra. |

**Limite géométrique utile.** Si deux retours typiques d’un stick sont éloignés de `D`, après n’importe quelle translation commune l’un des deux restera au moins à `D/2` du zéro. Sinon la somme de leurs distances au zéro serait inférieure à la distance qui les sépare. Ainsi, avec deux positions séparées de 6 points de rayon, un simple décalage laisserait au moins 3 points sur l’un des retours. Cet exemple théorique s’applique à des coordonnées de même échelle, avant gains ou zone morte. Il évite de répéter des recentrages inutiles.

## 4. Protocole proposé pour départager les hypothèses

Ces étapes décrivent une expérience, y compris les gestes à faire confirmer. Une étape sans indication sur les conditions de contact reste une observation non étiquetée.

| Série | Consigne et collecte | Utilisation |
|---|---|---|
| Repos de 30 s, 60 s puis 5 min | Manette posée sans contact sur les sticks, sans câble tirant dessus. Conserver trois captures disjointes et tout geste accidentel signalé. | Déterminer le centre sur la première, confronter les candidats à la deuxième, garder la longue en réserve pour la validation. Si elle a servi au choix, réserver une autre capture. |
| Déplacements progressifs et maintiens | Tester un stick à la fois, l’autre libre. Avancer lentement depuis le centre, tenir un petit écart volontaire, poursuivre jusqu’à une position intermédiaire puis revenir. Répéter dans les sens opposés. | Mesurer la première valeur conservée, les plateaux, inversions et pertes de commande continue. Faire préciser au joueur les moments où il a volontairement maintenu la position. |
| Butées et huit directions | Alterner trajets directs vers les quatre axes et les quatre diagonales. Faire au moins deux tours complets dans chaque sens en suivant le bord. | Séparer les extrema par signe, la couverture angulaire et la circularité. Une direction absente reste inconnue. |
| Retours rapides, lents et relâchements | Depuis chaque direction, lâcher librement puis accompagner le retour lors d’un essai distinct. Laisser environ 2 s sans contact entre essais. Viser trois répétitions par condition quand c’est possible. | Noter le pic initial, le délai de stabilisation et la médiane de la dernière seconde libre. Comparer les essais à poids égal pour qu’un arrêt long ne domine pas. |
| Après usage et reconnexion | Après plusieurs minutes d’utilisation, reprendre un repos et quelques retours. Répéter après déconnexion, reconnexion puis redémarrage lorsque possible. Séparer USB, Bluetooth et versions de firmware. | Vérifier la robustesse, l’identité de la manette et la persistance. Un redémarrage du logiciel ne prouve pas une extinction de la manette. |

Un code HID ne révèle pas l’instant où le doigt se détache. Pour les retours sans repère externe, reporter le temps depuis un franchissement défini sur la trace et le nommer explicitement. Les périodes stabilisées ne suffisent pas à mesurer le rebond. Les gestes de l’utilisateur ne fournissent pas non plus un angle mécanique de référence.

## 5. Comment choisir la correction la moins pénalisante

1. **Établir trois témoins** par stick sur les mêmes données, avec le signal brut, la seule translation du centre estimé et la zone radiale minimale seule. Ajouter ensuite translation et zone radiale, puis les autres méthodes. Une correction locale ne doit pas compter comme un nouveau relevé physique.
2. **Conserver les anomalies dans le bilan.** Décrire chaque axe par moyenne, médiane, écart-type, [MAD](https://www.itl.nist.gov/div898/software/dataplot/refman2/auxillar/mad.htm), extrêmes et évolution temporelle. Une MAD nulle est possible malgré des pics rares sur un signal quantifié. Utiliser aussi le rayon par stick, les quantiles, le maximum, le nombre d’épisodes et leur durée. Éviter de traiter des rapports successifs [corrélés](https://www.itl.nist.gov/div898/handbook/eda/section3/eda35c.htm) comme autant de répétitions indépendantes.
3. **Séparer suppression et atténuation.** Si la règle met à zéro tout rayon `r ≤ d`, le plus petit rayon unique annulant une série de repos donnée est `max(r)`, après la transformation testée. Un p99 tolère des dépassements. Si une seule pointe impose un rayon excessif, décrire la pointe et tester une méthode ciblée. Ne pas supprimer la pointe du score. Mesurer aussi la fraction des sorties exactement nulles.
4. **Comparer sur un lot réservé.** Choisir et nommer la métrique `M` avant l’essai, garder la même échelle et les mêmes périodes. Rapporter `100 × (M_avant − M_après) / M_avant` uniquement si `M_avant > 0`. Une valeur négative indique une détérioration. Le maximum, le p99 et la proportion de commandes non nulles répondent à des questions différentes.
5. **Écarter les faux gains.** Rejouer les petites rampes, maintiens, changements de sens et butées. Compter les commandes volontaires effacées ou inversées, l’amplitude restante et le temps de franchissement d’un même seuil. Ne comparer les angles que pour des vecteurs non nuls de taille suffisante. Préférer la méthode la plus simple à résultats comparables.

### Quand tester les transformations plus complexes

| Méthode | Bénéfice attendu | Critère d’échec à rechercher |
|---|---|---|
| Gains distincts par axe et par signe | Rétablir la course disponible après recentrage | Une butée jamais atteinte conduit à un gain excessif et à une saturation précoce. |
| Zone elliptique ou rayon dépendant de l’angle | Épargner les directions stables avec un bruit très orienté | Une ellipse centrée élargit aussi le côté opposé. Une table directionnelle surajustée crée des sauts entre secteurs. Vérifier la continuité sur 360° et sur des retours réservés. |
| Hystérésis logicielle | Éviter l’alternance marche/arrêt près d’un seuil | La première petite commande exige plus d’amplitude, ou une sortie reste active après retour. Tester les deux sens. |
| Médiane causale sur trois rapports | Écarter une impulsion isolée | Elle retire aussi une action d’un seul rapport. Sur une rampe strictement monotone, elle restitue le rapport précédent. Voir [Leeb et coll.](https://emsg.mit.edu/wp-content/uploads/2016/07/12_Applications-of-Real-Time-Median-Filtering-with-Fast-Digital-and-Analog-Sorters.pdf). |
| Lissage exponentiel et passe-bas | Réduire les fluctuations rapides | Avec `yₙ = αxₙ + (1 − α)yₙ₋₁` et `0 < α ≤ 1`, le retard sur une rampe régulière établie vaut `(1 − α) / α` intervalles. Un décalage constant subsiste. Un filtre [1€](https://gery.casiez.net/1euro/) adapte la coupure à la vitesse, avec un coût possible sur les gestes lents. |
| Kalman et historique | Exploiter un modèle validé de mouvement et de bruit | Une mauvaise [estimation des covariances](https://fenix.tecnico.ulisboa.pt/downloadFile/1970943312404359/kalman_intro.pdf) peut retarder les changements. L’historique ne suffit pas à reconnaître une intention. |
| Circularité et courbe non linéaire | Harmoniser la réponse en butée ou redistribuer le gain | Un écrêtage circulaire rend le graphique flatteur tout en cachant des pertes. Suivre les extrema bruts, la pente près du centre et les [retours après rotation](https://blog.hypersect.com/interpreting-analog-sticks/). |
| Adaptation en continu | Suivre un déplacement lent du centre | Une commande lente ou tenue peut devenir le nouveau zéro. N’apprendre qu’en phase de repos identifiée et comparer à un profil figé. |

### Deux contre-exemples chiffrés

- **Tenue volontaire absorbée.** Le [code d’OpenJoystickDriver](https://gitlab.com/xte/openjoystickdriver/OpenJoystickDriver/-/blob/d79346db8bc66bf2c7c3c3ecf79c94d5b51b85f4/Sources/OpenJoystickDriverKit/Device/Controller/Repair/StickAutoRecentre.swift) peut, si l’option est active, adopter une position assez stable située à moins de 10 % du centre. Une entrée constante de +5 % sur X tenue au-delà du délai satisfait les tests de stabilité. L’algorithme peut alors produire zéro, puis −5 % au relâchement jusqu’à la prochaine adaptation. C’est une déduction du code, sans exécution du projet. Son [guide](https://gitlab.com/xte/openjoystickdriver/OpenJoystickDriver/-/raw/d79346db8bc66bf2c7c3c3ecf79c94d5b51b85f4/docs/testing/software-repairs.md) signale l’absence de validation sur captures réelles pour ces corrections. Même la condition supplémentaire d’immobilité du boîtier envisagée par [Bedwell](https://patents.google.com/patent/US20230256329A1/en) peut être satisfaite lorsque la manette est posée et le stick tenu.
- **Zones mortes empilées.** Pour deux transformations radiales linéaires de type `max(0, (r − d) / (1 − d))` avec `0 ≤ d < 1`, la zone globale vaut `d₁ + (1 − d₁)d₂`. Une première couche de 3 % puis un jeu à 5 % donnent 7,85 %. Cette identité suppose le même centre, une course unitaire et aucune autre courbe. L’[anti-zone morte de Steam](https://partner.steamgames.com/doc/features/steam_controller/input_source_modes) peut, en sens inverse, amplifier la première sortie et rendre un bruit visible.

## 6. Validation réelle et limites

L’objectif en jeu est une commande stable au repos, une visée fine conservée et des déplacements complets. Contrôler le chemin natif du jeu, puis une seule transformation à la fois. [Valve](https://partner.steamgames.com/doc/features/steam_controller/steam_input_gamepad_emulation_bestpractices) décrit un mode d’émulation qui intercepte des API de jeu sous Windows. [HidHide](https://docs.nefarius.at/projects/HidHide/Simple-Setup-Guide/) peut modifier la visibilité d’une manette. Ces couches sont à inventorier sans toucher aux pilotes ou aux processus de jeu.

Enfin, refaire les mêmes contrôles hors outil après une correction interne. Vérifier séparément USB, Bluetooth, pavé tactile, gyroscope, gâchettes, retour haptique et vibrations dans un titre qui les prend effectivement en charge. Consigner ce qui manque. Une trace de repos impeccable ne suffit à démontrer ni la précision en mouvement ni la persistance.
