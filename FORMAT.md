# Format d'une source d'installation HNH (format 1)

Une source est soit un **dossier privé** : disque local, clé USB, disque externe ou partage
réseau (`\\serveur\partage\…`) ; pour un partage protégé, c'est Windows qui demande le mot
de passe, le launcher n'en garde aucun. Soit **un autre PC de la maison qui partage ses mises
à jour** (son launcher ouvert, « Partager les mises à jour » en marche) : adresse
`hnh://NOM-DU-PC:51573`, protégée par un code (voir « Un PC de la maison qui partage », plus
bas). Il n'existe aucune source par Internet (la publication par le dépôt GitHub,
en préparation, est décrite à la fin).

## Disposition

```
<source>\hnh-source.json        le manifeste (écrit en dernier)
<source>\HNH Launcher.exe       le launcher, pour démarrer sur un PC neuf
<source>\fichiers\outil\...     l'outil (victory.exe, lanceur.ps1, DLL, nvidia-sdk…)
<source>\fichiers\jeu\...       les fichiers du jeu
<source>\fichiers\Lanceur.cmd, LISEZ-MOI.md
```

Fichiers de passage, présents seulement pendant une préparation :
`hnh-source.json.precedent` (l'ancien manifeste, mis de côté), `hnh-source.json.tmp`,
`hnh-source.en-cours.txt` (une ligne `chemin|taille|date|sha256` par fichier déjà copié,
pour reprendre) et des fichiers `*.partiel`. **Une source sans `hnh-source.json` n'est pas
finie** : le launcher refuse d'installer depuis elle et dit de relancer la préparation.

## Le manifeste `hnh-source.json`

JSON, UTF-8 sans marque d'ordre.

```json
{
    "format": 1,
    "date": "2026-12-04T15:12:07Z",
    "genere_par": "HNH Launcher 1.0.0",
    "launcher": { "version": "1.0.0", "fichier": "HNH Launcher.exe", "taille": 412672, "sha256": "…" },
    "outil": {
        "version": "HNH-2026.12.04.8",
        "nombre": 23,
        "taille_totale": 31457280,
        "fichiers": [
            { "chemin": "outil/victory.exe", "taille": 18873344, "sha256": "…", "modifie": "2026-12-04T10:00:00.0000000Z" }
        ]
    },
    "jeu": {
        "version": "109 fichiers, 208,6 Go",
        "nombre": 109,
        "taille_totale": 224001114630,
        "fichiers": [ { "chemin": "jeu/…", "taille": 0, "sha256": "…", "modifie": "…" } ]
    }
}
```

| Champ | Sens |
|---|---|
| `format` | 1. Un launcher refuse un format plus grand que celui qu'il connaît (« mets d'abord le launcher à jour »). |
| `launcher` | Version (`AssemblyVersion`, trois nombres), nom, taille et SHA-256 du launcher posé à la racine de la source. Sert à la mise à jour du launcher lui-même. Facultatif. |
| `outil.version` | Le texte avant la virgule de la première ligne de `outil\version-hnh.txt`. |
| `jeu.version` | Une étiquette libre (option `--etiquette-jeu`), sinon « N fichiers, taille ». |
| `chemin` | Relatif au dossier d'installation, avec des `/`. Les fichiers de la racine (`Lanceur.cmd`, `LISEZ-MOI.md`) sont rangés dans la partie `outil`. Dans la source, le fichier est à `fichiers\<chemin>`. |
| `taille` | En octets. |
| `sha256` | 64 chiffres hexadécimaux, minuscules, du fichier entier. |
| `modifie` | Date du fichier d'origine (UTC, ISO 8601). Le launcher la remet sur le fichier installé : c'est ce qui permet de dire « à jour » sans relire 209 Go. |
| `racine` | Facultatif : `"installation"` (défaut) ou `"donnees"` (le fichier va dans `%LOCALAPPDATA%\victory` et se trouve à `fichiers\@donnees\<chemin>`). Prévu, pas utilisé par la préparation actuelle. |

Un manifeste est **refusé en entier** si une entrée est douteuse : chemin absolu, `..`,
deux-points, nom réservé (`CON`, `NUL`…), empreinte illisible, fichier listé deux fois,
racine inconnue. Les champs inconnus sont ignorés.

## Ce qu'une source ne contient jamais

Ce qui appartient à un PC et à lui seul (jamais mis dans une source, jamais remplacé par une
mise à jour, jamais signalé « en trop ») :

- `outil\lanceur-reglages.json` ; tout le dossier `journal\` ; `images-enregistrees\` ;
  `outil\code-source\`, `outil\code-source-original\` ;
- les raccourcis `*.lnk` de la racine ; `outil\hnh-aide-*.dll` (compilés sur chaque PC) ;
- les copies de secours : `*.precedent`, `*.original`, `*.ancien`, `*.partiel`, `*.nouveau`,
  `*.refuse`, `*.tmp`, `*.tmp-hnh`, `*.avant-*`, `*.sauvegarde-*`, `*.ancien-*`,
  `*.HNH-AAAA.MM.JJ.N` ;
- rien de `%LOCALAPPDATA%\victory` (réglages, cache de shaders), sauf les fichiers DLSS :
  voir ci-dessous ;
- dans un paquet VODKA (`outil\hnh-vodka\`, `outil\vodka\`) : `VODKA\bindings.ini` (les touches),
  `game-dir.txt` (le chemin du jeu sur ce PC), `hnh-pc.ini` (console et fils de rendu de ce PC,
  1.5.0), `data\` (réglages et partie), `cache\` (tiré du jeu) et `logs\`. Voir « Le jeu sous VODKA » plus bas.

## Ce que la préparation ajoute

Pour qu'un PC neuf n'ait rien à installer, « Préparer une source » ajoute dans `fichiers\outil\` :

- `vcruntime140.dll` et `vcruntime140_1.dll`, pris dans `C:\Windows\System32` (s'ils ne sont
  pas déjà dans `outil\`) ;
- `nvidia-sdk\…`, pris dans `%LOCALAPPDATA%\victory\nvidia-sdk` (si `outil\nvidia-sdk`
  n'existe pas) ;
- `lanceur-app.ps1` (le pont entre le launcher et `lanceur.ps1`), si l'installation n'en a
  pas ou en a un plus ancien (ligne `# pont-version: N`) ;
- `configuration-requise.json` (seuils du diagnostic), si l'installation n'en a pas.

## Règles de copie

- Copie vers `<nom>.partiel`, par blocs de 4 Mo, vidée sur le disque à chaque multiple de
  64 Mo. Une copie interrompue reprend au dernier multiple de 64 Mo du fichier partiel ; le
  début est relu pour continuer le calcul de l'empreinte.
- Le fichier ne prend son vrai nom qu'une fois l'empreinte SHA-256 du fichier entier
  comparée à celle du manifeste. Empreinte différente : une seule nouvelle copie depuis le
  début, puis l'erreur est signalée.
- Avant de copier : place nécessaire = octets à copier + 3 Go sur le disque d'installation
  + 4 Go sur le disque de `%LOCALAPPDATA%` (shaders). Pour préparer une source : octets à
  copier + 1 Go.
- Les fichiers présents mais non listés sont seulement signalés. Rien n'est supprimé.

## En ligne de commande (sans fenêtre)

```
"HNH Launcher.exe" --preparer-source <dossier> [--installation <dossier>] [--etiquette-jeu <nom>] [--sans-relecture] [--resultat <fichier>]
```

Code de sortie 0 : source prête. 1 : préparation non finie (voir le fichier `--resultat` et le
journal). 2 : pas d'installation. Sans `--installation`, c'est le dossier où se trouve le
launcher, sinon la dernière installation connue.

## Un PC qui partage (protocole `HNH-PARTAGE`, version 2)

**Depuis la 1.5.3 (décision I, 13 déc. 2026) : plus rien d'un PC à l'autre.** Le launcher ne partage plus
rien et ne prend plus rien sur un autre PC : le partage ne démarre jamais (aucun port en écoute, même avec
`"partage_auto": true` dans `reglages.json`), ni recherche des PC, ni code, ni Radmin VPN, ni source sur un
autre PC (adresse `hnh://…`, dossier `\\PC\…`, lecteur réseau : ignorée, les réglages gardés tels quels). Le jeu
s'installe depuis un disque, une archive ou un dossier de ce PC ; une nouvelle version du launcher se prend sur
la page GitHub du projet. Le protocole ci-dessous dort dans le code, jamais appelé par le launcher
(interrupteur `EntrePc.Permis`, `src\EntrePc.cs` ; retour arrière : `PermisNormal = true`) ; seuls ses essais
le font tourner, en boucle locale.

