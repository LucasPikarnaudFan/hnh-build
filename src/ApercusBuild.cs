// HNH Launcher 1.6.0, tâche T5 : les aperçus des écrans de la carte « HNH build » (mises à jour par GitHub,
// PagesBuildGitHub.cs). Chaque état de la carte est dessiné hors écran, aucune fenêtre créée ni montrée, comme
// Apercus.cs (dont ils reprennent les formats, l'enregistrement et la recherche des textes coupés). Les états viennent
// d'un EtatBuild rempli à la main : aucun accès au réseau, aucun moteur lancé. Seulement dans un dossier dont le nom
// contient « hnh-launcher-essai » ; LOCALAPPDATA, TEMP et les données du launcher y sont détournés. Depuis PowerShell
// 5.1 (STA), sur le launcher compilé (sortie\), jamais sur le launcher installé :
//   $a = [Reflection.Assembly]::LoadFrom('<arbre>\sortie\HNH Launcher.exe')
//   $a.GetType('Hnh.ApercusBuild', $true).GetMethod('Faire').Invoke($null, @('<dossier ...hnh-launcher-essai...>'))
// Résultat : <dossier>\images\*.png et <dossier>\controle-ecrans.txt (textes coupés, contraste, mots interdits).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Hnh
{
    // ---------- Les aperçus des écrans de « Télécharger le build » ----------

    static class ApercusBuild
    {
        const BindingFlags Prive = BindingFlags.NonPublic | BindingFlags.Static;

        // Les textes de T1 (interface v1, tableaux 4 et 5), pour que les aperçus montrent les vraies phrases.
        static EtatBuild EtatDe(EtapeBuild etape, string message, ErreurBuild erreur = ErreurBuild.Aucune)
        {
            return new EtatBuild { Etape = etape, Message = message, Erreur = erreur, VersionInstallee = "HNH-2026.12.13.1", VersionPubliee = "HNH-2026.12.13.1", Source = "GitHub" };
        }

        // Rend le nombre de défauts trouvés (0 : tout est lisible, rien d'interdit à l'écran).
        public static int Faire(string dossier)
        {
            int total = -1;
            Exception erreur = null;
            // (Un fil STA à lui : WPF le demande, quel que soit l'appelant.)
            var fil = new Thread(() =>
            {
                try { total = Dessiner(dossier); }
                catch (Exception x) { erreur = x; }
            });
            fil.SetApartmentState(ApartmentState.STA);
            fil.Start();
            fil.Join();
            if (erreur != null) throw new InvalidOperationException("aperçus du build : " + erreur.Message, erreur);
            return total;
        }

        static int Dessiner(string dossier)
        {
            string d = Path.GetFullPath(dossier ?? "");
            if (d.IndexOf("hnh-launcher-essai", StringComparison.OrdinalIgnoreCase) < 0) throw new ArgumentException("seulement dans un dossier d'essai (un chemin qui contient hnh-launcher-essai)");
            Directory.CreateDirectory(d);
            foreach (string sous in new[] { "localappdata", "temp", "donnees", "images" }) Directory.CreateDirectory(Path.Combine(d, sous));
            Environment.SetEnvironmentVariable("LOCALAPPDATA", Path.Combine(d, "localappdata"));
            Environment.SetEnvironmentVariable("TEMP", Path.Combine(d, "temp"));
            Environment.SetEnvironmentVariable("TMP", Path.Combine(d, "temp"));
            Environment.SetEnvironmentVariable("HNH_LAUNCHER_SANS_FENETRE", "1");
            Chemins.DonneesForcees = Path.Combine(d, "donnees");
            Natif.SansBoitesDErreur();
            Journal.Initialiser(Path.Combine(Chemins.DonneesAppli, "journal"));

            // Deux installations d'essai : le build seul (un dossier vide : InstallationPresente est mis à la main), et
            // le build avec le jeu (le seul fichier regardé : jeu\MicrosoftGame.Config, un texte d'essai).
            string sansJeu = Path.Combine(d, "installation-sans-jeu"), avecJeu = Path.Combine(d, "installation-avec-jeu");
            Directory.CreateDirectory(sansJeu);
            Directory.CreateDirectory(Path.Combine(avecJeu, InstallJeu.DossierJeu));
            File.WriteAllText(Path.Combine(avecJeu, InstallJeu.DossierJeu, InstallJeu.NomConfig), "<!-- essai des aperçus : pas le vrai fichier du jeu -->\r\n", new UTF8Encoding(false));

            Type a = typeof(Apercus);
            var formats = (Array)a.GetField("Formats", Prive).GetValue(null);
            MethodInfo enregistrer = a.GetMethod("Enregistrer", Prive), coupes = a.GetMethod("TextesCoupes", Prive), techniques = a.GetMethod("MotsTechniques", Prive);
            if (formats == null || enregistrer == null || coupes == null || techniques == null) throw new MissingMemberException("Apercus : Formats, Enregistrer, TextesCoupes ou MotsTechniques introuvable");

            Func<bool> jeuAvant = Programmes.JeuEnCoursEssai;
            Programmes.JeuEnCoursEssai = () => false;
            bool majAvant = VuePrincipale.MajParGitHub, neufAvant = VuePrincipale.BuildPourPcNeuf;
            Action remettre = () => { VuePrincipale.MajParGitHub = majAvant; VuePrincipale.BuildPourPcNeuf = neufAvant; };
            var compte = new StringBuilder();
            int defauts = 0, images = 0;
            double plusPetit = double.MaxValue, contrasteMin = double.MaxValue;
            string ouPetit = "", ouContraste = "";
            try
            {
                var vue = new VuePrincipale();
                Etat e = vue.E;
                Action<string, bool> installation = (racine, presente) => { e.Racine = racine; e.InstallationPresente = presente; e.Vodka.BancJouer = ""; e.Charge = true; };
                var scenes = new List<KeyValuePair<string, Action>>();
                // (Chaque scène : les interrupteurs de la 1.6.0 (MajParGitHub, sans BuildPourPcNeuf), sauf celles de la
                // 1.6.1, nommées « n… », et celles de l'interrupteur coupé.)
                Action<string, Action> scene = (nom, prepare) => scenes.Add(new KeyValuePair<string, Action>(nom, () =>
                {
                    VuePrincipale.MajParGitHub = true;
                    VuePrincipale.BuildPourPcNeuf = nom.StartsWith("n", StringComparison.Ordinal);
                    prepare();
                }));
                var ou = new Dictionary<string, double>();

                // ===== 1.6.0 : les mises à jour par GitHub, sur un PC où le build est installé =====
                // L'accueil : la ligne « Mises à jour » de la carte « Le jeu ».
                scene("a01-accueil-a-jour", () => { installation(avecJeu, true); vue.ApercuBuild(EtatDe(EtapeBuild.AJour, "Build à jour (HNH-2026.12.13.1)."), page: 0); });
                scene("a02-accueil-recherche", () => { installation(avecJeu, true); vue.ApercuBuild(EtatDe(EtapeBuild.Verification, "Recherche de la dernière version…"), page: 0, rechercheEnCours: true); });
                scene("a03-accueil-mise-a-jour", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.MiseAJourDisponible, "Version HNH-2026.12.14.1 disponible (7,4 Mo). Le jeu n'est pas touché.");
                    x.VersionPubliee = "HNH-2026.12.14.1"; x.OctetsAFaire = 7759462L; x.ContenusAFaire = 3;
                    vue.ApercuBuild(x, page: 0);
                });
                scene("a04-accueil-telechargement", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.Telechargement, "Téléchargement de HNH-2026.12.14.1…"); x.VersionPubliee = "HNH-2026.12.14.1";
                    vue.ApercuBuild(x, SuiviEnCours(0.42, 7759462L, 3, 1, true), page: 0);
                });
                scene("a05-accueil-coupure", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.ConnexionCoupee, "Connexion coupée : reprise automatique dès qu'elle revient. Rien n'est perdu.");
                    x.Tentative = 1; x.ProchainEssai = DateTime.UtcNow.AddSeconds(4.4);
                    vue.ApercuBuild(x, SuiviEnCours(0.61, 7759462L, 3, 2, false), page: 0);
                });
                scene("a06-accueil-mise-en-place", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.Installation, "Mise en place de la version HNH-2026.12.14.1… Le jeu n'est pas touché.");
                    var s = new Suivi(); s.Commencer("Mise en place de HNH-2026.12.14.1", 0, 0);
                    vue.ApercuBuild(x, s, page: 0);
                });
                scene("a07-accueil-fait", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.AJour, "Build à jour (HNH-2026.12.14.1)."); x.VersionInstallee = x.VersionPubliee = "HNH-2026.12.14.1";
                    vue.ApercuBuild(x, page: 0);
                    vue.Dire("Mise à jour faite : HNH-2026.12.14.1. Le jeu n'est pas touché.", "Bon");
                });
                scene("a08-accueil-nouveau-launcher", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.LauncherAMettreAJour, "Build à jour. Le nouveau launcher (1.6.1) est prêt : il se met en place en redémarrant le launcher.");
                    x.LauncherEnAttente = true; x.VersionLauncher = "1.6.1";
                    vue.ApercuBuild(x, page: 0);
                });
                scene("a09-accueil-injoignable", () => { installation(avecJeu, true); vue.ApercuBuild(EtatDe(EtapeBuild.Injoignable, "GitHub ne répond pas : le launcher garde la version installée.", ErreurBuild.Injoignable), page: 0); });
                scene("a10-accueil-limite", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.LimiteGitHub, "GitHub limite les demandes : nouvel essai à " + DateTime.Now.AddMinutes(14).ToString("HH:mm", Texte.Fr) + ".");
                    x.ProchainEssai = DateTime.UtcNow.AddMinutes(14);
                    vue.ApercuBuild(x, page: 0);
                });
                scene("a11-accueil-pas-encore", () => { installation(avecJeu, true); vue.ApercuBuild(null, page: 0); });
                scene("a12-accueil-runtime", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.AJour, "Build à jour (HNH-2026.12.13.1). Un runtime de tiers manque sur ce PC : « Vérifier les fichiers » le reprend à sa source officielle.");
                    x.RuntimesEnAttente = 1;
                    vue.ApercuBuild(x, page: 0);
                });
                // « Installation et mises à jour » : la carte de mise à jour en haut, puis le partage du jeu (en bas).
                scene("p01-installation-mise-a-jour", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.MiseAJourDisponible, "Version HNH-2026.12.14.1 disponible (7,4 Mo). Le jeu n'est pas touché.");
                    x.VersionPubliee = "HNH-2026.12.14.1"; x.OctetsAFaire = 7759462L; x.ContenusAFaire = 3;
                    vue.ApercuBuild(x, page: 1);
                });
                scene("p02-installation-a-jour", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.AJour, "Build à jour (HNH-2026.12.13.1)."); x.RetourPossible = true; x.VersionPrecedente = "HNH-2026.12.12.3";
                    vue.ApercuBuild(x, page: 1);
                });
                scene("p03-installation-milieu", () => { installation(avecJeu, true); vue.ApercuBuild(EtatDe(EtapeBuild.AJour, "Build à jour (HNH-2026.12.13.1)."), page: 1); });
                ou["p03-installation-milieu"] = 0.5;
                // Un PC vierge en 1.6.0 : pas de carte « HNH build » (1.6.1) ; le reste de l'onglet est celui de la base.
                scene("c01-pc-vierge-1-6-0", () => { installation("", false); vue.ApercuBuild(null); });

                // ===== 1.6.1 (BuildPourPcNeuf) : « Télécharger le build » sur un PC vierge =====
                // Un PC vierge : rien d'installé, aucun dossier choisi.
                scene("n01-pc-vierge", () => { installation("", false); vue.ApercuBuild(null); });
                scene("n02-pc-vierge-bas", () => { installation("", false); vue.ApercuBuild(null); });
                ou["n02-pc-vierge-bas"] = 1;
                // Le dossier choisi : la taille annoncée, puis le téléchargement.
                scene("n03-dossier-choisi", () =>
                {
                    installation("", false);
                    EtatBuild x = EtatDe(EtapeBuild.RienInstalle, "Tout sauf le jeu : le launcher, notre build et les réglages par défaut. Environ 41 Mo.");
                    x.VersionInstallee = ""; x.OctetsAFaire = 41L << 20; x.ContenusAFaire = 12;
                    vue.ApercuBuild(x, null, sansJeu);
                });
                scene("n04-telechargement", () =>
                {
                    installation("", false);
                    EtatBuild x = EtatDe(EtapeBuild.Telechargement, ""); x.VersionInstallee = "";
                    vue.ApercuBuild(x, SuiviEnCours(0.37, 41L << 20, 12, 4, true), sansJeu);
                });
                scene("n05-connexion-coupee", () =>
                {
                    installation("", false);
                    EtatBuild x = EtatDe(EtapeBuild.ConnexionCoupee, "Connexion coupée : reprise automatique dès qu'elle revient. Rien n'est perdu.");
                    x.VersionInstallee = ""; x.Tentative = 2; x.ProchainEssai = DateTime.UtcNow.AddSeconds(8.4);
                    vue.ApercuBuild(x, SuiviEnCours(0.52, 41L << 20, 12, 6, false), sansJeu);
                });
                // ===== 1.6.0, l'onglet « Téléchargement » d'un PC qui a le build =====
                scene("b06-partie-en-cours", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.PauseJeu, "Partie en cours : le téléchargement est en pause, il reprendra tout seul à la fin de la partie.");
                    vue.ApercuBuild(x, SuiviEnCours(0.18, 7759462L, 3, 0, false));
                });
                scene("n07-pause", () =>
                {
                    installation("", false);
                    EtatBuild x = EtatDe(EtapeBuild.EnPause, "En pause : rien n'est perdu, le téléchargement reprendra où il en était."); x.VersionInstallee = "";
                    vue.ApercuBuild(x, null, sansJeu, (long)((41L << 20) * 0.37), 41L << 20);
                });
                scene("b08-limite-github", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.LimiteGitHub, "GitHub limite les demandes : nouvel essai à " + DateTime.Now.AddMinutes(14).ToString("HH:mm", Texte.Fr) + ".");
                    x.ProchainEssai = DateTime.UtcNow.AddMinutes(14);
                    vue.ApercuBuild(x, SuiviEnCours(0.61, 7759462L, 3, 1, false));
                });
                scene("n09-mise-en-place", () =>
                {
                    installation("", false);
                    EtatBuild x = EtatDe(EtapeBuild.Installation, "Mise en place de la version HNH-2026.12.13.1… Le jeu n'est pas touché."); x.VersionInstallee = "";
                    var s = new Suivi(); s.Commencer("Mise en place de HNH-2026.12.13.1", 0, 0);
                    vue.ApercuBuild(x, s, sansJeu);
                });
                // Le build installé, pas encore le jeu (la suite, l'installation du jeu, est celle de l'onglet).
                scene("n10-build-installe", () =>
                {
                    installation(sansJeu, true);
                    vue.ApercuBuild(EtatDe(EtapeBuild.BuildInstalleJeuAbsent, "Build installé. Il reste à installer le jeu : choisis ton fichier ou branche ton disque"));
                    vue.Dire(VuePrincipale.PhraseBuildInstalle, "Bon");
                });
                // Un autre PC qui a le jeu : à jour, une mise à jour, une vérification, un échec, GitHub muet.
                scene("b11-a-jour", () =>
                {
                    installation(avecJeu, true);
                    // (Interface v2.1 : la phrase des fichiers tirés du jeu est déjà à la fin du message du moteur.)
                    EtatBuild x = EtatDe(EtapeBuild.AJour, "Build à jour (HNH-2026.12.13.1). Des fichiers tirés du jeu manquent : ils viennent avec le jeu (disque ou archive).");
                    x.RetourPossible = true; x.VersionPrecedente = "HNH-2026.12.12.3"; x.FichiersDuPartageEnAttente = 2;
                    vue.ApercuBuild(x);
                });
                scene("b12-mise-a-jour", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.MiseAJourDisponible, "Version HNH-2026.12.14.1 disponible (7,4 Mo). Le jeu n'est pas touché.");
                    x.VersionPubliee = "HNH-2026.12.14.1"; x.OctetsAFaire = 7759462L; x.ContenusAFaire = 3;
                    vue.ApercuBuild(x);
                });
                scene("b13-recherche", () =>
                {
                    installation(avecJeu, true);
                    vue.ApercuBuild(EtatDe(EtapeBuild.Verification, "Recherche de la dernière version…"), rechercheEnCours: true);
                });
                scene("b14-fichier-abime", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.Echec, "Un fichier arrive abîmé à chaque fois : réessaie plus tard.", ErreurBuild.FichierAbime);
                    x.Detail = "outil\\vodka\\VODKA\\vodka.exe : SHA-256 attendu 6751e3fc…, reçu 0c1f9a2e… (3 essais sur 3)";
                    vue.ApercuBuild(x);
                });
                scene("n15-pas-de-place", () =>
                {
                    installation("", false);
                    EtatBuild x = EtatDe(EtapeBuild.Echec, "Pas assez de place sur le disque : 41 Mo à télécharger, 12 Mo de libre.", ErreurBuild.PlaceDisque); x.VersionInstallee = "";
                    vue.ApercuBuild(x, null, sansJeu);
                });
                scene("b16-injoignable", () =>
                {
                    installation(avecJeu, true);
                    vue.ApercuBuild(EtatDe(EtapeBuild.Injoignable, "GitHub ne répond pas : le launcher garde la version installée.", ErreurBuild.Injoignable));
                });
                // La connexion par code : seulement si GitHub demande un compte (le dépôt est public aujourd'hui).
                scene("n17-connexion-requise", () =>
                {
                    installation(avecJeu, true);
                    vue.ApercuBuild(EtatDe(EtapeBuild.ConnexionRequise, "GitHub demande une connexion pour lire le dépôt du build (une seule fois sur ce PC).", ErreurBuild.ConnexionRequise), connexionPossible: true);
                });
                scene("b18-connexion-requise-sans-code", () =>
                {
                    installation(avecJeu, true);
                    vue.ApercuBuild(EtatDe(EtapeBuild.ConnexionRequise, "GitHub demande une connexion pour lire le dépôt du build, et ce launcher ne sait pas encore la faire : la version installée reste.", ErreurBuild.ConnexionRequise), connexionPossible: false);
                });
                scene("n19-code-affiche", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.CodeAffiche, "Tape ce code sur la page de GitHub qui vient de s'ouvrir.");
                    x.Code = new CodeGitHub { CodeUtilisateur = "WDJB-MJHT", Adresse = "https://github.com/login/device", Expiration = DateTime.UtcNow.AddMinutes(15) };
                    var s = new Suivi(); s.Commencer("Connexion à GitHub : en attente du code", 0, 0);
                    vue.ApercuBuild(x, s);
                });
                scene("b20-nouveau-launcher", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.LauncherAMettreAJour, "Build à jour. Le nouveau launcher (1.6.1) est prêt : il se met en place en redémarrant le launcher.");
                    x.LauncherEnAttente = true; x.VersionLauncher = "1.6.1";
                    vue.ApercuBuild(x);
                });
                scene("b21-question-retour", () =>
                {
                    installation(avecJeu, true);
                    EtatBuild x = EtatDe(EtapeBuild.AJour, "Build à jour (HNH-2026.12.13.1)."); x.RetourPossible = true; x.VersionPrecedente = "HNH-2026.12.12.3";
                    vue.ApercuBuild(x);
                    vue.ApercuQuestionRetour();
                });
                // Le PC principal : l'équipe y installe les versions ; la carte le dit, sans bouton.
                scene("b22-pc-principal", () => { installation(avecJeu, true); e.Vodka.BancJouer = "references-copie\\banc-larp131\\jouer.ps1"; vue.ApercuBuild(null); });
                // L'interrupteur coupé : les écrans d'avant.
                scene("x01-interrupteur-coupe", () => { installation("", false); VuePrincipale.MajParGitHub = false; vue.ApercuBuild(null); });
                scene("x02-interrupteur-coupe-bas", () => { installation("", false); VuePrincipale.MajParGitHub = false; vue.ApercuBuild(null); });
                ou["x02-interrupteur-coupe-bas"] = 1;
                scene("x03-interrupteur-coupe-installation", () => { installation(avecJeu, true); VuePrincipale.MajParGitHub = false; vue.ApercuBuild(null, page: 1); });
                ou["x03-interrupteur-coupe-installation"] = 1;
                scene("x04-interrupteur-coupe-accueil", () => { installation(avecJeu, true); VuePrincipale.MajParGitHub = false; vue.ApercuBuild(null, page: 0); });
                // La page « Installation et mises à jour » d'un autre PC : la carte « Nouvelle version du launcher ».
                scene("b24-nouvelle-version", () => { installation(avecJeu, true); vue.ApercuBuild(null, page: 1); });
                ou["b24-nouvelle-version"] = 0.25;
                scene("b25-pret-a-jouer", () => { installation(avecJeu, true); vue.ApercuPretAJouer(); });
                ou["b25-pret-a-jouer"] = 1;

                foreach (var s in scenes)
                {
                    try { s.Value(); }
                    catch (Exception x) { compte.AppendLine(s.Key + " : PRÉPARATION IMPOSSIBLE : " + x); defauts++; remettre(); continue; }
                    double vers;
                    if (!ou.TryGetValue(s.Key, out vers)) vers = 0;
                    foreach (object f in formats)
                    {
                        string nomFormat = (string)f.GetType().GetField("Nom").GetValue(f);
                        string fichier = Path.Combine(d, "images", s.Key + "-" + nomFormat + ".png");
                        try
                        {
                            enregistrer.Invoke(null, new object[] { vue, f, fichier, vers, null });
                            images++;
                            var fautes = new List<string>();
                            fautes.AddRange((List<string>)coupes.Invoke(null, new object[] { vue }));
                            fautes.AddRange((List<string>)techniques.Invoke(null, new object[] { vue }));
                            fautes.AddRange(Interdits(vue));
                            fautes.AddRange(Lisibilite(vue, s.Key + "-" + nomFormat, ref plusPetit, ref ouPetit, ref contrasteMin, ref ouContraste));
                            compte.AppendLine(Path.GetFileName(fichier) + " (" + new FileInfo(fichier).Length + " octets) : " + (fautes.Count == 0 ? "aucun défaut" : fautes.Count + " défaut(s)"));
                            foreach (string faute in fautes) compte.AppendLine("    " + faute);
                            defauts += fautes.Count;
                        }
                        catch (Exception x)
                        {
                            Exception y = x is TargetInvocationException && x.InnerException != null ? x.InnerException : x;
                            compte.AppendLine(Path.GetFileName(fichier) + " : NON DESSINÉ : " + y);
                            defauts++;
                        }
                    }
                    remettre();
                }
            }
            finally
            {
                Programmes.JeuEnCoursEssai = jeuAvant;
                remettre();
            }
            compte.AppendLine();
            compte.AppendLine("Plus petit texte visible sur une carte : " + plusPetit.ToString("0.#", Texte.Fr) + " points (" + ouPetit + ").");
            compte.AppendLine("Plus faible contraste d'un texte (fond le plus clair possible sous la carte, WCAG) : " + contrasteMin.ToString("0.0", Texte.Fr) + ":1 (" + ouContraste + ").");
            compte.AppendLine("Images : " + images + " ; total : " + defauts + " défaut(s).");
            File.WriteAllText(Path.Combine(d, "controle-ecrans.txt"), compte.ToString(), new UTF8Encoding(true));
            return defauts;
        }

        // Un téléchargement en cours : « part » de « total », la vitesse mesurée par le Suivi sur 1,2 s (le temps
        // d'attendre ici) ; « vitesse » faux : une coupure ou une partie, rien n'arrive plus.
        static Suivi SuiviEnCours(double part, long total, int fichiers, int faits, bool vitesse)
        {
            var s = new Suivi();
            s.Commencer("Téléchargement de HNH-2026.12.13.1", total, fichiers);
            if (vitesse) Thread.Sleep(1200);
            s.Ajouter((long)(total * part));
            for (int i = 0; i < faits; i++) s.FichierFait();
            s.Courant = "outil/vodka/VODKA/vodka.exe";
            // (Coupure : une première mesure, puis plus rien n'arrive pendant 0,45 s : la vitesse lue ensuite est 0.)
            if (!vitesse) { s.Debit(); Thread.Sleep(450); }
            return s;
        }

        // ---------- Les contrôles propres à ces écrans ----------

        static IEnumerable<DependencyObject> Descendants(DependencyObject racine)
        {
            int n = VisualTreeHelper.GetChildrenCount(racine);
            for (int i = 0; i < n; i++)
            {
                DependencyObject e = VisualTreeHelper.GetChild(racine, i);
                yield return e;
                foreach (DependencyObject x in Descendants(e)) yield return x;
            }
        }

        static bool Visible(FrameworkElement e, Visual racine)
        {
            for (DependencyObject x = e; x != null && x != racine; x = VisualTreeHelper.GetParent(x))
            {
                var u = x as UIElement;
                if (u != null && (u.Visibility != Visibility.Visible || u.Opacity <= 0)) return false;
            }
            return e.ActualWidth > 0 && e.ActualHeight > 0;
        }

        static bool DansTechnique(DependencyObject e, Visual racine)
        {
            for (DependencyObject x = e; x != null && x != racine; x = VisualTreeHelper.GetParent(x))
            {
                var f = x as FrameworkElement;
                if (f != null && "technique".Equals(f.Tag as string)) return true;
            }
            return false;
        }

        static bool Inactif(DependencyObject e, Visual racine)
        {
            for (DependencyObject x = e; x != null && x != racine; x = VisualTreeHelper.GetParent(x))
            {
                var u = x as UIElement;
                if (u != null && !u.IsEnabled) return true;
            }
            return false;
        }

        // Jamais à l'écran, hors de l'encadré « Technique » : les mots que refuse controle-noms.py (un prénom et deux
        // noms de la maison, écrits ici pour ne pas se trouver eux-mêmes), « privé » (le dépôt n'est jamais dit privé),
        // une adresse web.
        static readonly Regex MotsInterdits = new Regex(@"l[u]cas|fr[eèé]res?\b|famill[e]|\bpriv[eé]e?s?\b|https?://|github\.com/", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static List<string> Interdits(FrameworkElement racine)
        {
            var fautes = new List<string>();
            foreach (DependencyObject x in Descendants(racine))
            {
                var t = x as TextBlock;
                if (t == null || string.IsNullOrEmpty(t.Text) || !Visible(t, racine) || DansTechnique(t, racine)) continue;
                Match m = MotsInterdits.Match(t.Text);
                if (m.Success) fautes.Add("mot interdit à l'écran (« " + m.Value + " ») : « " + (t.Text.Length > 90 ? t.Text.Substring(0, 90) + "…" : t.Text) + " »");
            }
            return fautes.Distinct().ToList();
        }

        // La taille et le contraste de chaque texte visible posé sur une carte (hors boutons grisés, que WCAG
        // n'oblige pas) : le fond est celui du premier parent qui en a un ; un fond transparent est posé sur du blanc
        // (le pire cas : le décor le plus clair sous la carte). Défaut : moins de 13 points, ou un contraste sous 4,5:1.
        static List<string> Lisibilite(FrameworkElement racine, string image, ref double plusPetit, ref string ouPetit, ref double contrasteMin, ref string ouContraste)
        {
            var fautes = new List<string>();
            foreach (DependencyObject x in Descendants(racine))
            {
                var t = x as TextBlock;
                if (t == null || string.IsNullOrEmpty(t.Text) || !Visible(t, racine) || Inactif(t, racine) || !SurUneCarte(t, racine)) continue;
                string dit = t.Text.Length > 50 ? t.Text.Substring(0, 50) + "…" : t.Text;
                if (t.FontSize < plusPetit) { plusPetit = t.FontSize; ouPetit = image + " : « " + dit + " »"; }
                if (t.FontSize < 13) fautes.Add("texte trop petit (" + t.FontSize.ToString("0.#", Texte.Fr) + " points) : « " + dit + " »");
                Color? texte = Couleurs(t.Foreground).Select(c => (Color?)c).OrderBy(c => Luminance(c.Value)).FirstOrDefault();
                List<Color> fonds = null;
                for (DependencyObject p = VisualTreeHelper.GetParent(t); p != null && fonds == null; p = VisualTreeHelper.GetParent(p))
                {
                    // (Le fond peint : celui d'un Border, d'un Panel ou d'un bouton (son modèle peint son Background). Le
                    // Background d'un contrôle que son modèle ne peint pas, une case à cocher, n'est pas un fond.)
                    Brush b = p is Border ? ((Border)p).Background : p is Panel ? ((Panel)p).Background : p is Button ? ((Button)p).Background : null;
                    if (b != null) { List<Color> l = Couleurs(b).ToList(); if (l.Count > 0 && l.Any(c => c.A > 0)) fonds = l; }
                }
                if (texte == null || fonds == null) continue;
                double pire = double.MaxValue;
                foreach (Color tc in Couleurs(t.Foreground))
                    foreach (Color f in fonds)
                    {
                        Color sur = SurBlanc(f);
                        double l1 = Luminance(SurFond(tc, sur)), l2 = Luminance(sur);
                        double r = (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
                        if (r < pire) pire = r;
                    }
                if (pire < contrasteMin) { contrasteMin = pire; ouContraste = image + " : « " + dit + " »"; }
                if (pire < 4.5) fautes.Add("contraste faible (" + pire.ToString("0.0", Texte.Fr) + ":1) : « " + dit + " »");
            }
            return fautes.Distinct().ToList();
        }

        // Un texte posé sur une carte (Ui.Carte) ou sur la carte d'une question : les fonds connus de ces écrans.
        // (Le titre sur le ciel et la colonne des pages sont dessinés sur le décor : hors de ce contrôle.)
        static bool SurUneCarte(DependencyObject e, Visual racine)
        {
            Brush carte = Ui.B("Carte"), dense = Ui.B("CarteDense");
            for (DependencyObject x = e; x != null && x != racine; x = VisualTreeHelper.GetParent(x))
            {
                var b = x as Border;
                if (b != null && (b.Background == carte || b.Background == dense)) return true;
            }
            return false;
        }

        static IEnumerable<Color> Couleurs(Brush b)
        {
            var s = b as SolidColorBrush;
            if (s != null) { yield return Color.FromArgb((byte)(s.Color.A * s.Opacity), s.Color.R, s.Color.G, s.Color.B); yield break; }
            var g = b as GradientBrush;
            if (g != null) foreach (GradientStop a in g.GradientStops) yield return Color.FromArgb((byte)(a.Color.A * g.Opacity), a.Color.R, a.Color.G, a.Color.B);
        }

        static Color SurBlanc(Color c) { return SurFond(c, Colors.White); }

        static Color SurFond(Color c, Color fond)
        {
            double a = c.A / 255.0;
            return Color.FromRgb((byte)Math.Round(c.R * a + fond.R * (1 - a)), (byte)Math.Round(c.G * a + fond.G * (1 - a)), (byte)Math.Round(c.B * a + fond.B * (1 - a)));
        }

        static double Luminance(Color c)
        {
            Func<byte, double> lin = v => { double s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); };
            return 0.2126 * lin(c.R) + 0.7152 * lin(c.G) + 0.0722 * lin(c.B);
        }
    }
}
