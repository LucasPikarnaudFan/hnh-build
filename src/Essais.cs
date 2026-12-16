// HNH Launcher : l'essai de bout en bout, sans fenêtre, dans un dossier d'essai.
//   "HNH Launcher.exe" --essai <dossier> --modele <installation réelle, lue seulement>
//        [--exe-materiel <programme qui répond comme « victory.exe hardware »>] [--minidump <fichier>]
//        [--reglages-outil <victory-settings.txt réel, lu seulement et recopié>]
// Tout ce que l'essai écrit reste dans <dossier> (dont LOCALAPPDATA et TEMP, redirigés par
// Programme.cs). Le résultat va dans <dossier>\essai-resultat.txt ; le code de sortie est le
// nombre de contrôles en échec.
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
    static class Essais
    {
        static readonly StringBuilder sortie = new StringBuilder();
        static int echecs, reussis;
        static string fichierResultat;

        static void Ecrire(string ligne)
        {
            sortie.AppendLine(ligne);
            Journal.Info("ESSAI " + ligne);
            try { File.WriteAllText(fichierResultat, sortie.ToString(), new UTF8Encoding(true)); } catch { }
        }

        static void Titre(string t) { Ecrire(""); Ecrire("== " + t + " =="); }

        static bool Verif(string nom, bool bon, string detail = "")
        {
            if (bon) reussis++; else echecs++;
            Ecrire((bon ? "OK    " : "ECHEC ") + nom + (detail.Length > 0 ? " : " + detail : ""));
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

        static void Texte(string fichier, string contenu)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            File.WriteAllText(fichier, contenu, new UTF8Encoding(false));
        }

        // Copie un vrai fichier (jamais de faux programme dans un arbre d'essai).
        static void Vrai(string de, string vers)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(vers));
            File.Copy(de, vers, true);
        }

        static string Sha(string f) { return Hachage.Fichier(f, null, CancellationToken.None); }

        static string Empreinte(string f)
        {
            var i = new FileInfo(f);
            return i.Exists ? i.Length + "|" + i.LastWriteTimeUtc.Ticks + "|" + Sha(f) : "absent";
        }

        static BilanPreparation Preparer(string origine, string source)
        {
            return Installation.PreparerSource(new OptionsPreparation { Installation = origine, Source = source, EtiquetteJeu = "copie d'essai", RelireApres = true }, new Suivi(), CancellationToken.None);
        }

        static Manifeste LireManifeste(string source) { return Manifeste.Lire(File.ReadAllText(Path.Combine(source, Manifeste.NomFichier), Encoding.UTF8)); }

        const long Mo = 1024 * 1024;

        public static int Lancer(string d, Arguments a)
        {
            fichierResultat = Path.Combine(d, "essai-resultat.txt");
            var chrono = Stopwatch.StartNew();
            Programmes.JeuEnCoursEssai = () => false;
            string modele = a.Valeur("modele");
            string origine = Path.Combine(d, "origine"), source = Path.Combine(d, "source"), installe = Path.Combine(d, "installe");
            string exeReel = Chemins.Exe;
            Ecrire("Essai de " + Appli.Nom + " " + Appli.VersionTexte + " dans " + d + " ; LOCALAPPDATA = " + Chemins.LocalAppData + " ; données = " + Chemins.DonneesAppli);
            try
            {
                // ---------- L'arbre d'essai ----------
                Titre("Arbre d'essai");
                string outilReel = Path.Combine(modele, "outil");
                Vrai(Path.Combine(outilReel, "victory.exe"), Path.Combine(origine, "outil", "victory.exe"));
                foreach (string f in new[] { "lanceur.ps1", "lanceur-fenetre.ps1", "hnh.ico" }) if (File.Exists(Path.Combine(outilReel, f))) Vrai(Path.Combine(outilReel, f), Path.Combine(origine, "outil", f));
                foreach (string f in new[] { "Lanceur.cmd", "LISEZ-MOI.md" }) if (File.Exists(Path.Combine(modele, f))) Vrai(Path.Combine(modele, f), Path.Combine(origine, f));
                Texte(Path.Combine(origine, "outil", "version-hnh.txt"), "HNH-2026.12.03.7, compilee le 2026-12-03 a 19:57\r\n\r\nNos modifications (temoin d'essai) : profil Series X, menu Graphismes (F1).\r\n");
                string reglagesReels = File.Exists(Path.Combine(outilReel, "lanceur-reglages.json")) ? File.ReadAllText(Path.Combine(outilReel, "lanceur-reglages.json"), Encoding.GetEncoding(28591)) : "{\r\n    \"PleinEcran\":  true\r\n}\r\n";
                File.WriteAllText(Path.Combine(origine, "outil", "lanceur-reglages.json"), reglagesReels, Encoding.GetEncoding(28591));      // propre au PC
                Vrai(exeReel, Path.Combine(origine, "outil", "victory.exe.precedent"));                                                        // copie de secours
                Texte(Path.Combine(origine, "outil", "code-source", "main.rs"), "fn main() {}\n");                                            // code source
                Texte(Path.Combine(origine, "journal", "essais.txt"), "essai\r\n");                                                           // journal
                Remplir(Path.Combine(origine, "images-enregistrees", "capture.bin"), 2 * Mo, 9);                                              // captures
                Vrai(exeReel, Path.Combine(origine, "jeu", "game_scarlett_master.exe"));
                Remplir(Path.Combine(origine, "jeu", "petit.rpf"), 3 * Mo + 17, 1);
                Remplir(Path.Combine(origine, "jeu", "moyen.rpf"), 40 * Mo + 5, 2);
                Remplir(Path.Combine(origine, "jeu", "gros.rpf"), 150 * Mo + 123, 3);
                Remplir(Path.Combine(origine, "jeu", "sous", "dossier", "x.dat"), Mo, 4);
                File.WriteAllBytes(Path.Combine(origine, "jeu", "vide.dat"), new byte[0]);
                // Le dossier de données de l'outil (redirigé) : DLSS, réglages, cache.
                Vrai(Path.Combine(Environment.SystemDirectory, "vcruntime140_1.dll"), Path.Combine(Chemins.DonneesOutil, "nvidia-sdk", "copie-essai.dll"));
                Texte(Path.Combine(Chemins.DonneesOutil, "victory-settings.txt"), "VICTORY_FULLSCREEN=1\r\nVICTORY_MENU_CONSOLE=series-x\r\n");
                Remplir(Path.Combine(Chemins.DonneesOutil, "cache", "shaders.bin"), 2 * Mo, 5);
                long tailleOrigine = Directory.GetFiles(origine, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
                Verif("arbre créé", File.Exists(Path.Combine(origine, "jeu", "gros.rpf")), Directory.GetFiles(origine, "*", SearchOption.AllDirectories).Length + " fichiers, " + Hnh.Texte.Taille(tailleOrigine) + ", le plus gros : " + Hnh.Texte.Taille(150 * Mo + 123));

                // ---------- Vitesse de calcul des empreintes ----------
                Titre("Empreintes SHA-256");
                byte[] bloc = new byte[64 * 1024 * 1024];
                new Random(7).NextBytes(bloc);
                var sw = Stopwatch.StartNew();
                using (var cng = new SHA256Cng()) { for (int i = 0; i < 8; i++) cng.TransformBlock(bloc, 0, bloc.Length, null, 0); cng.TransformFinalBlock(bloc, 0, 0); }
                double debitCng = 8 * 64 / sw.Elapsed.TotalSeconds;
                sw.Restart();
                using (var gere = new SHA256Managed()) gere.ComputeHash(bloc);
                double debitGere = 64 / sw.Elapsed.TotalSeconds;
                sw.Restart();
                string shaGros = Sha(Path.Combine(origine, "jeu", "gros.rpf"));
                double debitFichier = 150 / sw.Elapsed.TotalSeconds;
                Verif("SHA256Cng en mémoire", debitCng > 200, debitCng.ToString("0") + " Mo/s sur 512 Mo (SHA256Managed : " + debitGere.ToString("0") + " Mo/s)");
                Verif("SHA256Cng sur un fichier de 150 Mo", shaGros.Length == 64, debitFichier.ToString("0") + " Mo/s (lecture comprise, blocs de 4 Mo)");

                // ---------- Préparer une source ----------
                Titre("Préparer une source");
                BilanPreparation b1 = Preparer(origine, source);
                Verif("source préparée", b1.Reussi, b1.Message);
                foreach (string x in b1.Ajouts) Ecrire("      ajout : " + x);
                Manifeste m = LireManifeste(source);
                var chemins = new HashSet<string>(m.Fichiers.Select(f => f.Chemin), StringComparer.OrdinalIgnoreCase);
                string[] voulus = { "outil/victory.exe", "outil/lanceur.ps1", "outil/version-hnh.txt", "outil/vcruntime140.dll", "outil/vcruntime140_1.dll", "outil/nvidia-sdk/copie-essai.dll", "outil/lanceur-app.ps1", "outil/configuration-requise.json",
                    "jeu/game_scarlett_master.exe", "jeu/petit.rpf", "jeu/moyen.rpf", "jeu/gros.rpf", "jeu/sous/dossier/x.dat", "jeu/vide.dat", "Lanceur.cmd", "LISEZ-MOI.md" };
                Verif("le manifeste liste ce qu'il faut", voulus.All(chemins.Contains), m.Fichiers.Count + " fichiers, " + Hnh.Texte.Taille(m.TailleTotale) + (voulus.All(chemins.Contains) ? "" : " ; manquent : " + string.Join(", ", voulus.Where(v => !chemins.Contains(v)))));
                string[] exclus = { "outil/lanceur-reglages.json", "outil/victory.exe.precedent", "outil/code-source/main.rs", "journal/essais.txt", "images-enregistrees/capture.bin" };
                Verif("les fichiers propres au PC n'y sont pas", !exclus.Any(chemins.Contains) && !Directory.Exists(Path.Combine(source, "fichiers", "journal")) && !File.Exists(Path.Combine(source, "fichiers", "outil", "lanceur-reglages.json")), "laissés de côté : " + string.Join(", ", b1.NonRepris));
                bool empreintesBonnes = m.Fichiers.All(f => new FileInfo(Path.Combine(source, f.CheminDansSource)).Length == f.Taille && Sha(Path.Combine(source, f.CheminDansSource)) == f.Sha256);
                Verif("chaque fichier de la source a la taille et l'empreinte du manifeste", empreintesBonnes, "relu indépendamment : " + m.Fichiers.Count + " fichiers");
                string exeSource = Path.Combine(source, Appli.NomExe);
                Verif("le launcher est dans la source", File.Exists(exeSource) && m.AUnLauncher && Sha(exeSource) == m.LauncherSha256 && m.LauncherVersion == Appli.VersionTexte, "version " + m.LauncherVersion + ", " + m.LauncherTaille + " octets, sha256 " + m.LauncherSha256);
                Verif("manifeste écrit en dernier, sans reste", !File.Exists(Path.Combine(source, "hnh-source.json.precedent")) && !File.Exists(Path.Combine(source, "hnh-source.json.tmp")) && !File.Exists(Path.Combine(source, "hnh-source.en-cours.txt")));
                BilanPreparation b2 = Preparer(origine, source);
                Verif("seconde préparation : rien n'est recopié", b2.Reussi && b2.Copies == 0 && b2.Gardes >= 14, b2.Copies + " copié(s), " + b2.Gardes + " gardé(s) en " + b2.Secondes.ToString("0.00", Hnh.Texte.Inv) + " s");

                // ---------- Refus quand la place manque ----------
                Titre("Place sur le disque");
                var e = new Etat { Racine = installe, DossierSource = source, Source = new SourceDossier(source), M = m };
                e.Cache = CacheEmpreintes.Charger(installe);
                Comparaison c0 = Installation.Comparer(m, installe, Controle.Immediat, e.Cache, null, CancellationToken.None);
                Installation.PlaceLibreEssai = chemin => 50 * Mo;
                string manque = Installation.ManquePlace(Installation.Place(c0));
                Installation.PlaceLibreEssai = null;
                Verif("refus quand la place manque (50 Mo libres annoncés)", manque != null && manque.Contains("Il manque") && !Directory.Exists(installe), manque ?? "(aucun message)");
                string assez = Installation.ManquePlace(Installation.Place(c0));
                Verif("accord quand la place suffit (place réelle)", assez == null, Installation.TextePlace(Installation.Place(c0)));

                // ---------- Installation dans un dossier vide ----------
                Titre("Installation dans un dossier vide");
                Verif("tout est à copier", c0.NombreManquants == c0.Lignes.Count && c0.Lignes.Count == m.Fichiers.Count, c0.Phrase());
                var suivi = new Suivi();
                BilanCopie i1 = Horizon.Installer(e, c0, suivi, CancellationToken.None);
                Verif("copie faite", i1.Copies == m.Fichiers.Count && i1.Echecs == 0, i1.Copies + " fichiers, " + Hnh.Texte.Taille(i1.Octets) + " en " + i1.Secondes.ToString("0.0", Hnh.Texte.Inv) + " s (" + (i1.Octets / Mo / Math.Max(0.01, i1.Secondes)).ToString("0") + " Mo/s)");
                Comparaison c1 = Installation.Comparer(m, installe, Controle.Complet, null, null, CancellationToken.None);
                Verif("vérification complète après installation", c1.ToutBon, c1.Phrase() + " (" + c1.Secondes.ToString("0.00", Hnh.Texte.Inv) + " s)");
                Verif("le launcher est posé dans l'installation", File.Exists(Path.Combine(installe, Appli.NomExe)) && Sha(Path.Combine(installe, Appli.NomExe)) == m.LauncherSha256);
                Verif("aucun fichier propre au PC n'a été créé, aucun fichier partiel ne reste", !File.Exists(Path.Combine(installe, "outil", "lanceur-reglages.json")) && Directory.GetFiles(installe, "*.partiel", SearchOption.AllDirectories).Length == 0);
                Verif("l'outil trouve ses DLL à côté de lui", File.Exists(Path.Combine(installe, "outil", "vcruntime140.dll")) && File.Exists(Path.Combine(installe, "outil", "vcruntime140_1.dll")));

                // Les fichiers propres à ce PC et des fichiers que la source ne connaît pas.
                File.WriteAllText(Path.Combine(installe, "outil", "lanceur-reglages.json"), reglagesReels, Encoding.GetEncoding(28591));
                Texte(Path.Combine(installe, "journal", "essais.txt"), "mes essais\r\n");
                Remplir(Path.Combine(installe, "jeu", "mod-perso.dat"), 70000, 11);
                Texte(Path.Combine(installe, "outil", "notes.txt"), "mes notes\r\n");
                string[] aMoi = { Path.Combine(installe, "outil", "lanceur-reglages.json"), Path.Combine(installe, "journal", "essais.txt"), Path.Combine(installe, "jeu", "mod-perso.dat"), Path.Combine(installe, "outil", "notes.txt") };
                string[] avant = aMoi.Select(Empreinte).ToArray();

                // ---------- Mise à jour différentielle ----------
                Titre("Mise à jour différentielle (2 fichiers changés)");
                // (Un fichier de même taille n'est vu « changé » que si sa date diffère de plus de 2 secondes.)
                Thread.Sleep(2500);
                Texte(Path.Combine(origine, "outil", "version-hnh.txt"), "HNH-2026.12.04.8, compilee le 2026-12-04 a 10:00 (essai)\r\n\r\nNos modifications (temoin d'essai) : profil Series X, menu Graphismes (F1).\r\n");
                Remplir(Path.Combine(origine, "jeu", "petit.rpf"), 3 * Mo + 17, 101);
                BilanPreparation b3 = Preparer(origine, source);
                Verif("la source ne recopie que les 2 fichiers changés", b3.Reussi && b3.Copies == 2, b3.Copies + " copié(s), " + b3.Gardes + " gardé(s)");
                m = LireManifeste(source);
                e.M = m;
                Comparaison c2i = Installation.Comparer(m, installe, Controle.Immediat, e.Cache, null, CancellationToken.None);
                Comparaison c2 = Installation.Comparer(m, installe, Controle.Rapide, e.Cache, null, CancellationToken.None);
                Verif("2 fichiers à mettre à jour, pas un de plus", c2.NombreACopier == 2 && c2.NombreADeterminer == 0, "sans lire : " + c2i.Phrase() + " | après contrôle : " + c2.Phrase());
                Verif("les fichiers non listés sont seulement signalés", c2.NonListes.SequenceEqual(new[] { "jeu/mod-perso.dat", "outil/notes.txt" }), "signalés : " + string.Join(", ", c2.NonListes));
                BilanCopie i2 = Horizon.Installer(e, c2, new Suivi(), CancellationToken.None);
                Verif("mise à jour faite", i2.Copies == 2 && i2.Echecs == 0 && Installation.VersionOutil(installe) == "HNH-2026.12.04.8", i2.Copies + " fichiers, " + Hnh.Texte.Taille(i2.Octets) + " ; outil " + Installation.VersionOutil(installe));
                Verif("vérification complète après mise à jour", Installation.Comparer(m, installe, Controle.Complet, null, null, CancellationToken.None).ToutBon);

                // ---------- Copie interrompue puis reprise ----------
                Titre("Copie interrompue (arrêt demandé à 100 Mo) puis reprise");
                string gros = Path.Combine(installe, "jeu", "gros.rpf");
                string ancienSha = Sha(gros);
                Thread.Sleep(2500);
                Remplir(Path.Combine(origine, "jeu", "gros.rpf"), 150 * Mo + 123, 303);
                Verif("source refaite avec le gros fichier changé", Preparer(origine, source).Copies == 1);
                m = LireManifeste(source);
                e.M = m;
                Comparaison c3 = Installation.Comparer(m, installe, Controle.Rapide, e.Cache, null, CancellationToken.None);
                var arret = new CancellationTokenSource();
                long vuA = 0;
                Copie.PointDeControle = (dest, position) => { if (position >= 100 * Mo && vuA == 0) { vuA = position; arret.Cancel(); } };
                BilanCopie i3 = Horizon.Installer(e, c3, new Suivi(), arret.Token);
                Copie.PointDeControle = null;
                long partiel = File.Exists(gros + Copie.Suffixe) ? new FileInfo(gros + Copie.Suffixe).Length : -1;
                Verif("copie arrêtée au milieu du gros fichier", i3.Annule && i3.Copies == 0 && partiel >= 100 * Mo && partiel < 150 * Mo, "arrêt demandé à " + Hnh.Texte.Nombre(vuA) + " octets ; fichier partiel : " + Hnh.Texte.Nombre(partiel) + " octets");
                Verif("l'ancien fichier est intact tant que le nouveau n'est pas complet", Sha(gros) == ancienSha);
                long reprise = Copie.ReprisePossible(gros, 150 * Mo + 123);
                Comparaison c3b = Installation.Comparer(m, installe, Controle.Rapide, e.Cache, null, CancellationToken.None);
                BilanCopie i3b = Horizon.Installer(e, c3b, new Suivi(), CancellationToken.None);
                Verif("reprise de la copie", i3b.Copies == 1 && i3b.Repris == 1 && i3b.Octets == 150 * Mo + 123 - reprise && reprise == 64 * Mo, "reprise à " + Hnh.Texte.Nombre(reprise) + " octets (dernier multiple de 64 Mo vidé sur le disque) ; " + Hnh.Texte.Nombre(i3b.Octets) + " octets écrits au lieu de " + Hnh.Texte.Nombre(150 * Mo + 123));
                Verif("fichier repris identique à celui de la source", Sha(gros) == m.Fichiers.First(f => f.Chemin == "jeu/gros.rpf").Sha256 && !File.Exists(gros + Copie.Suffixe));

                // ---------- Copie tuée (le programme est arrêté net) puis reprise ----------
                Titre("Copie tuée net (processus arrêté à 140 Mo) puis reprise");
                Thread.Sleep(2500);
                Remplir(Path.Combine(origine, "jeu", "gros.rpf"), 150 * Mo + 123, 404);
                Verif("source refaite", Preparer(origine, source).Copies == 1);
                m = LireManifeste(source);
                e.M = m;
                ancienSha = Sha(gros);
                var psi = new ProcessStartInfo(Chemins.Exe, "--essai-copie \"" + d + "\" --tuer-a " + (140 * Mo)) { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
                int codeTue;
                using (Process p = Process.Start(psi)) { p.WaitForExit(120000); codeTue = p.HasExited ? p.ExitCode : -999; if (!p.HasExited) p.Kill(); }
                partiel = File.Exists(gros + Copie.Suffixe) ? new FileInfo(gros + Copie.Suffixe).Length : -1;
                Verif("le processus de copie a été tué pendant la copie", codeTue != 0 && codeTue != -999 && partiel >= 128 * Mo, "code de sortie " + codeTue + " ; fichier partiel laissé : " + Hnh.Texte.Nombre(partiel) + " octets ; ancien fichier intact : " + (Sha(gros) == ancienSha));
                reprise = Copie.ReprisePossible(gros, 150 * Mo + 123);
                e.Cache = CacheEmpreintes.Charger(installe);
                Comparaison c4 = Installation.Comparer(m, installe, Controle.Rapide, e.Cache, null, CancellationToken.None);
                BilanCopie i4 = Horizon.Installer(e, c4, new Suivi(), CancellationToken.None);
                Verif("reprise après l'arrêt net", i4.Copies == 1 && i4.Repris == 1 && reprise == 128 * Mo && Sha(gros) == m.Fichiers.First(f => f.Chemin == "jeu/gros.rpf").Sha256, "reprise à " + Hnh.Texte.Nombre(reprise) + " octets ; empreinte du fichier fini : celle du manifeste");

                // ---------- Vérifier et réparer ----------
                Titre("Vérifier et réparer (1 fichier abîmé, 1 fichier manquant)");
                string moyen = Path.Combine(installe, "jeu", "moyen.rpf");
                DateTime dateMoyen = File.GetLastWriteTimeUtc(moyen);
                using (var f = new FileStream(moyen, FileMode.Open, FileAccess.ReadWrite)) { f.Seek(20 * Mo, SeekOrigin.Begin); int o = f.ReadByte(); f.Seek(20 * Mo, SeekOrigin.Begin); f.WriteByte((byte)(o ^ 0x5A)); }
                File.SetLastWriteTimeUtc(moyen, dateMoyen);
                File.Delete(Path.Combine(installe, "jeu", "sous", "dossier", "x.dat"));
                Comparaison v1 = Installation.Comparer(m, installe, Controle.Immediat, e.Cache, null, CancellationToken.None);
                Verif("vérification rapide : voit le fichier manquant (pas l'octet changé, taille et date gardées)", v1.NombreManquants == 1 && v1.NombreDifferents == 0, v1.Phrase());
                Comparaison v2 = Installation.Comparer(m, installe, Controle.Complet, e.Cache, new Suivi(), CancellationToken.None);
                Verif("vérification complète : voit les deux", v2.NombreManquants == 1 && v2.NombreDifferents == 1, string.Join(" ; ", v2.Lignes.Where(l => l.Etat != EtatFichier.AJour).Select(l => l.F.Chemin + " = " + l.Etat + " (" + l.Detail + ")")) + " ; " + v2.Secondes.ToString("0.00", Hnh.Texte.Inv) + " s pour " + Hnh.Texte.Taille(m.TailleTotale));
                BilanCopie r1 = Horizon.Installer(e, v2, new Suivi(), CancellationToken.None);
                Installation.NoterVerification(v2, r1);
                Comparaison v3 = Installation.Comparer(m, installe, Controle.Complet, null, null, CancellationToken.None);
                Verif("réparation faite, vérification complète bonne", r1.Copies == 2 && r1.Echecs == 0 && v3.ToutBon, r1.Copies + " fichiers remis ; " + v3.Phrase());
                string[] apres = aMoi.Select(Empreinte).ToArray();
                Verif("les fichiers propres au PC et les fichiers non listés n'ont pas été touchés", avant.SequenceEqual(apres), "lanceur-reglages.json, journal\\essais.txt, jeu\\mod-perso.dat, outil\\notes.txt : taille, date et empreinte identiques");
                Verif("résultat de la vérification gardé pour le rapport", File.Exists(Installation.FichierDerniereVerification), Installation.FichierDerniereVerification);

                // ---------- Les quatre clés dans lanceur-reglages.json ----------
                Titre("Écriture dans lanceur-reglages.json");
                var cles = new List<KeyValuePair<string, object>> { new KeyValuePair<string, object>("Prereglage", "intermediaire"), new KeyValuePair<string, object>("PleinEcran", false), new KeyValuePair<string, object>("CompteurFps", false), new KeyValuePair<string, object>("DiagCarte", true) };
                string modifie = ReglagesLanceur.Modifier(reglagesReels, cles);
                var jAvant = Json.Lire(reglagesReels) as JsonObjet;
                var jApres = Json.Lire(modifie) as JsonObjet;
                bool autresPareils = jAvant.All(kv => kv.Key == "Prereglage" || kv.Key == "PleinEcran" || kv.Key == "CompteurFps" || kv.Key == "DiagCarte" || Json.Ecrire(kv.Value) == Json.Ecrire(jApres[kv.Key]));
                string[] lignesAvant = reglagesReels.Split('\n'), lignesApres = modifie.Split('\n');
                int lignesChangees = lignesAvant.Count(l => !lignesApres.Contains(l));
                Verif("les quatre clés sont écrites, tout le reste est gardé tel quel", (string)jApres["Prereglage"] == "intermediaire" && (bool)jApres["PleinEcran"] == false && (bool)jApres["CompteurFps"] == false && (bool)jApres["DiagCarte"] && autresPareils && jApres.Count == jAvant.Count + (jAvant.Contient("Prereglage") ? 0 : 1),
                    jAvant.Count + " clés avant, " + jApres.Count + " après ; " + lignesChangees + " ligne(s) d'origine modifiée(s) sur " + lignesAvant.Length + " ; fin de fichier gardée : " + modifie.EndsWith("}\r\n", StringComparison.Ordinal));
                ReglagesLanceur.Ecrire(installe, cles);
                byte[] ecrit = File.ReadAllBytes(ReglagesLanceur.Chemin(installe));
                Verif("fichier écrit en ASCII, sans marque d'ordre, lisible", ecrit.All(o => o < 128) && ecrit[0] == (byte)'{' && Json.Bool(ReglagesLanceur.Lire(installe), "DiagCarte") == true, ecrit.Length + " octets (avant : " + reglagesReels.Length + ")");
                Ecrire("      lignes ajoutées ou changées : " + string.Join(" | ", lignesApres.Where(l => !lignesAvant.Contains(l)).Select(l => l.Trim())));

                // ---------- Les touches du clavier (page « Réglages du jeu ») ----------
                Titre("Touches du clavier (touches.ini)");
                string touches = Path.Combine(installe, "outil", "touches.ini");
                File.WriteAllBytes(touches, Encoding.ASCII.GetBytes("Sensitivity = 0.135\r\nMoveUp = W\r\nMoveDown = S\r\nMoveLeft = A\r\nMoveRight = D\r\nRT = Mouse1\r\nLT = Mouse2\r\nY = F\r\nDpadRight = E, Right\r\nA = 0xA0, Enter\r\nX = Space\r\nB = R, Backspace\r\nRB = Q\r\nLB = Tab\r\nLS = 0xA2\r\nRS = Mouse3, C\r\nDpadUp = 0xA1\r\nDpadDown = 0xA3\r\nDpadLeft = 0xBF\r\nView = V\r\nMenu = Esc\r\n"));
                var ft = new FichierTouches(touches);
                Verif("lu : 20 commandes, la sensibilité gardée", ft.Erreur.Length == 0 && ft.Commandes.Count == 20 && ft.Texte().StartsWith("Sensitivity = 0.135\r\nMoveUp = W\r\n", StringComparison.Ordinal) && ft.Touches(ft.De("A")).Contains("Maj gauche"), ft.Touches(ft.De("MoveUp")) + " / " + ft.Touches(ft.De("A")));
                Verif("relu puis réécrit sans rien changer : identique à l'octet", ft.Texte() == File.ReadAllText(touches, Encoding.ASCII));
                // Espace pour « Courir » : retirée de « Sauter », qui n'a plus de touche.
                List<string> dits = ft.Poser(ft.De("A"), "Space", false);
                Verif("Espace sur « Courir » : remplace ses touches, retirée de « Sauter »", string.Join(",", ft.De("A").Jetons) == "Space" && ft.De("X").Jetons.Count == 0 && dits.Count == 1 && dits[0].Contains("n'a plus de touche"), string.Join(" ", dits));
                ft.Poser(ft.De("RT"), "0x20", false);
                Verif("une touche sur « Tirer » garde le clic gauche", string.Join(",", ft.De("RT").Jetons) == "Mouse1,0x20" && ft.De("A").Jetons.Count == 0, string.Join(",", ft.De("RT").Jetons));
                ft.Poser(ft.De("Y"), "Mouse4", true);
                ft.Ecrire();
                byte[] octetsTouches = File.ReadAllBytes(touches);
                var relu = new FichierTouches(touches);
                Verif("écrit en ASCII, fins de ligne Windows, sans marque d'ordre ; relu pareil ; copie d'avant gardée", octetsTouches.All(o => o < 128) && octetsTouches[0] == (byte)'S' && relu.Texte() == ft.Texte() && string.Join(",", relu.De("Y").Jetons) == "F,Mouse4" && Directory.GetFiles(Path.GetDirectoryName(touches), "touches.ini.sauvegarde-*").Length == 1 && !File.Exists(touches + ".partiel"));
                relu.RemettreOrigine();
                Verif("touches d'origine : Espace sur « Sauter », Maj gauche et Entrée sur « Courir »", string.Join(",", relu.De("X").Jetons) == "Space" && string.Join(",", relu.De("A").Jetons) == "0xA0,Enter" && relu.Texte().StartsWith("Sensitivity = 0.135\r\n", StringComparison.Ordinal));
                string refus;
                Verif("F1 et la touche Windows refusées, Maj gauche prise en 0xA0, les flèches par leur nom", FichierTouches.JetonDe(0x70, out refus) == null && FichierTouches.JetonDe(0x5B, out refus) == null && FichierTouches.JetonDe(0xA0, out refus) == "0xA0" && FichierTouches.JetonDe(0x26, out refus) == "Up" && FichierTouches.JetonDe(0x35, out refus) == "5");
                // Les lettres : leur place sur un clavier QWERTY, quel que soit celui de ce PC.
                string zIci = FichierTouches.JetonDe(0x5A, out refus), aIci = FichierTouches.JetonDe(0x41, out refus);
                Verif("lettres : la touche Z de ce clavier s'écrit par sa place (W en AZERTY, Z en QWERTY) et se relit Z", (zIci == "W" || zIci == "Z") && FichierTouches.Nom(zIci) == "Z" && FichierTouches.Nom(aIci) == "A", "Z -> " + zIci + ", A -> " + aIci + " ; « W » du fichier se lit « " + FichierTouches.Nom("W") + " » ici");
                string dispo = FichierTouches.DispositionWindows();
                Verif("la disposition de clavier de Windows est nommée sur la page (AZERTY, QWERTY ou QWERTZ)", dispo == "AZERTY" || dispo == "QWERTY" || dispo == "QWERTZ", "ici : " + dispo + ", « W » du fichier se lit « " + FichierTouches.Nom("W") + " »");
                Verif("les touches de sensibilité (0xDB, 0xDD) sont nommées d'après cette disposition", (dispo != "QWERTY" || FichierTouches.TouchesSensibilite(false) == "« [ » et « ] »") && (dispo != "AZERTY" || FichierTouches.TouchesSensibilite(false) == "« ) » et « ^ »"), FichierTouches.TouchesSensibilite(true));
                Verif("touches.ini est propre à chaque PC (jamais écrasé par une mise à jour)", ParPc.Est("outil/touches.ini") && ParPc.Est("outil\\touches.ini.sauvegarde-20261205-020000") && !ParPc.Est("outil/lanceur.ps1"));

                // ---------- Diagnostic : la commande « hardware » et son repli ----------
                Titre("Diagnostic");
                var reglagesEssai = new ReglagesAppli();
                // (1.7.2, incident du 14 déc.) Le repli se vérifie avec un outil absent : la copie de victory.exe de l'arbre
                // d'essai n'est jamais lancée (ni rien du jeu, de larp ou de VODKA, GardeEssais).
                Diagnostic dRepli = Diagnostiquer.Faire(installe, Path.Combine(d, "outil-absent", "outil-absent.exe"), reglagesEssai);
                Verif("repli quand « victory.exe hardware » n'existe pas", !dRepli.Outil.Disponible == (dRepli.De(Gravite.NonVerifie).Any(k => k.Cle == "directx")), "outil : " + (dRepli.Outil.Disponible ? "commande disponible (build " + dRepli.Outil.Build + ")" : dRepli.Outil.Raison) + " ; constat : " + (dRepli.De(Gravite.NonVerifie).Where(k => k.Cle == "directx").Select(k => k.Texte).FirstOrDefault() ?? "DirectX vérifié"));
                File.WriteAllText(Path.Combine(d, "diagnostic-repli.txt"), dRepli.VersTexte(), new UTF8Encoding(true));
                string stub = a.Valeur("exe-materiel");
                if (stub.Length > 0)
                {
                    Diagnostic dJson = Diagnostiquer.Faire(installe, stub, new ReglagesAppli());
                    MaterielOutil o = dJson.Outil;
                    Verif("réponse JSON de la commande « hardware » comprise", o.Disponible && o.NiveauDx12 == "12.2" && o.MeshShaders == true && o.Ultimate == true && o.GpuUploadHeaps == true && o.Prereglage == "series-x" && o.CarteMemoireMo == 16303 && o.Besoins.Count == 1,
                        "build " + o.Build + ", niveau " + o.NiveauDx12 + ", shader model " + o.ModeleShaders + ", mesh shaders " + o.MeshShaders + ", Ultimate " + o.Ultimate + ", Resizable BAR " + (o.ResizableBar ?? o.GpuUploadHeaps) + ", préréglage " + o.Prereglage);
                    Verif("le préréglage vient de l'outil quand il le donne", dJson.Prereglage == "series-x" && dJson.De(Gravite.Bon).Any(k => k.Cle == "directx") && dJson.De(Gravite.Bon).Any(k => k.Cle == "rebar"));
                    File.WriteAllText(Path.Combine(d, "diagnostic-json.txt"), dJson.VersTexte(), new UTF8Encoding(true));
                }
                ImportsPe pe = ImportsPe.Lire(Path.Combine(installe, "outil", "victory.exe"));
                Verif("table des imports de victory.exe lue", pe.Erreur == null && pe.Est64 && pe.Dll.Any(x => x.StartsWith("vcruntime140", StringComparison.OrdinalIgnoreCase)), pe.Dll.Count + " DLL : " + string.Join(", ", pe.Dll) + (pe.Differees.Count > 0 ? " ; chargées au besoin : " + string.Join(", ", pe.Differees) : ""));
                Verif("prérequis : rien à installer", dRepli.DllManquantes.Count == 0 && dRepli.PrerequisTexte.StartsWith("rien à installer", StringComparison.Ordinal), dRepli.PrerequisTexte);
                // Une DLL retirée d'à côté de l'outil doit être vue... si Windows ne l'a pas lui-même.
                File.Move(Path.Combine(installe, "outil", "vcruntime140_1.dll"), Path.Combine(installe, "outil", "vcruntime140_1.dll.essai"));
                bool dansWindows = File.Exists(Path.Combine(Environment.SystemDirectory, "vcruntime140_1.dll"));
                Verif("recherche d'une DLL : à côté de l'outil, puis dans Windows", ImportsPe.Trouvee("vcruntime140_1.dll", Path.Combine(installe, "outil")) == dansWindows && !ImportsPe.Trouvee("dll-qui-n-existe-pas.dll", Path.Combine(installe, "outil")), "vcruntime140_1.dll présente dans System32 : " + dansWindows);
                File.Move(Path.Combine(installe, "outil", "vcruntime140_1.dll.essai"), Path.Combine(installe, "outil", "vcruntime140_1.dll"));

                // ---------- Fichier de vidage ----------
                Titre("Fichier de vidage (minidump)");
                string dump = a.Valeur("minidump");
                DernierPlantage plantage = null;
                if (dump.Length > 0 && File.Exists(dump))
                {
                    Vidage v = Vidage.Lire(dump);
                    Verif("minidump lu : en-tête, exception, modules", v.Valide && v.AUneException && v.Code == 0xC0000005 && v.Modules.Count > 3 && v.ModuleFautif != null, v.Resume());
                    Ecrire("      modules (5 premiers) : " + string.Join(", ", v.Modules.Take(5).Select(x => x.NomCourt + (x.Version.Length > 0 ? " " + x.Version : ""))));
                    plantage = Plantages.Analyser(installe, null, dump);
                    Verif("explication en mots simples", plantage.Explications.Any(x => x.Titre.Contains("0xC0000005")), plantage.Explications.Count > 0 ? plantage.Explications[0].Titre + " -> problème connu « " + plantage.Explications[0].Probleme + " »" : "(aucune)");
                }
                else Ecrire("(pas de minidump fourni : contrôle sauté)");

                // ---------- Corrections ----------
                Titre("Corrections (rien n'est supprimé)");
                string texteReglages = Problemes.ReinitialiserReglages(installe);
                string[] sauves = Directory.GetFiles(Path.Combine(installe, "outil"), "lanceur-reglages.json.sauvegarde-*").Concat(Directory.GetFiles(Chemins.DonneesOutil, "victory-settings.txt.sauvegarde-*")).ToArray();
                Verif("« Réinitialiser les réglages » renomme les deux fichiers", sauves.Length == 2 && !File.Exists(ReglagesLanceur.Chemin(installe)) && !File.Exists(Path.Combine(Chemins.DonneesOutil, "victory-settings.txt")) && File.ReadAllBytes(sauves[0]).SequenceEqual(ecrit), texteReglages);
                string texteCache = Problemes.ViderCacheShaders();
                List<string> anciens = Problemes.AnciensCaches();
                Verif("« Vider le cache de shaders » renomme le dossier", anciens.Count == 1 && !Directory.Exists(Problemes.DossierCache) && File.Exists(Path.Combine(anciens[0], "shaders.bin")), texteCache);
                string texteSuppr = Problemes.SupprimerAnciensCaches();
                Verif("« Supprimer les anciens caches » (bouton à part) les supprime", Problemes.AnciensCaches().Count == 0 && Directory.Exists(Path.Combine(Chemins.DonneesOutil, "nvidia-sdk")), texteSuppr);

                // ---------- Le pont (opérations qui ne changent rien) ----------
                Titre("Pont vers lanceur.ps1 (sur la copie, données redirigées)");
                string sansAccents = "Memoire du jeu   : jusqu'a 32,5 Go reserves ; budget depasse dans 1 mesures sur 62 ; fenetre du jeu fermee ; le PC a manque de RAM ; Le jeu etait presque fige a la fin de ce lancement.";
                string avecAccents = "Mémoire du jeu   : jusqu'à 32,5 Go réservés ; budget dépassé dans 1 mesures sur 62 ; fenêtre du jeu fermée ; le PC a manqué de RAM ; Le jeu était presque figé à la fin de ce lancement.";
                Verif("les textes de lanceur.ps1 (écrits sans accents) retrouvent les leurs, sans changer de longueur", Hnh.Texte.Accents(sansAccents) == avecAccents && sansAccents.Length == avecAccents.Length, Hnh.Texte.Accents(sansAccents));
                if (File.Exists(Path.Combine(installe, "outil", "lanceur.ps1")))
                {
                    string[] avantPont = Directory.GetFiles(installe, "*", SearchOption.AllDirectories).Concat(Directory.GetFiles(Chemins.LocalAppData, "*", SearchOption.AllDirectories)).Where(f => !f.EndsWith("materiel-hnh.json", StringComparison.OrdinalIgnoreCase) && f.IndexOf("\\HNH-Launcher\\", StringComparison.OrdinalIgnoreCase) < 0).Select(f => f + "|" + new FileInfo(f).Length + "|" + File.GetLastWriteTimeUtc(f).Ticks).OrderBy(x => x).ToArray();
                    EtatPont etat = Pont.Etat(installe);
                    Verif("pont : état", etat.Valide && etat.OutilPresent && etat.JeuPresent && etat.Version.Length > 0, etat.Valide ? "version " + etat.Version + ", carte " + etat.Carte + ", pilote " + etat.Pilote + ", RAM libre " + etat.RamLibreGo.ToString("0.0", Hnh.Texte.Inv) + " Go, profil " + etat.Profil + ", préréglage connu du lanceur : " + etat.PrereglageConnu + ", shaders préparés : " + etat.PreparationFaite : etat.Erreur);
                    if (etat.Valide) Ecrire("      commande : " + etat.Commande);
                    ResultatPont rc = Pont.Executer(installe, "commande", null, CancellationToken.None, null, 90000);
                    Verif("pont : commande", rc.Reussi && rc.Commande.StartsWith("victory.exe", StringComparison.Ordinal), rc.Reussi ? rc.Commande + " | " + string.Join(" | ", rc.Textes) : rc.Erreur);
                    string journalJeu = Plantages.DernierJournal(modele);
                    if (journalJeu != null)
                    {
                        Vrai(journalJeu, Path.Combine(d, "journal-copie", Path.GetFileName(journalJeu)));
                        ResultatPont rr = Pont.Executer(installe, "resume", null, CancellationToken.None, Path.Combine(d, "journal-copie", Path.GetFileName(journalJeu)), 240000);
                        Verif("pont : résumé d'un journal de jeu copié", rr.Reussi && rr.Resume != null && rr.Textes.Count > 0, rr.Reussi ? rr.Textes.Count + " lignes en " + rr.Secondes.ToString("0.0", Hnh.Texte.Inv) + " s" : rr.Erreur);
                        foreach (string l in rr.Textes.Take(14)) Ecrire("      | " + l);
                    }
                    string[] apresPont = Directory.GetFiles(installe, "*", SearchOption.AllDirectories).Concat(Directory.GetFiles(Chemins.LocalAppData, "*", SearchOption.AllDirectories)).Where(f => !f.EndsWith("materiel-hnh.json", StringComparison.OrdinalIgnoreCase) && f.IndexOf("\\HNH-Launcher\\", StringComparison.OrdinalIgnoreCase) < 0).Select(f => f + "|" + new FileInfo(f).Length + "|" + File.GetLastWriteTimeUtc(f).Ticks).OrderBy(x => x).ToArray();
                    Verif("ces opérations du pont n'ont rien écrit", avantPont.SequenceEqual(apresPont), avantPont.Length + " fichiers comparés (taille et date), avant et après ; materiel-hnh.json (ce que l'outil dit du matériel, gardé à la première lecture) n'est pas compté");

                    // ---------- Le pont : « appliquer » ----------
                    // (La seule opération du pont essayée qui écrit : dans la copie de l'outil et dans ses
                    // données redirigées, jamais ailleurs. Les réglages de départ sont ceux du modèle, recopiés.)
                    Titre("Pont : les choix de « Lancement » pris par lanceur.ps1 (sur la copie)");
                    Encoding latin = Encoding.GetEncoding(28591);
                    string fichierOutil = Path.Combine(Chemins.DonneesOutil, "victory-settings.txt");
                    string texteOutil = "VICTORY_MENU_CONSOLE=series-x\r\nVICTORY_FULLSCREEN=1\r\n";
                    string reglagesOutil = a.Valeur("reglages-outil");
                    if (reglagesOutil.Length > 0 && File.Exists(reglagesOutil)) texteOutil = File.ReadAllText(reglagesOutil, latin);
                    if (!texteOutil.EndsWith("\n", StringComparison.Ordinal)) texteOutil += "\r\n";
                    Directory.CreateDirectory(Chemins.DonneesOutil);
                    File.WriteAllText(fichierOutil, texteOutil + "VICTORY_ESSAI_GARDE=7\r\n", latin);
                    File.WriteAllText(ReglagesLanceur.Chemin(installe), reglagesReels, latin);
                    Func<string[]> lignesOutil = () => File.Exists(fichierOutil) ? File.ReadAllLines(fichierOutil, latin).Where(l => l.Trim().Length > 0).ToArray() : new string[0];
                    EtatPont e0 = Pont.Etat(installe);
                    JsonObjet j0 = ReglagesLanceur.Lire(installe);
                    string[] t0 = lignesOutil();
                    if (e0.Valide && j0 != null)
                    {
                        // Écrit les choix comme le fait la page « Lancement », les fait prendre par le pont, relit tout.
                        // Rend null si tout y est, sinon ce qui manque.
                        // (Lanceur à partir de la .10 : le préréglage est appliqué, puis celui du départ est
                        // remis. Avant elle, la clé n'était que gardée dans le fichier.)
                        bool connu = e0.PrereglageConnu;
                        string preRetour = connu && Array.IndexOf(ReglagesLanceur.Prereglages, e0.Prereglage) >= 0 ? e0.Prereglage : "intermediaire";
                        Func<string, bool, bool, bool, string> appliquer = (pre, plein, compteur, diag) =>
                        {
                            ReglagesLanceur.Ecrire(installe, new List<KeyValuePair<string, object>> { new KeyValuePair<string, object>("Prereglage", pre), new KeyValuePair<string, object>("PleinEcran", plein), new KeyValuePair<string, object>("CompteurFps", compteur), new KeyValuePair<string, object>("DiagCarte", diag) });
                            ResultatPont r = Pont.Executer(installe, "appliquer", null, CancellationToken.None, null, 90000);
                            if (!r.Reussi) return "le pont a échoué : " + (r.Erreur ?? "code " + r.Code);
                            JsonObjet j = ReglagesLanceur.Lire(installe);
                            string[] t = lignesOutil();
                            EtatPont e1 = Pont.Etat(installe);
                            var defauts = new List<string>();
                            if (j == null) defauts.Add("lanceur-reglages.json ne se lit plus");
                            else
                            {
                                if (Json.Txt(j, "Prereglage", "") != pre) defauts.Add("la clé Prereglage de lanceur-reglages.json ne dit pas « " + pre + " »");
                                if (Json.Bool(j, "PleinEcran") != plein || Json.Bool(j, "CompteurFps") != compteur || Json.Bool(j, "DiagCarte") != diag) defauts.Add("lanceur-reglages.json ne porte pas les trois choix");
                            }
                            if (t.Contains("VICTORY_FULLSCREEN=1") != plein) defauts.Add("ligne VICTORY_FULLSCREEN du fichier de l'outil");
                            if (t.Contains("VICTORY_FPS_LINE=0") == compteur) defauts.Add("ligne VICTORY_FPS_LINE du fichier de l'outil");
                            if (!t.Contains("VICTORY_ESSAI_GARDE=7")) defauts.Add("une ligne que le lanceur ne connaît pas a disparu du fichier de l'outil");
                            if (connu && pre == "intermediaire" && !(t.Contains("VICTORY_MENU_RES=1080") && t.Contains("VICTORY_MENU_DLSS=performance"))) defauts.Add("le fichier de l'outil ne porte pas l'image 1080p et DLSS Performance du préréglage « intermediaire »");
                            if (!e1.Valide || e1.PleinEcran != plein || e1.CompteurFps != compteur || e1.DiagCarte != diag || e1.Prereglage != pre) defauts.Add("l'état relu par le pont ne dit pas ces choix (préréglage relu : « " + e1.Prereglage + " »)");
                            return defauts.Count == 0 ? null : string.Join(" ; ", defauts);
                        };
                        Func<bool, string> dit = choisi => choisi ? "oui" : "non";
                        string aller = appliquer("intermediaire", !e0.PleinEcran, !e0.CompteurFps, !e0.DiagCarte);
                        string[] t1 = lignesOutil();
                        Verif("pont : appliquer, les trois choix inversés et le préréglage « intermediaire »", aller == null,
                            aller ?? "plein écran " + dit(!e0.PleinEcran) + ", compteur " + dit(!e0.CompteurFps) + ", diagnostic de la carte " + dit(!e0.DiagCarte) + " : écrits dans lanceur-reglages.json et dans le fichier de l'outil, relus par le pont");
                        Ecrire("      fichier de l'outil après cet aller : " + string.Join(" | ", t1));
                        string retour = appliquer(preRetour, e0.PleinEcran, e0.CompteurFps, e0.DiagCarte);
                        Verif("pont : appliquer dans l'autre sens (le fichier de l'outil ne masque pas le choix)", retour == null,
                            retour ?? "préréglage « " + preRetour + " », plein écran " + dit(e0.PleinEcran) + ", compteur " + dit(e0.CompteurFps) + ", diagnostic de la carte " + dit(e0.DiagCarte) + " : comme au départ");
                        JsonObjet j2 = ReglagesLanceur.Lire(installe);
                        string[] t2 = lignesOutil();
                        // (SeriesX : les trois choix du préréglage Series X, que le lanceur garde quand on le quitte.)
                        var choix = new List<string> { "PleinEcran", "CompteurFps", "DiagCarte", "SeriesX" };
                        if (!connu) choix.Add("Prereglage");
                        string[] ajoutables = { "Prereglage", "Profil", "SeriesX", "MaterielVu", "DlssImpose" };
                        List<string> enPlus = j2 == null ? new List<string>() : j2.Where(kv => !j0.Contient(kv.Key)).Select(kv => kv.Key).ToList();
                        List<string> clesChangees = j0.Where(kv => !choix.Contains(kv.Key) && (j2 == null || !j2.Contient(kv.Key) || Json.Ecrire(kv.Value, false) != Json.Ecrire(j2[kv.Key], false))).Select(kv => kv.Key).ToList();
                        bool memesLignes = t0.OrderBy(l => l, StringComparer.Ordinal).SequenceEqual(t2.OrderBy(l => l, StringComparer.Ordinal));
                        Verif("après l'aller et le retour, tous les autres réglages sont ceux du départ", j2 != null && clesChangees.Count == 0 && memesLignes && enPlus.All(k => Array.IndexOf(ajoutables, k) >= 0),
                            j0.Count + " clés au départ, " + (j2 == null ? 0 : j2.Count) + " à la fin (en plus : " + (enPlus.Count == 0 ? "aucune" : string.Join(", ", enPlus)) + ") ; autres clés changées : " + (clesChangees.Count == 0 ? "aucune" : string.Join(", ", clesChangees))
                            + " ; fichier de l'outil : " + t0.Length + " lignes au départ, " + t2.Length + " à la fin, " + (memesLignes ? "les mêmes" : "différentes : " + string.Join(" | ", t2.Except(t0).Concat(t0.Except(t2).Select(l => "(disparue) " + l)))));
                    }
                    else Verif("pont : état avant « appliquer »", false, e0.Valide ? "lanceur-reglages.json ne se lit pas" : e0.Erreur);
                }
                else Ecrire("(lanceur.ps1 absent du modèle : pont non essayé)");

                // ---------- Rapport ----------
                Titre("Rapport");
                if (plantage == null) plantage = Plantages.Analyser(installe);
                ResultatRapport rap = Rapport.Creer(installe, Path.Combine(d, "rapports"), dRepli, plantage);
                bool sansJeu = false;
                var noms = new List<string>();
                if (rap.Reussi)
                    using (ZipArchive zip = ZipFile.OpenRead(rap.Fichier))
                    {
                        foreach (ZipArchiveEntry z in zip.Entries) noms.Add(z.FullName + " (" + z.Length + " octets)");
                        sansJeu = !zip.Entries.Any(z => z.FullName.EndsWith(".rpf", StringComparison.OrdinalIgnoreCase) || z.FullName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || z.FullName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || z.FullName.IndexOf("cache", StringComparison.OrdinalIgnoreCase) >= 0);
                    }
                Verif("rapport créé, sans fichier du jeu ni cache", rap.Reussi && sansJeu && noms.Any(n => n.StartsWith("diagnostic.txt", StringComparison.Ordinal)) && noms.Any(n => n.StartsWith("diagnostic.json", StringComparison.Ordinal)), rap.Reussi ? Hnh.Texte.Taille(rap.Taille) + " : " + string.Join(", ", noms) : rap.Erreur);

                // ---------- Ambiance : ce qui bouge s'arrête quand il le faut ----------
                // (Sans fenêtre : la vue est construite hors écran ; on lui dit si la fenêtre est au
                // premier plan, si le jeu tourne et si Windows affiche les animations, et on demande à
                // WPF combien de propriétés portent une horloge d'animation.)
                Titre("Ambiance et animations");
                bool ambJeu = false, ambWindows = true;
                Programmes.JeuEnCoursEssai = () => ambJeu;
                Ambiance.PermisesEssai = () => ambWindows;
                try
                {
                    Verif("les styles se lisent avec et sans les fondus des boutons", Ui.LireTheme(true).Count > 0 && Ui.LireTheme(false).Count > 0);
                    var ambVue = new VuePrincipale();
                    Ambiance amb = ambVue.Ambiance;
                    Func<string> ambEtat = () => amb.Animees + " propriété(s) animée(s) sur " + amb.Pistes + ", " + ambVue.Decor.CouchesEnImages + " couche(s) du décor gardée(s) en image sur " + ambVue.Decor.Couches;
                    Verif("ambiance : un seul scénario, limité à 30 images par seconde", amb.Pistes == ambVue.Decor.Mouvements.Count + 2 && amb.Pistes >= 10 && amb.CadenceVoulue == 30, amb.Pistes + " pistes, cadence demandée : " + amb.CadenceVoulue);
                    Verif("ambiance arrêtée tant que la fenêtre n'est pas au premier plan", !amb.EnMarche && amb.Animees == 0 && ambVue.Decor.CouchesEnImages == 0 && !amb.Ponctuelles, ambEtat());
                    amb.Constater(true);
                    Verif("ambiance en marche : fenêtre au premier plan, jeu arrêté, animations de Windows activées", amb.EnMarche && amb.Animees == amb.Pistes && ambVue.Decor.CouchesEnImages == ambVue.Decor.Couches && amb.Ponctuelles, ambEtat());
                    double[] ambRepos = amb.Valeurs();
                    amb.AllerA(TimeSpan.FromSeconds(2));
                    double[] ambV2 = amb.Valeurs();
                    int ambBougees = 0;
                    for (int i = 0; i < ambV2.Length; i++) if (Math.Abs(ambV2[i] - ambRepos[i]) > 1e-6) ambBougees++;
                    ambJeu = true;
                    amb.Constater(true);
                    double[] ambFige = amb.Valeurs();
                    bool ambFigees = ambFige.Length == ambV2.Length;
                    for (int i = 0; ambFigees && i < ambFige.Length; i++) if (Math.Abs(ambFige[i] - ambV2[i]) > 1e-9) ambFigees = false;
                    Verif("ambiance arrêtée quand le jeu est marqué en cours : horloges retirées, chaque élément figé où il était", !amb.EnMarche && amb.Animees == 0 && amb.Etat == System.Windows.Media.Animation.ClockState.Stopped && ambVue.Decor.CouchesEnImages == 0 && ambFigees && !amb.Ponctuelles,
                        ambEtat() + " ; placée à 2 s avant l'arrêt, " + ambBougees + " piste(s) sur " + amb.Pistes + " avaient quitté leur valeur de repos");
                    ambJeu = false;
                    amb.Constater(true);
                    Verif("ambiance repartie quand le jeu n'est plus là, du même instant", amb.EnMarche && amb.Animees == amb.Pistes && Math.Abs(amb.Instant.TotalSeconds - 2) < 0.05, ambEtat() + " ; instant de reprise : " + amb.Instant.TotalSeconds.ToString("0.###", Hnh.Texte.Inv) + " s");
                    amb.Constater(false);
                    Verif("ambiance arrêtée quand la fenêtre n'est plus au premier plan (derrière une autre, réduite ou cachée)", !amb.EnMarche && amb.Animees == 0 && ambVue.Decor.CouchesEnImages == 0 && !amb.Ponctuelles, ambEtat());
                    amb.Constater(true);
                    bool ambRepartie = amb.EnMarche;
                    ambWindows = false;
                    amb.Evaluer();
                    Verif("ambiance arrêtée quand Windows n'affiche pas les animations", ambRepartie && !amb.EnMarche && amb.Animees == 0 && !amb.Ponctuelles, ambEtat());
                    ambWindows = true;
                    amb.Constater(false);
                }
                finally
                {
                    Programmes.JeuEnCoursEssai = () => false;
                    Ambiance.PermisesEssai = null;
                }

                EssaiPartage(d, origine, source);
                EssaiSansAutrePc(d, origine, source);
            }
            catch (Exception x)
            {
                Verif("essai interrompu par une erreur", false, x.ToString());
            }
            finally
            {
                Copie.PointDeControle = null;
                Installation.PlaceLibreEssai = null;
            }
            Ecrire("");
            Ecrire("RÉSULTAT : " + reussis + " contrôle(s) bon(s), " + echecs + " en échec, en " + chrono.Elapsed.TotalSeconds.ToString("0", Hnh.Texte.Inv) + " s.");
            return echecs;
        }

        // ---------- (1.5.3, décision I) Ce PC ne donne plus rien et ne prend plus rien sur un autre PC ----------
        // L'interrupteur fermé comme dans le launcher (EntrePc.PermisEssai = false le temps de ces contrôles) : aucune
        // source sur un autre PC, aucune recherche, aucun partage ne démarre (aucun port), aucun examen d'un PC qui partage.
        static void EssaiSansAutrePc(string d, string origine, string source)
        {
            Titre("1.5.3 : ce PC ne donne plus rien, et ne prend plus rien sur un autre PC");
            bool avant = EntrePc.PermisEssai;
            System.Net.IPEndPoint[] ciblesAvant = Decouverte.CiblesEssai;
            EntrePc.PermisEssai = false;
            // (Revue de la 1.5.3, M6 : si une garde cassait, rien ne partirait en diffusion, seulement vers 127.0.0.1.)
            Decouverte.CiblesEssai = new[] { new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, AdresseReseau.PortParDefaut) };
            try
            {
                Verif("l'interrupteur est fermé dans ce launcher (EntrePc.Permis = false)", !EntrePc.Permis);
                ISourceFichiers sr = Sources.Ouvrir(AdresseReseau.Ecrire("127.0.0.1", AdresseReseau.PortParDefaut), null);
                ISourceFichiers su = Sources.Ouvrir(@"\\PC-ESSAI\partage\source", null);
                ISourceFichiers sl = Sources.Ouvrir(source, null);
                Verif("une source sur un autre PC (adresse du partage, dossier \\\\PC\\…) n'est plus ouverte ; un dossier de ce PC, si",
                    sr == null && su == null && sl is SourceDossier && EntrePc.DUnAutrePc(@"\\PC-ESSAI\x") && !EntrePc.DUnAutrePc(source),
                    "adresse : " + (sr == null ? "refusée" : "OUVERTE") + ", \\\\PC : " + (su == null ? "refusé" : "OUVERT") + ", dossier local : " + (sl is SourceDossier ? "ouvert" : "refusé"));
                var chrono = Stopwatch.StartNew();
                List<PcPartage> trouves = Decouverte.Chercher(AdresseReseau.PortParDefaut, 1500);
                Verif("« Chercher les PC » : rien n'est envoyé, personne n'est cherché", trouves.Count == 0 && chrono.ElapsedMilliseconds < 500, chrono.ElapsedMilliseconds + " ms");
                string refus = "";
                int port = -1;
                using (var s = new ServeurPartage(origine, CodePartage.Nouveau(), Protocole.Octets(16), System.Net.IPAddress.Loopback, 0))
                {
                    s.Construire(new Suivi(), CancellationToken.None);
                    try { s.Demarrer(); } catch (InvalidOperationException x) { refus = x.Message; }
                    port = s.Port;
                }
                Verif("le partage ne démarre pas, même appelé : aucun port en écoute", refus.Length > 0 && port <= 0, refus + " ; port " + port);
                string examen;
                try { InstallJeu.Examiner(AdresseReseau.Ecrire("127.0.0.1", AdresseReseau.PortParDefaut), CodePartage.Nouveau(), null, new Suivi(), CancellationToken.None); examen = "EXAMINÉ"; }
                catch (InstallRefusee x) { examen = x.Message; }
                Verif("l'installation du jeu depuis un autre PC est refusée avant tout envoi", examen == "Le jeu ne vient plus d'un autre PC.", examen);
                var mL = new Manifeste { LauncherVersion = "99.0.0", LauncherSha256 = new string('a', 64), LauncherTaille = 1 };
                var autrePc = new SourceReseau("127.0.0.1", AdresseReseau.PortParDefaut, CodePartage.Nouveau(), "");
                MajProposee pL = MajLanceur.Chercher(mL, autrePc, null);
                string refusL = MajLanceur.Lancer(autrePc, mL, null, "", null, CancellationToken.None);
                Verif("le launcher ne se met plus à jour depuis un autre PC (ni proposé, ni lancé), sans rien envoyer", !pL.Disponible && refusL != null && refusL.Contains("autre PC"), pL.Phrase + " | " + refusL);
                // (Une écoute d'essai sur 127.0.0.1, dans ce processus d'essai : si une connexion partait, elle y arriverait.)
                var ecoute = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
                ecoute.Start();
                string connexion;
                bool rienRecu;
                try
                {
                    int portEcoute = ((System.Net.IPEndPoint)ecoute.LocalEndpoint).Port;
                    try { new SourceReseau("127.0.0.1", portEcoute, CodePartage.Nouveau(), "127.0.0.1").LireManifeste(); connexion = "LU"; }
                    catch (Exception x) { connexion = x.GetType().Name + " : " + x.Message; }
                    rienRecu = !ecoute.Pending();
                }
                finally { ecoute.Stop(); }
                Verif("aucune connexion vers un autre PC n'est même tentée (une écoute d'essai sur 127.0.0.1 ne reçoit rien)",
                    rienRecu && connexion.StartsWith("IOException : ") && connexion.Contains(EntrePc.Phrase), connexion + (rienRecu ? " ; 0 connexion reçue" : " ; CONNEXION REÇUE"));
                // (Revue de la 1.5.3, M2 : la ligne de commande aussi. Chemins vers 127.0.0.1, au cas où une garde casserait.)
                string packReseau = InstallUnClic.PaquetValide(@"\\127.0.0.1\hnh-essai-absent\paquet");
                BilanPreparation prep = Installation.PreparerSource(new OptionsPreparation { Installation = origine, Source = @"\\127.0.0.1\hnh-essai-absent\source" }, null, CancellationToken.None);
                ResultatInstallation inst = InstallUnClic.Installer(new OptionsInstallation { Choisi = Path.Combine(d, "jeu-absent"), Destination = Path.Combine(d, "jamais-installe"), Paquet = @"\\127.0.0.1\hnh-essai-absent\paquet" }, null, new Suivi(), CancellationToken.None);
                Verif("ligne de commande : ni pack ni source préparée sur un autre PC (--paquet, pack à côté de l'exe, --preparer-source)",
                    packReseau == null && !prep.Reussi && prep.Message.StartsWith("Ce dossier est sur un autre PC") && !inst.Reussi && inst.Message.StartsWith("Ce dossier est sur un autre PC") && !Directory.Exists(Path.Combine(d, "jamais-installe")),
                    "pack : " + (packReseau ?? "refusé") + " | préparer : " + prep.Message + " | installer : " + inst.Message);
                Verif("les conseils de l'installation ne parlent plus du PC qui partage", !InstallUnClic.ApporteParHnh.Contains("PC qui partage") && !InstallUnClic.ApporteParHnh.Contains("HNH-Setup.zip"), InstallUnClic.ApporteParHnh);
            }
            finally { EntrePc.PermisEssai = avant; Decouverte.CiblesEssai = ciblesAvant; }
        }

        // ---------- Le partage des mises à jour par le réseau de la maison ----------
        // Tout passe par la boucle locale (127.0.0.1) : aucun paquet ne sort de ce PC, aucune
        // écoute sur le réseau, donc aucune question de Windows. Le code tiré n'est jamais écrit.
        static void EssaiPartage(string d, string origine, string source)
        {
            Titre("Partage des mises à jour (boucle locale : la maison, et Radmin VPN simulé)");
            string raison;

            // Le code, les adresses, les adresses admises, le chiffrement.
            string code = CodePartage.Nouveau();
            Verif("code : 10 caractères sans 0, 1, I ni O, relu sous les formes qu'on tape", code.Length == 10 && code.All(ch => CodePartage.Alphabet.IndexOf(ch) >= 0)
                && CodePartage.Normaliser(CodePartage.Afficher(code).ToLowerInvariant()) == code && CodePartage.Normaliser(" " + code.Substring(0, 5) + " " + code.Substring(5) + " ") == code
                && CodePartage.Normaliser("ABCDE-FGHI0") == null && CodePartage.Normaliser("ABCDE") == null && CodePartage.Afficher(code).Length == 11, "forme affichée : XXXXX-XXXXX");
            string protege = CodePartage.Proteger(code);
            Verif("code gardé chiffré pour ce compte Windows (DPAPI)", protege.Length > 0 && !protege.Contains(code) && CodePartage.Lire(protege) == code && CodePartage.Lire("pas-du-base64") == "");
            string h;
            int p;
            bool lu = AdresseReseau.Lire("hnh://PC-SALON:51573", out h, out p) && h == "PC-SALON" && p == 51573;
            var saisies = new[]
            {
                Tuple.Create("PC-SALON", "hnh://PC-SALON:51573"), Tuple.Create("192.168.1.20", "hnh://192.168.1.20:51573"), Tuple.Create("192.168.1.20:6000", "hnh://192.168.1.20:6000"),
                Tuple.Create("fe80::1", "hnh://[fe80::1]:51573"), Tuple.Create("hnh://[fe80::1%12]:51573", "hnh://[fe80::1%12]:51573"), Tuple.Create("hnh://pc-salon", "hnh://pc-salon:51573"),
                Tuple.Create("pc salon", (string)null), Tuple.Create("\\\\PC\\partage", (string)null), Tuple.Create("hnh://PC:99999", (string)null), Tuple.Create("", (string)null)
            };
            var fausses = saisies.Where(s => AdresseReseau.DepuisSaisie(s.Item1) != s.Item2).Select(s => "« " + s.Item1 + " » -> " + (AdresseReseau.DepuisSaisie(s.Item1) ?? "refusé")).ToList();
            Verif("adresses « hnh:// » : ce qu'on tape devient une adresse propre (ou est refusé)", lu && fausses.Count == 0 && AdresseReseau.Nom("hnh://PC-SALON:51573") == "PC-SALON" && Sources.Memes("hnh://pc-salon", "HNH://PC-SALON:51573"),
                fausses.Count == 0 ? saisies.Length + " saisies" : string.Join(" ; ", fausses));
            Func<string, bool> admise = s => Protocole.AdresseAdmise(System.Net.IPAddress.Parse(s));
            string[] oui = { "127.0.0.1", "10.1.2.3", "172.16.0.1", "172.31.255.255", "192.168.1.20", "169.254.3.4", "::1", "fe80::1", "fd12:3456::1", "::ffff:192.168.1.2" };
            string[] non = { "8.8.8.8", "172.32.0.1", "172.15.255.255", "192.169.0.1", "100.64.0.1", "2a01:e0a::1", "::ffff:8.8.8.8" };
            Verif("seules les adresses du réseau de la maison sont admises", oui.All(admise) && !non.Any(admise), "admises : " + string.Join(", ", oui) + " ; refusées : " + string.Join(", ", non));
            var z = new byte[16];
            using (var c = new Ctr(new byte[32])) c.Appliquer(z, 0, 16);
            byte[] clair = new byte[3 * 1024 * 1024 + 77];
            new Random(21).NextBytes(clair);
            byte[] cle32 = Protocole.Octets(32), entier = (byte[])clair.Clone(), morceaux = (byte[])clair.Clone();
            var swc = Stopwatch.StartNew();
            using (var c = new Ctr(cle32)) c.Appliquer(entier, 0, entier.Length);
            double debitCtr = entier.Length / 1048576.0 / Math.Max(1e-6, swc.Elapsed.TotalSeconds);
            using (var c = new Ctr(cle32))
            {
                var alea = new Random(5);
                int pos = 0;
                while (pos < morceaux.Length) { int n = Math.Min(morceaux.Length - pos, 1 + alea.Next(300000)); c.Appliquer(morceaux, pos, n); pos += n; }
            }
            bool memes = entier.SequenceEqual(morceaux);
            using (var c = new Ctr(cle32)) c.Appliquer(entier, 0, entier.Length);
            Verif("chiffrement AES-256 en mode compteur : valeur connue, mêmes octets quel que soit le découpage, réversible", Hnh.Texte.Hex(z).ToLowerInvariant() == "dc95c078a2408989ad48a21492842087" && memes && entier.SequenceEqual(clair),
                debitCtr.ToString("0") + " Mo/s");

            // Le PC qui partage (ici, le même PC, sur la boucle locale seulement).
            byte[] sel = Protocole.Octets(16);
            var serveur = new ServeurPartage(origine, code, sel, System.Net.IPAddress.Loopback, 0);
            try
            {
                var sw = Stopwatch.StartNew();
                OffrePartage offre = serveur.Construire(new Suivi(), CancellationToken.None);
                double premiere = sw.Elapsed.TotalSeconds;
                sw.Restart();
                serveur.Construire(new Suivi(), CancellationToken.None);
                double seconde = sw.Elapsed.TotalSeconds;
                offre = serveur.Offre;
                serveur.Demarrer();
                Decouverte.CiblesEssai = new[] { new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, serveur.PortUdp) };
                Verif("liste à partager faite, puis refaite sans rien relire", offre != null && offre.M.Fichiers.Count > 0 && seconde < premiere + 0.5, offre.M.Fichiers.Count + " fichiers, " + Hnh.Texte.Taille(offre.M.TailleTotale)
                    + " ; première fois " + premiere.ToString("0.00", Hnh.Texte.Inv) + " s, seconde " + seconde.ToString("0.00", Hnh.Texte.Inv) + " s ; port " + serveur.Port);
                BilanPreparation bp = Preparer(origine, source);
                Manifeste ms = LireManifeste(source);
                Func<Manifeste, string> resume = mm => string.Join("\n", mm.Fichiers.OrderBy(f => f.Chemin, StringComparer.OrdinalIgnoreCase).Select(f => f.Chemin + "|" + f.Taille + "|" + f.Sha256 + "|" + f.Partie));
                // (1.5.0, revue 37 point 3.4 : liste positive. Le partage ne donne que le jeu ; une source préparée garde tout.)
                Func<Manifeste, string> resumeJeu = mm => string.Join("\n", mm.Fichiers.Where(f => f.Partie == "jeu").OrderBy(f => f.Chemin, StringComparer.OrdinalIgnoreCase).Select(f => f.Chemin + "|" + f.Taille + "|" + f.Sha256 + "|" + f.Partie));
                Verif("liste positive : le partage ne donne que le jeu (chemins, tailles, empreintes comme une source préparée) ; ni l'outil, ni le launcher",
                    bp.Reussi && resume(offre.M) == resumeJeu(ms) && offre.M.Fichiers.All(f => f.Partie == "jeu") && !offre.M.AUnLauncher && ms.Fichiers.Any(f => f.Partie != "jeu") && ms.AUnLauncher,
                    offre.M.Fichiers.Count + " fichiers partagés, " + ms.Fichiers.Count + " dans la source préparée");

                List<PcPartage> trouves = Decouverte.Chercher(serveur.Port, 1500);
                Verif("le PC qui partage répond à la recherche", trouves.Count == 1 && trouves[0].Port == serveur.Port && trouves[0].Ip == "127.0.0.1" && trouves[0].Nom == Environment.MachineName, string.Join(", ", trouves.Select(x => x.Texte)));

                var src = new SourceReseau("127.0.0.1", serveur.Port, code);
                Verif("le PC qui partage répond avec le bon code", src.EstJoignable(out raison) && src.NomAnnonce == Environment.MachineName, raison ?? "nom annoncé : " + src.NomAnnonce);

                // L'installation complète, par le réseau.
                string installeR = Path.Combine(d, "installe-reseau");
                var er = new Etat { Racine = installeR, DossierSource = AdresseReseau.Ecrire("127.0.0.1", serveur.Port), Source = src, M = Manifeste.Lire(src.LireManifeste()) };
                er.Cache = CacheEmpreintes.Charger(installeR);
                Comparaison cr = Installation.Comparer(er.M, installeR, Controle.Immediat, er.Cache, null, CancellationToken.None);
                BilanCopie ir = Horizon.Installer(er, cr, new Suivi(), CancellationToken.None);
                Verif("installation complète par le réseau", ir.Copies == er.M.Fichiers.Count && ir.Echecs == 0, ir.Copies + " fichiers, " + Hnh.Texte.Taille(ir.Octets) + " en " + ir.Secondes.ToString("0.0", Hnh.Texte.Inv) + " s ("
                    + (ir.Octets / Mo / Math.Max(0.01, ir.Secondes)).ToString("0") + " Mo/s, chiffrés)" + (ir.Erreurs.Count > 0 ? " ; " + ir.Erreurs[0] : ""));
                Comparaison crv = Installation.Comparer(er.M, installeR, Controle.Complet, null, null, CancellationToken.None);
                Verif("vérification complète après l'installation par le réseau", crv.ToutBon, crv.Phrase());
                Verif("le launcher et l'outil ne passent plus par le partage (ils viennent de la publication signée)", !er.M.AUnLauncher && !File.Exists(Path.Combine(installeR, Appli.NomExe)) && !Directory.Exists(Path.Combine(installeR, "outil")));

                // Une mise à jour : le gros fichier change sur le PC qui partage ; la copie est arrêtée puis reprise.
                Thread.Sleep(2500);
                Remplir(Path.Combine(origine, "jeu", "gros.rpf"), 150 * Mo + 123, 505);
                string shaGros = Sha(Path.Combine(origine, "jeu", "gros.rpf"));
                er.M = Manifeste.Lire(src.LireManifeste());
                Comparaison cd = Installation.Comparer(er.M, installeR, Controle.Rapide, er.Cache, null, CancellationToken.None);
                Verif("la liste est refaite à la demande : 1 fichier à prendre, pas un de plus", cd.NombreACopier == 1 && cd.NombreADeterminer == 0 && er.M.Fichiers.First(f => f.Chemin == "jeu/gros.rpf").Sha256 == shaGros, cd.Phrase());
                var arret = new CancellationTokenSource();
                long vu = 0;
                Copie.PointDeControle = (dest, position) => { if (position >= 70 * Mo && vu == 0) { vu = position; arret.Cancel(); } };
                BilanCopie ia = Horizon.Installer(er, cd, new Suivi(), arret.Token);
                Copie.PointDeControle = null;
                string grosR = Path.Combine(installeR, "jeu", "gros.rpf");
                long partiel = File.Exists(grosR + Copie.Suffixe) ? new FileInfo(grosR + Copie.Suffixe).Length : -1;
                Verif("copie par le réseau arrêtée au milieu du gros fichier", ia.Annule && ia.Copies == 0 && partiel >= 64 * Mo, "arrêt demandé à " + Hnh.Texte.Nombre(vu) + " octets ; fichier partiel : " + Hnh.Texte.Nombre(partiel) + " octets");
                Comparaison cd2 = Installation.Comparer(er.M, installeR, Controle.Rapide, er.Cache, null, CancellationToken.None);
                BilanCopie ib = Horizon.Installer(er, cd2, new Suivi(), CancellationToken.None);
                Verif("reprise par le réseau où elle en était", ib.Copies == 1 && ib.Repris == 1 && ib.Octets == 150 * Mo + 123 - 64 * Mo && Sha(grosR) == shaGros && !File.Exists(grosR + Copie.Suffixe),
                    Hnh.Texte.Nombre(ib.Octets) + " octets pris au lieu de " + Hnh.Texte.Nombre(150 * Mo + 123));

                // Ce qui doit être refusé.
                var faux = new SourceReseau("127.0.0.1", serveur.Port, CodePartage.Nouveau());
                bool fauxRefuse = !faux.EstJoignable(out raison) && faux.DernierRefus == "CODE";
                Verif("un code faux est refusé", fauxRefuse, raison);
                for (int i = 0; i < 4; i++) faux.EstJoignable(out raison);
                bool bloque = !src.EstJoignable(out raison) && raison != null && raison.Contains("trop de codes faux");
                Verif("après 5 codes faux, ce PC est refusé un moment, même avec le bon code", bloque, raison);
                serveur.OublierEchecs();
                Verif("après l'attente, le bon code repasse", src.EstJoignable(out raison), raison ?? "");

                string horsListe = null, remonte = null;
                try { using (src.Ouvrir("fichiers\\outil\\lanceur-reglages.json", 0)) { } } catch (IOException x) { horsListe = x.Message; }
                try { using (src.Ouvrir("..\\..\\..\\Windows\\win.ini", 0)) { } } catch (IOException x) { remonte = x.Message; }
                Verif("un fichier hors de la liste est refusé (réglages propres au PC, chemin qui remonte)", horsListe != null && horsListe.Contains("pas dans la liste") && remonte != null && remonte.Contains("pas dans la liste"), horsListe + " | " + remonte);

                byte[] cle = CodePartage.Cle(code, sel);
                bool premierBon = false, rejeuRefuse = false, chiffre = false, dechiffre = false, codeSeul = false, accueilV2 = false;
                string premiereLigne, demande;
                using (var l1 = Ouvrir(serveur.Port))
                using (var eph = new Ephemere())
                {
                    premiereLigne = Protocole.Entete + " " + eph.Publique;
                    l1.EcrireLigne(premiereLigne);
                    string[] a1 = l1.LireLigne().Split(' ');
                    accueilV2 = a1.Length == 6 && a1[1] == "2" && Ephemere.Lire(a1[4]) != null && a1[4] != eph.Publique;
                    string nc = Protocole.Alea();
                    byte[] ks = Protocole.CleSession(cle, a1[2], a1[3], nc, eph.Publique, a1[4], eph.Secret(a1[4]));
                    demande = "BONJOUR - - " + nc + " " + Protocole.MacDemande(ks, a1[2], a1[3], nc, "BONJOUR", "-", "-");
                    l1.EcrireLigne(demande);
                    string r1 = l1.LireLigne();
                    premierBon = r1 != null && r1.StartsWith("OK ", StringComparison.Ordinal);
                }
                using (var l2 = Ouvrir(serveur.Port))
                {
                    // (La même première ligne et la même demande, mot pour mot : le PC qui partage tire
                    // une autre clé de connexion, la signature ne vaut plus rien.)
                    l2.EcrireLigne(premiereLigne);
                    l2.LireLigne();
                    l2.EcrireLigne(demande);
                    string r2 = l2.LireLigne();
                    rejeuRefuse = r2 != null && r2.StartsWith("ERR CODE", StringComparison.Ordinal);
                }
                serveur.OublierEchecs();
                Verif("protocole 2 : une clé de connexion de chaque côté ; une connexion rejouée mot pour mot est refusée", accueilV2 && premierBon && rejeuRefuse);
                using (var l3 = Ouvrir(serveur.Port))
                using (var eph = new Ephemere())
                {
                    l3.EcrireLigne(Protocole.Entete + " " + eph.Publique);
                    string[] a3 = l3.LireLigne().Split(' ');
                    string nc3 = Protocole.Alea();
                    byte[] ks = Protocole.CleSession(cle, a3[2], a3[3], nc3, eph.Publique, a3[4], eph.Secret(a3[4]));
                    string arg3 = Protocole.B64("fichiers\\jeu\\petit.rpf");
                    l3.EcrireLigne("FICHIER " + arg3 + " 0 " + nc3 + " " + Protocole.MacDemande(ks, a3[2], a3[3], nc3, "FICHIER", arg3, "0"));
                    string r3 = l3.LireLigne();
                    var brut = new byte[65536];
                    int lus = 0;
                    while (r3 != null && r3.StartsWith("OK ", StringComparison.Ordinal) && lus < brut.Length) { int n = l3.Lire(brut, lus, brut.Length - lus); if (n <= 0) break; lus += n; }
                    byte[] vrai = new byte[brut.Length];
                    using (var f = File.OpenRead(Path.Combine(origine, "jeu", "petit.rpf"))) f.Read(vrai, 0, vrai.Length);
                    chiffre = lus == brut.Length && !brut.SequenceEqual(vrai);
                    // Le code seul, sans la clé de la connexion (ce qu'aurait quelqu'un qui a enregistré
                    // ce qui passe et qui connaît le code) : rien ne se déchiffre.
                    byte[] avecCode = (byte[])brut.Clone();
                    using (var c = new Ctr(Protocole.CleChiffre(cle, a3[3], nc3))) c.Appliquer(avecCode, 0, avecCode.Length);
                    codeSeul = !avecCode.SequenceEqual(vrai);
                    using (var c = new Ctr(Protocole.CleChiffre(ks, a3[3], nc3))) c.Appliquer(brut, 0, brut.Length);
                    dechiffre = brut.SequenceEqual(vrai);
                }
                Verif("ce qui passe sur le réseau est chiffré : la clé de la connexion le déchiffre, le code seul non", chiffre && dechiffre && codeSeul);
                string refusPoint;
                using (var l4 = Ouvrir(serveur.Port))
                using (var eph = new Ephemere())
                {
                    byte[] b = Convert.FromBase64String(eph.Publique);
                    b[71] ^= 1;
                    l4.EcrireLigne(Protocole.Entete + " " + Convert.ToBase64String(b));
                    refusPoint = l4.LireLigne();
                }
                Verif("une clé de connexion qui n'est pas un point de la courbe est refusée d'emblée", refusPoint != null && refusPoint.StartsWith("ERR DEMANDE", StringComparison.Ordinal), refusPoint);

                // Un PC qui répond à la place de l'autre sans connaître le code.
                using (var faussaire = new ServeurPartage(origine, CodePartage.Nouveau(), Protocole.Octets(16), System.Net.IPAddress.Loopback, 0))
                {
                    faussaire.Construire(new Suivi(), CancellationToken.None);
                    faussaire.AccepterToutEssai = true;
                    faussaire.Demarrer();
                    var versFaussaire = new SourceReseau("127.0.0.1", faussaire.Port, code);
                    string r2 = null;
                    bool refuse = !versFaussaire.EstJoignable(out raison) && raison != null && raison.Contains("ne connaît pas le code");
                    try { versFaussaire.LireManifeste(); } catch (IOException x) { r2 = x.Message; }
                    Verif("un PC qui répond sans connaître le code est refusé (sa réponse n'est pas signée avec ce code)", refuse && r2 != null && r2.Contains("ne connaît pas le code"), raison);
                }

                // Pendant une partie sur le PC qui partage : rien n'est envoyé ; la dernière liste, si.
                Programmes.JeuEnCoursEssai = () => true;
                try
                {
                    bool joignable = src.EstJoignable(out raison);
                    string pendantJeu = null, liste = null;
                    try { using (src.Ouvrir("fichiers\\jeu\\petit.rpf", 0)) { } } catch (IOException x) { pendantJeu = x.Message; }
                    try { liste = src.LireManifeste(); } catch (IOException) { }
                    Verif("pendant une partie, aucun fichier n'est envoyé (la liste, si)", !joignable && src.RepondMaisOccupe && pendantJeu != null && pendantJeu.Contains("le jeu tourne") && liste != null, raison + " | " + pendantJeu);
                }
                finally { Programmes.JeuEnCoursEssai = () => false; }

                // Un fichier qui change sur le PC qui partage après sa liste : refusé, puis repris dans la liste suivante.
                Remplir(Path.Combine(origine, "jeu", "moyen.rpf"), 40 * Mo + 5, 606);
                string change = null;
                try { using (src.Ouvrir("fichiers\\jeu\\moyen.rpf", 0)) { } } catch (IOException x) { change = x.Message; }
                Manifeste apres = Manifeste.Lire(src.LireManifeste());
                Verif("un fichier changé depuis la liste est refusé, puis la nouvelle liste le donne", change != null && change.Contains("a changé") && apres.Fichiers.First(f => f.Chemin == "jeu/moyen.rpf").Sha256 == Sha(Path.Combine(origine, "jeu", "moyen.rpf")), change);

                // La page pour le navigateur : où prendre le launcher (GitHub), et aucun fichier sans le code (1.5.0).
                using (var wc = new System.Net.WebClient { Proxy = null, Encoding = Encoding.UTF8 })
                {
                    string racineWeb = "http://127.0.0.1:" + serveur.Port + "/";
                    string page = wc.DownloadString(racineWeb);
                    Func<string, bool> introuvable = chemin =>
                    {
                        try { wc.DownloadData(racineWeb + chemin); return false; }
                        catch (System.Net.WebException x) { var rep = x.Response as System.Net.HttpWebResponse; return rep != null && rep.StatusCode == System.Net.HttpStatusCode.NotFound; }
                    };
                    bool sansLauncher = introuvable(Uri.EscapeDataString(Appli.NomExe)) && introuvable("launcher"), sansJeu = introuvable("fichiers/jeu/petit.rpf");
                    Verif("la page pour le navigateur dit où prendre le launcher (dépôt hnh-build) et ne donne aucun fichier sans le code, ni le launcher ni le jeu",
                        page.Contains("hnh-build") && !page.Contains("Télécharger le launcher") && sansLauncher && sansJeu, "launcher et fichier du jeu demandés sans code : 404");
                }

                EssaiParVpn(serveur, src, code);

                serveur.Arreter();
                Verif("partage arrêté : plus rien ne répond", !src.EstJoignable(out raison), raison);
            }
            finally
            {
                serveur.Dispose();
                Decouverte.CiblesEssai = null;
                Copie.PointDeControle = null;
                Programmes.JeuEnCoursEssai = () => false;
            }

            ReglagesAppli rg = ReglagesAppli.Charger();
            string vpnAvant = rg.PartageVpn;
            rg.PartageVpn = Reseaux.Radmin;
            rg.Enregistrer();
            bool reluVpn = ReglagesAppli.Charger().PartageVpn == Reseaux.Radmin;
            rg.PartageVpn = "Tailscale";
            rg.Enregistrer();
            bool autreRefuse = ReglagesAppli.Charger().PartageVpn == "";
            rg.PartageVpn = vpnAvant;
            rg.Enregistrer();
            Verif("réglage « partager aussi par Radmin VPN » gardé et relu ; un autre VPN n'est pas accepté", reluVpn && autreRefuse);

            EssaiEphemere();
            EssaiReseaux();
        }

        // Le même PC qui partage, vu par Radmin VPN : chaque connexion et chaque question de la
        // recherche sont dites venir de la carte de Radmin VPN (rien ne sort de la boucle locale).
        static void EssaiParVpn(ServeurPartage serveur, SourceReseau src, string code)
        {
            string raison;
            serveur.ParEssai = ip => Reseaux.Radmin;
            try
            {
                var parVpn = new SourceReseau("127.0.0.1", serveur.Port, code);
                bool fermee = !parVpn.EstJoignable(out raison) && raison != null && raison.Contains("a fermé la connexion");
                int reponses = Decouverte.Chercher(serveur.Port, 800).Count;
                Verif("Radmin VPN non permis sur le PC qui partage : connexion fermée sans un mot, pas de réponse à la recherche", fermee && reponses == 0, raison);

                serveur.Vpns = new[] { Reseaux.Radmin };
                string accueil;
                using (var l = Ouvrir(serveur.Port))
                using (var eph = new Ephemere())
                {
                    l.EcrireLigne(Protocole.Entete + " " + eph.Publique);
                    accueil = l.LireLigne();
                }
                List<PcPartage> vus = Decouverte.Chercher(serveur.Port, 1500);
                bool passe = parVpn.EstJoignable(out raison);
                Verif("Radmin VPN permis : le bon code passe ; ni l'accueil ni la recherche ne donnent le nom de ce PC avant le code",
                    passe && accueil != null && accueil.EndsWith(" -", StringComparison.Ordinal) && vus.Count == 1 && vus[0].Nom == "" && parVpn.NomAnnonce == Environment.MachineName,
                    (raison ?? "nom donné après le code : " + parVpn.NomAnnonce) + " ; recherche : " + string.Join(", ", vus.Select(x => x.Texte)));

                bool pageFermee = false;
                using (var wc = new System.Net.WebClient { Proxy = null })
                {
                    try { wc.DownloadString("http://127.0.0.1:" + serveur.Port + "/"); }
                    catch (System.Net.WebException) { pageFermee = true; }
                }
                Verif("par Radmin VPN, pas de page pour le navigateur (rien sans le code)", pageFermee);

                string apresRetrait = "pas coupée";
                using (var l = Ouvrir(serveur.Port))
                using (var eph = new Ephemere())
                {
                    l.EcrireLigne(Protocole.Entete + " " + eph.Publique);
                    l.LireLigne();
                    serveur.Vpns = new string[0];
                    try { l.EcrireLigne("BONJOUR - - " + Protocole.Alea() + " " + new string('0', 64)); apresRetrait = l.LireLigne(); }
                    catch (IOException) { apresRetrait = null; }
                }
                Verif("Radmin VPN retiré pendant une connexion : elle est coupée tout de suite", apresRetrait == null, apresRetrait ?? "coupée");

                serveur.Vpns = new[] { Reseaux.Radmin };
                var fauxVpn = new SourceReseau("127.0.0.1", serveur.Port, CodePartage.Nouveau());
                for (int i = 0; i < ServeurPartage.EchecsVpnMax; i++)
                {
                    // (Le refus par adresse, après 5 codes faux, est levé en chemin : seul le compte du VPN monte.)
                    if (i % 4 == 0) serveur.OublierEchecs();
                    fauxVpn.EstJoignable(out raison);
                }
                serveur.OublierEchecs();
                bool suspendu = serveur.VpnSuspenduJusqua.HasValue && !parVpn.EstJoignable(out raison) && raison != null && raison.Contains("trop de codes faux") && Decouverte.Chercher(serveur.Port, 800).Count == 0;
                string etat = serveur.EtatTexte();
                serveur.ParEssai = ip => "";
                string raisonMaison;
                bool maison = src.EstJoignable(out raisonMaison);
                Verif(ServeurPartage.EchecsVpnMax + " codes faux par Radmin VPN en 24 heures : plus rien n'y passe, même le bon code ; la maison n'est pas touchée",
                    suspendu && maison && etat.Contains("Trop de codes faux venus de Radmin VPN"), (raison ?? "") + " | " + (raisonMaison ?? etat));
                serveur.ParEssai = ip => Reseaux.Radmin;
                serveur.OublierEchecs(true);
                Verif("compte des codes faux par Radmin VPN remis à zéro : le bon code repasse", parVpn.EstJoignable(out raison), raison ?? "");
            }
            finally
            {
                serveur.ParEssai = null;
                serveur.Vpns = new string[0];
                serveur.OublierEchecs(true);
            }
        }

        // Les clés de connexion (Diffie-Hellman, P-256).
        static void EssaiEphemere()
        {
            using (var a = new Ephemere())
            using (var b = new Ephemere())
            {
                byte[] sa = a.Secret(b.Publique), sb = b.Secret(a.Publique);
                byte[] blob = Convert.FromBase64String(a.Publique);
                Func<byte[], bool> lue = o => Ephemere.Lire(Convert.ToBase64String(o)) != null;
                byte[] y = (byte[])blob.Clone();
                y[60] ^= 0x10;
                byte[] court = blob.Take(71).ToArray();
                byte[] entete = (byte[])blob.Clone();
                entete[3] = 0x32;                                   // « ECK2 » : l'en-tête d'une clé privée
                byte[] horsP = (byte[])blob.Clone();
                for (int i = 8; i < 40; i++) horsP[i] = 0xFF;       // x plus grand que p
                bool bon = sa != null && sb != null && sa.Length == 32 && sa.SequenceEqual(sb) && a.Publique != b.Publique && lue(blob)
                    && !lue(y) && !lue(court) && !lue(entete) && !lue(horsP) && Ephemere.Lire("pas du base64 !") == null && Ephemere.Lire(new string('A', 300)) == null
                    && a.Secret(Convert.ToBase64String(y)) == null;
                Verif("clés de connexion : le même secret des deux côtés ; hors de la courbe, autre longueur, autre en-tête, coordonnée trop grande : refusées", bon);
            }
        }

        static System.Net.IPAddress Ip(string s) { return s == null ? null : System.Net.IPAddress.Parse(s); }

        // Par où passe une adresse, avec des cartes réseau inventées : la maison, Radmin VPN, un
        // autre VPN.
        static void EssaiReseaux()
        {
            Titre("Cartes réseau : la maison, Radmin VPN, les autres VPN (cartes inventées)");
            Func<string, int, CarteReseau.Adresse> ad = (s, n) => new CarteReseau.Adresse { Ip = Ip(s), Prefixe = n };
            var eth = new CarteReseau { Nom = "Ethernet", Description = "Intel(R) Ethernet Controller I225-V", Index4 = 11, Passerelle = true };
            eth.Adresses.Add(ad("192.168.1.10", 24));
            eth.Adresses.Add(ad("fe80::1234%11", 64));
            var radmin = new CarteReseau { Nom = "Radmin VPN", Description = "Famatech Radmin VPN Ethernet Adapter", Index4 = 17 };
            radmin.Vpn = Reseaux.VpnDe(radmin.Nom, radmin.Description, System.Net.NetworkInformation.NetworkInterfaceType.Ethernet);
            radmin.Adresses.Add(ad("26.10.20.30", 8));
            radmin.Adresses.Add(ad("fdfd::1a0a:141e", 64));
            var autre = new CarteReseau { Nom = "Tailscale", Description = "Tailscale Tunnel", Index4 = 20 };
            autre.Vpn = Reseaux.VpnDe(autre.Nom, autre.Description, System.Net.NetworkInformation.NetworkInterfaceType.Unknown);
            autre.Adresses.Add(ad("100.101.102.103", 32));
            Verif("cartes de VPN reconnues (Radmin VPN, Tailscale) ; une carte Ethernet ordinaire n'en est pas une", radmin.Vpn == Reseaux.Radmin && autre.Vpn == "Tailscale"
                && Reseaux.VpnDe(eth.Nom, eth.Description, System.Net.NetworkInformation.NetworkInterfaceType.Ethernet) == null
                && Reseaux.VpnDe("Connexion inconnue", "WAN Miniport (PPPOE)", System.Net.NetworkInformation.NetworkInterfaceType.Ppp) != null);
            Reseaux.CartesEssai = new List<CarteReseau> { eth, radmin, autre };
            try
            {
                // distant, adresse locale où la connexion arrive, Radmin VPN permis, attendu (« null » : refusée)
                string[][] cas =
                {
                    new[] { "192.168.1.20", "192.168.1.10", "non", "" }, new[] { "8.8.8.8", "192.168.1.10", "non", "null" }, new[] { "127.0.0.1", null, "non", "" },
                    new[] { "::ffff:192.168.1.20", "::ffff:192.168.1.10", "non", "" }, new[] { "fd12::5", "192.168.1.10", "non", "" },
                    new[] { "26.1.2.3", "26.10.20.30", "non", "null" }, new[] { "26.1.2.3", "26.10.20.30", "oui", Reseaux.Radmin },
                    new[] { "fdfd::1a01:203", "fdfd::1a0a:141e", "non", "null" }, new[] { "fdfd::1a01:203", "fdfd::1a0a:141e", "oui", Reseaux.Radmin },
                    new[] { "192.168.1.20", "26.10.20.30", "oui", "null" }, new[] { "10.0.0.5", "100.101.102.103", "oui", "null" },
                    new[] { "100.101.1.1", "100.101.102.103", "oui", "null" }, new[] { "192.168.1.20", "10.9.9.9", "non", "" }
                };
                var faux = new List<string>();
                foreach (string[] k in cas)
                {
                    string r = Reseaux.Classer(Ip(k[0]), Ip(k[1]), k[2] == "oui" ? new[] { Reseaux.Radmin } : new string[0]);
                    if ((r ?? "null") != k[3]) faux.Add(k[0] + " arrivée sur " + (k[1] ?? "?") + (k[2] == "oui" ? " (Radmin permis)" : "") + " : " + (r == null ? "refusée" : r.Length == 0 ? "maison" : r));
                }
                Verif("par où arrive une connexion : la maison (adresses privées), Radmin VPN seulement s'il est permis et sur son réseau, jamais un autre VPN ; fdfd:: de Radmin n'est plus pris pour la maison",
                    faux.Count == 0, faux.Count == 0 ? cas.Length + " cas" : string.Join(" ; ", faux));
                bool parIndex = Reseaux.ClasserParIndex(Ip("26.1.2.3"), 17, new[] { Reseaux.Radmin }) == Reseaux.Radmin && Reseaux.ClasserParIndex(Ip("26.1.2.3"), 17, new string[0]) == null
                    && Reseaux.ClasserParIndex(Ip("192.168.1.5"), 11, new string[0]) == "" && Reseaux.ClasserParIndex(Ip("192.168.1.5"), 99, new string[0]) == ""
                    && Reseaux.ClasserParIndex(Ip("10.0.0.5"), 20, new[] { Reseaux.Radmin }) == null;
                Verif("pareil pour une question de la recherche (la carte donnée par son numéro)", parIndex);
                bool joignables = Reseaux.Joignable(Ip("26.1.2.3")) == Reseaux.Radmin && Reseaux.Joignable(Ip("fdfd::1a01:203")) == Reseaux.Radmin && Reseaux.Joignable(Ip("192.168.1.20")) == ""
                    && Reseaux.Joignable(Ip("8.8.8.8")) == null && Reseaux.Joignable(Ip("100.101.1.1")) == null && Reseaux.Joignable(Ip("127.0.0.1")) == "";
                Verif("côté PC qui prend ses mises à jour : il ne demande qu'à la maison et au réseau Radmin VPN", joignables);
                List<string> ici = Protocole.AdressesIci(), parRadmin = Reseaux.AdressesVpn(Reseaux.Radmin);
                Verif("adresses montrées : celle de la maison d'un côté, celle de Radmin VPN de l'autre", ici.SequenceEqual(new[] { "192.168.1.10" }) && parRadmin.SequenceEqual(new[] { "26.10.20.30" }) && Reseaux.A(Reseaux.Radmin),
                    "maison : " + string.Join(", ", ici) + " ; Radmin VPN : " + string.Join(", ", parRadmin));
            }
            finally { Reseaux.CartesEssai = null; }
        }

        // Une connexion brute au PC qui partage (pour les essais du protocole lui-même).
        static Liaison Ouvrir(int port)
        {
            var t = new System.Net.Sockets.TcpClient(System.Net.Sockets.AddressFamily.InterNetwork);
            t.Connect(System.Net.IPAddress.Loopback, port);
            var l = new Liaison(t);
            l.Delai = 15000;
            return l;
        }

        // Le processus que l'essai tue : il copie, et s'arrête net quand le fichier partiel atteint --tuer-a octets.
        public static int CopieTuee(string d, Arguments a)
        {
            long seuil;
            if (!long.TryParse(a.Valeur("tuer-a"), out seuil)) return 3;
            Programmes.JeuEnCoursEssai = () => false;
            string source = Path.Combine(d, "source"), installe = Path.Combine(d, "installe");
            Manifeste m = LireManifeste(source);
            var e = new Etat { Racine = installe, DossierSource = source, Source = new SourceDossier(source), M = m };
            e.Cache = CacheEmpreintes.Charger(installe);
            Comparaison c = Installation.Comparer(m, installe, Controle.Rapide, e.Cache, null, CancellationToken.None);
            Copie.PointDeControle = (dest, position) =>
            {
                if (position < seuil) return;
                Journal.Info("ESSAI : arrêt net du processus de copie à " + position + " octets de " + dest);
                Process.GetCurrentProcess().Kill();
            };
            Horizon.Installer(e, c, new Suivi(), CancellationToken.None);
            return 0;
        }
    }
}
