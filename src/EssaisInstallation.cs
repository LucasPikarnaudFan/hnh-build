// HNH Launcher : les essais de l'installation en un clic et du pack HNH-Setup, sans réseau ni fenêtre.
//   "HNH Launcher.exe" --essai-installation <dossier> [--jeu-reel C:\GTA6-PC\jeu] [--vodka-reel C:\GTA6-PC\outil\hnh-vodka]
// Un jeu d'essai (un MicrosoftGame.Config, des fichiers de données ; aucun programme, ni vrai ni faux)
// est installé depuis un dossier, une archive .zip et une archive .7z (faites par tar.exe de Windows),
// avec coupures et reprises ; le pack HNH-Setup est fait depuis notre vrai build VODKA (lu seulement,
// clé de signature éphémère), puis installé. Le jeu de ce PC et notre build ne sont que lus (noms,
// tailles, dates ; MicrosoftGame.Config). vodka.exe n'est jamais lancé, ni aucun programme du jeu.
// Tout ce que l'essai écrit reste dans <dossier>. Résultat : <dossier>\essai-installation-resultat.txt ;
// code de sortie : le nombre de contrôles en échec.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Hnh
{
    static class EssaisInstallation
    {
        static readonly StringBuilder sortie = new StringBuilder();
        static int echecs, reussis;
        static string fichierResultat;
        const long Mo = 1024 * 1024;
        const string Version = "HNH-2026.12.12.1";

        static void Ecrire(string ligne)
        {
            sortie.AppendLine(ligne);
            Journal.Info("ESSAI-INSTALLATION " + ligne);
            try { File.WriteAllText(fichierResultat, sortie.ToString(), new UTF8Encoding(true)); } catch { }
        }

        static void Titre(string t) { Ecrire(""); Ecrire("== " + t + " =="); }

        // (1.7.0) Ce qu'un paquet a en plus de ce qui part (Setup.Preparer : les fichiers du dossier VODKA hors de la liste,
        // et ce qui est à côté de lui, sauf BUILD.txt) : chacun doit être dit dans le bilan (« laissé sur ce PC »). Un paquet
        // propre (celui préparé pour la release) n'en a aucun : rien à dire, et le contrôle le dit.
        static string ResteDit(string vodka, List<string> laisses, out bool ok)
        {
            string dv = Path.Combine(vodka, "VODKA");
            string[] racineOk = { "vodka.exe", "launch-banc.ps1", "readme.md", "changelog.md", "license" };
            string[] dossiersOk = { "shader-replace", "licenses", "d3d12", "dlss", "fsr", "xess", "streamline" };
            var enPlus = new List<string>();
            foreach (string f in Directory.GetFiles(dv, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(dv.Length + 1).Replace('\\', '/');
                string[] m = rel.ToLowerInvariant().Split('/');
                if (!(m.Length == 1 ? Array.IndexOf(racineOk, m[0]) >= 0 : Array.IndexOf(dossiersOk, m[0]) >= 0)) enPlus.Add("VODKA/" + rel);
            }
            foreach (string f in Directory.GetFiles(vodka))
                if (!string.Equals(Path.GetFileName(f), "BUILD.txt", StringComparison.OrdinalIgnoreCase)) enPlus.Add(Path.GetFileName(f));
            foreach (string d in Directory.GetDirectories(vodka))
                if (!string.Equals(Path.GetFileName(d), "VODKA", StringComparison.OrdinalIgnoreCase)) enPlus.Add(Path.GetFileName(d) + "\\");
            string tout = string.Join(" | ", laisses);
            var nonDits = enPlus.Where(x => tout.IndexOf(x, StringComparison.OrdinalIgnoreCase) < 0).ToList();
            ok = nonDits.Count == 0;
            if (enPlus.Count == 0) return "rien en plus dans ce paquet (" + vodka + ") : rien à dire ; " + laisses.Count + " élément(s) dit(s) quand même";
            return enPlus.Count + " élément(s) en plus : " + (ok ? "tous dits" : "non dits : " + string.Join(", ", nonDits.Take(4))) + " ; " + string.Join(", ", enPlus.Take(6));
        }

        // (1.7.0, mission du 14 déc., paragraphe 7) Une publication prête pour GitHub : ce qui part de notre dépôt (« depot ») n'est
        // que le launcher, notre vodka.exe, nos scripts et textes (launch-banc.ps1, BUILD.txt, SOURCES.txt, hnh-pc.ini), le texte de
        // la GPL et les notices de licence ; les fichiers officiels de VODKA viennent de sa release (« vodka_url »), les runtimes de
        // tiers de leur source officielle ; aucun runtime Visual C++. Et un launcher 1.6.x lit encore le manifeste : sans
        // « source » inconnue, origines et signataires d'avant, « launcher_minimum » 1.7.0 quand un fichier vient de VODKA.
        static void Paragraphe7(ManifestePublication m, string texte, bool notreExe, string exeAttendu)
        {
            var depot = m.Fichiers.Where(f => f.Source == SourcesOfficielles.Depot).ToList();
            var horsListe = depot.Where(f =>
            {
                string c = f.Chemin, n = Path.GetFileName(c).ToLowerInvariant();
                if (f.EstLauncher) return false;
                if (VodkaOfficiel.LicenceAdmise(f.Sha256)) return false;
                if (VodkaOfficiel.Contient(f.Sha256)) return true;
                if (n == "vodka.exe") return !notreExe;
                return !(n == "launch-banc.ps1" || n == "build.txt" || n == "sources.txt" || n == "hnh-pc.ini" || n == "lisez-moi.txt");
            }).Select(f => f.Chemin).ToList();
            FichierPublie exe = m.Fichiers.FirstOrDefault(f => f.Chemin.EndsWith("VODKA/vodka.exe", StringComparison.OrdinalIgnoreCase));
            bool exeBon = exe != null && exe.Sha256 == Sha(exeAttendu) && (notreExe ? exe.Source == SourcesOfficielles.Depot : exe.DeLaReleaseVodka);
            Verif("paragraphe 7 : de notre dépôt seulement le launcher, " + (notreExe ? "notre vodka.exe, " : "") + "nos scripts et textes, la GPL et les notices de licence (" + depot.Count + " fichiers)",
                horsListe.Count == 0 && exeBon, horsListe.Count > 0 ? "en trop : " + string.Join(", ", horsListe.Take(5)) : string.Join(", ", depot.Select(f => Path.GetFileName(f.Chemin)).Distinct().Take(12)));
            var deVodka = m.Fichiers.Where(f => VodkaOfficiel.Contient(f.Sha256) && !VodkaOfficiel.LicenceAdmise(f.Sha256)).ToList();
            Verif("paragraphe 7 : chaque fichier officiel de VODKA (" + deVodka.Count + ") vient de sa release (" + VodkaOfficiel.Url + "), à l'entrée de même contenu",
                deVodka.All(f => f.DeLaReleaseVodka && f.EstOfficiel && f.Url == VodkaOfficiel.Url && f.Sha256Archive == VodkaOfficiel.Sha256Release && f.TailleArchive == VodkaOfficiel.TailleRelease
                    && f.Signataire == null && VodkaOfficiel.Canonique(f.Sha256).Chemin == f.Dans));
            Verif("paragraphe 7 : aucun runtime Visual C++ ni sa notice ; les runtimes de tiers (.dll) viennent de leur source officielle, avec leur signataire",
                !m.Fichiers.Any(f => Classement.EstRuntimeVc(Path.GetFileName(f.Chemin)) || f.Chemin.EndsWith(Publication.NoticeVc, StringComparison.OrdinalIgnoreCase))
                && m.Fichiers.Where(f => f.Chemin.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).All(f => f.EstOfficiel && !f.DeLaReleaseVodka && f.Signataire != null));
            // Ce qu'un launcher 1.6.x lit : le même texte, sans les champs « vodka_… » qu'il laisse de côté.
            JsonObjet j = (JsonObjet)Json.Lire(texte);
            var entrees = ((List<object>)Json.Champ(j, "fichiers")).Cast<JsonObjet>().ToList();
            string[] anciennes = { "https://api.nuget.org/v3-flatcontainer/microsoft.direct3d.d3d12/", "https://github.com/NVIDIA/DLSS/", "https://github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK/" };
            var refus162 = new List<string>();
            foreach (JsonObjet e in entrees)
            {
                string chemin = Json.Champ(e, "chemin") as string, source = Json.Champ(e, "source") as string, url = Json.Champ(e, "url") as string, sig = Json.Champ(e, "signataire") as string;
                bool vodkaE = Json.Champ(e, "vodka_url") != null;
                if (source != null && source != "officiel" && source != "partage") refus162.Add(chemin + " : source « " + source + " »");
                if (vodkaE && (source != null || url != null || sig != null || Json.Champ(e, "dans") != null)) refus162.Add(chemin + " : vodka_url avec des champs d'avant");
                if (source == "officiel" && (url == null || !anciennes.Any(x => url.StartsWith(x, StringComparison.Ordinal)))) refus162.Add(chemin + " : origine " + url);
                if (sig != null && Array.IndexOf(SourcesOfficielles.Signataires, sig) < 0) refus162.Add(chemin + " : signataire " + sig);
            }
            object format = Json.Champ(j, "format");
            bool aVodka = entrees.Any(e => Json.Champ(e, "vodka_url") != null);
            string min = Json.Champ(j, "launcher_minimum") as string ?? "";
            Verif("lisible par un launcher 1.6.x : sources « officiel »/« partage » seulement, origines et signataires d'avant, format 1" + (aVodka ? ", « launcher_minimum » " + Publication.LauncherMinimumVodka + " (il prend d'abord le nouveau launcher)" : ""),
                refus162.Count == 0 && (format == null || (format is long && (long)format <= 1)) && (!aVodka || Appli.Comparer(min, Publication.LauncherMinimumVodka) >= 0),
                refus162.Count > 0 ? string.Join(" | ", refus162.Take(4)) : entrees.Count + " entrées, dont " + entrees.Count(e => Json.Champ(e, "vodka_url") != null) + " de la release de VODKA ; launcher_minimum « " + min + " »");
            // Relu par ce launcher : les mêmes provenances (aller-retour).
            ManifestePublication relu = ManifestePublication.Lire(texte);
            Verif("relu par la 1.7.0 : mêmes fichiers, mêmes provenances", relu.Fichiers.Count == m.Fichiers.Count
                && relu.Fichiers.All(f => { FichierPublie g = m.Chercher(f.Chemin); return g != null && g.Sha256 == f.Sha256 && g.Source == f.Source && g.Url == f.Url && g.Dans == f.Dans && g.DeLaReleaseVodka == f.DeLaReleaseVodka; }));
        }

        static bool Verif(string nom, bool bon, string detail = "")
        {
            if (bon) reussis++; else echecs++;
            Ecrire((bon ? "OK    " : "ECHEC ") + nom + (string.IsNullOrEmpty(detail) ? "" : " : " + detail));
            return bon;
        }

        static void Remplir(string fichier, long taille, int graine)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            var alea = new Random(graine);
            byte[] t = new byte[1 << 20];
            using (var f = new FileStream(fichier, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            {
                long reste = taille;
                while (reste > 0)
                {
                    alea.NextBytes(t);
                    int n = (int)Math.Min(t.Length, reste);
                    f.Write(t, 0, n);
                    reste -= n;
                }
            }
        }

        static void EcrireTexte(string fichier, string contenu)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            File.WriteAllText(fichier, contenu, new UTF8Encoding(false));
        }

        static void CopierArbre(string de, string vers)
        {
            foreach (string f in Directory.GetFiles(de, "*", SearchOption.AllDirectories))
            {
                string c = Path.Combine(vers, f.Substring(de.Length).TrimStart('\\'));
                Directory.CreateDirectory(Path.GetDirectoryName(c));
                File.Copy(f, c, true);
                File.SetLastWriteTimeUtc(c, File.GetLastWriteTimeUtc(f));
            }
        }

        static string Sha(string f) { return Hachage.Fichier(f, null, CancellationToken.None); }

        // Un logo d'essai : un dégradé dessiné ici (rien du jeu).
        static void LogoDEssai(string f)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            using (var b = new System.Drawing.Bitmap(480, 480, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var g = System.Drawing.Graphics.FromImage(b))
                using (var p = new System.Drawing.Drawing2D.LinearGradientBrush(new System.Drawing.Rectangle(0, 0, 480, 480), System.Drawing.Color.FromArgb(255, 20, 30, 90), System.Drawing.Color.FromArgb(255, 240, 120, 40), 45f))
                    g.FillRectangle(p, 0, 0, 480, 480);
                b.Save(f, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        // Un ICO : en-tête (0, 1, 7), 7 images en PNG de 256 à 16 pixels, chacune à sa place.
        static string Ico(string f)
        {
            if (!File.Exists(f)) return "absent : " + f;
            byte[] o = File.ReadAllBytes(f);
            if (o.Length < 6 || BitConverter.ToUInt16(o, 0) != 0 || BitConverter.ToUInt16(o, 2) != 1) return "en-tête faux";
            int n = BitConverter.ToUInt16(o, 4);
            int[] attendues = { 256, 128, 64, 48, 32, 24, 16 };
            if (n != attendues.Length || o.Length < 6 + 16 * n) return n + " images";
            for (int i = 0; i < n; i++)
            {
                int e = 6 + 16 * i;
                int cote = o[e] == 0 ? 256 : o[e];
                int taille = BitConverter.ToInt32(o, e + 8), pos = BitConverter.ToInt32(o, e + 12);
                if (cote != attendues[i] || taille < 33 || pos < 0 || pos + taille > o.Length) return "image " + i + " mal placée";
                if (o[pos] != 0x89 || o[pos + 1] != (byte)'P' || o[pos + 2] != (byte)'N' || o[pos + 3] != (byte)'G') return "image " + i + " pas en PNG";
                int l = (o[pos + 16] << 24) | (o[pos + 17] << 16) | (o[pos + 18] << 8) | o[pos + 19];
                if (l != cote) return "image " + i + " : " + l + " pixels au lieu de " + cote;
            }
            return "ok";
        }

        // Ce qu'il y a dans un dossier : chemin, taille, date ; et, si demandé, l'empreinte.
        static string Liste(string dossier, bool empreintes, Func<string, bool> garder = null)
        {
            if (!Directory.Exists(dossier)) return "(absent)";
            string r = Chemins.Propre(dossier);
            var sb = new StringBuilder();
            foreach (string f in Directory.GetFiles(r, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                string rel = f.Substring(r.Length + 1);
                if (garder != null && !garder(rel)) continue;
                var i = new FileInfo(f);
                sb.Append(rel).Append('|').Append(i.Length).Append('|').Append(i.LastWriteTimeUtc.Ticks);
                if (empreintes) sb.Append('|').Append(Sha(f));
                sb.Append('\n');
            }
            return sb.ToString();
        }

        static string Lnk(string dossier)
        {
            string f = Path.Combine(dossier, InstallUnClic.NomRaccourci);
            return File.Exists(f) ? new FileInfo(f).Length + "|" + File.GetLastWriteTimeUtc(f).Ticks : "absent";
        }

        // Le jeu installé est-il celui de la source, fichier par fichier ?
        static List<string> Ecarts(string jeuInstalle, string source)
        {
            var l = new List<string>();
            string r = Chemins.Propre(source);
            foreach (string f in Directory.GetFiles(r, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(r.Length + 1);
                string c = Path.Combine(jeuInstalle, rel);
                if (!File.Exists(c)) { l.Add("absent : " + rel); continue; }
                if (new FileInfo(c).Length != new FileInfo(f).Length || Sha(c) != Sha(f)) l.Add("différent : " + rel);
            }
            int ici = Directory.Exists(jeuInstalle) ? Directory.GetFiles(jeuInstalle, "*", SearchOption.AllDirectories).Length : 0;
            int la = Directory.GetFiles(r, "*", SearchOption.AllDirectories).Length;
            if (ici != la) l.Add(ici + " fichiers installés pour " + la + " dans la source");
            return l;
        }

        static string Dire(List<string> ecarts) { return ecarts.Count == 0 ? "conforme" : string.Join(" ; ", ecarts.Take(4)); }

        static string Config(string version, string exe)
        {
            return "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<Game configVersion=\"1\">\r\n  <Identity Name=\"Essai.HNH\" Publisher=\"CN=Essai\" Version=\"" + version + "\" />\r\n"
                + "  <ExecutableList>\r\n    <Executable Name=\"" + exe + "\" Id=\"Game\" />\r\n  </ExecutableList>\r\n</Game>\r\n";
        }

        static string Refus(Action a)
        {
            try { a(); return null; }
            catch (InstallRefusee e) { return e.Message + (e.Conseil.Length > 0 ? " | " + e.Conseil : ""); }
        }

        static int Tar(string arguments, string dossier)
        {
            var psi = new ProcessStartInfo(Hnh.Tar.Exe, arguments) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dossier, RedirectStandardError = true, RedirectStandardOutput = true };
            using (Process p = Process.Start(psi))
            {
                p.StandardOutput.ReadToEnd();
                string e = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0) Ecrire("tar " + arguments + " : code " + p.ExitCode + " " + e.Trim());
                return p.ExitCode;
            }
        }

        // Une deuxième carte, d'un autre fabricant, à côté de la carte choisie.
        static Diagnostic Mixte(Diagnostic d, string fabricant)
        {
            d.Cartes.Add(new CarteGraphique { Nom = "deuxième carte (" + fabricant + ")", Fabricant = fabricant, Materielle = true, MemoireDediee = 6L << 30 });
            return d;
        }

        static ResultatInstallation Installer(OptionsInstallation o, CancellationToken arret)
        {
            var etapes = new List<int>();
            ResultatInstallation r = InstallUnClic.Installer(o, (n, phrase) => etapes.Add(n), new Suivi(), arret);
            Ecrire("      " + (r.Reussi ? "fini" : r.Annule ? "arrêté" : "échec") + " à l'étape " + r.Etape + " en " + r.Secondes.ToString("0.0", Hnh.Texte.Inv) + " s : " + r.Message + (r.Conseil.Length > 0 ? " | " + r.Conseil : ""));
            return r;
        }

        // Une jonction d'essai : mklink /J de cmd.exe, sans fenêtre, sans droits d'administrateur. Rend null si elle
        // est faite, sinon ce qui n'a pas marché.
        static string Jonction(string lien, string cible)
        {
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /c mklink /J \"" + lien + "\" \"" + cible + "\"")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (Process p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit();
                bool faite = false;
                try { faite = (File.GetAttributes(lien) & FileAttributes.ReparsePoint) != 0; } catch (IOException) { } catch (UnauthorizedAccessException) { }
                return p.ExitCode == 0 && faite ? null : "mklink /J : code " + p.ExitCode + " : " + o.Trim();
            }
        }

        public static int Lancer(string d, Arguments a)
        {
            fichierResultat = Path.Combine(d, "essai-installation-resultat.txt");
            var chrono = Stopwatch.StartNew();
            Programmes.JeuEnCoursEssai = () => false;
            string jeuReel = a.Valeur("jeu-reel"), vodkaReel = a.Valeur("vodka-reel");
            // (1.7.0) Ce launcher d'essai (essais.ps1 le compile en 1.1.0) installe lui-même ses packs d'essai, dont les fichiers
            // officiels de VODKA viennent de sa release : leur « launcher_minimum » est sa propre version. La vraie valeur (1.7.0)
            // a son essai, avec le pack du paragraphe 7.
            if (Appli.Comparer(Appli.VersionTexte, Publication.LauncherReleaseVodka) < 0) Publication.LauncherReleaseVodkaEssai = Appli.VersionTexte;
            Ecrire("Essais de l'installation en un clic et du pack HNH-Setup, " + Appli.Nom + " " + Appli.VersionTexte + ", dans " + d + " ; données = " + Chemins.DonneesAppli + " ; tar = " + Hnh.Tar.Exe);

            // Ce qui est hors du dossier d'essai et ne doit pas changer.
            string bureauReel = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), menuReel = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            Func<string> horsEssai = () => "jeu:" + (jeuReel.Length > 0 ? Liste(jeuReel, false) : "-") + "\nvodka:" + (vodkaReel.Length > 0 ? Liste(vodkaReel, false, rel => !rel.StartsWith("cache\\", StringComparison.OrdinalIgnoreCase)) : "-")
                + "\nbureau:" + Lnk(bureauReel) + "\nmenu:" + Lnk(menuReel);
            string avant = horsEssai();
            bool cleWindowsAvant = false;
            try { cleWindowsAvant = CngKey.Exists(Signatures.NomCleWindows); } catch { }

            string source = Path.Combine(d, "source"), jeuEssai = Path.Combine(source, "JeuEssai");
            string archives = Path.Combine(d, "archives"), installs = Path.Combine(d, "installations");
            string paquet = null;
            ECDsaCng cle = null;
            // (Toutes les installations d'essai voient le matériel d'un autre PC avec une carte NVIDIA, jamais
            // celui de ce PC ; le refus sans NVIDIA a son propre essai.)
            Func<string, string, Diagnostic> materiel = (fabricant, nom) =>
            {
                var dg = new Diagnostic { Coeurs = 6, CoeursRapides = 0, RamInstallee = 16L << 30 };
                dg.Choisie = new CarteGraphique { Nom = nom, Fabricant = fabricant, Materielle = true, MemoireDediee = 8L << 30 };
                dg.Cartes.Add(dg.Choisie);
                return dg;
            };
            InstallUnClic.MaterielEssai = () => materiel("nvidia", "NVIDIA GeForce RTX 3060 Ti (essai)");
            try
            {
                // ---------- Les chemins refusés avant tout accès ----------
                Titre("Chemins refusés (Internet, dossier partagé, disque absent)");
                string lettreLibre = "QRSTUVWXYZ".Select(c => c + ":\\").FirstOrDefault(r => !Directory.Exists(r)) ?? "Q:\\";
                var refus = new[]
                {
                    Tuple.Create("https://exemple.invalid/jeu.zip", "ne se télécharge jamais depuis Internet"),
                    Tuple.Create("ftp://exemple.invalid/jeu", "ne se télécharge jamais depuis Internet"),
                    Tuple.Create("www.exemple.invalid/jeu.7z", "ne se télécharge jamais depuis Internet"),
                    Tuple.Create("\\\\PC-SALON\\partage\\jeu", "dossier partagé du réseau"),
                    Tuple.Create("//PC-SALON/partage/jeu", "dossier partagé du réseau"),
                    Tuple.Create("\\\\?\\UNC\\PC-SALON\\partage", "dossier partagé du réseau"),
                    Tuple.Create(lettreLibre + "Jeu", "n'existe pas sur ce PC"),
                    Tuple.Create("jeu\\relatif", "n'est pas un chemin complet")
                };
                var mal = refus.Where(t => { string r = InstallJeu.RefusChemin(t.Item1); return r == null || !r.Contains(t.Item2); }).Select(t => t.Item1 + " -> " + (InstallJeu.RefusChemin(t.Item1) ?? "accepté")).ToList();
                Verif("adresses Internet, dossiers partagés du réseau, disque absent, chemin relatif : refusés avant toute lecture", mal.Count == 0, mal.Count == 0 ? refus.Length + " chemins" : string.Join(" ; ", mal));
                Verif("un chemin local long (\\\\?\\C:\\…) est accepté", InstallJeu.RefusChemin("\\\\?\\" + d) == null && InstallJeu.RefusChemin(d) == null);

                // ---------- Le jeu d'essai ----------
                Titre("Jeu d'essai (aucun programme : le « programme du jeu » est un fichier de données)");
                EcrireTexte(Path.Combine(jeuEssai, InstallJeu.NomConfig), Config("1.0.2.1", "jeu-essai.bin"));
                Remplir(Path.Combine(jeuEssai, "jeu-essai.bin"), Mo + 7, 1);
                Remplir(Path.Combine(jeuEssai, "data", "gros.bin"), 70 * Mo + 11, 2);
                Remplir(Path.Combine(jeuEssai, "data", "moyen.bin"), 6 * Mo + 3, 3);
                File.WriteAllBytes(Path.Combine(jeuEssai, "data", "vide.dat"), new byte[0]);
                Remplir(Path.Combine(jeuEssai, "sous", "dossier", "x.dat"), Mo, 4);
                Remplir(Path.Combine(jeuEssai, "données é.bin"), 100 * 1024 + 5, 5);
                string listeSource = Liste(source, true);
                long tailleSource = Directory.GetFiles(jeuEssai, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
                Verif("jeu d'essai créé", File.Exists(Path.Combine(jeuEssai, "data", "gros.bin")), "7 fichiers, " + Hnh.Texte.Taille(tailleSource) + ", aucun .exe");

                // ---------- Étape 1 : examiner ----------
                Titre("Étape 1 : est-ce le jeu, dans la bonne version ?");
                SourceJeu s = InstallJeu.Examiner(jeuEssai, CancellationToken.None);
                Verif("dossier du jeu : version, programme, fichiers, taille", s.Version == "1.0.2.1" && s.Executable == "jeu-essai.bin" && s.Fichiers.Count == 7 && s.Taille == tailleSource && s.Genre == GenreSource.Dossier,
                    s.Phrase + " ; programme : " + s.Executable);
                SourceJeu s2 = InstallJeu.Examiner(source, CancellationToken.None), s3 = InstallJeu.Examiner(Path.Combine(jeuEssai, InstallJeu.NomConfig), CancellationToken.None);
                Verif("le dossier du dessus, ou MicrosoftGame.Config lui-même : le même jeu est trouvé", Chemins.Memes(s2.Racine, jeuEssai) && Chemins.Memes(s3.Racine, jeuEssai) && s2.Identite == s.Identite && s3.Identite == s.Identite, s2.Racine);
                string v2 = Path.Combine(d, "source-v2", "JeuEssai");
                EcrireTexte(Path.Combine(v2, InstallJeu.NomConfig), Config("1.0.3.0", "jeu-essai.bin"));
                File.Copy(Path.Combine(jeuEssai, "jeu-essai.bin"), Path.Combine(v2, "jeu-essai.bin"), true);
                string rv = Refus(() => InstallJeu.Examiner(v2, CancellationToken.None));
                Verif("une autre version du jeu est refusée, avec la version attendue", rv != null && rv.Contains("1.0.3.0") && rv.Contains("1.0.2.1"), rv);
                string sansExe = Path.Combine(d, "source-incomplet", "JeuEssai");
                EcrireTexte(Path.Combine(sansExe, InstallJeu.NomConfig), Config("1.0.2.1", "absent.bin"));
                string ri = Refus(() => InstallJeu.Examiner(sansExe, CancellationToken.None));
                Verif("un jeu sans son programme est refusé", ri != null && ri.Contains("incomplet"), ri);
                string pasJeu = Path.Combine(d, "pas-le-jeu");
                EcrireTexte(Path.Combine(pasJeu, "photos", "notes.txt"), "rien\r\n");
                string rp = Refus(() => InstallJeu.Examiner(pasJeu, CancellationToken.None));
                Verif("un dossier qui n'est pas le jeu est refusé", rp != null && rp.Contains("n'est pas dans"), rp);

                // ---------- Archives : faites par tar.exe de Windows ----------
                Titre("Archives (.zip et .7z faites par tar.exe de Windows ; .rar abîmé ; archive en morceaux)");
                Directory.CreateDirectory(archives);
                string zip = Path.Combine(archives, "jeu.zip"), sept = Path.Combine(archives, "jeu.7z");
                int cz = Tar("-a -c -f " + Hnh.Tar.Arg(zip) + " -C " + Hnh.Tar.Arg(source) + " JeuEssai", d);
                int c7 = Tar("--format 7zip --options 7zip:compression=store -c -f " + Hnh.Tar.Arg(sept) + " -C " + Hnh.Tar.Arg(source) + " JeuEssai", d);
                Verif("archives créées", cz == 0 && c7 == 0 && File.Exists(zip) && File.Exists(sept), Hnh.Texte.Taille(new FileInfo(zip).Length) + " et " + Hnh.Texte.Taille(new FileInfo(sept).Length));
                SourceJeu sz = InstallJeu.Examiner(zip, CancellationToken.None), s7 = InstallJeu.Examiner(sept, CancellationToken.None);
                Verif("archive .zip : le jeu, sa version et ses fichiers lus sans l'extraire", sz.EstArchive && sz.Prefixe == "JeuEssai/" && sz.Version == "1.0.2.1" && sz.Fichiers.Count == 7 && sz.Taille == tailleSource, sz.Phrase);
                Verif("archive .7z : idem", s7.EstArchive && s7.Prefixe == "JeuEssai/" && s7.Fichiers.Count == 7 && s7.Taille == tailleSource, s7.Phrase);
                string rar = Path.Combine(archives, "abime.rar");
                Remplir(rar, 64 * 1024, 9);
                string rr = Refus(() => InstallJeu.Examiner(rar, CancellationToken.None));
                Verif("une archive .rar abîmée est refusée avec un message clair", rr != null && (rr.Contains("abîmée") || rr.Contains("n'a pas pu lire")), rr);
                string morceau = Path.Combine(archives, "jeu.7z.001");
                Remplir(morceau, 4096, 10);
                string rm = Refus(() => InstallJeu.Examiner(morceau, CancellationToken.None));
                Verif("une archive en plusieurs morceaux est refusée (« extrais-la d'abord »)", rm != null && rm.Contains("plusieurs parties"), rm);
                Hnh.Tar.ExeEssai = Path.Combine(d, "sans-tar", "tar.exe");   // (n'existe pas : aucun programme créé)
                string rt = Refus(() => InstallJeu.Examiner(zip, CancellationToken.None));
                Hnh.Tar.ExeEssai = null;
                Verif("Windows sans tar.exe : refus clair, qui dit d'extraire d'abord", rt != null && rt.Contains("n'a pas tar.exe") && rt.Contains("Extraire tout"), rt);
                string listeArchives = Liste(archives, true);

                // ---------- Étape 2 : le disque ----------
                Titre("Étape 2 : le meilleur disque, et la place");
                var faux = new SourceJeu { Racine = "E:\\Jeu", Genre = GenreSource.DisqueExterne, Version = "1.0.2.1" };
                faux.Fichiers.Add(new FichierJeu { Chemin = "levels.rpf", Taille = 224001114630L });
                Func<string, string, string, string, long, Lecteur> lecteur = (racine, genre, bus, format, libre) => new Lecteur { Racine = racine, Libre = libre, Format = format, Disque = new InfoDisque { Genre = genre, Bus = bus } };
                long go = 1000L * 1000 * 1000;
                InstallJeu.LecteursEssai = () => new List<Lecteur>
                {
                    lecteur("J:\\", "disque dur", "SATA", "NTFS", 1800 * go), lecteur("K:\\", "SSD", "NVMe", "NTFS", 300 * go), lecteur("L:\\", "SSD", "SATA", "NTFS", 260 * go),
                    lecteur("M:\\", "SSD", "USB", "NTFS", 900 * go), lecteur("N:\\", "SSD", "NVMe", "FAT32", 1000 * go), lecteur("E:\\", "SSD", "NVMe", "NTFS", 950 * go)
                };
                ChoixDestination ch = InstallJeu.ChoisirDestination(faux, 300 * Mo);
                Verif("le SSD de ce PC le plus libre qui a la place (pas le disque USB, pas le FAT32, pas le disque du jeu)", ch.Dossier == "K:\\GTA6-PC", ch.Phrase);
                InstallJeu.LecteursEssai = () => new List<Lecteur> { lecteur("J:\\", "disque dur", "SATA", "NTFS", 1800 * go), lecteur("K:\\", "SSD", "NVMe", "NTFS", 200 * go) };
                ChoixDestination ch2 = InstallJeu.ChoisirDestination(faux, 300 * Mo);
                Verif("sans SSD assez grand : le disque dur, avec un avertissement", ch2.Dossier == "J:\\GTA6-PC" && ch2.Phrase.Contains("disque dur"), ch2.Phrase);
                InstallJeu.LecteursEssai = () => new List<Lecteur> { lecteur("K:\\", "SSD", "NVMe", "NTFS", 200 * go) };
                string rpl = Refus(() => InstallJeu.ChoisirDestination(faux, 300 * Mo));
                Verif("aucun disque assez grand : refus, avec la place qui manque", rpl != null && rpl.Contains("pas assez de place") && rpl.Contains("Libère"), rpl);
                InstallJeu.LecteursEssai = null;

                // ---------- Le pack HNH-Setup ----------
                Titre("Le profil de VODKA de chaque PC (hnh-pc.ini, revue 37 point 3.6) : la console et les fils de rendu d'après le matériel");
                {
                    long Go = 1L << 30;
                    Verif("comme leur lanceur : Series X à partir de 11 Go de carte graphique ; sinon Series S (leur défaut), carte inconnue comprise",
                        InstallUnClic.ProfilPc.Console(16 * Go) == "series-x" && InstallUnClic.ProfilPc.Console(11 * Go) == "series-x" && InstallUnClic.ProfilPc.Console(10 * Go) == "series-s"
                        && InstallUnClic.ProfilPc.Console(8 * Go) == "series-s" && InstallUnClic.ProfilPc.Console(0) == "series-s");
                    Verif("comme leur lanceur : de 5 à 8 fils de rendu, un par cœur rapide (ou par cœur)",
                        InstallUnClic.ProfilPc.Fils(20, 8) == 8 && InstallUnClic.ProfilPc.Fils(6, 0) == 6 && InstallUnClic.ProfilPc.Fils(16, 16) == 8 && InstallUnClic.ProfilPc.Fils(4, 4) == 5
                        && InstallUnClic.ProfilPc.Fils(12, 4) == 5 && InstallUnClic.ProfilPc.Fils(0, 0) >= 5);
                    Verif("hnh-pc.ini est propre à chaque PC : jamais partagé, publié ni réparé", ParPc.Est("outil/vodka/hnh-pc.ini") && ParPc.Est("outil/hnh-vodka/hnh-pc.ini"));
                    string conseilCarte;
                    Verif("carte NVIDIA : rien à dire ; AMD, Intel ou carte inconnue : refus clair, avec « Installer quand même » ; une NVIDIA à côté d'une autre carte suffit",
                        InstallUnClic.RefusCarte(materiel("nvidia", "RTX"), out conseilCarte) == null && InstallUnClic.RefusCarte(materiel("amd", "Radeon"), out conseilCarte).Contains("NVIDIA") && conseilCarte.Contains("Installer quand même")
                        && InstallUnClic.RefusCarte(materiel("intel", "Arc"), out conseilCarte) != null && InstallUnClic.RefusCarte(new Diagnostic(), out conseilCarte).Contains("pas trouvé")
                        && InstallUnClic.RefusCarte(Mixte(materiel("intel", "UHD"), "nvidia"), out conseilCarte) == null);
                }

                Titre("Onglet « Téléchargement » : le dossier choisi (NTFS, la place, ni Windows, ni les programmes, ni OneDrive)");
                {
                    string cd;
                    long besoinRef = InstallJeu.BesoinReference(InstallUnClic.CoucheParDefaut);
                    string dossierTel = Path.Combine(d, "dossier-telechargement");
                    string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows), pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                    InstallJeu.PlaceLibreEssai = x => 300 * 1024 * Mo;
                    string rWin = InstallJeu.RefusDossier(Path.Combine(win, "GTA6"), besoinRef, out cd) ?? "";
                    string rPf = InstallJeu.RefusDossier(Path.Combine(pf, "GTA6"), besoinRef, out cd) ?? "";
                    string rOd = InstallJeu.RefusDossier(Path.Combine(d, "OneDrive - Essai", "GTA6"), besoinRef, out cd) ?? "";
                    InstallJeu.FormatEssai = r => "FAT32";
                    string rFat = InstallJeu.RefusDossier(dossierTel, besoinRef, out cd) ?? "";
                    InstallJeu.FormatEssai = r => "NTFS";
                    string rBon = InstallJeu.RefusDossier(dossierTel, besoinRef, out cd);
                    InstallJeu.PlaceLibreEssai = x => 10 * 1024 * Mo;
                    string rPlace = InstallJeu.RefusDossier(dossierTel, besoinRef, out cd) ?? "";
                    InstallJeu.PlaceLibreEssai = null;
                    InstallJeu.FormatEssai = null;
                    Verif("Windows, les programmes, OneDrive, un disque FAT32 et le manque de place refusés ; un dossier NTFS qui a la place accepté ; rien n'est créé",
                        rWin.Contains("Windows") && rPf.Contains("programmes") && rOd.Contains("OneDrive") && rFat.Contains("FAT32") && rBon == null && rPlace.Contains("pas assez de place") && !Directory.Exists(dossierTel),
                        "il faut " + Hnh.Texte.Taille(besoinRef) + " | " + rWin + " | " + rOd + " | " + rFat + " | " + rPlace);
                    Verif("une racine de disque devient <disque>\\GTA6-PC ; un dossier reste tel quel", InstallJeu.DossierInstallation("K:\\") == "K:\\GTA6-PC" && InstallJeu.DossierInstallation(dossierTel) == dossierTel,
                        InstallJeu.DossierInstallation("K:\\"));
                }

                Titre("Pack HNH-Setup depuis notre vrai build (lu seulement ; clé éphémère)");
                cle = new ECDsaCng(256);
                byte[] pub = cle.Key.Export(CngKeyBlobFormat.EccPublicBlob);
                Signatures.ClesEssai = Signatures.LireCles(Signatures.EcrireCle("essai-setup", pub) + "\r\n");
                ECDsaCng cleSignature = cle;
                if (vodkaReel.Length == 0 || !File.Exists(Path.Combine(vodkaReel, "VODKA", "vodka.exe")))
                {
                    // (Sans notre build sur ce PC : un petit build d'essai, sans programme.)
                    vodkaReel = "";
                    Ecrire("      notre build n'est pas donné (--vodka-reel) : pack non essayé avec lui");
                }
                string vodka = vodkaReel;
                if (vodka.Length > 0)
                {
                    string sortiePack = Path.Combine(d, "pack");
                    BilanSetup bs = Setup.Preparer(new OptionsSetup { Vodka = vodka, Sortie = sortiePack, Version = Version, Signer = o => Signatures.Signer(o, cleSignature), DossierJeu = jeuReel.Length > 0 ? jeuReel : null }, CancellationToken.None);
                    Verif("pack fait", bs.Reussi, bs.Message);
                    if (bs.Reussi)
                    {
                        paquet = Path.Combine(bs.Dossier, InstallUnClic.DossierPaquet);
                        string dv = Path.Combine(vodka, "VODKA");
                        // (1.7.0, paragraphe 7) Ni le runtime Visual C++ ni sa notice : chaque PC prend celui de Microsoft.
                        var attendus = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Appli.NomExe, "outil/vodka/BUILD.txt", "outil/vodka/SOURCES.txt" };
                        foreach (string f in Directory.GetFiles(dv, "*", SearchOption.AllDirectories))
                        {
                            string rel = f.Substring(dv.Length + 1).Replace('\\', '/');
                            string bas = rel.ToLowerInvariant();
                            if (bas == "vodka.pdb" || bas == "bindings.ini" || bas.StartsWith("scripts/", StringComparison.Ordinal) || bas.StartsWith("linux/", StringComparison.Ordinal) || bas == "vodka-launcher.exe") continue;
                            attendus.Add("outil/vodka/VODKA/" + rel);
                        }
                        var publies = new HashSet<string>(bs.M.Fichiers.Select(f => f.Chemin), StringComparer.OrdinalIgnoreCase);
                        var enTrop = publies.Except(attendus, StringComparer.OrdinalIgnoreCase).ToList();
                        var manquent = attendus.Except(publies, StringComparer.OrdinalIgnoreCase).ToList();
                        Verif("le pack contient exactement le launcher, notre VODKA (sans vodka.pdb, bindings.ini, scripts) et ses licences ; plus de runtime Visual C++ (paragraphe 7)", enTrop.Count == 0 && manquent.Count == 0
                            && !bs.M.Fichiers.Any(f => Classement.EstRuntimeVc(Path.GetFileName(f.Chemin)) || f.Chemin.EndsWith(Publication.NoticeVc, StringComparison.OrdinalIgnoreCase)),
                            bs.M.Fichiers.Count + " fichiers, " + Hnh.Texte.Taille(bs.M.TailleTotale) + (enTrop.Count > 0 ? " ; en trop : " + string.Join(", ", enTrop.Take(3)) : "") + (manquent.Count > 0 ? " ; manquent : " + string.Join(", ", manquent.Take(3)) : ""));
                        var interdits = bs.M.Fichiers.Where(f => Classement.Jamais(f.Chemin) != null || f.Chemin.EndsWith(".rpf", StringComparison.OrdinalIgnoreCase) || f.Chemin.EndsWith(".ttpf", StringComparison.OrdinalIgnoreCase)
                            || f.Chemin.IndexOf("game-dir", StringComparison.OrdinalIgnoreCase) >= 0 || f.Chemin.IndexOf("/cache/", StringComparison.OrdinalIgnoreCase) >= 0 || f.Chemin.IndexOf("jeton", StringComparison.OrdinalIgnoreCase) >= 0).Select(f => f.Chemin).ToList();
                        Verif("rien du jeu, du cache, des réglages ni de jeton dans le pack", interdits.Count == 0, interdits.Count == 0 ? "aucun" : string.Join(", ", interdits));
                        FichierPublie exeV = bs.M.Chercher("outil/vodka/VODKA/vodka.exe");
                        Verif("vodka.exe du pack : celui de notre build, octet pour octet", exeV != null && exeV.Sha256 == Sha(Path.Combine(dv, "vodka.exe")) && exeV.Classe == ManifestePublication.ClasseANous, exeV != null ? exeV.Sha256.Substring(0, 16) + "…" : "absent");
                        var classes = bs.M.Fichiers.Where(f => InstallUnClic.RuntimeVodka.Any(n => f.Chemin.EndsWith("/" + n, StringComparison.OrdinalIgnoreCase)) || f.Chemin.Contains("/licenses/") || f.Chemin.Contains("/dlss/") || f.Chemin.Contains("/D3D12/") || f.Chemin.Contains("/fsr/")).ToList();
                        Verif("runtimes et licences classés « redistribuable »", classes.Count > 0 && classes.All(f => f.Classe == ManifestePublication.ClasseRedistribuable), classes.Count + " fichiers");
                        string dossierPub = Path.Combine(paquet, Version);
                        byte[] man = File.ReadAllBytes(Path.Combine(dossierPub, ManifestePublication.NomFichier)), sig = File.ReadAllBytes(Path.Combine(dossierPub, ManifestePublication.NomSignature));
                        Verif("publication du pack signée (clé éphémère)", Signatures.Verifier(man, sig, Signatures.ClesEssai) == null);
                        Paragraphe7(bs.M, Encoding.UTF8.GetString(man), true, Path.Combine(dv, "vodka.exe"));
                        Verif("HNH-Setup.exe : le launcher lui-même ; LISEZMOI.html à côté", Sha(Path.Combine(bs.Dossier, Setup.NomExe)) == Sha(Chemins.Exe) && File.Exists(Path.Combine(bs.Dossier, Setup.NomLisezmoi))
                            && File.ReadAllText(Path.Combine(bs.Dossier, Setup.NomLisezmoi), Encoding.UTF8).Contains("ne se télécharge jamais depuis Internet"));
                        // (1.7.0) Ce qui reste sur ce PC se lit dans le paquet donné : celui de la 0.7.1 préparé pour la release n'a
                        // ni vodka.pdb, ni bindings.ini, ni cache ; celui d'un PC qui a joué en a (outil\hnh-vodka).
                        bool toutDit;
                        string detailLaisses = ResteDit(vodka, bs.Laisses, out toutDit);
                        Verif("ce qui reste sur ce PC est dit (ce que le paquet a en plus : vodka.pdb, bindings.ini, scripts, cache, game-dir.txt…)", toutDit, detailLaisses);
                        List<string> entrees;
                        using (ZipArchive z = ZipFile.OpenRead(bs.Zip)) entrees = z.Entries.Select(e => e.FullName).ToList();
                        int contenus = bs.M.Fichiers.Select(f => f.Sha256).Distinct().Count();
                        bool zipBon = entrees.Contains(Setup.NomExe) && entrees.Contains(Setup.NomLisezmoi) && entrees.Contains("paquet/" + Version + "/" + ManifestePublication.NomFichier)
                            && entrees.Contains("paquet/" + Version + "/" + ManifestePublication.NomSignature) && entrees.Count == 4 + contenus;
                        Verif("HNH-Setup.zip : HNH-Setup.exe, LISEZMOI.html et la publication, rien d'autre", zipBon, entrees.Count + " entrées, " + Hnh.Texte.Taille(bs.TailleZip) + " (" + Hnh.Texte.Taille(bs.M.TailleTotale) + " non compressés)");
                    }
                }

                // ---------- (1.7.0, paragraphe 7) « VODKA » depuis la release officielle extraite ----------
                string vodkaOff = a.Valeur("vodka-officiel");
                if (vodkaOff.Length > 0 && File.Exists(Path.Combine(vodkaOff, "vodka.exe")) && vodka.Length > 0)
                {
                    Titre("1.7.0 : la publication de notre build et de « VODKA », la release officielle de VODKA lue seulement (paragraphe 7 ; clé éphémère)");
                    // (La vraie valeur de « launcher_minimum » : ce pack-ci ne s'installe pas pendant l'essai.)
                    string minimumEssai = Publication.LauncherReleaseVodkaEssai;
                    Publication.LauncherReleaseVodkaEssai = null;
                    BilanSetup bo;
                    try
                    {
                        bo = Setup.Preparer(new OptionsSetup { Vodka = vodka, Sortie = Path.Combine(d, "pack-p7"), Version = Version, Signer = o => Signatures.Signer(o, cleSignature),
                            DossierJeu = jeuReel.Length > 0 ? jeuReel : null, SansZip = true, VodkaOfficiel = vodkaOff }, CancellationToken.None);
                    }
                    finally { Publication.LauncherReleaseVodkaEssai = minimumEssai; }
                    Verif("publication faite, avec « VODKA » pris à la release officielle", bo.Reussi && bo.MVodka != null, bo.Message);
                    if (bo.Reussi && bo.MVodka != null)
                    {
                        Verif("« launcher_minimum » " + Publication.LauncherReleaseVodka + " dans les deux manifestes (un launcher 1.6.x prend d'abord le nouveau launcher)",
                            bo.M.LauncherMinimum == Publication.LauncherReleaseVodka && bo.MVodka.LauncherMinimum == Publication.LauncherReleaseVodka, bo.M.LauncherMinimum + " / " + bo.MVodka.LauncherMinimum);
                        string dossierO = Path.Combine(bo.Dossier, InstallUnClic.DossierPaquet, Version);
                        Paragraphe7(bo.M, File.ReadAllText(Path.Combine(dossierO, ManifestePublication.NomFichier), Encoding.UTF8), true, Path.Combine(vodka, "VODKA", "vodka.exe"));
                        ManifestePublication mv = bo.MVodka;
                        string texteV = File.ReadAllText(Path.Combine(dossierO, Builds.Vodka.Manifeste), Encoding.UTF8);
                        Verif("« VODKA » signé (" + Builds.Vodka.Manifeste + ") ; base « " + Vodka.NomVodka(VodkaOfficiel.Version) + " (tel que publié par son auteur) »",
                            Signatures.Verifier(File.ReadAllBytes(Path.Combine(dossierO, Builds.Vodka.Manifeste)), File.ReadAllBytes(Path.Combine(dossierO, Builds.Vodka.Signature)), Signatures.ClesEssai) == null
                            && mv.Base == Vodka.NomVodka(VodkaOfficiel.Version) + " (tel que publié par son auteur)" && mv.Chercher(Appli.NomExe) == null, mv.Base);
                        FichierPublie exeO = mv.Chercher("VODKA/vodka.exe");
                        Verif("« VODKA » : son vodka.exe est celui de la release officielle (« vodka_url », entrée vodka.exe de " + VodkaOfficiel.Release + ")",
                            exeO != null && exeO.DeLaReleaseVodka && exeO.Url == VodkaOfficiel.Url && exeO.Dans == "vodka.exe" && exeO.Sha256 == Sha(Path.Combine(vodkaOff, "vodka.exe")) && exeO.Sha256Archive == VodkaOfficiel.Sha256Release,
                            exeO != null ? exeO.Sha256.Substring(0, 16) + "… " + (exeO.Url ?? "") : "absent");
                        FichierPublie lbO = mv.Chercher("VODKA/launch-banc.ps1");
                        string lbTexte = lbO != null && File.Exists(Path.Combine(dossierO, lbO.Sha256)) ? File.ReadAllText(Path.Combine(dossierO, lbO.Sha256), Encoding.ASCII) : "";
                        string lbNotre = File.ReadAllText(Path.Combine(vodka, "VODKA", "launch-banc.ps1"), Encoding.ASCII);
                        Verif("« VODKA » : launch-banc.ps1 = le nôtre sans son bloc HNH-REGLAGES (aucun réglage HNH : VODKA tel quel)",
                            lbO != null && !lbO.DeLaReleaseVodka && lbTexte == Setup.SansBlocHnh(lbNotre) && !lbTexte.Contains("HNH-REGLAGES") && !lbTexte.Contains("LARP_HNH_") && (lbNotre.Contains("HNH-REGLAGES") || lbTexte == lbNotre),
                            lbO != null ? lbTexte.Length + " caractères (le nôtre : " + lbNotre.Length + ")" : "absent");
                        Verif("« VODKA » : sans vodka-launcher.exe, linux, scripts ni runtime Visual C++ ; ses runtimes de tiers à leur source officielle",
                            !mv.Fichiers.Any(f => f.Chemin.EndsWith("vodka-launcher.exe", StringComparison.OrdinalIgnoreCase) || f.Chemin.StartsWith("VODKA/linux/", StringComparison.OrdinalIgnoreCase)
                                || f.Chemin.StartsWith("VODKA/scripts/", StringComparison.OrdinalIgnoreCase) || Classement.EstRuntimeVc(Path.GetFileName(f.Chemin)))
                            && mv.Fichiers.Where(f => f.Chemin.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).All(f => f.EstOfficiel && !f.DeLaReleaseVodka && f.Signataire != null),
                            mv.Fichiers.Count + " fichiers ; laissés : " + bo.Laisses.Count(x => x.StartsWith("release officielle", StringComparison.Ordinal)));
                        Paragraphe7(mv, texteV, false, Path.Combine(vodkaOff, "vodka.exe"));
                        // Un fichier de la release modifié d'un octet : « VODKA » n'est pas fait.
                        string fauxOff = Path.Combine(d, "release-modifiee");
                        if (Directory.Exists(fauxOff)) Directory.Delete(fauxOff, true);
                        Directory.CreateDirectory(fauxOff);
                        foreach (string f in Directory.GetFiles(vodkaOff, "*", SearchOption.AllDirectories))
                        {
                            string rel = f.Substring(vodkaOff.Length + 1);
                            if (rel.StartsWith("shader-replace", StringComparison.OrdinalIgnoreCase) || rel.StartsWith("linux", StringComparison.OrdinalIgnoreCase) || rel.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(fauxOff, rel)));
                            File.Copy(f, Path.Combine(fauxOff, rel));
                        }
                        // (Pas d'exe factice : le vodka.exe manque, c'est le premier refus attendu.)
                        BilanSetup bf = Setup.Preparer(new OptionsSetup { Vodka = vodka, Sortie = Path.Combine(d, "pack-p7-faux"), Version = Version, Signer = o => Signatures.Signer(o, cleSignature),
                            DossierJeu = jeuReel.Length > 0 ? jeuReel : null, SansZip = true, VodkaOfficiel = fauxOff }, CancellationToken.None);
                        Verif("une release « officielle » sans le vodka.exe officiel : refusée, rien n'est publié", !bf.Reussi && bf.Message.Contains("vodka.exe de la release officielle"), bf.Message);
                    }
                }

                // ---------- La publication pour les autres PC : le paquet de VODKA tel que publié (D7) ----------
                string vodkaRef = a.Valeur("vodka-reference");
                if (vodkaRef.Length > 0 && File.Exists(Path.Combine(vodkaRef, "VODKA", "vodka.exe")) && vodka.Length > 0)
                {
                    Titre("Publication pour les autres PC depuis le paquet de VODKA tel que publié (lu seulement ; clé éphémère ; décision D7)");
                    BilanSetup br = Setup.Preparer(new OptionsSetup { Vodka = vodkaRef, Sortie = Path.Combine(d, "pack-reference"), Version = Version, Signer = o => Signatures.Signer(o, cleSignature),
                        DossierJeu = jeuReel.Length > 0 ? jeuReel : null, SansZip = true, Licences = Path.Combine(vodka, "VODKA") }, CancellationToken.None);
                    Verif("publication faite depuis le paquet de référence (sans BUILD.txt), avec les textes de licence des runtimes", br.Reussi, br.Message);
                    if (br.Reussi)
                    {
                        string dv = Path.Combine(vodkaRef, "VODKA");
                        string[] racineOk = { "vodka.exe", "launch-banc.ps1", "readme.md", "changelog.md", "license" };
                        string[] dossiersOk = { "shader-replace", "licenses", "d3d12", "dlss", "fsr", "xess", "streamline" };
                        var attendus = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Appli.NomExe, "outil/vodka/SOURCES.txt" };
                        foreach (string f in Directory.GetFiles(dv, "*", SearchOption.AllDirectories))
                        {
                            string rel = f.Substring(dv.Length + 1).Replace('\\', '/');
                            string[] m = rel.ToLowerInvariant().Split('/');
                            if (m.Length == 1 ? Array.IndexOf(racineOk, m[0]) >= 0 : Array.IndexOf(dossiersOk, m[0]) >= 0) attendus.Add("outil/vodka/VODKA/" + rel);
                        }
                        var licences = br.M.Fichiers.Where(f => (f.Chemin.IndexOf("/D3D12/", StringComparison.OrdinalIgnoreCase) >= 0 || f.Chemin.Contains("/dlss/") || f.Chemin.Contains("/fsr/"))
                            && (f.Chemin.IndexOf("licen", StringComparison.OrdinalIgnoreCase) >= 0)).Select(f => f.Chemin).ToList();
                        foreach (string l in licences) attendus.Add(l);
                        var publies = new HashSet<string>(br.M.Fichiers.Select(f => f.Chemin), StringComparer.OrdinalIgnoreCase);
                        var enTrop = publies.Except(attendus, StringComparer.OrdinalIgnoreCase).ToList();
                        var manquent = attendus.Except(publies, StringComparer.OrdinalIgnoreCase).ToList();
                        bool donnees = publies.Any(p => p.IndexOf("/data/", StringComparison.OrdinalIgnoreCase) >= 0 || p.IndexOf("/cache/", StringComparison.OrdinalIgnoreCase) >= 0
                            || p.IndexOf("/logs/", StringComparison.OrdinalIgnoreCase) >= 0 || p.IndexOf("game-dir", StringComparison.OrdinalIgnoreCase) >= 0 || p.IndexOf("settings.ini", StringComparison.OrdinalIgnoreCase) >= 0
                            || p.EndsWith("vodka-launcher.exe", StringComparison.OrdinalIgnoreCase) || p.EndsWith("bindings.ini", StringComparison.OrdinalIgnoreCase));
                        Verif("exactement le launcher, le dossier VODKA (sans vodka-launcher.exe, bindings.ini ni scripts) et les licences des runtimes (D3D12, DLSS, FSR), sans runtime Visual C++ (paragraphe 7) ; aucune donnée personnelle (ni data, ni cache, ni logs, ni game-dir.txt)",
                            enTrop.Count == 0 && manquent.Count == 0 && !donnees && licences.Count >= 3,
                            br.M.Fichiers.Count + " fichiers, " + Hnh.Texte.Taille(br.M.TailleTotale) + " ; licences : " + string.Join(", ", licences.Select(Path.GetFileName))
                            + (enTrop.Count > 0 ? " ; en trop : " + string.Join(", ", enTrop.Take(3)) : "") + (manquent.Count > 0 ? " ; manquent : " + string.Join(", ", manquent.Take(3)) : ""));
                        FichierPublie exeR = br.M.Chercher("outil/vodka/VODKA/vodka.exe"), lb = br.M.Chercher("outil/vodka/VODKA/launch-banc.ps1"), so = br.M.Chercher("outil/vodka/SOURCES.txt");
                        string dossierR = Path.Combine(br.Dossier, InstallUnClic.DossierPaquet, Version);
                        string sourcesR = so != null && File.Exists(Path.Combine(dossierR, so.Sha256)) ? File.ReadAllText(Path.Combine(dossierR, so.Sha256), Encoding.UTF8) : "";
                        string baseR = Vodka.NomVodka(Vodka.VersionDe(vodkaRef)) + " (tel que publié)";
                        Verif("vodka.exe et launch-banc.ps1 : ceux du paquet, octet pour octet ; SOURCES.txt dit « tel que publié » ; base « " + baseR + " » (version lue dans le paquet)",
                            exeR != null && exeR.Sha256 == Sha(Path.Combine(dv, "vodka.exe")) && lb != null && lb.Sha256 == Sha(Path.Combine(dv, "launch-banc.ps1"))
                            && sourcesR.Contains("tel que publie") && br.M.Base == baseR, br.M.Base + " ; " + (sourcesR.Length > 0 ? sourcesR.Substring(0, Math.Min(60, sourcesR.Length)) : "SOURCES.txt non lu"));
                        Paragraphe7(br.M, File.ReadAllText(Path.Combine(dossierR, ManifestePublication.NomFichier), Encoding.UTF8), false, Path.Combine(dv, "vodka.exe"));
                        // (1.6.1) « VODKA » : un second manifeste signé dans la même publication, le dossier VODKA tel que publié, dans
                        // sa propre racine (VODKA/…, SOURCES.txt), sans le launcher ; ses contenus sont ceux de HNH build.
                        ManifestePublication mv = br.MVodka;
                        bool exeOfficiel = VodkaOfficiel.Contient(Sha(Path.Combine(dv, "vodka.exe")));
                        Verif("1.6.1 : « VODKA » dans la même publication (" + Builds.Vodka.Manifeste + " et sa signature) : le dossier VODKA tel que publié, sans le launcher",
                            !exeOfficiel || (mv != null && File.Exists(Path.Combine(dossierR, Builds.Vodka.Manifeste)) && File.Exists(Path.Combine(dossierR, Builds.Vodka.Signature))
                                && mv.Fichiers.Count == br.M.Fichiers.Count(f => f.Chemin.StartsWith("outil/vodka/", StringComparison.Ordinal))
                                && mv.Fichiers.All(f => br.M.Fichiers.Any(g => g.Chemin == "outil/vodka/" + f.Chemin && g.Sha256 == f.Sha256 && g.Source == f.Source))
                                && mv.Chercher("VODKA/vodka.exe") != null && mv.Chercher(Appli.NomExe) == null),
                            exeOfficiel ? (mv != null ? mv.Fichiers.Count + " fichiers, base « " + mv.Base + " »" : "absent") : "vodka.exe n'est pas l'officiel : « VODKA » n'est pas attendu");
                        bool toutDitR;
                        string detailR = ResteDit(vodkaRef, br.Laisses, out toutDitR);
                        Verif("ce qui reste sur ce PC est dit (ce que le paquet a en plus : vodka-launcher.exe, bindings.ini, scripts, data, cache, logs, game-dir.txt…)", toutDitR, detailR);
                    }
                }

                Titre("Pas de carte NVIDIA : refus avant de copier quoi que ce soit, puis « Installer quand même »");
                {
                    string destCarte = Path.Combine(installs, "carte"), bureauCarte = Path.Combine(d, "bureau-carte"), menuCarte = Path.Combine(d, "menu-carte");
                    InstallUnClic.MaterielEssai = () => materiel("amd", "AMD Radeon RX 6700 XT (essai)");
                    Func<bool, OptionsInstallation> opt = malgre => new OptionsInstallation { Choisi = jeuEssai, Destination = destCarte, Paquet = paquet, Bureau = bureauCarte, MenuDemarrer = menuCarte, MalgreCarte = malgre };
                    var swCarte = Stopwatch.StartNew();
                    ResultatInstallation rc1 = Installer(opt(false), CancellationToken.None);
                    double tCarte = swCarte.Elapsed.TotalSeconds;
                    Verif("sans carte NVIDIA : refusé à l'étape 1, avant de lire le jeu ; rien d'écrit ; le message nomme la carte et dit pourquoi",
                        !rc1.Reussi && rc1.CarteRefusee && rc1.Etape == 1 && rc1.Source == null && !Directory.Exists(destCarte) && rc1.Message.Contains("Radeon RX 6700 XT") && rc1.Message.Contains("NVIDIA") && rc1.Conseil.Contains("Rien n'a été copié"),
                        tCarte.ToString("0.00", Hnh.Texte.Inv) + " s ; " + rc1.Message + " | " + rc1.Conseil);
                    ResultatInstallation rc2 = Installer(opt(true), CancellationToken.None);
                    Verif("« Installer quand même » : l'installation passe et finit (le choix vient de la personne, pas du launcher)", rc2.Reussi && !rc2.CarteRefusee && Ecarts(Path.Combine(destCarte, "jeu"), jeuEssai).Count == 0, rc2.Message);
                    InstallUnClic.MaterielEssai = () => materiel("nvidia", "NVIDIA GeForce RTX 3060 Ti (essai)");
                }

                // ---------- Installation depuis un dossier, coupée puis reprise ----------
                Titre("Installation depuis un dossier : coupée au milieu du gros fichier, puis reprise");
                string destA = Path.Combine(installs, "A"), bureau = Path.Combine(d, "bureau"), menu = Path.Combine(d, "menu");
                Func<string, string, OptionsInstallation> options = (choisi, dest) => new OptionsInstallation { Choisi = choisi, Destination = dest, Paquet = paquet, Bureau = bureau, MenuDemarrer = menu };
                var cts = new CancellationTokenSource();
                long vu = 0;
                Copie.PointDeControle = (f, pos) => { if (vu == 0 && f.EndsWith("gros.bin", StringComparison.OrdinalIgnoreCase) && pos >= 66 * Mo) { vu = pos; cts.Cancel(); } };
                ResultatInstallation r1 = Installer(options(jeuEssai, destA), cts.Token);
                Copie.PointDeControle = null;
                string grosA = Path.Combine(destA, "jeu", "data", "gros.bin");
                long partiel = File.Exists(grosA + Copie.Suffixe) ? new FileInfo(grosA + Copie.Suffixe).Length : -1;
                JournalInstallation jA = JournalInstallation.Lire(destA);
                JournalInstallation enCours = InstallUnClic.EnCours();
                Verif("coupure : arrêtée à l'étape 3, fichier partiel gardé, journal « arrete », reprise proposée", r1.Annule && r1.Etape == 3 && partiel >= 64 * Mo && jA != null && jA.Etat == "arrete" && jA.Faits.Count == 6
                    && enCours != null && Chemins.Memes(enCours.Destination, destA),
                    "arrêt demandé à " + Hnh.Texte.Nombre(vu) + " octets ; partiel " + Hnh.Texte.Nombre(partiel) + " ; " + (jA != null ? jA.Faits.Count + " fichiers notés finis" : "pas de journal"));
                ResultatInstallation r2 = Installer(options(jeuEssai, destA), CancellationToken.None);
                List<string> ecA = Ecarts(Path.Combine(destA, "jeu"), jeuEssai);
                Verif("reprise : 64 Mo gardés, seul le reste est lu ; tout est conforme à l'original", r2.Reussi && r2.Copie != null && r2.Copie.OctetsRepris == 64 * Mo && r2.Copie.OctetsEcrits == 70 * Mo + 11 - 64 * Mo && ecA.Count == 0 && !File.Exists(grosA + Copie.Suffixe),
                    r2.Copie != null ? Hnh.Texte.Nombre(r2.Copie.OctetsEcrits) + " octets écrits, " + Hnh.Texte.Nombre(r2.Copie.OctetsRepris) + " repris ; " + Dire(ecA) : Dire(ecA));
                jA = JournalInstallation.Lire(destA);
                Verif("journal : « fini », 9 étapes faites, chaque fichier avec son empreinte relue sur le disque", jA != null && jA.Etat == "fini" && Enumerable.Range(1, 9).All(n => jA.Etapes[n] == "fait") && jA.Faits.Count == 7 && jA.Faits.Values.All(f => f.Relu && f.Sha256 == Sha(Path.Combine(jeuEssai, f.Chemin.Replace('/', '\\')))),
                    jA != null ? jA.Faits.Count + " fichiers" : "absent");
                Verif("plus d'installation à reprendre", InstallUnClic.EnCours() == null && !File.Exists(InstallUnClic.Pointeur));
                Verif("l'original n'a pas changé (noms, tailles, dates, empreintes) ; rien n'y a été ajouté", Liste(source, true) == listeSource);
                if (paquet != null)
                {
                    string exeV = Path.Combine(destA, "outil", "vodka", "VODKA", "vodka.exe");
                    Verif("HNH build en place depuis le pack (vodka.exe identique), launcher à la racine", File.Exists(exeV) && Sha(exeV) == Sha(Path.Combine(vodkaReel, "VODKA", "vodka.exe")) && Sha(Path.Combine(destA, Appli.NomExe)) == Sha(Chemins.Exe)
                        && MajDepot.Installee(destA) != null && MajDepot.Installee(destA).M.Version == Version);
                    string gd = Path.Combine(destA, "outil", "vodka", "game-dir.txt");
                    Verif("game-dir.txt dit où est le jeu (UTF-8 sans marque)", File.Exists(gd) && File.ReadAllText(gd, Encoding.UTF8).Trim() == Path.Combine(destA, "jeu") && File.ReadAllBytes(gd)[0] != 0xEF);
                    string pci = Path.Combine(destA, "outil", "vodka", InstallUnClic.ProfilPc.NomFichier);
                    string pciTexte = File.Exists(pci) ? File.ReadAllText(pci, Encoding.ASCII) : "";
                    Verif("hnh-pc.ini écrit d'après le matériel (ici celui d'un autre PC : Series S, 6 fils), en ASCII, à côté de game-dir.txt",
                        pciTexte.Contains("\r\nconsole=series-s\r\n") && pciTexte.Contains("\r\nsubrender_workers=6\r\n") && File.ReadAllBytes(pci).All(o => o < 128), pciTexte.Replace("\r\n", " | "));
                    // (1.5.1, revue B, 2.4) L'écran n'annonce que ce que le jeu recevra : la console lue dans le
                    // launch-banc.ps1 installé (series-x tant qu'il ne lit pas hnh-pc.ini) ; et les réglages du jeu de départ.
                    string recueA = new PaquetVodka { Dossier = Path.Combine(destA, "outil", "vodka") }.Console();
                    string ligne6 = r2.Lignes.FirstOrDefault(l => l.StartsWith("6.", StringComparison.Ordinal)) ?? "";
                    bool profilVrai = recueA == "series-s"
                        ? ligne6.Contains("ce PC jouera avec le profil Series S et 6 fils de rendu")
                        : ligne6.Contains("profil Series S noté pour ce PC, pour plus tard : le jeu reçoit encore la " + InstallUnClic.ProfilPc.NomConsole(recueA) + " ; 6 fils de rendu") && !ligne6.Contains("jouera avec le profil Series S");
                    Verif("étape 6 : le profil annoncé est celui que le jeu reçoit (launch-banc.ps1 installé : « " + recueA + " ») ; réglages du jeu de départ : les mêmes sur tous nos PC",
                        // (1.7.1) Le matériel de l'essai (carte de 8 Go) est sous la BASSE : pas d'image conseillée, celle de départ reste.
                        profilVrai && ligne6.Contains("réglages du jeu : ceux de départ, les mêmes sur tous nos PC (2K DLSS Qualité), au premier lancement") && !ligne6.Contains(" ; config ")
                        && !ligne6.Contains("préréglage choisi d'après le matériel"), ligne6);
                    // (Fusion 1.5.0) Un autre PC, sans references-copie ni banc : le launcher trouve ce paquet
                    // (outil\vodka, « vodka-publie »), c'est le paquet commun et le choisi, et « Continuer ma partie »
                    // lance sa launch-banc.ps1 en direct, avec les fils de rendu de ce PC (-Reglages). Rien n'est lancé.
                    EtatVodka ev = Vodka.Lire(destA, "");
                    PaquetVodka pv = ev.Commun;
                    LancementVodka.Commande cv = pv != null ? LancementVodka.Partie(ev, pv, null, null, false) : null;
                    bool seulJeuAbsent = pv != null && pv.Manques.All(x => x.Contains("game_scarlett_master.exe"));
                    Verif("sur un autre PC : le paquet installé est trouvé (outil\\vodka, « vodka-publie »), paquet commun et choisi, complet (sauf le programme du jeu, absent du jeu d'essai) ; « Continuer ma partie » lance sa launch-banc.ps1 avec ses 6 fils (-Reglages)",
                        pv != null && pv.Cle == "vodka-publie" && ev.Paquets.Count == 1 && ev.Actif == pv && !ev.PartieMesuree(pv) && seulJeuAbsent && cv != null
                        && cv.Arguments.Contains("-File \"" + Path.Combine(destA, "outil", "vodka", "VODKA", "launch-banc.ps1") + "\"")
                        && cv.Arguments.EndsWith(" -Reglages \"LARP_SUBRENDER_WORKERS=6\"", StringComparison.Ordinal),
                        pv == null ? "aucun paquet trouvé" : pv.Cle + " ; manque : " + (pv.Manques.Count == 0 ? "rien" : string.Join(", ", pv.Manques)) + " ; " + (cv != null ? cv.Arguments : ""));
                    // La console affichée : la ligne du script tant qu'il ne lit pas hnh-pc.ini ; celle du profil sinon
                    // (un launch-banc.ps1 de texte, jamais lancé, dans un dossier d'essai).
                    string consoleScript = pv != null ? pv.Console() : "";
                    string pq2 = Path.Combine(d, "paquet-profil");
                    Directory.CreateDirectory(Path.Combine(pq2, "VODKA"));
                    File.WriteAllText(Path.Combine(pq2, "VODKA", "launch-banc.ps1"), "# essai : jamais lance\r\n$pcIni = Join-Path $here 'hnh-pc.ini'\r\n$args_ = @('run', '--console', 'series-x')\r\n", Encoding.ASCII);
                    File.Copy(pci, Path.Combine(pq2, InstallUnClic.ProfilPc.NomFichier));
                    string consoleProfil = new PaquetVodka { Dossier = pq2 }.Console();
                    File.WriteAllText(Path.Combine(pq2, InstallUnClic.ProfilPc.NomFichier), "console=series-z\r\nsubrender_workers=9\r\n", Encoding.ASCII);
                    string consoleFausse = new PaquetVodka { Dossier = pq2 }.Console();
                    string filsFaux = InstallUnClic.ProfilPc.Lire(pq2, out string consoleLue);
                    Verif("console affichée : « series-x » (launch-banc.ps1 d'origine, qui ne lit pas hnh-pc.ini) ; « series-s » avec un script qui le lit ; valeurs fausses laissées",
                        consoleScript == "series-x" && consoleProfil == "series-s" && consoleFausse == "series-x" && filsFaux == null && consoleLue == null,
                        consoleScript + " / " + consoleProfil + " / " + consoleFausse + " / " + (filsFaux ?? "-") + " / " + (consoleLue ?? "-"));
                    Verif("paragraphe 7 : aucun runtime Visual C++ posé à côté de vodka.exe ; celui de Windows est contrôlé ; l'Agility SDK est là", !InstallUnClic.RuntimeVodka.Any(n => File.Exists(Path.Combine(destA, "outil", "vodka", "VODKA", n))) && r2.Prerequis.Any(x => x.Contains("Visual C++")) && r2.Prerequis.Any(x => x.Contains("Agility")),
                        string.Join(" ; ", r2.Prerequis));
                }
                string lnkB = Path.Combine(bureau, InstallUnClic.NomRaccourci), lnkM = Path.Combine(menu, InstallUnClic.NomRaccourci);
                Verif("raccourcis « HNH Launcher » (bureau et menu Démarrer d'essai) vers le launcher installé", File.Exists(lnkB) && File.Exists(lnkM) && Chemins.Memes(Raccourci.Cible(lnkB), Path.Combine(destA, Appli.NomExe)) && Chemins.Memes(Raccourci.Cible(lnkM), Path.Combine(destA, Appli.NomExe)),
                    string.Join(" ; ", r2.Raccourcis));
                string lnkJeu = Path.Combine(bureau, InstallUnClic.NomRaccourciJeu), argsJeu = "", icoLnkJeu = "";
                if (File.Exists(lnkJeu)) Raccourci.Details(lnkJeu, out argsJeu, out icoLnkJeu);
                Verif("raccourci « GTA 6 » (bureau et menu d'essai) : le launcher installé avec --jouer ; sans logo dans le jeu d'essai, l'icône du launcher",
                    File.Exists(lnkJeu) && File.Exists(Path.Combine(menu, InstallUnClic.NomRaccourciJeu)) && Chemins.Memes(Raccourci.Cible(lnkJeu), Path.Combine(destA, Appli.NomExe))
                    && argsJeu == InstallUnClic.ArgumentJouer && Chemins.Memes(icoLnkJeu, Path.Combine(destA, Appli.NomExe)) && r2.Raccourcis.Any(x => x.Contains(IconesJeu.Logo + " absent")),
                    argsJeu + " | " + icoLnkJeu);

                Titre("Icônes des raccourcis, faites sur ce PC à partir du logo du jeu (ici un logo d'essai, dessiné)");
                {
                    string logoEssai = Path.Combine(d, "logo-essai", IconesJeu.Logo);
                    LogoDEssai(logoEssai);
                    string shaLogo = Sha(logoEssai);
                    List<string> rIcones;
                    IconesJeu.LogoEssai = logoEssai;
                    try { rIcones = InstallUnClic.Raccourcis(options(jeuEssai, destA), destA); }
                    finally { IconesJeu.LogoEssai = null; }
                    string icoJ = IconesJeu.Chemin(destA, IconesJeu.Jeu), icoH = IconesJeu.Chemin(destA, IconesJeu.Launcher);
                    string ej = Ico(icoJ), eh = Ico(icoH);
                    Verif("deux icônes à 7 tailles (256 à 16 pixels, en PNG), différentes (« HNH » sur celle du launcher) ; le logo n'est pas modifié",
                        ej == "ok" && eh == "ok" && Sha(icoJ) != Sha(icoH) && Sha(logoEssai) == shaLogo, ej + " | " + eh + " | " + string.Join(" ; ", rIcones));
                    string a1 = "", i1 = "", a2 = "", i2 = "";
                    if (File.Exists(lnkJeu)) Raccourci.Details(lnkJeu, out a1, out i1);
                    if (File.Exists(lnkB)) Raccourci.Details(lnkB, out a2, out i2);
                    Verif("« GTA 6 » prend l'icône du jeu, « HNH Launcher » celle avec « HNH »", Chemins.Memes(i1, icoJ) && Chemins.Memes(i2, icoH) && a1 == InstallUnClic.ArgumentJouer && a2.Length == 0, i1 + " | " + i2);
                    Verif("ces icônes restent sur ce PC : ni partagées, ni publiées, ni dans « Vérifier » (outil\\icones-jeu, comme outil\\gh)",
                        ParPc.EstUnDossierParPc("outil/icones-jeu") && ParPc.EstUnDossierParPc("outil/gh/config") && !Installation.Parcourir(destA, false).Any(x => x.StartsWith("outil/icones-jeu/", StringComparison.OrdinalIgnoreCase)));
                    bool sansLogo;
                    string phraseSans = IconesJeu.Fabriquer(Path.Combine(d, "pas-de-logo", IconesJeu.Logo), Path.Combine(d, "pas-d-icones"), out sansLogo);
                    Verif("sans logo : pas d'icône, rien de créé, les raccourcis gardent celle du launcher", !sansLogo && !Directory.Exists(Path.Combine(d, "pas-d-icones")) && phraseSans.Contains("absent"), phraseSans);
                }
                Verif("le launcher retient cette installation", Chemins.Memes(ReglagesAppli.Charger().Installation, destA));
                ResultatInstallation r3 = Installer(options(jeuEssai, destA), CancellationToken.None);
                Verif("relancée : rien n'est recopié ni retéléchargé", r3.Reussi && r3.Copie != null && r3.Copie.OctetsEcrits == 0 && r3.Copie.DejaLa == 7 && r3.Lignes.Any(l => l.Contains("déjà en place") || l.Contains("pas de pack")), string.Join(" / ", r3.Lignes.Where(l => l.StartsWith("4.", StringComparison.Ordinal))));

                Titre("Étape 5 : un prérequis manque (Windows simulé), puis « Réessayer »");
                InstallUnClic.ReleaseNetEssai = () => 461808;   // .NET Framework 4.7.2
                ResultatInstallation r4 = Installer(options(jeuEssai, destA), CancellationToken.None);
                InstallUnClic.ReleaseNetEssai = null;
                JournalInstallation j4 = JournalInstallation.Lire(destA);
                Verif("refusé à l'étape 5 avec ce qui manque et quoi faire ; le jeu n'est pas recopié", !r4.Reussi && r4.Etape == 5 && r4.Message.Contains(".NET Framework 4.8") && r4.Conseil.Length > 0 && r4.Copie.OctetsEcrits == 0
                    && j4.Etat == "echec" && j4.Etapes[5] == "echec" && InstallUnClic.EnCours() != null, r4.Message);
                ResultatInstallation r5 = Installer(options(jeuEssai, destA), CancellationToken.None);
                Verif("« Réessayer » : l'installation finit", r5.Reussi && JournalInstallation.Lire(destA).Etat == "fini" && InstallUnClic.EnCours() == null, r5.Message);
                if (paquet != null)
                {
                    string vodkaA = Path.Combine(destA, "outil", "vodka", "VODKA");
                    // (1.7.0, paragraphe 7) Plus de DLL à côté de VODKA : le runtime de Windows, au moins la version de l'éditeur de
                    // liens de vodka.exe (14.44 au moins) ; s'il manque, le lien officiel de Microsoft, ouvert sur un clic seulement.
                    Version minVc = InstallUnClic.VcMinimum(Path.Combine(vodkaA, "vodka.exe"));
                    List<string> manques;
                    bool vcManque;
                    InstallUnClic.RuntimeVcEssai = () => new Version(14, 29, 30133);
                    InstallUnClic.Prerequis(destA, out manques, out vcManque);
                    bool vieux = vcManque && manques.Any(x => x.Contains("Visual C++") && x.Contains("14.29") && x.Contains(minVc.Major + "." + minVc.Minor));
                    string texteVieux = string.Join(" ; ", manques);
                    bool sansZip = manques.Count > 0 && manques.All(x => !x.Contains("HNH-Setup.zip") && !x.Contains("recopie le pack"));
                    InstallUnClic.RuntimeVcEssai = () => null;
                    InstallUnClic.Prerequis(destA, out manques, out vcManque);
                    bool absent = vcManque && manques.Any(x => x.Contains("absent de ce PC"));
                    InstallUnClic.RuntimeVcEssai = () => new Version(minVc.Major, minVc.Minor, 35112);
                    List<string> bons = InstallUnClic.Prerequis(destA, out manques, out vcManque);
                    bool recent = manques.Count == 0 && !vcManque && bons.Any(x => x.Contains(minVc.Major + "." + minVc.Minor + ".35112 de Windows"));
                    InstallUnClic.RuntimeVcEssai = null;
                    Verif("sans DLL à côté de VODKA : runtime de Windows 14.29 refusé, absent refusé (avec le bouton du lien de Microsoft), " + minVc.Major + "." + minVc.Minor + " accepté (éditeur de liens de vodka.exe)", vieux && absent && sansZip && recent, texteVieux);
                    // L'installation elle-même : refusée à l'étape 5 avec le conseil du lien officiel, sans rien télécharger.
                    InstallUnClic.RuntimeVcEssai = () => null;
                    ResultatInstallation rVc = Installer(options(jeuEssai, destA), CancellationToken.None);
                    InstallUnClic.RuntimeVcEssai = null;
                    Verif("runtime Visual C++ absent : l'installation s'arrête à l'étape 5, le conseil nomme le bouton du lien officiel de Microsoft (rien n'est téléchargé par le launcher)",
                        !rVc.Reussi && rVc.Etape == 5 && rVc.RuntimeVcManque && rVc.Conseil == InstallUnClic.ConseilVc && InstallUnClic.LienVcRedist.StartsWith("https://aka.ms/", StringComparison.Ordinal), rVc.Message + " | " + rVc.Conseil);
                    ResultatInstallation rVc2 = Installer(options(jeuEssai, destA), CancellationToken.None);
                    Verif("runtime installé (celui de ce PC) : « Réessayer » finit l'installation", rVc2.Reussi && !rVc2.RuntimeVcManque, rVc2.Message);
                }

                // ---------- Installation depuis une archive .zip, coupée puis reprise ----------
                Titre("Installation depuis une archive .zip : tar arrêté en route, entrée à moitié écrite, puis reprise");
                string destB = Path.Combine(installs, "B");
                var ctsB = new CancellationTokenSource();
                int points = 0;
                InstallJeu.PointDeControle = (f, n) => { if (Interlocked.Increment(ref points) == 3) ctsB.Cancel(); };
                ResultatInstallation b1 = Installer(options(zip, destB), ctsB.Token);
                InstallJeu.PointDeControle = null;
                JournalInstallation jB = JournalInstallation.Lire(destB);
                string extraction = Path.Combine(destB, InstallJeu.Extraction, "JeuEssai");
                int notes = jB != null ? jB.Faits.Count : -1;
                Verif("arrêt : tar arrêté, ce qui est fini est noté, le reste sera refait", b1.Annule && b1.Etape == 3 && jB != null && jB.Etat == "arrete" && notes < 7 && Directory.Exists(extraction), notes + " entrée(s) notée(s) finie(s) sur 7");
                // (Une entrée à moitié écrite, comme si tar avait été tué au milieu : elle n'est pas notée.)
                FichierJeu pasFini = sz.Fichiers.FirstOrDefault(f => jB == null || !jB.Faits.ContainsKey(f.Cle));
                string moitie = pasFini != null ? Path.Combine(extraction, pasFini.Chemin.Replace('/', '\\')) : null;
                if (moitie != null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(moitie));
                    File.WriteAllBytes(moitie, new byte[Math.Max(1, pasFini.Taille / 2)]);
                }
                ResultatInstallation b2 = Installer(options(zip, destB), CancellationToken.None);
                List<string> ecB = Ecarts(Path.Combine(destB, "jeu"), jeuEssai);
                jB = JournalInstallation.Lire(destB);
                Verif("reprise : l'entrée à moitié écrite est refaite, le jeu extrait est conforme, le dossier d'extraction a disparu", b2.Reussi && ecB.Count == 0 && !Directory.Exists(Path.Combine(destB, InstallJeu.Extraction)) && jB.Deplace && jB.Faits.Values.All(f => f.Sha256.Length == 64),
                    (moitie != null ? "entrée coupée : " + pasFini.Chemin : "aucune entrée à couper") + " ; " + Dire(ecB));
                Verif("l'archive d'origine n'a pas changé", Liste(archives, true) == listeArchives);

                // ---------- .7z ----------
                Titre("Installation depuis une archive .7z (avec un raccourci étranger sur le bureau)");
                string destC = Path.Combine(installs, "C"), bureau2 = Path.Combine(d, "bureau-2");
                Directory.CreateDirectory(bureau2);
                string etranger = Path.Combine(bureau2, InstallUnClic.NomRaccourci);
                Raccourci.Creer(etranger, Path.Combine(Environment.SystemDirectory, "notepad.exe"), Environment.SystemDirectory, "raccourci de quelqu'un d'autre");
                string avantLnk = Sha(etranger);
                var oC = options(sept, destC);
                oC.Bureau = bureau2;
                // (Le crochet des réglages de départ, que remplira launcher-jeu à la fusion.)
                InstallUnClic.ReglagesDeDepart = dossier => "réglages de départ (essai) dans " + Path.GetFileName(dossier);
                ResultatInstallation c1 = Installer(oC, CancellationToken.None);
                InstallUnClic.ReglagesDeDepart = null;
                if (paquet != null) Verif("étape 6 : le crochet des réglages de départ est appelé avec le dossier de VODKA", c1.Lignes.Any(l => l.StartsWith("6.", StringComparison.Ordinal) && l.Contains("réglages de départ (essai) dans vodka")), string.Join(" / ", c1.Lignes.Where(l => l.StartsWith("6.", StringComparison.Ordinal))));
                List<string> ecC = Ecarts(Path.Combine(destC, "jeu"), jeuEssai);
                Verif("archive .7z installée, conforme", c1.Reussi && ecC.Count == 0, Dire(ecC));
                Verif("un raccourci « HNH Launcher » qui mène ailleurs est gardé tel quel", Sha(etranger) == avantLnk && c1.Raccourcis.Any(x => x.Contains("mène ailleurs")), string.Join(" ; ", c1.Raccourcis));

                // ---------- Dossiers qui ne sont pas à nous, jeu déjà rangé ----------
                Titre("Un dossier « jeu » qui n'est pas à nous ; un jeu déjà rangé ; la place");
                string destD = Path.Combine(installs, "D");
                EcrireTexte(Path.Combine(destD, "jeu", "a-l-utilisateur.txt"), "à l'utilisateur\r\n");
                string listeD = Liste(destD, true);
                ResultatInstallation d1 = Installer(options(jeuEssai, destD), CancellationToken.None);
                Verif("refusé, et rien n'y est touché ni écrit", !d1.Reussi && d1.Message.Contains("n'a pas été copié par cet assistant") && Liste(destD, true) == listeD);
                string range = Path.Combine(d, "GTA6-PC-essai", "jeu");
                CopierArbre(jeuEssai, range);
                string listeRange = Liste(range, true);
                var oR = options(range, "");
                ResultatInstallation g1 = Installer(oR, CancellationToken.None);
                JournalInstallation jR = JournalInstallation.Lire(Path.Combine(d, "GTA6-PC-essai"));
                Verif("un jeu déjà rangé dans un dossier GTA6-PC reste où il est : rien n'est recopié, rien n'y change", g1.Reussi && Chemins.Memes(g1.Destination, Path.Combine(d, "GTA6-PC-essai")) && g1.Copie.OctetsEcrits == 0 && jR != null && jR.Adopte && Liste(range, true) == listeRange,
                    g1.Destination);
                string destE = Path.Combine(installs, "E");
                InstallJeu.PlaceLibreEssai = x => 10 * Mo;
                ResultatInstallation e1 = Installer(options(jeuEssai, destE), CancellationToken.None);
                InstallJeu.PlaceLibreEssai = null;
                Verif("pas assez de place : refusé à l'étape 2, avant de créer quoi que ce soit", !e1.Reussi && e1.Etape == 2 && e1.Message.Contains("Il manque") && !Directory.Exists(destE), e1.Message);

                // ---------- Échec à l'étape 4, puis reprise ----------
                if (paquet != null)
                {
                    Titre("Échec à l'étape 4 (publication du pack modifiée), puis reprise sans recopier le jeu");
                    string faux4 = Path.Combine(d, "pack-modifie", "paquet", Version);
                    Directory.CreateDirectory(faux4);
                    byte[] m = File.ReadAllBytes(Path.Combine(paquet, Version, ManifestePublication.NomFichier));
                    m[m.Length / 2] ^= 1;
                    File.WriteAllBytes(Path.Combine(faux4, ManifestePublication.NomFichier), m);
                    File.Copy(Path.Combine(paquet, Version, ManifestePublication.NomSignature), Path.Combine(faux4, ManifestePublication.NomSignature), true);
                    string destF = Path.Combine(installs, "F");
                    var oF = options(jeuEssai, destF);
                    oF.Paquet = Path.Combine(d, "pack-modifie", "paquet");
                    ResultatInstallation f1 = Installer(oF, CancellationToken.None);
                    JournalInstallation jF = JournalInstallation.Lire(destF);
                    JournalInstallation ec = InstallUnClic.EnCours();
                    Verif("refusé à l'étape 4 avec un message clair ; étapes 1 à 3 faites ; reprise proposée", !f1.Reussi && f1.Etape == 4 && f1.Message.Contains("HNH build ne s'est pas installé") && jF != null && jF.Etat == "echec" && jF.Etapes[3] == "fait" && jF.Etapes[4] == "echec"
                        && ec != null && Chemins.Memes(ec.Destination, destF), f1.Message);
                    oF.Paquet = paquet;
                    ResultatInstallation f2 = Installer(oF, CancellationToken.None);
                    Verif("reprise avec le bon pack : le jeu n'est pas recopié, l'installation finit", f2.Reussi && f2.Copie.OctetsEcrits == 0 && f2.Copie.DejaLa == 7 && InstallUnClic.EnCours() == null, f2.Message);
                }

                // ---------- (Revue de la 1.5.3, B1) Sans pack HNH-Setup : le jeu, pas HNH build, et c'est dit ----------
                Titre("Sans pack HNH-Setup, interrupteur fermé comme dans la 1.5.3 : le jeu est installé, pas HNH build, et la fin le dit");
                if (InstallUnClic.PaquetAcote() != null) Ecrire("(un pack est à côté du programme d'essai : contrôle sauté)");
                else
                {
                    bool permisB1 = EntrePc.PermisEssai, pcNeuf = VuePrincipale.BuildPourPcNeuf;
                    EntrePc.PermisEssai = false;
                    VuePrincipale.BuildPourPcNeuf = false;     // (1.6.1) l'interrupteur fermé, comme en 1.6.0
                    try
                    {
                        string destP = Path.Combine(installs, "P");
                        ResultatInstallation rB1 = Installer(new OptionsInstallation { Choisi = jeuEssai, Destination = destP, Bureau = bureau, MenuDemarrer = menu }, CancellationToken.None);
                        string lignesB1 = string.Join(" | ", rB1.Lignes);
                        Verif("sans pack : le jeu est installé, HNH build non ; l'étape 4 et la fin le disent, sans promettre de mise à jour",
                            rB1.Reussi && !InstallUnClic.HnhBuildLa(destP) && rB1.Message.Contains("mais pas HNH build") && rB1.Message.Contains("pack HNH-Setup")
                            && lignesB1.Contains("HNH build n'est pas installé") && !lignesB1.Contains("par la mise à jour"), rB1.Message);
                        // (1.6.1) L'interrupteur ouvert : HNH build vient de GitHub juste après le jeu, sans clic de plus. Ici GitHub ne
                        // répond pas (essai sans réseau) : le jeu reste installé, et l'étape dit où HNH build reprendra.
                        VuePrincipale.BuildPourPcNeuf = true;
                        string destQ = Path.Combine(installs, "Q");
                        ResultatInstallation rQ = Installer(new OptionsInstallation { Choisi = jeuEssai, Destination = destQ, Bureau = bureau, MenuDemarrer = menu }, CancellationToken.None);
                        string lignesQ = string.Join(" | ", rQ.Lignes);
                        Verif("1.6.1, PC neuf : HNH build demandé à GitHub juste après le jeu ; GitHub injoignable : le jeu reste installé, et l'étape dit où HNH build reprendra",
                            rQ.Reussi && !InstallUnClic.HnhBuildLa(destQ) && lignesQ.Contains("HNH build n'est pas encore là") && lignesQ.Contains("Télécharger le build"), lignesQ);
                    }
                    finally { EntrePc.PermisEssai = permisB1; VuePrincipale.BuildPourPcNeuf = pcNeuf; }
                }

                // ---------- Depuis le PC qui partage (son partage, ici sur la boucle locale) ----------
                Titre("Depuis le PC qui partage : le partage du launcher (boucle locale), coupé puis repris ; une partie sur ce PC-là ; Radmin VPN, et un autre VPN");
                var wifi = new CarteReseau { Nom = "Wi-Fi", Description = "Intel(R) Wi-Fi 6 AX201" };
                wifi.Adresses.Add(new CarteReseau.Adresse { Ip = System.Net.IPAddress.Parse("192.168.1.10"), Prefixe = 24 });
                var radmin = new CarteReseau { Nom = "Radmin VPN", Description = "Famatech Radmin VPN Ethernet Adapter", Vpn = Reseaux.Radmin };
                radmin.Adresses.Add(new CarteReseau.Adresse { Ip = System.Net.IPAddress.Parse("26.5.6.7"), Prefixe = 8 });
                var zt = new CarteReseau { Nom = "ZeroTier One", Description = "ZeroTier Virtual Port", Vpn = "ZeroTier" };
                zt.Adresses.Add(new CarteReseau.Adresse { Ip = System.Net.IPAddress.Parse("10.147.17.5"), Prefixe = 24 });
                Reseaux.CartesEssai = new List<CarteReseau> { wifi, radmin, zt };
                Func<string, bool> joint = x => Reseaux.JeuJoignable(System.Net.IPAddress.Parse(x));
                Func<string, string, bool> permis = (x, loc) => Reseaux.JeuPermis(System.Net.IPAddress.Parse(x), loc == null ? null : System.Net.IPAddress.Parse(loc));
                bool cheminsJeu = joint("192.168.1.20") && joint("127.0.0.1") && joint("26.5.6.8") && !joint("192.168.2.20") && !joint("10.147.17.9") && !joint("8.8.8.8") && !joint("27.1.2.3")
                    && permis("192.168.1.20", "192.168.1.10") && permis("26.5.6.8", "26.5.6.7") && !permis("10.147.17.9", "10.147.17.5") && !permis("192.168.1.20", null) && !permis("192.168.2.20", "192.168.1.10")
                    && !permis("8.8.8.8", "192.168.1.10") && !permis("8.8.8.8", "26.5.6.7");
                Reseaux.CartesEssai = null;
                Verif("le jeu : par la carte de la maison (adresses privées de son réseau) ou par Radmin VPN ; jamais ZeroTier, un autre réseau ni Internet", cheminsJeu);

                string pcQuiPartage = Path.Combine(d, "pc-qui-partage");
                CopierArbre(jeuEssai, Path.Combine(pcQuiPartage, "jeu"));
                EcrireTexte(Path.Combine(pcQuiPartage, "outil", "notes-outil.txt"), "outil d'essai\r\n");
                // (Sur le PC qui partage, la publication signée de HNH build est rangée dans maj-hnh\publications : ici celle du pack d'essai.)
                string pubQuiPartage = Path.Combine(pcQuiPartage, MajDepot.Dossier, "publications");
                if (paquet != null) CopierArbre(paquet, pubQuiPartage);
                // (L'atelier, gh, references-copie, journal, tools, des sauvegardes : rien de cela ne doit partir.)
                foreach (string atelier in new[] { @"outil\code-chasse\src\main.rs", @"outil\equipes\carte\notes.md", @"outil\hnh-larp\bin\x.dll", @"outil\cible-vodka\a.bin",
                    @"outil\symboles\vodka.pdb", @"outil\gh\config\hosts.yml", @"references-copie\vodka-0.6.3\data\saves\partie.sav", @"journal\JOURNAL.md", @"tools\outil.rs", @"jeu\data\gros.bin.partiel" })
                    EcrireTexte(Path.Combine(pcQuiPartage, atelier), "rien de ceci ne part\r\n");
                string listeQuiPartage = Liste(pcQuiPartage, true);
                string codeQuiPartage = CodePartage.Nouveau();
                using (var partage = new ServeurPartage(pcQuiPartage, codeQuiPartage, Protocole.Octets(16), System.Net.IPAddress.Loopback, 0))
                {
                    partage.Construire(new Suivi(), CancellationToken.None);
                    partage.Demarrer();
                    string adresse = AdresseReseau.Ecrire("127.0.0.1", partage.Port);
                    string destR = Path.Combine(installs, "R");
                    Func<string, OptionsInstallation> parReseau = code => new OptionsInstallation { Choisi = adresse, Code = code, Destination = destR, Paquet = paquet, Bureau = bureau, MenuDemarrer = menu };
                    ResultatInstallation n1 = Installer(parReseau(CodePartage.Nouveau()), CancellationToken.None);
                    ResultatInstallation n2 = Installer(parReseau(null), CancellationToken.None);
                    Verif("code faux, ou pas de code : refusé à l'étape 1, rien d'écrit", !n1.Reussi && n1.Etape == 1 && n1.Message.Contains("code") && !n2.Reussi && n2.Message.Contains("code") && !Directory.Exists(destR), n1.Message + " | " + n2.Message);

                    var ctsR = new CancellationTokenSource();
                    long vuR = 0;
                    Copie.PointDeControle = (f, pos) => { if (vuR == 0 && f.EndsWith("gros.bin", StringComparison.OrdinalIgnoreCase) && pos >= 66 * Mo) { vuR = pos; ctsR.Cancel(); } };
                    ResultatInstallation n3 = Installer(parReseau(codeQuiPartage), ctsR.Token);
                    Copie.PointDeControle = null;
                    JournalInstallation jR3 = JournalInstallation.Lire(destR);
                    string brut = File.Exists(Path.Combine(destR, JournalInstallation.NomFichier)) ? File.ReadAllText(Path.Combine(destR, JournalInstallation.NomFichier), Encoding.UTF8) : "";
                    Verif("copie par le réseau coupée au milieu du gros fichier ; le code est gardé chiffré (jamais en clair) pour reprendre", n3.Annule && n3.Etape == 3 && jR3 != null && jR3.Etat == "arrete" && jR3.Genre == "reseau"
                        && jR3.CodeProtege.Length > 0 && !brut.Contains(codeQuiPartage) && CodePartage.Lire(jR3.CodeProtege) == codeQuiPartage, "arrêt à " + Hnh.Texte.Nombre(vuR) + " octets");
                    // (Reprise comme « Reprendre l'installation » : sans code, sans destination.)
                    ResultatInstallation n4 = Installer(new OptionsInstallation { Choisi = adresse, Paquet = paquet, Bureau = bureau, MenuDemarrer = menu }, CancellationToken.None);
                    List<string> ecR = Ecarts(Path.Combine(destR, "jeu"), jeuEssai);
                    JournalInstallation jR4 = JournalInstallation.Lire(destR);
                    Verif("reprise sans retaper le code : 64 Mo gardés, chaque fichier conforme (empreintes de la liste), code effacé du journal à la fin", n4.Reussi && Chemins.Memes(n4.Destination, destR) && n4.Copie.OctetsRepris == 64 * Mo
                        && ecR.Count == 0 && jR4.Etat == "fini" && jR4.CodeProtege.Length == 0, (n4.Copie != null ? Hnh.Texte.Nombre(n4.Copie.OctetsEcrits) + " octets écrits ; " : "") + Dire(ecR) + " ; " + n4.Message);
                    Verif("le dossier du PC qui partage n'a pas changé (noms, tailles, dates, empreintes)", Liste(pcQuiPartage, true) == listeQuiPartage);

                    // Une partie commence sur le PC qui partage pendant la copie : l'envoi s'arrête ; la copie attend la fin de la partie, puis reprend seule.
                    InstallJeu.AttenteSecondes = 1;
                    int attentesAvant = InstallJeu.Attentes;
                    bool lance = false;
                    Copie.PointDeControle = (f, pos) =>
                    {
                        if (lance || !f.EndsWith("gros.bin", StringComparison.OrdinalIgnoreCase) || pos < 8 * Mo) return;
                        lance = true;
                        Programmes.JeuEnCoursEssai = () => true;
                        Task.Delay(4000).ContinueWith(_ => { Programmes.JeuEnCoursEssai = () => false; });
                    };
                    string destT = Path.Combine(installs, "T");
                    var swT = Stopwatch.StartNew();
                    ResultatInstallation n6 = Installer(new OptionsInstallation { Choisi = adresse, Code = codeQuiPartage, Destination = destT, Bureau = bureau, MenuDemarrer = menu }, CancellationToken.None);
                    Copie.PointDeControle = null;
                    Programmes.JeuEnCoursEssai = () => false;
                    List<string> ecT = Ecarts(Path.Combine(destT, "jeu"), jeuEssai);
                    Verif("une partie sur le PC qui partage pendant la copie : l'envoi s'arrête, la copie attend puis reprend seule, et finit conforme", n6.Reussi && lance && InstallJeu.Attentes > attentesAvant && ecT.Count == 0 && swT.Elapsed.TotalSeconds >= 3,
                        (InstallJeu.Attentes - attentesAvant) + " attente(s), " + swT.Elapsed.TotalSeconds.ToString("0.0", Hnh.Texte.Inv) + " s ; " + Dire(ecT) + " ; " + n6.Message);

                    // Par Radmin VPN (permis sur le PC qui partage) : le jeu passe aussi ; par un VPN non permis, rien.
                    partage.Vpns = new[] { Reseaux.Radmin };
                    partage.ParEssai = ip => Reseaux.Radmin;
                    string destU = Path.Combine(installs, "U");
                    ResultatInstallation n7 = Installer(new OptionsInstallation { Choisi = adresse, Code = codeQuiPartage, Destination = destU, Bureau = bureau, MenuDemarrer = menu }, CancellationToken.None);
                    List<string> ecU = Ecarts(Path.Combine(destU, "jeu"), jeuEssai);
                    partage.ParEssai = ip => "ZeroTier";
                    ResultatInstallation n8 = Installer(new OptionsInstallation { Choisi = adresse, Code = codeQuiPartage, Destination = Path.Combine(installs, "V"), Bureau = bureau, MenuDemarrer = menu }, CancellationToken.None);
                    partage.Vpns = new string[0];
                    partage.ParEssai = ip => Reseaux.Radmin;
                    string jeuSansPermis;
                    var parVpn = new SourceReseau("127.0.0.1", partage.Port, codeQuiPartage);
                    try { using (parVpn.Ouvrir("fichiers\\jeu\\data\\moyen.bin", 0)) { } jeuSansPermis = "servi"; } catch (IOException x) { jeuSansPermis = x.Message; }
                    partage.ParEssai = null;
                    Verif("par Radmin VPN permis : le jeu passe, conforme ; par un autre VPN, ou Radmin VPN non permis : rien, refusé à l'étape 1", n7.Reussi && ecU.Count == 0 && !n8.Reussi && n8.Etape == 1 && !Directory.Exists(Path.Combine(installs, "V")) && jeuSansPermis != "servi",
                        Dire(ecU) + " | " + n8.Message + " | " + jeuSansPermis);

                    // Liste positive (revue 37, point 3.4) : seulement le jeu ; ni l'atelier, ni gh, ni le launcher, ni une copie en cours.
                    Manifeste mQuiPartage = Manifeste.Lire(new SourceReseau("127.0.0.1", partage.Port, codeQuiPartage).LireManifeste());
                    Verif("liste positive : seuls les fichiers du jeu sont partagés (ni outil, ni atelier, ni gh, ni references-copie, ni journal, ni tools, ni copie partielle, ni launcher)",
                        mQuiPartage.Fichiers.Count == 7 && mQuiPartage.Fichiers.All(f => f.Partie == "jeu" && f.Chemin.StartsWith("jeu/", StringComparison.Ordinal) && !f.Chemin.EndsWith(".partiel", StringComparison.OrdinalIgnoreCase)) && !mQuiPartage.AUnLauncher,
                        mQuiPartage.Fichiers.Count + " fichiers : " + string.Join(", ", mQuiPartage.Fichiers.Select(f => f.Chemin).Take(8)));
                    string gdT = Path.Combine(destT, "outil", "vodka", "game-dir.txt");
                    Verif("game-dir.txt écrit à la fin d'une installation par le réseau, d'après le dossier choisi (revue 37, point 3.5)",
                        File.Exists(gdT) && File.ReadAllText(gdT, Encoding.UTF8).Trim() == Path.Combine(destT, "jeu"), File.Exists(gdT) ? File.ReadAllText(gdT, Encoding.UTF8).Trim() : "absent");

                    // HNH build depuis le PC qui partage (verbes PUBLICATION et CONTENU), sans pack ni jeton GitHub.
                    Verif("HNH build pris sur le PC qui partage (publication signée, sans pack ni jeton) : VODKA en place",
                        paquet != null && n6.Lignes.Any(x => x.Contains("depuis le PC qui partage") && x.Contains("signature contrôlée")) && File.Exists(Path.Combine(destT, "outil", "vodka", "VODKA", "vodka.exe"))
                        && n7.Lignes.Any(x => x.Contains("depuis le PC qui partage")), string.Join(" | ", n6.Lignes.Where(x => x.Contains("HNH build"))));
                    if (paquet != null)
                    {
                        string destW = Path.Combine(installs, "W");
                        Directory.Move(pubQuiPartage, pubQuiPartage + "-a-part");
                        ResultatInstallation n9 = Installer(new OptionsInstallation { Choisi = adresse, Code = codeQuiPartage, Destination = destW, Bureau = bureau, MenuDemarrer = menu }, CancellationToken.None);
                        Directory.Move(pubQuiPartage + "-a-part", pubQuiPartage);
                        string manQuiPartage = Directory.GetFiles(pubQuiPartage, ManifestePublication.NomFichier, SearchOption.AllDirectories).First();
                        byte[] manOriginal = File.ReadAllBytes(manQuiPartage);
                        File.WriteAllBytes(manQuiPartage, manOriginal.Concat(new[] { (byte)' ' }).ToArray());
                        ResultatInstallation n10 = Installer(new OptionsInstallation { Choisi = adresse, Code = codeQuiPartage, Bureau = bureau, MenuDemarrer = menu }, CancellationToken.None);
                        File.WriteAllBytes(manQuiPartage, manOriginal);
                        ResultatInstallation n11 = Installer(new OptionsInstallation { Choisi = adresse, Code = codeQuiPartage, Bureau = bureau, MenuDemarrer = menu }, CancellationToken.None);
                        string contenuFaux;
                        try { using (new SourceReseau("127.0.0.1", partage.Port, codeQuiPartage).Contenu(Path.GetFileName(Path.GetDirectoryName(manQuiPartage)), new string('a', 64), 0)) { } contenuFaux = "servi"; } catch (IOException x) { contenuFaux = x.Message; }
                        Verif("pas de publication sur le PC qui partage : refus clair à l'étape 4, le jeu copié est gardé ; publication modifiée : signature refusée ; remise en état : « Réessayer » finit sans recopier le jeu",
                            !n9.Reussi && n9.Etape == 4 && n9.Message.Contains("pas encore HNH build") && !n10.Reussi && n10.Etape == 4 && n10.Message.Contains("refusée")
                            && n11.Reussi && n11.Copie != null && n11.Copie.OctetsEcrits == 0 && File.Exists(Path.Combine(destW, "outil", "vodka", "VODKA", "vodka.exe")),
                            n9.Message + " | " + n10.Message + " | " + n11.Message);
                        Verif("un contenu que la publication ne nomme pas n'est jamais servi ; les publications ne sont pas dans la liste partagée", contenuFaux != "servi"
                            && !new SourceReseau("127.0.0.1", partage.Port, codeQuiPartage).LireManifeste().Contains("publications"), contenuFaux);
                    }
                }

                // ---------- Le partage ne suit ni les jonctions ni les liens sous jeu\ (revue A, m3) ----------
                Titre("Partage : une jonction sous jeu\\ n'est ni suivie ni partagée (revue A, m3)");
                {
                    string rm3 = Path.Combine(d, "partage-liens"), jeuM3 = Path.Combine(rm3, "jeu"), dehors = Path.Combine(rm3, "dehors");
                    Directory.CreateDirectory(Path.Combine(jeuM3, "data"));
                    Directory.CreateDirectory(dehors);
                    File.WriteAllText(Path.Combine(jeuM3, "MicrosoftGame.Config"), "<Game configVersion=\"1\"></Game>", new UTF8Encoding(false));
                    Remplir(Path.Combine(jeuM3, "data", "a.bin"), 4096, 31);
                    File.WriteAllText(Path.Combine(dehors, "secret-hors-du-jeu.txt"), "ne doit jamais partir", new UTF8Encoding(false));
                    string versDehors = Path.Combine(jeuM3, "vers-dehors"), boucle = Path.Combine(jeuM3, "data", "boucle");
                    try
                    {
                        string jonctionDehors = Jonction(versDehors, dehors), jonctionBoucle = Jonction(boucle, jeuM3);
                        if (Verif("deux jonctions faites (mklink /J, sans droits d'administrateur) : vers un dossier hors du jeu, et une boucle vers jeu\\", jonctionDehors == null && jonctionBoucle == null, (jonctionDehors ?? "") + " " + (jonctionBoucle ?? "")))
                        {
                            var ignores = new List<string>();
                            List<Installation.Entree> lm3 = ServeurPartage.ListeDuJeu(rm3, CancellationToken.None, ignores);
                            string noms = string.Join(", ", lm3.Select(x => x.Rel));
                            Verif("la liste ne garde que les vrais fichiers du jeu", lm3.Count == 2 && lm3.Any(x => x.Rel == "jeu/MicrosoftGame.Config") && lm3.Any(x => x.Rel == "jeu/data/a.bin"), noms);
                            Verif("rien de ce qui est derrière une jonction (ni le fichier de dehors, ni la boucle)", !lm3.Any(x => x.Rel.Contains("secret") || x.Rel.Contains("vers-dehors") || x.Rel.Contains("boucle")), noms);
                            Verif("les deux jonctions sont sautées et nommées", ignores.Count == 2 && ignores.Contains("jeu/vers-dehors/") && ignores.Contains("jeu/data/boucle/"), string.Join(" ; ", ignores));
                        }
                    }
                    finally
                    {
                        // (Une jonction s'enlève seule, sans toucher à sa cible : Directory.Delete non récursif. Jamais
                        // de suppression récursive dessus : elle suivrait la jonction. Les cibles sont dans le dossier d'essai.)
                        foreach (string lienM3 in new[] { boucle, versDehors })
                        {
                            try { if ((File.GetAttributes(lienM3) & FileAttributes.ReparsePoint) != 0) Directory.Delete(lienM3, false); }
                            catch (FileNotFoundException) { }
                            catch (DirectoryNotFoundException) { }
                        }
                    }
                    Verif("jonctions enlevées, leurs cibles intactes", !Directory.Exists(versDehors) && !Directory.Exists(boucle) && File.Exists(Path.Combine(dehors, "secret-hors-du-jeu.txt")) && File.Exists(Path.Combine(jeuM3, "data", "a.bin")));
                }

                // ---------- Refus : jeu lancé, installation déjà en cours ----------
                Titre("Refus : le jeu tourne ; une autre installation est en cours");
                Programmes.JeuEnCoursEssai = () => true;
                ResultatInstallation j1 = Installer(options(jeuEssai, Path.Combine(installs, "G")), CancellationToken.None);
                Programmes.JeuEnCoursEssai = () => false;
                Verif("le jeu tourne : refusé à l'étape 1, rien d'écrit", !j1.Reussi && j1.Etape == 1 && j1.Message.Contains("Le jeu tourne") && !Directory.Exists(Path.Combine(installs, "G")), j1.Message);
                ResultatInstallation k1;
                using (var verrou = new Mutex(false, InstallUnClic.Verrou))
                {
                    verrou.WaitOne();
                    k1 = Task.Run(() => InstallUnClic.Installer(options(jeuEssai, Path.Combine(installs, "H")), null, new Suivi(), CancellationToken.None)).Result;
                    verrou.ReleaseMutex();
                }
                Verif("une seconde installation en même temps est refusée", !k1.Reussi && k1.Message.Contains("déjà en cours") && !Directory.Exists(Path.Combine(installs, "H")), k1.Message);

                // ---------- Le jeu de ce PC, lu seulement ----------
                if (jeuReel.Length > 0 && Directory.Exists(jeuReel))
                {
                    Titre("Le jeu de ce PC (étape 1 seulement, lecture seule)");
                    SourceJeu sr = InstallJeu.Examiner(jeuReel, CancellationToken.None);
                    Verif("reconnu : version, programme, fichiers", sr.Version == "1.0.2.1" && sr.Executable == "game_scarlett_master.exe" && sr.Fichiers.Count > 100, sr.Phrase);
                    Ecrire("      place qu'il faudrait : " + Hnh.Texte.Taille(InstallJeu.Besoin(sr, 0, InstallUnClic.CoucheParDefaut)));
                    string logoReel = Path.Combine(jeuReel, IconesJeu.Logo);
                    if (File.Exists(logoReel))
                    {
                        string shaReel = Sha(logoReel);
                        DateTime dateReel = File.GetLastWriteTimeUtc(logoReel);
                        string sortieReel = Path.Combine(d, "icones-depuis-le-vrai-logo");
                        bool okReel;
                        string phraseReel = IconesJeu.Fabriquer(logoReel, sortieReel, out okReel);
                        Verif("icônes faites depuis le vrai logo du jeu, dans le dossier d'essai (le logo est lu seulement, jamais modifié)",
                            okReel && Ico(Path.Combine(sortieReel, IconesJeu.Jeu)) == "ok" && Ico(Path.Combine(sortieReel, IconesJeu.Launcher)) == "ok" && Sha(logoReel) == shaReel && File.GetLastWriteTimeUtc(logoReel) == dateReel,
                            phraseReel + " ; " + new FileInfo(Path.Combine(sortieReel, IconesJeu.Jeu)).Length + " et " + new FileInfo(Path.Combine(sortieReel, IconesJeu.Launcher)).Length + " octets");
                    }
                }
            }
            catch (Exception e)
            {
                Verif("essais menés jusqu'au bout", false, e.ToString());
            }
            finally
            {
                Copie.PointDeControle = null;
                InstallJeu.PointDeControle = null;
                InstallJeu.LecteursEssai = null;
                InstallJeu.PlaceLibreEssai = null;
                InstallUnClic.ReleaseNetEssai = null;
                InstallUnClic.RuntimeVcEssai = null;
                InstallUnClic.ReglagesDeDepart = null;
                Reseaux.CartesEssai = null;
                InstallJeu.FormatEssai = null;
                InstallUnClic.MaterielEssai = null;
                InstallJeu.AttenteSecondes = 20;
                Hnh.Tar.ExeEssai = null;
                Signatures.ClesEssai = null;
                Programmes.JeuEnCoursEssai = () => false;
                if (cle != null) cle.Dispose();
            }

            Titre("Rien n'a changé hors du dossier d'essai");
            Verif("le jeu de ce PC, notre build, le vrai bureau et le vrai menu Démarrer : comme avant", horsEssai() == avant, "jeu " + (jeuReel.Length > 0 ? "lu" : "non donné") + ", build " + (vodkaReel.Length > 0 ? "lu" : "non donné"));
            bool cleWindowsApres = false;
            try { cleWindowsApres = CngKey.Exists(Signatures.NomCleWindows); } catch { }
            Verif("aucune clé de signature créée dans Windows", cleWindowsApres == cleWindowsAvant, cleWindowsAvant ? "la clé HNH-Publication existait déjà : non touchée" : "aucune");
            Ecrire("");
            Ecrire("Bilan : " + reussis + " réussi(s), " + echecs + " échec(s), en " + chrono.Elapsed.TotalSeconds.ToString("0.0", Hnh.Texte.Inv) + " s.");
            return echecs;
        }
    }
}
