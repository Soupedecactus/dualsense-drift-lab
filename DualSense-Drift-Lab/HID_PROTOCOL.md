# Protocole HID DualSense (054C:0CE6) : calibration des sticks

> **Statut : recherche documentaire uniquement.** Rédigé le 2026-12-15 à partir de sources publiques lues en texte.
> Aucun essai matériel, aucune exécution de code tiers, aucune donnée privée transmise.
> Rien ici n'est validé sur notre manette. Chaque affirmation porte un **niveau de preuve** :
>
> | Niveau | Sens |
> |---|---|
> | **A** | Code noyau ou bibliothèque largement déployée (Linux, SDL), relu par des tiers |
> | **B** | Code d'un outil public très utilisé (dualshock-tools), validé par l'usage mais sans spécification Sony |
> | **C** | Code ou doc d'un outil plus petit (sense-calibrator), ou télémétrie agrégée publiée par l'auteur |
> | **D** | Issue, forum ou page miroir : témoignage isolé, non reproduit |
> | **?** | Hypothèse ouverte. Personne ne l'a vérifiée publiquement sur du matériel |
>
> Sony ne publie aucune spécification. Tous les opcodes ci-dessous viennent de rétro-ingénierie.

---

## 1. Sources consultées (figées par commit)

| Id | Source | Auteur / mainteneur | Version lue | Date | Niveau |
|---|---|---|---|---|---|
| S1 | [dualshock-tools `js/controllers/ds5-controller.js`](https://github.com/dualshock-tools/dualshock-tools.github.io/blob/f957fccbd37ae508e2c5f7fbf272f26811a131ed/js/controllers/ds5-controller.js) | the_al (alias `carpikes`), MIT | `f957fcc` | 2026-12-12 | B |
| S2 | [dualshock-tools `js/core.js`](https://github.com/dualshock-tools/dualshock-tools.github.io/blob/f957fccbd37ae508e2c5f7fbf272f26811a131ed/js/core.js), [`finetune-modal.js`](https://github.com/dualshock-tools/dualshock-tools.github.io/blob/f957fccbd37ae508e2c5f7fbf272f26811a131ed/js/modals/finetune-modal.js), [`calib-center-modal.js`](https://github.com/dualshock-tools/dualshock-tools.github.io/blob/f957fccbd37ae508e2c5f7fbf272f26811a131ed/js/modals/calib-center-modal.js), [`calibration-history-modal.js`](https://github.com/dualshock-tools/dualshock-tools.github.io/blob/f957fccbd37ae508e2c5f7fbf272f26811a131ed/js/modals/calibration-history-modal.js) | idem | `f957fcc` | 2026-12-12 | B |
| S3 | [sense-calibrator `js/ds5.js`](https://github.com/martino-vigiani/sense-calibrator/blob/a08f4e8cb04ea1a7b2a1ee7b5a6f2afb72fe257b/js/ds5.js). Le protocole est explicitement « dérivé de dualshock-tools » | Martino Vigiani, MIT | `a08f4e8` | 2026-10-19 | C |
| S4 | sense-calibrator [`docs/hardware-checks.md`](https://github.com/martino-vigiani/sense-calibrator/blob/a08f4e8cb04ea1a7b2a1ee7b5a6f2afb72fe257b/docs/hardware-checks.md), [`docs/hw-probe-protocol.md`](https://github.com/martino-vigiani/sense-calibrator/blob/a08f4e8cb04ea1a7b2a1ee7b5a6f2afb72fe257b/docs/hw-probe-protocol.md), [`docs/hw-probe-bdm040.md`](https://github.com/martino-vigiani/sense-calibrator/blob/a08f4e8cb04ea1a7b2a1ee7b5a6f2afb72fe257b/docs/hw-probe-bdm040.md), [`CHANGELOG.md`](https://github.com/martino-vigiani/sense-calibrator/blob/a08f4e8cb04ea1a7b2a1ee7b5a6f2afb72fe257b/CHANGELOG.md) | idem | `a08f4e8` | 2026-10-19 | C (télémétrie agrégée), ? (vérifications H*) |
| S5 | [Linux `drivers/hid/hid-playstation.c`](https://github.com/torvalds/linux/blob/4dd10fbbeb9c33709edc89916e19c03c780a0751/drivers/hid/hid-playstation.c) | Roderick Colenbrander (Sony) et contributeurs, GPL-2.0 | `4dd10fb`, dernier commit sur le fichier | 2026-10-29 | A |
| S6 | [SDL `src/joystick/hidapi/SDL_hidapi_ps5.c`](https://github.com/libsdl-org/SDL/blob/a234ca5e915e/src/joystick/hidapi/SDL_hidapi_ps5.c) | Sam Lantinga et contributeurs, zlib | `a234ca5e915e` | 2026-11-04 | A |
| S7 | Issues dualshock-tools [#18](https://github.com/dualshock-tools/dualshock-tools.github.io/issues/18), [#24](https://github.com/dualshock-tools/dualshock-tools.github.io/issues/24), [#168](https://github.com/dualshock-tools/dualshock-tools.github.io/issues/168), [#174](https://github.com/dualshock-tools/dualshock-tools.github.io/issues/174), [#204](https://github.com/dualshock-tools/dualshock-tools.github.io/issues/204), [#221](https://github.com/dualshock-tools/dualshock-tools.github.io/issues/221), [#222](https://github.com/dualshock-tools/dualshock-tools.github.io/issues/222), [#290](https://github.com/dualshock-tools/dualshock-tools.github.io/issues/290) | utilisateurs divers | — | 2024-07 → 2026-11 | D |
| S8 | Pages tierces (guides, miroirs « dualshock-calibration-gui.pages.dev », technobezz) | inconnus | — | consultées le 2026-12-15 | D, non retenues comme preuve |

Remarque : la page `/sense-calibrator` existe bien (dépôt `martino-vigiani/sense-calibrator`, créé le 2026-06-13). Son issue tracker public était vide le 2026-12-15.

---

## 2. Rapports d'entrée : USB et Bluetooth

### 2.1 USB : input report `0x01`, 64 octets (S5 l.81-82 et l.245-267, niveau A)

Le tableau donne les décalages **avec** l'octet d'ID. WebHID (`inputreport.data`) et `HidD_GetInputReport`/`ReadFile` sous Windows exposent les données différemment. Sous WebHID, l'ID est retiré : il faut soustraire 1.

| Octet | Champ | Remarque |
|---|---|---|
| 0 | `0x01` (ID) | |
| 1 / 2 | LX / LY | `u8`, centre nominal `0x80`. Le Y croît vers le bas |
| 3 / 4 | RX / RY | `u8` |
| 5 / 6 | L2 / R2 | `u8` |
| 7 | numéro de séquence | |
| 8-11 | boutons (hat, faces, L1/R1/L2/R2/Create/Options/L3/R3, PS, pavé, Mute) | |
| 12-15 | réservé | |
| 16-21 | gyro X, Y, Z (`s16` LE) | **IMU** |
| 22-27 | accél. X, Y, Z (`s16` LE) | **IMU** |
| 28-31 | horodatage capteur (`u32` LE, unités ≈ 1/3 µs) | |
| 32 | réservé | |
| 33-40 | 2 points tactiles | |
| 41-52 | réservé | |
| 53-55 | état : batterie (bits 0-3 niveau, 4-7 charge), prise casque/micro | sense-calibrator lit `data[52]` en WebHID, ce qui est cohérent (S3) |
| 56-63 | réservé | |

**Point clé :** les axes de stick arrivent **déjà calibrés par le firmware**, sur 8 bits. Le pilote Linux les transmet tels quels, sans correction. Un stick parfaitement centré peut donc lire 0x7F ou 0x80. sense-calibrator estime ce plancher de quantification à environ **0,6 %** (S3 README, niveau C).

### 2.2 Bluetooth : input report `0x31`, 78 octets (S5 l.83-84 et l.1449-1466, niveau A)

- Octet 0 = `0x31`, octet 1 = séquence/tag. La **même structure** commence à l'octet 2. Les 4 derniers octets portent un CRC32 LE, calculé sur `0xA1 ‖ octets[0..73]` (graine d'entrée `0xA1`).
- Graines CRC (S5 l.76-79) : entrée `0xA1`, sortie `0xA2`, feature (réponse GET) `0xA3`.
- Juste après l'appairage BT, la manette émet un rapport `0x01` **réduit**. Lire un feature report (`0x05`, `0x09` ou `0x20`) la fait passer au rapport `0x31` complet (S5 commentaire l.1449-1451, S6 l.426-438 : « This will also enable enhanced reports over Bluetooth »). Niveau A.
- Sortie : USB `0x02`, 63 octets. BT `0x31`, 78 octets avec tag `0x10` et CRC `0xA2` (S5 l.85-88 et l.301-309).
- **Calibration en BT : non supportée.** dualshock-tools affiche « reconnect using a USB cable » (S2 `core.js` l.240). sense-calibrator refuse toute session dont la collection expose l'input `0x31` (S3 l.113). Aucune source publique ne documente le transport des feature `0x80`-`0x83` sur BT (CRC de requête SET, graine supposée `0x53`). Statut **?**. Ce projet doit refuser le BT.

---

## 3. Feature reports : identification, firmware, révision

| ID | Taille | Usage | Source |
|---|---|---|---|
| `0x05` | 41 | **Calibration IMU** (gyro bias/plus/minus, vitesse, accél. ±). **Ne contient pas** la calibration des sticks | S5 l.1023-1060, S6 l.587 (A) |
| `0x09` | 20 | Appairage : MAC de la manette, MAC de l'hôte (octets 10-15) | S5, S1 l.778-790 |
| `0x20` | 64 | Infos firmware, voir ci-dessous | S5 l.1150-1180 (A), S1 l.506-525 (B) |
| `0x22` | ≥ 53 | Version du patch BT (octets 31-34) et pavé tactile. Lecture seule | S1 l.760-775 (B) |
| `0x80` → `0x81` | 64 | Canal « test / système » : requête SET 0x80, réponse GET 0x81 | S1 (B) |
| `0x82` → `0x83` | 64 | Canal **calibration des sticks** | S1 (B) |

### 3.1 Décodage de `0x20` (décalages avec l'ID)

| Octets | Champ | Interprétation |
|---|---|---|
| 1-11 | date de build ASCII, ex. `"Jun 24 2021"` | Sert au blocage des firmwares anciens (§7) |
| 12-19 | heure de build ASCII | |
| 20-21 | `fwtype` (`u16` LE) | |
| 22-23 | `swseries` (`u16` LE) | |
| 24-27 | `hw_version` (`u32` LE) | `(hw >> 8) & 0xFF` donne la carte : `03` BDM-010, `04` BDM-020, `05` BDM-030, `06` BDM-040, `07`/`08` BDM-050, `09` BDM-060R, `11` BDM-060M, `13` BDM-060X (S1 l.953-966, B. Les ID 0x10 et 0x12 restent inconnus. Voir #204) |
| 28-31 | `fw_version` (`u32` LE) | S4 : 97 % de leur télémétrie est en `0x0110002a` (C) |
| 44-45 | `update_version` (`u16` LE), affiché « FW Update » | **Version de fonctionnalités**, distincte du firmware (S5 l.1167-1176). Format majeur.mineur : `0x0215` = 2.21 (S5 l.1806). Exemple publié : `0458` (#18) |
| 46 | inconnu (« FW Update Info ») | |
| 48-59 | versions SBL / « Venom » / « Spider » (`u32` ×3) | Noms internes non documentés (B) |

### 3.2 Canal `0x80`/`0x81`, commandes de lecture utiles

Réponse `0x81` : `[0x81, device, action, état, données…]`. État 2 = terminé, 3 = page suivante (S1 l.707-725).

- `[1,19]` : numéro de série, 17 octets ASCII. Les caractères 5-6 codent la couleur.
- `[1,9]` : identifiant unique du MCU.
- `[9,2]` : adresse BT.
- `[3,3]` : **état NVS**, voir §5.
- `[12,2]` : **lecture des 12 valeurs de calibration des sticks en RAM**, voir §4.4.
- `[0x70,1]` : compteurs d'usage, 6 pages de 56 octets, si `update_version ≥ 0x0453`.

Les identifiants matériels (série, MCU, MAC) sont des **données personnelles**. Le projet ne doit pas les exporter et doit les masquer dans les captures. sense-calibrator les exclut de sa télémétrie (S3, S4).

---

## 4. Commandes de calibration des sticks

Les requêtes sont complétées par des zéros jusqu'à la taille déclarée par le descripteur (`reportCount`, 63 octets utiles). Sinon le firmware ignore la commande (S3 `allocReq` l.120, S1 `alloc_req`, B/C). Sous Windows (`HidD_SetFeature`), le tampon doit faire exactement `FeatureReportByteLength` (64), ID compris.

Réponse `0x83` lue comme un `u32` big-endian, ID compris : `0x83 | type | sous-type | état`.

### 4.1 Centre (S1 l.826-886, S3 l.283-330)

| Étape | SET `0x82` | Réponse `0x83` attendue | Effet |
|---|---|---|---|
| Début | `[1,1,1]` | `0x83010101` | Ouvre une session centre |
| Échantillon | `[3,1,1]` | `0x83010101` | Le **firmware** échantillonne la position de repos. L'hôte n'envoie aucune valeur |
| Fin / écriture | `[2,1,1]` | `0x83010102` | **Commit en RAM** de la nouvelle calibration centre |

- dualshock-tools envoie 1 début, puis 4 échantillons espacés d'au moins 150 ms, puis 200 + 500 ms d'attente avant la fin (S2 `calib-center-modal.js` l.70-110). sense-calibrator utilise 12 échantillons par passe et ne les prend qu'après une fenêtre stable, mains hors des sticks (S4).
- Un `Début` refusé (`0x83000000`) indique une **session déjà ouverte**. Il n'existe **aucun opcode d'annulation**. La seule fermeture est `Fin`, qui **committe** un état partiel. sense-calibrator refuse donc de « réparer » et exige un redémarrage (S3 l.250-310, C).

### 4.2 Amplitude (range) (S1 l.888-923, S3 l.331-350)

| Étape | SET `0x82` | Réponse attendue |
|---|---|---|
| Début | `[1,1,2]` | `0x83010201` |
| *(l'utilisateur fait plusieurs tours complets, en butée, dans les deux sens)* | | |
| Fin | `[2,1,2]` | `0x83010202`. Un état final 3 signifie « session déjà fermée » : rien n'est committé (S3) |

- Une amplitude terminée sans couverture complète rend des axes inatteignables ou saturés à 100 %. C'est le mode de panne des issues #18 et #24 (D). Correctif communautaire : refaire l'amplitude puis le centre.
- **L'amplitude peut déplacer le centre.** Télémétrie S4 (C) : dans la première fenêtre de repos après une calibration centre réussie, le stick était décentré dans 12 cas sur 13 lorsqu'une amplitude complète avait eu lieu entre-temps, contre 29 sur 93 sans amplitude. La vérification matérielle H12 reste **ouverte**. Ordre recommandé : **amplitude d'abord, centre ensuite, puis mesure.**

### 4.3 Calibration « fine » : lecture et écriture directes (S1 l.993-1010, S2 `finetune-modal.js` l.9)

- Lecture : SET `0x80 [12,2]`, attendre environ 100 ms, puis GET `0x81`. Vérifier `[0x81, 12, 2|4, 2]`. Ensuite 12 × `u16` LE à partir de l'octet 4.
- Écriture : SET `0x80 [12, 1, v0_lo, v0_hi, …, v11_lo, v11_hi]`. **Aucun accusé de réception n'est lu.**
- Ordre des 12 valeurs : `LL LT RL RT LR LB RR RB` (bords d'amplitude), puis `LX LY RX RY` (centres). Valeurs sur 16 bits, `finetuneMaxValue = 65535`.
- L'échelle en unités par LSB de sortie est **inconnue**. S4 utilise 64 comme valeur de remplacement non vérifiée. La mesure H-e reste « pending hardware run » (**?**).
- `p2 = 4` dans la réponse reste inexpliqué (S4).
- Une manette qui ne répond pas à `[12,2]` est classée **clone** par dualshock-tools (S1 l.973-990, issue #222).

### 4.4 Distinction sticks / IMU

| | Sticks | IMU (gyro/accél.) |
|---|---|---|
| Où est la calibration | Dans le firmware, appliquée **avant** le rapport d'entrée | Coefficients exposés par le feature `0x05`, appliqués **par l'hôte** (Linux, SDL) |
| Lecture | `0x80 [12,2]` (non officiel) | `GET 0x05` (largement documenté) |
| Écriture | `0x82` (procédure) ou `0x80 [12,1]` (valeurs) | **Aucune commande publique** |
| Pertinent pour la dérive | **Oui** | Non |

Toucher au rapport `0x05` ne corrige pas la dérive des sticks. Les pilotes Linux et SDL n'appliquent aucune correction de stick.

---

## 5. Volatilité réelle et NVS

### 5.1 Modèle publié (S1 l.656-700 et l.929-951, S3 l.352-428, niveau B/C)

| Commande `0x80` | Nom | Réponse |
|---|---|---|
| `[3,3]` | état NVS | `u32` BE aux octets 1-4 de `0x81` : `0x03030201` = **verrouillée**, mode « temporaire ». `0x03030200` = **déverrouillée**, mode « permanent ». `0x15010100` = **redémarrage en attente** |
| `[3,2, 101,50,64,12]` | déverrouillage (clé fixe `65 32 40 0C`) | `0x81` |
| `[3,1]` | verrouillage | `0x81` |
| `[1,1]` | redémarrage de la manette | La manette se déconnecte. Une erreur d'E/S est attendue |

- **Sauvegarde permanente (« flash »)** = `déverrouiller`, puis `verrouiller`. Ce cycle recopie la calibration RAM courante en NVS. Les deux outils font exactement ce cycle, sans aucune autre écriture.
- Avec la NVS **verrouillée**, les commandes `0x82` et `[12,1]` ne modifient que la **RAM**. Avec la NVS **déverrouillée**, une calibration réputée « temporaire » pourrait devenir **permanente**. dualshock-tools reverrouille donc automatiquement à la connexion (S2 `core.js` l.379-383) et avant le réglage fin (S2 `finetune-modal.js` l.153-168). sense-calibrator ne fait **que lire** l'état à la connexion et refuse d'avancer si l'état est inconnu (S3 l.352, C).
- Un verrouillage qui échoue après un déverrouillage réussi laisse la NVS ouverte. sense-calibrator retente **le verrouillage seul**, une fois, et ne relance jamais le déverrouillage (S3 l.399-428).
- Sauvegarde confirmée **seulement** si l'état final relu vaut `locked` ou `pending_reboot` (S4 CHANGELOG, C).

### 5.2 Ce qui n'est PAS démontré publiquement (**?**)

| Question | État | Source |
|---|---|---|
| Une mise hors tension sans flash rétablit-elle la calibration NVS ? | **Non vérifié sur matériel** (H10, H-f). Le texte de dualshock-tools l'affirme : « reboot the controller to revert back » (S2 `core.js` l.408-412, B) | S4 |
| Un débranchement USB sans mise hors tension conserve-t-il la RAM ? | Non vérifié (H11) | S4 |
| Une écriture `[12,1]` restaure-t-elle exactement un instantané, et la sortie suit-elle ? | Non vérifié (H-c) | S4 |
| Que fait `Fin` avec 0 échantillon ? | Non vérifié (H-d) | S4 |
| Pendant une session, les rapports d'entrée sont-ils bruts ou calibrés ? | Non vérifié (H0) | S4 |
| Nombre de cycles d'écriture NVS tolérés, nivellement d'usure, atomicité en cas de coupure | **Aucune donnée** | — |
| Adresses NVS « 0x11a-0x122 » | Une seule page miroir les cite (S8). Absentes de S1 et S3. **À rejeter** | D |

---

## 6. Sauvegarde et restauration

- **Seul mécanisme public :** lire `[12,2]` avant toute modification et conserver les 12 `u16`. Pour restaurer : écrire `[12,1]` en RAM, relire `[12,2]` pour vérifier, puis flasher si l'on veut rendre la restauration permanente.
- dualshock-tools enregistre l'instantané **à chaque connexion sans modification en attente**, indexé par numéro de série dans le `localStorage` du navigateur (S2 `core.js` l.419-425, `finetune-history.js`). La restauration utilise `writeFinetuneData` puis demande de sauvegarder (`calibration-history-modal.js` l.121-135, B).
- Ce n'est **pas** une sauvegarde d'usine. Si la première connexion a lieu après une calibration déjà flashée, l'état d'origine est perdu. Les pages tierces affirment que « la calibration d'usine est irrécupérable » (S8). Le mainteneur affirme au contraire que « the original calibration can be restored from the website » (#290, 2026-11-03). Les deux sont vrais selon qu'un instantané a été pris ou non avant le premier flash.
- sense-calibrator **n'expose pas** `[12,1]` au public. Il le réserve à une sonde locale et impose : manette de rechange, NVS `locked`, valeurs lues sur cette connexion uniquement, bords d'amplitude identiques, centres à ±512 unités maximum de l'instantané (S4, `ops/hw-probe/safety.mjs` l.28-31).
- **Pour ce projet**, tout instantané doit être stocké localement avec un horodatage, le hash du firmware (`0x20`) et la carte. Le numéro de série ne doit jamais apparaître en clair dans les fichiers partagés. Pour identifier la manette, utiliser un hash salé local.

---

## 7. Compatibilité

| Cas | dualshock-tools (S1/S2) | sense-calibrator (S3) | Recommandation projet |
|---|---|---|---|
| DualSense 054C:0CE6, USB | Oui | Oui (seul cas supporté) | Cible unique |
| Bluetooth | Refusé | Refusé | **Refuser** |
| Date de build 2020-2021 | **Bloqué** (« outdated firmware », S1 l.557-561, S2 l.1205-1207) | **Avertissement seulement** (S3 l.73) | Bloquer par défaut (principe de prudence) |
| Clone (date de build future, pas de réponse `[12,2]`) | Bloqué | — | Bloquer |
| BDM-060M/X (`0x11`/`0x13`) | Détectés depuis #204. Les commandes pavé tactile ne répondent plus | — | Lecture seule tant qu'un `[12,2]` stable n'est pas vérifié |
| DualSense Edge (0DF2) | Supporté, flux différent (`pending_reboot`) | Non | Hors périmètre |
| Sticks TMR/Hall de remplacement | Erreurs de calibration rapportées (#174, D) | — | Hors périmètre |

Points propres à **Windows** (niveau B/D, non spécifiques aux sources) : Steam Input, DS4Windows ou HidHide peuvent capter ou masquer le périphérique. WebHID nécessite Chrome ou Edge. Un seul processus doit parler au canal `0x80`-`0x83` : les deux outils sérialisent les requêtes sous mutex, car une réponse `0x81` peut sinon être volée par une autre requête (S1 l.646-654, S3 l.95-100).

Anomalie BDM-040 (S4 `hw-probe-bdm040.md`, C) : 5 des 6 sessions « catastrophiques » sur 672 venaient de cartes BDM-040, avec un résidu sur l'axe −X du stick gauche. L'hypothèse est une erreur de capture firmware (X1). Elle n'est pas vérifiée.

---

## 8. Limites

1. La calibration corrige un **décalage stable** du point de repos. Elle ne corrige ni l'usure, ni la saleté, ni un potentiomètre qui s'arrête à un endroit différent à chaque relâchement. Les deux outils et le mainteneur (#290) convergent sur ce point.
2. Après une calibration du centre, sense-calibrator observe un stick de nouveau décentré dans **52 %** des fenêtres de repos (148/282). Cause indéterminée : calibration perdue ou usure (S4, C).
3. La résolution de sortie est de 8 bits. Une erreur de 1 LSB, soit environ 0,8 %, est le plancher atteignable sans écriture `[12,1]` fine.
4. Aucun opcode d'annulation n'existe. Une passe plus mauvaise est irréversible sans instantané `[12,2]` préalable.
5. Une session ouverte survit probablement à une reconnexion et se ferme par un redémarrage (H15, **?**).
6. Les firmwares évoluent. Les commandes pavé tactile ont disparu sur les cartes récentes (#204). `[12,x]` pourrait disparaître de la même façon.

---

## 9. Contradictions relevées

| Sujet | Position 1 | Position 2 | Arbitrage |
|---|---|---|---|
| Firmware 2020-2021 | Bloqué (S1) | Avertissement (S3, « petit échantillon sans échec ») | Bloquer |
| Verrouillage NVS à la connexion | Automatique (S2) | Lecture seule (S3, « en attente de H3 ») | Lecture seule, avec refus si l'état n'est pas `locked`. On n'écrit pas sans consentement |
| Effet d'une mise hors tension sans flash | « Revient à l'état précédent » (S2) | « Non confirmé » (S4) | Traiter comme non prouvé jusqu'au test H10 |
| Usine récupérable | « Irrécupérable » (S8) | « Restaurable depuis le site » (#290) | Vrai seulement si un instantané existe |
| Briquage | #221 : manette « morte » après un flash | Revenue toute seule 3 jours plus tard (l'auteur soupçonne l'IPA) | Aucun briquage logiciel démontré publiquement. Le risque n'est pas nul |
| Retour arrière de l'outil | #168 : « update is trash » | Mainteneur : « this website does not have the capabilities to break controllers » | Témoignage non reproductible (D) |

---

## 10. Risques NVS (synthèse)

| Risque | Gravité | Atténuation |
|---|---|---|
| Flash d'une mauvaise calibration (amplitude incomplète, centre pris stick touché) | Élevée, persistante | Pas de flash sans mesure avant/après. Blocage si le résultat est pire que le départ ou si l'amplitude est incomplète |
| NVS laissée déverrouillée, ce qui rend toute écriture « temporaire » permanente | Élevée | Relire `[3,3]` avant chaque commande d'écriture. Refuser si l'état n'est pas `0x03030201` |
| Coupure (USB, batterie) pendant le cycle de flash | Inconnue (**?**) | Batterie > 50 %, câble data fiable, un seul flash par session, aucune nouvelle tentative de déverrouillage |
| Réponse tardive lue comme celle de la commande suivante | Moyenne | Timeout d'environ 1 s, puis « empoisonnement » de la connexion (S3 l.44 et l.200-215) |
| `Fin` de réparation qui committe un partiel | Moyenne | Ne jamais envoyer `[2,1,1]` hors d'une passe complète. Redémarrage `[1,1]` à la place |
| Usure de la flash par des flashs répétés | Inconnue | Plafonner le nombre de flashs, par exemple 1 par session, et les journaliser |
| `[12,1]` avec des valeurs hors plage | Élevée | Ne pas l'implémenter avant validation H-a/H-c/H-f. Sinon n'écrire que des instantanés lus sur la même manette |

---

## 11. Critères GO / NO-GO proposés pour ce projet

### Préalables : GO lecture seule (aucune écriture)
- [ ] VID/PID = 054C:0CE6, transport USB (aucune collection n'expose l'input `0x31`)
- [ ] `0x20` lu sur 64 octets, ID = 0x20, date de build ≥ 2022 et ≤ année courante
- [ ] `[12,2]` répond `[0x81,12,2|4,2]`, avec **3 lectures identiques au repos**
- [ ] `[3,3]` = `0x03030201` (verrouillée)
- [ ] Aucun autre processus (Steam, DS4Windows) n'ouvre le canal feature

### GO pour une calibration temporaire (RAM)
- [ ] Tous les préalables sont satisfaits, et un instantané `[12,2]` est stocké localement **avant** la première commande `0x82`
- [ ] Mesure de dérive au repos : décalage stable, mains hors des sticks, bruit faible. Dérive < 15 % sinon refus (seuil S3)
- [ ] Ordre respecté : amplitude, puis centre, puis nouvelle mesure
- [ ] Toute réponse `0x83` inattendue ou tout timeout : arrêt, pas de `Fin`, redémarrage demandé

### GO pour la sauvegarde permanente (flash)
- [ ] Le résultat mesuré après calibration est **meilleur** que l'état de départ sur les 4 axes, et l'amplitude est complète
- [ ] `[3,3]` relu à `locked` juste avant le flash
- [ ] Batterie > 50 % et câble data
- [ ] Un seul cycle déverrouillage/verrouillage, sans aucune nouvelle tentative de déverrouillage
- [ ] Relecture finale de `[3,3]` ∈ {`0x03030201`, `0x15010100`}, sinon statut « sauvegarde non confirmée »
- [ ] Après redémarrage, `[12,2]` égal aux valeurs d'avant le flash

### NO-GO immédiat
- Bluetooth, clone, firmware 2020-2021, carte inconnue sans `[12,2]` stable
- NVS `unlocked`, `unknown` ou en erreur
- Utilisation de `[12,1]` (écriture fine) **tant que** H-a, H-c et H-f n'ont pas été validés sur une **manette de rechange**
- Stick usé : point de relâchement dispersé, avec un p95 supérieur à environ 1,6 LSB (signature S4). Orienter vers une réparation matérielle

### Vérifications matérielles à mener avant tout GO « écriture » (reprises de S4, toutes ouvertes publiquement)
H0 (trame pendant une session), H10 (mise hors tension sans flash), H11 (débranchement), H12 (l'amplitude déplace le centre), H-a/H-c/H-f (lecture, restauration, retour en arrière au redémarrage), H-e (unités par LSB).

---

## 12. Synthèse vérifiable

1. Les rapports d'entrée USB `0x01` (64 o) et BT `0x31` (78 o, CRC32 graine `0xA1`) ont la même charge utile. Les sticks y sont **déjà calibrés** sur 8 bits (S5, A).
2. Le feature `0x05` est la calibration **IMU** et ne concerne pas les sticks (S5, S6, A).
3. La calibration des sticks se fait en USB via `0x82`/`0x83` : centre `[1,1,1]`, `[3,1,1]`×n, `[2,1,1]`. Amplitude : `[1,1,2]`, puis `[2,1,2]` (S1, B. Repris tel quel par S3).
4. La persistance passe par un cycle NVS déverrouillage `[3,2,101,50,64,12]` puis verrouillage `[3,1]`. L'état se lit par `[3,3]` (S1, B).
5. La sauvegarde et la restauration n'existent qu'au niveau des 12 valeurs `[12,2]`/`[12,1]` (S1, B). Leur fidélité n'a été validée publiquement sur aucun matériel (S4, **?**).
6. Le retour à la NVS après une mise hors tension est **affirmé** (S2) mais **non vérifié** (S4).
7. Recommandation : lecture seule et calibration en RAM d'abord. Le flash est soumis aux critères du §11. Pas de `[12,1]` sans campagne matérielle sur une manette de rechange.
