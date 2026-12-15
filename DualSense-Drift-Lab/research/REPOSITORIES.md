# Comparaison des dépôts publics — DualSense, dérive des sticks, Windows 11

> **Date de collecte : 2026-12-15.** Toutes les métadonnées (dates, licences, étoiles, forks, versions) viennent de l'API REST publique de GitHub (`GET /repos/...`, `/commits`, `/releases`, `/issues`, `/contents`) consultée ce jour-là, sans authentification particulière à un dépôt privé. Les chiffres bougent : il faut les relire avant toute décision.
>
> **Périmètre et limites de l'inspection**
> - Lecture seule de fichiers sources, de README, de manifestes de dépendances et de tickets publics. **Aucun code tiers n'a été exécuté, installé ou compilé** ; aucun binaire n'a été désassemblé ni haché ; aucun matériel n'a été branché.
> - « Sécurité » signifie ici : lecture de surface (provenance, dépendances déclarées, binaires versionnés dans le dépôt, appels réseau visibles dans le code). Ce n'est **pas** un audit.
> - Les séquences de commandes HID de calibration (rapports de fonctionnalité, verrouillage et déverrouillage NVS) sont **volontairement non détaillées** : elles sont étudiées séparément. Ce document dit seulement *qui* les implémente et *avec quels garde-fous*.
> - Cible de compatibilité : **DualSense standard (VID `054C`, PID `0CE6`) en USB sous Windows 11**. L'Edge (`0DF2`) n'est cité que pour signaler les différences.
> - « Non vérifié » signifie qu'aucune source publique consultée ne permettait de trancher.

---

## 1. Tableau de synthèse

