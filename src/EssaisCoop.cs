// HNH Launcher 1.8.0 : les essais du coop à 4 joueurs (--essai-coop <dossier>), du code de sortie « carte graphique
// perdue » et de « Rassembler les journaux ». Sans réseau ; rien n'est lancé (ni le jeu, ni larp, ni VODKA, ni le mod) ;
// tout ce qui est écrit l'est dans le dossier d'essai. Les archives d'essai sont fabriquées ici : aucun programme factice
// (les fichiers relus du pack d'essai sont des données, « .dat »). Avec --archives-coop <dossier> (les vraies archives,
// lues seulement) : la préparation de la publication et une installation complète, dans --travail-lourd (sur D:).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Hnh
{
    static class EssaisCoop
    {
        static readonly StringBuilder sortie = new StringBuilder();
        static int reussis, echecs;
        static string fichierResultat;

        static void Ecrire(string ligne)
        {
            sortie.AppendLine(ligne);
            Journal.Info("ESSAI-COOP " + ligne);
            try { File.WriteAllText(fichierResultat, sortie.ToString(), new UTF8Encoding(true)); } catch { }
        }

        static void Titre(string t) { Ecrire(""); Ecrire("== " + t + " =="); }

        static bool Verif(string nom, bool bon, string detail = "")
        {
            if (bon) reussis++; else echecs++;
            Ecrire((bon ? "OK    " : "ECHEC ") + nom + (string.IsNullOrEmpty(detail) ? "" : " : " + detail));
            return bon;
        }

        static byte[] Alea(int taille, int graine) { var t = new byte[taille]; new Random(graine).NextBytes(t); return t; }
        static byte[] Utf(string s) { return new UTF8Encoding(false).GetBytes(s); }
        static KeyValuePair<string, byte[]> E(string nom, byte[] contenu) { return new KeyValuePair<string, byte[]>(nom, contenu); }
        static string Sha(string f) { return Hachage.Fichier(f, null, CancellationToken.None); }
        static string Lu(string f) { return File.Exists(f) ? File.ReadAllText(f, Encoding.UTF8) : "(absent)"; }

        // Un zip d'essai. Contenu null : une entrée de dossier. « lien » : cette entrée est marquée lien symbolique.
        static void Zip(string fichier, IEnumerable<KeyValuePair<string, byte[]>> entrees, string lien = null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            using (var z = new ZipArchive(new FileStream(fichier, FileMode.Create), ZipArchiveMode.Create))
                foreach (KeyValuePair<string, byte[]> e in entrees)
                {
                    ZipArchiveEntry x = z.CreateEntry(e.Key, CompressionLevel.Fastest);
                    if (e.Key == lien) x.ExternalAttributes = unchecked((int)0xA1FF0000);
                    if (e.Value != null) using (Stream s = x.Open()) s.Write(e.Value, 0, e.Value.Length);
                }
        }

        sealed class Pack
        {
            public string Dossier, ZipBase, ZipMod;
            public ManifesteCoop M;
            public ArchiveCoop Base { get { return M.De(ArchiveCoop.Base); } }
            public ArchiveCoop Mod { get { return M.De(ArchiveCoop.Mod); } }
        }

        const string Bat = "2b-Optional-Defender-Exclusion-RunAsAdmin.bat";

        static List<KeyValuePair<string, byte[]>> EntreesBase(int graine)
        {
            return new List<KeyValuePair<string, byte[]>>
            {
                E("Larp/", null), E("Larp/options.ini", Utf("frame_rate=60\r\n# base\r\n")), E("Larp/bin/coeur.dat", Alea(200000, graine + 2)), E("Larp/README.txt", Utf("base")),
                E("Larp/" + Bat, Utf("rem jamais sorti\r\n")), E("Larp/docs/note-DEFENDER.txt", Utf("jamais sorti")), E("Larp/saute-moi.txt", Utf("jamais sorti")),
                E("Larp/bin/shader-replace/a.dxil", Alea(5000, graine + 3))
            };
        }

        static ArchiveCoop Decrire(string role, string fichier)
        {
            return new ArchiveCoop { Role = role, Nom = Path.GetFileName(fichier), Taille = new FileInfo(fichier).Length, Sha256 = Sha(fichier) };
        }

        // Un petit pack : une « base » rangée sous Larp/ (avec le script d'exclusion de Defender et deux autres fichiers à
        // ne jamais sortir) et un « mod » qui se pose par-dessus.
        static Pack FairePack(string dossier, int graine)
        {
            var p = new Pack { Dossier = dossier, ZipBase = Path.Combine(dossier, "larp-essai-FULL.zip"), ZipMod = Path.Combine(dossier, "mod-essai-Windows-x64.zip") };
            byte[] script = Utf("# essai du launcher : ce script ne fait rien\r\n"), coeur = Alea(300000, graine), autre = Alea(70000, graine + 1);
            Zip(p.ZipBase, EntreesBase(graine));
            Zip(p.ZipMod, new[] { E("scripts/launch-coop.ps1", script), E("bin/coop-essai.dat", coeur), E("runtime/shvi/essai.dat", autre), E("runtime/shvi/plugins/extension-essai.dat", autre),
                E("CONTROLS.md", Utf("# Controls\r\n")), E("README.txt", Utf("mod")), E("options.ini", Utf("frame_rate = 30\r\nstream_budget = 1 --autre-option\r\n")) });
            p.M = new ManifesteCoop { Mod = "4PlayersCoop", VersionMod = "9.9.9", Auteur = "essai", Licence = "GPL-3.0-or-later", Base = "LarpCity 1.2.4" };
            ArchiveCoop b = Decrire(ArchiveCoop.Base, p.ZipBase);
            b.Prefixe = "Larp/";
            b.Sauter.Add(Bat);
            b.Sauter.Add("saute-moi.txt");
            ArchiveCoop m = Decrire(ArchiveCoop.Mod, p.ZipMod);
            m.Release = true;
            m.Adresse = ManifesteCoop.OrigineMod + "v9.9.9/" + m.Nom;
            p.M.Archives.Add(b);
            p.M.Archives.Add(m);
            p.M.Verifies.Add(new FichierCoop { Chemin = "scripts/launch-coop.ps1", Taille = script.Length, Sha256 = Hachage.Octets(script) });
            p.M.Verifies.Add(new FichierCoop { Chemin = "bin/coop-essai.dat", Taille = coeur.Length, Sha256 = Hachage.Octets(coeur) });
            p.M.Verifies.Add(new FichierCoop { Chemin = "runtime/shvi/essai.dat", Taille = autre.Length, Sha256 = Hachage.Octets(autre) });
            p.M.Verifies.Add(new FichierCoop { Chemin = "runtime/shvi/plugins/extension-essai.dat", Taille = autre.Length, Sha256 = Hachage.Octets(autre) });
            return p;
        }

        static OptionsCoop Options(string racine, Pack p, params string[] dossiers)
        {
            Directory.CreateDirectory(racine);
            return new OptionsCoop { Racine = racine, Manifeste = p.M, DossiersLocaux = dossiers.ToList() };
        }

        static string Coop1(string racine) { return Coop.DossierDe(racine); }

        sealed class SourceEssai : ISourceDepot
        {
            public byte[] Manifeste, Signature;
            public Exception Erreur;
            public string Description { get { return "essai"; } }
            public PublicationDistante Derniere(CancellationToken arret) { if (Erreur != null) throw Erreur; return new PublicationDistante { Nom = "essai", Manifeste = Manifeste, Signature = Signature }; }
            public Stream Ouvrir(PublicationDistante p, string sha256, long position, CancellationToken arret) { throw new RefusHttp(404, "absent"); }
        }

        public static int Lancer(string d, Arguments a)
        {
            fichierResultat = Path.Combine(d, "essai-coop-resultat.txt");
            var chrono = Stopwatch.StartNew();
            Programmes.JeuEnCoursEssai = () => false;
            Ecrire("Essais du coop, " + Appli.Nom + " " + Appli.VersionTexte + ", dans " + d + " ; données = " + Chemins.DonneesAppli);
            List<CleConfiance> clesAvant = Signatures.ClesEssai;
            string minimumAvant = ManifesteCoop.LauncherMinimumEssai;
            ECDsaCng cleA = null, cleB = null;
            try
            {
                // Le launcher que compile essais.ps1 porte la version 1.1.0 : la liste du coop d'une release d'essai demande alors
                // cette version-là. Lancé sur le launcher compilé en 1.8.0 ou plus, cet essai garde la vraie valeur.
                if (Appli.Comparer(Appli.VersionTexte, ManifesteCoop.LauncherMinimumVrai) < 0)
                {
                    ManifesteCoop.LauncherMinimumEssai = Appli.VersionTexte;
                    Ecrire("(launcher d'essai " + Appli.VersionTexte + " : « launcher_minimum » d'essai " + Appli.VersionTexte + " dans les listes de cet essai ; la vraie valeur est " + ManifesteCoop.LauncherMinimumVrai + ")");
                }
                else Verif("la liste du coop d'une release demande le launcher " + ManifesteCoop.LauncherMinimumVrai + " (la vraie valeur, sans valeur d'essai)",
                    ManifesteCoop.LauncherMinimumEssai == null && ManifesteCoop.ParDefaut().LauncherMinimum == "1.8.0", ManifesteCoop.ParDefaut().LauncherMinimum);
                cleA = new ECDsaCng(256);
                cleB = new ECDsaCng(256);
                Signatures.ClesEssai = Signatures.LireCles(Signatures.EcrireCle("essai-a", cleA.Key.Export(CngKeyBlobFormat.EccPublicBlob)) + "\r\n");
                CheminsSurs();
                Liste(cleA, cleB);
                Pack p = FairePack(Path.Combine(d, "telechargements"), 11);
                Installation(d, p);
                Sources(d, p);
                Piegees(d);
                Relus(d, p, cleA);
                Lancement(d, p);
                Sauvegardes(d, p);
                Garde();
                CartePerdue(d);
                Journaux(d);
                string archives = a.Valeur("archives-coop");
                if (archives.Length > 0 && Directory.Exists(archives)) Reel(d, archives, a.Valeur("travail-lourd"), a.Valeur("modele"), cleA, a.A("garder"));
                else Ecrire("(les vraies archives ne sont pas données par --archives-coop : la préparation de la publication et l'installation complète ne sont pas essayées)");
            }
            catch (Exception e) { Verif("les essais du coop vont au bout", false, e.ToString()); }
            finally
            {
                Signatures.ClesEssai = clesAvant;
                ManifesteCoop.LauncherMinimumEssai = minimumAvant;
                if (cleA != null) cleA.Dispose();
                if (cleB != null) cleB.Dispose();
            }
            Ecrire("");
            Ecrire("BILAN : " + reussis + " contrôle(s) bon(s), " + echecs + " en échec, en " + chrono.Elapsed.TotalSeconds.ToString("0.0", Texte.Inv) + " s.");
            return echecs;
        }

        // ---------- Les noms d'entrée d'archive ----------

        static void CheminsSurs()
        {
            Titre("Les chemins d'une archive : jamais hors du dossier");
            Verif("un nom ordinaire est gardé (séparateurs de Windows), un dossier aussi", Coop.CheminEntree("a/b c/d.txt") == @"a\b c\d.txt" && Coop.CheminEntree("Larp/") == "Larp" && Coop.CheminEntree("bin/shader-replace/heap-2097152/x.dxil") != null);
            string[] pieges = { "../x.txt", "a/../x.txt", "a/../../x.txt", "/abs.txt", "C:/x.txt", "a\\b.txt", "..\\x.txt", "a//b.txt", "./a.txt", "a/.", "CON", "a/nul.txt", "a/COM1.log", "a/b.", "a/ b", "a/b ", "a/b\u0001.txt", "a/b?.txt", "a/b|c", "", "a:b" };
            List<string> passes = pieges.Where(x => Coop.CheminEntree(x) != null).ToList();
            Verif("les " + pieges.Length + " noms piégés sont refusés (« .. », chemin absolu, lecteur, barre inverse, nom vide, « . », nom réservé, point ou blanc final, caractère interdit)", passes.Count == 0, string.Join(" | ", passes));
            Verif("le script d'exclusion de Defender et tout fichier « defender » ne sortent jamais ; les noms de la liste non plus",
                Coop.ASauter(Bat, null) && Coop.ASauter("Note-Defender.txt", null) && !Coop.ASauter("README.txt", null) && Coop.ASauter("x.txt", new ArchiveCoop { Sauter = new List<string> { "X.TXT" } }));
        }

        // ---------- La liste du pack ----------

        static void Liste(ECDsaCng cleA, ECDsaCng cleB)
        {
            Titre("La liste du pack : celle du launcher (la seule qui compte) ; ce qu'une release peut y ajouter ; les refus");
            ManifesteCoop m = ManifesteCoop.ParDefaut();
            ArchiveCoop b = m.De(ArchiveCoop.Base), mod = m.De(ArchiveCoop.Mod), src = m.De(ArchiveCoop.Source);
            Verif("la liste du launcher : LarpCity 1.2.4 sans adresse ni release (fichier local seulement), le mod et sa source à l'adresse de la release 1.1.0 de leur auteur",
                b.Nom == "larp-v1.2.4-windows-FULL.zip" && b.Taille == 133985603 && b.Sha256.StartsWith("fedad17e", StringComparison.Ordinal) && b.Adresse == "" && !b.Release && b.Prefixe == "Larp/"
                && mod.Taille == 8591389 && mod.Sha256.StartsWith("d0de64e4", StringComparison.Ordinal) && mod.Adresse == "https://github.com/vyksav/4PlayersCoop/releases/download/v1.1.0/4PlayersCoop-v1.1.0-Windows-x64.zip" && !mod.Release
                && src.Taille == 47670757 && src.Sha256.StartsWith("ec066c88", StringComparison.Ordinal) && src.Adresse == "https://github.com/vyksav/4PlayersCoop/releases/download/v1.1.0/4PlayersCoop-v1.1.0-Corresponding-Source.zip" && m.DuLauncher);
            Verif("ses empreintes (revue de sécurité, C1) : 7 fichiers du mod (ses 3 programmes, son script, Play-Coop.cmd, PROVENANCE.json, SHA256SUMS.txt) et les 11 bibliothèques de bin\\",
                m.Verifies.Count == 7 && m.Bibliotheques.Count == 11 && m.Verifies.Concat(m.Bibliotheques).All(f => f.Sha256.Length == 64 && f.Taille > 0 && Coop.CheminEntree(f.Chemin) != null)
                && m.Verifies.Any(f => f.Chemin == "bin/larp-coop.exe" && f.Taille == 17783296 && f.Sha256.StartsWith("536408f8", StringComparison.Ordinal)) && m.Verifies.Any(f => f.Chemin == Coop.ScriptZip && f.Sha256.StartsWith("c8c46090", StringComparison.Ordinal))
                && m.Verifies.Any(f => f.Chemin == "SHA256SUMS.txt" && f.Sha256.StartsWith("c129edb4", StringComparison.Ordinal)) && m.Bibliotheques.All(f => f.Chemin.StartsWith("bin/", StringComparison.Ordinal) && f.Chemin.EndsWith(".dll", StringComparison.Ordinal))
                && m.Verifies.Concat(m.Bibliotheques).Select(f => f.Chemin.ToLowerInvariant()).Distinct().Count() == 18);
            string[] scripts = { Bat, "configure.cmd", "configure.ps1", "launch.ps1", "series-s.cmd", "series-x.cmd", "update-from-old-folder.cmd", "update-from-old-folder.ps1" };
            Verif("jamais sortis de LarpCity : le script d'exclusion de Defender et ses 7 scripts (configure, launch, series-s, series-x, update-from-old-folder) ; le script du mod, lui, n'est pas sauté",
                scripts.All(x => Coop.ASauter(x, b)) && b.Sauter.Count == 8 && !Coop.ASauter("launch-coop.ps1", b) && !Coop.ASauter("larp.exe", b) && !Coop.ASauter("Play-Coop.cmd", mod));
            byte[] octets = m.Ecrire();
            ManifesteCoop r = ManifesteCoop.Lire(octets);
            Verif("la liste d'une release, écrite puis relue : les mêmes archives (rôle, nom, taille, SHA-256) ; ni adresse, ni empreinte de programme dedans", r.Archives.Count == 3 && m.MemePack(r) && r.MemePack(m) && r.Verifies.Count == 0 && r.Archives.All(x => x.Adresse == "" && !x.Release)
                && !Encoding.UTF8.GetString(octets).Contains("http") && !Encoding.UTF8.GetString(octets).Contains("536408f8"));
            string t = Encoding.UTF8.GetString(octets);
            Verif("un champ inconnu (d'une version future) est ignoré", ManifesteCoop.Lire(Utf(t.Replace("\"produit\"", "\"futur\": { \"x\": 1 },\r\n  \"produit\""))).Archives.Count == 3);
            var refus = new List<string>();
            int essayees = 0;
            Action<string, string> doitRefuser = (quoi, texte) =>
            {
                essayees++;
                if (texte == t) { refus.Add(quoi + " (l'essai n'a rien changé au texte)"); return; }
                try { ManifesteCoop.Lire(Utf(texte)); refus.Add(quoi); }
                catch (InvalidDataException) { }
            };
            doitRefuser("texte qui n'est pas du JSON", "pas du json");
            doitRefuser("autre produit", t.Replace("\"hnh-coop\"", "\"hnh-publication\""));
            doitRefuser("autre pack", t.Replace("\"coop-4joueurs\"", "\"autre\""));
            doitRefuser("format 2", t.Replace("\"format\": 1", "\"format\": 2"));
            doitRefuser("nom d'archive avec un chemin", t.Replace("larp-v1.2.4-windows-FULL.zip", "../larp.zip"));
            doitRefuser("nom d'archive qui n'est pas un zip", t.Replace("larp-v1.2.4-windows-FULL.zip", "larp.exe"));
            doitRefuser("empreinte en majuscules", t.Replace(b.Sha256, b.Sha256.ToUpperInvariant()));
            doitRefuser("taille nulle", t.Replace("133985603", "0"));
            doitRefuser("rôle inconnu", t.Replace("\"role\": \"source\"", "\"role\": \"autre\""));
            doitRefuser("deux archives « base »", t.Replace("\"role\": \"source\"", "\"role\": \"base\""));
            doitRefuser("pas d'archive « mod »", t.Replace("\"role\": \"mod\"", "\"role\": \"source\"").Replace("\"role\": \"source\",\r\n      \"nom\": \"4PlayersCoop-v1.1.0-Corresponding", "\"role\": \"autre\",\r\n      \"nom\": \"4PlayersCoop-v1.1.0-Corresponding"));
            doitRefuser("archive en double", t.Replace("4PlayersCoop-v1.1.0-Corresponding-Source.zip", "4PlayersCoop-v1.1.0-Windows-x64.zip"));
            Verif("les " + essayees + " listes douteuses sont refusées en entier (produit, pack, format, nom, empreinte, taille, rôle, doublon)", refus.Count == 0 && essayees == 12, string.Join(" | ", refus));
            Verif("adresses : seule la release du mod chez son auteur est admise, en https, sans paramètre",
                ManifesteCoop.RefusAdresse("") == null && ManifesteCoop.RefusAdresse(mod.Adresse) == null && ManifesteCoop.RefusAdresse("https://github.com/larpcity/larp/releases/download/v1.2.4/larp-v1.2.4-windows-FULL.zip") != null
                && ManifesteCoop.RefusAdresse(mod.Adresse + "?x=1") != null && ManifesteCoop.RefusAdresse("https://exemple.org/x.zip") != null && ManifesteCoop.RefusAdresse(mod.Adresse.Replace("https://", "https://u:p@")) != null
                && ManifesteCoop.RefusAdresse(mod.Adresse.Replace("https://", "http://")) != null && ManifesteCoop.RefusAdresse(ManifesteCoop.OrigineMod + "v1.1.0/%2e%2e/x.zip") != null && ManifesteCoop.RefusAdresse(ManifesteCoop.OrigineMod + "v1.1.0/../x.zip") != null);

            // La release : sans liste du coop (la forme « sans archive tierce », ou GitHub injoignable), avec une liste signée, puis les refus.
            PublicationDistante pub;
            string pourquoi;
            var s = new SourceEssai { Erreur = new RefusHttp(404, "pas de fichier " + Coop.NomManifeste) };
            Verif("release sans liste du coop (la forme « sans archive tierce ») : la liste du launcher sert seule", Coop.LireRelease(s, CancellationToken.None, out pub, out pourquoi) == null && pub == null && pourquoi.Length > 0, pourquoi);
            s = new SourceEssai { Erreur = new DepotInjoignable("GitHub ne répond pas") };
            Verif("GitHub injoignable : la liste du launcher sert seule, rien ne bloque", Coop.LireRelease(s, CancellationToken.None, out pub, out pourquoi) == null && pourquoi.Contains("GitHub ne répond pas"), pourquoi);
            ManifesteCoop avec = ManifesteCoop.ParDefaut();
            avec.De(ArchiveCoop.Mod).Release = avec.De(ArchiveCoop.Source).Release = true;
            byte[] signee = avec.Ecrire();
            s = new SourceEssai { Manifeste = signee, Signature = Signatures.Signer(signee, cleA) };
            ManifesteCoop lue = Coop.LireRelease(s, CancellationToken.None, out pub, out pourquoi);
            Verif("release avec une liste signée par nous (la forme « avec archives ») : le mod et sa source y sont pris ; LarpCity non ; les empreintes restent celles du launcher",
                lue != null && pub != null && lue.ReleaseLue && lue.DuLauncher && lue.De(ArchiveCoop.Mod).Release && lue.De(ArchiveCoop.Source).Release && !lue.De(ArchiveCoop.Base).Release
                && lue.Verifies.Count == 7 && lue.Bibliotheques.Count == 11 && lue.De(ArchiveCoop.Base).Prefixe == "Larp/" && lue.De(ArchiveCoop.Base).Sauter.Count == 8, pourquoi);
            s = new SourceEssai { Manifeste = signee, Signature = Signatures.Signer(signee, cleB) };
            Verif("liste signée par une autre clé : refusée", Coop.LireRelease(s, CancellationToken.None, out pub, out pourquoi) == null && pourquoi.Contains("refusée"), pourquoi);
            byte[] changee = Utf(Encoding.UTF8.GetString(signee).Replace("133985603", "133985604"));
            s = new SourceEssai { Manifeste = changee, Signature = Signatures.Signer(signee, cleA) };
            Verif("liste changée après sa signature : refusée", Coop.LireRelease(s, CancellationToken.None, out pub, out pourquoi) == null, pourquoi);
            byte[] future = Utf(Encoding.UTF8.GetString(signee).Replace("\"launcher_minimum\": \"" + ManifesteCoop.ParDefaut().LauncherMinimum + "\"", "\"launcher_minimum\": \"9.9.9\""));
            s = new SourceEssai { Manifeste = future, Signature = Signatures.Signer(future, cleA) };
            Verif("liste qui demande un launcher plus récent : celle du launcher sert seule", !future.SequenceEqual(signee) && Coop.LireRelease(s, CancellationToken.None, out pub, out pourquoi) == null && pourquoi.Contains("9.9.9"), pourquoi);
            // Une release, même signée par nous, ne fait jamais accepter une autre version du mod ni une autre empreinte.
            byte[] autreVersion = Utf(Encoding.UTF8.GetString(signee).Replace("\"version_mod\": \"1.1.0\"", "\"version_mod\": \"1.2.0\""));
            s = new SourceEssai { Manifeste = autreVersion, Signature = Signatures.Signer(autreVersion, cleA) };
            bool refusVersion = !autreVersion.SequenceEqual(signee) && Coop.LireRelease(s, CancellationToken.None, out pub, out pourquoi) == null && pourquoi.Contains("autre pack");
            byte[] autreEmpreinte = Utf(Encoding.UTF8.GetString(signee).Replace(mod.Sha256, new string('b', 64)));
            s = new SourceEssai { Manifeste = autreEmpreinte, Signature = Signatures.Signer(autreEmpreinte, cleA) };
            bool refusEmpreinte = !autreEmpreinte.SequenceEqual(signee) && Coop.LireRelease(s, CancellationToken.None, out pub, out pourquoi) == null && pourquoi.Contains("autre pack");
            byte[] autreTaille = Utf(Encoding.UTF8.GetString(signee).Replace("8591389", "8591390"));
            s = new SourceEssai { Manifeste = autreTaille, Signature = Signatures.Signer(autreTaille, cleA) };
            Verif("une liste de release signée par nous, mais d'une autre version du mod, d'une autre empreinte ou d'une autre taille : elle ne sert pas (une seule version acceptée, celle du launcher)",
                refusVersion && refusEmpreinte && !autreTaille.SequenceEqual(signee) && Coop.LireRelease(s, CancellationToken.None, out pub, out pourquoi) == null && pourquoi.Contains("autre pack"), pourquoi);
        }

        // ---------- L'installation depuis des fichiers déjà sur le PC ----------

        static void Installation(string d, Pack p)
        {
            Titre("Installation depuis des fichiers déjà sur le PC (aucun réseau)");
            string racine = Path.Combine(d, "pc1"), c = Coop1(racine);
            string shaBase = Sha(p.ZipBase), shaMod = Sha(p.ZipMod);
            ResultatCoop r = Coop.Installer(Options(racine, p, p.Dossier), null, CancellationToken.None);
            Verif("installé : les deux archives trouvées par leur nom, vérifiées, extraites", r.Reussi && r.Dossier == c && r.Manquantes.Count == 0, r.Message + " | " + string.Join(" | ", r.Lignes));
            Verif("le dossier « Larp/ » de la base est retiré ; le mod est posé par-dessus (son README.txt remplace celui de la base)",
                File.Exists(Path.Combine(c, @"bin\coeur.dat")) && File.Exists(Path.Combine(c, @"bin\shader-replace\a.dxil")) && Lu(Path.Combine(c, "README.txt")) == "mod" && !Directory.Exists(Path.Combine(c, "Larp"))
                && File.Exists(Path.Combine(c, Coop.Script)) && File.Exists(Path.Combine(c, @"bin\coop-essai.dat")) && File.Exists(Path.Combine(c, "CONTROLS.md")), Lu(Path.Combine(c, "README.txt")));
            Verif("options.ini est celui du launcher (valeurs connues : frame_rate = 60, stream_budget = default), pas celui des archives (dont une valeur ajouterait une option à la ligne de commande du jeu)",
                File.ReadAllBytes(Path.Combine(c, Coop.NomOptions)).SequenceEqual(Encoding.ASCII.GetBytes(Coop.TexteOptions)) && Coop.TexteOptions.Contains("frame_rate = 60\r\n") && Coop.TexteOptions.Contains("stream_budget = default\r\n") && !Lu(Path.Combine(c, Coop.NomOptions)).Contains("--"), Lu(Path.Combine(c, Coop.NomOptions)));
            List<string> interdits = Directory.Exists(c) ? Directory.EnumerateFiles(c, "*", SearchOption.AllDirectories).Where(f => f.IndexOf("defender", StringComparison.OrdinalIgnoreCase) >= 0 || f.EndsWith(".bat", StringComparison.OrdinalIgnoreCase) || f.EndsWith("saute-moi.txt", StringComparison.OrdinalIgnoreCase)).ToList() : new List<string> { "(pas de dossier)" };
            Verif("jamais sortis : le script d'exclusion de Defender, l'autre fichier « defender », le nom donné par la liste (3 fichiers sautés, dits)", interdits.Count == 0 && r.Sautes.Count == 3, string.Join(" | ", interdits) + " ; sautés : " + string.Join(", ", r.Sautes));
            Verif("la marque du launcher est posée ; aucun dossier de travail ne reste ; rien hors de outil\\", File.Exists(Path.Combine(c, Coop.Marque)) && !Directory.Exists(c + ".nouveau")
                && string.Join(",", Directory.GetFileSystemEntries(racine).Select(Path.GetFileName)) == "outil", string.Join(",", Directory.GetFileSystemEntries(racine).Select(Path.GetFileName)));
            string da = Coop.ArchivesDe(racine);
            Verif("les archives sont gardées dans le dossier d'archives du coop (copies vérifiées) ; les originaux n'ont pas changé",
                File.Exists(Path.Combine(da, p.Base.Nom)) && Sha(Path.Combine(da, p.Base.Nom)) == shaBase && Sha(Path.Combine(da, p.Mod.Nom)) == shaMod && Sha(p.ZipBase) == shaBase && Sha(p.ZipMod) == shaMod);
            EtatCoop e = Coop.Etat(racine);
            Verif("état : présent ; il manque le programme du mod (le pack d'essai n'en a pas : jamais de programme factice) et game-dir.txt (pas de jeu ici)",
                e.Present && !e.Pret && e.Manques.Count == 2 && e.Manques.Contains(Coop.Exe) && e.Manques.Contains(InstallUnClic.NomDossierJeu) && e.VersionMod == "9.9.9", string.Join(", ", e.Manques));

            // Le dossier est déjà là : l'ancien reste à côté, la partie en coop est reprise.
            File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(Path.Combine(c, @"profile\data\7952987A\saves")).FullName, "a.sav"), Alea(4000, 5));
            File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(Path.Combine(c, "cache")).FullName, "x.bin"), Alea(900, 6));
            File.WriteAllText(Path.Combine(c, "note-de-la-personne.txt"), "à moi");
            var quand = new DateTime(2026, 12, 15, 20, 30, 0);
            OptionsCoop o = Options(racine, p, p.Dossier);
            o.Quand = quand;
            r = Coop.Installer(o, null, CancellationToken.None);
            string avant = c + ".avant-20261215-203000";
            Verif("dossier déjà là : réinstallé ; l'ancien dossier reste à côté, entier (rien n'est effacé)", r.Reussi && r.Ancien == avant && File.Exists(Path.Combine(avant, "note-de-la-personne.txt"))
                && File.Exists(Path.Combine(avant, @"profile\data\7952987A\saves\a.sav")) && File.Exists(Path.Combine(avant, Coop.Script)) && !File.Exists(Path.Combine(c, "note-de-la-personne.txt")), r.Message);
            Verif("la partie en coop est reprise dans le nouveau dossier (copiée) ; la préparation des effets graphiques aussi (déplacée)",
                File.Exists(Path.Combine(c, @"profile\data\7952987A\saves\a.sav")) && Sha(Path.Combine(c, @"profile\data\7952987A\saves\a.sav")) == Sha(Path.Combine(avant, @"profile\data\7952987A\saves\a.sav")) && File.Exists(Path.Combine(c, @"cache\x.bin")));
            Verif("les archives déjà gardées resservent (trouvées dans le dossier d'archives du coop, sans les originaux)", Coop.Installer(Options(Path.Combine(d, "pc1"), p), null, CancellationToken.None).Reussi == false
                && Coop.Installer(Options(racine, p, da), null, CancellationToken.None).Reussi);

            // Un fichier local dont l'empreinte est fausse (même nom, même taille) ; un fichier absent.
            Titre("Fichier local : bon, d'empreinte fausse, absent");
            string faux = Path.Combine(d, "telechargements-faux");
            Directory.CreateDirectory(faux);
            File.Copy(p.ZipBase, Path.Combine(faux, p.Base.Nom));
            byte[] abime = File.ReadAllBytes(p.ZipMod);
            abime[abime.Length / 2] ^= 0x40;
            File.WriteAllBytes(Path.Combine(faux, p.Mod.Nom), abime);
            string shaFaux = Sha(Path.Combine(faux, p.Mod.Nom));
            string racine2 = Path.Combine(d, "pc2");
            r = Coop.Installer(Options(racine2, p, faux), null, CancellationToken.None);
            Verif("empreinte fausse : refusé avant toute extraction (aucun dossier du coop, aucun dossier de travail) ; le fichier de la personne n'est pas touché",
                !r.Reussi && r.Manquantes.Count == 1 && r.Manquantes[0].Role == ArchiveCoop.Mod && r.Lignes.Any(x => x.Contains("refusé") && x.Contains("empreinte")) && !Directory.Exists(Coop1(racine2)) && !Directory.Exists(Coop1(racine2) + ".nouveau")
                && Sha(Path.Combine(faux, p.Mod.Nom)) == shaFaux && r.Message.Contains(p.Mod.Nom), r.Message + " | " + string.Join(" | ", r.Lignes));
            string seul = Path.Combine(d, "telechargements-base-seule");
            Directory.CreateDirectory(seul);
            File.Copy(p.ZipBase, Path.Combine(seul, p.Base.Nom));
            r = Coop.Installer(Options(racine2, p, seul), null, CancellationToken.None);
            Verif("fichier absent (le mod) : le message donne son nom exact ; rien n'est installé", !r.Reussi && r.Manquantes.Count == 1 && r.Message.Contains(p.Mod.Nom) && !Directory.Exists(Coop1(racine2)), r.Message);
            r = Coop.Installer(Options(racine2, p, Path.Combine(d, "dossier-vide")), null, CancellationToken.None);
            Verif("fichier absent (LarpCity) : le message donne son nom, dit qu'elle n'est plus proposée par son auteur et comment la donner",
                !r.Reussi && r.Manquantes.Count == 2 && r.Message.Contains(p.Base.Nom) && r.Message.Contains("n'est plus proposée par son auteur") && r.Message.Contains("Choisir le fichier") && r.Message.Contains("copie-la depuis le PC qui l'a déjà"), r.Message);
            Verif("la phrase de LarpCity donne le nom exact de l'archive, et ne nomme aucun autre site", Coop.PhraseLarpCity.Contains("larp-v1.2.4-windows-FULL.zip") && !Coop.PhraseLarpCity.Contains("http"));

            // « Choisir le fichier… » : un fichier d'un autre nom, donné par la personne ; un mauvais fichier.
            string ailleurs = Path.Combine(d, "ailleurs");
            Directory.CreateDirectory(ailleurs);
            File.Copy(p.ZipBase, Path.Combine(ailleurs, "renomme par la personne.zip"));
            File.WriteAllBytes(Path.Combine(ailleurs, "autre-chose.zip"), Alea(5000, 77));
            string modSeul = Path.Combine(d, "telechargements-mod-seul");
            Directory.CreateDirectory(modSeul);
            File.Copy(p.ZipMod, Path.Combine(modSeul, Path.GetFileNameWithoutExtension(p.Mod.Nom) + " (1).zip"));
            o = Options(racine2, p, modSeul);
            o.FichiersDonnes.Add(Path.Combine(ailleurs, "renomme par la personne.zip"));
            o.FichiersDonnes.Add(Path.Combine(ailleurs, "autre-chose.zip"));
            r = Coop.Installer(o, null, CancellationToken.None);
            Verif("fichier donné sous un autre nom : reconnu par sa taille et son empreinte ; « nom (1).zip » d'un navigateur aussi ; le mauvais fichier est dit, et pas touché",
                r.Reussi && r.Refuses.Count == 1 && r.Refuses[0].EndsWith("autre-chose.zip", StringComparison.Ordinal) && r.Message.Contains("autre-chose.zip") && File.Exists(Path.Combine(ailleurs, "autre-chose.zip"))
                && File.Exists(Path.Combine(ailleurs, "renomme par la personne.zip")), r.Message + " | " + string.Join(" | ", r.Lignes));
        }

        // ---------- Notre release, l'adresse de l'auteur ----------

        static void Sources(string d, Pack p)
        {
            Titre("Les deux autres sources : notre release, l'adresse de l'auteur du mod (simulées, sans réseau)");
            string seul = Path.Combine(d, "telechargements-base-seule");
            byte[] mod = File.ReadAllBytes(p.ZipMod);
            byte[] abime = (byte[])mod.Clone();
            abime[100] ^= 1;
            int release = 0, adresse = 0;
            long position = -1;
            string racine = Path.Combine(d, "pc3");
            OptionsCoop o = Options(racine, p, seul);
            o.OuvrirRelease = (a, pos, ct) => { release++; position = pos; return new MemoryStream(mod, (int)pos, mod.Length - (int)pos, false); };
            o.OuvrirAdresse = (a, pos, ct) => { adresse++; return new MemoryStream(mod, (int)pos, mod.Length - (int)pos, false); };
            ResultatCoop r = Coop.Installer(o, null, CancellationToken.None);
            Verif("LarpCity en fichier local, le mod depuis notre release : installé ; l'adresse de l'auteur n'est pas demandée",
                r.Reussi && release == 1 && adresse == 0 && position == 0 && File.Exists(Path.Combine(Coop.ArchivesDe(racine), p.Mod.Nom)) && r.Lignes.Any(x => x.Contains("notre release GitHub")), string.Join(" | ", r.Lignes));

            racine = Path.Combine(d, "pc4");
            release = adresse = 0;
            o = Options(racine, p, seul);
            o.OuvrirRelease = (a, pos, ct) => { release++; return new MemoryStream(abime, (int)pos, abime.Length - (int)pos, false); };
            o.OuvrirAdresse = (a, pos, ct) => { adresse++; return new MemoryStream(mod, (int)pos, mod.Length - (int)pos, false); };
            r = Coop.Installer(o, null, CancellationToken.None);
            Verif("notre release donne un fichier abîmé (2 essais, chacun repris de zéro) : refusé, puis pris à l'adresse de l'auteur ; installé",
                r.Reussi && release == 2 && adresse == 1 && r.Lignes.Count(x => x.Contains("notre release GitHub") && x.Contains("refusée")) == 2 && r.Lignes.Any(x => x.Contains("la release de l'auteur du mod")), string.Join(" | ", r.Lignes));

            racine = Path.Combine(d, "pc5");
            Directory.CreateDirectory(Coop.ArchivesDe(racine));
            File.WriteAllBytes(Path.Combine(Coop.ArchivesDe(racine), p.Mod.Nom + ".partiel"), mod.Take(1000).ToArray());
            release = 0;
            position = -1;
            o = Options(racine, p, seul);
            o.OuvrirAdresse = (a, pos, ct) => { release++; position = pos; return new MemoryStream(mod, (int)pos, mod.Length - (int)pos, false); };
            r = Coop.Installer(o, null, CancellationToken.None);
            Verif("téléchargement coupé puis repris : la suite est demandée à partir de l'octet 1000, et le fichier entier est vérifié", r.Reussi && release == 1 && position == 1000, "position " + position + " ; " + r.Message);

            racine = Path.Combine(d, "pc6");
            o = Options(racine, p, seul);
            o.OuvrirAdresse = (a, pos, ct) => new MemoryStream(mod.Concat(new byte[10]).ToArray(), false);
            r = Coop.Installer(o, null, CancellationToken.None);
            Verif("un fichier plus long qu'annoncé est refusé ; rien n'est installé, rien n'est gardé", !r.Reussi && !Directory.Exists(Coop1(racine)) && !File.Exists(Path.Combine(Coop.ArchivesDe(racine), p.Mod.Nom)), r.Message);

            p.Mod.Release = false;
            release = 0;
            o = Options(racine, p, seul);
            o.OuvrirRelease = (a, pos, ct) => { release++; return new MemoryStream(mod, false); };
            r = Coop.Installer(o, null, CancellationToken.None);
            p.Mod.Release = true;
            Verif("une archive que la liste ne met pas dans notre release n'y est jamais demandée ; sans réseau du tout : « il manque », avec son nom", !r.Reussi && release == 0 && r.Message.Contains(p.Mod.Nom), r.Message);
            o = Options(racine, p, seul);
            o.OuvrirAdresse = (a, pos, ct) => { throw new ReseauCoupe("connexion coupée", null); };
            r = Coop.Installer(o, null, CancellationToken.None);
            Verif("le réseau ne répond pas : rien n'est installé, rien ne bloque", !r.Reussi && r.Lignes.Any(x => x.Contains("connexion coupée")) && !Directory.Exists(Coop1(racine)), string.Join(" | ", r.Lignes));
        }

        // ---------- Les archives piégées ----------

        static void Piegees(string d)
        {
            Titre("Archive piégée : rien n'est sorti");
            string dz = Path.Combine(d, "piegees"), dest = Path.Combine(d, "piegees", "sortie");
            var passes = new List<string>();
            string[] noms = { "../evade.txt", "Larp/../../evade.txt", "/evade.txt", "C:/evade.txt", "Larp\\..\\evade.txt", "Larp/a/../../../evade.txt", "Larp/CON", "Larp/x./y.txt", "Larp//evade.txt" };
            int k = 0;
            foreach (string nom in noms)
            {
                string z = Path.Combine(dz, "piege-" + (++k) + ".zip");
                Zip(z, new[] { E("Larp/bon.txt", Utf("bon")), E(nom, Utf("piège")) });
                long octets = 0;
                try { Coop.Extraire(z, new ArchiveCoop { Prefixe = "Larp/" }, dest, null, CancellationToken.None, null, ref octets); passes.Add(nom + " (extrait)"); }
                catch (InvalidDataException) { }
                if (Directory.Exists(dest) && Directory.EnumerateFileSystemEntries(dest).Any()) passes.Add(nom + " (un fichier a été sorti)");
            }
            bool evade = Directory.EnumerateFiles(d, "evade.txt", SearchOption.AllDirectories).Any() || File.Exists(Path.Combine(Path.GetDirectoryName(d), "evade.txt"));
            Verif("les " + noms.Length + " archives à chemin piégé sont refusées en entier : même l'entrée saine n'est pas sortie, aucun « evade.txt » nulle part", passes.Count == 0 && !evade, string.Join(" | ", passes));
            string zl = Path.Combine(dz, "lien.zip"), zh = Path.Combine(dz, "hors.zip");
            Zip(zl, new[] { E("Larp/bon.txt", Utf("bon")), E("Larp/lien", Utf("../../ailleurs")) }, "Larp/lien");
            Zip(zh, new[] { E("Larp/bon.txt", Utf("bon")), E("Autre/x.txt", Utf("x")) });
            bool lien = false, hors = false;
            long o2 = 0;
            try { Coop.Extraire(zl, new ArchiveCoop { Prefixe = "Larp/" }, dest, null, CancellationToken.None, null, ref o2); } catch (InvalidDataException e) { lien = e.Message.Contains("lien"); }
            try { Coop.Extraire(zh, new ArchiveCoop { Prefixe = "Larp/" }, dest, null, CancellationToken.None, null, ref o2); } catch (InvalidDataException e) { hors = e.Message.Contains("hors du dossier"); }
            Verif("une archive qui contient un lien, ou une entrée hors du dossier attendu, est refusée", lien && hors && !(Directory.Exists(dest) && Directory.EnumerateFileSystemEntries(dest).Any()));

            // La même chose par l'installation entière : l'archive piégée a la bonne empreinte (la liste la décrit), et rien ne sort.
            Pack p = FairePack(Path.Combine(d, "pack-piege"), 31);
            List<KeyValuePair<string, byte[]>> entrees = EntreesBase(31);
            entrees.Add(E("Larp/../../evade.txt", Utf("piège")));
            Zip(p.ZipBase, entrees);
            ArchiveCoop b = p.Base;
            b.Taille = new FileInfo(p.ZipBase).Length;
            b.Sha256 = Sha(p.ZipBase);
            string racine = Path.Combine(d, "pc-piege");
            ResultatCoop r = Coop.Installer(Options(racine, p, p.Dossier), null, CancellationToken.None);
            Verif("installation avec une archive piégée de bonne empreinte : refusée, aucun dossier du coop, aucun dossier de travail, aucun fichier évadé",
                !r.Reussi && r.Message.Contains("archive refusée") && !Directory.Exists(Coop1(racine)) && !Directory.Exists(Coop1(racine) + ".nouveau") && !Directory.EnumerateFiles(d, "evade.txt", SearchOption.AllDirectories).Any(), r.Message);
        }

        // ---------- Les fichiers relus ----------

        static void Relus(string d, Pack p, ECDsaCng cleA)
        {
            Titre("Avant chaque partie (et après l'extraction) : les empreintes du launcher, et rien d'autre à charger dans le jeu");
            string racine = Path.Combine(d, "pc1"), c = Coop1(racine);
            Verif("après l'installation : tout est conforme à la liste, rien n'empêche de lancer", Coop.Refus(c, p.M, CancellationToken.None).Count == 0, string.Join(" | ", Coop.Refus(c, p.M, CancellationToken.None)));
            byte[] avant = File.ReadAllBytes(Path.Combine(c, @"bin\coop-essai.dat"));
            byte[] change = (byte[])avant.Clone();
            change[7] ^= 2;
            File.WriteAllBytes(Path.Combine(c, @"bin\coop-essai.dat"), change);
            string script = Path.Combine(c, Coop.Script), cote = script + ".cote";
            File.Move(script, cote);
            List<string> ab = Coop.Refus(c, p.M, CancellationToken.None);
            Verif("un programme changé (même taille, autre contenu) et le script retiré sont vus : le coop ne serait pas lancé", ab.Count == 2 && ab.Any(x => x.Contains("coop-essai.dat") && x.Contains("autre contenu")) && ab.Any(x => x.Contains("launch-coop.ps1") && x.Contains("absent")), string.Join(" | ", ab));
            File.Move(cote, script);
            File.WriteAllBytes(Path.Combine(c, @"bin\coop-essai.dat"), avant);

            // (Revue de sécurité, D1.) Un fichier de plus dans le dossier des extensions du mod, un sous-dossier, un dossier « LarpCity ».
            string ext = Path.Combine(c, Coop.DossierExtensions);
            File.WriteAllText(Path.Combine(ext, "intrus.txt"), "pas un fichier du mod");
            List<string> i1 = Coop.Refus(c, p.M, CancellationToken.None);
            Directory.CreateDirectory(Path.Combine(ext, "sous-dossier"));
            List<string> i2 = Coop.Refus(c, p.M, CancellationToken.None);
            File.Delete(Path.Combine(ext, "intrus.txt"));
            Directory.Delete(Path.Combine(ext, "sous-dossier"));
            Directory.CreateDirectory(Path.Combine(c, "LarpCity"));
            List<string> i3 = Coop.Refus(c, p.M, CancellationToken.None);
            Directory.Delete(Path.Combine(c, "LarpCity"));
            Verif("un fichier de plus dans le dossier des extensions du mod empêche de lancer ; un sous-dossier aussi ; un dossier « LarpCity » aussi (le script du mod y prendrait ses programmes) ; une fois retirés, plus rien",
                i1.Count == 1 && i1[0].Contains(@"runtime\shvi\plugins\intrus.txt") && i2.Count == 2 && i2.Any(x => x.Contains("sous-dossier")) && i3.Count == 1 && i3[0].StartsWith("LarpCity", StringComparison.Ordinal)
                && Coop.Refus(c, p.M, CancellationToken.None).Count == 0, string.Join(" | ", i1.Concat(i2).Concat(i3)));

            // Une liste qui annonce d'autres programmes que ceux des archives : rien n'est installé, l'ancien dossier reste.
            string marque = Lu(Path.Combine(c, Coop.Marque));
            string bonne = p.M.Verifies[1].Sha256;
            p.M.Verifies[1].Sha256 = new string('a', 64);
            ResultatCoop r = Coop.Installer(Options(racine, p, p.Dossier), null, CancellationToken.None);
            p.M.Verifies[1].Sha256 = bonne;
            Verif("les archives ne donnent pas les programmes de la liste : pas installé ; l'ancien dossier est resté tel quel, le dossier de travail est retiré",
                !r.Reussi && r.Message.Contains("coop-essai.dat") && Lu(Path.Combine(c, Coop.Marque)) == marque && !Directory.Exists(c + ".nouveau") && r.Ancien == "", r.Message);

            // La liste du launcher sur ce petit dossier d'essai : ses programmes n'y sont pas, donc rien ne serait lancé.
            List<string> vrais = Coop.Refus(c, ManifesteCoop.ParDefaut(), CancellationToken.None);
            Verif("avec la liste du launcher, un dossier qui n'a pas les programmes de la 1.1.0 (ici le dossier d'essai) n'est pas lancé : 17 fichiers attendus absents, un script de lancement qui n'est pas le bon, une extension inconnue",
                vrais.Count == 19 && vrais.Count(x => x.Contains("(absent)")) == 17 && vrais.Any(x => x.StartsWith("bin/larp-coop.exe (absent)", StringComparison.Ordinal)) && vrais.Any(x => x.StartsWith("scripts/launch-coop.ps1 (autre contenu)", StringComparison.Ordinal))
                && vrais.Any(x => x.Contains("extension-essai.dat") && x.Contains("pas un fichier du mod")), vrais.Count + " : " + string.Join(" | ", vrais));
        }

        // ---------- Le lancement (simulé : rien n'est lancé) ----------

        static void Lancement(string d, Pack p)
        {
            Titre("Lancement simulé : la ligne de commande, le profil, le garde-fou (rien n'est lancé)");
            string racine = Path.Combine(d, "pc1"), c = Coop1(racine);
            string ps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
            LancementVodka.Commande s = Coop.Commande(racine, true), x = Coop.Commande(racine, false);
            string attendu = "\"" + ps + "\" -NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(c, @"scripts\launch-coop.ps1") + "\"";
            Verif("Series S : le script du mod avec -SeriesS, dans le dossier du coop", s.Texte == attendu + " -SeriesS" && s.Dossier == c, s.Texte);
            Verif("Series X : le même script sans -SeriesS (le script de l'auteur lance alors en Series X)", x.Texte == attendu && x.Dossier == c, x.Texte);
            Verif("environnement propre : aucune variable LARP_, VICTORY_, SHVI_ ni DARNER_ héritée ne passe au script du mod (qui pose ensuite les siennes) ; pour VODKA, comme avant, seules les LARP_ sont retirées",
                string.Join(",", LancementVodka.ARetirer(new[] { "LARP_X", "Path", "VICTORY_MAKE_TIMES", "SHVI_EXPERIMENTAL_VEHICLE", "darner_a", "larp_y", "TEMP", "VICTORYX" }, s.SansVariables)) == "LARP_X,VICTORY_MAKE_TIMES,SHVI_EXPERIMENTAL_VEHICLE,darner_a,larp_y"
                && string.Join(",", LancementVodka.ARetirer(new[] { "LARP_X", "Path", "VICTORY_MAKE_TIMES", "larp_y" }, new LancementVodka.Commande().SansVariables)) == "LARP_X,larp_y" && x.SansVariables.Length == 3);
            // options.ini : réécrit avant chaque partie s'il n'est plus celui du launcher.
            string fo = Path.Combine(c, Coop.NomOptions);
            bool intact = !Coop.EcrireReglages(racine, c);
            File.WriteAllText(fo, "frame_rate = 60\r\nstream_budget = default --option-ajoutee\r\n");
            bool reecrit = Coop.EcrireReglages(racine, c) && File.ReadAllBytes(fo).SequenceEqual(Encoding.ASCII.GetBytes(Coop.TexteOptions));
            File.Delete(fo);
            Verif("options.ini : laissé s'il est celui du launcher ; réécrit s'il a été changé (une valeur qui ajouterait une option à la ligne de commande du jeu) ou s'il manque",
                intact && reecrit && Coop.EcrireReglages(racine, c) && File.ReadAllBytes(fo).SequenceEqual(Encoding.ASCII.GetBytes(Coop.TexteOptions)) && !Coop.EcrireReglages(racine, c));
            Verif("aucune élévation, aucune règle de pare-feu, aucun autre script dans la commande", !s.Texte.ToLowerInvariant().Contains("runas") && !s.Texte.ToLowerInvariant().Contains("netsh") && !s.Texte.ToLowerInvariant().Contains("firewall") && !s.Texte.Contains("Play-Coop") && !s.Texte.Contains(".bat"));
            Verif("profil d'après le PC : Series X sur une grosse config, Series S sur les autres (moyenne, basse, inconnue)",
                !Coop.EnSeriesS("", ConfigPc.Grosse) && Coop.EnSeriesS("", ConfigPc.Moyenne) && Coop.EnSeriesS("", ConfigPc.Basse) && Coop.EnSeriesS("", ConfigPc.Inconnue) && Coop.EnSeriesS("", ConfigPc.SousBasse));
            Verif("profil choisi par la personne : il passe avant la config", !Coop.EnSeriesS(Coop.SeriesX, ConfigPc.Basse) && Coop.EnSeriesS(Coop.SeriesS, ConfigPc.Grosse));
            Verif("la sortie du lancement va dans les données du launcher (parties\\…-partie-coop-4joueurs.txt)", Coop.FichierSortie(new DateTime(2026, 12, 15, 21, 0, 5)) == Path.Combine(Chemins.DonneesAppli, "parties", "20261215-210005-partie-coop-4joueurs.txt"));
            // Le garde-fou des essais refuse cette commande : même un essai fautif ne lancerait pas le mod.
            string avantRefus = Environment.GetEnvironmentVariable(GardeEssais.VariableRefus), avantActif = Environment.GetEnvironmentVariable(GardeEssais.Variable);
            LancementVodka.Resultat rg;
            string fs = Path.Combine(d, "garde-coop", "sortie.txt");
            try
            {
                Environment.SetEnvironmentVariable(GardeEssais.VariableRefus, null);
                Environment.SetEnvironmentVariable(GardeEssais.Variable, "1");
                rg = LancementVodka.Lancer(s, Path.Combine(c, Coop.Exe), fs, null, null, CancellationToken.None);
            }
            finally
            {
                Environment.SetEnvironmentVariable(GardeEssais.VariableRefus, avantRefus);
                Environment.SetEnvironmentVariable(GardeEssais.Variable, avantActif);
            }
            Verif("pendant les essais, le lancement du coop est refusé avant tout démarrage (garde-fou) : rien n'est lancé, rien n'est créé",
                !rg.Lance && rg.Erreur != null && rg.Erreur.StartsWith("refusé par le garde-fou des essais", StringComparison.Ordinal) && !Directory.Exists(Path.GetDirectoryName(fs)), rg.Erreur ?? "(lancé !)");
        }

        // ---------- Les sauvegardes du coop ----------

        static void Sauvegardes(string d, Pack p)
        {
            Titre("La partie en coop : copie protégée avant chaque partie");
            string racine = Path.Combine(d, "pc8"), c = Coop1(racine);
            Verif("pas encore de partie en coop : rien à copier, et ce n'est pas un échec", Coop.Installer(Options(racine, p, p.Dossier), null, CancellationToken.None).Reussi && Coop.GarderSauvegardes(racine, "avant-partie", DateTime.Now).Rien);
            string saves = Directory.CreateDirectory(Path.Combine(c, @"profile\data\7952987A\saves\0009000000000001")).FullName;
            File.WriteAllBytes(Path.Combine(saves, "v1"), Alea(3000, 41));
            File.WriteAllText(Path.Combine(c, @"profile\data\7952987A\settings.ini"), "resolution=1920x1080\r\n");
            var t1 = new DateTime(2026, 12, 15, 21, 0, 0);
            CopieCoop k = Coop.GarderSauvegardes(racine, "avant-partie", t1);
            string copie = Path.Combine(racine, @"journal\sauvegardes-coop\20261215-210000-avant-partie");
            Verif("copie protégée : 2 fichiers, relus, avec leurs empreintes", k.Reussie && !k.Rien && k.Fichiers == 2 && k.Dossier == copie && Sha(Path.Combine(copie, @"data\7952987A\saves\0009000000000001\v1")) == Sha(Path.Combine(saves, "v1")) && Lu(Path.Combine(copie, "empreintes.txt")).Split('\n').Length == 3, k.Erreur + " " + k.Dossier);
            CopieCoop k2 = Coop.GarderSauvegardes(racine, "avant-partie", t1.AddMinutes(5));
            Verif("rien n'a changé : la copie n'est pas refaite", k2.Reussie && k2.DejaFaite && Coop.Copies(racine).Count == 1);
            File.WriteAllBytes(Path.Combine(saves, "v2"), Alea(100, 42));
            CopieCoop k3 = Coop.GarderSauvegardes(racine, "avant-partie", t1.AddMinutes(10));
            Verif("la partie a changé : une nouvelle copie, l'ancienne reste", k3.Reussie && !k3.DejaFaite && k3.Fichiers == 3 && Coop.Copies(racine).Count == 2);

            Verif("la partie du jeu normal n'est jamais copiée vers le coop par le launcher (cela reste au banc) : aucune fonction ne le fait", typeof(Coop).GetMethod("CopierPartie") == null);
        }

        // ---------- Le garde-fou ----------

        static void Garde()
        {
            Titre("Garde-fou des essais : les 4 trous de la revue de la 1.7.2, et les noms du coop");
            string ps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
            string cmd = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
            var refuses = new[]
            {
                new[] { cmd, "/c @vodka" }, new[] { cmd, "/c ^vodka" }, new[] { cmd, "/c vodka." }, new[] { ps, "-Command \"& 'C:\\x\\VODKA\\vodka'\"" },
                new[] { cmd, "/d /c @victory hardware" }, new[] { cmd, "/c \"^larp\"" }, new[] { ps, "-NoProfile -Command \"& 'D:\\x\\larp\\bin\\larp'\"" }, new[] { cmd, "/c game_scarlett_master." },
                new[] { @"D:\x\coop-4joueurs\bin\larp-coop.exe", "run" }, new[] { cmd, "/c larp-coop run" }, new[] { cmd, "/c @larp-coop" },
                new[] { ps, "-NoProfile -ExecutionPolicy Bypass -File \"D:\\x\\coop-4joueurs\\scripts\\launch-coop.ps1\" -SeriesS" }, new[] { ps, "-File 'D:\\x\\coop-4joueurs\\scripts\\launch-coop.ps1'" },
                new[] { cmd, "/c \"D:\\x\\coop-4joueurs\\Play-Coop.cmd\"" }, new[] { @"D:\x\coop-4joueurs\bin\outil.exe", "" }, new[] { cmd, "/c D:\\x\\coop-4joueurs\\configure.cmd" },
            };
            var permis = new[]
            {
                new[] { Path.Combine(Environment.SystemDirectory, "notepad.exe"), "\"D:\\x\\coop-4joueurs\\CONTROLS.md\"" }, new[] { "py", "-3 -I x.py --dossier D:\\x\\coop-4joueurs" },
                new[] { ps, "-NoProfile -Command \"Write-Output 'fini avec vodka.'\"" }, new[] { "git", "--work-tree \"D:\\x\\vodka\" status" }, new[] { "git", "commit -m \"essais de vodka. et de @larp\"" },
                new[] { @"D:\x\sortie\HNH Launcher.exe", "--essai-coop \"x\" --archives-coop \"D:\\x\\coop-4joueurs-archives\"" },
            };
            List<string> faux = refuses.Where(x => GardeEssais.Raison(x[0], x[1]) == null).Select(x => "laisse passer : " + x[0] + " " + x[1])
                .Concat(permis.Where(x => GardeEssais.Raison(x[0], x[1]) != null).Select(x => "refuse à tort : " + x[0] + " " + x[1] + " (" + GardeEssais.Raison(x[0], x[1]) + ")")).ToList();
            Verif("les " + refuses.Length + " lancements interdits sont reconnus (« @vodka », « ^vodka », « vodka. », un chemin entre apostrophes dans une commande entre guillemets ; larp-coop, launch-coop.ps1, Play-Coop.cmd, tout programme du dossier du coop) ; les " + permis.Length + " permis passent", faux.Count == 0, string.Join(" | ", faux));
        }

        // ---------- Le code de sortie d'une carte graphique perdue ----------

        static void CartePerdue(string d)
        {
            Titre("Code de sortie -2005270523 (0x887A0005) : dit en clair à la fin de la partie et dans « Dernier plantage »");
            DateTime t = DateTime.Now.AddMinutes(-30);
            LancementVodka.Bilan b = LancementVodka.Finir(new LancementVodka.Resultat { Lance = true, JeuVu = true, Code = -2005270523, Debut = t, Fin = t.AddMinutes(12) });
            Verif("fin de partie avec ce code : une phrase claire (la carte graphique a lâché le jeu), le code sous ses deux formes, le bouton à utiliser",
                b.Message.StartsWith("La carte graphique a lâché le jeu", StringComparison.Ordinal) && b.Message.Contains("-2005270523") && b.Message.Contains("0x887A0005") && b.Message.Contains("Rassembler les journaux") && b.Couleur == "Mauvais", b.Message);
            LancementVodka.Bilan b0 = LancementVodka.Finir(new LancementVodka.Resultat { Lance = true, JeuVu = true, Code = 0, Debut = t, Fin = t.AddMinutes(12) });
            LancementVodka.Bilan b1 = LancementVodka.Finir(new LancementVodka.Resultat { Lance = true, JeuVu = true, Code = 1, Debut = t, Fin = t.AddMinutes(12) });
            Verif("une partie qui finit bien, ou sur un autre code, garde son message d'avant", b0.Message.StartsWith("Partie terminée (code de sortie 0)", StringComparison.Ordinal) && b0.Couleur == "Bon" && b1.Message.StartsWith("Partie terminée (code de sortie 1)", StringComparison.Ordinal), b0.Message + " | " + b1.Message);
            Verif("les deux codes voisins sont dits aussi (0x887A0006, 0x887A0007) ; un autre code ne l'est pas",
                LancementVodka.CartePerdue(unchecked((int)0x887A0006)) != null && LancementVodka.CartePerdue(unchecked((int)0x887A0007)) != null && LancementVodka.CartePerdue(-1) == null && LancementVodka.CartePerdue(0) == null);
            string vide = Path.Combine(d, "pc-sans-journal");
            Directory.CreateDirectory(vide);
            if (File.Exists(Plantages.FichierFinDePartie)) File.Delete(Plantages.FichierFinDePartie);
            DernierPlantage p0 = Plantages.Analyser(vide);
            Plantages.NoterFinDePartie("vodka", -2005270523, DateTime.Now.AddMinutes(-5));
            Plantages.FinDePartie f = Plantages.LireFinDePartie();
            DernierPlantage p1 = Plantages.Analyser(vide);
            Verif("« Dernier plantage » : sans rien, rien ; avec le code noté à la fin de la dernière partie, la carte graphique perdue est expliquée, avec le code",
                !p0.APlante && f != null && f.Code == -2005270523 && f.Base == "vodka" && p1.APlante && p1.Explications.Any(x => x.Probleme == "carte-perdue" && x.Titre.Contains("0x887A0005") && x.Moment.StartsWith("Pendant la dernière partie", StringComparison.Ordinal)),
                string.Join(" | ", p1.Explications.Select(x => x.TitreDate + " [" + x.Indice + "]")));
            Plantages.NoterFinDePartie("vodka", 0, DateTime.Now);
            Verif("une partie suivante qui finit bien efface cette alerte", !Plantages.Analyser(vide).APlante);
            // Le journal de la base choisie (un paquet VODKA, le coop) : lu quand il existe.
            string logs = Directory.CreateDirectory(Path.Combine(d, @"paquet-essai\logs")).FullName;
            File.WriteAllText(Path.Combine(logs, "play.log"), "INFO demarrage\r\nERROR larp_gpu: host GPU failure, DXGI_ERROR_DEVICE_REMOVED (0x887A0005)\r\n");
            DernierPlantage p2 = Plantages.Analyser(vide, null, null, logs);
            Verif("le journal du jeu de la version choisie (logs\\play.log du paquet) est lu : la carte perdue y est reconnue", p2.APlante && p2.JournalJeu == Path.Combine(logs, "play.log") && p2.Explications.Any(x => x.Probleme == "carte-perdue"),
                p2.JournalJeu + " ; " + string.Join(" | ", p2.Explications.Select(x => x.Titre)));
        }

        // ---------- « Rassembler les journaux » ----------

        static void Journaux(string d)
        {
            Titre("« Rassembler les journaux » : un seul zip, rien n'est envoyé");
            string logs = Path.Combine(d, @"paquet-essai\logs"), md = Directory.CreateDirectory(Path.Combine(logs, "minidumps")).FullName;
            File.WriteAllText(Path.Combine(logs, "play.log.err"), "erreur\r\n");
            File.WriteAllText(Path.Combine(logs, "crashes.log"), "plantage\r\n");
            for (int i = 1; i <= 4; i++) { File.WriteAllBytes(Path.Combine(md, "vodka-" + i + ".dmp"), Alea(2000 * i, 90 + i)); File.SetLastWriteTimeUtc(Path.Combine(md, "vodka-" + i + ".dmp"), DateTime.UtcNow.AddHours(-10 + i)); }
            Directory.CreateDirectory(Path.Combine(Chemins.DonneesAppli, "parties"));
            File.WriteAllText(Path.Combine(Chemins.DonneesAppli, "parties", "20261215-210005-partie-vodka.txt"), "sortie du lancement\r\n");
            string sortieZip = Path.Combine(d, "telechargements-de-la-personne");
            ResultatRapport r = Rapport.RassemblerJournaux(sortieZip, "essai", new List<string> { logs, Path.Combine(d, @"absent\logs") }, null, new List<string> { "fini, code -2005270523" });
            var noms = new List<string>();
            if (r.Reussi) using (ZipArchive z = ZipFile.OpenRead(r.Fichier)) noms = z.Entries.Select(e => e.FullName).ToList();
            Verif("un seul fichier journaux-hnh-<date>.zip, dans le dossier donné (Téléchargements dans le launcher)", r.Reussi && Directory.GetFiles(sortieZip).Length == 1 && Path.GetFileName(r.Fichier).StartsWith("journaux-hnh-", StringComparison.Ordinal) && r.Fichier.EndsWith(".zip", StringComparison.Ordinal), r.Erreur ?? r.Fichier);
            Verif("dedans : play.log, play.log.err, crashes.log, les 3 derniers fichiers de minidumps (pas le plus ancien), la sortie des lancements, la dernière partie, le mode d'emploi",
                noms.Contains("jeu-1-paquet-essai/play.log") && noms.Contains("jeu-1-paquet-essai/play.log.err") && noms.Contains("jeu-1-paquet-essai/crashes.log") && noms.Contains("plantage/jeu-1-paquet-essai/vodka-4.dmp")
                && noms.Contains("plantage/jeu-1-paquet-essai/vodka-2.dmp") && !noms.Any(x => x.EndsWith("vodka-1.dmp", StringComparison.Ordinal)) && noms.Contains("launcher/parties/20261215-210005-partie-vodka.txt") && noms.Contains("derniere-partie.txt")
                && noms.Contains("launcher/derniere-partie.json") && noms.Contains("LISEZ-MOI.txt"), string.Join(", ", noms));
            Verif("aucun fichier du jeu, aucune sauvegarde ; un dossier de journaux absent est dit, sans échec", !noms.Any(x => x.Contains("saves") || x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) && r.Notes.Any(x => x.Contains("absent")), string.Join(" | ", r.Notes));
        }

        // ---------- Les vraies archives (lues seulement) ----------

        static void Reel(string d, string archives, string lourd, string modele, ECDsaCng cle, bool garder)
        {
            Titre("Les vraies archives (" + archives + ", lues seulement) : une installation complète sans réseau, puis la publication « avec archives » préparée");
            if (string.IsNullOrEmpty(lourd)) lourd = Path.Combine(d, "lourd");
            if (lourd.IndexOf("hnh-launcher-essai", StringComparison.OrdinalIgnoreCase) < 0) { Verif("le dossier de travail lourd est un dossier d'essai", false, lourd); return; }
            if (Directory.Exists(lourd)) Directory.Delete(lourd, true);
            Directory.CreateDirectory(lourd);
            var chrono = Stopwatch.StartNew();
            try
            {
                ManifesteCoop m = ManifesteCoop.ParDefaut();
                Func<string, string> etat = n => File.Exists(Path.Combine(archives, n)) ? new FileInfo(Path.Combine(archives, n)).Length + " " + File.GetLastWriteTimeUtc(Path.Combine(archives, n)).Ticks : "absent";
                Dictionary<string, string> avant = m.Archives.ToDictionary(x => x.Nom, x => etat(x.Nom));

                // 1. L'installation sur ce PC sans aucun réseau : les deux archives sont des fichiers locaux (celle de LarpCity
                // donnée comme par « Choisir le fichier… », celle du mod trouvée par son nom).
                string racine = Path.Combine(lourd, "pc");
                Directory.CreateDirectory(racine);
                var o = new OptionsCoop { Racine = racine, DossiersLocaux = new List<string> { archives } };
                o.FichiersDonnes.Add(Path.Combine(archives, m.De(ArchiveCoop.Base).Nom));
                ResultatCoop r = Coop.Installer(o, null, CancellationToken.None);
                string c = Coop1(racine);
                Verif("installé depuis les vraies archives, sans aucun réseau (LarpCity : le fichier donné ; le mod : trouvé par son nom) : " + r.Fichiers + " fichiers, " + Texte.Taille(r.Octets), r.Reussi && r.Fichiers > 400, r.Message + " | " + string.Join(" | ", r.Lignes));
                if (r.Reussi)
                {
                    List<string> refus = Coop.Refus(c, ManifesteCoop.ParDefaut(), CancellationToken.None);
                    Verif("les 18 empreintes du launcher sont celles du dossier installé (les 3 programmes du mod, son script, Play-Coop.cmd, PROVENANCE.json, SHA256SUMS.txt, les 11 bibliothèques de bin\\) ; rien d'autre à charger dans le jeu", refus.Count == 0, string.Join(" | ", refus));
                    string[] scripts = { Bat, "configure.cmd", "configure.ps1", "launch.ps1", "series-s.cmd", "series-x.cmd", "update-from-old-folder.cmd", "update-from-old-folder.ps1" };
                    List<string> restes = Directory.EnumerateFiles(c, "*", SearchOption.AllDirectories).Where(f => Path.GetFileName(f).IndexOf("defender", StringComparison.OrdinalIgnoreCase) >= 0 || scripts.Contains(Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)).ToList();
                    Verif("jamais sortis de LarpCity (dits dans le résumé) : le script d'exclusion de Defender et les 7 scripts de LarpCity ; aucun n'est dans le dossier", restes.Count == 0 && r.Sautes.Count == 8 && r.Sautes.Contains(Bat), string.Join(", ", r.Sautes) + " ; restes : " + string.Join(", ", restes));
                    Verif("disposition voulue par l'auteur du mod : le contenu de Larp\\ à la racine, le mod par-dessus (bin, scripts, runtime ; le manuel CONTROLS.md, LICENSE, THIRD_PARTY_NOTICES.md et le dossier licenses sont là)",
                        File.Exists(Path.Combine(c, "Play-Coop.cmd")) && File.Exists(Path.Combine(c, @"bin\larp.exe")) && File.Exists(Path.Combine(c, Coop.Exe)) && File.Exists(Path.Combine(c, Coop.Script)) && File.Exists(Path.Combine(c, Coop.Manuel))
                        && File.Exists(Path.Combine(c, "LICENSE")) && File.Exists(Path.Combine(c, "THIRD_PARTY_NOTICES.md")) && Directory.Exists(Path.Combine(c, "licenses")) && Directory.Exists(Path.Combine(c, @"bin\dlss"))
                        && File.Exists(Path.Combine(c, @"runtime\shvi\shvi_core.dll")) && !Directory.Exists(Path.Combine(c, "Larp")) && !Directory.Exists(Path.Combine(c, "LarpCity")));
                    Verif("options.ini est celui du launcher, pas celui de LarpCity", File.ReadAllBytes(Path.Combine(c, Coop.NomOptions)).SequenceEqual(Encoding.ASCII.GetBytes(Coop.TexteOptions)));
                    // (D1.) Une bibliothèque de plus dans bin\ : une copie d'une vraie bibliothèque du pack sous un autre nom (jamais chargée).
                    string intruse = Path.Combine(c, @"bin\winmm.dll");
                    File.Copy(Path.Combine(c, @"bin\vcruntime140_1.dll"), intruse);
                    List<string> r1 = Coop.Refus(c, ManifesteCoop.ParDefaut(), CancellationToken.None);
                    File.Delete(intruse);
                    string intruse2 = Path.Combine(c, @"bin\dlss\xinput1_4.dll");
                    File.Copy(Path.Combine(c, @"bin\vcruntime140_1.dll"), intruse2);
                    List<string> r2 = Coop.Refus(c, ManifesteCoop.ParDefaut(), CancellationToken.None);
                    File.Delete(intruse2);
                    Verif("une bibliothèque que le launcher n'a pas installée dans bin\\ (ici une copie nommée winmm.dll, puis xinput1_4.dll dans un sous-dossier) empêche de lancer ; retirée, plus rien",
                        r1.Count == 1 && r1[0].StartsWith(@"bin\winmm.dll", StringComparison.Ordinal) && r2.Count == 1 && r2[0].StartsWith(@"bin\dlss\xinput1_4.dll", StringComparison.Ordinal) && Coop.Refus(c, ManifesteCoop.ParDefaut(), CancellationToken.None).Count == 0, string.Join(" | ", r1.Concat(r2)));
                    bool jeu = !string.IsNullOrEmpty(modele) && File.Exists(Path.Combine(modele, InstallJeu.DossierJeu, InstallUnClic.ExeDuJeu));
                    if (jeu)
                    {
                        bool ecrit = Coop.EcrireReglages(modele, c);
                        EtatCoop e = Coop.Etat(racine);
                        string gd = Path.Combine(c, InstallUnClic.NomDossierJeu);
                        File.WriteAllText(gd, @"D:\ailleurs\jeu" + "\r\n");
                        bool remis = Coop.EcrireReglages(modele, c) && Coop.LireDossierJeu(c) == Path.Combine(modele, InstallJeu.DossierJeu);
                        Verif("game-dir.txt écrit par le launcher (une ligne : le jeu de l'installation modèle, lue seulement) : le coop est prêt ; changé à la main, il est réécrit avant la partie",
                            ecrit && e.Pret && e.DossierJeu == Path.Combine(modele, InstallJeu.DossierJeu) && remis && !Coop.EcrireReglages(modele, c), string.Join(", ", e.Manques));
                    }
                    else Ecrire("      (pas de jeu dans l'installation modèle : game-dir.txt n'est pas essayé)");
                }

                // 2. La publication « avec archives » (seulement si le joueur le dit) : ce que la release porterait de plus.
                Func<byte[], byte[]> signer = x => Signatures.Signer(x, cle);
                string sans = Path.Combine(lourd, "pack-avec-archives"), avec = Path.Combine(lourd, "pack-avec-archives-et-larpcity");
                Coop.BilanPublicationCoop b1 = Coop.PreparerPublication(sans, archives, false, signer, Signatures.ClesEssai, CancellationToken.None);
                Verif("publication « avec archives » préparée : 5 fichiers (le mod, sa source correspondante, COOP-SOURCES.txt, la signature, la liste), les deux archives octet pour octet", b1.Reussi && Directory.GetFiles(sans).Length == 5 && b1.Lignes.Count == 5
                    && Sha(Path.Combine(sans, m.De(ArchiveCoop.Mod).Sha256)) == m.De(ArchiveCoop.Mod).Sha256 && Sha(Path.Combine(sans, m.De(ArchiveCoop.Source).Sha256)) == m.De(ArchiveCoop.Source).Sha256 && !File.Exists(Path.Combine(sans, m.De(ArchiveCoop.Base).Sha256)), b1.Message);
                foreach (string l in b1.Lignes) Ecrire("      " + l);
                if (b1.Reussi)
                {
                    byte[] liste = File.ReadAllBytes(Path.Combine(sans, Coop.NomManifeste)), sig = File.ReadAllBytes(Path.Combine(sans, Coop.NomSignature));
                    PublicationDistante pub;
                    string pourquoi;
                    ManifesteCoop l1 = Coop.LireRelease(new SourceEssai { Manifeste = liste, Signature = sig }, CancellationToken.None, out pub, out pourquoi);
                    Verif("sa liste, signée, relue par ce launcher : le mod et sa source « dans la release », LarpCity non (fichier local seulement)",
                        l1 != null && l1.De(ArchiveCoop.Mod).Release && l1.De(ArchiveCoop.Source).Release && !l1.De(ArchiveCoop.Base).Release, pourquoi);
                    string src = File.ReadAllText(Path.Combine(sans, Coop.NomSources), Encoding.ASCII);
                    Verif("COOP-SOURCES.txt (ASCII) : auteur, licences, origines, commit de LarpCity, dépôt amont hors ligne le 15 déc. 2026, où est le code source (source/larp), LarpCity hors de la release",
                        File.ReadAllBytes(Path.Combine(sans, Coop.NomSources)).All(x => x < 128) && src.Contains("vyksav") && src.Contains("GPL-3.0-or-later") && src.Contains("00af3db58c7dd218888584cac1f94c7232286f49")
                        && src.Contains("n'etait plus en ligne le 15 dec. 2026") && src.Contains("source/larp") && src.Contains("4PlayersCoop-v1.1.0-Corresponding-Source.zip") && src.Contains("PAS dans cette release")
                        && src.Contains(m.De(ArchiveCoop.Mod).Sha256) && src.Contains("https://github.com/vyksav/4PlayersCoop") && src.Contains("THIRD_PARTY_NOTICES.md"));
                    // Un autre PC, où seule LarpCity est en fichier local : le mod vient de « notre release » (le pack préparé, lu comme elle).
                    if (l1 != null)
                    {
                        string racine2 = Path.Combine(lourd, "pc2"), seulLarp = Path.Combine(lourd, "vide");
                        Directory.CreateDirectory(racine2);
                        Directory.CreateDirectory(seulLarp);
                        int release = 0;
                        var o2 = new OptionsCoop { Racine = racine2, Manifeste = l1, DossiersLocaux = new List<string> { seulLarp } };
                        o2.FichiersDonnes.Add(Path.Combine(archives, m.De(ArchiveCoop.Base).Nom));
                        o2.OuvrirRelease = (a, pos, ct) => { release++; var f = new FileStream(Path.Combine(sans, a.Sha256), FileMode.Open, FileAccess.Read, FileShare.Read); f.Seek(pos, SeekOrigin.Begin); return f; };
                        ResultatCoop r2 = Coop.Installer(o2, null, CancellationToken.None);
                        Verif("un autre PC, forme « avec archives » : LarpCity en fichier local, le mod pris dans notre release (une seule demande), vérifié, installé ; les 18 empreintes sont bonnes",
                            r2.Reussi && release == 1 && Coop.Refus(Coop1(racine2), ManifesteCoop.ParDefaut(), CancellationToken.None).Count == 0, r2.Message + " | " + string.Join(" | ", r2.Lignes));
                    }
                }
                Coop.BilanPublicationCoop b2 = Coop.PreparerPublication(avec, archives, true, signer, Signatures.ClesEssai, CancellationToken.None);
                Verif("la même avec LarpCity (question encore ouverte) : 6 fichiers, l'archive de LarpCity octet pour octet, et la liste le dit", b2.Reussi && Directory.GetFiles(avec).Length == 6 && Sha(Path.Combine(avec, m.De(ArchiveCoop.Base).Sha256)) == m.De(ArchiveCoop.Base).Sha256
                    && ManifesteCoop.Lire(File.ReadAllBytes(Path.Combine(avec, Coop.NomManifeste))).De(ArchiveCoop.Base).Release, b2.Message);
                Verif("un dossier de sortie déjà rempli est refusé (rien n'est écrasé)", !Coop.PreparerPublication(sans, archives, false, signer, Signatures.ClesEssai, CancellationToken.None).Reussi);
                Verif("les archives d'origine n'ont pas été touchées (taille et date inchangées) ; rien n'a été lancé", m.Archives.All(x => etat(x.Nom) == avant[x.Nom]));
                Ecrire("      (vraies archives : " + chrono.Elapsed.TotalSeconds.ToString("0.0", Texte.Inv) + " s)");
            }
            finally
            {
                // (Le dossier de travail lourd, à nous : retiré, sauf avec --garder.)
                if (!garder) { try { Directory.Delete(lourd, true); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Ecrire("      (dossier lourd non retiré : " + e.Message + ")"); } }
            }
        }
    }
}
