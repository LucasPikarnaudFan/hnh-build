// HNH Launcher 1.8.0 : les cartes et les actions du coop à 4 joueurs sur le même écran (Coop.cs), et le bouton
// « Rassembler les journaux » de la page Rapport. Le coop est un choix de plus dans « Version du jeu » : quand il
// est choisi, Accueil et Lancement montrent sa page ; les autres pages restent celles de la version VODKA.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Hnh
{
    sealed partial class VuePrincipale
    {
        ResultatCoop coopDernier;
        readonly List<string> coopFichiersDonnes = new List<string>();

        // Le coop est la base choisie, et il est sur ce PC.
        bool ModeCoop { get { return E.InstallationPresente && E.Reglages != null && E.Reglages.BaseCoop && Coop.Etat(E.Racine).Present; } }

        string NiveauConfig { get { return E.Vodka != null && E.Vodka.Config != null ? E.Vodka.Config.Niveau : ConfigPc.Inconnue; } }

        // Dans la carte « Version du jeu » : ce qu'est le coop, et le bouton qui l'installe (jamais tout seul).
        void AjouterCoopDansBase(StackPanel c, EtatCoop ec, bool actif)
        {
            c.Children.Add(Ui.Note(ec.Present
                ? "« " + Coop.Nom + " » est sur ce PC, à côté des autres versions. " + Coop.Phrase + " " + Coop.PhraseMod
                : "« " + Coop.Nom + " » n'est pas encore sur ce PC : un clic l'installe à côté des autres versions. " + Coop.Phrase + " " + Coop.PhraseMod + " Le jeu, les sauvegardes et les réglages des autres versions ne sont pas touchés."));
            if (!ec.Present)
            {
                c.Children.Add(Ui.RangeeCentree(
                    Ui.Bouton("Installer « " + Coop.Nom + " »", () => Agir(() => InstallerCoop()), null, actif && !E.Occupe),
                    Ui.Bouton("Choisir le fichier…", () => Agir(() => ChoisirFichierCoop()), null, actif && !E.Occupe)));
                AjouterManquesCoop(c);
            }
        }

        // Après un essai d'installation qui n'a pas abouti : ce qui manque, par son nom exact, et comment le donner.
        void AjouterManquesCoop(StackPanel c)
        {
            ResultatCoop r = coopDernier;
            if (r == null || r.Reussi) return;
            c.Children.Add(Ui.Puce("Alerte", r.Message));
            foreach (ArchiveCoop a in r.Manquantes)
                c.Children.Add(Ui.Puce("Doux", "Fichier attendu : " + a.Nom + " (" + a.Taille.ToString("N0", Texte.Fr) + " octets). Il est cherché dans Téléchargements, dans le dossier du launcher et dans " + Coop.ArchivesDe(E.Racine) + "."));
        }

        FrameworkElement PageCoop(string titre)
        {
            var page = Ui.Pile(Ui.Titre(titre, E.Charge ? null : Ui.Pastille("Tour d'horizon en cours : fichiers, source, matériel…")));
            bool tourne = Programmes.JeuEnCours();
            page.Children.Add(CarteCoop(!E.Occupe && !tourne, tourne));
            page.Children.Add(CarteBase(!E.Occupe && !tourne));
            if (E.DernierePartie.Count > 0) page.Children.Add(CarteDernierePartie());
            page.Children.Add(CarteTechniqueCoop());
            return page;
        }

        FrameworkElement CarteCoop(bool actif, bool tourne)
        {
            EtatCoop ec = Coop.Etat(E.Racine);
            var carte = Ui.Carte(Ui.Section(Coop.Nom), Ui.Txt(Coop.Phrase, 14.5), Ui.Note(Coop.PhraseMod));
            var c = (StackPanel)carte.Child;
            if (ec.Pret) c.Children.Add(Ui.Puce("Bon", "Le coop est installé" + (ec.InstalleLe.Length > 0 ? " (le " + ec.InstalleLe + ")" : "") + ". Le jeu : " + ec.DossierJeu + "."));
            else c.Children.Add(Ui.Puce("Mauvais", "Le coop n'est pas complet : il manque " + string.Join(", ", ec.Manques) + ". « Réinstaller le coop » le remet en état."));
            if (tourne) c.Children.Add(Ui.Puce("Alerte", "Le jeu tourne déjà."));
            string niveau = NiveauConfig;
            bool s = Coop.EnSeriesS(E.Reglages.CoopProfil, niveau);
            c.Children.Add(Choix("Profil du coop", "coopprofil", E.Reglages.CoopProfil == Coop.SeriesX || E.Reglages.CoopProfil == Coop.SeriesS ? E.Reglages.CoopProfil : "auto", 3, actif, v => ChoisirProfilCoop(v),
                new[] { "auto", "D'après ce PC", (Coop.EnSeriesS("", niveau) ? "Series S" : "Series X") + " sur ce PC." },
                new[] { Coop.SeriesX, "Series X", "L'image la plus fine : pour une grosse config." },
                new[] { Coop.SeriesS, "Series S", "Plus léger : le choix de l'auteur du mod." }));
            c.Children.Add(Ui.Puce("Doux", "Le coop se lancera en " + (s ? "Series S" : "Series X") + ". Series X sur une grosse config, Series S sur les autres : c'est le choix « D'après ce PC »."));
            List<string> copies = Coop.Copies(E.Racine);
            c.Children.Add(Ui.Puce("Doux", "La partie en coop est rangée à part de ta partie normale. Copies protégées faites avant de jouer : " + (copies.Count == 0 ? "aucune pour l'instant" : copies.Count + ", la dernière " + QuandCopie(copies[0])) + "."));
            bool pret = ec.Pret && actif && E.Charge;
            c.Children.Add(Ui.RangeeCentree(
                Ui.BoutonJouer("JOUER EN COOP", () => Agir(() => JouerCoop()), pret, haloJouer),
                Ui.Bouton("Manuel du mod", () => OuvrirManuelCoop(), null, ec.Present),
                Ui.Bouton("Réinstaller le coop", () => Agir(() => InstallerCoop()), null, actif),
                Ui.Bouton("Choisir le fichier…", () => Agir(() => ChoisirFichierCoop()), null, actif)).Marge(0, 14, 0, 4));
            c.Children.Add(Ui.Note("« Jouer en coop » relit d'abord les programmes du mod, fait une copie protégée de la partie en coop, puis lance le mod. Le manuel du mod (les touches, le menu F8) est en anglais. Le coop commence sa propre partie : ta partie normale n'y est pas reprise, et elle n'est jamais touchée."));
            AjouterManquesCoop(c);
            return carte;
        }

        FrameworkElement CarteTechniqueCoop()
        {
            LancementVodka.Commande cmd = Coop.Commande(E.Racine, Coop.EnSeriesS(E.Reglages.CoopProfil, NiveauConfig));
            Border carte = Ui.Carte(Ui.Section("Technique"), MonoLigne(string.Join("\n", new[]
            {
                "dossier du coop : " + Coop.DossierDe(E.Racine),
                "archives gardées : " + Coop.ArchivesDe(E.Racine),
                "partie en coop : " + Path.Combine(Coop.DossierDe(E.Racine), Coop.Donnees),
                "journal du jeu : " + Path.Combine(Coop.DossierDe(E.Racine), Coop.JournalJeu),
                "mod : 4PlayersCoop 1.1.0 de vyksav (GPL-3.0-or-later), https://github.com/vyksav/4PlayersCoop ; son code source : 4PlayersCoop-v1.1.0-Corresponding-Source.zip, dans la même release de l'auteur",
                "commande : " + cmd.Texte
            })));
            carte.Tag = "technique";
            return carte;
        }

        Task ChoisirProfilCoop(string v)
        {
            E.Reglages.CoopProfil = v == Coop.SeriesX || v == Coop.SeriesS ? v : "";
            E.Reglages.Enregistrer();
            Journal.Info("Profil du coop choisi : " + (E.Reglages.CoopProfil.Length > 0 ? E.Reglages.CoopProfil : "d'après ce PC"));
            Rafraichir();
            return Task.FromResult(0);
        }

        void OuvrirManuelCoop()
        {
            string f = Path.Combine(Coop.DossierDe(E.Racine), Coop.Manuel);
            if (!File.Exists(f)) { Dire("Le manuel du mod (CONTROLS.md) n'est pas dans le dossier du coop.", "Alerte"); return; }
            try
            {
                // (Le bloc-notes de Windows : un fichier .md n'a pas toujours de programme pour l'ouvrir.)
                Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "notepad.exe"), "\"" + f + "\"") { UseShellExecute = false });
                Journal.Info("Ouvert à la demande : " + f);
            }
            catch (Exception e) { Dire("Impossible d'ouvrir le manuel du mod : " + e.Message, "Mauvais"); }
        }

        async Task ChoisirFichierCoop()
        {
            ManifesteCoop m = ManifesteCoop.ParDefaut();
            var d = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Choisir une archive du coop (" + string.Join(" ou ", m.AInstaller.Select(a => a.Nom)) + ")",
                Filter = "Archives zip (*.zip)|*.zip", CheckFileExists = true, Multiselect = true
            };
            string t = Coop.Telechargements();
            if (t.Length > 0 && Directory.Exists(t)) d.InitialDirectory = t;
            if (d.ShowDialog(Fenetre) != true) return;
            foreach (string f in d.FileNames) if (!coopFichiersDonnes.Any(x => Chemins.Memes(x, f))) coopFichiersDonnes.Add(f);
            await InstallerCoop();
        }

        // Installe ou réinstalle le coop : les archives déjà sur ce PC d'abord ; le réseau seulement là où les mises à
        // jour par GitHub sont permises (jamais sur le PC du banc).
        async Task InstallerCoop()
        {
            if (!E.InstallationPresente) { Aller(1); return; }
            string gene = Gene(false);
            if (gene != null) { Dire(gene, "Alerte"); return; }
            bool reseau = MajParGitHubIci;
            string racine = E.Racine;
            List<string> donnes = coopFichiersDonnes.ToList();
            ResultatCoop r = await Travailler("Installation du coop à 4 joueurs", true, (s, a) =>
            {
                var o = new OptionsCoop { Racine = racine };
                o.FichiersDonnes.AddRange(donnes);
                try
                {
                    if (reseau)
                    {
                        s.Etape = "Lecture de la liste du coop sur GitHub…";
                        DepotGitHub gh = Coop.SourceGitHub();
                        PublicationDistante pub;
                        string pourquoi;
                        ManifesteCoop m = Coop.LireRelease(gh, a, out pub, out pourquoi);
                        // (La liste reste celle du launcher : la release dit seulement lesquelles de ces archives elle porte.)
                        if (m != null)
                        {
                            o.Manifeste = m;
                            o.OuvrirRelease = (ar, pos, ct) => gh.Ouvrir(pub, ar.Sha256, pos, ct);
                        }
                        else Journal.Info("Coop : " + pourquoi + " ; la liste du launcher sert seule.");
                        o.OuvrirAdresse = Coop.OuvrirAdresse;
                    }
                    return Coop.Installer(o, s, a);
                }
                catch (OperationCanceledException) { return new ResultatCoop { Message = "Installation du coop arrêtée : rien n'a changé." }; }
            }, "Arrêter");
            if (r == null) return;       // (une autre opération était en cours, ou l'installation a été arrêtée : c'est déjà dit)
            coopDernier = r;
            if (r.Reussi)
            {
                coopFichiersDonnes.Clear();
                E.DernierePartie = new List<string>(r.Lignes);
                Dire(r.Message + " Choisis « " + Coop.Nom + " » dans « Version du jeu » pour y jouer.", "Bon");
            }
            else Dire(r.Message, "Alerte");
            Rafraichir();
        }

        async Task JouerCoop()
        {
            EtatCoop ec = Coop.Etat(E.Racine);
            if (!ec.Present) { Dire("Le coop n'est pas installé sur ce PC.", "Alerte"); return; }
            List<string> gene = await Task.Run(() => Vodka.CeQuiTourne());
            if (gene.Count == 0 && Programmes.JeuEnCours()) gene.Add("le jeu tourne déjà");
            if (gene.Count > 0) { Dire("Le jeu ne peut pas être lancé maintenant : " + string.Join(" ; ", gene) + ".", "Alerte"); return; }
            // game-dir.txt et options.ini : toujours ceux du launcher (le script du mod met une valeur d'options.ini telle
            // quelle sur la ligne de commande du jeu).
            try { if (Coop.EcrireReglages(E.Racine, ec.Dossier)) ec = Coop.Etat(E.Racine); }
            catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { Dire("Le coop n'est pas lancé : ses réglages (game-dir.txt, options.ini) n'ont pas pu être écrits (" + x.Message + ").", "Mauvais"); return; }
            if (!ec.Pret) { Dire("Le coop n'est pas complet : il manque " + string.Join(", ", ec.Manques) + ". « Réinstaller le coop » le remet en état.", "Mauvais"); return; }
            // Avant chaque partie : les programmes du mod, son script, ses listes et les bibliothèques de bin\ sont relus avec
            // les empreintes du launcher ; aucun fichier que le launcher n'a pas installé ne doit pouvoir être chargé dans le jeu.
            string dossier = ec.Dossier;
            List<string> refus = await Travailler("Vérification du coop", false, (s, a) => { s.Etape = "Lecture des programmes du mod…"; return Coop.Refus(dossier, ManifesteCoop.ParDefaut(), a); }, "Arrêter");
            if (refus == null) return;   // (arrêté : c'est déjà dit)
            if (refus.Count > 0)
            {
                Dire("Le coop n'est pas lancé : son dossier n'est plus celui que le launcher a installé (" + string.Join(" ; ", refus.Take(4)) + (refus.Count > 4 ? " ; et " + (refus.Count - 4) + " de plus" : "") + "). « Réinstaller le coop » le remet en état ; l'ancien dossier reste à côté.", "Mauvais");
                Journal.Erreur("Coop non lancé : " + string.Join(" | ", refus));
                return;
            }
            ConfigPc cfg = await ConfigPourLancer();
            bool seriesS = Coop.EnSeriesS(E.Reglages.CoopProfil, cfg != null ? cfg.Niveau : ConfigPc.Inconnue);
            DateTime quand = DateTime.Now;
            string racine = E.Racine;
            CopieCoop copie = await Task.Run(() => Coop.GarderSauvegardes(racine, "avant-partie", quand));
            if (!copie.Reussie) { Dire("La copie protégée de la partie en coop n'a pas pu se faire (" + copie.Erreur + ") : le jeu n'est pas lancé.", "Mauvais"); return; }
            LancementVodka.Commande commande = Coop.Commande(racine, seriesS);
            var resume = new List<string>
            {
                quand.ToString("dd/MM/yyyy HH:mm:ss", Texte.Fr) + " : " + Coop.Nom + ", profil " + (seriesS ? "Series S" : "Series X"),
                copie.Phrase,
                "commande : " + commande.Texte
            };
            Dire("Lancement du coop (" + (seriesS ? "Series S" : "Series X") + ")…");
            string sortie = Coop.FichierSortie(quand), exeJeu = Path.Combine(dossier, Coop.Exe);
            E.JeuLance = true;
            Ambiance.Jeu(true);
            OterLeClavier();
            LancementVodka.Resultat r;
            try
            {
                r = await Travailler("Coop à 4 joueurs", false, (s, a) =>
                {
                    s.Etape = "Démarrage du jeu…";
                    return LancementVodka.Lancer(commande, exeJeu, sortie,
                        l => s.Detail = l.Length > 90 ? l.Substring(0, 90) + "…" : l,
                        pid => { s.Etape = "Le jeu tourne"; LaisserPlaceAuJeu(pid.ToString(CultureInfo.InvariantCulture)); }, a);
                }, "Ne plus attendre le jeu");
            }
            finally { E.JeuLance = false; Ambiance.RegarderLeJeu(); Revenir(); }
            if (r == null) return;
            Finir(r, resume);
        }

        // ---------- « Rassembler les journaux » (page Rapport) ----------

        FrameworkElement CarteRassemblerJournaux()
        {
            return Ui.Carte(
                Ui.Section("Rassembler les journaux"),
                Ui.Txt("Un seul fichier zip, rangé dans Téléchargements, avec les journaux du launcher et ceux du jeu (play.log, crashes.log, les derniers fichiers de plantage) pour chaque version du jeu installée. À donner à la personne qui t'aide quand le jeu se ferme tout seul."),
                Ui.Puce("Alerte", Rapport.AvertissementJournaux).Marge(0, 12, 0, 10),
                Ui.Bouton("Rassembler les journaux", () => Agir(() => RassemblerJournaux()), null, !E.Occupe));
        }

        async Task RassemblerJournaux()
        {
            string sortie = Coop.Telechargements();
            if (sortie.Length == 0 || !Directory.Exists(sortie)) sortie = Rapport.DossierParDefaut(E.Racine);
            // La version choisie d'abord, puis les autres versions installées.
            var dossiers = new List<string>();
            string nom = "aucune";
            Action<string> ajouter = d => { if (!string.IsNullOrEmpty(d) && !dossiers.Any(x => Chemins.Memes(x, d))) dossiers.Add(d); };
            string coop = E.Racine.Length > 0 ? Path.Combine(Coop.DossierDe(E.Racine), "profile", "logs") : "";
            if (ModeCoop) { ajouter(coop); nom = Coop.Nom; }
            else if (PaquetActif != null) { ajouter(Path.Combine(PaquetActif.Dossier, "logs")); nom = PaquetActif.Nom; }
            if (E.Vodka != null) foreach (PaquetVodka x in E.Vodka.Paquets) ajouter(Path.Combine(x.Dossier, "logs"));
            if (coop.Length > 0 && Directory.Exists(coop)) ajouter(coop);
            DernierPlantage p = E.Plantage;
            List<string> derniere = E.DernierePartie.ToList();
            ResultatRapport r = await Travailler("Rassemblement des journaux", false, (s, a) => Rapport.RassemblerJournaux(sortie, nom, dossiers, p, derniere));
            E.DernierRapport = r;
            Dire(r.Reussi ? "Journaux rassemblés dans un seul fichier : " + r.Fichier + ". Rien n'a été envoyé : c'est toi qui le donnes."
                : "Les journaux n'ont pas pu être rassemblés : " + r.Erreur, r.Reussi ? "Bon" : "Mauvais");
            Rafraichir();
        }
    }
}
