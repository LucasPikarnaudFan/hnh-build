// HNH Launcher : l'essai de la disposition VODKA (12 déc. 2026, tâche 16), sans fenêtre.
//   "HNH Launcher.exe" --essai-vodka <dossier d'essai> --modele <installation réelle, lue seulement>
// Les fichiers réels (paquets VODKA, banc, réglages) ne sont que lus : leurs empreintes sont prises
// avant et comparées après. Tout ce qui s'écrit va dans <dossier>. Rien n'y lance le jeu : le seul
// programme lancé est jouer.ps1 -Simuler (il ne fait que dire ce qu'il ferait), par la commande même
// de « Continuer ma partie » et de « Partie de mesure (bateau) », pour vérifier que le banc comprend
// ses mots (-Paquet, -Image, -Partie). Aucune touche n'est prise, aucune fenêtre n'est ouverte, aucun
// programme n'est copié dans le dossier d'essai.
// Le résultat va dans <dossier>\essai-vodka-resultat.txt ; le code de sortie est le nombre d'échecs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Hnh
{
    static class EssaisVodka
    {
        static readonly StringBuilder sortie = new StringBuilder();
        static int echecs, reussis;
        static string fichierResultat;

        static void Ecrire(string ligne)
        {
            sortie.AppendLine(ligne);
            Journal.Info("ESSAI-VODKA " + ligne);
            try { File.WriteAllText(fichierResultat, sortie.ToString(), new UTF8Encoding(true)); } catch { }
        }

        static void Titre(string t) { Ecrire(""); Ecrire("== " + t + " =="); }

        static bool Verif(string nom, bool bon, string detail = "")
        {
            if (bon) reussis++; else echecs++;
            Ecrire((bon ? "OK    " : "ECHEC ") + nom + (detail.Length > 0 ? " : " + detail : ""));
            return bon;
        }

        static string Sha(string f) { return Hachage.Fichier(f, null, CancellationToken.None); }

        static string Empreinte(string f)
        {
            var i = new FileInfo(f);
            return i.Exists ? i.Length + "|" + i.LastWriteTimeUtc.Ticks + "|" + Sha(f) : "absent";
        }

        static void Texte(string fichier, string contenu)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            File.WriteAllBytes(fichier, new UTF8Encoding(false).GetBytes(contenu));
        }

        static string Lu(string fichier) { return new UTF8Encoding(false).GetString(File.ReadAllBytes(fichier)); }

        // Ce qui ne doit pas changer dans l'installation réelle : seulement ce que le launcher, ou le
        // jouer.ps1 qu'il lance, peut écrire (revue 37, point 3.8 : les autres fichiers, que d'autres
        // sessions changent pendant l'essai, ne sont pas comptés). Les touches, les réglages, la partie,
        // game-dir.txt et le manifeste des paquets VODKA ; dans le banc, ce qu'écrit une partie
        // (image.txt, image-but.txt, saves-ecrites\, parties\) ; les réglages de l'ancien outil.
        static SortedDictionary<string, string> Instantane(string modele)
        {
            var l = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var fichiers = new List<string> { Path.Combine(modele, "outil", "lanceur-reglages.json") };
            foreach (string pq in new[] { @"outil\hnh-vodka", @"outil\vodka", @"references-copie\vodka-0.6.3" })
            {
                string r = Path.Combine(modele, pq);
                foreach (string f in new[] { @"VODKA\bindings.ini", "game-dir.txt", @"data\7952987A\settings.ini", @"data\larp\bindings.ini", @"cache\pipelines\blobs\warm-manifest-v1.bin" })
                    fichiers.Add(Path.Combine(r, f));
                foreach (string dossier in new[] { @"data\7952987A\saves", @"cache\pipelines\manifestes-image" })
                {
                    string d = Path.Combine(r, dossier);
                    if (!Directory.Exists(d)) { l[d] = "absent"; continue; }
                    foreach (string f in Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories)) fichiers.Add(f);
                }
            }
            string banc = Path.Combine(modele, "references-copie", "banc-larp131");
            foreach (string f in new[] { @"depart\image.txt", @"depart\image-but.txt" }) fichiers.Add(Path.Combine(banc, f));
            foreach (string f in fichiers) l[f] = Empreinte(f);
            foreach (string dossier in new[] { "saves-ecrites", "parties" })
            {
                string d = Path.Combine(banc, dossier);
                l[d] = Directory.Exists(d) ? string.Join("|", Directory.GetDirectories(d).Select(Path.GetFileName).OrderBy(x => x, StringComparer.OrdinalIgnoreCase)) : "absent";
            }
            l[Path.Combine(modele, "journal", "sauvegardes-vodka")] = Directory.Exists(Path.Combine(modele, "journal", "sauvegardes-vodka")) ? "présent" : "absent";
            return l;
        }

        public static int Lancer(string d, Arguments a)
        {
            fichierResultat = Path.Combine(d, "essai-vodka-resultat.txt");
            Programmes.JeuEnCoursEssai = () => false;
            Vodka.CeQuiTourneEssai = () => new List<string>();
            string modele = a.Valeur("modele");
            Ecrire("Essai VODKA de " + Appli.Nom + " " + Appli.VersionTexte + " dans " + d + " ; installation lue : " + modele + " ; LOCALAPPDATA = " + Chemins.LocalAppData);
            SortedDictionary<string, string> avant = null;
            try
            {
                avant = Instantane(modele);
                EtatVodka e = Detection(modele);
                Origines(modele, e);
                Reglages(d, e);
                Touches(d, e);
                Clavier();
                Choix(modele);
                Sauvegardes(d);
                Commandes(modele, e);
                Occupe();
                FinDeLancement();
                UnAutrePc(d);
                Vodka071(d, modele);
                CorrectifGameDir(d, modele);
                Config171(d, modele, e);
                Lot172(d, modele, e);
                Banc(d, e);
                MessagesLongs(d, e);
                ParPcEtReglages();
            }
            catch (Exception x) { Verif("l'essai VODKA va au bout", false, x.ToString()); }
            if (avant != null)
            {
                Titre("Installation réelle");
                SortedDictionary<string, string> apres = Instantane(modele);
                var diff = avant.Keys.Union(apres.Keys).Where(k => !avant.ContainsKey(k) || !apres.ContainsKey(k) || avant[k] != apres[k]).ToList();
                Verif("aucun fichier réel que le launcher peut toucher n'a changé (touches, réglages, partie, manifestes, banc)", diff.Count == 0, avant.Count + " entrées comparées" + (diff.Count > 0 ? " ; changés : " + string.Join(", ", diff) : ""));
            }
            Ecrire("");
            Ecrire("BILAN : " + reussis + " contrôle(s) bon(s), " + echecs + " en échec.");
            return echecs;
        }

        // ---------- Les paquets de l'installation réelle ----------

        static EtatVodka Detection(string modele)
        {
            Titre("Paquets VODKA de l'installation réelle (lus seulement)");
            EtatVodka e = Vodka.Lire(modele, "");
            foreach (PaquetVodka p in e.Paquets) Ecrire("  " + p.Cle + " : " + p.Dossier + " ; " + (p.Pret ? "prêt" : "il manque " + string.Join(", ", p.Manques)) + " ; " + p.Version);
            PaquetVodka h = e.De("hnh-vodka"), v = e.De("vodka");
            Verif("notre build est trouvé et prêt (outil\\hnh-vodka)", h != null && h.Pret, h == null ? "absent" : h.Pret ? h.Version : "il manque " + string.Join(", ", h.Manques));
            Verif("BUILD.txt est lu : commit et date de compilation", h != null && Regex.IsMatch(h.Commit, "^[0-9a-f]{6,40}$") && h.Compile.Length > 0, h != null ? h.Commit + " ; " + h.Compile : "");
            Verif("la copie de référence (celle que joue « GTA 6 ») est trouvée et prête", v != null && v.Pret, v == null ? "absente" : v.Version);
            Verif("3.3 : par défaut, la base est celle que joue « GTA 6 » (vodka), pas hnh-vodka", e.ModeVodka && e.Base == "vodka" && e.Actif == v && e.Repli == "", e.Base);
            Verif("D1 : le paquet commun (partie, réglages, touches) est vodka", e.Commun == v, e.Commun != null ? e.Commun.Cle : "aucun");
            Verif("le secours (outil\\victory.exe) est là", e.Secours, e.VersionSecours);
            Verif("le banc (jouer.ps1) est trouvé", e.BancJouer == Path.Combine(modele, "references-copie", "banc-larp131", "jouer.ps1"), e.BancJouer);
            Ecrire("  jouer.ps1 joue « depart » dans son propre dossier (revue 37, point 4.1 ; « " + Vodka.MarqueDepartSur + " » dans jouer.ps1) : " + (e.DepartSur ? "oui, « Partie de mesure (bateau) » est proposée" : "pas encore, « Partie de mesure (bateau) » n'est pas proposée"));
            EtatVodka s = Vodka.Lire(modele, Vodka.Secours);
            Verif("le choix « secours » quitte le mode VODKA", s.Base == Vodka.Secours && !s.ModeVodka, s.Base);
            EtatVodka n = Vodka.Lire(modele, "hnh-vodka");
            Verif("3.3 et D1 : le choix « hnh-vodka » lance notre build, la partie, les réglages et les touches restent ceux de vodka",
                n.Actif != null && n.Actif.Cle == "hnh-vodka" && n.Commun != null && n.Commun.Cle == "vodka" && n.Commun.Reglages == v.Reglages && n.Commun.Touches == v.Touches && n.Commun.Sauvegardes == v.Sauvegardes,
                (n.Actif != null ? n.Actif.Cle : "-") + " ; commun " + (n.Commun != null ? n.Commun.Dossier : "-"));
            Verif("hnh-vodka et vodka passent par le banc sur ce PC (partie mesurée)", e.PartieMesuree(h) && e.PartieMesuree(v) && !e.PartieMesuree(new PaquetVodka { Cle = "vodka-publie" }));
            EtatVodka x = Vodka.Lire(modele, "inconnu");
            Verif("un choix inconnu revient au paquet par défaut (vodka)", x.Base == "vodka", x.Base);
            if (h != null)
            {
                Verif("notre lanceur (launch-banc.ps1) donne la console Series X", h.Console() == "series-x", h.Console());
                Verif("game-dir.txt mène au jeu", File.Exists(Path.Combine(h.DossierJeu, "game_scarlett_master.exe")), h.DossierJeu);
            }
            if (v != null)
            {
                // (1.7.1, correctif de l'essai) Depuis la 1.7.0, « vodka » peut lancer un autre programme (outil\vodka071-tel-quel) :
                // les touches communes sont celles du dossier commun (D1), à côté du vodka.exe de la copie de référence.
                Verif("les touches communes sont celles du dossier commun (VODKA\\bindings.ini de la copie de référence : celles du menu F10 de « GTA 6 »)",
                    Vodka.Memes(v.Touches, Path.Combine(v.Donnees, "VODKA", "bindings.ini")) && File.Exists(v.Touches) && (!v.DonneesAPart || Vodka.Memes(v.Donnees, Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(e.BancJouer)), "vodka-0.6.3"))),
                    v.Touches + (v.DonneesAPart ? " (programme : " + v.Dossier + ")" : ""));
                Verif("la partie du joueur est dans le paquet commun (au moins un fichier)", Directory.Exists(v.Sauvegardes) && Directory.EnumerateFiles(v.Sauvegardes, "*", SearchOption.AllDirectories).Any(), v.Sauvegardes);
                string t = v.DerniereTaille();
                Verif("la taille de la dernière partie se lit dans play.log (ou pas encore de partie)", t == "" || Regex.IsMatch(t, @"^\d{3,5}x\d{3,5}$"), t.Length > 0 ? t : "aucune");
            }
            return e;
        }

        // ---------- Les textes d'origine : touches de VODKA, réglages de départ du banc ----------

        // DEFAULT_BINDINGS_INI dans mnk.rs : une chaîne Rust qui commence par « "\ » et une fin de ligne
        // (sautée, avec les espaces qui suivent) et finit à « "; ».
        static string DefautDeMnk(string mnk)
        {
            if (!File.Exists(mnk)) return null;
            string s = File.ReadAllText(mnk, Encoding.UTF8).Replace("\r\n", "\n");
            const string debut = "const DEFAULT_BINDINGS_INI: &str = \"\\\n";
            int i = s.IndexOf(debut, StringComparison.Ordinal);
            if (i < 0) return null;
            i += debut.Length;
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t')) i++;
            int j = s.IndexOf("\";", i, StringComparison.Ordinal);
            if (j < 0) return null;
            string corps = s.Substring(i, j - i);
            return corps.Contains("\\") || corps.Contains("\"") ? null : corps;
        }

        static void Origines(string modele, EtatVodka e)
        {
            Titre("Textes d'origine");
            string mnk = Path.Combine(modele, @"references-copie\vodka-0.6.3-source\vodka-0.6.3\crates\larp-hle\src\modules\gameinput\mnk.rs");
            string defaut = DefautDeMnk(mnk);
            Verif("les touches d'origine du launcher sont DEFAULT_BINDINGS_INI de VODKA 0.6.3, à l'octet près", defaut != null && defaut == TouchesVodka.TexteOrigine,
                defaut == null ? "introuvable dans " + mnk : Encoding.UTF8.GetByteCount(TouchesVodka.TexteOrigine) + " octets, " + TouchesVodka.TexteOrigine.Count(c => c == '\n') + " lignes");
            // (1.7.0) Et celles de la 0.7.1, si son code source est sur ce PC (lu seulement).
            string mnk071 = Path.Combine(modele, @"references-copie\vodka-main-20261214\source\vodka-main\crates\larp-hle\src\modules\gameinput\mnk.rs");
            string defaut071 = DefautDeMnk(mnk071);
            if (File.Exists(mnk071))
                Verif("1.7.0 : les touches d'origine de la 0.7.1 sont DEFAULT_BINDINGS_INI de son code source, à l'octet près", defaut071 != null && defaut071 == TouchesVodka.TexteOrigine071,
                    defaut071 == null ? "introuvable dans " + mnk071 : Encoding.UTF8.GetByteCount(TouchesVodka.TexteOrigine071) + " octets, " + TouchesVodka.TexteOrigine071.Count(c => c == '\n') + " lignes");
            else Ecrire("  (code source de VODKA 0.7.1 absent de ce PC : comparaison sautée)");
            foreach (PaquetVodka p in e.Paquets)
                if (File.Exists(p.Touches)) Ecrire("  " + p.Touches + " (VODKA " + (p.VersionVodka.Length > 0 ? p.VersionVodka : "?") + ") : " + (Lu(p.Touches) == TouchesVodka.TexteOrigineDe(p.VersionVodka) ? "les touches d'origine, à l'octet près" : "changé (à la main, ou par le menu F10)"));
            string depart = Path.Combine(modele, @"references-copie\banc-larp131\depart\settings-vodka.ini");
            Verif("le settings.ini de départ du launcher est celui du banc, à l'octet près", File.Exists(depart) && File.ReadAllBytes(depart).SequenceEqual(new UTF8Encoding(false).GetBytes(IniVodka.TexteDepart)), depart);
            var ini = new IniVodka(Path.Combine(Path.GetTempPath(), "absent-" + Guid.NewGuid().ToString("N"), "settings.ini"));
            Verif("au départ : 2K DLSS Qualité, génération d'images coupée, textures complètes", ini.Image() == ImageVodka.De("1440") && ini.Valeur("frame_generation") == "off" && ini.Valeur("texture_detail") == "full",
                ini.Valeur("resolution") + ", " + ini.Valeur("upscaler_mode") + ", génération " + ini.Valeur("frame_generation"));
            foreach (ReglageVodka r in ReglageVodka.Liste)
            {
                string val = ini.Valeur(r.Cle);
                if (val != null && r.Baisses.Contains(val)) Verif("le départ ne baisse pas la qualité (" + r.Cle + ")", false, val);
            }
            Verif("aucune valeur de départ ne baisse la qualité de l'image", ReglageVodka.Liste.All(r => ini.Valeur(r.Cle) == null || !r.Baisses.Contains(ini.Valeur(r.Cle))));
        }

        // ---------- settings.ini ----------

        static void Reglages(string d, EtatVodka e)
        {
            Titre("settings.ini (lu et écrit sur des copies)");
            string dossier = Path.Combine(d, "reglages");

            // Pas encore de fichier : celui du banc, avec l'image choisie.
            string f0 = Path.Combine(dossier, "absent", "settings.ini");
            var a = new IniVodka(f0);
            Verif("sans fichier : le texte de départ, l'image 2K", !a.Existe && a.Texte() == IniVodka.TexteDepart && a.Image() == ImageVodka.De("1440"));
            a.PoserImage(ImageVodka.De("4k"));
            a.Ecrire();
            string attendu = IniVodka.TexteDepart.Replace("resolution = 2560x1440\n", "resolution = 3840x2160\n").Replace("upscaler_mode = quality\n", "upscaler_mode = performance\n");
            Verif("l'image 4K écrite : seules resolution et upscaler_mode changent", Lu(f0) == attendu && !File.Exists(f0 + ".partiel") && Directory.GetFiles(Path.GetDirectoryName(f0), "settings.ini.sauvegarde-*").Length == 0);

            // Une copie du vrai fichier de la copie de référence (écrit par VODKA).
            PaquetVodka v = e.De("vodka");
            if (v != null && File.Exists(v.Reglages))
            {
                string f1 = Path.Combine(dossier, "reel", "settings.ini");
                Directory.CreateDirectory(Path.GetDirectoryName(f1));
                File.Copy(v.Reglages, f1, true);
                byte[] original = File.ReadAllBytes(f1);
                var r = new IniVodka(f1);
                Verif("la copie du vrai settings.ini se relit à l'identique", r.Erreur == "" && new UTF8Encoding(false).GetBytes(r.Texte()).SequenceEqual(original), original.Length + " octets ; image en service : " + (r.Image() != null ? r.Image().Nom : "autre"));
                string[] lignesAvant = Lu(f1).Replace("\r\n", "\n").Split('\n');
                foreach (ImageVodka im in ImageVodka.Toutes)
                {
                    r = new IniVodka(f1);
                    r.PoserImage(im);
                    r.Ecrire();
                    var relu = new IniVodka(f1);
                    string[] lignes = Lu(f1).Replace("\r\n", "\n").Split('\n');
                    bool resteTel = lignes.Length == lignesAvant.Length && lignes.Zip(lignesAvant, (x, y) => Regex.IsMatch(y, @"^\s*(resolution|upscaler|upscaler_mode)\s*=") || x == y).All(z => z);
                    Verif("image " + im.Nom + " écrite puis relue ; les autres lignes restent", relu.Image() == im && relu.Valeur("resolution") == im.Taille && relu.Valeur("upscaler_mode") == im.Mode && resteTel);
                }
                string[] copies = Directory.GetFiles(Path.GetDirectoryName(f1), "settings.ini.sauvegarde-*");
                Verif("une seule copie de sauvegarde par session, et c'est l'original", copies.Length == 1 && File.ReadAllBytes(copies[0]).SequenceEqual(original), copies.Length + " copie(s)");
            }
            else Ecrire("  (pas de settings.ini dans la copie de référence : essai sur le vrai fichier sauté)");

            // Les règles de file.rs et de Get-IniImage, une par une.
            string f2 = Path.Combine(dossier, "regles", "settings.ini");
            Texte(f2, "[picture]\nresolution = 1920x1080\nupscaler = dlss\nupscaler_mode = native\n\n[untested]\ndesired_fps = 60\n");
            var b = new IniVodka(f2);
            b.Poser("reflex", "on");
            Verif("une clé absente va après la dernière ligne de sa section", b.Texte() == "[picture]\nresolution = 1920x1080\nupscaler = dlss\nupscaler_mode = native\nreflex = on\n\n[untested]\ndesired_fps = 60\n");
            Texte(f2, "[picture]\nresolution = 1920x1080\nresolution = 3840x2160\nupscaler = dlss\nupscaler_mode = performance\n");
            b = new IniVodka(f2);
            Verif("deux lignes de la même clé : la dernière compte (comme VODKA)", b.Valeur("resolution") == "3840x2160" && b.Image() == ImageVodka.De("4k"));
            b.PoserImage(ImageVodka.De("1440"));
            Verif("l'image remplace chacune de ses lignes (comme Get-IniImage du banc)", b.Texte() == "[picture]\nresolution = 2560x1440\nresolution = 2560x1440\nupscaler = dlss\nupscaler_mode = quality\n");
            Texte(f2, "﻿[picture]\r\nresolution = 1920x1080 ; commentaire\r\nupscaler = dlss\r\nupscaler_mode = native\r\n");
            b = new IniVodka(f2);
            Verif("commentaire en fin de ligne ignoré", b.Valeur("resolution") == "1920x1080" && b.Image() == ImageVodka.De("1080"));
            b.Poser("frame_rate", "60");
            b.Ecrire();
            Verif("marque UTF-8 et fins de ligne CR LF gardées", Lu(f2) == "﻿[picture]\r\nresolution = 1920x1080 ; commentaire\r\nupscaler = dlss\r\nupscaler_mode = native\r\nframe_rate = 60\r\n");
            Texte(f2, "[audio]\nvolume = 5\n");
            b = new IniVodka(f2);
            b.Poser("hdr", "off");
            Verif("une section absente va à la fin", b.Texte() == "[audio]\nvolume = 5\n\n[picture]\nhdr = off\n" && b.Image() == null);
            Verif("les quatre images du banc ont ses tailles, modes et clés (1080, 1440, 4k, 1440n)", ImageVodka.De("1080").Taille == "1920x1080" && ImageVodka.De("1080").Mode == "native" && ImageVodka.De("2k").Taille == "2560x1440" && ImageVodka.De("1440p").Mode == "quality"
                && ImageVodka.De("2160p").Taille == "3840x2160" && ImageVodka.De("4K").Mode == "performance" && ImageVodka.De("natif").Cle == "1440n" && ImageVodka.De("1440n").Taille == "2560x1440" && ImageVodka.De("dlaa").Mode == "native"
                && ImageVodka.De(ImageVodka.ParDefaut).Cle == "1440" && ImageVodka.De("720") == null && string.Join(",", ImageVodka.DuBanc.Select(i => i.Cle)) == "1080,1440,4k,1440n" && ImageVodka.DuBanc.All(i => i.Banc));
            // (1.7.1) La cinquième, celle de la config BASSE : jamais donnée au banc (jouer.ps1 refuse un mot qu'il ne connaît pas).
            Verif("1.7.1 : une cinquième image, 2K DLSS Équilibré (1440e, 2560 × 1440, balanced, scène 1485 × 835), hors du banc, qui reçoit alors le 2K DLSS Qualité",
                string.Join(",", ImageVodka.Toutes.Select(i => i.Cle)) == "1080,1440,4k,1440n,1440e" && ImageVodka.De("1440e").Taille == "2560x1440" && ImageVodka.De("1440e").Mode == "balanced"
                && ImageVodka.De("1440e").Scene == "1485 × 835" && !ImageVodka.De("1440e").Banc && ImageVodka.De("equilibre") == ImageVodka.De("1440e") && ImageVodka.De("balanced") == ImageVodka.De("1440e")
                && ImageVodka.PourLeBanc(ImageVodka.De("1440e")).Cle == "1440" && ImageVodka.PourLeBanc(null).Cle == "1440" && ImageVodka.PourLeBanc(ImageVodka.De("1440n")).Cle == "1440n" && ImageVodka.PourLeBanc(ImageVodka.De("4k")).Cle == "4k");
            Verif("2K DLSS Qualité, 2K natif et 2K DLSS Équilibré se distinguent par le mode (même taille)", ImageVodka.Lue("2560x1440", "dlss", "quality") == ImageVodka.De("1440") && ImageVodka.Lue("2560x1440", "DLSS", "native") == ImageVodka.De("1440n")
                && ImageVodka.Lue("2560x1440", "dlss", "balanced") == ImageVodka.De("1440e") && ImageVodka.Lue("2560x1440", "dlss", "performance") == null && ImageVodka.Lue("2560x1440", "fsr", "native") == null && ImageVodka.Lue("1920x1080", "dlss", "native") == ImageVodka.De("1080"));

            // Les valeurs conseillées : jamais une baisse de qualité sur une carte de 16 Go.
            var grand = new Diagnostic { Choisie = new CarteGraphique { Nom = "carte d'essai", Fabricant = "nvidia", MemoireDediee = 16L << 30 } };
            var petit = new Diagnostic { Choisie = new CarteGraphique { Nom = "carte d'essai", Fabricant = "nvidia", MemoireDediee = 6L << 30 } };
            Verif("sur une carte de 16 Go, aucun conseil ne baisse la qualité", ReglageVodka.Liste.All(r => !r.Baisses.Contains(r.Conseil(grand)) && r.Choix.Any(c => c[0] == r.Conseil(grand))),
                string.Join(", ", ReglageVodka.Liste.Select(r => r.Cle + "=" + r.Conseil(grand))));
            Verif("génération d'images : coupée, conseillée seulement à partir de 60 FPS réels", ReglageVodka.Liste.First(r => r.Cle == "frame_generation").Conseil(grand) == "off" && ReglageVodka.Liste.First(r => r.Cle == "frame_generation").Phrase.Contains("60 FPS réels"));
            Verif("textures : un niveau plus bas conseillé seulement pour une carte de moins de 7,5 Go (6 Go ici)", ReglageVodka.Liste.First(r => r.Cle == "texture_detail").Conseil(petit) == "1 level down" && ReglageVodka.Liste.First(r => r.Cle == "texture_detail").Conseil(null) == "full");
            Verif("chaque réglage a sa phrase et son conseil", ReglageVodka.Liste.All(r => r.Phrase.Length > 40 && r.Pourquoi(grand).Length > 0 && r.Pourquoi(null).Length > 0));
        }

        // ---------- bindings.ini ----------

        static void Touches(string d, EtatVodka e)
        {
            Titre("bindings.ini (lu et écrit sur des copies)");
            string dossier = Path.Combine(d, "touches");
            var o = new TouchesVodka(Path.Combine(dossier, "absent", "bindings.ini"));
            Verif("sans fichier : les touches d'origine de VODKA", !o.Existe && o.EstLOrigine() && o.Actions.Count == 35);
            Verif("touches d'origine lues : Avancer W, Véhicule F, Sauter Espace et X, Concentration Verr. maj et bouton 4, frein à main Espace",
                string.Join(",", o.De("MoveUp").Jetons) == "W" && string.Join(",", o.De("Y").Jetons) == "F" && string.Join(",", o.De("X").Jetons) == "Space,X"
                && string.Join(",", o.De("Focus").Jetons) == "CapsLock,Mouse4" && string.Join(",", o.De("Handbrake").Jetons) == "Space" && string.Join(",", o.De("AircraftYawLeft").Jetons) == "Q");
            Verif("chaque touche d'origine est un nom que VODKA comprend", o.Actions.All(a => a.Origine.All(j => TouchesVodka.Code(j) > 0)));

            PaquetVodka h = e.De("hnh-vodka");
            string f = Path.Combine(dossier, "copie", "bindings.ini");
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            if (h != null && File.Exists(h.Touches)) File.Copy(h.Touches, f, true);
            else Texte(f, TouchesVodka.TexteOrigine);
            string original = Lu(f);
            var t = new TouchesVodka(f);
            Verif("la copie du fichier de notre build se lit", t.Erreur == "" && t.Existe, original.Length + " caractères" + (t.EstLOrigine() ? ", les touches d'origine" : ", changées"));
            TouchesVodka.Action av = t.De("MoveUp");
            av.Jetons = new List<string> { "Z" };
            t.PoserAction(av);
            t.Ecrire();
            Verif("Avancer = Z : la ligne est remplacée à sa place, le reste tel quel", Lu(f) == Regex.Replace(original, @"(?m)^MoveUp = [^\r\n]*", "MoveUp = Z"));
            string[] copies = Directory.GetFiles(Path.GetDirectoryName(f), "bindings.ini.sauvegarde-*");
            Verif("une copie de sauvegarde, l'original", copies.Length == 1 && Lu(copies[0]) == original);
            TouchesVodka.Action fr = t.De("Handbrake");
            fr.Jetons = new List<string> { "Space", "B" };
            bool refuse = false;
            try { t.PoserAction(fr); } catch (InvalidOperationException) { refuse = true; }
            Verif("une action à une seule touche refuse une liste", refuse);
            TouchesVodka.Action ph = t.De("Headlights");
            ph.Jetons = new List<string> { "Pomme" };
            refuse = false;
            try { t.PoserAction(ph); } catch (InvalidOperationException) { refuse = true; }
            Verif("un nom de touche inconnu de VODKA est refusé (il couperait tout le clavier en jeu)", refuse);
            ph.Jetons.Clear();
            t.PoserAction(ph);
            Verif("une action sans touche s'écrit « none »", Regex.IsMatch(t.Texte(), @"(?m)^Headlights = none\r?$") && t.De("Headlights").Jetons.Count == 0);

            string g = Path.Combine(dossier, "regles", "bindings.ini");
            Texte(g, "﻿YawLeft = Z\r\nRB = Q\r\nRB = Mouse5\r\naircraft_yaw_left = X\r\nLB = none\r\nLB = Tab\r\nLT = Mouse2\r\nLT = none\r\nEnabled = 0\r\n");
            var r = new TouchesVodka(g);
            Verif("alias et dernière ligne d'une action à une touche (aircraft_yaw_left, YawLeft)", string.Join(",", r.De("AircraftYawLeft").Jetons) == "X");
            Verif("les lignes d'un bouton s'ajoutent (RB = Q puis RB = Mouse5)", string.Join(",", r.De("RB").Jetons) == "Q,Mouse5");
            Verif("« none » puis une touche, une touche puis « none » : la touche reste", string.Join(",", r.De("LB").Jetons) == "Tab" && string.Join(",", r.De("LT").Jetons) == "Mouse2");
            Verif("une action absente : rien pour un bouton, sa touche pour une action à une touche, Verr. maj pour Concentration",
                r.De("MoveUp").Jetons.Count == 0 && string.Join(",", r.De("Handbrake").Jetons) == "Space" && string.Join(",", r.De("Focus").Jetons) == "CapsLock");
            TouchesVodka.Action yaw = r.De("AircraftYawLeft");
            yaw.Jetons = new List<string> { "A" };
            r.PoserAction(yaw);
            r.Ecrire();
            Verif("la première ligne (alias compris) est remplacée, les suivantes retirées ; CR LF gardé, marque UTF-8 ôtée (comme VODKA)",
                Lu(g) == "AircraftYawLeft = A\r\nRB = Q\r\nRB = Mouse5\r\nLB = none\r\nLB = Tab\r\nLT = Mouse2\r\nLT = none\r\nEnabled = 0\r\n");
            r = new TouchesVodka(g);
            r.RemettreOrigine();
            r.Ecrire();
            var lignesOrigine = TouchesVodka.TexteOrigine.Split('\n').ToList();
            lignesOrigine.Insert(3, "Enabled = 0");
            Verif("« Touches d'origine » : le texte de VODKA, la ligne Enabled = 0 gardée (comme son lanceur)", Lu(g) == string.Join("\n", lignesOrigine) && new TouchesVodka(g).Actions.All(x => x.Jetons.SequenceEqual(x.Origine)));
            r = new TouchesVodka(g);
            Verif("la souris : sensibilité et axe vertical lus", r.Reglage("AimSensitivity", "MouseSensitivity") == "0.0015" && TouchesVodka.Flag(r.Reglage("InvertY")) == false);
            r.Poser("AimSensitivity", new[] { "MouseSensitivity" }, "0.002");
            Verif("la sensibilité écrite à sa place", Regex.Matches(r.Texte(), @"(?m)^AimSensitivity = ").Count == 1 && r.Reglage("AimSensitivity") == "0.002");

            // Les noms de touches : ceux de VODKA (vk_name, key), dans les deux sens.
            var faux = new List<string>();
            for (int vk = 1; vk < 255; vk++) { string n = TouchesVodka.NomVodka(vk); if (TouchesVodka.Code(n) != vk) faux.Add(vk.ToString("X2") + "=" + n); }
            Verif("chaque code de touche a un nom que VODKA relit en ce code", faux.Count == 0, faux.Count == 0 ? "254 codes" : string.Join(", ", faux.Take(10)));
            string refus;
            bool reserves = new[] { 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0xDB, 0xDD, 0x5B, 0x2C }.All(vk => TouchesVodka.JetonDe(vk, out refus) == null);
            Verif("les touches de VODKA (F5 à F10, sensibilité) et de Windows sont refusées", reserves);
            Verif("Maj, Ctrl, Alt de gauche ou de droite : les deux côtés, comme l'origine", TouchesVodka.JetonDe(0xA1, out refus) == "Shift" && TouchesVodka.JetonDe(0xA2, out refus) == "Ctrl" && TouchesVodka.JetonDe(0xA4, out refus) == "Alt");
            Verif("les clics restent ; les boutons de côté se prennent", TouchesVodka.JetonDe(1, out refus) == null && TouchesVodka.JetonDe(5, out refus) == "Mouse4" && TouchesVodka.JetonDe(6, out refus) == "Mouse5");
            Verif("une lettre, Espace, une flèche", TouchesVodka.JetonDe('Z', out refus) == "Z" && TouchesVodka.JetonDe(0x20, out refus) == "Space" && TouchesVodka.JetonDe(0x26, out refus) == "Up");
        }

        // ---------- La disposition du clavier ----------

        static void Clavier()
        {
            Titre("Disposition du clavier (lue dans Windows ; aucune touche n'est prise)");
            ClavierWindows.Disposition act = ClavierWindows.Active();
            List<ClavierWindows.Disposition> inst = ClavierWindows.Installees();
            Ecrire("  active pour ce programme : " + act.Nom + " ; installées : " + string.Join(", ", inst.Select(x => x.Nom)));
            Verif("la disposition active est lue", act.Code.Length == 8 && act.Genre.Length > 0, act.Nom);
            Verif("les dispositions installées sont lues, l'active en fait partie", inst.Count >= 1 && inst.Any(x => x.Hkl == act.Hkl), inst.Count + " disposition(s)");
            foreach (ClavierWindows.Disposition x in inst)
                Ecrire("  si " + x.Nom + " est active : W = « " + ClavierWindows.Nom("W", x, inst) + " », A = « " + ClavierWindows.Nom("A", x, inst) + " », Q = « " + ClavierWindows.Nom("Q", x, inst) + " », [ = « " + ClavierWindows.Nom("LBracket", x, inst) + " », ] = « " + ClavierWindows.Nom("RBracket", x, inst) + " »");
            ClavierWindows.Disposition az = inst.FirstOrDefault(x => x.Genre == "AZERTY"), qw = inst.FirstOrDefault(x => x.Genre == "QWERTY");
            if (az != null && qw != null)
            {
                Verif("QWERTY active, AZERTY installée : W se dit « W (Z sur un clavier AZERTY) »", ClavierWindows.Nom("W", qw, inst) == "W (Z sur un clavier AZERTY)", ClavierWindows.Nom("W", qw, inst));
                Verif("AZERTY active : W se dit « W (Z sur un clavier QWERTY) »", ClavierWindows.Nom("W", az, inst) == "W (Z sur un clavier QWERTY)", ClavierWindows.Nom("W", az, inst));
                Verif("QWERTY active : A se dit « A (Q sur un clavier AZERTY) »", ClavierWindows.Nom("A", qw, inst) == "A (Q sur un clavier AZERTY)", ClavierWindows.Nom("A", qw, inst));
            }
            else Ecrire("  (pas à la fois une disposition AZERTY et une QWERTY sur ce PC : les noms croisés ne sont pas vérifiés)");
            Verif("touches sans caractère, chiffres, souris", ClavierWindows.Nom("Space", act, inst) == "Espace" && ClavierWindows.Nom("CapsLock", act, inst) == "Verr. maj" && ClavierWindows.Nom("1", act, inst) == "1"
                && ClavierWindows.Nom("Mouse1", act, inst) == "Clic gauche" && ClavierWindows.Nom("Mouse4", act, inst) == "Bouton de côté 1 (souris)" && ClavierWindows.Nom("Pomme", act, inst) == "Pomme (inconnue de VODKA)");
        }

        // ---------- Le choix de la version, le paquet commun (revue 37, 3.3 et 3.5 ; D1) ----------

        // Un paquet d'essai, en mémoire seulement (aucun fichier, aucun programme) ; « pret » : rien ne manque.
        static PaquetVodka Faux(string racine, string cle, string rel, bool pret)
        {
            var p = new PaquetVodka { Cle = cle, Nom = cle, Dossier = Path.Combine(racine, rel), Reference = cle == "vodka", NotreBuild = cle == "hnh-vodka" };
            if (!pret) p.Manques.Add("game-dir.txt");
            return p;
        }

        static EtatVodka Etat(bool secours, string banc, params PaquetVodka[] paquets)
        {
            var e = new EtatVodka { Secours = secours, BancJouer = banc };
            e.Paquets.AddRange(paquets);
            return e;
        }

        static string Dit(EtatVodka e) { return "base « " + e.Base + " », lancé " + (e.Actif != null ? e.Actif.Cle : "-") + ", commun " + (e.Commun != null ? e.Commun.Cle : "-") + (e.Repli.Length > 0 ? ", repli : " + e.Repli : ""); }

        static void Choix(string modele)
        {
            Titre("Choix de la version et paquet commun (paquets d'essai en mémoire, aucun fichier)");
            string r = Path.Combine(Path.GetTempPath(), "jamais-cree");
            Func<string, bool, PaquetVodka> v = (cle, pret) => Faux(r, cle, cle == "vodka" ? @"references-copie\vodka-0.6.3" : cle == "hnh-vodka" ? @"outil\hnh-vodka" : @"outil\vodka", pret);

            EtatVodka e = Etat(true, "", v("vodka", false), v("hnh-vodka", false));
            Vodka.Choisir(e, "");
            Verif("3.5 : aucun paquet prêt, le secours est là : le secours, pas un paquet incomplet", e.Base == Vodka.Secours && e.Actif == null && !e.ModeVodka && e.Repli.Contains("n'est pas complet") && e.Repli.Contains("secours"), Dit(e));
            e = Etat(true, "", v("vodka", false), v("hnh-vodka", false));
            Vodka.Choisir(e, "hnh-vodka");
            Verif("3.5 : le paquet choisi est incomplet, aucun autre prêt : le secours, et la raison", e.Base == Vodka.Secours && e.Actif == null && e.Repli.StartsWith("« hnh-vodka » n'est pas complet", StringComparison.Ordinal), Dit(e));
            e = Etat(false, "", v("vodka", false), v("hnh-vodka", false));
            Vodka.Choisir(e, "");
            Verif("3.5 : ni paquet prêt ni secours : le paquet incomplet (sa page dit ce qui manque)", e.Base == "vodka" && e.Actif != null && !e.Actif.Pret, Dit(e));
            e = Etat(true, "", v("vodka", true), v("hnh-vodka", false));
            Vodka.Choisir(e, "hnh-vodka");
            Verif("3.5 : le paquet choisi est incomplet, un autre est prêt : l'autre, et la raison", e.Base == "vodka" && e.Actif.Cle == "vodka" && e.Repli.Contains("« hnh-vodka » n'est pas complet") && e.Repli.Contains("« vodka »"), Dit(e));
            e = Etat(true, "", v("vodka", false), v("hnh-vodka", true));
            Vodka.Choisir(e, "");
            Verif("D1 : la copie de référence incomplète, notre build prêt : notre build se lance, la partie reste celle de la référence", e.Actif.Cle == "hnh-vodka" && e.Commun.Cle == "vodka", Dit(e));
            e = Etat(true, "", v("vodka", true), v("hnh-vodka", true));
            Vodka.Choisir(e, "hnh-vodka");
            Verif("3.3 : les deux prêts, hnh-vodka choisi : il se lance, sans repli, la partie commune est celle de vodka", e.Actif.Cle == "hnh-vodka" && e.Commun.Cle == "vodka" && e.Repli == "", Dit(e));
            Vodka.Choisir(e, "");
            Verif("3.3 : sans choix, vodka (celle de « GTA 6 »), pas hnh-vodka", e.Base == "vodka" && e.Actif.Cle == "vodka", Dit(e));
            e = Etat(false, "", v("vodka", true), v("hnh-vodka", true));
            Vodka.Choisir(e, Vodka.Secours);
            Verif("« secours » choisi sans secours sur ce PC : le paquet par défaut", e.Base == "vodka" && e.ModeVodka, Dit(e));
            e = Etat(false, "", v("vodka-publie", true));
            Vodka.Choisir(e, "");
            Verif("Autre PC (outil\\vodka seul) : il se lance, et c'est le paquet commun", e.Base == "vodka-publie" && e.Commun == e.Actif && !e.PartieMesuree(e.Actif), Dit(e));
            e = Etat(false, "", v("vodka-publie", true), v("hnh-vodka", true));
            Vodka.Choisir(e, "hnh-vodka");
            Verif("Autre PC avec deux versions, hnh-vodka choisi : la partie commune reste celle d'outil\\vodka", e.Actif.Cle == "hnh-vodka" && e.Commun.Cle == "vodka-publie", Dit(e));
        }

        // ---------- Les copies protégées de la partie ----------

        static void Sauvegardes(string d)
        {
            Titre("Copies protégées de la partie (fichiers d'essai)");
            string inst = Path.Combine(d, "installation");
            var p = new PaquetVodka { Cle = "hnh-vodka", Dossier = Path.Combine(inst, "outil", "hnh-vodka") };
            var quand = new DateTime(2026, 12, 12, 18, 30, 0);
            SauvegardesVodka.Copie c0 = SauvegardesVodka.Garder(inst, p, "essai", quand);
            Verif("pas encore de partie ni de réglages : rien à copier, rien de créé", c0.Reussie && c0.Rien && c0.Fichiers == 0 && !Directory.Exists(SauvegardesVodka.Racine(inst, p)));
            var alea = new Random(3);
            var b = new byte[300 * 1024];
            alea.NextBytes(b);
            Directory.CreateDirectory(Path.Combine(p.Sauvegardes, "profil"));
            File.WriteAllBytes(Path.Combine(p.Sauvegardes, "partie-0.sav"), b);
            File.WriteAllBytes(Path.Combine(p.Sauvegardes, "profil", "profil.dat"), b.Take(10000).ToArray());
            File.WriteAllBytes(Path.Combine(p.Sauvegardes, "vide.dat"), new byte[0]);
            Texte(p.Reglages, IniVodka.TexteDepart);
            // (Revue 55, point 2.1 : les options du jeu, storage\, comme sur le PC principal : settings\settings.xml,
            // cloudcache, GA411_*.)
            Texte(Path.Combine(p.Options, "settings", "settings.xml"), "<settings><audio volume=\"7\"/></settings>\n");
            var opt = new byte[20000];
            alea.NextBytes(opt);
            Directory.CreateDirectory(Path.Combine(p.Options, "cloudcache"));
            File.WriteAllBytes(Path.Combine(p.Options, "cloudcache", "GA411_essai"), opt);
            long octetsOptions = new FileInfo(Path.Combine(p.Options, "settings", "settings.xml")).Length + opt.Length;
            var originaux = Directory.GetFiles(p.Data, "*", SearchOption.AllDirectories).ToDictionary(x => x, Empreinte);
            SauvegardesVodka.Copie c1 = SauvegardesVodka.Garder(inst, p, "essai", quand);
            string detail = "";
            bool relu = c1.Reussie && SauvegardesVodka.Relire(c1.Dossier, out detail);
            Verif("la partie, les options du jeu (storage) et settings.ini sont copiés et relus (SHA-256)", c1.Reussie && !c1.Rien && c1.Fichiers == 6 && c1.FichiersPartie == 3 && c1.FichiersOptions == 2 && c1.AvecReglages
                && c1.Octets == 300 * 1024 + 10000 + octetsOptions + IniVodka.TexteDepart.Length && relu && detail == "6 fichier(s) relus",
                c1.Fichiers + " fichiers (partie " + c1.FichiersPartie + ", options " + c1.FichiersOptions + "), " + c1.Octets + " octets, dans " + c1.Dossier + " ; relecture : " + detail + (c1.Erreur.Length > 0 ? " ; " + c1.Erreur : ""));
            Verif("la copie est rangée par paquet et par date", c1.Dossier == Path.Combine(inst, "journal", "sauvegardes-vodka", "hnh-vodka", "20261212-183000-essai") && File.Exists(Path.Combine(c1.Dossier, "saves", "profil", "profil.dat")));
            string empreintes = File.Exists(Path.Combine(c1.Dossier, "empreintes.txt")) ? Lu(Path.Combine(c1.Dossier, "empreintes.txt")) : "";
            Verif("2.1 : storage\\ est dans la copie, à l'octet près, et dans ses empreintes", File.Exists(Path.Combine(c1.Dossier, "storage", "settings", "settings.xml"))
                && File.ReadAllBytes(Path.Combine(c1.Dossier, "storage", "cloudcache", "GA411_essai")).SequenceEqual(opt)
                && empreintes.Contains(@"storage\settings\settings.xml | ") && empreintes.Contains(@"storage\cloudcache\GA411_essai | " + opt.Length + " | "));
            string phrase = SauvegardesVodka.Phrase(c1);
            Verif("2.1 : le résumé dit « partie, options du jeu et settings.ini »", phrase.StartsWith("copie protégée : 3 fichiers de la partie, 2 fichiers des options du jeu et settings.ini, relus, dans ", StringComparison.Ordinal), phrase);
            SauvegardesVodka.Copie c2 = SauvegardesVodka.Garder(inst, p, "essai", quand);
            Verif("une deuxième copie à la même seconde ne remplace pas la première", c2.Reussie && c2.Dossier.EndsWith("-essai-2", StringComparison.Ordinal) && SauvegardesVodka.Copies(inst, p).Count == 2);
            var apres = Directory.GetFiles(p.Data, "*", SearchOption.AllDirectories).ToDictionary(x => x, Empreinte);
            Verif("les originaux n'ont pas bougé", originaux.Count == apres.Count && originaux.All(k => apres.ContainsKey(k.Key) && apres[k.Key] == k.Value), originaux.Count + " fichiers");
            byte[] abime = File.ReadAllBytes(Path.Combine(c1.Dossier, "saves", "partie-0.sav"));
            abime[1000] ^= 0xFF;
            File.WriteAllBytes(Path.Combine(c1.Dossier, "saves", "partie-0.sav"), abime);
            Verif("une copie abîmée se voit à la relecture", !SauvegardesVodka.Relire(c1.Dossier, out detail), detail);
            byte[] abime2 = File.ReadAllBytes(Path.Combine(c2.Dossier, "storage", "cloudcache", "GA411_essai"));
            abime2[7] ^= 0x01;
            File.WriteAllBytes(Path.Combine(c2.Dossier, "storage", "cloudcache", "GA411_essai"), abime2);
            Verif("2.1 : une option abîmée dans la copie se voit aussi à la relecture", !SauvegardesVodka.Relire(c2.Dossier, out detail) && detail.Contains("GA411_essai"), detail);

            // Des options sans partie (le jeu lancé une fois, rien de sauvegardé encore) : copiées quand même.
            var q = new PaquetVodka { Cle = "vodka-publie", Dossier = Path.Combine(inst, "outil", "vodka") };
            Texte(Path.Combine(q.Options, "settings", "settings.xml"), "<settings/>\n");
            SauvegardesVodka.Copie c3 = SauvegardesVodka.Garder(inst, q, "essai", quand);
            Verif("2.1 : des options sans partie sont copiées ; le résumé dit « pas encore de partie »", c3.Reussie && c3.Rien && c3.FichiersOptions == 1 && c3.Fichiers == 1 && SauvegardesVodka.Relire(c3.Dossier, out detail)
                && SauvegardesVodka.Phrase(c3).StartsWith("copie protégée : pas encore de partie et 1 fichier des options du jeu, relus, dans ", StringComparison.Ordinal), SauvegardesVodka.Phrase(c3));
        }

        // ---------- Ce qui empêche de lancer (revue 55, point 2.2) ----------

        static void Occupe()
        {
            Titre("Ce qui empêche de lancer : le jeu par son nom exact, le banc par sa ligne de commande (revue 55, 2.2 ; des noms et des lignes d'essai, aucun programme)");
            Func<string, string, string> g = (nom, ligne) => Vodka.Gene(nom, ligne, "1234");
            var jeu = new[] { "vodka.exe", "VODKA.EXE", "larp.exe", "victory.exe", "game_scarlett_master.exe" };
            Verif("2.2 : vodka.exe, larp.exe, victory.exe et game_scarlett_master.exe sont le jeu", jeu.All(n => (g(n, "") ?? "").StartsWith("le jeu tourne déjà (" + n + ", n° 1234)", StringComparison.Ordinal)), string.Join(" ; ", jeu.Select(n => g(n, "") ?? "(rien)")));
            var pasLeJeu = new[] { "larp_loader-8cd9890776caf881.exe", "larp_hle-0123456789abcdef.exe", "larp_gpu-fedcba9876543210.exe", "vodka-launcher.exe", "VODKA-Setup.exe", "victory-maj.exe" };
            Verif("2.2 : un essai cargo des équipes (larp_loader-…, larp_hle-…), vodka-launcher.exe et VODKA-Setup.exe ne sont pas le jeu", pasLeJeu.All(n => g(n, "") == null), string.Join(" ; ", pasLeJeu.Where(n => g(n, "") != null)));
            const string ps = "\"C:\\WINDOWS\\System32\\WindowsPowerShell\\v1.0\\powershell.exe\" -NoProfile -ExecutionPolicy Bypass -File ";
            const string jouer = "\"C:\\GTA6-PC\\references-copie\\banc-larp131\\jouer.ps1\"";
            Verif("2.2 : jouer.ps1 -Simuler n'est pas une partie en cours", g("powershell.exe", ps + jouer + " -Paquet vodka -Image 1440 -Simuler") == null);
            Verif("2.2 : jouer.ps1 sans -Simuler est une partie en cours (le banc)", (g("powershell.exe", ps + jouer + " -Paquet vodka -Image 1440") ?? "").StartsWith("le banc ou une partie mesurée tourne (powershell.exe, n° 1234)", StringComparison.Ordinal));
            Verif("2.2 : lancer-tout.cmd /simuler n'est pas le banc ; LANCER-LE-BANC.cmd l'est",
                g("cmd.exe", "C:\\WINDOWS\\system32\\cmd.exe /c \"\"C:\\GTA6-PC\\references-copie\\banc-larp131\\lancer-tout.cmd\" /simuler\"") == null
                && g("cmd.exe", "C:\\WINDOWS\\system32\\cmd.exe /c \"\"C:\\GTA6-PC\\references-copie\\banc-larp131\\LANCER-LE-BANC.cmd\"\"") != null);
            Verif("2.2 : lancer-suivant.ps1 et preparer-banc.ps1 sont le banc, sauf en simulation",
                g("powershell.exe", ps + "C:\\GTA6-PC\\references-copie\\banc-larp131\\lancer-suivant.ps1") != null && g("powershell.exe", ps + "C:\\GTA6-PC\\references-copie\\banc-larp131\\preparer-banc.ps1") != null
                && g("powershell.exe", ps + "C:\\GTA6-PC\\references-copie\\banc-larp131\\lancer-suivant.ps1 -Simuler") == null);
            Verif("2.2 : seulement powershell.exe et cmd.exe : un éditeur qui a jouer.ps1 ouvert n'est pas le banc",
                g("notepad.exe", "notepad.exe C:\\GTA6-PC\\references-copie\\banc-larp131\\jouer.ps1") == null && g("Code.exe", "\"C:\\Code\\Code.exe\" " + jouer) == null);
            Verif("2.2 : l'essai du banc (essai-jouer-sauvegardes.ps1 -SansSimuler) et jouer-nouveau.ps1 ne sont pas jouer.ps1",
                g("powershell.exe", ps + "C:\\GTA6-PC\\tools\\essais\\essai-jouer-sauvegardes.ps1 -SansSimuler") == null && g("powershell.exe", ps + "C:\\GTA6-PC\\references-copie\\banc-larp131\\jouer-nouveau.ps1") == null);
            // Ce qui tourne en ce moment sur ce PC, lu dans Windows (pour le compte rendu ; aucun programme n'est touché).
            Func<List<string>> avant = Vodka.CeQuiTourneEssai;
            Vodka.CeQuiTourneEssai = null;
            List<string> maintenant;
            try { maintenant = Vodka.CeQuiTourne(); } finally { Vodka.CeQuiTourneEssai = avant; }
            Ecrire("  en ce moment sur ce PC, ce qui empêcherait de lancer : " + (maintenant.Count == 0 ? "rien" : string.Join(" ; ", maintenant)));
        }

        // ---------- La fin d'un lancement (revue 55, point 2.3) ----------

        static LancementVodka.Resultat Res(int code, bool vu, params string[] lignes)
        {
            var r = new LancementVodka.Resultat { Code = code, JeuVu = vu, Lance = true, Debut = new DateTime(2026, 12, 12, 21, 0, 0), Fin = new DateTime(2026, 12, 12, 21, 0, 3), Sortie = @"C:\essai\parties\20261212-210000-partie-vodka.txt" };
            r.Lignes.AddRange(lignes);
            return r;
        }

        static bool SansBloc(LancementVodka.Bilan b)
        {
            return !b.Lignes.Any(l => l.Contains("CategoryInfo") || l.Contains("FullyQualifiedErrorId") || l.StartsWith("Au caract", StringComparison.Ordinal) || l.StartsWith("At ", StringComparison.Ordinal) || l.TrimStart().StartsWith("+", StringComparison.Ordinal));
        }

        static void FinDeLancement()
        {
            Titre("La fin d'un lancement (revue 55, 2.3 ; des résultats d'essai, écrits comme PowerShell les écrit)");
            const string verrou = "une autre partie (jouer.ps1, \"GTA 6\") demarre ou tourne deja : une seule a la fois";
            LancementVodka.Bilan b = LancementVodka.Finir(Res(1, false,
                "[jouer] une ligne avant l'erreur",
                verrou,
                "Au caractère C:\\GTA6-PC\\references-copie\\banc-larp131\\jouer.ps1:757 : 19",
                "+ if (-not $pris) { throw 'une autre partie (jouer.ps1, \"GTA 6\") demarr ...",
                "+                   ~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~",
                "    + CategoryInfo          : OperationStopped: (une autre parti...seule a la fois:String) [], RuntimeException",
                "    + FullyQualifiedErrorId : " + verrou,
                " "));
            Verif("2.3 : jouer.ps1 refuse avant le jeu : « Le jeu n'a pas démarré : <son message> », sans le bloc de PowerShell",
                b.PasDemarre && b.Message == "Le jeu n'a pas démarré : " + verrou + "." && b.Couleur == "Alerte" && SansBloc(b) && b.Lignes.Contains("[jouer] une ligne avant l'erreur")
                && b.Lignes[0] == "le jeu n'a pas démarré (code 1, après " + Hnh.Texte.Duree(3) + ") : " + verrou, b.Message + " | " + string.Join(" / ", b.Lignes));
            // Un long message, coupé par PowerShell à 120 colonnes (morceaux finis par une espace).
            b = LancementVodka.Finir(Res(1, false,
                "un larp ou un VODKA tourne deja (pid 1234, 5678) : ferme-le, puis relance ; le banc tourne (une serie : ",
                "lancer-suivant.ps1 ou preparer-banc.ps1) : attends la fin de la serie",
                "Au caractère C:\\GTA6-PC\\references-copie\\banc-larp131\\",
                "jouer.ps1:750 : 20",
                "+ if ($refus.Count) { throw ($refus -join ' ; ') }",
                "+                     ~~~~~~~~~~~~~~~~~~~~~~~~~~~~~",
                "    + CategoryInfo          : OperationStopped: (un larp ou un V...fin de la serie:String) [], RuntimeException",
                "    + FullyQualifiedErrorId : un larp ou un VODKA tourne deja (pid 1234, 5678) : ferme-le, puis relance ; le banc tour ",
                "   ne (une serie : lancer-suivant.ps1 ou preparer-banc.ps1) : attends la fin de la serie"));
            Verif("2.3 : un message coupé à 120 colonnes est recollé", b.PasDemarre && b.Message == "Le jeu n'a pas démarré : un larp ou un VODKA tourne deja (pid 1234, 5678) : ferme-le, puis relance ; le banc tourne (une serie : lancer-suivant.ps1 ou preparer-banc.ps1) : attends la fin de la serie." && SansBloc(b), b.Message);
            // Revue 64, point 2.1 : un chemin plus long que la ligne, sans espace, que PowerShell coupe au milieu
            // d'un mot (119 caractères, pas d'espace à la fin du morceau). Les lignes mesurées par la revue
            // (long-chemin.txt) ; seul le chemin du script a changé, à longueur égale.
            const string chemin = @"C:\Jeux\GTA-6-installe-ici\un-dossier-tres-long-sans-aucune-espace-pour-voir-comment-powershell-coupe\outil\vodka\VODKA\D3D12\D3D12Core.dll";
            string[] coupe = {
                @"manque : C:\Jeux\GTA-6-installe-ici\un-dossier-tres-long-sans-aucune-espace-pour-voir-comment-powershell-coupe\outil\vo",
                @"dka\VODKA\D3D12\D3D12Core.dll",
                @"Au caractère C:\Essais\launcher\essai-tmp\hnh-launcher-essai-1234\vodka\banc\fin-longue\un-dossier-pour-un-long-script\",
                @"outils\long-chemin.ps1:3 : 1",
                @"+ throw ('manque : C:\Jeux\GTA-6-installe-ici\un-dossier-tres-long-sans ...",
                "+ " + new string('~', 69),
                @"    + CategoryInfo          : OperationStopped: (manque : C:\Jeu...2\D3D12Core.dll:String) [], RuntimeException",
                @"    + FullyQualifiedErrorId : manque : C:\Jeux\GTA-6-installe-ici\un-dossier-tres-long-sans-aucune-espace-pour-voir-co ",
                @"   mment-powershell-coupe\outil\vodka\VODKA\D3D12\D3D12Core.dll",
                " " };
            b = LancementVodka.Finir(Res(1, false, coupe));
            Verif("2.1 (revue 64) : un chemin coupé au milieu d'un mot (119 caractères, sans espace) est recollé : « Le jeu n'a pas démarré : manque : <tout le chemin>. »",
                coupe[0].Length == 119 && coupe[2].Length == 119 && coupe[7].Length == 119 && b.PasDemarre && b.Message == "Le jeu n'a pas démarré : manque : " + chemin + "." && SansBloc(b)
                && !b.Lignes.Any(l => l == coupe[0] || l == coupe[1]), b.Message + " | " + string.Join(" / ", b.Lignes));
            // Une ligne écrite juste avant l'erreur, elle aussi de toute la largeur : elle reste à part.
            string pleine = "[jouer] " + new string('-', 111);
            b = LancementVodka.Finir(Res(1, false, new[] { pleine }.Concat(coupe).ToArray()));
            Verif("2.1 (revue 64) : une ligne de toute la largeur écrite juste avant le message reste à part (dans le résumé, pas dans le bandeau)",
                pleine.Length == 119 && b.Message == "Le jeu n'a pas démarré : manque : " + chemin + "." && b.Lignes.Contains(pleine), b.Message);
            // L'erreur d'une commande (pas un « throw » : FullyQualifiedErrorId ne redit pas le message), coupée au
            // milieu du chemin : à 120 colonnes, puis à 100 (la largeur est lue sur la ligne « Au caractère »,
            // coupée elle aussi au milieu du chemin du script).
            string commande = "Get-Content : Impossible de trouver le chemin d'accès « " + chemin + " », car il n'existe pas.";
            string[] fin = {
                "+ Get-Content -LiteralPath $f",
                "+ ~~~~~~~~~~~~~~~~~~~~~~~~~~~",
                @"    + CategoryInfo          : ObjectNotFound: (C:\Jeux\GTA-6-...\D3D12Core.dll:String) [Get-Content], ItemNotFoundException",
                "    + FullyQualifiedErrorId : PathNotFound,Microsoft.PowerShell.Commands.GetContentCommand" };
            b = LancementVodka.Finir(Res(1, false, new[] { "[jouer] une ligne avant l'erreur", commande.Substring(0, 119), commande.Substring(119), @"Au caractère C:\GTA6-PC\references-copie\banc-larp131\jouer.ps1:120 : 5" }.Concat(fin).ToArray()));
            bool bon = commande.Length > 119 && commande.Length < 238 && commande[118] != ' ' && commande[119] != ' '
                && b.Message == "Le jeu n'a pas démarré : " + commande && b.Lignes.Contains("[jouer] une ligne avant l'erreur");
            string position = @"Au caractère C:\Essais\un-dossier-d-essai-assez-long-pour-depasser-la-largeur-d-une-console-etroite\banc\jouer.ps1:120 : 5";
            // (À 100 colonnes : 99 caractères au milieu du chemin, puis la fin du chemin et son espace, puis le reste.)
            int espace = commande.IndexOf(' ', 99);
            b = LancementVodka.Finir(Res(1, false, new[] { "[jouer] une ligne avant l'erreur", commande.Substring(0, 99), commande.Substring(99, espace - 98), commande.Substring(espace + 1), position.Substring(0, 99), position.Substring(99) }.Concat(fin).ToArray()));
            bon = bon && commande[98] != ' ' && commande[99] != ' ' && espace - 98 <= 99 && position.Length > 99 && position[98] != ' ' && position[99] != ' '
                && b.Message == "Le jeu n'a pas démarré : " + commande && b.Lignes.Contains("[jouer] une ligne avant l'erreur");
            Verif("2.1 (revue 64) : l'erreur d'une commande, coupée au milieu d'un mot, est recollée aussi (console de 120 colonnes, puis de 100)", bon, b.Message);
            // Write-Error : « <script>.ps1 : <message> » ; PowerShell en anglais : « At … char: ».
            b = LancementVodka.Finir(Res(1, false,
                "C:\\Jeux\\GTA 6\\outil\\vodka\\VODKA\\launch-banc.ps1 : manque C:\\Jeux\\GTA 6\\outil\\vodka\\VODKA\\vodka.exe",
                "At line:1 char:1",
                "+ & 'C:\\Jeux\\GTA 6\\outil\\vodka\\VODKA\\launch-banc.ps1'",
                "+ ~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~",
                "    + CategoryInfo          : NotSpecified: (:) [Write-Error], WriteErrorException",
                "    + FullyQualifiedErrorId : Microsoft.PowerShell.Commands.WriteErrorException,launch-banc.ps1"));
            Verif("2.3 : Write-Error et PowerShell en anglais : le message seul, sans le nom du script", b.PasDemarre && b.Message == "Le jeu n'a pas démarré : manque C:\\Jeux\\GTA 6\\outil\\vodka\\VODKA\\vodka.exe." && SansBloc(b), b.Message);
            b = LancementVodka.Finir(Res(1, false));
            Verif("2.3 : rien d'écrit : « Le jeu n'a pas démarré (code de sortie 1) »", b.PasDemarre && b.Message.StartsWith("Le jeu n'a pas démarré (code de sortie 1)", StringComparison.Ordinal), b.Message);
            b = LancementVodka.Finir(Res(-1073741819, false, "VODKA 0.6.3 (skuza) : C:\\Jeux\\VODKA\\vodka.exe", "fin, code -1073741819"));
            Verif("2.3 : le jeu s'arrête avant sa fenêtre, sans erreur de PowerShell : sa dernière ligne", b.PasDemarre && b.Message == "Le jeu n'a pas démarré : fin, code -1073741819." && b.Lignes.Contains("VODKA 0.6.3 (skuza) : C:\\Jeux\\VODKA\\vodka.exe"), b.Message);
            b = LancementVodka.Finir(Res(0, true, "fin, code 0"));
            Verif("la fenêtre vue, code 0 : « Partie terminée » (bon)", !b.PasDemarre && b.Message.StartsWith("Partie terminée (code de sortie 0)", StringComparison.Ordinal) && b.Couleur == "Bon" && b.Lignes.Contains("fin, code 0"), b.Message);
            b = LancementVodka.Finir(Res(3, true, "fin, code 3"));
            Verif("la fenêtre vue, puis un code autre que 0 : « Partie terminée (code de sortie 3) » (alerte), pas « n'a pas démarré »", !b.PasDemarre && b.Message.StartsWith("Partie terminée (code de sortie 3)", StringComparison.Ordinal) && b.Couleur == "Alerte", b.Message);
            b = LancementVodka.Finir(Res(0, false, "fin, code 0"));
            Verif("code 0 sans fenêtre vue : « s'est arrêté sans ouvrir sa fenêtre » (alerte)", !b.PasDemarre && b.Message.StartsWith("Le jeu s'est arrêté sans ouvrir sa fenêtre", StringComparison.Ordinal) && b.Couleur == "Alerte", b.Message);
            // Une longue partie dont la fenêtre n'aurait pas été vue, finie sur une erreur du banc : jamais « n'a pas
            // démarré » (au-delà de LancementVodka.DureePartie, 3 min) ; le message de l'erreur, sans son bloc.
            const string manifeste = "le manifeste n'a pas pu etre garde";
            LancementVodka.Resultat longue = Res(1, false, "[jouer] la partie est finie", manifeste,
                "Au caractère C:\\GTA6-PC\\references-copie\\banc-larp131\\jouer.ps1:900 : 5",
                "+ throw '" + manifeste + "'",
                "+ ~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~",
                "    + CategoryInfo          : OperationStopped: (le manifeste n...pu etre garde:String) [], RuntimeException",
                "    + FullyQualifiedErrorId : " + manifeste);
            longue.Fin = longue.Debut.AddMinutes(40);
            b = LancementVodka.Finir(longue);
            Verif("2.3 : 40 min sans fenêtre vue, puis une erreur : « Partie terminée (code de sortie 1) : <l'erreur> », pas « n'a pas démarré »",
                !b.PasDemarre && b.Message == "Partie terminée (code de sortie 1) : " + manifeste + ". Le résumé est dans « Lancement »." && b.Couleur == "Alerte", b.Message);
            var r = Res(-1, false);
            r.Erreur = "accès refusé";
            b = LancementVodka.Finir(r);
            var r2 = Res(-1, false);
            r2.Detache = true;
            LancementVodka.Bilan b2 = LancementVodka.Finir(r2);
            Verif("lancement impossible, ou le launcher n'attend plus : comme avant", b.Message == "Le jeu n'a pas pu être lancé : accès refusé" && b.Couleur == "Mauvais" && b2.Message.StartsWith("Le launcher n'attend plus le jeu", StringComparison.Ordinal), b.Message + " | " + b2.Message);
        }

        // ---------- (1.6.2, correctif) game-dir.txt : réparé si le jeu est là, jamais remplacé, jamais écrit sans le jeu ----------

        // Un paquet d'essai (outil\vodka) complet sauf game-dir.txt : vodka.exe, launch-banc.ps1 et D3D12Core.dll copiés tels
        // quels depuis la copie de référence (lus seulement, jamais lancés), et le dossier shader-replace. Avec « avecJeu » :
        // le jeu, c'est-à-dire un vrai programme (celui-ci) sous le nom du programme du jeu, jamais lancé ; sinon un dossier
        // « jeu » sans lui.
        static string PaquetSansGameDir(string installation, string reference, bool avecJeu)
        {
            string paquet = Path.Combine(installation, InstallUnClic.PaquetVodka);
            foreach (string rel in new[] { "vodka.exe", "launch-banc.ps1", Path.Combine("D3D12", "D3D12Core.dll") })
            {
                string cible = Path.Combine(paquet, "VODKA", rel);
                Directory.CreateDirectory(Path.GetDirectoryName(cible));
                File.Copy(Path.Combine(reference, rel), cible, true);
            }
            Directory.CreateDirectory(Path.Combine(paquet, "VODKA", "shader-replace"));
            string jeu = Path.Combine(installation, InstallJeu.DossierJeu);
            Directory.CreateDirectory(jeu);
            if (avecJeu) File.Copy(Chemins.Exe, Path.Combine(jeu, InstallUnClic.ExeDuJeu), true);
            else Texte(Path.Combine(jeu, InstallJeu.NomConfig), "<Game configVersion=\"1\" />\r\n");
            return paquet;
        }

        static void CorrectifGameDir(string d, string modele)
        {
            Titre("Correctif 1.6.2 : game-dir.txt qui manque (écrit si le jeu est là ; jamais remplacé ; jamais écrit sans le jeu)");
            string reference = Path.Combine(modele, "references-copie", "vodka-0.6.3", "VODKA");
            if (new[] { "vodka.exe", "launch-banc.ps1", Path.Combine("D3D12", "D3D12Core.dll") }.Any(f => !File.Exists(Path.Combine(reference, f))))
            {
                Ecrire("  (pas de copie de référence de VODKA dans " + modele + " : sauté)");
                return;
            }
            string racine = Path.Combine(d, "correctif-game-dir");
            var journal = new List<string>();
            Action<string> capte = l => { lock (journal) journal.Add(l); };
            Func<Diagnostic> materielAvant = InstallUnClic.MaterielEssai;
            // (Le profil de ce PC, écrit après une installation : le matériel d'un autre PC d'essai, jamais celui de ce PC.)
            InstallUnClic.MaterielEssai = () =>
            {
                var dg = new Diagnostic { Coeurs = 6, CoeursRapides = 0, RamInstallee = 16L << 30 };
                dg.Choisie = new CarteGraphique { Nom = "NVIDIA GeForce RTX 3060 Ti (essai)", Fabricant = "nvidia", Materielle = true, MemoireDediee = 8L << 30 };
                dg.Cartes.Add(dg.Choisie);
                return dg;
            };
            Journal.LigneAjoutee += capte;
            try
            {
                // 1. Un paquet auquel il ne manque que game-dir.txt, le jeu à sa place.
                string inst = Path.Combine(racine, "manque-seulement-game-dir");
                string paquet = PaquetSansGameDir(inst, reference, true);
                string gd = Path.Combine(paquet, InstallUnClic.NomDossierJeu), jeu = Path.Combine(inst, InstallJeu.DossierJeu);
                PaquetVodka p0 = Vodka.Lire(inst, "").De("vodka-publie");
                Verif("avant : le paquet installé (outil\\vodka) est trouvé, et il ne lui manque que game-dir.txt (la page dit « Il manque : game-dir.txt. »)",
                    p0 != null && p0.Manques.Count == 1 && p0.Manques[0] == "game-dir.txt" && !File.Exists(gd), p0 == null ? "aucun paquet" : "manque : " + string.Join(", ", p0.Manques));
                // (Ce que fait le tour d'horizon avant d'afficher la page « Jouer » ou de lancer : Horizon.LireVodka.)
                var etat = new Hnh.Etat { Racine = inst };
                lock (journal) journal.Clear();
                Horizon.LireVodka(etat);
                PaquetVodka p1 = etat.Vodka != null ? etat.Vodka.De("vodka-publie") : null;
                byte[] o = File.Exists(gd) ? File.ReadAllBytes(gd) : new byte[0];
                Verif("réparé avant l'affichage : game-dir.txt dit « " + jeu + " », puis CRLF, en UTF-8 sans marque",
                    o.SequenceEqual(new UTF8Encoding(false).GetBytes(jeu + "\r\n")), File.Exists(gd) ? o.Length + " octets : « " + Encoding.UTF8.GetString(o).Replace("\r\n", "\\r\\n") + " »" : "absent");
                Verif("le paquet est prêt : rien ne manque, c'est celui qui se lance, et il mène au jeu",
                    p1 != null && p1.Pret && etat.Vodka.Actif == p1 && Chemins.Memes(p1.DossierJeu, jeu), p1 == null ? "aucun paquet" : "manque : " + (p1.Manques.Count == 0 ? "rien" : string.Join(", ", p1.Manques)) + " ; jeu : " + p1.DossierJeu);
                List<string> lignes;
                lock (journal) lignes = journal.Where(l => l.Contains("game-dir.txt manquait")).ToList();
                Verif("une ligne au journal du launcher", lignes.Count == 1 && lignes[0].Contains(jeu), lignes.Count + " ligne(s)" + (lignes.Count > 0 ? " : " + lignes[0] : ""));
                Verif("ensuite, plus rien à réparer : la page relue n'écrit plus rien", Vodka.ReparerDossiersJeu(inst) == 0 && File.ReadAllBytes(gd).SequenceEqual(o));

                // 2. Un game-dir.txt qui existe déjà : jamais touché, même s'il ne mène pas au jeu de cette installation.
                string inst2 = Path.Combine(racine, "game-dir-deja-la");
                string paquet2 = PaquetSansGameDir(inst2, reference, true);
                string gd2 = Path.Combine(paquet2, InstallUnClic.NomDossierJeu);
                Texte(gd2, @"E:\un-autre-dossier\jeu" + "\r\n");
                File.SetLastWriteTimeUtc(gd2, new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc));
                string avant2 = Empreinte(gd2);
                int n2 = Vodka.ReparerDossiersJeu(inst2);
                string r2 = InstallUnClic.ReparerDossierJeu(inst2, paquet2);
                string apres2 = InstallUnClic.ReglerApresBuild(inst2, paquet2);    // (ce qui suit une installation de HNH build depuis GitHub)
                Horizon.LireVodka(new Hnh.Etat { Racine = inst2 });
                Verif("un game-dir.txt qui existe déjà n'est pas touché (mêmes octets, même date) : ni par la page « Jouer », ni après une installation de HNH build",
                    Empreinte(gd2) == avant2 && n2 == 0 && r2 == null && (apres2 ?? "").IndexOf("sait où est le jeu", StringComparison.Ordinal) < 0, avant2 + " ; après une installation : " + (apres2 ?? "rien"));

                // 3. Le jeu absent (un dossier « jeu » sans son programme) : rien n'est écrit, « Il manque » reste.
                string inst3 = Path.Combine(racine, "jeu-absent");
                string paquet3 = PaquetSansGameDir(inst3, reference, false);
                string gd3 = Path.Combine(paquet3, InstallUnClic.NomDossierJeu);
                int n3 = Vodka.ReparerDossiersJeu(inst3);
                string r3 = InstallUnClic.ReparerDossierJeu(inst3, paquet3);
                string apres3 = InstallUnClic.ReglerApresBuild(inst3, paquet3);
                var etat3 = new Hnh.Etat { Racine = inst3 };
                Horizon.LireVodka(etat3);
                PaquetVodka p3 = etat3.Vodka != null ? etat3.Vodka.De("vodka-publie") : null;
                Verif("le jeu absent : game-dir.txt n'est pas écrit (ni par la page « Jouer », ni après une installation) ; « Il manque : game-dir.txt » reste",
                    !File.Exists(gd3) && n3 == 0 && r3 == null && p3 != null && !p3.Pret && p3.Manques.Contains("game-dir.txt"),
                    (File.Exists(gd3) ? "game-dir.txt écrit" : "pas de game-dir.txt") + " ; manque : " + (p3 == null ? "aucun paquet" : string.Join(", ", p3.Manques)) + " ; après une installation : " + (apres3 ?? "rien"));
                string pci = Path.Combine(paquet3, InstallUnClic.ProfilPc.NomFichier);
                Verif("après une installation, le profil de ce PC (hnh-pc.ini) qui manquait est écrit, même sans le jeu (matériel d'un autre PC d'essai : Series S, 6 fils)",
                    File.Exists(pci) && File.ReadAllText(pci, Encoding.ASCII).Contains("\r\nconsole=series-s\r\nsubrender_workers=6\r\n"), File.Exists(pci) ? File.ReadAllText(pci, Encoding.ASCII).Replace("\r\n", " | ") : "absent");
            }
            finally
            {
                Journal.LigneAjoutee -= capte;
                InstallUnClic.MaterielEssai = materielAvant;
            }
        }

        // ---------- Un autre PC : nom, version, textes (revue 55, points 2.5 et 2.6) ----------

        static void UnAutrePc(string d)
        {
            Titre("Un autre PC : nom et version du paquet installé, textes (revue 55, 2.5 et 2.6)");
            // (Des dossiers d'essai : Vodka.Lire ne fait que regarder.)
            // (1.7.0) La version de VODKA est lue dans le paquet (VODKA\CHANGELOG.md), plus écrite dans le launcher.
            string sansBuild = Path.Combine(d, "autre-pc-sans-build", "outil", "vodka");
            Texte(Path.Combine(sansBuild, "VODKA", "CHANGELOG.md"), "# Changelog\n\n## 0.7.1 - Particle fix, Linux launcher, shader preparation and stability\n\n- essai\n\n## 0.6.3 - avant\n");
            PaquetVodka sans = Vodka.Lire("vodka-publie", sansBuild, Vodka.NomPublie);
            Verif("2.5 : sans BUILD.txt, « VODKA 0.7.1 (installé par le launcher) », « VODKA 0.7.1 (skuza), tel qu'il est livré » (version lue dans CHANGELOG.md)",
                sans.Nom == "VODKA 0.7.1 (installé par le launcher)" && sans.Version == "VODKA 0.7.1 (skuza), tel qu'il est livré" && sans.VersionVodka == "0.7.1" && !sans.NotreBuild && !sans.Version.Contains("BUILD.txt"), sans.Nom + " ; " + sans.Version);
            string avecBuild = Path.Combine(d, "autre-pc-avec-build", "outil", "vodka");
            Texte(Path.Combine(avecBuild, "BUILD.txt"), "HNH build sur VODKA 0.7.1 (skuza, GPL-3.0-or-later)\ncommit 81e185e2 ; identifiant hnh-vodka-071-81e185e2 ; compile le 2026-12-14 13:36\n");
            PaquetVodka avec = Vodka.Lire("vodka-publie", avecBuild, Vodka.NomPublie);
            Verif("2.5 : avec BUILD.txt (notre build) : notre build, son commit, la version de VODKA de BUILD.txt (sans CHANGELOG.md)",
                avec.NotreBuild && avec.Nom == "HNH build (installé par le launcher)" && avec.Version.StartsWith("HNH build sur VODKA 0.7.1, commit 81e185e2, compilé le ", StringComparison.Ordinal), avec.Nom + " ; " + avec.Version);
            string autrePc = Path.Combine(Path.GetTempPath(), "jamais-cree", "autre-PC");
            PaquetVodka fauxPublie = Faux(autrePc, "vodka-publie", @"outil\vodka", true);
            fauxPublie.VersionVodka = "0.7.1";
            EtatVodka f = Etat(false, "", fauxPublie);
            Vodka.Choisir(f, "");
            string note = VuePrincipale.NoteBase(f);
            Verif("2.6 : sur un autre PC, la note de la version ne parle ni du secours ni de notre build", note.Contains("VODKA 0.7.1, de skuza") && !note.Contains("secours") && !note.Contains("Notre build") && !note.Contains("toutes les versions"), note);
            EtatVodka l = Etat(true, "x", Faux(autrePc, "vodka", @"references-copie\vodka-0.6.3", true), Faux(autrePc, "hnh-vodka", @"outil\hnh-vodka", true));
            l.VersionSecours = "HNH-2026.12.05.2";
            Vodka.Choisir(l, "");
            note = VuePrincipale.NoteBase(l);
            Verif("2.6 : sur le PC principal, la note garde notre build, la partie commune et le secours", note.Contains("Notre build") && note.Contains("toutes les versions VODKA") && note.Contains("Le secours est l'ancienne version (HNH-2026.12.05.2)"), note);
            var grand = new Diagnostic { Choisie = new CarteGraphique { Nom = "carte d'essai", Fabricant = "nvidia", MemoireDediee = 16L << 30 } };
            var huit = new Diagnostic { Choisie = new CarteGraphique { Nom = "carte d'essai", Fabricant = "nvidia", MemoireDediee = 8L << 30 } };
            string cg = ImageVodka.Conseil(grand), c8 = ImageVodka.Conseil(huit), c0 = ImageVodka.Conseil(null);
            Verif("2.6 : sans config connue (RAM non lue), le conseil d'image vient de la carte de ce PC (16 Go : toutes ; 8 Go : 2K DLSS Qualité ou 1080p DLAA ; inconnue : 2K DLSS Qualité)",
                cg.Contains("carte de 16 Go") && cg.Contains("toutes les images") && c8.Contains("carte de 8 Go") && c8.Contains("2K DLSS Qualité ou 1080p DLAA") && c0.Contains("2K DLSS Qualité pour commencer")
                && new[] { cg, c8, c0 }.All(x => x.EndsWith("C'est ton choix à chaque partie.", StringComparison.Ordinal) && !x.Contains("piste de FPS")), cg + " | " + c8 + " | " + c0);
        }

        // ---------- (1.7.0) VODKA 0.7.1 : version lue, programme et partie à part, listes de pipelines v2, touches ----------

        static void Vodka071(string d, string modele)
        {
            Titre("1.7.0 : VODKA 0.7.1 (version lue, programme et partie à part, listes de pipelines, touches)");
            // 1. La version de VODKA d'un paquet.
            string pv = Path.Combine(d, "version-vodka");
            Texte(Path.Combine(pv, "a", "VODKA", "CHANGELOG.md"), "# Changelog\r\n\r\n## v0.6.3 - avant\r\n");
            Texte(Path.Combine(pv, "b", "BUILD.txt"), "HNH build sur VODKA 0.7.1 (skuza, GPL-3.0-or-later) : essai\ncommit 81e185e2\n");
            Texte(Path.Combine(pv, "c", "BASE-VODKA.txt"), "base VODKA 0.7.2 (essai)\n");
            Directory.CreateDirectory(Path.Combine(pv, "d"));
            Verif("la version de VODKA : CHANGELOG.md (« ## v0.6.3 »), sinon BUILD.txt, sinon BASE-VODKA.txt, sinon rien",
                Vodka.VersionDe(Path.Combine(pv, "a")) == "0.6.3" && Vodka.VersionDe(Path.Combine(pv, "b")) == "0.7.1" && Vodka.VersionDe(Path.Combine(pv, "c")) == "0.7.2" && Vodka.VersionDe(Path.Combine(pv, "d")) == "",
                Vodka.VersionDe(Path.Combine(pv, "a")) + ", " + Vodka.VersionDe(Path.Combine(pv, "b")) + ", " + Vodka.VersionDe(Path.Combine(pv, "c")) + ", « " + Vodka.VersionDe(Path.Combine(pv, "d")) + " »");
            string reel = Path.Combine(modele, @"references-copie\vodka-0.6.3");
            if (Directory.Exists(reel)) Ecrire("  version lue dans " + reel + " : « " + Vodka.VersionDe(reel) + " »");

            // 2. La ligne « 'vodka' » de jouer.ps1 : le programme lancé ; la partie reste dans le dossier commun (D1).
            string inst = Path.Combine(d, "installation-071");
            string commun = Path.Combine(inst, "references-copie", "vodka-0.6.3"), telQuel = Path.Combine(inst, "outil", "vodka071-tel-quel");
            string ligneOrigine = "    'vodka' { $racine = Join-Path $copie 'vodka-0.6.3'; $binNom = 'VODKA'; $exeNom = 'vodka' }";
            string ligneApres = "    'vodka' { $racine = '" + telQuel + "'; $binNom = 'VODKA'; $exeNom = 'vodka' }  # VODKA 0.7.1 tel quel (installer-vodka071.ps1, 14 dec. 2026)";
            Verif("jouer.ps1 : « Join-Path $copie 'vodka-0.6.3' » et un chemin entre apostrophes sont lus ; une autre ligne ne l'est pas",
                Vodka.ProgrammeDuBanc("switch ($Paquet) {\r\n" + ligneOrigine + "\r\n}", inst) == commun && Vodka.ProgrammeDuBanc("x\n" + ligneApres + "\n", inst) == telQuel
                && Vodka.ProgrammeDuBanc("    'vodka' { $racine = $autre; }", inst) == null && Vodka.ProgrammeDuBanc("", inst) == null,
                Vodka.ProgrammeDuBanc(ligneApres, inst) ?? "null");
            // (Aucun vodka.exe : launch-banc.ps1 suffit à faire un paquet ; jamais d'exe factice dans un dossier d'essai.)
            Texte(Path.Combine(commun, "VODKA", "launch-banc.ps1"), "# essai\r\n");
            Texte(Path.Combine(commun, "VODKA", "bindings.ini"), TouchesVodka.TexteOrigine);
            Texte(Path.Combine(commun, "data", Vodka.Titre, "settings.ini"), "resolution = 2560x1440\n");
            Texte(Path.Combine(telQuel, "VODKA", "launch-banc.ps1"), "# essai\r\n");
            Texte(Path.Combine(telQuel, "VODKA", "CHANGELOG.md"), "## 0.7.1 - essai\n");
            Texte(Path.Combine(inst, "references-copie", "banc-larp131", "jouer.ps1"), "switch ($Paquet) {\r\n" + ligneOrigine + "\r\n}\r\n");
            EtatVodka avant = Vodka.Lire(inst, "");
            PaquetVodka va = avant.De("vodka");
            Verif("avant installer-vodka071 : « vodka » est le dossier commun lui-même (rien à part)", va != null && Vodka.Memes(va.Dossier, commun) && !va.DonneesAPart && Vodka.Memes(va.Reglages, Path.Combine(commun, "data", Vodka.Titre, "settings.ini")),
                va != null ? va.Dossier : "absent");
            Texte(Path.Combine(inst, "references-copie", "banc-larp131", "jouer.ps1"), "switch ($Paquet) {\r\n" + ligneApres + "\r\n}\r\n");
            EtatVodka apres = Vodka.Lire(inst, "");
            PaquetVodka vb = apres.De("vodka");
            Verif("après : « vodka » lance outil\\vodka071-tel-quel (sa version : 0.7.1) ; partie, réglages et touches restent dans references-copie\\vodka-0.6.3",
                vb != null && Vodka.Memes(vb.Dossier, telQuel) && vb.DonneesAPart && Vodka.Memes(vb.DossierDonnees, commun) && vb.VersionVodka == "0.7.1"
                && Vodka.Memes(vb.Reglages, Path.Combine(commun, "data", Vodka.Titre, "settings.ini")) && Vodka.Memes(vb.Touches, Path.Combine(commun, "VODKA", "bindings.ini"))
                && Vodka.Memes(vb.Exe, Path.Combine(telQuel, "VODKA", "vodka.exe")) && Vodka.Memes(vb.JournalJeu, Path.Combine(telQuel, "logs", "play.log")) && vb.Nom == "VODKA 0.7.1 d'origine (raccourci GTA 6)",
                vb != null ? vb.Dossier + " ; partie " + vb.DossierDonnees + " ; " + vb.Nom + " ; touches " + vb.Touches : "absent");
            Verif("après : le paquet commun (D1) est toujours « vodka »", apres.Commun == vb);
            // Sans banc (un autre PC qui aurait cette disposition) : la partie et les touches du dossier commun passent au jeu.
            var sansBanc = new EtatVodka();
            sansBanc.Paquets.Add(vb);
            Vodka.Choisir(sansBanc, "vodka");
            LancementVodka.Commande cmd = LancementVodka.Partie(sansBanc, vb, ImageVodka.De("1440"), "2560x1440", false);
            Verif("sans banc : « vodka » reçoit LARP_DATA_DIR et LARP_MNK_BINDINGS du dossier commun (sa partie n'est pas dans son programme)",
                cmd.Arguments.Contains("LARP_DATA_DIR=" + Path.Combine(commun, "data")) && cmd.Arguments.Contains("LARP_MNK_BINDINGS=" + Path.Combine(commun, "VODKA", "bindings.ini")), cmd.Arguments);

            // 3. Les listes de pipelines : VODKA 0.7 en garde jusqu'à 8 (warm-manifest-v2-<identité>.bin), la plus récente compte.
            string blobs = vb.Blobs;
            Directory.CreateDirectory(blobs);
            Verif("0.7.1 sans liste encore : le nom de la 0.6.3 en repli, « VODKA 0.7.1 en garde jusqu'à 8 »", vb.ManifestesV2 && Path.GetFileName(vb.Manifeste) == "warm-manifest-v1.bin", vb.Manifeste);
            string vieux = Path.Combine(blobs, Vodka.PrefixeManifesteV2 + "aaaa.bin"), recent = Path.Combine(blobs, Vodka.PrefixeManifesteV2 + "bbbb.bin");
            Texte(vieux, "VICMAN02 vieux");
            Texte(recent, "VICMAN02 recent");
            File.SetLastWriteTimeUtc(vieux, DateTime.UtcNow.AddHours(-2));
            File.SetLastWriteTimeUtc(recent, DateTime.UtcNow.AddMinutes(-1));
            Verif("0.7.1 : la liste la plus récente (warm-manifest-v2-bbbb.bin)", Vodka.Memes(vb.Manifeste, recent), vb.Manifeste);
            PaquetVodka v063 = avant.De("vodka");
            Verif("0.6.3 (version inconnue ou plus ancienne) : warm-manifest-v1.bin", !v063.ManifestesV2 && Path.GetFileName(v063.Manifeste) == "warm-manifest-v1.bin", v063.Manifeste);

            // 4. Les touches : celles de la 0.7.1 (cinq lignes et quatre actions de plus) quand une version 0.7 lit le fichier.
            string absent = Path.Combine(d, "touches-071", "absent", "bindings.ini");
            var t063 = new TouchesVodka(absent, "0.6.3");
            var t071 = new TouchesVodka(absent, "0.7.1");
            string[] nouvelles = { "Horn", "AircraftPitchForward", "AircraftPitchBack", "AircraftGear" };
            Verif("0.6.3 : ni klaxon, ni tangage, ni train d'atterrissage ; 0.7.1 : les quatre, avec les touches d'origine de VODKA (N, Maj, Ctrl, G)",
                t063.Actions.All(a => !nouvelles.Contains(a.Cle)) && nouvelles.All(n => t071.Actions.Any(a => a.Cle == n))
                && string.Join(",", t071.De("Horn").Origine) == "N" && string.Join(",", t071.De("AircraftPitchForward").Origine) == "Shift"
                && string.Join(",", t071.De("AircraftPitchBack").Origine) == "Ctrl" && string.Join(",", t071.De("AircraftGear").Origine) == "G"
                && t071.De("Horn").Unique && t071.De("AircraftGear").Unique && !t071.De("AircraftPitchForward").Unique && t071.De("AircraftGear").Alias.Contains("LandingGear"),
                t063.Actions.Count + " actions en 0.6.3, " + t071.Actions.Count + " en 0.7.1");
            Verif("0.7.1 : AutoPadLayout = 1 d'origine ; « Touches d'origine » donne le texte de la 0.7.1", t071.Reglage("AutoPadLayout", "auto_pad_layout") == "1" && t071.Origine == TouchesVodka.TexteOrigine071 && t063.Origine == TouchesVodka.TexteOrigine);
            string f071 = Path.Combine(d, "touches-071", "bindings.ini");
            Texte(f071, TouchesVodka.TexteOrigine.Replace("Headlights = H", "Headlights = J").Replace("# Live hotkeys", "Enabled = 0\n# Live hotkeys"));
            var r = new TouchesVodka(f071, "0.7.1");
            Verif("un fichier de la 0.6.3 lu en 0.7.1 : ses touches restent, les nouvelles actions prennent leur touche d'origine (VODKA ajoute les lignes manquantes)",
                r.De("Headlights").Jetons.SequenceEqual(new[] { "J" }) && r.De("Horn").Jetons.SequenceEqual(new[] { "N" }) && !r.De("Horn").DuFichier && !r.EstLOrigine());
            r.RemettreOrigine();
            r.Ecrire();
            Verif("« Touches d'origine » en 0.7.1 : le texte de la 0.7.1, la ligne Enabled = 0 gardée", Lu(f071) == TouchesVodka.TexteOrigine071.Replace("Sensitivity = 0.135\n", "Enabled = 0\nSensitivity = 0.135\n") && new TouchesVodka(f071, "0.7.1").Actions.All(a => a.Jetons.SequenceEqual(a.Origine)),
                Lu(f071).Length + " caractères");
            r = new TouchesVodka(f071, "0.7.1");
            r.Poser("AutoPadLayout", new[] { "auto_pad_layout" }, "0");
            Verif("AutoPadLayout écrit à sa place (une seule ligne)", System.Text.RegularExpressions.Regex.Matches(r.Texte(), @"(?m)^AutoPadLayout = ").Count == 1 && TouchesVodka.Flag(r.Reglage("AutoPadLayout")) == false);

            // 5. Le runtime Visual C++ : la version qu'il faut lue dans l'en-tête de vodka.exe (au moins 14.44).
            string exeReel = Path.Combine(modele, @"references-copie\vodka-0.6.3\VODKA\vodka.exe");
            if (File.Exists(exeReel)) Ecrire("  runtime Visual C++ qu'il faut à " + exeReel + " : " + InstallUnClic.VcMinimum(exeReel) + " ; ce PC : " + (InstallUnClic.RuntimeVcWindows() != null ? InstallUnClic.RuntimeVcWindows().ToString() : "absent"));
            Verif("un fichier qui n'est pas un programme : le minimum, 14.44", InstallUnClic.VcMinimum(Path.Combine(commun, "VODKA", "launch-banc.ps1")) == new Version(14, 44));
            Func<Version> avantVc = InstallUnClic.RuntimeVcEssai;
            try
            {
                InstallUnClic.RuntimeVcEssai = () => null;
                string manque = InstallUnClic.ManqueVc(Path.Combine(commun, "VODKA"));
                InstallUnClic.RuntimeVcEssai = () => new Version(14, 52, 37025);
                string present = InstallUnClic.ManqueVc(Path.Combine(commun, "VODKA"));
                Verif("sans runtime dans Windows ni à côté : « le runtime Visual C++ de Microsoft … absent de ce PC » ; avec la 14.52 : rien ne manque",
                    manque != null && manque.Contains("absent de ce PC") && present == null, manque ?? "null");
                Verif("le lien est celui de Microsoft (aka.ms, vc_redist.x64.exe), ouvert seulement sur un clic : le conseil le dit",
                    InstallUnClic.LienVcRedist == "https://aka.ms/vc14/vc_redist.x64.exe" && InstallUnClic.ConseilVc.Contains("Avec ton accord") && InstallUnClic.ConseilVc.Contains(InstallUnClic.BoutonVc));
            }
            finally { InstallUnClic.RuntimeVcEssai = avantVc; }
        }

        // ---------- Les commandes de lancement (construites, pas lancées) ----------

        static void Commandes(string modele, EtatVodka e)
        {
            Titre("Commandes de lancement (construites seulement ; revue 37, 3.1 et 3.2)");
            PaquetVodka h = e.De("hnh-vodka"), v = e.De("vodka");
            if (h == null || v == null || e.BancJouer.Length == 0) { Verif("les deux paquets et le banc sont là pour construire les commandes du PC principal", false); return; }
            const string tete = "-NoProfile -ExecutionPolicy Bypass -File \"";
            string banc = Path.GetDirectoryName(e.BancJouer);

            // PC principal : jouer.ps1 -Paquet -Image, la partie est mesurée.
            LancementVodka.Commande c = LancementVodka.Partie(e, v, ImageVodka.De("1440"), "2560x1440", false);
            Ecrire("  PC principal, « Continuer ma partie » : " + c.Texte);
            Verif("3.1, PC principal : « Continuer ma partie » lance jouer.ps1 -Paquet vodka -Image 1440 (partie mesurée), dans le dossier du banc",
                c.Programme.EndsWith("powershell.exe", StringComparison.OrdinalIgnoreCase) && c.Arguments == tete + e.BancJouer + "\" -Paquet vodka -Image 1440" && c.Dossier == banc, c.Arguments);
            c = LancementVodka.Partie(e, v, ImageVodka.De("1440n"), "2560x1440", false);
            Verif("3.1 : le 2K natif passe -Image 1440n", c.Arguments.EndsWith("-Paquet vodka -Image 1440n", StringComparison.Ordinal), c.Arguments);
            c = LancementVodka.Partie(e, h, ImageVodka.De("4k"), "3840x2160", false);
            Verif("3.1 : notre build choisi : -Paquet hnh-vodka (la partie commune lui est passée par le banc, D1)", c.Arguments == tete + e.BancJouer + "\" -Paquet hnh-vodka -Image 4k" && !c.Arguments.Contains("-Reglages"), c.Arguments);
            c = LancementVodka.Partie(e, v, null, "1600x900", false);
            Verif("3.1 : une image hors des quatre : le banc reçoit le 2K DLSS Qualité", c.Arguments.EndsWith("-Paquet vodka -Image 1440", StringComparison.Ordinal), c.Arguments);
            c = LancementVodka.Partie(e, v, ImageVodka.De("1080"), "1920x1080", true);
            Verif("en essai seulement : -Simuler à la fin", c.Arguments.EndsWith("-Image 1080 -Simuler", StringComparison.Ordinal));
            var pub = Faux(modele, "vodka-publie", @"outil\vodka", true);
            c = LancementVodka.Partie(e, pub, ImageVodka.De("1440"), "2560x1440", false);
            Verif("PC principal, une version que le banc ne connaît pas : son lanceur en direct, avec la partie, les touches et l'image communes",
                c.Arguments == tete + pub.Lanceur + "\" -Reglages \"LARP_DATA_DIR=" + Path.Combine(v.Donnees, "data") + ",LARP_MNK_BINDINGS=" + v.Touches + ",LARP_RESOLUTION=2560x1440\"" && c.Dossier == pub.Bin, c.Arguments);

            // Autre PC (pas de banc) : le paquet installé, en direct, sans mesure.
            string autrePc = Path.Combine(Path.GetTempPath(), "jamais-cree", "autre-PC");
            EtatVodka f = Etat(false, "", Faux(autrePc, "vodka-publie", @"outil\vodka", true));
            Vodka.Choisir(f, "");
            c = LancementVodka.Partie(f, f.Actif, ImageVodka.De("1440"), "2560x1440", false);
            Ecrire("  Autre PC, « Continuer ma partie » : " + c.Texte);
            Verif("3.1, autre PC : « Continuer ma partie » lance launch-banc.ps1 du paquet installé, sans banc ni réglage de plus",
                c.Arguments == tete + f.Actif.Lanceur + "\"" && c.Dossier == f.Actif.Bin && !c.Arguments.Contains("jouer.ps1"), c.Arguments);
            f = Etat(false, "", Faux(autrePc, "vodka-publie", @"outil\vodka", true), Faux(autrePc, "hnh-vodka", @"outil\hnh-vodka", true));
            Vodka.Choisir(f, "hnh-vodka");
            c = LancementVodka.Partie(f, f.Actif, ImageVodka.De("4k"), "3840x2160", false);
            Verif("autre PC, une deuxième version choisie : la partie, les touches et l'image communes lui sont passées (D1)",
                c.Arguments == tete + f.Actif.Lanceur + "\" -Reglages \"LARP_DATA_DIR=" + Path.Combine(autrePc, "outil", "vodka", "data") + ",LARP_MNK_BINDINGS=" + f.Commun.Touches + ",LARP_RESOLUTION=3840x2160\"", c.Arguments);
            c = LancementVodka.Partie(f, f.Actif, null, "autre", false);
            Verif("   une taille illisible n'est pas passée (VODKA garde la sienne)", c.Arguments.EndsWith(",LARP_MNK_BINDINGS=" + f.Commun.Touches + "\"", StringComparison.Ordinal), c.Arguments);
            f = Etat(false, "", Faux(Path.Combine(autrePc, "a,b"), "vodka-publie", @"outil\vodka", true), Faux(autrePc, "hnh-vodka", @"outil\hnh-vodka", true));
            Vodka.Choisir(f, "hnh-vodka");
            bool refuse = false;
            string dit = "";
            try { LancementVodka.Partie(f, f.Actif, ImageVodka.De("1440"), "2560x1440", false); } catch (InvalidOperationException x) { refuse = true; dit = x.Message; }
            Verif("   un chemin commun avec une virgule est refusé, plutôt que coupé ; le message dit pourquoi (revue 55, 3.2)", refuse && dit.Contains("contient une virgule, un guillemet ou un %") && dit.EndsWith("elle ne peut pas lui être passée", StringComparison.Ordinal), dit);
            // Revue 55, remarque 3.1 : un % dans un chemin qui passe par « cmd /c » (cmd y développerait %NOM%).
            f = Etat(false, "", Faux(Path.Combine(autrePc, "a%TEMP%b"), "vodka-publie", @"outil\vodka", true));
            Vodka.Choisir(f, "");
            refuse = false; dit = "";
            try { LancementVodka.Partie(f, f.Actif, ImageVodka.De("1440"), "2560x1440", false); } catch (InvalidOperationException x) { refuse = true; dit = x.Message; }
            Verif("   3.1 : un dossier du jeu avec un % est refusé (cmd le développerait), avec la raison", refuse && dit.StartsWith("le chemin du jeu contient un % (", StringComparison.Ordinal), dit);
            EtatVodka bancPct = Etat(false, Path.Combine(autrePc, "100%", "jouer.ps1"), Faux(autrePc, "vodka", @"references-copie\vodka-0.6.3", true));
            Vodka.Choisir(bancPct, "");
            refuse = false; dit = "";
            try { LancementVodka.Partie(bancPct, bancPct.Actif, ImageVodka.De("1440"), "2560x1440", true); } catch (InvalidOperationException x) { refuse = true; dit = x.Message; }
            Verif("   3.1 : un banc dans un dossier avec un % est refusé aussi", refuse && dit.StartsWith("le chemin du banc contient un % (", StringComparison.Ordinal), dit);

            // « Partie de mesure (bateau) » : -Partie depart (revue 37, 3.2).
            LancementVodka.Commande m = LancementVodka.Mesure(e, h, ImageVodka.De("4k"), false);
            Ecrire("  « Partie de mesure (bateau) » : " + m.Texte);
            Verif("3.2 : « Partie de mesure (bateau) » lance jouer.ps1 -Paquet hnh-vodka -Image 4k -Partie depart", m.Arguments == tete + e.BancJouer + "\" -Paquet hnh-vodka -Image 4k -Partie depart", m.Arguments);
            refuse = false;
            try { LancementVodka.Mesure(e, pub, ImageVodka.De("1440"), true); } catch (InvalidOperationException) { refuse = true; }
            Verif("le banc ne prend que les paquets qu'il connaît (hnh-vodka, vodka)", refuse);
            refuse = false;
            try { LancementVodka.Mesure(Etat(false, "", v), v, ImageVodka.De("1440"), true); } catch (InvalidOperationException) { refuse = true; }
            Verif("sans banc, pas de partie de mesure", refuse);
            string fs = LancementVodka.FichierSortie(h, "partie", new DateTime(2026, 12, 12, 18, 40, 5));
            Verif("ce qu'écrit une partie va dans les données du launcher", fs == Path.Combine(Chemins.DonneesAppli, "parties", "20261212-184005-partie-hnh-vodka.txt"), fs);
        }

        // ---------- Les mots du launcher contre jouer.ps1 (jouer.ps1 -Simuler) ----------

        static string Ligne(List<string> lignes, string debut) { return lignes.FirstOrDefault(l => l.StartsWith(debut, StringComparison.Ordinal)) ?? ""; }

        // Le nom que jouer.ps1 donne à chaque image (son tableau $images).
        static readonly Dictionary<string, string> NomsDuBanc = new Dictionary<string, string>
        {
            { "1080", "1080p (DLAA)" }, { "1440", "2K 1440p (DLSS Qualite)" }, { "4k", "4K 2160p (DLSS Performance)" }, { "1440n", "2K 1440p natif (DLAA)" },
        };

        static List<string> Simuler(LancementVodka.Commande c, PaquetVodka p, string f, out int code)
        {
            LancementVodka.Resultat r = LancementVodka.Lancer(c, p.Exe, f, null, null, CancellationToken.None);
            code = r.Erreur != null ? -1 : r.Code;
            lock (r.Lignes) return r.Lignes.ToList();
        }

        static void Banc(string d, EtatVodka e)
        {
            Titre("Les mots du launcher contre jouer.ps1 (jouer.ps1 -Simuler, sur les vrais fichiers, rien d'écrit)");
            if (e.BancJouer.Length == 0) { Ecrire("  (pas de banc sur ce PC : sauté)"); return; }
            PaquetVodka v = e.De("vodka"), h = e.De("hnh-vodka");
            if (v == null || !v.Pret) { Verif("la copie de référence est là pour simuler", false); return; }
            int code;
            foreach (ImageVodka im in ImageVodka.DuBanc)
            {
                List<string> l = Simuler(LancementVodka.Partie(e, v, im, im.Taille, true), v, Path.Combine(d, "banc", "vodka-" + im.Cle + ".txt"), out code);
                string image = Ligne(l, "[simuler] Image : "), ecrit = Ligne(l, "[simuler] remettrait ");
                bool bon = code == 0 && image.StartsWith("[simuler] Image : " + NomsDuBanc[im.Cle] + " (donnee au lancement", StringComparison.Ordinal)
                    && ecrit.Contains("ecrirait : resolution = " + im.Taille + " ; upscaler_mode = " + im.Mode);
                Verif("3.1 : jouer.ps1 comprend -Paquet vodka -Image " + im.Cle + " et écrira " + im.Taille + " en " + im.Mode, bon, "code " + code + " ; " + image + (bon ? "" : " ; " + ecrit + " ; sortie : " + string.Join(" / ", l.Take(14))));
                if (im.Cle == ImageVodka.ParDefaut)
                {
                    string partie = Ligne(l, "[simuler] Partie : ");
                    Verif("3.1 : sur le PC principal, « Continuer ma partie » reprend sa partie (jouer.ps1 le dit)", partie.StartsWith("[simuler] Partie : reprend ", StringComparison.Ordinal), partie);
                }
            }
            if (h != null && h.Pret)
            {
                List<string> l = Simuler(LancementVodka.Partie(e, h, ImageVodka.De("1440"), "2560x1440", true), h, Path.Combine(d, "banc", "hnh-vodka-1440.txt"), out code);
                Verif("3.1 : jouer.ps1 comprend -Paquet hnh-vodka -Image 1440", code == 0 && Ligne(l, "[simuler] Image : ").StartsWith("[simuler] Image : " + NomsDuBanc["1440"], StringComparison.Ordinal), "code " + code);
                string partie = Ligne(l, "[simuler] Partie : ");
                Ecrire("  D1 (banc, tâche 47) : avec hnh-vodka, " + (partie.StartsWith("[simuler] Partie : reprend ", StringComparison.Ordinal) ? "jouer.ps1 reprend la partie commune" : "jouer.ps1 ne reprend pas encore la partie commune") + " : " + partie);
            }
            List<string> m = Simuler(LancementVodka.Mesure(e, v, ImageVodka.De("1440"), true), v, Path.Combine(d, "banc", "vodka-depart.txt"), out code);
            string depart = Ligne(m, "[simuler] Partie : ");
            Verif("3.2 : jouer.ps1 comprend -Partie depart (la partie repart du bateau)", code == 0 && depart.Contains("bateau"), "code " + code + " ; " + depart);
            bool range = m.Any(x => x.Contains("avant-depart"));
            Ecrire("  4.1 (banc, tâche 47) : avec « depart », jouer.ps1 " + (range ? "rangerait encore la partie du joueur (avant-depart)" : "ne range pas la partie du joueur") + " ; bouton « Partie de mesure (bateau) » " + (e.DepartSur ? "proposé" : "pas proposé") + " (« " + Vodka.MarqueDepartSur + " » " + (e.DepartSur ? "" : "absent ") + "dans jouer.ps1)");
            Verif("le bouton « Partie de mesure (bateau) » n'est proposé que si « depart » ne range plus la partie du joueur", !e.DepartSur || !range, e.DepartSur ? "proposé" : "pas proposé");

            // Revue 55, point 2.3, de bout en bout : un vrai refus de jouer.ps1, sur un mot qu'il ne comprend pas
            // (« -Image 720 ») ; il refuse en lisant ses mots, avant toute action, et -Simuler reste sur la ligne.
            LancementVodka.Commande refus = LancementVodka.Partie(e, v, ImageVodka.De("1440"), "2560x1440", true);
            refus.Arguments = refus.Arguments.Replace(" -Image 1440 ", " -Image 720 ");
            if (!refus.Arguments.EndsWith(" -Simuler", StringComparison.Ordinal) || refus.Arguments.IndexOf(" -Image 720 ", StringComparison.Ordinal) < 0)
            {
                Verif("2.3 de bout en bout : la commande du refus garde -Simuler", false, refus.Texte);
                return;
            }
            LancementVodka.Resultat rr = LancementVodka.Lancer(refus, v.Exe, Path.Combine(d, "banc", "vodka-refus-720.txt"), null, null, CancellationToken.None);
            LancementVodka.Bilan br = LancementVodka.Finir(rr);
            Verif("2.3 de bout en bout : jouer.ps1 refuse « -Image 720 » ; le launcher dit « Le jeu n'a pas démarré : pas compris : 720 (…) », sans le bloc de PowerShell",
                rr.Erreur == null && rr.Code == 1 && !rr.JeuVu && br.PasDemarre && SansBloc(br) && br.Couleur == "Alerte"
                && br.Message.StartsWith("Le jeu n'a pas démarré : pas compris : 720 (paquet : vodka, hnh-vodka, ", StringComparison.Ordinal) && br.Message.EndsWith(" ou depart).", StringComparison.Ordinal),
                "code " + rr.Code + " ; " + br.Message + " | " + string.Join(" / ", br.Lignes));
        }

        // Revue 64, point 2.1, de bout en bout : les « il manque un fichier » de launch-banc.ps1 et de jouer.ps1
        // (leurs lignes « if (-not (Test-Path -LiteralPath $x)) { throw … } », lues dans les vrais scripts), avec
        // un long chemin sans espace, écrits par un vrai PowerShell lancé comme le launcher le lance. Seule cette
        // ligne est reprise, dans un petit script du dossier d'essai : rien d'autre de ces scripts ne tourne (ni
        // le jeu, ni le banc), et le chemin qui manque est dans le dossier d'essai. Le message attendu est celui
        // que PowerShell calcule lui-même (l'expression du « throw », écrite dans un fichier juste avant).
        static void MessagesLongs(string d, EtatVodka e)
        {
            Titre("Un long chemin coupé au milieu d'un mot, de bout en bout (revue 64, 2.1 : les « throw » de launch-banc.ps1 et de jouer.ps1, par un vrai PowerShell)");
            PaquetVodka v = e.De("vodka");
            var scripts = new List<string>();
            if (v != null && File.Exists(v.Lanceur)) scripts.Add(v.Lanceur);
            if (e.BancJouer.Length > 0 && File.Exists(e.BancJouer)) scripts.Add(e.BancJouer);
            if (scripts.Count == 0) { Ecrire("  (ni launch-banc.ps1 ni jouer.ps1 ici : sauté)"); return; }
            string dossier = Path.Combine(d, "banc", "fin-longue");
            Directory.CreateDirectory(dossier);
            string loin = Path.Combine(dossier, "un-dossier-tres-long-sans-aucune-espace-pour-voir-comment-powershell-coupe-un-chemin", "outil", "vodka", "VODKA");
            string ps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
            foreach (string s in scripts)
            {
                string[] lignes = File.ReadAllLines(s);
                int trouvees = 0;
                for (int i = 0; i < lignes.Length; i++)
                {
                    Match m = Regex.Match(lignes[i], @"^\s*if \(-not \(Test-Path -LiteralPath \$(\w+)\)\) \{ throw (.+?) \}\s*$");
                    if (!m.Success) continue;
                    trouvees++;
                    string nom = Path.GetFileName(s) + ":" + (i + 1), cle = Path.GetFileNameWithoutExtension(s) + "-" + (i + 1);
                    string variable = m.Groups[1].Value;
                    string manque = Path.Combine(loin, variable == "gameFile" ? "game-dir.txt" : variable == "title" ? "game_scarlett_master.exe" : Path.Combine("D3D12", "D3D12Core.dll"));
                    // (Revue 64 bis, 6.1 : la ligne seule, puis après un Write-Host de toute la largeur (119 caractères)
                    // juste avant le « throw » : cette ligne reste à part, elle ne se colle pas devant le message.)
                    string pleine = "[jouer] " + new string('-', 111);
                    foreach (bool avecPleine in new[] { false, true })
                    {
                        string cleV = cle + (avecPleine ? "-ligne-pleine" : "");
                        string essai = Path.Combine(dossier, cleV + ".ps1"), attendu = Path.Combine(dossier, cleV + "-message.txt");
                        File.WriteAllText(essai, "# Essai du launcher (revue 64, point 2.1" + (avecPleine ? ", et 6.1 : une ligne pleine juste avant" : "") + ") : la ligne " + nom + ", seule, avec un long chemin qui manque.\r\n"
                            + "$ErrorActionPreference = 'Stop'\r\n"
                            + "$" + variable + " = '" + manque.Replace("'", "''") + "'\r\n"
                            + "[System.IO.File]::WriteAllText('" + attendu.Replace("'", "''") + "', " + m.Groups[2].Value + ", (New-Object System.Text.UTF8Encoding($false)))\r\n"
                            + (avecPleine ? "Write-Host '" + pleine + "'\r\n" : "")
                            + lignes[i].Trim() + "\r\n", new UTF8Encoding(true));
                        var c = new LancementVodka.Commande { Programme = ps, Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + essai + "\"", Dossier = dossier };
                        LancementVodka.Resultat r = LancementVodka.Lancer(c, Path.Combine(loin, "vodka.exe"), Path.Combine(dossier, cleV + "-sortie.txt"), null, null, CancellationToken.None);
                        LancementVodka.Bilan b = LancementVodka.Finir(r);
                        string message = File.Exists(attendu) ? File.ReadAllText(attendu) : "";
                        List<string> sortie;
                        lock (r.Lignes) sortie = r.Lignes.ToList();
                        // (PowerShell a bien coupé le chemin au milieu d'un mot : un premier morceau du message, sans
                        // espace à la fin, suivi dans le message d'un caractère qui n'est pas une espace.)
                        string morceau = sortie.FirstOrDefault(l => l.Length > 20 && l.Length < message.Length && message.StartsWith(l, StringComparison.Ordinal)) ?? "";
                        bool coupe = morceau.Length > 0 && morceau[morceau.Length - 1] != ' ' && message[morceau.Length] != ' ';
                        bool bon = r.Erreur == null && r.Code == 1 && !r.JeuVu && message.IndexOf(manque, StringComparison.Ordinal) >= 0 && coupe
                            && b.PasDemarre && b.Couleur == "Alerte" && SansBloc(b) && b.Message == "Le jeu n'a pas démarré : " + message + (message.EndsWith(".", StringComparison.Ordinal) ? "" : ".")
                            && (!avecPleine || (sortie.Contains(pleine) && b.Message.IndexOf("-----", StringComparison.Ordinal) < 0));
                        Verif("2.1 de bout en bout, " + nom + (avecPleine ? ", après une ligne de 119 caractères (6.1)" : "") + " : message de " + message.Length + " caractères, coupé par PowerShell au milieu du chemin ; le bandeau le dit en entier" + (avecPleine ? ", sans la ligne d'avant" : ""), bon,
                            "code " + r.Code + " ; premier morceau : " + morceau.Length + " caractères ; " + b.Message + (bon ? "" : " | sortie : " + string.Join(" / ", sortie)));
                    }
                }
                Verif("2.1 de bout en bout : les lignes « il manque un fichier » de " + Path.GetFileName(s) + " sont trouvées", trouvees > 0, trouvees + " ligne(s)");
            }
        }

        // ---------- (1.7.1) Les trois configs, les préréglages de K4, le retour ; versions lues ; BUILD.txt ; copies ----------

        static void Config171(string d, string modele, EtatVodka reel)
        {
            Titre("1.7.1 : config de chaque PC (GROSSE, MOYENNE, BASSE), préréglages de K4, retour ; versions lues ; BUILD.txt ; copies du launcher");
            const long Gio = 1L << 30;
            Func<double, long> go = x => (long)(x * Gio);
            string[] interdits = { "LARP_HNH_BUDGET_CARTE_MB", "LARP_KEPT_MIPS_MB", "LARP_SUBRENDER_WORKERS", "LARP_THIN_THREADS", "LARP_INFLATE_CACHE_MB", "LARP_DSTORAGE_WORKERS",
                "LARP_PIPELINE_WORKERS", "LARP_PRELOAD_NO_DEPTH", "LARP_HOST_RAM_FLOOR_MB", "LARP_KEEP_GRAPHICS_PIPELINES", "LARP_PIPELINE_RECOVERY", "LARP_DRIVER_CACHE_TRIM", "LARP_LAZY_PIPELINES" };
            const string c12 = "LARP_ALIAS_SHARE=1,LARP_TEX_BLOCK_MB=32,LARP_CARD_HEAP_MB=64", p16 = "LARP_ARENA_KEEP=64";
            // 1. Les règles de configs.md (paragraphe 4) et les préréglages de K4 (paragraphes 2 et 3), cas par cas.
            var cas = new[]
            {
                new { Carte = "NVIDIA GeForce RTX 5080", Mem = 15.92, Ram = 31.8, Niveau = ConfigPc.Grosse, Image = "1440n", Vars = "", Ram16 = "normal" },
                new { Carte = "NVIDIA GeForce RTX 5070", Mem = 11.94, Ram = 31.8, Niveau = ConfigPc.Moyenne, Image = "1440", Vars = c12, Ram16 = "normal" },
                new { Carte = "NVIDIA GeForce RTX 4070", Mem = 11.72, Ram = 15.8, Niveau = ConfigPc.Basse, Image = "1440e", Vars = c12 + "," + p16, Ram16 = "16go" },
                new { Carte = "NVIDIA GeForce RTX 4070", Mem = 11.72, Ram = 31.8, Niveau = ConfigPc.Basse, Image = "1440e", Vars = c12, Ram16 = "normal" },
                new { Carte = "NVIDIA GeForce RTX 5070 Ti", Mem = 15.6, Ram = 31.8, Niveau = ConfigPc.Grosse, Image = "1440n", Vars = "", Ram16 = "normal" },
                new { Carte = "NVIDIA GeForce RTX 4080", Mem = 15.6, Ram = 15.8, Niveau = ConfigPc.Basse, Image = "1440e", Vars = p16, Ram16 = "16go" },
                new { Carte = "NVIDIA GeForce RTX 4070 Ti SUPER", Mem = 15.6, Ram = 31.8, Niveau = ConfigPc.Moyenne, Image = "1440", Vars = "", Ram16 = "normal" },
                new { Carte = "NVIDIA GeForce RTX 4070 SUPER", Mem = 11.72, Ram = 31.8, Niveau = ConfigPc.Moyenne, Image = "1440", Vars = c12, Ram16 = "normal" },
                new { Carte = "NVIDIA GeForce RTX 3080 Ti", Mem = 11.72, Ram = 31.8, Niveau = ConfigPc.Basse, Image = "1440e", Vars = c12, Ram16 = "normal" },
                new { Carte = "NVIDIA GeForce RTX 4060", Mem = 7.8, Ram = 15.8, Niveau = ConfigPc.SousBasse, Image = "", Vars = p16, Ram16 = "16go" },
                new { Carte = "Carte d'essai sans nom connu", Mem = 16.0, Ram = 31.8, Niveau = ConfigPc.Moyenne, Image = "1440", Vars = "", Ram16 = "normal" },
                new { Carte = "NVIDIA GeForce RTX 4090 Laptop GPU", Mem = 16.0, Ram = 31.8, Niveau = ConfigPc.Moyenne, Image = "1440", Vars = "", Ram16 = "normal" },
                new { Carte = "", Mem = 0.0, Ram = 31.8, Niveau = ConfigPc.Inconnue, Image = "", Vars = "", Ram16 = "normal" },
                new { Carte = "NVIDIA GeForce RTX 5080", Mem = 15.92, Ram = 0.0, Niveau = ConfigPc.Inconnue, Image = "", Vars = "", Ram16 = "normal" },
            };
            var faux = new List<string>();
            foreach (var x in cas)
            {
                ConfigPc c = ConfigPc.Classer(x.Carte, go(x.Mem), "DirectX", go(x.Ram));
                string vars = string.Join(",", c.Variables);
                bool bon = c.Niveau == x.Niveau && c.CleImage == x.Image && vars == x.Vars && c.ModeRam == x.Ram16 && !c.Variables.Any(v => interdits.Any(i => v.StartsWith(i + "=", StringComparison.Ordinal)));
                if (!bon) faux.Add(x.Carte + " " + x.Mem + " Gio, " + x.Ram + " Gio : " + c.Niveau + ", « " + c.CleImage + " », « " + vars + " », " + c.ModeRam + " (" + c.Pourquoi + ")");
            }
            Verif("configs.md paragraphe 4 et K4 : " + cas.Length + " PC d'essai rangés (5080 GROSSE ; 5070 MOYENNE + « carte 12 Go » ; 4070 et 16 Go BASSE + les deux ; 4070 BASSE par son indice ; 4060 sous la BASSE ; carte inconnue par sa mémoire ; RAM ou carte non lue : rien) ; aucune variable interdite par K4, aucun nombre de fils",
                faux.Count == 0, faux.Count == 0 ? "" : string.Join(" | ", faux));
            bool bornes = ConfigPc.Classer("NVIDIA GeForce RTX 5070", 11 * Gio, "DirectX", 31 * Gio).Carte12Go && !ConfigPc.Classer("NVIDIA GeForce RTX 5070", 11 * Gio - 1, "DirectX", 31 * Gio).Carte12Go
                && ConfigPc.Classer("NVIDIA GeForce RTX 5070", 11 * Gio - 1, "DirectX", 31 * Gio).Niveau == ConfigPc.SousBasse && !ConfigPc.Classer("NVIDIA GeForce RTX 5080", 15 * Gio, "DirectX", 31 * Gio).Carte12Go
                && ConfigPc.Classer("NVIDIA GeForce RTX 5080", 15 * Gio, "DirectX", 30 * Gio).Niveau == ConfigPc.Grosse && ConfigPc.Classer("NVIDIA GeForce RTX 5080", 15 * Gio, "DirectX", 30 * Gio - 1).Niveau == ConfigPc.Moyenne
                && ConfigPc.Classer("NVIDIA GeForce RTX 5080", 16 * Gio, "DirectX", 20 * Gio).Pc16Go && !ConfigPc.Classer("NVIDIA GeForce RTX 5080", 16 * Gio, "DirectX", 20 * Gio + 1).Pc16Go;
            Verif("les bornes en Gio : carte de 11 Gio « carte 12 Go », 15 Gio non ; RAM de 20 Gio « PC 16 Go », un octet de plus non ; 30 Gio de RAM pour la GROSSE", bornes);
            Verif("l'indice d'une carte se lit dans son nom (RTX 5080 100, 5070 72, 4070 60, 5070 Ti 87 ; « Ti SUPER » avant « Ti » ; portable : inconnu)",
                ConfigPc.IndiceDe("NVIDIA GeForce RTX 5080") == 100 && ConfigPc.IndiceDe("NVIDIA GeForce RTX 5070") == 72 && ConfigPc.IndiceDe("NVIDIA GeForce RTX 4070") == 60
                && ConfigPc.IndiceDe("NVIDIA GeForce RTX 5070 Ti") == 87 && ConfigPc.IndiceDe("NVIDIA GeForce RTX 4070 Ti SUPER") == 81 && ConfigPc.IndiceDe("NVIDIA GeForce RTX 4070 Ti") == 74
                && ConfigPc.IndiceDe("NVIDIA GeForce RTX 4060 Laptop GPU") == null && ConfigPc.IndiceDe("AMD Radeon RX 7900 XTX") == null && ConfigPc.IndiceDe("") == null);

            // 2. Ce PC : la vraie carte par DXGI et la vraie RAM (rien n'est créé sur la carte). Il reste en GROSSE, sans rien.
            Diagnostic dici = Diagnostiquer.Materiel();
            ConfigPc ici = ConfigPc.De(dici);
            Ecrire("  ce PC : " + ici.Materiel() + " ; " + ici.Phrase() + (dici.CarteDx != null ? " (DXGI : « " + dici.CarteDx.Nom + " », " + dici.CarteDx.Memoire + " octets, ordre « " + dici.CarteDx.Ordre + " »)" : " (DXGI non lu)"));
            long registre = dici.Choisie != null ? dici.Choisie.MemoireDediee : 0;
            Verif("ce PC : DXGI lit la carte du jeu (sa mémoire dédiée, au plus celle que dit Windows) ; config GROSSE, image 2K natif, aucune variable (rien ne change ici)",
                dici.CarteDx != null && dici.CarteDx.Memoire > 0 && (registre == 0 || dici.CarteDx.Memoire <= registre + Gio) && ici.Niveau == ConfigPc.Grosse && ici.CleImage == "1440n" && ici.Variables.Count == 0
                && ici.OrigineMemoire == "DirectX", ici.Materiel() + " ; Windows : " + registre + " octets");
            Verif("sur le PC du banc, aucune variable n'est passée, quel que soit le paquet (même une config BASSE d'essai)", reel.PcDuBanc && Prereglages(reel, ConfigPc.Classer("NVIDIA GeForce RTX 4070", go(11.72), "DirectX", go(15.8))).All(l => l.Count == 0));

            // 3. Les commandes : les préréglages passent à HNH build sur un autre PC ; jamais à « VODKA », ni après le retour.
            string autre = Path.Combine(d, "config-171", "autre-pc");
            PaquetVodka hb = Faux(autre, "vodka-publie", @"outil\vodka", true), vo = Faux(autre, "vodka-officiel", @"outil\vodka-officiel", true);
            EtatVodka f = Etat(false, "", hb, vo);
            Vodka.Choisir(f, "");
            f.Config = ConfigPc.Classer("NVIDIA GeForce RTX 4070", go(11.72), "DirectX", go(15.8));
            string ah = LancementVodka.Partie(f, hb, ImageVodka.De("1440e"), "2560x1440", false).Arguments;
            Verif("autre PC, HNH build, config BASSE (4070, 16 Go) : -Reglages porte le niveau « basse » (1.7.2), « carte 12 Go » et « PC 16 Go », rien d'autre", ah.EndsWith(" -Reglages \"LARP_HNH_PREREGLAGE=basse," + c12 + "," + p16 + "\"", StringComparison.Ordinal) && !ah.Contains("jouer.ps1"), ah);
            string av = LancementVodka.Partie(f, vo, ImageVodka.De("1440e"), "2560x1440", false).Arguments;
            Verif("autre PC, « VODKA » : aucun préréglage (tel que son auteur le publie)", !av.Contains("LARP_ALIAS_SHARE") && !av.Contains("LARP_ARENA_KEEP") && !av.Contains("LARP_HNH_PREREGLAGE"), av);
            f.PrereglagesCoupes = true;
            string ar = LancementVodka.Partie(f, hb, ImageVodka.De("1440"), "2560x1440", false).Arguments;
            Verif("« Revenir aux réglages d'origine » : HNH build sans aucun préréglage", !ar.Contains("LARP_ALIAS_SHARE") && !ar.Contains("LARP_ARENA_KEEP") && !ar.Contains("-Reglages"), ar);
            f.PrereglagesCoupes = false;
            f.Config = ConfigPc.Classer("NVIDIA GeForce RTX 5080", go(15.92), "DirectX", go(31.8));
            string ag = LancementVodka.Partie(f, hb, ImageVodka.De("1440n"), "2560x1440", false).Arguments;
            Verif("autre PC en GROSSE : son niveau seul (1.7.2 : LARP_HNH_PREREGLAGE=grosse, la base de HNH build)", ag.EndsWith(" -Reglages \"LARP_HNH_PREREGLAGE=grosse\"", StringComparison.Ordinal), ag);
            EtatVodka bancEssai = Etat(false, Path.Combine(autre, "banc", "jouer.ps1"), Faux(autre, "vodka", @"references-copie\vodka-0.6.3", true), hb);
            Vodka.Choisir(bancEssai, "");
            bancEssai.Config = ConfigPc.Classer("NVIDIA GeForce RTX 4070", go(11.72), "DirectX", go(15.8));
            string ab = LancementVodka.Partie(bancEssai, bancEssai.De("vodka"), ImageVodka.De("1440e"), "2560x1440", true).Arguments;
            string ap = LancementVodka.Partie(bancEssai, hb, ImageVodka.De("1440"), "2560x1440", false).Arguments;
            Verif("PC du banc : le banc reçoit le 2K DLSS Qualité pour le 2K DLSS Équilibré, sans variable ; un paquet hors banc n'en reçoit pas non plus",
                ab.EndsWith("-Paquet vodka -Image 1440 -Simuler", StringComparison.Ordinal) && !ab.Contains("-Reglages") && !ap.Contains("LARP_ALIAS_SHARE") && !ap.Contains("LARP_ARENA_KEEP") && !ap.Contains("LARP_HNH_PREREGLAGE"), ab + " | " + ap);

            // 4. Chantier P4 : quand le paquet pose LARP_HNH_PLACEMENT = '1', les fils de hnh-pc.ini ne passent plus.
            string pq = Path.Combine(d, "config-171", "placement");
            Texte(Path.Combine(pq, InstallUnClic.ProfilPc.NomFichier), "console=series-x\r\nsubrender_workers=6\r\n");
            var pp = new PaquetVodka { Cle = "vodka-publie", Nom = "essai", Dossier = pq };
            EtatVodka fp = Etat(false, "", pp);
            Vodka.Choisir(fp, "");
            Func<string, string> avec = ligne => { Texte(Path.Combine(pq, "VODKA", "launch-banc.ps1"), "# essai : jamais lance\r\n" + ligne + "\r\n$env:LARP_SUBMIT_AHEAD = '1'\r\n"); return LancementVodka.Partie(fp, pp, ImageVodka.De("1440"), "2560x1440", false).Arguments; };
            string sans = avec("# rien"), un = avec("$env:LARP_HNH_PLACEMENT = '1'"), journal = avec("$env:LARP_HNH_PLACEMENT = 'journal'"), commente = avec("# $env:LARP_HNH_PLACEMENT = '1'");
            Verif("P4 : les fils de hnh-pc.ini passent tant que le paquet ne pose pas LARP_HNH_PLACEMENT = '1' ; avec lui, plus de LARP_SUBRENDER_WORKERS (« journal », une ligne en commentaire : rien ne change)",
                sans.Contains("LARP_SUBRENDER_WORKERS=6") && !un.Contains("LARP_SUBRENDER_WORKERS") && journal.Contains("LARP_SUBRENDER_WORKERS=6") && commente.Contains("LARP_SUBRENDER_WORKERS=6"), un);

            // 5. hnh-pc.ini : les lignes de la config (prereglage, image, mode_ram), le reste gardé ; jamais créé.
            string pi = Path.Combine(d, "config-171", "profil");
            Directory.CreateDirectory(pi);
            var dg = new Diagnostic { Coeurs = 14, CoeursRapides = 6, RamUtilisable = go(15.8), RamInstallee = 16 * Gio, CarteDx = new Dxgi.Carte { Nom = "NVIDIA GeForce RTX 4070", Memoire = go(11.72), Ordre = "essai" } };
            dg.Choisie = new CarteGraphique { Nom = "NVIDIA GeForce RTX 4070", Fabricant = "nvidia", Materielle = true, MemoireDediee = 12 * Gio };
            string phrase = InstallUnClic.ProfilPc.Ecrire(pi, () => dg);
            string fini = Path.Combine(pi, InstallUnClic.ProfilPc.NomFichier);
            string txt = File.ReadAllText(fini, Encoding.ASCII), console;
            Verif("hnh-pc.ini à l'installation : console et fils comme avant, puis prereglage=basse, image=1440e, mode_ram=16go, en ASCII ; la phrase dit la config",
                txt.Contains("\r\nconsole=series-x\r\nsubrender_workers=6\r\n") && txt.EndsWith("prereglage=basse\r\nimage=1440e\r\nmode_ram=16go\r\n", StringComparison.Ordinal) && File.ReadAllBytes(fini).All(o => o < 128)
                && InstallUnClic.ProfilPc.Lire(pi, out console) == "6" && console == "series-x" && phrase.Contains("config BASSE (2K DLSS Équilibré, préréglages « carte 12 Go » et « PC 16 Go »)"), txt.Replace("\r\n", " | ") + " ; " + phrase);
            bool change = InstallUnClic.ProfilPc.NoterConfig(pi, ConfigPc.Classer("NVIDIA GeForce RTX 5070", go(11.94), "DirectX", go(31.8)));
            string txt2 = File.ReadAllText(fini, Encoding.ASCII);
            bool rien = !InstallUnClic.ProfilPc.NoterConfig(pi, ConfigPc.Classer("NVIDIA GeForce RTX 5070", go(11.94), "DirectX", go(31.8)));
            string vide = Path.Combine(d, "config-171", "sans-profil");
            Directory.CreateDirectory(vide);
            bool jamaisCree = !InstallUnClic.ProfilPc.NoterConfig(vide, ici) && !File.Exists(Path.Combine(vide, InstallUnClic.ProfilPc.NomFichier));
            Verif("au lancement : les lignes de la config remplacées une fois (moyenne, 1440, normal), sans doublon, le reste gardé ; rien de réécrit si rien ne change ; jamais créé (le PC principal n'en a pas)",
                change && rien && jamaisCree && txt2.Contains("\r\nconsole=series-x\r\nsubrender_workers=6\r\n") && txt2.EndsWith("prereglage=moyenne\r\nimage=1440\r\nmode_ram=normal\r\n", StringComparison.Ordinal)
                && Regex.Matches(txt2, "(?m)^prereglage=").Count == 1 && Regex.Matches(txt2, "(?m)^# prereglage, image, mode_ram").Count == 1 && txt2.Contains("# Materiel lu : "), txt2.Replace("\r\n", " | "));

            // 6. L'image de la config, posée une fois ; le choix du joueur ensuite ; le retour.
            string si = Path.Combine(d, "config-171", "image", "settings.ini");
            ConfigPc basse = ConfigPc.Classer("NVIDIA GeForce RTX 4070", go(11.72), "DirectX", go(15.8)), grosse = ConfigPc.Classer("NVIDIA GeForce RTX 5080", go(15.92), "DirectX", go(31.8));
            var rg = new ReglagesAppli();
            var ini = new IniVodka(si);
            string dit1 = ConfigPc.PoserImage(ini, basse, rg, false);
            bool neuf = dit1 != null && new IniVodka(si).Image() == ImageVodka.De("1440e") && rg.ConfigImagePosee == "basse:1440e" && rg.ImageAvantConfig == "";
            string deux = ConfigPc.PoserImage(new IniVodka(si), basse, rg, false);
            var main = new IniVodka(si);
            main.PoserImage(ImageVodka.De("1440"));
            main.Ecrire();
            string trois = ConfigPc.PoserImage(new IniVodka(si), basse, rg, false);
            Verif("PC neuf : l'image de la config (2K DLSS Équilibré) au premier lancement, une seule fois ; l'image choisie ensuite reste", neuf && deux == null && trois == null && new IniVodka(si).Image() == ImageVodka.De("1440"), dit1 ?? "rien posé");
            var rg2 = new ReglagesAppli();
            string dit2 = ConfigPc.PoserImage(new IniVodka(si), basse, rg2, false);
            bool avant = rg2.ImageAvantConfig == "2560x1440|dlss|quality" && new IniVodka(si).Image() == ImageVodka.De("1440e");
            var retour = new IniVodka(si);
            ConfigPc.RemettreLignes(retour, rg2.ImageAvantConfig);
            retour.Ecrire();
            Verif("PC qui joue déjà (2K DLSS Qualité) : la config BASSE pose son image une fois et note l'ancienne ; le retour la remet", dit2 != null && avant && new IniVodka(si).Image() == ImageVodka.De("1440"), rg2.ImageAvantConfig);
            byte[] fige = File.ReadAllBytes(si);
            var rg3 = new ReglagesAppli { ConfigAuto = false };
            bool coupe = ConfigPc.PoserImage(new IniVodka(si), basse, rg3, false) == null && ConfigPc.PoserImage(new IniVodka(si), basse, new ReglagesAppli(), true) == null
                && ConfigPc.PoserImage(new IniVodka(si), ConfigPc.Classer("NVIDIA GeForce RTX 4060", go(7.8), "DirectX", go(15.8)), new ReglagesAppli(), false) == null;
            Verif("rien n'est posé après « réglages d'origine », sur le PC du banc, ni sous la BASSE (le joueur de ce PC choisit)", coupe && File.ReadAllBytes(si).SequenceEqual(fige));
            var rg4 = new ReglagesAppli();
            string dit4 = ConfigPc.PoserImage(new IniVodka(si), grosse, rg4, false);
            Verif("un autre PC en GROSSE : le 2K natif (DLAA), une fois", dit4 != null && new IniVodka(si).Image() == ImageVodka.De("1440n") && rg4.ConfigImagePosee == "grosse:1440n", dit4 ?? "rien posé");
            File.Delete(si);
            Verif("settings.ini effacé après coup : l'image de la config de nouveau (la marque ne retient pas un fichier absent)", ConfigPc.PoserImage(new IniVodka(si), grosse, rg4, false) != null && new IniVodka(si).Image() == ImageVodka.De("1440n"));
            var rg5 = ReglagesAppli.Charger();
            rg5.ConfigAuto = false;
            rg5.ConfigImagePosee = "basse:1440e";
            rg5.ImageAvantConfig = "2560x1440|dlss|quality";
            rg5.Enregistrer();
            ReglagesAppli relu = ReglagesAppli.Charger();
            Verif("reglages.json garde config_auto, config_image_posee et image_avant_config (par défaut : true, rien, rien)",
                !relu.ConfigAuto && relu.ConfigImagePosee == "basse:1440e" && relu.ImageAvantConfig == "2560x1440|dlss|quality" && new ReglagesAppli().ConfigAuto);
            relu.ConfigAuto = true; relu.ConfigImagePosee = ""; relu.ImageAvantConfig = "";
            relu.Enregistrer();

            // 7. Le conseil d'image : la config d'abord.
            var dm = new Diagnostic { RamUtilisable = go(31.8), CarteDx = new Dxgi.Carte { Nom = "NVIDIA GeForce RTX 5070", Memoire = go(11.94) } };
            var db = new Diagnostic { RamUtilisable = go(15.8), CarteDx = new Dxgi.Carte { Nom = "NVIDIA GeForce RTX 4070", Memoire = go(11.72) } };
            string cm = ImageVodka.Conseil(dm), cb = ImageVodka.Conseil(db);
            Verif("le conseil d'image dit la config : MOYENNE, 2K DLSS Qualité ; BASSE, 2K DLSS Équilibré", cm.Contains("config MOYENNE") && cm.Contains(") : 2K DLSS Qualité.") && cb.Contains("config BASSE") && cb.Contains(") : 2K DLSS Équilibré.")
                && cb.EndsWith("C'est ton choix à chaque partie.", StringComparison.Ordinal), cm + " | " + cb);

            // 8. Les versions montrées : lues dans le paquet, jamais écrites en dur (la consigne du 14 déc.).
            Regex version = new Regex(@"\d+\.\d+\.\d+");
            var pv = new PaquetVodka { Cle = "vodka-publie", Dossier = autre, VersionVodka = "0.7.1", Commit = "81e185e282c0398c21c11f70f381620b6322dc3d", Compile = "2026-12-14 13:36" };
            var po = new PaquetVodka { Cle = "vodka-officiel", Dossier = autre, VersionVodka = "0.7.1" };
            var pt = new PaquetVodka { Cle = "vodka", Dossier = autre, VersionVodka = "0.7.1", Commit = "ae06276d66d493d881e325fa1d0571cbbf7fb466", Reference = true };
            var p0 = new PaquetVodka { Cle = "vodka-officiel", Dossier = autre, VersionVodka = "" };
            var p63 = new PaquetVodka { Cle = "vodka", Dossier = autre, VersionVodka = "0.6.3", Reference = true };
            string lh = Builds.LigneDe(pv), lo = Builds.LigneDe(po), lt = Builds.LigneDe(pt), l0 = Builds.LigneDe(p0), l63 = Builds.LigneDe(p63);
            Verif("« Version du jeu » : la version de VODKA lue dans chaque paquet (« Notre build basé sur VODKA 0.7.1 », commit et date ; « VODKA 0.7.1 officiel » ; tel quel compilé : son commit ; sans version lue : aucune)",
                lh == "Notre build basé sur VODKA 0.7.1. C'est celui choisi par défaut. Commit 81e185e2, compilé le 14 déc. 2026 à 13h36." && lo == "VODKA 0.7.1 officiel, tel que son auteur le publie."
                && lt == "VODKA 0.7.1 (skuza), compilé tel quel depuis son code (commit ae06276d)." && l0 == "VODKA officiel, tel que son auteur le publie." && l63 == "VODKA 0.6.3 officiel, tel que son auteur le publie.",
                lh + " | " + lo + " | " + lt + " | " + l0 + " | " + l63);
            Verif("aucune version écrite en dur dans les lignes des trois builds, ni dans les touches de la 0.7.1",
                Builds.Tous.All(b => !version.IsMatch(b.Ligne) && !b.Ligne.Contains("HNH-20")) && TouchesVodka.Catalogue.All(a => !a.Any(s => s != null && Regex.IsMatch(s, @"VODKA \d"))),
                string.Join(" | ", Builds.Tous.Select(b => b.Ligne)));
            var mauvaises = new List<string>();
            foreach (PaquetVodka p in reel.Paquets)
            {
                string l = Builds.LigneDe(p);
                foreach (Match m in version.Matches(l)) if (m.Value != p.VersionVodka) mauvaises.Add(p.Cle + " : « " + l + " » (lue : « " + p.VersionVodka + " »)");
                Ecrire("  « Version du jeu », " + p.Cle + " : " + l);
            }
            Verif("les paquets réels : chaque version montrée est celle lue dans le paquet", mauvaises.Count == 0, string.Join(" | ", mauvaises));

            // 9. BUILD.txt : le commit et la date, où qu'ils soient après la première ligne.
            string b1 = Path.Combine(d, "config-171", "build-3-lignes"), b2 = Path.Combine(d, "config-171", "build-1-ligne");
            Texte(Path.Combine(b1, "BUILD.txt"), "HNH build sur VODKA 0.7.1 (skuza, GPL-3.0-or-later) : fusion de vodka (ae06276, 0.7.1 tel quel)\r\nbranche hnh-vodka-071 ; commit 81e185e282c0398c21c11f70f381620b6322dc3d\r\nidentifiant x ; compile le 2026-12-14 13:36 en 6.8 min\r\n");
            Texte(Path.Combine(b2, "BUILD.txt"), "HNH build sur VODKA 0.7.1 (skuza, GPL-3.0-or-later)\r\ncommit 81e185e2 (81e185e282c0398c21c11f70f381620b6322dc3d) ; identifiant y ; compile le 2026-12-14 13:36\r\n");
            PaquetVodka q1 = Vodka.Lire("vodka-publie", b1, Vodka.NomPublie), q2 = Vodka.Lire("vodka-publie", b2, Vodka.NomPublie);
            Verif("BUILD.txt : commit en ligne 2 et date en ligne 3 (le build installé ici), ou les deux en ligne 2 (une publication)",
                q1.Commit == "81e185e282c0398c21c11f70f381620b6322dc3d" && q1.Compile == "2026-12-14 13:36" && q2.Commit == "81e185e2" && q2.Compile == "2026-12-14 13:36" && q1.Version.Contains("compilé le 14 déc. 2026 à 13h36"),
                q1.Commit + " / " + q1.Compile + " ; " + q2.Commit + " / " + q2.Compile);

            // 10. Une copie restée ailleurs : le launcher installé, s'il est plus récent (décidé seulement : rien n'est lancé).
            string inst = Path.Combine(d, "config-171", "installation"), bureau = Path.Combine(d, "config-171", "bureau", Appli.NomExe);
            Directory.CreateDirectory(inst);
            string cible = Path.Combine(inst, Appli.NomExe);
            File.Copy(Chemins.Exe, cible, true);   // (un vrai programme, celui-ci, jamais lancé : jamais d'exe factice)
            Func<string, Func<string, string>> versionDe = ver => chemin => Chemins.Memes(chemin, cible) ? ver : "";
            bool redirige = CopieLauncher.PlusRecent(bureau, "1.7.1", inst, versionDe("1.7.2")) == cible && CopieLauncher.PlusRecent(bureau, "1.7.1", inst, versionDe("1.10.0")) == cible;
            bool reste = CopieLauncher.PlusRecent(bureau, "1.7.1", inst, versionDe("1.7.1")) == null && CopieLauncher.PlusRecent(bureau, "1.7.1", inst, versionDe("1.6.2")) == null && CopieLauncher.PlusRecent(bureau, "1.7.1", inst, versionDe("")) == null
                && CopieLauncher.PlusRecent(cible, "1.7.1", inst, versionDe("9.9.9")) == null && CopieLauncher.PlusRecent(bureau, "1.7.1", "", versionDe("9.9.9")) == null
                && CopieLauncher.PlusRecent(bureau, "1.7.1", Path.Combine(d, "config-171", "sans-launcher"), versionDe("9.9.9")) == null;
            Verif("une copie du launcher (le Bureau) lance celui de l'installation s'il est plus récent (1.7.2, 1.10.0) ; sinon elle reste (même version, plus ancien, illisible, elle-même, pas d'installation)", redirige && reste);
        }

        // ---------- (1.7.2) Le préréglage de HNH build (C6), le PC du banc à deux gardes (m3), m1, le kit « VODKA » ----------

        static void Lot172(string d, string modele, EtatVodka reel)
        {
            Titre("1.7.2 : préréglage de HNH build (LARP_HNH_PREREGLAGE), PC du banc à deux gardes, texte sous la BASSE, ligne de la console du kit « VODKA »");
            const long Gio = 1L << 30;
            Func<double, long> go = x => (long)(x * Gio);
            const string c12 = "LARP_ALIAS_SHARE=1,LARP_TEX_BLOCK_MB=32,LARP_CARD_HEAP_MB=64", p16 = "LARP_ARENA_KEEP=64";

            // 1. Le niveau passe à HNH build pour les trois configs, jamais « auto » ; rien sous la BASSE, en config inconnue, ni à « VODKA ».
            string autre = Path.Combine(d, "config-172", "autre-pc");
            PaquetVodka hb = Faux(autre, "vodka-publie", @"outil\vodka", true), vo = Faux(autre, "vodka-officiel", @"outil\vodka-officiel", true);
            EtatVodka f = Etat(false, "", hb, vo);
            Vodka.Choisir(f, "");
            Func<ConfigPc, PaquetVodka, string> args = (c, p) => { f.Config = c; return LancementVodka.Partie(f, p, ImageVodka.De("1440"), "2560x1440", false).Arguments; };
            string moy = args(ConfigPc.Classer("NVIDIA GeForce RTX 5070", go(11.94), "DirectX", go(31.8)), hb);
            string bas = args(ConfigPc.Classer("NVIDIA GeForce RTX 4070", go(11.72), "DirectX", go(31.8)), hb);
            string sous = args(ConfigPc.Classer("NVIDIA GeForce RTX 4060", go(7.8), "DirectX", go(15.8)), hb);
            string inc = args(ConfigPc.Classer("NVIDIA GeForce RTX 5080", go(15.92), "DirectX", 0), hb);
            string moyV = args(ConfigPc.Classer("NVIDIA GeForce RTX 5070", go(11.94), "DirectX", go(31.8)), vo);
            Verif("HNH build reçoit le niveau de la config, en tête : MOYENNE (5070) « moyenne » puis « carte 12 Go » ; BASSE par son indice (4070, 32 Go) « basse » puis « carte 12 Go »",
                moy.EndsWith(" -Reglages \"LARP_HNH_PREREGLAGE=moyenne," + c12 + "\"", StringComparison.Ordinal) && bas.EndsWith(" -Reglages \"LARP_HNH_PREREGLAGE=basse," + c12 + "\"", StringComparison.Ordinal), moy + " | " + bas);
            Verif("sous la BASSE (4060 8 Go, 16 Go) : « PC 16 Go » seul, sans niveau ; config inconnue (RAM non lue) : rien ; « VODKA » : rien ; jamais « auto »",
                sous.EndsWith(" -Reglages \"" + p16 + "\"", StringComparison.Ordinal) && !sous.Contains("LARP_HNH_PREREGLAGE") && !inc.Contains("-Reglages") && !moyV.Contains("LARP_HNH_PREREGLAGE")
                && !new[] { moy, bas, sous, inc, moyV }.Any(a => a.IndexOf("=auto", StringComparison.OrdinalIgnoreCase) >= 0), sous + " | " + inc + " | " + moyV);
            ConfigPc moyenne = ConfigPc.Classer("NVIDIA GeForce RTX 5070", go(11.94), "DirectX", go(31.8));
            string nm = string.Join(" et ", moyenne.NomsPasses()), ng = string.Join(" et ", ConfigPc.Classer("NVIDIA GeForce RTX 5080", go(15.92), "DirectX", go(31.8)).NomsPasses()),
                ns = string.Join(" et ", ConfigPc.Classer("NVIDIA GeForce RTX 4060", go(7.8), "DirectX", go(15.8)).NomsPasses());
            Verif("les mots montrés au joueur : « MOYENNE » et « carte 12 Go » ; GROSSE : son niveau seul ; sous la BASSE : « PC 16 Go » seul ; la variable elle-même reste dans « Technique »",
                nm == "« MOYENNE » et « carte 12 Go »" && ng == "« GROSSE »" && ns == "« PC 16 Go »" && moyenne.VariablePrereglage == "LARP_HNH_PREREGLAGE=moyenne", nm + " | " + ng + " | " + ns);

            // 2. Revue 1.7.1, m1 : sous la BASSE, le texte ne dit plus que VODKA prend seul la Series S.
            string pq = ConfigPc.Classer("NVIDIA GeForce RTX 4060", go(7.8), "DirectX", go(31.8)).Pourquoi;
            Verif("sous la BASSE : le texte dit que le jeu garde la Series X de notre lancement (plus « VODKA y prend seul le profil Series S »)", !pq.Contains("Series S") && pq.Contains("Series X"), pq);

            // 3. Revue 1.7.1, m3 : le PC du banc a deux gardes ; jouer.ps1 vu une fois dans une installation, reglages.json le garde.
            string racine = Path.Combine(d, "config-172", "installation");
            string jouer = Path.Combine(racine, "references-copie", "banc-larp131", "jouer.ps1");
            Texte(jouer, "# essai : jamais lance\r\n");
            var et = new Etat { Racine = racine, Reglages = new ReglagesAppli() };
            Horizon.LireVodka(et);
            bool vu = et.Vodka.BancJouer.Length > 0 && et.Vodka.PcDuBanc && Chemins.Memes(et.Reglages.BancVu, racine) && Chemins.Memes(ReglagesAppli.Charger().BancVu, racine);
            File.Delete(jouer);
            var et2 = new Etat { Racine = racine, Reglages = ReglagesAppli.Charger() };
            Horizon.LireVodka(et2);
            et2.Vodka.Config = ConfigPc.Classer("NVIDIA GeForce RTX 4070", go(11.72), "DirectX", go(15.8));
            bool range = et2.Vodka.BancJouer.Length == 0 && et2.Vodka.BancVu && et2.Vodka.PcDuBanc && !et2.Vodka.PartieMesuree(new PaquetVodka { Cle = "vodka" }) && et2.Vodka.Prereglages(hb).Count == 0;
            string ailleurs = Path.Combine(d, "config-172", "autre-installation");
            Directory.CreateDirectory(ailleurs);
            var et3 = new Etat { Racine = ailleurs, Reglages = ReglagesAppli.Charger() };
            Horizon.LireVodka(et3);
            bool autreInst = !et3.Vodka.PcDuBanc && Chemins.Memes(et3.Reglages.BancVu, racine);
            Verif("PC du banc : jouer.ps1 vu une fois, reglages.json le garde (« banc_vu ») ; le banc rangé, ce PC reste celui du banc (ni partie mesurée, ni préréglage) ; une autre installation n'est pas concernée",
                vu && range && autreInst, "vu " + vu + ", rangé " + range + ", autre installation " + autreInst);
            Verif("le vrai PC (installation lue) reste celui du banc", reel.PcDuBanc);

            // 4. Le kit « VODKA » : la ligne de la console de notre base devient celle du kit, avec la même version, après le bloc seulement.
            const string bloc = "# HNH-REGLAGES debut (essai)\n$env:LARP_SUBMIT_AHEAD = '1'\n# HNH-REGLAGES fin\n";
            string l071 = Setup.ConsoleNotreBase + "0.7.1 (skuza) : ' + $exe)", l063 = Setup.ConsoleKitVodka + "0.7.1 (skuza) : ' + $exe)";
            string l076 = l071.Replace("0.7.1", "0.7.6"), k076 = l063.Replace("0.7.1", "0.7.6");
            bool synth = k076 == "Write-Host ('VODKA 0.7.6 (skuza) : ' + $exe)" && Setup.SansBlocHnh(bloc + l076 + "\nb\n") == k076 + "\nb\n"
                && Setup.SansBlocHnh("a\n" + bloc + l071 + "\nb\n") == "a\n" + l063 + "\nb\n"
                && Setup.SansBlocHnh("a\r\n" + bloc.Replace("\n", "\r\n") + l071 + "\r\n") == "a\r\n" + l063 + "\r\n"
                && Setup.SansBlocHnh("a\n" + l071 + "\n") == "a\n" + l071 + "\n"
                && Setup.SansBlocHnh(l071 + "\n" + bloc + "b\n") == l071 + "\nb\n";
            string lbReel = Path.Combine(modele, "outil", "hnh-vodka", "VODKA", "launch-banc.ps1");
            string tReel = File.Exists(lbReel) ? File.ReadAllText(lbReel, Encoding.ASCII) : "";
            string kitReel = Setup.SansBlocHnh(tReel);
            bool reelBon = tReel.Contains("# HNH-REGLAGES fin") && tReel.Contains(Setup.ConsoleNotreBase) && !kitReel.Contains("HNH build sur") && kitReel.Contains(Setup.ConsoleKitVodka);
            Verif("kit « VODKA » : après le bloc HNH-REGLAGES, « HNH build sur VODKA x.y.z (skuza) » devient « VODKA x.y.z (skuza) », même version (fins de ligne gardées ; avant le bloc ou sans bloc, rien ne change) ; le kit fait de notre launch-banc.ps1 installé (lu seulement) ne dit plus « HNH build »",
                synth && reelBon, "synthèse " + synth + ", vrai fichier " + reelBon + " (" + tReel.Length + " caractères)");

            // 6. Revue de K4 (90bf345) : LARP_HNH_RAM_TOTALE_MO est réservée au banc. Le launcher ne la pose jamais : de LARP_HNH_, il
            // ne passe que LARP_HNH_PREREGLAGE (et, s'il est allumé un jour, LARP_HNH_REGLAGE_CONFIG=1). Et le bloc HNH-REGLAGES des
            // launch-banc.ps1 lus sur ce PC (HNH build installé et les paquets trouvés) ne la contient jamais. La vérification du
            // bloc est d'abord essayée sur deux textes faits ici (l'un avec la variable, l'autre sans).
            Func<string, string> blocHnh = texte =>
            {
                var sb = new StringBuilder();
                bool dans = false;
                foreach (string l in (texte ?? "").Replace("\r\n", "\n").Split('\n'))
                {
                    if (!dans && l.StartsWith("# HNH-REGLAGES debut", StringComparison.Ordinal)) { dans = true; continue; }
                    if (dans && l == "# HNH-REGLAGES fin") { dans = false; continue; }
                    if (dans) sb.Append(l).Append('\n');
                }
                return sb.ToString();
            };
            Func<string, bool> avecRam = x => x.IndexOf("RAM_TOTALE_MO", StringComparison.OrdinalIgnoreCase) >= 0;
            bool temoins = avecRam(blocHnh("a\r\n# HNH-REGLAGES debut (essai)\r\n$env:LARP_HNH_RAM_TOTALE_MO = '32768'\r\n# HNH-REGLAGES fin\r\nb\r\n"))
                && !avecRam(blocHnh("$env:LARP_HNH_RAM_TOTALE_MO = '32768'\n# HNH-REGLAGES debut (essai)\n$env:LARP_SUBMIT_AHEAD = '1'\n# HNH-REGLAGES fin\n"));
            string gro = args(ConfigPc.Classer("NVIDIA GeForce RTX 5080", go(15.92), "DirectX", go(31.8)), hb);
            var passes = new[] { gro, moy, bas, sous, inc, moyV };
            var nomsHnh = passes.SelectMany(a => Regex.Matches(a, @"LARP_HNH_[A-Z0-9_]+").Cast<Match>().Select(m => m.Value)).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            bool lanceurSans = !passes.Any(avecRam) && nomsHnh.All(x => x == ConfigPc.VariableNiveau || x == "LARP_HNH_REGLAGE_CONFIG")
                && !ConfigPc.VariablesCarte12Go.Concat(ConfigPc.VariablesPc16Go).Any(avecRam);
            var fichiers = new List<string> { Path.Combine(modele, "outil", "hnh-vodka", "VODKA", "launch-banc.ps1") };
            foreach (PaquetVodka pv in reel.Paquets) if (!string.IsNullOrEmpty(pv.Lanceur) && !fichiers.Any(x => Chemins.Memes(x, pv.Lanceur))) fichiers.Add(pv.Lanceur);
            var lus = new List<string>();
            var fautifs = new List<string>();
            foreach (string lb in fichiers)
            {
                if (!File.Exists(lb)) continue;
                string bl = blocHnh(File.ReadAllText(lb, Encoding.UTF8));
                lus.Add(Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(lb))) + " (bloc : " + bl.Split('\n').Count(x => x.Trim().Length > 0) + " ligne(s))");
                if (avecRam(bl)) fautifs.Add(lb);
            }
            Verif("revue de K4 : LARP_HNH_RAM_TOTALE_MO (réservée au banc) n'est jamais posée par le launcher (de LARP_HNH_, seulement le niveau) ni dans le bloc HNH-REGLAGES des launch-banc.ps1 de ce PC",
                temoins && lanceurSans && lus.Count > 0 && fautifs.Count == 0,
                "témoins " + temoins + " ; passées par le launcher : " + (nomsHnh.Count > 0 ? string.Join(", ", nomsHnh) : "aucune") + " ; lus : " + string.Join(", ", lus)
                + (fautifs.Count > 0 ? " ; AVEC la variable : " + string.Join(", ", fautifs) : ""));

            // 5. Revue 1.7.1, r5 : sans diagnostic, le matériel se lit sur un autre fil que celui qui demande la config (au
            // lancement, celui de l'écran). Le matériel d'essai : une 5070 et 31,8 Gio de RAM (MOYENNE).
            int filEssai = Thread.CurrentThread.ManagedThreadId, filLu = -1;
            Action<Diagnostic> avantM = Diagnostiquer.MaterielEssai;
            Diagnostiquer.MaterielEssai = dg => { filLu = Thread.CurrentThread.ManagedThreadId; dg.CarteDx = new Dxgi.Carte { Nom = "NVIDIA GeForce RTX 5070", Memoire = go(11.94), Ordre = "essai" }; dg.RamUtilisable = go(31.8); };
            ConfigPc lue = null;
            try { lue = ConfigPc.LireHorsEcran(null).Result; }
            finally { Diagnostiquer.MaterielEssai = avantM; }
            ConfigPc avecDiag = ConfigPc.LireHorsEcran(new Diagnostic { RamUtilisable = go(15.8), CarteDx = new Dxgi.Carte { Nom = "NVIDIA GeForce RTX 4070", Memoire = go(11.72), Ordre = "essai" } }).Result;
            Verif("sans diagnostic, la config se lit sur un autre fil que celui qui la demande (la fenêtre ne gèle pas) : MOYENNE ; avec un diagnostic, il sert tel quel : BASSE",
                filLu > 0 && filLu != filEssai && lue != null && lue.Niveau == ConfigPc.Moyenne && avecDiag.Niveau == ConfigPc.Basse, "fil " + filLu + " / " + filEssai + " ; " + (lue != null ? lue.Niveau : "rien") + " ; " + avecDiag.Niveau);

            // (1.7.2, incident du 14 déc. 2026) Le garde-fou des essais (GardeEssais) : ce qu'il refuse, ce qu'il laisse passer,
            // puis deux vrais refus (LancementVodka.Lancer, Programmes.Executer), sans rien lancer ni créer. Ces deux refus-là,
            // provoqués par cet essai, ne sont pas notés pour essais.ps1 (HNH_ESSAIS_REFUS retiré le temps de l'essai).
            string psG = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
            string cmdG = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
            const string banc = @"C:\GTA6-PC\references-copie\banc-larp131";
            var refuses = new[]
            {
                new[] { @"C:\GTA6-PC\outil\victory.exe", "hardware" }, new[] { @"D:\x\VODKA\vodka.exe", "" }, new[] { @"D:\x\vodka-launcher.exe", "" },
                new[] { @"D:\x\VODKA-Setup.exe", "" }, new[] { @"D:\x\larp.exe", "" }, new[] { @"D:\x\LarpCity-1.3.1.exe", "" },
                new[] { @"D:\x\game_scarlett_master.exe", "" }, new[] { @"D:\x\larp-amd-main\outil.exe", "" },
                new[] { "", "\"" + psG + "\" -NoProfile -File \"D:\\x\\VODKA\\launch-banc.ps1\" -Reglages \"a=b\"" },
                new[] { "", "\"" + psG + "\" -NoProfile -File \"D:\\x\\banc\\jouer.ps1\" -Paquet vodka -Image 1440" },
                // (1.7.2, revue de 5262bd9) Apostrophes, noms sans .exe, tous les noms de victory, VODKA, larp et du jeu, toute la liste des règles (les mêmes
                // cas que Essai-Garde d'essais.ps1).
                new[] { @"C:\GTA6-PC\outil\victory", "hardware" }, new[] { "\"C:\\GTA6-PC\\outil\\victory\"", "hardware" },
                new[] { "", "\"C:\\GTA6-PC\\outil\\victory\" hardware" }, new[] { "", "victory hardware" },
                new[] { psG, "-NoProfile -Command & 'C:\\GTA6-PC\\outil\\victory.exe' hardware" },
                new[] { psG, "-NoProfile -Command Start-Process 'D:\\x\\VODKA\\vodka' -ArgumentList run" },
                new[] { cmdG, "/d /c victory hardware" }, new[] { cmdG, "/d /s /c \"start /b LarpCity-1.3.1\"" }, new[] { psG, "-NoProfile vodka" },
                new[] { psG, "-NoProfile -Command Start-Process -FilePath larp-launcher" }, new[] { cmdG, "/c \"call game_scarlett_master\"" },
                new[] { @"D:\x\larp-launcher.exe", "" }, new[] { @"D:\x\VODKA.exe", "" }, new[] { @"D:\x\VIctory.exe", "" }, new[] { @"D:\x\larp-amd-4.5.1.exe", "" },
                new[] { @"D:\x\Larp City 1.3.1.exe", "" }, new[] { @"D:\x\VODKA\Uninstall.exe", "" }, new[] { @"D:\x\LarpCity-1.3.1-amd\Larp\bin\outil.exe", "" },
                new[] { cmdG, @"/c 'D:\x\larp\bin\larp.exe' nvprofile" },
                new[] { cmdG, "/c \"" + banc + "\\lancer-tout.cmd\"" }, new[] { cmdG, "/c \"" + banc + "\\LANCER-LE-BANC.cmd\"" },
                new[] { cmdG, "/c " + banc + "\\LANCER-SERIE-C1.cmd" }, new[] { cmdG, "/c \"" + banc + "\\lancer-tout.cmd\" -Simuler" },
                new[] { cmdG, "/c \"C:\\GTA6-PC\\references-copie\\series-x.cmd\"" }, new[] { cmdG, @"/c D:\x\Larp\series-s.cmd" },
                new[] { cmdG, "/c \"D:\\x\\2b-Optional-Defender-Exclusion-RunAsAdmin.bat\"" }, new[] { cmdG, "/c \"" + banc + "\\GTA 6.cmd\"" },
                new[] { psG, "-NoProfile -File \"D:\\x\\Larp\\bin\\launch.ps1\"" }, new[] { psG, @"-File 'D:\x\Larp\bin\configure.ps1'" }, new[] { cmdG, @"/c D:\x\Larp\configure.cmd" },
                new[] { cmdG, @"/c D:\x\Larp\update-from-old-folder.cmd" }, new[] { psG, @"-File D:\x\VODKA\scripts\get-runtimes.ps1" }, new[] { cmdG, @"/c C:\GTA6-PC\tools\Get-Trace.cmd" },
                new[] { psG, "-NoProfile -File \"" + banc + "\\lancer-suivant.ps1\"" }, new[] { cmdG, "/c \"" + banc + "\\jouer.cmd\" vodka /simuler" },
                new[] { cmdG, "/c \"" + banc + "\\jouer.cmd\" -Simuler & \"" + banc + "\\jouer.cmd\" vodka" },
                new[] { @"C:\GTA6-PC\HNH Launcher.exe", "--essai \"x\"" },
            };
            var permis = new[]
            {
                new[] { "", "\"" + psG + "\" -NoProfile -ExecutionPolicy Bypass -File \"D:\\x\\banc\\jouer.ps1\" -Paquet vodka -Image 1440 -Simuler" },
                new[] { "", "\"" + psG + "\" -NoProfile -ExecutionPolicy Bypass -File \"D:\\x\\fin-longue\\launch-banc-42.ps1\"" },
                new[] { @"D:\x\sortie\essai\essai-materiel.exe", "hardware" }, new[] { @"D:\x\outil-absent\outil-absent.exe", "hardware" },
                new[] { "", "\"" + psG + "\" -NoProfile -ExecutionPolicy Bypass -File '" + banc + "\\jouer.ps1' -Paquet vodka -Image 1440 -Simuler" },
                new[] { "", "\"" + psG + "\" -NoProfile -ExecutionPolicy Bypass -File \"D:\\x\\banc\\jouer.ps1\" -Paquet hnh-vodka -Image 1440 -Partie depart -Simuler" },
                new[] { psG, "-NoProfile -File \"" + banc + "\\lancer-suivant.ps1\" -Simuler" },
                new[] { cmdG, "/c \"" + banc + "\\lancer-tout.cmd\" /simuler" }, new[] { cmdG, "/c \"" + banc + "\\LANCER-LE-BANC.cmd\" /simuler" },
                new[] { cmdG, "/c " + banc + "\\LANCER-SERIE-C1.cmd /simuler" },
                new[] { @"D:\x\sortie\HNH Launcher.exe", "--apercus \"x\" --vodka --installation \"D:\\x\\VODKA\" --donnees \"y\" --exe-materiel \"D:\\x\\sortie\\essai\\essai-materiel.exe\"" },
                new[] { "git", "--work-tree \"D:\\x\\vodka\" status" }, new[] { psG, "-NoProfile -Command \"Write-Output 'le build vodka'\"" },
                new[] { @"D:\x\sortie\HNH Launcher.exe", "--installation=D:\\x\\larp --donnees \"y\"" },
            };
            List<string> fauxG = refuses.Where(x => GardeEssais.Raison(x[0], x[1]) == null).Select(x => "laisse passer : " + x[0] + " " + x[1])
                .Concat(permis.Where(x => GardeEssais.Raison(x[0], x[1]) != null).Select(x => "refuse à tort : " + x[0] + " " + x[1] + " (" + GardeEssais.Raison(x[0], x[1]) + ")")).ToList();
            Verif("garde-fou des essais : les " + refuses.Length + " lancements interdits sont reconnus (victory, VODKA, larp et le jeu sous tous leurs noms, avec ou sans .exe, entre guillemets ou apostrophes ; leurs dossiers ; launch-banc.ps1, launch.ps1, configure, get-runtimes, Get-*.cmd, series-*.cmd, GTA 6.cmd, le .bat de Defender ; le banc sans -Simuler ou /simuler ; le launcher installé) ; les " + permis.Length + " des essais passent",
                fauxG.Count == 0, string.Join(" | ", fauxG));
            string avantRefus = Environment.GetEnvironmentVariable(GardeEssais.VariableRefus), avantActif = Environment.GetEnvironmentVariable(GardeEssais.Variable);
            string dGarde = Path.Combine(d, "garde");
            LancementVodka.Resultat rg;
            Programmes.Resultat pg;
            try
            {
                Environment.SetEnvironmentVariable(GardeEssais.VariableRefus, null);
                Environment.SetEnvironmentVariable(GardeEssais.Variable, "1");
                rg = LancementVodka.Lancer(new LancementVodka.Commande { Programme = psG, Arguments = "-NoProfile -File \"" + Path.Combine(dGarde, "VODKA", "launch-banc.ps1") + "\"", Dossier = d },
                    Path.Combine(dGarde, "VODKA", "vodka.exe"), Path.Combine(dGarde, "sortie.txt"), null, null, CancellationToken.None);
                pg = Programmes.Executer(Path.Combine(dGarde, "outil", "victory.exe"), "hardware", 5000);
            }
            finally
            {
                Environment.SetEnvironmentVariable(GardeEssais.VariableRefus, avantRefus);
                Environment.SetEnvironmentVariable(GardeEssais.Variable, avantActif);
            }
            const string motRefus = "refusé par le garde-fou des essais";
            Verif("garde-fou : pendant les essais, launch-banc.ps1 (LancementVodka.Lancer) et victory.exe (Programmes.Executer) sont refusés avant tout lancement, rien n'est créé",
                !rg.Lance && rg.Erreur != null && rg.Erreur.StartsWith(motRefus, StringComparison.Ordinal) && !pg.Lance && pg.Probleme != null && pg.Probleme.StartsWith(motRefus, StringComparison.Ordinal) && !Directory.Exists(dGarde),
                (rg.Erreur ?? "(launch-banc.ps1 lancé !)") + " / " + (pg.Probleme ?? "(victory.exe lancé !)"));
        }

        static IEnumerable<List<string>> Prereglages(EtatVodka e, ConfigPc c)
        {
            ConfigPc avant = e.Config;
            bool coupes = e.PrereglagesCoupes;
            try
            {
                e.Config = c;
                e.PrereglagesCoupes = false;
                return e.Paquets.Select(p => e.Prereglages(p)).ToList();
            }
            finally { e.Config = avant; e.PrereglagesCoupes = coupes; }
        }

        // ---------- Fichiers propres à chaque PC, réglage de la base ----------

        static void ParPcEtReglages()
        {
            Titre("Fichiers propres à chaque PC, choix de la base");
            Verif("propres à chaque PC : touches, game-dir.txt, réglages, partie, cache et journaux des paquets VODKA",
                ParPc.Est("outil/hnh-vodka/VODKA/bindings.ini") && ParPc.Est(@"outil\hnh-vodka\game-dir.txt") && ParPc.Est("outil/hnh-vodka/data/7952987A/settings.ini")
                && ParPc.Est("outil/hnh-vodka/data/7952987A/saves/x.sav") && ParPc.Est("outil/vodka/cache/pipelines/blobs/warm-manifest-v1.bin") && ParPc.Est("outil/hnh-vodka/logs/play.log")
                && ParPc.EstUnDossierParPc("outil/hnh-vodka/data") && ParPc.EstUnDossierParPc(@"outil\vodka\cache"));
            Verif("le programme VODKA, son lanceur et BUILD.txt ne le sont pas (une mise à jour les remplace)",
                !ParPc.Est("outil/hnh-vodka/VODKA/vodka.exe") && !ParPc.Est("outil/hnh-vodka/VODKA/launch-banc.ps1") && !ParPc.Est("outil/hnh-vodka/BUILD.txt") && !ParPc.Est("outil/hnh-vodka/VODKA/D3D12/D3D12Core.dll"));
            ReglagesAppli r = ReglagesAppli.Charger();
            r.BaseJeu = Vodka.Secours;
            r.Enregistrer();
            string relu = ReglagesAppli.Charger().BaseJeu;
            r.BaseJeu = "";
            r.Enregistrer();
            Verif("le choix de la base est gardé dans les réglages du launcher de ce PC (base_jeu)", relu == Vodka.Secours && ReglagesAppli.Charger().BaseJeu == "", ReglagesAppli.Fichier);
        }
    }
}