**Liste positive (1.5.0, revue 37 point 3.4).** Le PC qui partage ne sert que **les fichiers du
jeu** (`jeu\**` de son installation, lu, jamais modifié ; ni copie `.partiel`, ni sauvegarde), au
format d'une source préparée, sans rien copier : il fait la liste à la demande, avec les
empreintes gardées dans `empreintes-*.json` (seul ce qui a changé est relu). Rien d'autre n'est
parcouru : ni `outil\` (l'atelier : `code-*`, `equipes`, `cible-*`, `symboles`, `hnh-larp` ; `gh`),
ni `references-copie`, `journal`, `tools`, ni les sauvegardes et données personnelles, ni le launcher.
Le launcher et HNH build ne passent que par la publication signée (`PUBLICATION`, `CONTENU` :
seulement les fichiers nommés dans son manifeste). L'autre PC se sert de la liste exactement
comme d'un dossier : comparaison, `.partiel`, reprise, contrôle SHA-256. (En 1.4.0, la liste
était celle d'une source préparée entière, outil compris.) Sous `jeu\`, une jonction, un lien
symbolique (dossier ou fichier) ou tout autre point d'analyse n'est ni suivi ni partagé : il est
sauté, et le journal le nomme (1.5.1, revue A, m3 ; `ServeurPartage.ListeDuJeu`). Le dossier
`jeu\` lui-même, s'il est une jonction (le jeu rangé sur un autre disque), est suivi.

La version 2 (HNH Launcher 1.4.0, 5 décembre 2026) remplace la version 1 (1.3.0) : partage
possible aussi par Radmin VPN, et une clé Diffie-Hellman par connexion. Les deux versions ne
se comprennent pas (`ERR VERSION`, ou pas de réponse à la recherche) : tous les PC passent en
1.4.0, le premier par un disque (« Préparer une source d'installation »).

**Par où.** TCP et UDP, port 51573, toutes les adresses de ce PC (IPv4 et IPv6). Le PC qui
partage regarde **par quelle carte réseau** arrive chaque connexion (en TCP, l'adresse de ce
PC où elle arrive ; en UDP, le numéro de la carte donné par `IP_PKTINFO`) :

- une carte de la maison (toute carte qui n'est pas un VPN) : les adresses privées seulement,
  `127/8`, `10/8`, `172.16/12`, `192.168/16`, `169.254/16`, `fe80::/10`, `fc00::/7` (les
  adresses IPv4 écrites en IPv6 comprises) ;
- la carte de **Radmin VPN** : seulement si le partage par Radmin VPN est permis sur ce PC
  (case « Partager aussi avec mes PC hors de la maison, par Radmin VPN » ;
  `"partage_vpn": "Radmin VPN"` dans `reglages.json`), et seulement les adresses du réseau de
  cette carte (même préfixe qu'une de ses adresses : `26.0.0.0/8` chez Radmin) ;
- toute autre carte de VPN ou de tunnel, reconnue à son nom ou à sa description (Tailscale,
  ZeroTier, Hamachi, WireGuard, OpenVPN, NordVPN…) ou à son type (PPP, tunnel) : rien.

Une connexion refusée est fermée sans réponse (notée au journal une fois par adresse).
Décocher la case, partage en marche, ferme aussi les connexions déjà ouvertes par Radmin VPN.
Le client ne demande qu'aux adresses privées et à celles du réseau de sa propre carte Radmin
VPN.

**Le jeu (`jeu/…`), depuis 1.5.0** (règle 22, 12 déc. 2026 vers 19 h 35 : il va du PC qui partage aux
autres PC par ce partage seulement). Il n'est listé et servi que par deux chemins :
- une connexion de la maison, dont l'adresse distante est privée et **sur le réseau de la
  carte où elle arrive** (le même sous-réseau) ;
- une connexion par Radmin VPN permis.
Sinon, `BONJOUR` ne le compte pas, `MANIFESTE` donne la liste sans le jeu, et `FICHIER` sur
`fichiers\jeu\…` répond `ERR MAISON`. De son côté, le client (`SourceReseau.JeuParIci`) ne prend
le jeu que d'une adresse de ce genre, vue de ses propres cartes. Un PC en 1.4.0 qui le listerait
quand même le voit retiré de la liste. Une source « dossier » sur un partage SMB (`\\PC\…`) ou
un lecteur réseau est lue sans le jeu.

**Sécurité de Windows : le launcher n'y touche pas** (1.5.1, contrôle qualité du 12 déc. 2026,
critère 4 ; décision du chef de projet). Il ne lit ni ne règle le pare-feu, Defender, les
exclusions ou le contrôle de compte : le bouton « Régler le pare-feu… », sa question au lancement
du partage, l'état lu dans Windows et son essai (`PareFeu.cs`, de la 1.4.0 à la 1.5.0) sont
retirés, et le launcher ne demande plus jamais de droits d'administrateur. Les deux règles
« HNH Launcher » créées le 5 déc. sur le PC qui partage, d'un clic, restent : le launcher n'y
touche pas, et le chemin de l'exe ne change pas. Les autres PC se connectent vers celui qui
partage : il ne leur faut aucune règle. Quand un autre PC ne trouve pas celui qui partage, le
launcher dit quoi vérifier (`SiUnPcNeTrouvePas`, `InstallJeu.ConseilMaison`) : le PC qui partage
allumé, « HNH Launcher » ouvert avec le partage en marche ; à la maison, le même réseau ; à
distance, Radmin VPN connecté des deux côtés ; le bon code. `Classement.Jamais` refuse tout
fichier dont le nom parle de Defender.

**Recherche.** Le client envoie `HNH-PARTAGE ?` en UDP à `255.255.255.255:51573` et à
l'adresse de diffusion de chaque carte de la maison et de sa carte Radmin VPN (les autres
cartes de VPN ne sont pas questionnées). Chaque PC qui partage répond
`HNH-PARTAGE 2 <port TCP> <nom du PC en base64>` ; par Radmin VPN,
`HNH-PARTAGE 2 <port TCP> -` (sans son nom), et rien pendant que Radmin VPN est suspendu
(codes faux, ci-dessous). Sans réponse (autre réseau, ou Windows qui bloque), on tape le nom ou l'adresse
du PC (par Radmin VPN, son adresse `26.x.y.z`).

**Le code.** 10 caractères tirés au hasard parmi `23456789ABCDEFGHJKLMNPQRSTUVWXYZ` (50 bits),
affiché `XXXXX-XXXXX` sur le PC qui partage, tapé une fois sur l'autre. Il ne passe jamais sur
le réseau. `K = PBKDF2-HMAC-SHA256(code, sel, 100 000 tours, 32 octets)` ; le sel
(16 octets) est tiré avec le code. Les deux PC gardent le code chiffré pour le compte
Windows (DPAPI) dans `reglages.json` ; il n'est jamais écrit au journal. Cinq codes faux de
suite depuis une adresse : refus pendant 1 minute, puis le double à chaque nouveau (30 min au
plus) ; un bon code remet le compte de cette adresse à zéro. Par Radmin VPN, chaque code faux
compte aussi pour tout le VPN : au 20e en 24 heures (fenêtre glissante), plus rien n'est
servi par Radmin VPN (ni réponse à la recherche, ni connexion : `REFUS`) jusqu'à ce que le
plus ancien de ces 20 ait 24 heures, ou jusqu'à ce que le partage soit relancé ; la maison
n'est pas touchée.

**Une demande par connexion** (lignes ASCII terminées par `\n`) :

```
client  : HNH-PARTAGE 2 <ec>
serveur : HNH-PARTAGE 2 <sel> <ns> <es> <nom-base64 | ->   (ou « HNH-PARTAGE 2 REFUS <secondes> »)
client  : <VERBE> <arg-base64 | -> <position | -> <nc> <mac>
serveur : PATIENCE <texte-base64>                          (zéro ou plusieurs : la liste se refait)
serveur : OK <longueur> <mac-réponse>   puis <longueur> octets chiffrés
          ou ERR <CODE | INCONNU | CHANGE | JEU | OCCUPE | VERSION | DEMANDE | MAISON> <texte-base64>