| Projet | URL canonique | Créé / dernier push | Licence (API) | ★ / forks | État | Calibration NVS des sticks | DualSense USB Win 11 |
|---|---|---|---|---|---|---|---|
| dualshock-tools (web) | https://github.com/dualshock-tools/dualshock-tools.github.io | 2024-04-07 / 2026-12-12 | MIT | 826 / 288 | **Actif** (v2.37, 2026-12-12) | **Oui**, c'est la référence | Oui (WebHID, Chrome/Edge) |
| ds4-tools | https://github.com/dualshock-tools/ds4-tools | 2023-04-22 / 2026-02-22 | MIT | 526 / 89 | Quasi dormant (dernier commit sur la branche par défaut : 2025-08-29) | Scripts Python, DS4 surtout ; un script `ds5-calibration-tool.py` | Possible, non vérifié ; scripts de recherche |
| sense-calibrator | https://github.com/martino-vigiani/sense-calibrator | 2026-06-13 / 2026-10-31 | MIT | 8 / 3 | Actif, un seul auteur | Oui (dérivé de dualshock-tools) | Oui, cible explicite ; Edge et DS4 exclus |
| DriftCheck | https://github.com/cinco-05/DriftCheck | 2026-07-20 / 2026-07-20 | MIT | 0 / 0 | Dépôt instantané (3 commits le même jour) | Oui, avec un portail de confirmation | Cible explicite, mais **non testé sur matériel** (selon son README) |
| dualsense-doctor | https://github.com/Sufxx/dualsense-doctor | 2026-06-21 / 2026-06-21 | MIT + clause d'attribution (l'API indique `NOASSERTION`) | 2 / 1 | Un seul commit | Oui (réimplémentation) | Oui en principe (WebHID, Python et hidapi, Node et node-hid) |
| DualShockTools (WinForms) | https://github.com/GmMelissa/DualShockTools | 2026-08-04 / 2026-08-04 | MIT (titulaire « Newbeginning-Games ») | 0 / 0 | Un seul commit (« Add files via upload ») | Oui (portage C# de dualshock-tools) | Cible Windows 10/11 ; .NET 9 |
| pydualsense | https://github.com/flok/pydualsense | 2020-11-28 / 2026-11-01 | MIT | 166 / 40 | Maintenance lente (v0.7.5 du 2025-05-29) | **Non** (entrées et sorties seulement) | Oui, avec `hidapi.dll` |
| DualSenseClient | https://github.com/DualSenseClient/DualSenseClient | 2025-11-05 / 2026-12-13 | GPL-3.0 | 95 / 10 | **Actif** (v1.0.0 du 2026-12-13) | **Non** trouvé | Oui (USB, BT, dongle) |
| HIDAPI | https://github.com/libusb/hidapi | 2019-06-04 / 2026-12-02 | Au choix : GPL-3.0, BSD ou licence d'origine (l'API indique `NOASSERTION`) | 2308 / 487 | **Actif** (0.16.0 du 2026-11-15) | Sans objet (bibliothèque) | Oui (backend `hid.dll` sous Windows) |
| DS4Windows (Jays2Kings) | https://github.com/Jays2Kings/DS4Windows | 2014-09-01 / 2023-12-31 | aucune détectée | 3037 / 1519 | **Archivé** | Non | Historique seulement |
| DS4Windows (Ryochan7) | `github.com/Ryochan7/DS4Windows` | — | — | — | **404 le 2026-12-15** | — | — |
| DS4Windows (schmaldeo) | https://github.com/schmaldeo/DS4Windows | 2024-08-07 / 2026-03-05 | GPL-3.0 | 685 / 80 | **Archivé, arrêt annoncé** dans le README ; dernière version v3.9.9 (2025-01-06) | Non | Oui historiquement ; dépend de ViGEmBus (retiré) |
| HidHide | https://github.com/nefarius/HidHide (`ViGEm/HidHide` y redirige) | 2021-03-25 / 2026-11-09 | MIT | 1631 / 113 | Maintenu ; dernière version v1.5.230.0 (2024-05-11) | Sans objet | Oui (pilote filtre) |
| ViGEmBus | https://github.com/nefarius/ViGEmBus (`ViGEm/ViGEmBus` y redirige) | 2018-01-28 / 2023-11-02 | BSD-3-Clause | 4218 / 429 | **Archivé, « RETIRED »** (fin de vie) ; v1.22.0 (2023-11-02) | Sans objet | Fonctionne encore chez beaucoup d'utilisateurs, mais n'est plus maintenu |
| hid-playstation (Linux) | https://github.com/torvalds/linux/blob/master/drivers/hid/hid-playstation.c | — / 2026-10-29 (dernier commit sur ce fichier) | GPL-2.0-or-later | — | **Actif** (noyau v7.4-rc7 au 2026-12-15) | **Non** (lit le rapport de calibration IMU) | Non applicable (Linux) ; sert de référence de protocole |
| SDL HIDAPI PS5 | https://github.com/libsdl-org/SDL/blob/main/src/joystick/hidapi/SDL_hidapi_ps5.c | — / 2026-11-04 (dernier commit sur ce fichier) | Zlib | 17212 / 3229 (dépôt SDL) | **Actif** (release-3.4.22 du 2026-12-01) | **Non** (lecture de la calibration IMU seulement) | Oui (pilote manette HIDAPI de SDL) |

---

## 2. Fiches détaillées

### 2.1 dualshock-tools/dualshock-tools.github.io — référence du domaine

