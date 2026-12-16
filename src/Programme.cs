// HNH Launcher : le point d'entrée. Sans option, la fenêtre. Avec option, un travail sans
// fenêtre (préparer une source, diagnostic, rapport, essais), qui ne montre jamais rien à l'écran.
//
//   "HNH Launcher.exe"                                   la fenêtre
//   ... --preparer-source <dossier> [--etiquette-jeu <nom>] [--sans-relecture] [--tout-relire]
//                                                        prépare une source depuis l'installation
//   ... --diagnostic <fichier>                           écrit le diagnostic (texte, et <fichier>.json)
//   ... --rapport <dossier>                              crée un rapport zip dans ce dossier
//   ... --sans-fenetre                                   le démarrage ordinaire, sans fenêtre (mise à jour du launcher comprise)
//   ... --essai <dossier> / --essai-vodka <dossier> / --apercus <dossier> / --pont <operation>      essais (voir compiler.ps1 et essais.ps1)
//   ... --essai-depot <dossier> [--modele-vodka <dossier>]               essais des mises à jour par le dépôt (sans réseau)
//   ... --essai-moteur-github <dossier> [--runtimes <dossier VODKA>]    (1.6.0) essais du moteur GitHub contre un faux GitHub sur 127.0.0.1
// Options communes : --installation <dossier>, --source <dossier>, --donnees <dossier> (où le
// launcher range ses propres réglages et son journal), --exe-materiel <programme>, --resultat <fichier>.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Security;
using System.Text;
using System.Threading;
using System.Windows;

namespace Hnh
{
    static class Programme
    {
        static string Cite(string s) { return "\"" + s.TrimEnd('\\') + "\""; }

        // Ce qu'il faut repasser au launcher relancé après sa mise à jour pour qu'il reprenne dans les mêmes conditions.
        static string Relance(Arguments a)
        {
            var sb = new StringBuilder();
            foreach (string nom in new[] { "donnees", "installation", "source" })
                if (a.A(nom) && a.Valeur(nom).Length > 0) sb.Append(sb.Length > 0 ? " " : "").Append("--").Append(nom).Append(' ').Append(Cite(a.Valeur(nom)));
            if (a.A("sans-fenetre")) sb.Append(sb.Length > 0 ? " " : "").Append("--sans-fenetre");
            return sb.ToString();
        }