```

- `ec`, `es` : les clés publiques Diffie-Hellman (courbe P-256) du client et du serveur,
  tirées pour cette connexion seulement, puis jetées. En base64, les 72 octets d'un
  `BCRYPT_ECCPUBLIC_BLOB` : `ECK1`, 32 (sur 4 octets), X, Y. Une clé qui n'est pas un point
  de la courbe est refusée (`ERR DEMANDE`). `z` : le SHA-256 de la coordonnée X du point
  commun (ce que donne Windows, `DeriveKeyMaterial` avec SHA-256), en hexadécimal minuscule.
- Le nom du PC n'est donné qu'à une connexion de la maison ; par Radmin VPN, `-`.
- `ns`, `nc` : 16 octets au hasard (32 chiffres hexadécimaux) tirés par le serveur, puis par
  le client, à chaque connexion : une demande rejouée sur une autre connexion est refusée.
- Clé de la connexion : `Ks = HMAC-SHA256(K, "HNH-PARTAGE/2|session|sel|ns|nc|ec|es|z")`.
  Sans `z`, ce qu'on a vu passer sur le réseau ne permet ni d'essayer des codes, ni de rien
  déchiffrer, même avec le code.
- `mac = HMAC-SHA256(Ks, "HNH-PARTAGE/2|client|sel|ns|nc|VERBE|arg|position")`.
- `mac-réponse = HMAC-SHA256(Ks, "HNH-PARTAGE/2|serveur|sel|ns|nc|VERBE|arg|position|longueur|sha")`
  où `sha` est le SHA-256 du contenu en clair pour `BONJOUR` et `MANIFESTE`, `-` pour
  `FICHIER` (chaque fichier est contrôlé par l'empreinte du manifeste, lui-même signé). Le
  client refuse une réponse mal signée : un PC qui répond à la place de l'autre sans
  connaître le code ne peut rien lui faire installer.
- Contenu chiffré en AES-256, mode compteur : clé `HMAC-SHA256(Ks, "HNH-PARTAGE/2|chiffre|ns|nc")`,
  blocs de compteur = 8 octets nuls puis le numéro du bloc (64 bits, gros-boutiste), à partir
  de 0. Même longueur que le contenu en clair.

| Verbe | Argument | Réponse |
|---|---|---|
| `BONJOUR` | `-` | JSON : `nom`, `launcher`, `outil`, `jeu` (vrai : le jeu tourne sur le PC qui partage), `fichiers`, `taille`. |
| `MANIFESTE` | `-` | Le manifeste (format 1 ci-dessus), refait d'abord si des fichiers ont changé. Pendant une partie : la dernière liste, sans rien relire. |
| `FICHIER` | chemin dans la source, comme dans un dossier (`fichiers\outil\victory.exe`, `HNH Launcher.exe`) | Le fichier à partir de `position`. Seuls les fichiers de la liste sont servis (`INCONNU` sinon) ; un fichier changé depuis la liste : `CHANGE` ; pendant une partie : `JEU` (un envoi en cours s'arrête dans les 64 Mo si le jeu démarre). |

| `PUBLICATION` | `-` | (1.5.0) JSON : `nom` (la version), `manifeste` et `signature` (base64) de la dernière publication signée rangée dans `maj-hnh\publications\<version>\` sur ce PC (disposition des releases). `AUCUNE` s'il n'y en a pas. Le PC qui la reçoit contrôle lui-même la signature (clé HNH-Publication) : ce PC ne fait que porter. |
| `CONTENU` | base64 de `<version>/<sha256>` | (1.5.0) Le contenu d'empreinte `sha256` de cette publication, à partir de `position`. Seulement un contenu que son manifeste nomme (`INCONNU` sinon) ; jamais pendant une partie (`JEU`). Par la maison et par Radmin VPN permis, comme les fichiers hors du jeu. |

Au plus 8 connexions à la fois (`OCCUPE` au-delà). `maj-hnh\` (et donc les publications
rangées) n'est jamais dans la liste de `MANIFESTE`.

**Sans code**, en HTTP sur le même port, depuis une adresse de la maison seulement (par
Radmin VPN, rien : la connexion est fermée) : `GET /` donne une page qui explique quoi faire
(prendre `HNH Launcher.exe` dans les releases du dépôt `hnh-build`, puis l'onglet
« Téléchargement » avec le code). Depuis 1.5.0, **aucun fichier** sans le code, pas même le
launcher (`404`). Le jeu ne passe que par le protocole, avec le code.

## Le jeu sous VODKA (depuis le 12 déc. 2026)

La base du jeu est VODKA 0.6.3 (GPL-3.0-or-later). Le launcher cherche, dans l'installation et
dans cet ordre, les paquets `references-copie\vodka-0.6.3` (la copie de référence, celle que joue
« GTA 6 » sur le PC principal), `outil\vodka` (le paquet installé sur les autres PC) et
`outil\hnh-vodka` (notre build). L'ancienne base (`outil\victory.exe`) reste le secours. Le choix
est la clé `base_jeu` de `reglages.json` (données du launcher, propre à chaque PC) : la clé d'un
paquet, `secours`, ou vide (le premier paquet prêt). Un paquet choisi mais incomplet n'est pas
lancé : le premier paquet prêt, sinon le secours, prend sa place (et la page le dit).

Une seule partie, un seul `settings.ini` et un seul `bindings.ini` pour toutes les builds VODKA
(décision D1 du 12 déc. 2026) : ceux du **paquet commun**, le premier trouvé dans l'ordre ci-dessus.
Les pages du launcher lisent et écrivent ceux-là, quel que soit le paquet choisi.

Ce que le launcher lit et écrit dans le paquet commun :

| Fichier | Lu | Écrit |
|---|---|---|
| `data\7952987A\settings.ini` | image et réglages (le même fichier que le menu F10) | les lignes choisies seulement ; une copie `settings.ini.sauvegarde-<date>` par session. Sur le PC du banc, seulement l'image (le banc remet ses réglages de départ à chaque partie) |
| `VODKA\bindings.ini` | touches et souris (règles de `mnk.rs`) | la ligne de l'action changée ; « Touches d'origine » : le texte de VODKA, la ligne `Enabled` gardée ; une copie `bindings.ini.sauvegarde-<date>` par session |
| `data\7952987A\saves\` | | jamais : seulement copié |
| `data\7952987A\storage\` (les options du jeu : `settings\settings.xml`, `cloudcache`, ...) | | jamais : seulement copié |

Avant chaque partie lancée d'ici, la partie commune, les options du jeu et `settings.ini` sont
copiés dans `journal\sauvegardes-vodka\<paquet commun>\<AAAAMMJJ-HHMMSS>-<pourquoi>\` (`saves\`,
`storage\` depuis 1.5.1 (revue 55, point 2.1 : sur un autre PC, sans banc, cette copie est la seule),
`settings.ini`, `empreintes.txt` : une ligne `chemin | octets | SHA-256` par fichier, relue sur la
copie). Rien n'y est jamais effacé ni remis par le launcher. Ce qu'écrit une partie lancée d'ici va
dans `parties\<AAAAMMJJ-HHMMSS>-<partie|mesure>-<paquet>.txt` (données du launcher).

Le launcher ne lance pas une partie quand le jeu ou le banc tourne déjà (1.5.1, revue 55, point
2.2 ; le choix de l'image, lui, n'est grisé que pendant que `vodka.exe` tourne, pas entre deux
parties d'une série du banc : revue 64, remarque R1) : le jeu, ce sont les programmes dont le
nom est exactement `vodka.exe`, `victory.exe`, `larp.exe` ou `game_scarlett_master.exe` (pas
`vodka-launcher.exe`, `VODKA-Setup.exe`, ni les essais `larp_<crate>-<empreinte>.exe` des
équipes) ; le banc, un `powershell.exe` ou un `cmd.exe` dont la ligne de commande a `jouer.ps1`,
`lancer-suivant.ps1|.cmd`, `preparer-banc.ps1`, `lancer-tout.cmd` ou `LANCER-LE-BANC.cmd`, sans
`-Simuler` ni `/simuler` (comme `jouer.ps1`, `Get-SerieEnCours`). `essais.ps1` et `compiler.ps1`
attendent le même jeu.

La fin d'une partie lancée d'ici (1.5.1, revue 55, point 2.3) : si la fenêtre du jeu n'a jamais été
vue, que le lancement a duré moins de 3 minutes (`LancementVodka.DureePartie`) et que le code de
sortie n'est pas 0, le bandeau dit « Le jeu n'a pas démarré : » suivi du message de l'erreur (le
`throw` de `jouer.ps1` ou de `launch-banc.ps1`, recollé tel quel s'il était coupé par la console,
entre deux mots ou au milieu d'un long chemin sans espace : revue 64, point 2.1), sans le
bloc technique de PowerShell (« Au caractère… », « + … », « CategoryInfo… »). Après une partie jouée
(fenêtre vue, ou plus de 3 minutes) : « Partie terminée (code de sortie N) », suivi du message de
l'erreur s'il y en a une. Le détail (le résumé et le fichier de sortie) est dans la carte « Dernière
partie lancée d'ici (détail technique) ».

Les noms (1.5.1, revue 55, point 2.5) : le paquet `outil\vodka` installé sur un autre PC est « VODKA
0.6.3 (installé par le launcher) », version « VODKA 0.6.3 (skuza), tel qu'il est livré » (publié par
`publier.ps1 -AutresPC` depuis la copie de référence, sans `BUILD.txt`) ; avec un `BUILD.txt` (le
jour où ce sera notre build), « HNH build (installé par le launcher) » et son commit. Les chemins,
commandes et noms de fichiers que lit l'équipe sont dans les encadrés « Technique » des pages
(revue 55, point 2.6). L'essai `apercus-autre-pc` vérifie qu'aucun autre texte ne les dit sur les
pages du jeu vues sur un autre PC : Accueil, Lancement, Réglages du jeu (touches comprises), la
question « Touches d'origine » et le bandeau « n'a pas démarré ». Les autres pages (Diagnostic,
Installation et mises à jour, Vérifier et réparer, Rapport, Journal, Téléchargement) ne sont pas
contrôlées (revue 64, remarque R2).

« Continuer ma partie » (aussi le raccourci « GTA 6 », `--jouer`) :
- sur le PC du banc, pour `vodka` et `hnh-vodka` : `references-copie\banc-larp131\jouer.ps1
  -Paquet <paquet> -Image <1080|1440|4k|1440n>`. La partie est mesurée ; la partie, les réglages de
  départ et le manifeste des pipelines suivent la seule règle du banc ;
- ailleurs : `VODKA\launch-banc.ps1` du paquet, sans mesure ; pour un paquet qui n'est pas le
  paquet commun, avec `-Reglages "LARP_DATA_DIR=<commun>\data,LARP_MNK_BINDINGS=<commun>\VODKA\bindings.ini,LARP_RESOLUTION=<LxH>"`.
  Avec un `hnh-pc.ini` dans le paquet (PC installé par le launcher, 1.5.0), `-Reglages` porte aussi
  `LARP_SUBRENDER_WORKERS=<5..8>` (launch-banc.ps1 le pose après son « 8 »). La console est un
  argument de `vodka.exe` (`--console`, sans variable) : seule une `launch-banc.ps1` qui lit
  `hnh-pc.ini` la change ; la page dit celle que le jeu reçoit vraiment.

« Partie de mesure (bateau) » : `jouer.ps1 -Paquet <paquet> -Image <image> -Partie depart`, proposée
seulement quand `jouer.ps1` joue « depart » dans son propre dossier (`data-depart`). Essai :
`"HNH Launcher.exe" --essai-vodka <dossier d'essai> --modele <installation>` (étape `vodka` de
`essais.ps1`). Aperçus : `--apercus <dossier> --vodka` (le PC principal, sur une petite installation
copiée), et `--apercus <dossier> --vodka --autre-pc` (1.5.1, revue 55, point 2.7 : un autre PC,
sans banc ni secours, `hnh-pc.ini` en Series S, le matériel d'une carte de 8 Go et 16 Go de RAM ;
seulement sur une installation d'essai, un chemin qui contient `hnh-launcher-essai`) ; les textes
coupés et les mots de l'équipe hors de l'encadré « Technique » y sont des défauts.

## `outil\configuration-requise.json` (format 1)

Seuils du diagnostic. Trois groupes : `minimum` (en dessous : « ce qui bloque »),
`recommande` (en dessous : « ce qui limite les performances »), `pilotes`. Chaque entrée :

```json
"ram_go": { "valeur": 16, "verifie": false, "texte": "…" }
```

`verifie: false` veut dire « valeur provisoire, pas encore mesurée » : le launcher l'écrit
alors à côté du constat. Clés lues : `minimum` : `windows_build`, `coeurs`, `ram_go`,
`vram_go`, `espace_go`, `mesh_shaders`, `ssd` ; `recommande` : `windows_build`,
`coeurs_rapides`, `ram_go`, `vram_go`, `espace_go`, `nvme` ; `pilotes` : `age_max_mois`
(`valeur`), et `nvidia`, `amd`, `intel` avec `"version_conseillee": "621.47"` (vide : le
launcher ne juge le pilote que sur son âge). Une clé absente prend la valeur par défaut du
launcher ; le champ `texte` n'est là que pour qui lit le fichier. L'entrée `avx2` aussi : ce
n'est pas un seuil (l'outil ne démarre pas sans AVX2, le launcher le vérifie toujours).

