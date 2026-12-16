# HNH Launcher {version}

Pour nos PC. Usage strictement personnel.

1. Télécharge **HNH.Launcher.exe** ci-dessous (« Assets »).
2. Lance-le. Si Windows affiche « Windows a protégé votre ordinateur » : « Informations complémentaires », puis « Exécuter quand même ».
3. Onglet **« Téléchargement »** : choisis le dossier du jeu ou son archive, sur ce PC ou sur un disque branché ; le launcher installe le jeu (il lui faut environ 220 Go libres sur un disque de ce PC).

Le jeu ne vient jamais d'un site, d'un serveur de stockage ni de GitHub : chacun l'installe lui-même, depuis un disque, une archive ou un dossier de son PC. Il faut une carte graphique NVIDIA.

Sur un PC neuf, ce launcher installe le jeu, puis HNH build (ce qui fait tourner le jeu) depuis cette page, tout seul, sans clic de plus. Ensuite, les mises à jour viennent aussi de cette page.

Les autres fichiers de cette page (hnh-publication.json, hnh-publication-vodka.json, leurs signatures, et des fichiers dont le nom n'est fait que de chiffres et de lettres) servent aux mises à jour : le launcher les prend tout seul, il n'y a rien à en faire. Quand la page porte aussi les fichiers du coop (hnh-coop-4joueurs.json, sa signature, et COOP-SOURCES.txt, qui dit d'où vient le mod, sa licence et où est son code source), le launcher s'en sert tout seul de la même façon. Le fichier hnh-vodka-076-5168dd67-code-source.zip est le code source de notre vodka.exe (notre build sur VODKA 0.7.6, licence GPL-3.0) : nos changements, et l'adresse du code de VODKA 0.7.6 chez son auteur. Les « Source code (zip) » et « Source code (tar.gz) », que GitHub ajoute tout seul, sont le contenu de ce dépôt.

## Dans la 1.8.0

- **Un nouveau choix : « Coop 4 joueurs (même écran) »**, dans « Version du jeu », à côté de « HNH build » et de « VODKA ». Tous les joueurs sont sur ce PC, devant le même écran : une manette par joueur (le clavier et la souris comptent pour un). Dans le jeu : F8, puis P2, puis Créer P2. Pas de jeu en réseau. Mod de vyksav, version 1.1.0, sur LarpCity 1.2.4 : les FPS ne sont pas ceux du HNH build.
- **Rien du coop ne se télécharge tout seul** : il ne s'installe que si tu le choisis, dans son propre dossier, à côté des autres versions. Le jeu, les sauvegardes et les réglages des autres versions ne sont pas touchés ; le coop a ses propres sauvegardes, copiées à l'abri avant chaque partie.
- **D'où viennent les fichiers du coop.** Le launcher prend le mod (4PlayersCoop 1.1.0, licence GPL-3.0) sur la page de son auteur, ou dans un fichier que tu lui donnes. L'archive de LarpCity (larp-v1.2.4-windows-FULL.zip) n'est plus proposée par son auteur : il faut l'avoir déjà, dans « Téléchargements » ou donnée par le bouton « Choisir le fichier… ». Chaque fichier est vérifié (taille et empreinte) avant d'être ouvert ; un fichier qui n'est pas le bon est refusé.
- **Avant chaque partie en coop**, le launcher relit les fichiers du mod et refuse de lancer si l'un d'eux a changé ou si un fichier inconnu s'est ajouté ; « Réinstaller le coop » remet tout en place. Le bouton « Manuel du mod » ouvre les touches et les commandes du coop.
- **Le profil du coop** : Series X sur un PC de config GROSSE, Series S sur les autres ; le choix reste visible et se change d'un clic.
- **VODKA 0.7.6** : « HNH build » et « VODKA » sont en 0.7.6 depuis la mise à jour du 16 décembre ; cette version du launcher ne change pas le build du jeu.
- **Quand la carte graphique lâche le jeu** (code de sortie -2005270523), « Dernier plantage » et le message de fin de partie le disent en une phrase claire.
- **Nouveau bouton « Rassembler les journaux »** (page « Rapport ») : il fait un seul fichier zip dans « Téléchargements », avec les journaux du launcher et du jeu. Rien n'est envoyé nulle part : c'est toi qui choisis à qui le donner.

## Dans la 1.7.1

- **La config de chaque PC.** Au démarrage, le launcher lit la carte graphique (sa mémoire, comme VODKA la lit) et la RAM, et range le PC dans l'une des trois configs : GROSSE (2K natif, DLAA), MOYENNE (2K DLSS Qualité) ou BASSE (2K DLSS Équilibré, une image de plus). « Réglages du jeu », carte « Ce PC », montre la config, le matériel lu et la raison.
- **Les préréglages de ce PC**, passés à HNH build : « carte 12 Go » sur une carte de 12 Go (plus de place libre dans la mémoire de la carte) et « PC 16 Go » sur un PC de 16 Go de RAM (un peu plus de RAM libre). L'image de la config est posée une seule fois ; ensuite, l'image reste ton choix, à chaque partie. « Revenir aux réglages d'origine » enlève les préréglages et remet l'image d'avant ; « Remettre les réglages conseillés » les remet. « VODKA » se lance toujours tel que son auteur le publie.
- **Le PC principal ne change pas** : il reste en GROSSE, avec les réglages de ses parties mesurées.
- **Les versions affichées sont lues dans ce qui est installé** : la carte « Version du jeu » dit la version de VODKA de chaque build, jamais un numéro écrit d'avance. La date de compilation de HNH build s'affiche de nouveau.
- **Une copie du launcher restée ailleurs** (sur le Bureau, par exemple) ouvre le launcher installé quand il est plus récent qu'elle, à partir de cette version.

## Dans la 1.7.0

- **VODKA 0.7.1 partout.** « HNH build » est notre build sur VODKA 0.7.1, avec toutes nos améliorations ; « VODKA » est VODKA 0.7.1 tel que son auteur le publie. Le launcher lit la version de VODKA dans ce qui est installé.
- **Les fichiers de VODKA viennent de sa propre page.** Cette page ne porte plus que le launcher, notre vodka.exe, nos scripts et nos textes, le texte de la GPL et les notices de licence. Les fichiers officiels de VODKA (ses shaders, ses textes et, pour « VODKA », son vodka.exe) se téléchargent depuis la release officielle de VODKA 0.7.1 sur GitHub ; chacun est contrôlé (empreinte dans le manifeste signé) avant d'être mis en place. Les runtimes (DirectX 12 Agility SDK, DLSS, FidelityFX) viennent toujours de leur source officielle.
- **Le runtime Visual C++ de Microsoft n'est plus sur cette page.** S'il manque sur un PC, le launcher le dit et propose le bouton « Télécharger le runtime Visual C++ chez Microsoft » (le lien officiel de Microsoft, vc_redist.x64.exe) : avec ton accord, lance-le, installe, puis « Réessayer ». Un PC qui a déjà ces fichiers à côté de HNH build les garde. « VODKA » 0.7.1, compilé par son auteur avec un Visual C++ plus récent, prend celui de Windows : s'il est trop ancien, le launcher le dit, avec le même bouton.
- **Les touches de la 0.7.1** : klaxon (N), piquer et cabrer en avion (Maj et Ctrl), train d'atterrissage (G), et le choix « Adaptées par VODKA » ou « Telles quelles » pour la disposition des touches à pied.
- Un launcher 1.6 voit cette version et prend d'abord le nouveau launcher (1.7.0) ; la mise à jour reprend ensuite, à la réouverture.

## Dans la 1.6.2

- **Correctif : « Il manque : game-dir.txt. »** Sur un PC où HNH build est arrivé de cette page après le jeu (bouton « Télécharger le build », installation arrêtée avant la fin, ou PC installé avant la 1.6.1), le launcher n'écrivait pas game-dir.txt, la ligne qui dit à HNH build où est le jeu : le jeu ne se lançait pas. Le launcher l'écrit maintenant tout seul, juste après chaque installation de HNH build et à chaque ouverture, quand le jeu est à sa place (le dossier « jeu » de l'installation). Un game-dir.txt déjà là n'est jamais changé. Le jeu, les réglages et la partie ne sont pas touchés.

## Dans la 1.6.1

- **Un PC neuf reçoit HNH build tout seul.** L'installation en un clic installe le jeu (depuis ton disque, ton archive ou ton dossier), puis télécharge HNH build depuis cette page, juste après, sans clic de plus. Le jeu, lui, ne vient jamais de GitHub.
- **Trois builds au choix**, carte « Version du jeu » : « HNH build » (notre build basé sur VODKA, choisi par défaut), « VODKA » (VODKA officiel, tel que son auteur le publie : « Télécharger « VODKA » » le met à côté de HNH build) et « Build d'avant » (notre ancienne base, là où elle est déjà installée). Changer de build ne touche ni au jeu, ni aux sauvegardes, ni aux réglages des autres builds.
- **Tout ce que VODKA publie lui-même était sur cette page** (jusqu'à la 1.6.2) : les fichiers de sa release officielle, identiques octet pour octet, et le runtime Visual C++ de Microsoft avec sa notice de licence. Un fichier tiré du jeu sur un PC n'y est jamais.
- Après une mise à jour, le launcher montre la vraie quantité téléchargée. Un fichier tiré du jeu qui est là mais faux est dit « abîmé ».

## Dans la 1.6.0

- **Les mises à jour viennent de GitHub.** À l'ouverture, le launcher regarde la dernière version publiée sur cette page (5 secondes au plus : rien n'attend, « Jouer » reste possible). S'il y en a une nouvelle, un clic suffit : « Mettre à jour le build », sur l'accueil ou dans la carte « HNH build », en haut des pages « Téléchargement » et « Installation et mises à jour ».
- **Seul ce qui a changé se télécharge**, le launcher compris. Chaque fichier est contrôlé (signature et empreinte) avant d'être mis en place. « Pause » puis « Reprendre » ; un téléchargement coupé reprend où il en était. La version d'avant reste sur le PC : « Revenir à la version précédente ». « Vérifier les fichiers » relit chaque fichier du build et remet ce qui vient de cette page ou d'une source officielle ; un fichier tiré du jeu, lui, revient seulement avec le jeu (disque ou archive).
- **GitHub ne répond pas ?** Le launcher lance la version installée et réessaie plus tard (à la prochaine ouverture, ou à l'heure que GitHub donne).
- **Rien ne passe par un autre PC**, comme depuis la 1.5.3 : ni le jeu, ni les mises à jour.

## Dans la 1.5.3

Ce PC ne donne plus rien à un autre PC, et ne prend plus rien sur un autre PC. Le partage, la recherche des PC, le code et Radmin VPN sont retirés du launcher : plus aucun port ouvert, même si le partage était réglé pour démarrer tout seul. Le jeu s'installe depuis un disque, une archive ou un dossier de ce PC ; une nouvelle version du launcher se prend sur la page GitHub du projet. Le jeu, les réglages et la sauvegarde ne changent pas.

## Dans la 1.5.2

Textes revus dans le launcher, le guide et le paquet ; rien ne change dans le fonctionnement.

## Dans la 1.5.1

Le bouton « Régler le pare-feu » est retiré : le launcher ne touche plus jamais à la sécurité de Windows (ni pare-feu, ni Defender, ni contrôle de compte). Les règles déjà créées dans le pare-feu de Windows restent.

## Nouvelle version

Les nouvelles versions arrivent par GitHub : le launcher les cherche à chaque ouverture, puis « Mettre à jour le build » les installe en un clic. Seul ce qui a changé se télécharge, le launcher compris ; le jeu et les réglages de ce PC ne sont pas touchés. « Mettre à jour le build » est sur l'accueil quand une nouvelle version attend, et dans la carte « HNH build », en haut des pages « Téléchargement » et « Installation et mises à jour ».

Un launcher encore en 1.5 n'a pas ce bouton : il passe une seule fois à la 1.6.0, à la main, avec les gestes ci-dessous. Ensuite, les mises à jour se font par ce bouton.

1. Ferme le launcher et le jeu.
2. Sur la page GitHub de HNH, clique sur « Releases » (colonne de droite). Dans la version du haut, sous « Assets », clique sur le fichier qui finit par .exe (pas « Source code ») : il arrive dans Téléchargements. Si le navigateur dit qu'il n'est pas couramment téléchargé, choisis « Conserver ».
3. Fais un clic droit sur l'icône « HNH Launcher » du bureau, puis « Ouvrir l'emplacement du fichier » : c'est le dossier du launcher.
4. Dans ce dossier, fais un clic droit sur l'ancien « HNH Launcher », puis « Supprimer » (la petite corbeille).
5. Ouvre Téléchargements (dans le navigateur : « Afficher dans le dossier ») et fais glisser le fichier téléchargé dans le dossier du launcher.
6. Clique une fois sur ce fichier, appuie sur F2 (sur certains portables : Fn + F2), tape HNH Launcher, puis Entrée, même s'il s'appelle « HNH.Launcher (1) ».
7. Lance le launcher par l'icône « HNH Launcher » du bureau. Si Windows affiche « Windows a protégé votre ordinateur » : « Informations complémentaires », puis « Exécuter quand même », seulement pour ce fichier pris sur notre page GitHub. Même jeu, même sauvegarde, mêmes réglages : rien à réinstaller.
