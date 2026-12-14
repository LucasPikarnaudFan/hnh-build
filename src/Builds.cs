// HNH Launcher (1.6.1, consigne du joueur du 13 déc.) : les trois builds qu'on choisit sur chaque PC.
//  - « HNH build » : notre build basé sur VODKA (la publication hnh-publication.json), choisi et téléchargé tout seul sur un
//    PC neuf ; il est installé à la racine de l'installation (outil\vodka), comme depuis la 1.6.0 ;
//  - « VODKA » : VODKA officiel (VodkaOfficiel.Version : 0.7.1 depuis la 1.7.0), tel que son auteur le publie (hnh-publication-vodka.json),
//    dans outil\vodka-officiel ; (1.7.0) ses fichiers viennent de la release de son auteur, jamais de la nôtre ;
//  - « Build d'avant » : notre ancienne base, HNH-2026.12.05.2, d'avant VODKA (hnh-publication-avant.json), dans
//    outil\build-avant ; sur le PC principal, c'est le secours (outil\victory.exe).
// Chaque build a sa propre publication signée dans la même release (les contenus, nommés par leur empreinte, sont communs),
// et sa propre racine : son manifeste installé, son retour arrière et ses téléchargements ne touchent pas les autres. Le
// choix ne touche jamais aux sauvegardes, ni au jeu, ni aux réglages des autres builds.
using System;
using System.IO;
using System.Linq;

namespace Hnh
{
    sealed class BuildDuJeu
    {
        public string Cle = "";          // « » : HNH build ; « vodka » ; « avant »
        public string Nom = "";
        public string Ligne = "";        // l'explication, en une ligne
        public string Dossier = "";      // sous l'installation (« » : l'installation elle-même)
        public string Manifeste { get { return Cle.Length == 0 ? ManifestePublication.NomFichier : "hnh-publication-" + Cle + ".json"; } }
        public string Signature { get { return Cle.Length == 0 ? ManifestePublication.NomSignature : "hnh-publication-" + Cle + ".sig"; } }
        public string Racine(string installation) { return Dossier.Length == 0 ? installation : Path.Combine(installation, Dossier); }
    }

    static class Builds
    {
        public static readonly BuildDuJeu Hnh = new BuildDuJeu { Cle = "", Nom = "HNH build", Ligne = "Notre build basé sur VODKA. C'est celui choisi par défaut.", Dossier = "" };
        public static readonly BuildDuJeu Vodka = new BuildDuJeu { Cle = "vodka", Nom = "VODKA", Ligne = "VODKA " + VodkaOfficiel.Version + " officiel, tel que son auteur le publie.", Dossier = @"outil\vodka-officiel" };
        public static readonly BuildDuJeu Avant = new BuildDuJeu { Cle = "avant", Nom = "Build d'avant", Ligne = "Notre ancienne base, HNH-2026.12.05.2, d'avant VODKA.", Dossier = @"outil\build-avant" };
        public static readonly BuildDuJeu[] Tous = { Hnh, Vodka, Avant };

        public static BuildDuJeu De(string cle) { return Tous.FirstOrDefault(b => b.Cle == (cle ?? "")) ?? Hnh; }
    }
}