État au 4 décembre 2026 : `avx2` et `mesh_shaders` sont vérifiés (mesurés sur le PC
principal) ; tout le reste est provisoire tant que le PC de test n° 2 n'a pas tourné.

## Publication par le dépôt GitHub (`hnh-publication`, format 1)

1.6.0 (branche `equipe/launcher/1.6.0-github`, plan `journal\atelier\plan-launcher-1.6.0.md`) : le
bouton « Télécharger le build » (`TelechargementBuild`) lit la dernière publication du dépôt
du build. Avant la 1.6.0, le code existait sans être appelé (plan `PLAN-GITHUB-INSTALLATION.md`).

Une publication est une release du dépôt (ou, pour les essais, un dossier rangé pareil).
Elle porte trois sortes de fichiers :

- `hnh-publication.json`, le manifeste (UTF-8 sans marque, au plus 4 Mo) :

```json
{
    "format": 1, "produit": "HNH build", "version": "HNH-2026.12.12.1",
    "date": "2026-12-12T16:30:00Z", "base": "VODKA 0.6.3, hnh-vodka 5ebc7a0b",
    "precedente": "", "launcher_minimum": "", "nombre": 2, "taille_totale": 5672232,
    "fichiers": [
        { "chemin": "HNH Launcher.exe", "taille": 798208, "sha256": "…", "classe": "a-nous" },
        { "chemin": "outil/vodka/D3D12/D3D12Core.dll", "taille": 4874024, "sha256": "…", "classe": "redistribuable" }
    ]
}
```

- `hnh-publication.sig`, sa signature : `{"format": 1, "algorithme": "ECDSA-P256-SHA256",
  "cle": "<16 chiffres hexadécimaux>", "signature": "<base64>"}`. ECDSA sur P-256, empreinte
  SHA-256, calculée sur les octets exacts du manifeste ; signature IEEE P1363 (64 octets).
  `cle` : le début du SHA-256 de la clé publique (blob `ECS1` de 72 octets).
- un fichier par contenu, nommé par son empreinte SHA-256 (minuscules, sans extension) : un
  contenu présent sous plusieurs chemins n'est publié et téléchargé qu'une fois.