        static void EcrireResultat(Arguments a, string texte)
        {
            string f = a.Valeur("resultat");
            if (f.Length == 0) return;
            try { Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(f))); File.WriteAllText(f, texte, new UTF8Encoding(true)); }
            catch (Exception e) { Journal.Erreur("Résultat non écrit dans " + f, e); }
        }

        static bool travailSansFenetre;

        // Une erreur que rien n'a attrapée (dans un fil de travail, par exemple) : elle est notée.
        // Sans fenêtre, le programme s'arrête là de lui-même : ni boîte d'erreur, ni rapport
        // d'erreurs de Windows, ni fichier de vidage écrit chez l'utilisateur.
        [HandleProcessCorruptedStateExceptions, SecurityCritical]
        static void NonTraitee(object s, UnhandledExceptionEventArgs e)
        {
            try { Journal.Erreur("Erreur non traitée", e.ExceptionObject as Exception); } catch { }
            if (travailSansFenetre) Natif.Arreter(98);
        }

        [STAThread]
        static int Main(string[] args)
        {
            var a = new Arguments(args);
            bool essai = a.A("essai") || a.A("essai-copie") || a.A("essai-depot") || a.A("essai-installation") || a.A("essai-vodka") || a.A("essai-moteur-github") || a.A("essai-coop") || a.A("apercus");
            bool sansFenetre = essai || a.A("sans-fenetre") || a.A("preparer-source") || a.A("diagnostic") || a.A("rapport") || a.A("pont") || a.A("preparer-setup") || a.A("preparer-coop") || a.A("installer-jeu")
                || Environment.GetEnvironmentVariable("HNH_LAUNCHER_SANS_FENETRE") == "1";
            travailSansFenetre = sansFenetre;
            try
            {
                if (a.A("donnees") && a.Valeur("donnees").Length > 0) Chemins.DonneesForcees = Chemins.Propre(a.Valeur("donnees"));
                // (Sans fenêtre : pas de boîte d'erreur de Windows non plus, ni pour ce programme ni pour ceux qu'il lance.)
                if (sansFenetre) Natif.SansBoitesDErreur();
                AppDomain.CurrentDomain.UnhandledException += NonTraitee;

                if (a.A("essai") || a.A("essai-copie") || a.A("essai-depot") || a.A("essai-installation") || a.A("essai-vodka") || a.A("essai-moteur-github") || a.A("essai-coop"))
                {
                    string d = Chemins.Propre(a.Valeur(a.A("essai-coop") ? "essai-coop" : a.A("essai") ? "essai" : a.A("essai-copie") ? "essai-copie" : a.A("essai-depot") ? "essai-depot" : a.A("essai-vodka") ? "essai-vodka" : a.A("essai-moteur-github") ? "essai-moteur-github" : "essai-installation"));
                    if (d.IndexOf("hnh-launcher-essai", StringComparison.OrdinalIgnoreCase) < 0) return 90;   // jamais ailleurs que dans un dossier d'essai
                    Directory.CreateDirectory(d);
                    // Tout ce que l'essai écrit reste dans son dossier.
                    foreach (string sous in new[] { "localappdata", "temp", "donnees" }) Directory.CreateDirectory(Path.Combine(d, sous));
                    Environment.SetEnvironmentVariable("LOCALAPPDATA", Path.Combine(d, "localappdata"));
                    Environment.SetEnvironmentVariable("TEMP", Path.Combine(d, "temp"));
                    Environment.SetEnvironmentVariable("TMP", Path.Combine(d, "temp"));
                    Environment.SetEnvironmentVariable("HNH_LAUNCHER_SANS_FENETRE", "1");
                    if (Chemins.DonneesForcees == null) Chemins.DonneesForcees = Path.Combine(d, "donnees");
                    Journal.Initialiser(Path.Combine(Chemins.DonneesAppli, "journal"));
                    // (1.5.3, décision I : le partage dort dans le launcher ; ses essais le font encore tourner, en boucle
                    // locale, dans ce processus d'essai seulement. Les aperçus, eux, voient le launcher tel quel.)
                    EntrePc.PermisEssai = true;
                    if (a.A("essai-depot")) return EssaisDepot.Lancer(d, a);
                    if (a.A("essai-installation")) return EssaisInstallation.Lancer(d, a);
                    if (a.A("essai-vodka")) return EssaisVodka.Lancer(d, a);
                    if (a.A("essai-coop")) return EssaisCoop.Lancer(d, a);
                    if (a.A("essai-moteur-github")) return EssaiMoteurGitHub.Lancer(d, a);
                    return a.A("essai") ? Essais.Lancer(d, a) : Essais.CopieTuee(d, a);
                }

                var e0 = new Etat();
                if (a.A("apercus"))
                {
                    if (!Chemins.DonneesDetournees) return 91;   // les aperçus ne s'écrivent jamais dans les vraies données
                    return Apercus.Faire(Chemins.Propre(a.Valeur("apercus")), a);
                }

                // Le pack HNH-Setup (point 6.6) : signé par la clé « HNH-Publication » de Windows, jamais créée ici.
                if (a.A("preparer-setup"))
                {
                    Journal.Initialiser(Path.Combine(Chemins.DonneesAppli, "journal"));
                    if (!a.A("cle-windows")) { EcrireResultat(a, "ECHEC : --cle-windows manque (le pack est toujours signé)"); return 2; }
                    BilanSetup bs;
                    try
                    {
                        bs = Setup.Preparer(new OptionsSetup
                        {
                            Sortie = a.Valeur("preparer-setup"), Vodka = a.Valeur("vodka"), Version = a.Valeur("version"), Precedente = a.Valeur("precedente"),
                            Signer = Setup.SignerAvecCleWindows(), RedistVc = a.Valeur("redist-vc").Length > 0 ? a.Valeur("redist-vc") : null,
                            DossierJeu = a.Valeur("jeu").Length > 0 ? a.Valeur("jeu") : null, SansZip = a.A("sans-zip"),
                            ExeLauncher = a.Valeur("exe-launcher").Length > 0 ? a.Valeur("exe-launcher") : null,
                            Licences = a.Valeur("licences").Length > 0 ? a.Valeur("licences") : null,
                            // (1.7.0, paragraphe 7) « VODKA » depuis la release officielle extraite ; --regle-33 : comme la 1.6.1.
                            VodkaOfficiel = a.Valeur("vodka-officiel").Length > 0 ? a.Valeur("vodka-officiel") : null, Regle33 = a.A("regle-33")
                        }, CancellationToken.None);
                    }
                    catch (Exception x) when (x is InvalidOperationException || x is System.Security.Cryptography.CryptographicException) { EcrireResultat(a, "ECHEC : " + x.Message); return 1; }
                    EcrireResultat(a, (bs.Reussi ? "REUSSI : " : "ECHEC : ") + bs.Message + "\r\n" + string.Join("\r\n", bs.Laisses.Select(x => "laissé sur ce PC : " + x)) + "\r\n" + string.Join("\r\n", bs.Refus.Select(x => "refusé : " + x)));
                    return bs.Reussi ? 0 : 1;
                }
                // (1.8.0) Le pack du coop pour une release : la liste signée par la clé « HNH-Publication » de Windows (jamais créée
                // ici), COOP-SOURCES.txt et les archives d'origine. Rien ne part d'ici : le chef de projet publie.
                if (a.A("preparer-coop"))
                {
                    Journal.Initialiser(Path.Combine(Chemins.DonneesAppli, "journal"));
                    if (!a.A("cle-windows")) { EcrireResultat(a, "ECHEC : --cle-windows manque (la liste du coop est toujours signée)"); return 2; }
                    Coop.BilanPublicationCoop bc;
                    try { bc = Coop.PreparerPublication(a.Valeur("preparer-coop"), a.Valeur("archives"), a.A("avec-larpcity"), Setup.SignerAvecCleWindows(), Signatures.ClesDeConfiance(), CancellationToken.None); }
                    catch (Exception x) when (x is InvalidOperationException || x is System.Security.Cryptography.CryptographicException) { EcrireResultat(a, "ECHEC : " + x.Message); return 1; }
                    EcrireResultat(a, (bc.Reussi ? "REUSSI : " : "ECHEC : ") + bc.Message + "\r\n" + string.Join("\r\n", bc.Lignes));
                    return bc.Reussi ? 0 : 1;
                }
                // L'installation en un clic, sans fenêtre (pour le testeur) : le même chemin que le bouton « Installer le jeu ».
                if (a.A("installer-jeu"))
                {
                    Journal.Initialiser(Path.Combine(Chemins.DonneesAppli, "journal"));
                    var oi = new OptionsInstallation { Choisi = a.Valeur("installer-jeu"), Destination = a.Valeur("destination"), Paquet = a.Valeur("paquet").Length > 0 ? a.Valeur("paquet") : null };
                    ResultatInstallation ri = InstallUnClic.Installer(oi, null, new Suivi(), CancellationToken.None);
                    EcrireResultat(a, (ri.Reussi ? "REUSSI : " : "ECHEC : ") + ri.Message + (ri.Conseil.Length > 0 ? " " + ri.Conseil : "") + "\r\n" + string.Join("\r\n", ri.Lignes));
                    return ri.Reussi ? 0 : 1;
                }

                if (sansFenetre)
                {
                    Horizon.Contexte(e0, a);
                    string exeMateriel = a.Valeur("exe-materiel");
                    if (exeMateriel.Length == 0) exeMateriel = null;
                    if (a.A("preparer-source"))
                    {
                        if (!e0.InstallationPresente) { Journal.Erreur("Préparer une source : aucune installation (" + e0.Racine + ")"); EcrireResultat(a, "ECHEC : aucune installation"); return 2; }
                        var o = new OptionsPreparation { Installation = e0.Racine, Source = a.Valeur("preparer-source"), EtiquetteJeu = a.Valeur("etiquette-jeu"), RelireApres = !a.A("sans-relecture"), ToutRelire = a.A("tout-relire") };
                        BilanPreparation b = Installation.PreparerSource(o, new Suivi(), CancellationToken.None);
                        EcrireResultat(a, (b.Reussi ? "REUSSI : " : "ECHEC : ") + b.Message + "\r\n" + string.Join("\r\n", b.Ajouts.Select(x => "ajout : " + x)) + "\r\n" + string.Join("\r\n", b.Erreurs.Select(x => "erreur : " + x)));
                        return b.Reussi ? 0 : 1;
                    }
                    if (a.A("diagnostic"))
                    {
                        Horizon.FaireDiagnostic(e0, exeMateriel);
                        e0.Plantage = Plantages.Analyser(e0.Racine, null, a.Valeur("minidump").Length > 0 ? a.Valeur("minidump") : null);
                        Horizon.ChercherProblemes(e0);
                        var sb = new StringBuilder(e0.Diag.VersTexte());
                        sb.AppendLine().AppendLine(e0.Plantage.VersTexte());
                        sb.AppendLine("PROBLÈMES CONNUS RECONNUS");
                        if (e0.Problemes.Count == 0) sb.AppendLine("  Aucun.");
                        foreach (ProblemeConnu p in e0.Problemes) sb.AppendLine("  * " + p.Titre + " : " + p.Texte + " [corrections : " + string.Join(" ; ", p.Corrections.Select(c => c.Bouton)) + "]");
                        string f = Path.GetFullPath(a.Valeur("diagnostic"));
                        Directory.CreateDirectory(Path.GetDirectoryName(f));
                        File.WriteAllText(f, sb.ToString(), new UTF8Encoding(true));
                        File.WriteAllText(f + ".json", Json.Ecrire(e0.Diag.VersJson()), new UTF8Encoding(false));
                        return 0;
                    }
                    if (a.A("rapport"))
                    {
                        Horizon.FaireDiagnostic(e0, exeMateriel);
                        e0.Plantage = Plantages.Analyser(e0.Racine);
                        ResultatRapport r = Rapport.Creer(e0.Racine, Chemins.Propre(a.Valeur("rapport")), e0.Diag, e0.Plantage);
                        EcrireResultat(a, (r.Reussi ? "REUSSI : " + r.Fichier + " (" + r.Taille + " octets)" : "ECHEC : " + r.Erreur) + "\r\n" + string.Join("\r\n", r.Contenu) + "\r\n" + string.Join("\r\n", r.Notes.Select(n => "note : " + n)));
                        return r.Reussi ? 0 : 1;
                    }
                    if (a.A("pont"))
                    {
                        // (Seules les opérations qui ne changent rien se lancent ainsi.)
                        string op = a.Valeur("pont");
                        if (op != "etat" && op != "commande" && op != "resume") return 92;
                        var lignes = new List<string>();
                        ResultatPont r = Pont.Executer(e0.Racine, op, (type, v) => lignes.Add("@@" + type + " " + Json.Ecrire(v, false)), CancellationToken.None, a.Valeur("journal-jeu").Length > 0 ? a.Valeur("journal-jeu") : null, 240000);
                        EcrireResultat(a, (r.Reussi ? "REUSSI" : "ECHEC : " + r.Erreur) + " en " + r.Secondes.ToString("0.0", Texte.Inv) + " s ; hors protocole : " + r.Bruit.Count + " ligne(s)\r\n" + string.Join("\r\n", lignes) + "\r\n" + string.Join("\r\n", r.Bruit.Select(b => "bruit : " + b)));
                        return r.Reussi ? 0 : 1;
                    }

                    // Le démarrage ordinaire, sans fenêtre : confirmation ou échec d'une mise à jour
                    // du launcher, recherche d'une version plus récente dans la source, mise en place.
                    string message = MajLanceur.AuDemarrage(a, e0.Reglages);
                    Horizon.LireSource(e0, Controle.Immediat, null, CancellationToken.None);
                    e0.Reglages.Enregistrer();
                    string refus = null;
                    int code = 0;
                    if (e0.Maj != null && e0.Maj.Disponible && !e0.Maj.DejaEchouee && !e0.DepuisLaSource && !a.A("maj-ok") && !a.A("maj-echec"))
                    {
                        refus = MajLanceur.Lancer(e0.Source, e0.M, e0.Reglages, Relance(a), null, CancellationToken.None);
                        code = refus == null ? 10 : 11;
                    }
                    try
                    {
                        File.WriteAllText(Path.Combine(Chemins.DonneesAppli, "sans-fenetre.txt"),
                            "version=" + Appli.VersionTexte + "\r\nmessage=" + (message ?? "") + "\r\nmaj=" + (e0.Maj == null ? "" : e0.Maj.Phrase) + "\r\nrefus=" + (refus ?? "") + "\r\ncode=" + code + "\r\n", new UTF8Encoding(true));
                    }
                    catch { }
                    Journal.Info("Démarrage sans fenêtre terminé : code " + code + (message != null ? " ; " + message : "") + (refus != null ? " ; mise à jour refusée : " + refus : ""));
                    return code;
                }

                // (1.7.1) Une copie du launcher restée ailleurs (le Bureau...) lance celui de l'installation s'il est plus récent,
                // avec les mêmes demandes, puis se ferme (CopieLauncher : aucun fichier touché).
                string relance = Relance(a);
                if (CopieLauncher.Rediriger(a, relance + (a.A("jouer") ? (relance.Length > 0 ? " " : "") + "--jouer" : ""))) return 0;

                // La fenêtre. Une seule à la fois : une seconde demande montre la première.
                bool seule;
                using (var verrou = new Mutex(true, "HNH-Launcher-fenetre", out seule))
                {
                    if (!seule && !a.A("maj-ok") && !a.A("maj-echec"))
                    {
                        try
                        {
                            int moi = Process.GetCurrentProcess().Id;
                            foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Chemins.Exe)))
                                if (p.Id != moi && p.MainWindowHandle != IntPtr.Zero) { Natif.SetForegroundWindow(p.MainWindowHandle); break; }
                        }
                        catch { }
                        return 0;
                    }
                    var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                    var f = new Fenetre();
                    Horizon.Contexte(f.Vue.E, a);
                    string depuisCopie = Environment.GetEnvironmentVariable(CopieLauncher.Variable);
                    if (!string.IsNullOrEmpty(depuisCopie)) Journal.Info("Ouvert à la place de la copie « " + depuisCopie + " », plus ancienne : c'est le launcher de l'installation qui s'ouvre.");
                    f.Vue.MessageDemarrage = MajLanceur.AuDemarrage(a, f.Vue.E.Reglages);
                    f.Vue.ArgumentsRelance = Relance(a);
                    f.Vue.ExeMateriel = a.Valeur("exe-materiel").Length > 0 ? a.Valeur("exe-materiel") : null;
                    f.Vue.JouerAuDemarrage = a.A("jouer");   // (raccourci « GTA 6 »)
                    app.DispatcherUnhandledException += (s, e) =>
                    {
                        Journal.Erreur("Erreur dans la fenêtre", e.Exception);
                        e.Handled = true;
                        try { f.Vue.Dire("Une erreur s'est produite : " + e.Exception.Message + " (détail dans le journal).", "Mauvais"); } catch { }
                    };
                    app.Run(f);
                    try { f.Vue.FinPartage(); } catch (Exception e) { Journal.Erreur("Arrêt du partage", e); }
                    f.Vue.E.Reglages.Enregistrer();
                    Journal.Info("Fermeture du launcher.");
                    GC.KeepAlive(verrou);
                }
                return 0;
            }
            catch (Exception e)
            {
                Journal.Erreur("Arrêt inattendu du launcher", e);
                try { EcrireResultat(a, "ARRET INATTENDU : " + e); } catch { }
                return 99;
            }
        }
    }
}
