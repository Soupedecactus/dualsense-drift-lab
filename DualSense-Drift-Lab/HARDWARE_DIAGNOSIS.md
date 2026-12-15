# Diagnostic de la manette

Les mesures ont été effectuées sous Windows le 15 décembre 2026. La dérive constatée par le propriétaire dans The Last of Us I et II, GTA et Rocket League se manifeste déjà sur l'axe de déplacement gauche à la sortie USB. Aucun de ces jeux n'a besoin de tourner pour reproduire le décalage. Le propriétaire a confirmé avoir utilisé un outil de calibration interne auparavant. La date de cette intervention et son rôle précis sont inconnus.

## Identification

| Champ | Mesure ou observation |
|---|---|
| Modèle | Sony DualSense standard, VID 054C, PID 0CE6. La DualSense Edge a un autre identifiant. |
| Bus et interface | USB composite, audio MI_00, HID jeu MI_03, usage 0001:0005, services usbccgp et HidUsb. Pas de sélection par nom commercial. |
| Révision USB | 0100, distincte du micrologiciel |
| Capacités Windows | 64 octets d'entrée, 48 de sortie, 64 pour les features. Les 48 octets sont déclarés localement. Le pilote Linux construit aussi un conteneur USB de sortie de 63 octets. Aucun rapport de sortie envoyé par le laboratoire. |
| GET 0x20 | HW 00000513, carte probablement BDM-030 selon la [table communautaire](https://github.com/dualshock-tools/dualshock-tools.github.io/blob/f957fccbd37ae508e2c5f7fbf272f26811a131ed/js/controllers/ds5-controller.js#L953-L967), sans ouverture de la manette |
| Versions | Firmware 0110002A, mise à jour 0630, compilation du 4 juillet 2025 à 10 h 10 min 32 s selon le périphérique |
| Alimentation | Le statut 0x28 a été observé en filaire, état de charge complète selon le décodeur du pilote. Il ne donne pas une capacité réelle mesurée. |
| Couche Windows | HidHide 1.2.128 et ViGEmBus 1.22.0 installés et actifs. Client HidHide CLI signé 1.2.122.0, masquage et inversion désactivés, 0CE6 absent de la liste des périphériques cachés au contrôle. |
| Remappage | Aucun logiciel de remappage actif repéré aux contrôles initiaux. Aucun profil existant modifié. |

## Valeurs internes

Les paramètres ont été lus trois fois avec vérifications alternées de la mémoire, puis conservés localement. Le verrou était actif. Aucun identifiant unique n'est stocké. Les nombres sont les valeurs internes fournies par le canal de réglage, sans correspondance électrique vérifiée. Le milieu arithmétique des bornes sert d'indice. Ce n'est pas une cible automatique.

| Axe | Borne basse | Borne haute | Milieu | Centre initial | Centre pendant l'essai | Variation |
|---|---:|---:|---:|---:|---:|---:|
| LX | 377 | 3689 | 2033 | 1522 | 1964 | +442 |
| LY | 476 | 3625 | 2050,5 | 2014 | 2048 | +34 |
| RX | 252 | 3646 | 1949 | 1979 | 1983 | +4 |
| RY | 482 | 3650 | 2066 | 2115 | 2130 | +15 |

La variation du seul centre LX est très supérieure à celles des autres axes. Toutes les bornes ont été conservées. Les 12 valeurs initiales ont été retrouvées après 41,5 secondes hors USB et un voyant éteint confirmé par le propriétaire, **avant** l'essai. Cette vérification établit que le mauvais centrage initial n'était pas limité à un logiciel en cours d'exécution sur le PC.

## Interprétation

- Une composante fixe explique l'essentiel du mouvement vers la droite. Une erreur de calibration interne antérieure est plausible. Le recentrage a immédiatement changé la sortie USB sans toucher aux jeux. Un déplacement durable du point d'équilibre du mécanisme reste une autre explication possible du décalage entre le réglage et le signal.
- Après les mouvements, le centre dépend de la direction d'approche. Deux positions physiques différentes peuvent sortir le même code. La mesure ne sépare ni le jeu mécanique, ni les contacts électriques, ni le geste de l'utilisateur.
- Des à-coups brefs persistent. En traversée horizontale après recalage, LX est passé de 136 à 124 puis 135 en environ 8 ms. Le compteur de séquence n'a pas sauté. Le signal est compatible avec du bruit de contact localisé, sans établir de diagnostic matériel certain.
- La résolution est de 256 codes par axe. Le rayon de (128,128) vaut 0,5546 % dans la convention symétrique. La précision mécanique réelle n'est pas mesurée directement et la latence du jeu ne peut pas être déduite des intervalles USB.

Les CSV contiennent uniquement le temps monotone relatif, les quatre axes, le compteur, l'identifiant de rapport et le statut d'alimentation. Le fichier JSON associé porte l'origine UTC. Le champ « brut » du laboratoire désigne ce que le microprogramme envoie, après ses propres traitements.