**Champs ajoutés en 1.6.0** (facultatifs ; un launcher 1.5.x les ignore, un manifeste sans
runtime officiel ni fichier tiré du jeu s'écrit comme avant) :

| Champ | Où | Sens |
|---|---|---|
| `launcher_version` | manifeste | la version (trois nombres) du launcher publié |
| `source` | fichier | `depot` (par défaut) : nos contenus, dans la release ; `officiel` : un runtime de tiers, pris à sa source officielle ; `partage` : un fichier tiré du jeu (rendu traduit ; aussi le runtime Visual C++ posé à côté de vodka.exe), **jamais en ligne** : il vient avec le jeu (disque ou archive), et une mise à jour ne le demande jamais |
| `url` | fichier `officiel` | l'adresse https du fichier (ou de son archive) : seulement sous `https://api.nuget.org/v3-flatcontainer/microsoft.direct3d.d3d12/`, `https://github.com/NVIDIA/DLSS/` ou `https://github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK/` (`SourcesOfficielles.Origines`), sans paramètres |
| `dans` | fichier `officiel` | l'entrée de l'archive (`.nupkg`) à en sortir ; jamais `..`, ni absolue |
| `sha256_archive` | fichier `officiel` avec `dans` | l'empreinte de l'archive entière (vérifiée avant d'en sortir quoi que ce soit) |
| `taille_archive` | fichier `officiel` avec `dans` | sa taille, si elle est connue (sinon la somme des entrées sert d'estimation, et l'archive est bornée à 1 Gio) |
| `signataire` | fichier | le nom (CN) du certificat Authenticode attendu : `Microsoft Corporation`, `NVIDIA Corporation` ou `Advanced Micro Devices` ; obligatoire pour un programme ou une DLL `officiel` |

Un manifeste est aussi refusé en entier si une source est inconnue, si `url`, `dans` ou
`sha256_archive` vont avec autre chose que `officiel`, si une adresse sort des origines, si un
signataire est inconnu, si le launcher ne vient pas de `depot`, ou si un même contenu a deux
provenances. La release ne porte que les contenus `depot` (`ContenusPourGitHub`), le manifeste
et sa signature, `HNH.Launcher.exe` et l'archive des sources : ni le jeu, ni un fichier tiré du
jeu, ni un runtime de tiers. Les fichiers officiels connus (Agility SDK 1.620.2, DLSS 310.9.16,
FidelityFX SDK 2.4.0 : adresses, empreintes, tailles, signataires) sont dans
`SourcesOfficielles.Connus` ; `Publication.Preparer` les reconnaît par leur empreinte et les
marque `officiel` (refusés si leur Authenticode n'est pas bon), et marque `partage` les
chemins de `OptionsPublication.CheminsDuPartage`.

**1.7.0 (mission du 14 déc. 2026, paragraphe 7).** La release ne porte que nos fichiers : notre
`vodka.exe`, notre `launch-banc.ps1`, `BUILD.txt`, `SOURCES.txt`, le texte de la GPL (`LICENSE`)
et les notices de licence qui accompagnent `vodka.exe` (`licenses/`). Un fichier identique à un
fichier de la release officielle de VODKA (`VodkaOfficiel`, écrit par `vodka-officiel.py` depuis
`vodka-win64.zip` et son `SHA256SUMS.txt`) vient de cette release elle-même ; le runtime Visual C++
n'est plus publié (chaque PC prend celui de Microsoft : le launcher donne son lien officiel, sur un
clic). Une telle entrée s'écrit **sans** `source`, avec quatre champs que les launchers 1.6.x ne
connaissent pas et laissent de côté :

| Champ | Où | Sens |
|---|---|---|
| `vodka_url` | fichier | l'adresse de l'archive officielle : seulement sous `https://github.com/skuza-oss/vodka/releases/download/` (`SourcesOfficielles.PrefixeVodka`) |
| `vodka_dans` | fichier | l'entrée de l'archive (`shader-replace/….dxil`, `CHANGELOG.md`, `vodka.exe`…) ; un même contenu a toujours la même entrée |
| `vodka_sha256_archive` | fichier | l'empreinte de `vodka-win64.zip` (celle de son `SHA256SUMS.txt`) |
| `vodka_taille_archive` | fichier | sa taille en octets |

Un launcher 1.7.0 lit ces entrées comme `officiel` (archive téléchargée une fois, vérifiée, puis
chaque entrée vérifiée par son empreinte ; VODKA ne signe pas ses programmes : pour cette origine
seulement, un programme est admis sans signataire, tenu par les empreintes du manifeste signé). Un
launcher 1.6.x, lui, lit encore le manifeste (une origine inconnue lui ferait tout refuser, sans
mise à jour possible) : `launcher_minimum` vaut alors `1.7.0` (`Publication.LauncherReleaseVodka`),
et il prend d'abord le nouveau launcher, seul, avant tout autre fichier. Une mise à jour ne retire
pas d'un PC les trois DLL du runtime Visual C++ ni leur notice posées par une publication 1.6.x
(`MajDepot.GardeSurCePc`). `--regle-33` (`OptionsSetup.Regle33`) refait une publication comme la
1.6.1 (retour arrière).

**Lecture par le launcher 1.6.0** (`DepotGitHub`, aucune écriture sur GitHub) :
1. sans compte : `https://github.com/<dépôt>/releases/latest/download/hnh-publication.json`
   (l'étiquette de la release est lue dans la redirection), puis
   `releases/download/<étiquette>/<nom>` pour la signature et les contenus ; aucune demande à
   l'API ;
2. si GitHub répond 404 (dépôt qui ne se lit pas sans compte) : avec le jeton de ce PC, par
   l'API (`/repos/<dépôt>/releases/latest`, puis `/releases/assets/<id>` en
   `application/octet-stream`) ; sans jeton, la connexion par code d'une application GitHub
   (`ConnexionGitHub` ; le launcher ne porte que son Client ID, aucun secret, et rien tant
   qu'il est vide) ;
3. GitHub muet, injoignable ou qui limite les demandes : 5 s au plus au démarrage, puis la
   version installée se lance ; nouvel essai au démarrage suivant.

**Décisions H et I (13 déc. 2026).** Le build (tout sauf le jeu) ne se met à jour que par GitHub,
et les runtimes de tiers viennent de leur source officielle : un launcher 1.6.0 ne demande jamais
`PUBLICATION` ni `CONTENU` à un autre PC, même en secours, et aucun PC ne donne plus rien à un autre
(décision I). Un PC en 1.5.x passe à 1.6.0 par le lien `releases/latest/download/HNH.Launcher.exe`.
Les fichiers tirés du jeu viennent avec le jeu (disque ou archive) ; s'ils manquent, le launcher le
dit : « Des fichiers tirés du jeu manquent : ils viennent avec le jeu (disque ou archive). »

Les redirections sont suivies à la main (5 au plus), en https seulement, vers `github.com`,
`*.githubusercontent.com` ou `api.nuget.org` ; le jeton ne part qu'à l'API de GitHub, et
seulement au premier saut. 401 : le jeton de ce PC est effacé. 403 ou 429 avec la limite
atteinte : nouvel essai à l'heure dite, jamais en boucle. Les contenus viennent 4 à la fois,
reprennent à l'octet près (`Range`) dans `maj-hnh\telechargement\<sha>.partiel`, et ne
prennent leur nom qu'après le contrôle de l'empreinte puis, s'il y a un `signataire`,
d'Authenticode (WinVerifyTrust, puis le CN). Un contenu abîmé est retéléchargé seul, 3 fois au
plus ; une signature fausse arrête tout avant le moindre contenu. Pendant une partie, tout
s'arrête (morceaux gardés) et reprend à la fin.

Le launcher ne croit une publication que si la signature vient d'une des clés publiques
compilées dans l'application (`ressources\cles-publication.txt` : `<nom> <blob base64>` par
ligne ; `compiler.ps1` refuse tout ce qui n'est pas une clé publique). Un manifeste est refusé
en entier si un seul chemin est absolu, remonte (`..`), vise le jeu (`jeu/…`), un cache tiré
du jeu, un fichier propre à un PC, `maj-hnh/`, un programme ou un script de larp ou de VODKA,
s'il liste deux fois un fichier, si une taille n'est pas un entier ou une empreinte pas 64
chiffres hexadécimaux, ou s'il est d'un format plus récent. Une version plus ancienne que celle
en place n'est installée que sur demande expresse.

Sur chaque PC, dans le dossier d'installation (même disque : chaque fichier est posé par un
déplacement d'un seul geste) : `maj-hnh\installee\` (le manifeste signé en place),
`maj-hnh\telechargement\` (contenus nommés par empreinte, `.partiel` pendant le
téléchargement, reprise au dernier multiple de 64 Mo), `maj-hnh\application.json` (journal
d'une mise en place, écrit avant de toucher au moindre fichier : `en-cours`, `fini` ou
`retour`), `maj-hnh\retour\<version>\` (ce qu'a remplacé la mise en place de `<version>` :
`fichiers\…`, `avant.json`/`.sig`, `apres.json`/`.sig`, `application.json` ; deux gardés) et
`maj-hnh\mis-de-cote\` (fichiers inattendus trouvés par une réparation ou un retour : jamais
effacés). `maj-hnh\` est propre au PC : jamais dans une source ni dans une publication.

Le launcher se remplace toujours par son propre programme de mise à jour (`hnh-maj.exe`,
confirmation et retour arrière) : la publication le télécharge et le vérifie, sans le poser.
(1.6.0 : quand le launcher de l'installation n'est pas celui qui tourne, il y est posé d'un
seul geste après contrôle ; sinon `MajLanceur.LancerDepuisFichier` passe par `hnh-maj.exe`.)
Le jeton GitHub de chaque PC : `%LOCALAPPDATA%\HNH-Launcher\jeton-github.dat`, chiffré par
DPAPI pour le compte Windows (entropie `HNH-Launcher/github/1`), jeton « fine-grained »
(`github_pat_…`) ou, depuis 1.6.0, jeton d'application obtenu par la connexion par code
(`ghu_…`) ; jamais noté en clair ; les jetons classiques (`ghp_`, `gho_`, `ghs_`) sont refusés. En 1.5.1, il n'est plus demandé (interrupteur
`DemanderJetonGitHub` fermé, `PagesUnClic.cs` ; revue A, M2) : rien ne s'en sert tant que les
mises à jour par GitHub ne sont pas faites (revue A, M1). `JetonGitHub` et ses essais restent.

## Installation en un clic (1.5.0)

**Le journal `installation-hnh.json`**, dans le dossier d'installation (UTF-8, réécrit en
entier à chaque fichier fini : fichier temporaire, puis remplacement) :

```
{ "format": 1, "produit": "HNH build", "etat": "en-cours | arrete | echec | fini",
  "etape": 3, "etapes": { "1": "fait", "2": "fait", "3": "", "4": "echec", … "9": "" },
  "source": { "chemin": "D:\\Jeu | E:\\jeu.7z | hnh://PC-MAISON:51573", "genre": "dossier | disque | archive | reseau",
              "identite": "<genre>|<version>|<nombre>|<octets>", "version": "1.0.2.1", "prefixe": "",
              "code_protege": "<DPAPI, base64 | vide>" },
  "adopte": false, "deplace": false, "debut": "…", "mis_a_jour": "…", "fin": "…",
  "message": "…", "conseil": "…",
  "fichiers": [ { "chemin": "data/gros.bin", "taille": 0, "sha256": "…", "relu": true, "modifie": "…" } ] }
```

- `code_protege` : pour une source réseau, le code du partage, chiffré par DPAPI (ce compte
  Windows), pour reprendre sans le retaper ; vidé à `fini`. Jamais en clair.
- `fichiers` : chaque fichier du jeu fini, avec l'empreinte calculée pendant la copie ; `relu`
  quand l'étape 3 l'a relu sur le disque et retrouvé identique.
- Un journal d'une autre `identite` n'est jamais réécrit : son dossier est refusé.

**Le pointeur `installation-en-cours.json`**, dans les données du launcher : le dossier d'une
installation commencée (pour « Reprendre l'installation »), retiré à `fini`. Un verrou
`Local\HNH-Launcher-installation` empêche deux installations à la fois.

**L'onglet « Téléchargement »** (plan du 12 déc. vers 19h40) : un seul fichier
`HNH Launcher.exe`, téléchargé depuis les releases du dépôt `hnh-build`, installe tout.
Sur un PC sans le jeu : le dossier choisi (`InstallJeu.RefusDossier` : disque NTFS, la place,
ni Windows, ni les programmes, ni OneDrive ; une racine de disque devient `<disque>\GTA6-PC`),
le code affiché sur le PC qui partage, puis « Installer » : le PC qui partage est cherché sur les cartes privées
(maison, Radmin VPN), ou son adresse est tapée ; puis les 9 étapes. À l'étape 4, HNH build vient
du PC qui partage (`DepotPartage` : verbes `PUBLICATION` et `CONTENU`, signature et empreintes
contrôlées par `MajDepot`), sinon d'un pack à côté du launcher. Sur le PC qui a le jeu :
« Ce PC partage le jeu », avec le code.

**Avant tout, la carte graphique** (étape 1, avant de lire ou de copier quoi que ce soit) : sans
carte NVIDIA (fabricant lu comme le diagnostic : `VEN_10DE` ou « NVIDIA »), l'installation est
refusée avec la carte nommée et la raison, et le bouton « Installer quand même » (option
`MalgreCarte`, gardée pour « Réessayer » ; une reprise ne redemande pas). Sources, dans
`outil\code-vodka` (VODKA 0.6.3) : `README.md` (« An NVIDIA GeForce RTX card… AMD and Intel
cards are not supported »), `launcher\src-tauri\src\pcsetup.rs` (`check_gpu`). Le jeu exige en
plus Direct3D 12 niveau 12_0 (`crates\larp-gpu\src\host.rs`), les barrières améliorées
(`host.rs`, `enhanced_barriers`) et les shaders 6.6 (`crates\larp-shader\src\emit\host.rs`) :
VODKA le dit lui-même au lancement, le launcher ne regarde que le fabricant.

**Le profil de VODKA de chaque PC** (étape 6, revue 37 point 3.6) : `outil\vodka\hnh-pc.ini`, à
côté de `game-dir.txt`, écrit d'après le matériel (ASCII) :

```
console=series-x | series-s        series-x à partir de 11 Go de carte graphique, sinon series-s
subrender_workers=5..8             un par cœur rapide (ou par cœur), de 5 à 8
```

Les règles sont celles du lanceur de VODKA (`config.rs` : `series-x` ou `series-s` seulement,
`series-s` par défaut, de 5 à 8 fils, 8 par défaut ; `pcsetup.rs`, `recommended_preset` :
Series S sous 11 Go). Fichier propre au PC (`ParPc`, jamais partagé, publié ni réparé). Rien ne
l'écrit sur le PC principal : Series X et 8 fils, le profil verrouillé. `VODKA\launch-banc.ps1`
doit le lire (absent : `series-x` et `8`, comme avant) : sa nouvelle version est prête, pas
encore en place (voir le compte rendu de la tâche 7). D'ici là, seuls les fils passent (par
`-Reglages`), et l'écran de l'installation dit la console que le jeu recevra vraiment, lue dans
le `launch-banc.ps1` installé comme la page Lancement (`PaquetVodka.Console`) : « profil Series S
noté pour ce PC, pour plus tard : le jeu reçoit encore la Series X ; 6 fils de rendu » (revue 68,
R5 ; l'en-tête de `hnh-pc.ini` le dit aussi) (1.5.1, revue B, 2.4). Les réglages du jeu de départ d'un PC installé : le `settings.ini`
du banc (2K DLSS Qualité), écrit par « Continuer ma partie » s'il n'y en a pas ; le crochet
`InstallUnClic.ReglagesDeDepart` (un préréglage d'après le matériel) n'est pas encore branché.

**Les raccourcis** (étape 8) : `GTA 6.lnk` (le launcher avec `--jouer`, qui ouvre la fenêtre et
lance la partie comme JOUER) et `HNH Launcher.lnk`, sur le bureau et dans le menu Démarrer.
Leurs icônes, `outil\icones-jeu\gta6.ico` et `hnh-launcher.ico` (« HNH » écrit dessus ; 7
tailles, 256 à 16 pixels, en PNG), sont faites sur chaque PC à partir de
`jeu\xbs_logo_480.png`, lu en mémoire. `outil\icones-jeu\` et `outil\gh\` sont propres au PC :
jamais partagés, publiés ni vérifiés. L'icône intégrée à l'exe reste la nôtre
(`ressources\hnh-launcher-neutre.ico`).

**Le pack `HNH-Setup.zip`** (secours ; fait par `--preparer-setup`, jamais le jeu, ni un cache, ni des
réglages, ni un jeton ; jamais publié sur GitHub, où seul `HNH Launcher.exe` va : les messages de
l'installation ne renvoient plus vers lui, 1.5.1, revue A, m2) :

```
HNH-Setup.exe                    le launcher lui-même
LISEZMOI.html                    le guide en français simple
paquet\<version>\                publication format 1 (hnh-publication.json signé + fichiers)
```

Lancé depuis le dossier extrait, `HNH-Setup.exe` ouvre « Installer le jeu ». Lancé depuis
l'intérieur du zip (dossier temporaire), il le dit et demande d'extraire d'abord.

**La publication pour les autres PC** (décision D7) : la même disposition que `paquet\<version>\`,
rangée sur le PC qui partage dans `maj-hnh\publications\<version>\` et servie seulement par son
partage. Elle est faite par `publier.ps1 -AutresPC` à partir du paquet que joue « GTA 6 »
(`references-copie\vodka-0.6.3`, VODKA tel que publié : base « VODKA 0.6.3 (tel que publié) »,
sans `BUILD.txt`) : le launcher, `VODKA\` (sans `vodka-launcher.exe`, `bindings.ini`, `scripts`),
les textes de licence des runtimes (`--licences outil\hnh-vodka\VODKA` : D3D12, DLSS, FSR, pris
seulement si les fichiers du dossier sont les mêmes, noms et tailles) et le runtime Visual C++ ;
jamais `data`, `cache`, `logs` ni `game-dir.txt`. Signée par la clé `HNH-Publication` de Windows.

**La release GitHub** (décisions D6 et D8, `publier.ps1 -GitHub`, avec le feu vert du chef de
projet) : seulement `HNH Launcher.exe`. Le code va dans un commit « instantané » par version :
l'arbre du dernier commit (plus `README.md`, celui de `outil\gh\README-depot.md`), message
« HNH Launcher x.y.z » ; son parent est le dernier commit de GitHub, jamais l'historique local,
jamais de poussée forcée. `tools\audit-depot.py` passe sur l'instantané et sur chaque fichier de
la release ; tout code autre que 0 arrête avant GitHub.

En 1.5.1 (revue A : B1, B2, m1), `publier.ps1 -GitHub` :
- lance git et gh par `Lancer` : leurs lignes sur stderr n'arrêtent plus Windows PowerShell 5.1 ;
  le résultat est le code de sortie de chaque appel (B1) ;
- pose `GH_CONFIG_DIR=outil\gh\config`, `GIT_TERMINAL_PROMPT=0`, `GH_PROMPT_DISABLED=1` avant le
  premier appel vers GitHub ; git reçoit les identifiants de gh par `-c credential.helper=` puis
  `-c "credential.helper=!'<gh>' auth git-credential"` et `-c core.askPass=` (rien d'écrit dans la
  configuration de git) ; ils sont vérifiés d'abord par `git credential fill` (sans réseau, la
  réponse reste en mémoire : seul le nom du compte est noté) ; puis `ls-remote` et `fetch` de
  `main` vers `refs/hnh/github-main` : sans lui, arrêt (jamais d'instantané orphelin) (B2) ;
- le temps de `git credential fill`, met l'entrée de la console en UTF-8 sans marque, puis remet
  l'ancienne : dans une console en page 65001, PowerShell 5.1 mettait `EF BB BF` en tête et git
  refusait (« missing protocol field »). Un arrêt pour les identifiants garde ce que git a dit sur
  stderr, masqué (revue 68, P1 ; cas E de `essai-publier.ps1`, dans une console en 65001) ;
- compile hors de `sortie\` (`compiler.ps1 -Sortie <temp> -SansEssais`), copie l'exe dans le
  dossier du rapport et n'utilise plus que cette copie auditée ; son SHA-256 est revérifié juste
  avant la publication pour les autres PC et juste avant l'envoi de la release (m1) ;
- reprend où il en était : si le sommet de `main` sur GitHub (rang 0 sur la chaîne des premiers
  parents ; revue 68, R6) est déjà « HNH Launcher
  x.y.z » avec le même arbre, il sert d'instantané (aucun second commit) ; avec un autre arbre, ou
  plus bas dans l'historique, arrêt (changer de version). Puis le tag (sauté s'il désigne déjà
  l'instantané ; arrêt s'il désigne autre chose), la release (`gh release view` : absente, créée ;
  présente sans `HNH.Launcher.exe`, `gh release upload` ; en brouillon, `gh release edit
  --draft=false`), enfin `refs/hnh/publie`. Jamais de `--force`.
- Un arrêt (dans `publier.txt` du rapport) dit comment reprendre : la même commande, sans
  `-AutresPC` si la publication pour les autres PC est faite.
- `-UrlEssai file:///…` (avec `-Gh` d'un faux gh, `-GhConfig` et `-Rapports` d'essai, sans
  `-AutresPC`) : les essais seulement. `essai-publier.ps1` y fait passer tout le chemin contre un
  dépôt nu local et un faux gh (injoignable, sans identifiants, garde-fous, `-Simuler`, arrêts au
  tag, à la release, exe modifié, brouillon sans fichier, reprise, relance, autre contenu, version
  suivante, console en page 65001).
- Le dépôt porte `LICENSE`, le texte de la GPL-3.0 (copie octet pour octet de celui de VODKA
  0.6.3) : du code y est repris de VODKA (`TouchesVodka.cs`), et le `README.md` le dit (revue 68,
  P5).
- `-AutresPC -Simuler` montre la commande de la publication pour les autres PC telle que la vraie la
  lance (`--exe-launcher`, `--precedente`, `--jeu` compris : `Plan-AutresPC`, le même calcul pour
  les deux ; contrôle qualité du 12 déc. 2026, point 6 ; cas F de `essai-publier.ps1`).

Autres changements de la 1.5.1 (contrôle qualité du 12 déc. 2026) : la sécurité de Windows n'est
plus touchée (ci-dessus, « Sécurité de Windows ») ; la note de la carte du partage ne dit plus
que la page du navigateur « donne » le launcher (elle ne donne aucun fichier depuis la 1.5.0 : elle
renvoie à la page GitHub) ; le `LISEZMOI.html` dit ce que le code fait des réglages d'un autre PC
(ceux du PC principal au départ, à changer dans « Réglages du jeu ») ; la carte « Préparer une
source d'installation » n'est plus proposée (interrupteur `ProposerPreparerSource`, règle 22 :
plus de clé USB ; `--preparer-source` reste pour les essais).

**Nouvelle version à la main** (1.5.x, décision D13 ; la mise à jour automatique d'un PC installé
viendra plus tard, revue A, M1). Sur un autre PC, la page « Installation et mises à jour », la
page « Prêt à jouer », `LISEZMOI.html`, les notes de la release et le `README.md` du dépôt
(`outil\gh\README-depot.md`) disent : « Pour une nouvelle version, reprends HNH Launcher.exe sur la
même page GitHub. La mise à jour automatique viendra plus tard. » Puis les mêmes 7 gestes, mot pour
mot (`VuePrincipale.EtapesNouvelleVersion` ; `essai-publier.ps1` vérifie qu'ils sont les mêmes aux
4 endroits publiés ; revue 68, P2) :
1. fermer le launcher et le jeu (ouvert, son exe ne se remplace pas, et un second launcher ne fait
   que montrer la fenêtre du premier : mutex `HNH-Launcher-fenetre`) ;
2. prendre dans la release le fichier qui finit par .exe (GitHub le nomme `HNH.Launcher.exe` ; le
   navigateur en fait `HNH.Launcher (1).exe` s'il y en a déjà un dans Téléchargements) ;
3. « Ouvrir l'emplacement du fichier » sur l'icône « HNH Launcher » du bureau : elle vise
   `<dossier>\HNH Launcher.exe` (`InstallUnClic.Raccourcis`) ;
4. mettre l'ancien exe à la corbeille ;
5. y faire glisser le nouveau ;
6. le renommer : F2, « HNH Launcher », Entrée. F2 ne sélectionne que le nom, extensions cachées ou
   non : on obtient `HNH Launcher.exe`, même depuis « HNH.Launcher (1) » ;
7. le lancer par l'icône (SmartScreen : « Informations complémentaires », puis « Exécuter quand
   même », pour ce seul fichier).
Le nouvel exe retrouve seul l'installation (le dossier `jeu\` à côté de lui :
`Installation.EstUneInstallation`), les réglages de ce PC (`%LOCALAPPDATA%\HNH-Launcher`), la
sauvegarde et `hnh-pc.ini` ; `MajLanceur.AuDemarrage` n'agit pas (ni `--maj-ok`, ni mise à jour en
cours). Lancé ailleurs (Téléchargements), il retrouve aussi l'installation retenue
(`ReglagesAppli.Installation`), mais les raccourcis ouvrent toujours l'ancien exe.
Sur le PC principal (celui du banc, reconnu par `EtatVodka.BancJouer` comme pour la partie
mesurée), c'est l'équipe qui installe les nouvelles versions : à la place de la marche, la carte
« Version du launcher » le dit (revue 68, P4 ; les aperçus VODKA et ceux d'un autre PC écrivent la
ligne « Cartes de version » de `controle-textes.txt`, que `essais.ps1` vérifie).

