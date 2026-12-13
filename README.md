# HNH

Le launcher HNH et son code, pour nos PC. Le jeu n'est jamais ici : aucun de ses fichiers.

## Installer le jeu sur un PC

1. Clique sur **Releases**, dans la colonne de droite de cette page, puis, sous « Assets », télécharge **HNH.Launcher.exe**.
2. Lance-le. Si Windows affiche « Windows a protégé votre ordinateur » : « Informations complémentaires », puis « Exécuter quand même ».
3. Va dans l'onglet **« Téléchargement »** : choisis le dossier où mettre le jeu, puis le disque externe, l'archive ou le dossier qui contient le jeu, puis clique sur **« Installer »**.
4. Le jeu ne passe jamais par Internet ni d'un PC à l'autre : il vient seulement du disque, de l'archive ou du dossier que tu as choisi. À la fin, les raccourcis « GTA 6 » et « HNH Launcher » sont sur ton bureau. Sur un PC neuf, le launcher installe le jeu, puis HNH build (ce qui fait tourner le jeu) depuis cette page, tout seul, sans clic de plus. Ensuite, les mises à jour de HNH build viennent aussi de cette page.

Il faut une carte graphique NVIDIA et environ 220 Go de libre sur le disque choisi.

## Trois builds au choix

Dans le launcher, carte « Version du jeu » :

- **HNH build** : notre build basé sur VODKA. C'est celui choisi par défaut, et celui qu'un PC neuf reçoit tout seul.
- **VODKA** : VODKA 0.6.3 officiel, tel que son auteur le publie. Un clic le télécharge depuis cette page, à côté de HNH build.
- **Build d'avant** : notre ancienne base, HNH-2026.12.05.2, d'avant VODKA, là où elle est déjà installée.

Changer de build ne touche ni au jeu, ni aux sauvegardes, ni aux réglages des autres builds.

## Les mises à jour

Depuis la version 1.6.0, le launcher cherche les mises à jour sur cette page à chaque ouverture. S'il y en a une, « Mettre à jour le build » l'installe en un clic : seul ce qui a changé se télécharge, le launcher compris ; le jeu, la sauvegarde et les réglages ne sont pas touchés.

Un launcher encore en 1.5 n'a pas ce bouton : il passe une seule fois à la 1.6.0, à la main :

1. Ferme le launcher et le jeu.
2. Sur la page GitHub de HNH, clique sur « Releases » (colonne de droite). Dans la version du haut, sous « Assets », clique sur le fichier qui finit par .exe (pas « Source code ») : il arrive dans Téléchargements. Si le navigateur dit qu'il n'est pas couramment téléchargé, choisis « Conserver ».
3. Fais un clic droit sur l'icône « HNH Launcher » du bureau, puis « Ouvrir l'emplacement du fichier » : c'est le dossier du launcher.
4. Dans ce dossier, fais un clic droit sur l'ancien « HNH Launcher », puis « Supprimer » (la petite corbeille).
5. Ouvre Téléchargements (dans le navigateur : « Afficher dans le dossier ») et fais glisser le fichier téléchargé dans le dossier du launcher.
6. Clique une fois sur ce fichier, appuie sur F2 (sur certains portables : Fn + F2), tape HNH Launcher, puis Entrée, même s'il s'appelle « HNH.Launcher (1) ».
7. Lance le launcher par l'icône « HNH Launcher » du bureau. Si Windows affiche « Windows a protégé votre ordinateur » : « Informations complémentaires », puis « Exécuter quand même », seulement pour ce fichier pris sur notre page GitHub. Même jeu, même sauvegarde, mêmes réglages : rien à réinstaller.

Le launcher reprend du code de VODKA (skuza), sous licence GPL-3.0-or-later : voir le fichier LICENSE. HNH build contient VODKA : les fichiers de sa release officielle (identiques octet pour octet) et son code source complet, tel que son auteur le publie, sont joints à chaque version, sous « Assets ». Le runtime Visual C++ de Microsoft y est aussi, avec sa notice de licence.

Usage strictement personnel, entre nos PC.
