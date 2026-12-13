// hnh-maj.exe : le petit programme qui met en place une nouvelle version de HNH Launcher.
// Il est porté par le launcher, posé dans le dossier temporaire et lancé sans fenêtre.
//   1. attend que le launcher se ferme ;
//   2. contrôle une dernière fois l'empreinte SHA-256 du nouvel exécutable ;
//   3. garde l'ancien sous « HNH Launcher.exe.ancien », met le nouveau à sa place ;
//   4. lance le nouveau, qui doit confirmer en créant le fichier « <jeton>.confirme » ;
//   5. sans confirmation dans le délai (30 s), ou s'il ne démarre pas : remet l'ancien et le
//      relance avec la raison de l'échec.
// Tout est noté dans le journal du launcher.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace HnhMaj
{
    static class Maj
    {
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool MoveFileEx(string lpExistingFileName, string lpNewFileName, int dwFlags);

        [DllImport("kernel32.dll")]
        static extern uint SetErrorMode(uint uMode);

        static string dossierJournal;

        static void Noter(string niveau, string message)
        {
            if (string.IsNullOrEmpty(dossierJournal)) return;
            string ligne = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + " [" + niveau + "] [mise à jour] " + message + Environment.NewLine;
            string f = Path.Combine(dossierJournal, "launcher-" + DateTime.Now.ToString("yyyyMMdd") + ".log");
            for (int essai = 0; essai < 6; essai++)
            {
                try
                {
                    Directory.CreateDirectory(dossierJournal);
                    bool neuf = !File.Exists(f);
                    using (var flux = new FileStream(f, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                    {
                        if (neuf) { byte[] bom = Encoding.UTF8.GetPreamble(); flux.Write(bom, 0, bom.Length); }
                        byte[] o = Encoding.UTF8.GetBytes(ligne);
                        flux.Write(o, 0, o.Length);
                    }
                    return;
                }
                catch (IOException) { Thread.Sleep(40); }
                catch { return; }
            }
        }

        static void Info(string m) { Noter("INFO ", m); }
        static void Alerte(string m) { Noter("ALERTE", m); }

        static string Sha256(string fichier)
        {
            using (var sha = new SHA256Cng())
            using (var f = new FileStream(fichier, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan))
            {
                var sb = new StringBuilder();
                foreach (byte b in sha.ComputeHash(f)) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        // Déplace un fichier en remplaçant la destination ; quelques essais, le temps qu'un antivirus le lâche.
        static bool Deplacer(string de, string vers, out string faute)
        {
            faute = null;
            for (int essai = 0; essai < 25; essai++)
            {
                if (MoveFileEx(de, vers, 1 | 8)) return true;
                int code = Marshal.GetLastWin32Error();
                faute = new System.ComponentModel.Win32Exception(code).Message + " (code " + code + ")";
                Thread.Sleep(200);
            }
            return false;
        }

        static Process Lancer(string exe, string arguments)
        {
            var psi = new ProcessStartInfo(exe, arguments);
            psi.UseShellExecute = false;
            psi.WorkingDirectory = Path.GetDirectoryName(exe);
            return Process.Start(psi);
        }

        static void Resultat(string dossier, string jeton, string texte)
        {
            try { File.WriteAllText(Path.Combine(dossier, jeton + ".resultat"), texte, new UTF8Encoding(false)); } catch { }
        }

        [STAThread]
        static int Main(string[] args)
        {
            try { SetErrorMode(1 | 2 | 0x8000); } catch { }
            var o = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i + 1 < args.Length; i += 2) o[args[i].TrimStart('-')] = args[i + 1];
            string exe, nouveau, sha, jeton, dossier, relance = "";
            int pid, delai = 30;
            o.TryGetValue("journal", out dossierJournal);
            if (!o.TryGetValue("exe", out exe) || !o.TryGetValue("nouveau", out nouveau) || !o.TryGetValue("sha256", out sha) || !o.TryGetValue("jeton", out jeton)
                || !o.TryGetValue("dossier", out dossier) || !o.ContainsKey("pid") || !int.TryParse(o["pid"], out pid))
            {
                Alerte("Options manquantes : rien n'est fait.");
                return 2;
            }
            if (o.ContainsKey("delai")) int.TryParse(o["delai"], out delai);
            if (delai < 5) delai = 5;
            if (o.ContainsKey("relance")) { try { relance = Encoding.UTF8.GetString(Convert.FromBase64String(o["relance"])); } catch { relance = ""; } }
            string ancien = exe + ".ancien";
            string refuse = exe + ".refuse";
            Info("Démarrage (version " + Assembly.GetExecutingAssembly().GetName().Version + ") : remplacer « " + exe + " » par « " + nouveau + " », jeton " + jeton + ".");

            try
            {
                // 1. Le launcher doit être fermé.
                try
                {
                    using (Process p = Process.GetProcessById(pid))
                    {
                        if (!p.WaitForExit(60000))
                        {
                            Alerte("Le launcher (processus " + pid + ") ne s'est pas fermé en 60 secondes : mise à jour abandonnée, rien n'a été remplacé.");
                            Resultat(dossier, jeton, "abandon : le launcher ne s'est pas fermé");
                            return 3;
                        }
                    }
                }
                catch (ArgumentException) { /* déjà fermé */ }
                Info("Le launcher est fermé.");

                // 2. Dernier contrôle de l'empreinte, juste avant l'échange.
                string raison = null;
                if (!File.Exists(nouveau)) raison = "Le nouveau fichier est introuvable.";
                else
                {
                    string lue = Sha256(nouveau);
                    if (!string.Equals(lue, sha, StringComparison.OrdinalIgnoreCase))
                        raison = "L'empreinte SHA-256 du nouveau fichier (" + lue.Substring(0, 12) + "…) n'est pas celle attendue (" + (sha.Length >= 12 ? sha.Substring(0, 12) : sha) + "…) : il n'a pas été mis en place.";
                    else Info("Empreinte SHA-256 du nouveau fichier contrôlée : " + lue);
                }
                if (raison != null)
                {
                    Alerte(raison + " Rien n'a été remplacé.");
                    try { if (File.Exists(nouveau)) File.Delete(nouveau); } catch { }
                    Relancer(exe, raison, relance);
                    Resultat(dossier, jeton, "refus : " + raison);
                    return 4;
                }

                // 3. L'échange : l'ancien est gardé.
                string faute;
                if (!Deplacer(exe, ancien, out faute))
                {
                    raison = "L'ancien fichier n'a pas pu être mis de côté : " + faute;
                    Alerte(raison + " Rien n'a été remplacé.");
                    Relancer(exe, raison, relance);
                    Resultat(dossier, jeton, "refus : " + raison);
                    return 5;
                }
                if (!Deplacer(nouveau, exe, out faute))
                {
                    raison = "Le nouveau fichier n'a pas pu être mis en place : " + faute;
                    Alerte(raison + " L'ancien est remis.");
                    string f2;
                    Deplacer(ancien, exe, out f2);
                    Relancer(exe, raison, relance);
                    Resultat(dossier, jeton, "retour : " + raison);
                    return 6;
                }
                Info("Nouveau fichier en place ; l'ancien est gardé sous « " + Path.GetFileName(ancien) + " ».");

                // 4. Le nouveau launcher doit démarrer et confirmer.
                string confirme = Path.Combine(dossier, jeton + ".confirme");
                Process neuf = null;
                try { neuf = Lancer(exe, "--maj-ok " + jeton + " --maj-dossier \"" + dossier + "\"" + (relance.Length > 0 ? " " + relance : "")); }
                catch (Exception e) { raison = "La nouvelle version n'a pas pu démarrer : " + e.Message; }
                if (raison == null)
                {
                    Info("Nouvelle version lancée (processus " + (neuf == null ? "?" : neuf.Id.ToString()) + ") ; attente de sa confirmation, " + delai + " secondes au plus.");
                    var sw = Stopwatch.StartNew();
                    bool vu = false;
                    while (sw.Elapsed.TotalSeconds < delai)
                    {
                        if (File.Exists(confirme)) { vu = true; break; }
                        if (neuf != null && neuf.HasExited)
                        {
                            // (Elle a pu confirmer juste avant de se fermer.)
                            Thread.Sleep(300);
                            vu = File.Exists(confirme);
                            if (!vu) raison = "La nouvelle version s'est fermée tout de suite (code " + neuf.ExitCode + ") sans confirmer qu'elle fonctionne.";
                            break;
                        }
                        Thread.Sleep(200);
                    }
                    if (vu)
                    {
                        Info("Confirmation reçue en " + sw.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s : mise à jour réussie.");
                        Resultat(dossier, jeton, "reussi");
                        return 0;
                    }
                    if (raison == null) raison = "La nouvelle version n'a pas confirmé qu'elle fonctionne en " + delai + " secondes.";
                }

                // 5. Retour à l'ancienne version.
                Alerte(raison + " Retour à l'ancienne version.");
                if (neuf != null)
                {
                    try { if (!neuf.HasExited) { neuf.Kill(); neuf.WaitForExit(10000); } } catch { }
                }
                string f3;
                bool retire = Deplacer(exe, refuse, out f3);
                if (!retire) Alerte("La nouvelle version n'a pas pu être retirée : " + f3);
                if (Deplacer(ancien, exe, out f3)) Info("Ancienne version remise en place ; la version refusée est gardée sous « " + Path.GetFileName(refuse) + " ».");
                else
                {
                    Alerte("L'ancienne version n'a pas pu être remise : " + f3 + " Elle est toujours là, sous « " + Path.GetFileName(ancien) + " » : il suffit de lui rendre son nom.");
                    Resultat(dossier, jeton, "echec : " + raison + " ; ancienne version non remise : " + f3);
                    return 8;
                }
                Relancer(exe, raison, relance);
                Resultat(dossier, jeton, "retour : " + raison);
                return 7;
            }
            catch (Exception e)
            {
                Alerte("Arrêt inattendu : " + e);
                Resultat(dossier, jeton, "echec : " + e.Message);
                return 9;
            }
        }

        // Relance l'ancienne version en lui disant pourquoi la mise à jour a échoué.
        static void Relancer(string exe, string raison, string relance)
        {
            try
            {
                using (Process p = Lancer(exe, "--maj-echec " + Convert.ToBase64String(Encoding.UTF8.GetBytes(raison)) + (relance.Length > 0 ? " " + relance : "")))
                    Info("Ancienne version relancée (processus " + (p == null ? "?" : p.Id.ToString()) + ") pour qu'elle le dise à l'écran.");
            }
            catch (Exception e) { Alerte("L'ancienne version n'a pas pu être relancée : " + e.Message); }
        }
    }
}