**En ligne de commande** (sans fenêtre) :
`"HNH Launcher.exe" --installer-jeu <dossier | archive | hnh://PC:port> [--destination <d>] [--paquet <p>]` ;
`"HNH Launcher.exe" --preparer-setup <sortie> --vodka <outil\hnh-vodka | references-copie\vodka-0.6.3> --version HNH-… --cle-windows [--licences <dossier VODKA>] [--precedente <v>] [--redist-vc <dossier des DLL>] [--jeu <dossier du jeu, pour vérifier que rien n'en vient>] [--sans-zip] [--exe-launcher <exe>]`.
Une source réseau (`hnh://`) ne se fait que dans la fenêtre : le code n'est jamais passé en
argument, et sans lui l'étape 1 refuse.

## Coop 4 joueurs (même écran) (1.8.0)

Une troisième « version du jeu », à côté de « HNH build » et de « VODKA » : le mod 4PlayersCoop 1.1.0 de vyksav
(GPL-3.0-or-later), qui tourne sur LarpCity 1.2.4 avec son propre programme (`bin\larp-coop.exe`). Tous les joueurs
sont sur le même PC, devant le même écran : pas de jeu en réseau. Clé interne : `coop-4joueurs` ; réglages
`base_coop` et `coop_profil` (`auto`, `series-x`, `series-s`). Code : `src\Coop.cs`, `src\PagesCoop.cs`, essais
`src\EssaisCoop.cs` (`"HNH Launcher.exe" --essai-coop`, étape `coop` de `essais.ps1`).