- **Existence et URL** : dépôt public ; site déployé sur https://dualshock-tools.github.io. Licence `LICENSE.txt` « MIT License, Copyright (c) 2024 the_al ».
- **Auteurs** : `CREDITS.md` cite the_al et Mathias Malmqvist comme développeurs. Contributeurs principaux selon l'API (2026-12-15) : mathiasm74 (126 commits), sladkOy (39), carpikes (31), puis d'autres. Les commits récents sont signés « dualshock-tools ».
- **Activité** : dernier commit « Bump to v2.37 » le 2026-12-12 ; 10 tickets ouverts. Aucune *GitHub Release* : la version est suivie dans les commits.
- **Dépendances** : chaîne de build Node ≥ 20 (gulp, rollup, sass, etc. : `package.json`, devDependencies uniquement). Au chargement, `index.html` référence des ressources externes : `cdn.jsdelivr.net` (Bootstrap), `code.jquery.com` (jQuery 3.7.1) et **`www.googletagmanager.com/gtag/js`**. Le site public charge donc un script d'analyse Google. Docker et `docker-compose.yml` permettent un hébergement local.
- **Fonctionnalités (README)** : connexion WebHID ; calibration du centre et de l'amplitude des sticks ; tests d'entrée ; batterie ; plus de 20 langues ; PWA. Couvre DS4, DualSense et DualSense Edge.
- **Méthode de correction** : réécriture du centre et de l'amplitude dans la mémoire non volatile (NVS) de la manette via des rapports HID de fonctionnalité, en mode temporaire ou permanent selon l'état du verrou NVS. Le détail est étudié séparément.
- **Risques NVS documentés par les tickets** :
  - #18 (2024-07-04) et #24 (2024-08) : sticks « bloqués à 100 % » après une calibration d'amplitude interrompue ou mal faite. Le mainteneur répond : refaire la calibration d'amplitude puis celle du centre. Un utilisateur attribue l'incident au navigateur Chromium.
  - #221 (2026-03-06) : « Bricked controller ». La manette est revenue d'elle-même deux jours plus tard ; l'auteur soupçonne de l'alcool isopropylique laissé après une soudure (sticks à effet Hall). Ce n'est pas une brique due au logiciel.
  - #290 (2026-10, fermé le 2026-11-03) : forte dérive après une sauvegarde permanente. Réponse de carpikes : potentiomètres probablement usés ; la calibration d'origine peut être restaurée depuis le site.
  - #101 (2025-07) : sur l'Edge, la calibration est perdue au débranchement (fil de déverrouillage des modules mal posé).
- **Points réutilisables** : architecture WebHID sans installation ; historique de calibrations restaurable ; détection du modèle de carte (crédit Battle Beaver Customs) ; base de code MIT dont dérivent tous les petits projets ci-dessous.
- **Problèmes utilisateurs** : affichage cassé à cause du cache ou d'extensions (#124, Windows 11, Chrome/Edge) ; faux positifs « clone » (#12, #303) ; problèmes de focus de fenêtre (#281). **Limite importante (#311, ouvert le 2026-12-13)** : l'historique de calibration n'est stocké que dans le `localStorage` du navigateur ; il n'existe pas de sauvegarde ni de restauration hors ligne en `.json`. Une proposition existe dans un fork (branche `feat/calibration-backup-restore` de paduladiego), non fusionnée au 2026-12-15.
- **Forks actifs (poussés en décembre 2026)** : Tsanfer, Marekk2k (contributeur amont), robtron-byte, IVIR3zaM, rapidrabbit76 ; un fork renommé `Marco202BoB/calibrapad.github.io` (2026-11-26). Tous ont 0 ou 1 étoile ; aucun ne semble être une alternative maintenue.
- **Compatibilité DualSense USB Win 11** : oui, via Chrome ou Edge (WebHID). Pour éviter l'analytique Google et les CDN, utiliser l'hébergement local (Docker ou `npm run start`). L'effet réel de cette option sur le chargement de gtag n'a pas été vérifié.

### 2.2 dualshock-tools/ds4-tools

- **État** : MIT ; 3 commits sur la branche par défaut (2024-04-07, 2024-04-20, puis une correction de fautes de frappe le 2025-08-29). Le `pushed_at` du 2026-02-22 vient d'une autre branche, non identifiée.
- **Contenu** : `ds4-tool.py`, `ds4-calibration-tool.py` (TUI), `ds5-calibration-tool.py`.
- **Dépendances** (`requirements.txt`) : `construct==2.10.68`, `pyusb==1.2.1`, **`usb==0.0.83.dev0`**. Ce dernier paquet PyPI, distinct de `pyusb`, est inhabituel ; sa provenance n'a pas été vérifiée. **À auditer avant tout usage.**
- **Avertissement de l'auteur (README)** : « be ready to throw away your controller », « tested on only two DS4 ». Le README renvoie lui-même vers l'outil web.
- **Pour notre cible** : utile seulement comme référence historique de rétro-ingénierie. Passer par pyusb ou libusb sous Windows supposerait de remplacer le pilote (WinUSB/Zadig), ce qui contredit l'objectif « DualSense standard sans manipulation ». Non testé.

