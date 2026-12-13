# HNH Launcher {version}

Pour nos PC. Usage strictement personnel.

1. Télécharge **HNH.Launcher.exe** ci-dessous (« Assets »).
2. Lance-le. Si Windows affiche « Windows a protégé votre ordinateur » : « Informations complémentaires », puis « Exécuter quand même ».
3. Onglet **« Téléchargement »** : choisis le dossier du jeu ou son archive, sur ce PC ou sur un disque branché ; le launcher installe le jeu (il lui faut environ 220 Go libres sur un disque de ce PC).

Le jeu ne vient jamais d'un site, d'un serveur de stockage ni de GitHub : chacun l'installe lui-même, depuis un disque, une archive ou un dossier de son PC. Il faut une carte graphique NVIDIA.

Sur un PC neuf, ce launcher installe le jeu, mais pas encore HNH build (ce qui fait tourner le jeu) : il viendra de cette page avec la 1.6.1 (un pack HNH-Setup déjà sur ce PC marche aussi). Sur un PC qui a déjà HNH build, les mises à jour viennent de cette page.

Les autres fichiers de cette page (hnh-publication.json, sa signature, et des fichiers dont le nom n'est fait que de chiffres et de lettres) servent aux mises à jour : le launcher les prend tout seul, il n'y a rien à en faire. Le fichier vodka-0.6.3-code-source.zip est le code source de vodka.exe (VODKA 0.6.3, licence GPL-3.0). Les « Source code (zip) » et « Source code (tar.gz) », que GitHub ajoute tout seul, sont le contenu de ce dépôt.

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