**La liste du launcher fait foi** (`ManifesteCoop.ParDefaut()`, revue de sécurité du mod du 15 déc. 2026, C1) : trois
archives (nom, taille, SHA-256), sept fichiers du mod relus (`Verifies`) et les onze `.dll` connues de `bin\`
(`Bibliotheques`). Une seule version est acceptée, la 1.1.0 ; rien de ce que dit une release, même signée par nous, ne
change une empreinte, une taille ou une version.

| rôle | archive | octets | source |
|---|---|---|---|
| `base` | `larp-v1.2.4-windows-FULL.zip` | 133 985 603 | fichier du PC (son auteur ne la propose plus) ; notre release seulement si elle y est |
| `mod` | `4PlayersCoop-v1.1.0-Windows-x64.zip` | 8 591 389 | fichier du PC, notre release, ou la release 1.1.0 de son auteur |
| `source` | `4PlayersCoop-v1.1.0-Corresponding-Source.zip` | 47 670 757 | jamais installée : elle accompagne le mod quand il est dans notre release (GPL) |

**D'où vient une archive** (`Coop.Obtenir`), dans l'ordre : un fichier donné par « Choisir le fichier… » ; un fichier
du même nom (ou « nom (1).zip ») et de la bonne taille dans `outil\coop-4joueurs-archives`, Téléchargements, le
dossier du launcher ou la racine de l'installation (ces dossiers seulement, sans leurs sous-dossiers) ; notre release,
si sa liste dit que l'archive y est ; l'adresse de la release de l'auteur (HTTPS, seulement sous
`https://github.com/vyksav/4PlayersCoop/releases/download/`). Le réseau ne sert que sur un PC qui prend ses mises à
jour par GitHub (`MajParGitHubIci`). Un téléchargement est borné à la taille attendue. Dans tous les cas, la taille et
le SHA-256 sont vérifiés avant toute ouverture ; une archive qui n'est pas la bonne est refusée et laissée où elle est.
Jamais de téléchargement automatique : seulement sur le clic « Installer ».