### 2.3 martino-vigiani/sense-calibrator

- **État** : MIT ; un seul auteur visible (Martino Vigiani) ; développement intensif en octobre 2026 (PR #4 à #6, du 2026-10-16 au 2026-10-19) ; dernier push le 2026-10-31. Fichiers `CLAUDE.md` (71 Ko) et `.claude/launch.json` présents : le développement est assisté par IA. Site : https://martino-vigiani.github.io/sense-calibrator/.
- **Dépendances** : aucune à l'exécution (« no build step or runtime dependencies ») ; Node seulement pour les tests. Le protocole provient de dualshock-tools, dont la licence est conservée dans `THIRD_PARTY_NOTICES.md` (conforme).
- **Fonctionnalités** : test de dérive au repos ; calibration *Quick* automatique (refusée si le stick dépasse 15 % du centre) ; calibration *Guided* en quatre coins ; calibration d'amplitude (*Range*) ; test de précision ; comparaison avant/après ; l'écriture en mémoire est une action séparée et explicite (« Write to memory »).
- **Méthode et garde-fous NVS** : opérations temporaires seulement si l'état « verrouillé » est confirmé ; sauvegarde désactivée en cas de décalage sévère, d'amplitude incomplète ou de manette muette. `docs/hardware-checks.md` liste honnêtement les points **non confirmés sur matériel**, notamment H10 (l'extinction sans écriture annule-t-elle ?), H11 (débranchement) et H12 (*Range* déplace-t-il le centre ?). D'après sa télémétrie, 12 cas sur 13 montrent un décalage du centre après un *Range* complet ; le document présente ce chiffre comme un indice, pas une preuve. Il signale que le simulateur est « model-verified » et non validé sur matériel.
- **Confidentialité, point d'attention** : le README indique que le **partage de télémétrie est coché par défaut**, l'envoi n'ayant lieu qu'après « Keep sharing ». Points de terminaison visibles dans le code : `https://subralabs.com/api/calib/v1/sessions` et `.../v2/events`. Les journaux d'accès conservent les adresses IP 14 jours ; les rapports de diagnostic sont conservés 180 jours. Le dépôt contient aussi deux fichiers de vérification Google Search Console et un `SEO_GROWTH.md`.
- **Réutilisable** : la liste des vérifications matérielles ouvertes (H0 à H15) constitue une excellente grille de tests ; les critères de refus avant écriture ; les seuils de bruit (un pas d'octet ≈ 0,6 %) ; les modèles de tickets « controller-result ».
- **Problèmes utilisateurs** : aucun ticket public listé par l'API au 2026-12-15. Base d'utilisateurs probablement faible (8 étoiles).
- **Compatibilité** : cible exacte (DualSense standard `054C:0CE6`, USB, Chrome/Edge) ; Bluetooth refusé pour la calibration.

### 2.4 cinco-05/DriftCheck

- **État** : MIT ; 3 commits le 2026-07-20 (« Add files via upload », plus la suppression d'une archive `DriftCheck-v1.1.0.zip`). Aucune activité depuis, aucun ticket. Version 1.1.0 dans `package.json`.
- **Dépendances** : React 18, react-dom, lucide-react, html-to-image ; outillage Vite 6, TypeScript 5.7, Vitest 2. Le dépôt contient **à la fois `package-lock.json` et `pnpm-lock.yaml`**, ce qui est incohérent.
- **Fonctionnalités** : diagnostic au repos de 4 s, amplitude et circularité sur 8 s, trois passes de répétabilité, score de santé, tests des boutons, gâchettes, IMU, pavé tactile, micro et retour haptique, export PNG/JSON local, mode démo.
- **Méthode et garde-fous NVS** : diagnostic de référence obligatoire, puis centre appliqué en mémoire temporaire (NVS verrouillée), second diagnostic sans régression, puis écriture permanente seulement en USB `054c:0ce6` après saisie de la phrase « PERMANENTLY SAVE ». Le README dit explicitement : « **Real WebHID controller commands have not been claimed as hardware-tested** ».
- **Licences** : `THIRD_PARTY_NOTICES.md` dit avoir adapté les séquences de dualshock-tools (MIT) et s'être appuyé sur la documentation publique `nondebug/dualsense` ; il affirme n'avoir copié aucun code GPL (hid-playstation consulté seulement). Non vérifié ligne à ligne.
- **Réutilisable** : le modèle d'états « référence → aperçu temporaire → vérification → confirmation tapée » ; les calculs isolés et testés (`src/diagnostics.ts`).
- **Risque** : auteur et projet sans historique ; code non testé sur matériel. À considérer comme une maquette de conception.

### 2.5 Sufxx/dualsense-doctor

- **État** : un seul commit (2026-06-21) ; 0 ticket. Le `LICENSE` est un MIT suivi d'une section « ATTRIBUTION » et d'un avertissement, d'où le `NOASSERTION` de l'API.
- **Composants** : applications WebHID (`index.html`, `studio.html`) ; CLI Python (`dsdoctor.py`, `triggers.py`, `wait-usb.py`) via libhidapi ; **serveur MCP** Node (`mcp/`) qui épingle `@modelcontextprotocol/sdk@1.29.0`, `node-hid@3.3.0` et `zod@3.25.76`.
- **Méthode** : recalibration NVS du centre et de l'amplitude en USB uniquement, « réimplémentée indépendamment » d'après dualshock-tools ; profils de zone morte logicielle ; conseils matériels (modules à effet Hall ou TMR).
- **Garde-fous annoncés** : attente de sticks immobiles ; vérification de l'écho de chaque étape ; abandon sans écriture en cas d'écart ; outil de calibration MCP désactivé sauf avec `DUALSENSE_MCP_ALLOW_CALIBRATION=1`. Aucun de ces points n'a été vérifié en exécution.
- **Sécurité** : exposer l'écriture NVS à un agent IA, même derrière une variable d'environnement, élargit la surface de risque. Le README affirme « zero network calls » pour les applications web, sans vérification indépendante.
- **Seuils publiés** : décalage du centre PASS < 6 / FAIL > 19 ; σ PASS < 1,3 / FAIL > 2,5 (en unités brutes 0–255). Leur origine n'est pas documentée.
- **Réutilisable** : l'idée de l'export d'une zone morte minimale ; la séparation diagnostic / correction.

### 2.6 GmMelissa/DualShockTools (WinForms .NET 9)

- **État** : un seul commit (2026-08-04), 0 étoile. Version 2.27.0 dans le `.csproj`. Il contient un `DualShockTools.csproj.user`, fichier local qui ne devrait pas être versionné.
- **Nature** : le README dit « a port of the classic DualShock Tools web-based calibration suite » (DS4, DS5, Edge, VR2). Le code C# reproduit la gestion d'état NVS, avec les mêmes états *locked*, *unlocked* et *pending_reboot* que l'outil web.
- **Problème de licence** : `LICENSE` = MIT « Copyright (c) 2026 Newbeginning-Games ». **L'avis de copyright de the_al exigé par la licence MIT d'origine n'apparaît nulle part** : ni LICENSE, ni NOTICE, ni crédit dans le README. Non-conformité probable.
- **Sécurité** : P/Invoke direct vers `hid.dll` de Windows, sans dépendance tierce, ce qui est sain. En revanche, le README annonce un « Flash utility — flash the controller firmware ». Dans `Ds5Controller.cs`, la méthode `Flash` semble enchaîner des opérations NVS plutôt qu'une mise à jour de firmware ; l'intitulé est donc ambigu, à éclaircir. Aucun binaire fourni.
- **Pour notre cible** : techniquement le plus proche d'un outil natif Windows 11, mais sans historique, sans tests ni retours. Il sert à lire une transposition C#, pas de base fiable.

### 2.7 flok/pydualsense

- **État** : MIT ; v0.7.5 du 2025-05-29 ; branches `dev`, `realign-codebase` et `gh-pages`. Le push de 2026-11-01 vient d'une branche Dependabot (`certifi`). 16 tickets ouverts, dont #66 (« Controller on Bluetooth mode breaks after using the library ») et #49 (Bluetooth).
- **Dépendances** : `hidapi-usb ^0.3.2` (Poetry), un paquet PyPI distinct du `hidapi` habituel de cython-hidapi : provenance à vérifier. **Un binaire `hidapi.dll` est versionné dans le paquet**, sans vérification d'origine ni de hachage de notre côté. Le README demande aussi de télécharger la DLL depuis les releases officielles de libusb/hidapi, ce qui est préférable. Le fichier `hidguardian.py` renvoie à HidGuardian, l'ancêtre déprécié de HidHide.
- **Fonctionnalités** : lecture des états (boutons, sticks, IMU, pavé tactile) ; sorties (LED, vibrations, gâchettes adaptatives). Il énumère `054C:0CE6` et `0DF2`. **Aucune calibration de stick.**
- **Réutilisable** : l'analyse du rapport d'entrée USB pour la mesure de dérive en Python ; la règle udev pour Linux.

### 2.8 DualSenseClient/DualSenseClient

- **État** : GPL-3.0 ; v1.0.0 stable le 2026-12-13, précédée de nightlies fréquentes. Mainteneur quasi unique : shazzaam7 (431 commits ; deux autres contributeurs à 1 commit). .NET 10 et Avalonia.
- **Dépendances** : HIDAPI (**`hidapi.dll` win-x64 embarquée comme ressource**) ; HidHide en option ; émulation via **USB/IP** (usbip-win2 sous Windows), et non via ViGEmBus. Le projet s'inspire de VIIPER.
- **Fonctionnalités** : éclairage, profils associés par adresse MAC, surveillance en temps réel, vibrations, gâchettes, audio, contrôleurs virtuels (Xbox 360, DS4, DualSense), masquage de la manette physique. Le README ne mentionne **aucune calibration de sticks**. Le support de l'Edge est « not yet verified on real hardware ».
- **Licence** : la GPL-3.0 interdit d'en réutiliser du code dans un projet MIT. Les idées et l'architecture restent utilisables.
- **Compatibilité** : DualSense USB sous Windows 10 ou ultérieur avec le runtime .NET 10.

### 2.9 libusb/hidapi

- **État** : actif ; 0.16.0 (2026-11-15), 0.15.0 (2025-05-18). Licence au choix de l'utilisateur : GPL-3.0, BSD ou licence HIDAPI d'origine (`LICENSE.txt`).
- **Rôle** : couche d'accès HID multiplateforme. Sous Windows, le backend utilise `hid.dll` et `SetupAPI` sans pilote supplémentaire, ce qui suffit pour une DualSense USB standard. Les rapports de fonctionnalité passent par `hid_get_feature_report` / `hid_send_feature_report`.
- **Problèmes connus côté DualSense** : #712 (2024, fermé), erreur `0x57` « parameter is incorrect » liée à des longueurs de rapport incorrectes dans un programme utilisateur sous Windows.
- **Réutilisable** : base recommandée pour un outil natif. Point de vigilance : obtenir la DLL depuis les releases officielles et vérifier son hachage.

### 2.10 DS4Windows et forks

- **Jays2Kings/DS4Windows** : original, archivé (dernier push 2023-12-31), aucune licence détectée par l'API.
- **Ryochan7/DS4Windows** : `GET /repos/Ryochan7/DS4Windows` renvoie **404 le 2026-12-15**. Le compte existe toujours (DS4Updater, DS4WindowsAPI, etc.). Le dépôt a été supprimé ou rendu privé ; la date et le motif ne sont pas vérifiés ici.
- **schmaldeo/DS4Windows** : fork de Jays2Kings, GPL-3.0, **archivé** ; le README commence par « DISCONTINUATION ». Dernière version v3.9.9 (2025-01-06).
- **Forks ou successeurs encore actifs (au 2026-12-15)** :
  - `hbashton/DS4Windows` (GPL-3.0, 434 ★, créé le 2026-05-29, version `VIIPERRC4.6.7` du 2026-10-09). Il se présente comme « DS4Windows 5 » et s'appuie sur VIIPER/USB-IP. C'est le plus crédible des successeurs visibles, à confirmer.
  - `ds4windowsapp/DS4Windows` (GPL-3.0, 278 ★, site `ds4-windows.com`, versions « ryochan7 » et « Official » du 2026-02-09). **Lien officiel avec Ryochan7 non établi** : prudence.
  - `CircumSpector/DS4Windows` (MIT, Nefarius, « reimagination », dernier push 2025-02-03, peu actif).
  - Forks de schmaldeo poussés en novembre et décembre 2026 (wojtulace, gwin7ok, Baba0bab, etc.) : 0 à 2 étoiles.
- **Signal de risque** : une recherche « DS4Windows » triée par date fait remonter des dépôts sans licence, au titre promotionnel (par exemple `Lanedahost50/DS4windows-Latest-2026`, « ⭐️ Fully Version… ») et aux pushes quotidiens. C'est le schéma typique des leurres de distribution de logiciels malveillants. Ce n'est pas vérifié : **ne rien télécharger de ces dépôts.**
- **Pertinence pour la dérive** : DS4Windows propose des zones mortes et des courbes logicielles, ce qui masque la dérive sans rien écrire en NVS. Il dépend historiquement de ViGEmBus, aujourd'hui retiré.

### 2.11 HidHide (nefarius)

- **État** : MIT ; dernière version v1.5.230.0 (2024-05-11) ; push le 2026-11-09. Le README contient un **avertissement anti-arnaque** : les seules sources officielles sont github.com/nefarius/HidHide et `*.nefarius.at`.
- **Rôle** : pilote filtre qui masque un périphérique HID aux applications non autorisées. Il sert à éviter les doubles entrées quand une manette virtuelle est utilisée.
- **Pertinence** : **à ne pas activer pendant une calibration**. Si HidHide masque la DualSense au navigateur ou à l'outil, la connexion échoue. Hypothèse raisonnable, non testée ici.

### 2.12 ViGEmBus (nefarius)

- **État** : **retiré** (« 🧟 THIS PROJECT HAS BEEN RETIRED 🧟 », déclaration de fin de vie sur docs.nefarius.at). Dépôt archivé. Les notes de la v1.22.0 (2023-11-02) indiquent « Removed updater entirely… Good bye ». BSD-3-Clause.
- **Pertinence** : ViGEmBus émule des manettes Xbox 360 et DS4 et ne joue aucun rôle dans la calibration. Pilote noyau non maintenu : à éviter dans une nouvelle chaîne d'outils sous Windows 11. Les successeurs passent par USB/IP (DualSenseClient, hbashton/DS4Windows).

### 2.13 Pilote Linux hid-playstation

- **Source** : `drivers/hid/hid-playstation.c`, `SPDX: GPL-2.0-or-later`, « Copyright (c) 2020-2022 Sony Interactive Entertainment ». Derniers commits sur le fichier : 2026-04-07 (boutons supplémentaires de l'Edge), 2026-04-17 (borne sur `num_touch_reports`), 2026-10-29 (conversion treewide).
- **Ce qu'il fait** : il lit les rapports de fonctionnalité de calibration **IMU** (gyroscope et accéléromètre), de firmware et d'appairage. Il initialise les sticks à 128 au repos. **Il n'écrit jamais de calibration de stick.**
- **Réutilisable** : référence faisant autorité, publiée par Sony, sur la disposition des rapports (tailles, identifiants, CRC Bluetooth). La GPL interdit de copier son code dans un projet MIT ; DriftCheck déclare d'ailleurs ne l'avoir que « consulté ».

### 2.14 SDL — pilote HIDAPI PS5

- **Source** : `src/joystick/hidapi/SDL_hidapi_ps5.c` (Zlib). Derniers commits sur le fichier : 2026-06-04, 2026-10-30 et 2026-11-04 (délai Bluetooth). SDL release-3.4.22 publiée le 2026-12-01.
- **Ce qu'il fait** : lit les capacités, la calibration IMU, le numéro de série et les informations de firmware ; gère LED, vibrations et gâchettes. **Aucune écriture de calibration des sticks.**
- **Pertinence** : de nombreux jeux et Steam Input lisent la DualSense par cette voie. La correction éventuelle d'une dérive y passe par les zones mortes du jeu. La licence Zlib, permissive, permet de réutiliser l'analyse des rapports.

---

## 3. Lecture transversale

1. **Une seule source du protocole d'écriture NVS : dualshock-tools (the_al).** sense-calibrator, DriftCheck, dualsense-doctor et DualShockTools en dérivent tous, et le déclarent, sauf DualShockTools qui omet l'attribution. Aucun projet de référence (hid-playstation, SDL, pydualsense, HIDAPI, DualSenseClient) n'écrit de calibration de stick.
2. **Le risque NVS documenté publiquement est surtout une mauvaise calibration récupérable** (sticks « à 100 % », dérive aggravée), corrigée en recalibrant ou en restaurant. Aucun ticket consulté ne démontre une brique définitive causée par le logiciel ; le cas #221 s'est résolu de lui-même. Les comportements à l'extinction et au débranchement restent **non confirmés sur matériel**, de l'aveu même de sense-calibrator (H10, H11) et de DriftCheck.
3. **Lacune commune** : aucun outil ne propose une sauvegarde hors ligne vérifiable de la calibration d'origine. Le ticket #311 de dualshock-tools est ouvert. C'est l'apport le plus utile à concevoir.
4. **Écosystème Windows en transition** : ViGEmBus est retiré, Ryochan7/DS4Windows a disparu de GitHub et schmaldeo est archivé ; les successeurs passent par USB/IP. Pour la calibration, rien de tout cela n'est nécessaire : WebHID ou HIDAPI sur `hid.dll` suffit avec une DualSense USB standard.
5. **Signaux de qualité faibles pour les projets de 2026** (un commit, zéro étoile, développement assisté par IA, absence de tests matériels) : ils servent de sources d'idées (garde-fous, grilles de tests), pas de dépendances.

## 4. Points réutilisables (licence compatible MIT)

| Idée | Source | Licence |
|---|---|---|
| Machine à états : référence → temporaire → vérification → confirmation tapée | DriftCheck | MIT |
| Grille de vérifications matérielles H0 à H15 | sense-calibrator `docs/hardware-checks.md` | MIT |
| Refus d'écrire si décalage sévère, amplitude incomplète ou manette muette | sense-calibrator | MIT |
| Écriture NVS désactivée par défaut, activation explicite | dualsense-doctor (MCP) | MIT |
| Historique et restauration de calibrations | dualshock-tools (+ proposition #311) | MIT |
| Disposition des rapports DualSense | SDL (Zlib) ; hid-playstation (GPL, lecture seulement) | Zlib / GPL |
| Accès HID natif sous Windows sans pilote | HIDAPI ; P/Invoke `hid.dll` | BSD (option) / — |

## 5. Incertitudes explicites

- Origine et contenu exacts des binaires `hidapi.dll` versionnés dans pydualsense et DualSenseClient : non hachés, non comparés aux releases officielles.
- Paquets PyPI `usb==0.0.83.dev0` (ds4-tools) et `hidapi-usb` (pydualsense) : provenance non vérifiée.
- Motif et date de disparition de `Ryochan7/DS4Windows` ; légitimité de `ds4windowsapp/DS4Windows` et `ds4-windows.com`.
- Effet exact de la « Flash utility » de GmMelissa/DualShockTools.
- Chargement réel de Google Tag Manager dans un build local de dualshock-tools.
- Toutes les promesses de sécurité des README (« zero network », vérification de l'écho, etc.) sont rapportées, **pas vérifiées en exécution**.