**Installation** (`Coop.Installer`) : toutes les archives sont vérifiées d'abord ; l'extraction se fait dans
`outil\coop-4joueurs.nouveau` (chaque nom d'entrée validé avant d'écrire : jamais hors du dossier, ni lien, ni nom
réservé de Windows) ; de LarpCity, le préfixe `Larp/` est retiré et huit fichiers ne sont jamais sortis (le `.bat`
d'exclusion de l'antivirus, `configure.cmd`, `configure.ps1`, `launch.ps1`, `series-s.cmd`, `series-x.cmd`,
`update-from-old-folder.cmd` et `.ps1`) ; le paquet du mod va par-dessus ; les empreintes du launcher sont relues
(`Coop.Refus`) ; `profile\` (sauvegardes du coop) est repris de l'ancien dossier ; `game-dir.txt` et `options.ini` sont
écrits par le launcher (valeurs connues seulement : le script du mod met le contenu d'`options.ini` sans guillemets sur
une ligne de commande) ; l'ancien dossier est gardé à côté (`outil\coop-4joueurs.avant-<date>`), et remis si la mise en
place échoue. Marque : `outil\coop-4joueurs\hnh-coop.json`. Aucune règle de pare-feu, aucune élévation.

**Avant chaque partie** (`JouerCoop`) : `game-dir.txt` et `options.ini` réécrits s'ils ont changé ; `Coop.Refus` =
les 18 empreintes relues (`Abimes`) et rien d'inconnu (`Intrus` : autre chose que `story_probe.asi` dans
`runtime\shvi\plugins`, une `.dll` inconnue sous `bin\`, un dossier `LarpCity`) : au moindre écart, refus avec un texte
clair et « Réinstaller le coop » ; copie protégée des sauvegardes du coop (`GarderSauvegardes`). Lancement
(`Coop.Commande`) : `powershell.exe -NoProfile -ExecutionPolicy Bypass -File "<coop>\scripts\launch-coop.ps1"`
(`-SeriesS` sur les configs MOYENNE et BASSE, sauf choix contraire), par `LancementVodka.Lancer`, comme
`launch-banc.ps1` ; jamais `Play-Coop.cmd`. Les variables `LARP_*`, `VICTORY_*`, `SHVI_*` et `DARNER_*` de
l'environnement du launcher sont retirées ; celles que pose le script du mod (`LARP_NO_MODS=1`, `LARP_DATA_DIR`,
`VICTORY_SCRIPTHOOK_DIR`) ne sont ni retirées ni remplacées. Du paquet LarpCity, le launcher ne lance rien.

**La liste du coop d'une release** (`hnh-coop-4joueurs.json` et `hnh-coop-4joueurs.sig`, format 1, 64 Kio au plus),
signée comme une publication. Elle ne dit qu'une chose : lesquelles des archives du launcher sont dans la release
(nommées par leur SHA-256). Seuls les launchers 1.8.0 et suivants la demandent ; les précédents ne connaissent pas
ces noms.

```json
{ "format": 1, "produit": "hnh-coop", "cle": "coop-4joueurs", "nom": "Coop 4 joueurs (même écran)",
  "mod": "4PlayersCoop", "version_mod": "1.1.0", "auteur": "vyksav", "licence": "GPL-3.0-or-later",
  "base": "LarpCity 1.2.4", "launcher_minimum": "1.8.0",
  "archives": [ { "role": "mod", "nom": "…", "taille": 8591389, "sha256": "…", "release": true }, … ] }
```

`Coop.LireRelease` la refuse si la signature n'est pas reconnue, si elle demande un launcher plus récent, ou si elle ne
décrit pas exactement le pack du launcher (`MemePack` : même mod, même version, mêmes noms, tailles et SHA-256) ; la
liste du launcher sert alors seule.

**Publication : deux formes** (`preparer-release.ps1`, puis `publier.ps1`).
1. « Sans archive tierce » (par défaut) : rien du coop dans la release. Les launchers prennent le mod chez son auteur ou
   dans un fichier du PC, LarpCity dans un fichier du PC.
2. « Avec archives » (`preparer-release.ps1 -AvecArchives`, `publier.ps1 -Coop <dossier>`), seulement si le joueur le
   dit : les deux archives d'origine du mod, non modifiées (le paquet Windows et sa source correspondante, toujours
   ensemble), `COOP-SOURCES.txt` (origines, licences, où est le code source) et la liste signée. `publier.ps1` n'admet
   ces archives que par leur SHA-256 exact : `tools\audit-depot.py` refuse toute archive dans une release. L'archive de
   LarpCity ne part qu'avec `-AvecLarpCity` / `-CoopAvecLarpCity`.

**En ligne de commande** (sans fenêtre) :
`"HNH Launcher.exe" --preparer-coop <sortie> --archives <dossier des archives d'origine> --cle-windows [--avec-larpcity] [--resultat <fichier>]` ;
`preparer-release.ps1 -Exe <launcher> -Commit <commit> [-AvecArchives [-AvecLarpCity]] [-Simuler]` (aucun réseau) ;
`essai-compat-171.ps1 -Launcher171 <launcher 1.7.1 publié> -Publication <dossier> [-Coop <pack>]` (le 1.7.1, chargé
sans être lancé, lit la nouvelle publication avec et sans les fichiers du coop).

## Carte graphique perdue et journaux rassemblés (1.8.0)

Codes de sortie du jeu reconnus (`LancementVodka.CartePerdue`) : -2005270523 (0x887A0005, la carte a été retirée ou
son pilote a redémarré), -2005270522 (0x887A0006, la carte ne répond plus) et -2005270521 (0x887A0007, la carte a été
réinitialisée). Le message de fin de partie le dit en une phrase (`PhraseCartePerdue`) ; la fin de partie est notée
dans `<données du launcher>\derniere-partie.json` (`Plantages.NoterFinDePartie`), et « Dernier plantage » l'ajoute à son
analyse pendant 7 jours. Page « Rapport », bouton « Rassembler les journaux » (`Rapport.RassemblerJournaux`) : un seul
fichier `journaux-hnh-<date>.zip` dans Téléchargements (journaux du launcher, `play.log` et `crashes.log` de la version
choisie, la dernière fin de partie). Rien n'est envoyé.
