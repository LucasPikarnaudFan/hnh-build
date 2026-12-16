// HNH Launcher : les aperçus. Chaque page est dessinée hors écran (aucune fenêtre n'est
// créée ni montrée) et enregistrée en PNG, à 96 et 144 points par pouce ; les textes coupés
// sont cherchés et listés dans controle-textes.txt.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Hnh
{
    static class Apercus
    {
        sealed class Format { public string Nom; public double Largeur, Hauteur, Ppp; }

        static readonly Format[] Formats =
        {
            new Format { Nom = "96", Largeur = 1280, Hauteur = 800, Ppp = 96 },
            new Format { Nom = "144", Largeur = 1280, Hauteur = 800, Ppp = 144 },
            // Un portable 1920 x 1080 réglé à 150 % : la fenêtre n'a que 1240 x 660 unités environ.
            new Format { Nom = "144-petit-ecran", Largeur = 1240, Hauteur = 660, Ppp = 144 },
        };

        static void Vider()
        {
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
        }

        static IEnumerable<DependencyObject> Descendants(DependencyObject racine)
        {
            int n = VisualTreeHelper.GetChildrenCount(racine);
            for (int i = 0; i < n; i++)
            {
                DependencyObject e = VisualTreeHelper.GetChild(racine, i);
                yield return e;
                foreach (DependencyObject d in Descendants(e)) yield return d;
            }
        }

        static bool Visible(FrameworkElement e, Visual racine)
        {
            for (DependencyObject d = e; d != null && d != racine; d = VisualTreeHelper.GetParent(d))
            {
                var u = d as UIElement;
                if (u != null && (u.Visibility != Visibility.Visible || u.Opacity <= 0)) return false;
            }
            return e.ActualWidth > 0 && e.ActualHeight > 0;
        }

        // Cherche les textes et les boutons coupés : texte plus large que sa place, texte plus
        // haut que sa place, élément qui dépasse à droite de la zone où il est affiché.
        static List<string> TextesCoupes(FrameworkElement racine)
        {
            var fautes = new List<string>();
            foreach (DependencyObject d in Descendants(racine))
            {
                var e = d as FrameworkElement;
                if (e == null || !(e is TextBlock || e is Button || e is CheckBox || e is RadioButton) || !Visible(e, racine)) continue;
                string dit = "";
                var t = e as TextBlock;
                if (t != null)
                {
                    if (string.IsNullOrEmpty(t.Text)) continue;
                    dit = t.Text.Length > 60 ? t.Text.Substring(0, 60) + "…" : t.Text;
                    var ft = new FormattedText(t.Text, CultureInfo.GetCultureInfo("fr-FR"), FlowDirection.LeftToRight, new Typeface(t.FontFamily, t.FontStyle, t.FontWeight, t.FontStretch), t.FontSize, Brushes.Black, 1.0);
                    if (t.TextWrapping == TextWrapping.NoWrap)
                    {
                        if (ft.WidthIncludingTrailingWhitespace > t.ActualWidth + 1.5) fautes.Add("texte coupé en largeur (" + ft.WidthIncludingTrailingWhitespace.ToString("0") + " > " + t.ActualWidth.ToString("0") + ") : « " + dit + " »");
                    }
                    else
                    {
                        // (Un point de marge : la largeur d'un texte aligné à gauche est arrondie au point
                        // d'écran, et un texte d'une ligne serait sinon compté sur deux.)
                        ft.MaxTextWidth = Math.Max(1, t.ActualWidth + 1);
                        if (!double.IsNaN(t.LineHeight) && t.LineHeight > 0) ft.LineHeight = t.LineHeight;
                        if (ft.Height > t.ActualHeight + 3) fautes.Add("texte coupé en hauteur (" + ft.Height.ToString("0") + " > " + t.ActualHeight.ToString("0") + ") : « " + dit + " »");
                    }
                }
                else dit = Convert.ToString((e as ContentControl).Content);
                // La zone d'affichage : le contenu défilant le plus proche, sinon la vue entière.
                FrameworkElement zone = racine;
                for (DependencyObject p = VisualTreeHelper.GetParent(e); p != null && p != racine; p = VisualTreeHelper.GetParent(p))
                    if (p is ScrollContentPresenter) { zone = (FrameworkElement)p; break; }
                try
                {
                    Rect b = e.TransformToAncestor(zone).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
                    if (b.Right > zone.ActualWidth + 1.5 || b.Left < -1.5) fautes.Add("dépasse en largeur (de " + Math.Max(b.Right - zone.ActualWidth, -b.Left).ToString("0") + ") : « " + dit + " »");
                    if (zone == racine && b.Bottom > zone.ActualHeight + 1.5) fautes.Add("dépasse en bas (de " + (b.Bottom - zone.ActualHeight).ToString("0") + ") : « " + dit + " »");
                }
                catch { }
            }
            return fautes.Distinct().ToList();
        }

        // « ou » : 0 le haut de la page, 0.5 son milieu, 1 le bas (pour les pages plus longues que la fenêtre).
        // « cible » : le titre d'une section, montrée en haut de la fenêtre (la page défile jusqu'à elle).
        static RenderTargetBitmap Enregistrer(FrameworkElement vue, Format f, string fichier, double ou, string cible = null)
        {
            vue.Measure(new Size(f.Largeur, f.Hauteur));
            vue.Arrange(new Rect(0, 0, f.Largeur, f.Hauteur));
            vue.UpdateLayout();
            Vider();
            vue.UpdateLayout();
            if (ou > 0 || cible != null)
            {
                // (La page est le premier contenu défilant qui a de quoi défiler.)
                ScrollViewer page = Descendants(vue).OfType<ScrollViewer>().FirstOrDefault(s => s.ScrollableHeight > 0);
                if (page != null)
                {
                    double vers = page.ScrollableHeight * ou;
                    var contenu = page.Content as UIElement;
                    TextBlock titre = cible == null || contenu == null ? null : Descendants(page).OfType<TextBlock>().FirstOrDefault(t => t.Text == cible);
                    if (titre != null) vers = Math.Max(0, titre.TranslatePoint(new Point(0, 0), contenu).Y - 36);
                    page.ScrollToVerticalOffset(vers);
                    vue.UpdateLayout();
                    Vider();
                    vue.UpdateLayout();
                }
            }
            double echelle = f.Ppp / 96.0;
            var image = new RenderTargetBitmap((int)Math.Round(f.Largeur * echelle), (int)Math.Round(f.Hauteur * echelle), f.Ppp, f.Ppp, PixelFormats.Pbgra32);
            image.Render(vue);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using (var flux = new FileStream(fichier, FileMode.Create, FileAccess.Write)) png.Save(flux);
            return image;
        }

        // L'ambiance arrêtée sur deux instants (page d'accueil, 1280 x 800 à 96 ppp) : deux images,
        // et ce qui les distingue. Rend la ligne à noter.
        static string AmbianceADeuxInstants(VuePrincipale vue, string dossier)
        {
            Func<bool> jeuAvant = Programmes.JeuEnCoursEssai, permisesAvant = Ambiance.PermisesEssai;
            Programmes.JeuEnCoursEssai = () => false;
            Ambiance.PermisesEssai = () => true;
            try
            {
                vue.Aller(0);
                vue.Ambiance.Constater(true);
                double[] instants = { 0, 3.75 };
                var points = new byte[2][];
                int largeur = 0, hauteur = 0;
                for (int k = 0; k < 2; k++)
                {
                    vue.Ambiance.AllerA(TimeSpan.FromSeconds(instants[k]));
                    RenderTargetBitmap image = Enregistrer(vue, Formats[0], Path.Combine(dossier, "anim-ambiance-" + (k == 0 ? "a" : "b") + "-96.png"), 0);
                    largeur = image.PixelWidth;
                    hauteur = image.PixelHeight;
                    points[k] = new byte[largeur * hauteur * 4];
                    image.CopyPixels(points[k], largeur * 4, 0);
                }
                long changes = 0, somme = 0;
                int max = 0;
                for (int i = 0; i + 3 < points[0].Length; i += 4)
                {
                    int plus = 0;
                    for (int c = 0; c < 3; c++)
                    {
                        int ecart = Math.Abs(points[0][i + c] - points[1][i + c]);
                        somme += ecart;
                        if (ecart > plus) plus = ecart;
                    }
                    if (plus >= 10) changes++;
                    if (plus > max) max = plus;
                }
                double part = 100.0 * changes / ((double)largeur * hauteur), moyen = 100.0 * somme / (3.0 * 255 * largeur * hauteur);
                bool marche = vue.Ambiance.EnMarche;
                // (L'ambiance est remise au repos et arrêtée : les vues suivantes sont dessinées immobiles.)
                vue.Ambiance.AllerA(TimeSpan.Zero);
                vue.Ambiance.Constater(false);
                return "Ambiance entre 0 s et 3,75 s (anim-ambiance-a-96.png, anim-ambiance-b-96.png ; " + (marche ? "en marche" : "ARRÊTÉE") + ") : " + part.ToString("0.00", Texte.Fr)
                    + " % des points changent d'au moins 10 sur 255 ; écart moyen sur toute l'image : " + moyen.ToString("0.000", Texte.Fr) + " % ; écart le plus grand : " + max + " sur 255.";
            }
            finally
            {
                Programmes.JeuEnCoursEssai = jeuAvant;
                Ambiance.PermisesEssai = permisesAvant;
            }
        }

        // ---------- Un autre PC (revue 55, point 2.7) ----------

        // Le matériel d'un autre PC (le même que les essais de l'installation : carte NVIDIA de 8 Go,
        // 16 Go de mémoire, 6 cœurs), à la place de celui de ce PC : le diagnostic conseille alors la
        // Series S. Le pilote reste celui de la vraie carte (il ne compte pas ici).
        static void MaterielAutrePc(Diagnostic d)
        {
            CarteGraphique vraie = d.Choisie;
            d.CpuNom = "Intel(R) Core(TM) i5-10400F (essai)";
            d.Coeurs = 6; d.Fils = 12; d.CoeursRapides = 6; d.CoeursEconomes = 0;
            d.RamInstallee = 16L << 30; d.RamUtilisable = (16L << 30) - (400L << 20); d.RamLibre = 9L << 30;
            var c = new CarteGraphique { Nom = "NVIDIA GeForce RTX 3060 Ti (essai)", Fabricant = "nvidia", Materielle = true, Choisie = true, MemoireDediee = 8L << 30, SourceMemoire = "essai (un autre PC)" };
            if (vraie != null) { c.PiloteWindows = vraie.PiloteWindows; c.Pilote = vraie.Pilote; c.PiloteDate = vraie.PiloteDate; }
            d.Cartes.Clear();
            d.Cartes.Add(c);
            d.Choisie = c;
        }

        // Une partie qui n'a pas démarré sur un autre PC, telle que le launcher la dit (revue 55, point 2.3) :
        // la copie protégée est faite pour de vrai dans l'installation d'essai ; le lancement, lui, est un
        // résultat d'essai, écrit comme PowerShell écrit un « throw » de launch-banc.ps1 (rien n'est lancé).
        static void PartiePasDemarree(VuePrincipale vue, Etat e)
        {
            PaquetVodka p = e.Vodka.Actif, c = e.Vodka.Commun ?? p;
            var quand = new DateTime(2026, 12, 12, 21, 30, 0);
            SauvegardesVodka.Copie copie = SauvegardesVodka.Garder(e.Racine, c, "avant-partie", quand);
            var resume = new List<string> { "« Continuer ma partie » : " + p.Nom + ", image " + ImageVodka.De(ImageVodka.ParDefaut).Nom + " (2560 × 1440)", SauvegardesVodka.Phrase(copie) };
            var r = new LancementVodka.Resultat { Code = 1, Lance = true, Debut = quand.AddSeconds(2), Fin = quand.AddSeconds(4), Sortie = LancementVodka.FichierSortie(p, "partie", quand.AddSeconds(2)) };
            const string jeu = @"D:\Jeux\GTA 6\jeu\game_scarlett_master.exe";
            r.Lignes.AddRange(new[]
            {
                "pas de jeu a " + jeu,
                "Au caractère " + p.Lanceur + ":23 : 49",
                "+ ... ot (Test-Path -LiteralPath $title)) { throw \"pas de jeu a $title\" }",
                "+                                           ~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~",
                "    + CategoryInfo          : OperationStopped: (pas de jeu a D:...rlett_master.exe:String) [], RuntimeException",
                "    + FullyQualifiedErrorId : pas de jeu a " + jeu,
                " ",
            });
            vue.Finir(r, resume);
        }

        // Les mots de l'équipe à ne pas montrer sur un autre PC hors de l'encadré « Technique » (revue 55, point 2.6).
        static readonly System.Text.RegularExpressions.Regex MotsDeLEquipe = new System.Text.RegularExpressions.Regex(
            @"pipeline|upscaler|launch-banc|HNH-Setup|BUILD\.txt|piste de FPS|\bsecours\b|\bbanc\b|jouer\.ps1|LARP_|settings\.ini|bindings\.ini|hnh-pc\.ini|-Reglages|warm-manifest",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        static bool DansTechnique(DependencyObject e, Visual racine)
        {
            for (DependencyObject d = e; d != null && d != racine; d = VisualTreeHelper.GetParent(d))
            {
                var f = d as FrameworkElement;
                if (f != null && "technique".Equals(f.Tag as string)) return true;
            }
            return false;
        }

        static List<string> MotsTechniques(FrameworkElement racine)
        {
            var fautes = new List<string>();
            foreach (DependencyObject d in Descendants(racine))
            {
                var t = d as TextBlock;
                if (t == null || string.IsNullOrEmpty(t.Text) || !Visible(t, racine) || DansTechnique(t, racine)) continue;
                System.Text.RegularExpressions.Match m = MotsDeLEquipe.Match(t.Text);
                if (m.Success) fautes.Add("mot technique hors de l'encadré « Technique » (« " + m.Value + " ») : « " + (t.Text.Length > 90 ? t.Text.Substring(0, 90) + "…" : t.Text) + " »");
            }
            return fautes.Distinct().ToList();
        }

        // P4 (revue 68) : la page « Installation et mises à jour » montre, sur le PC principal (celui du banc), la carte
        // « Version du launcher » et pas la marche « Nouvelle version » ; sur un autre PC, la marche et ses
        // gestes numérotés. Rien n'est dessiné : les textes de la page sont lus. Rend la ligne de controle-textes.txt.
        static string CartesDeVersion(VuePrincipale vue)
        {
            vue.Dire("", "Accent");
            vue.FermerQuestion();
            vue.Aller(1);
            Format f = Formats[0];
            vue.Measure(new Size(f.Largeur, f.Hauteur));
            vue.Arrange(new Rect(0, 0, f.Largeur, f.Hauteur));
            vue.UpdateLayout();
            Vider();
            vue.UpdateLayout();
            var textes = new HashSet<string>(Descendants(vue).OfType<TextBlock>().Select(t => t.Text ?? ""));
            string[] etapes = VuePrincipale.EtapesNouvelleVersion;
            int vues = Enumerable.Range(0, etapes.Length).Count(i => textes.Contains((i + 1) + ". " + etapes[i])) + (textes.Contains("Nouvelle version du launcher") ? 1 : 0);
            string marche = vues == etapes.Length + 1 ? "oui" : vues == 0 ? "non" : "en partie (" + vues + " textes sur " + (etapes.Length + 1) + ")";
            bool equipe = textes.Contains(VuePrincipale.PhraseVersionEquipe);
            return "Cartes de version (page « Installation et mises à jour ») : marche-a-la-main=" + marche + " ; carte-equipe=" + (equipe ? "oui" : "non");
        }

        // (1.5.3, décision I) Avec "partage_auto": true dans les réglages (essais.ps1 l'y écrit), le démarrage du
        // launcher ne lance aucun partage : aucun port en écoute par ce processus (TCP en écoute, UDP lié ; IPv4 et
        // IPv6), aucune carte ni aucun texte du partage sur l'accueil, « Installation et mises à jour » et
        // « Téléchargement ». Rien n'est dessiné : les textes des pages sont lus. Rend la ligne de controle-textes.txt
        // et compte les défauts.
        static readonly string[] MotsDuPartage = { "Partager", "Partage en marche", "PC qui partage", "Radmin", "Chercher les PC", "Changer le code", "Code affiché" };

        static string PartageDecisionI(VuePrincipale vue, Etat e, ref int defauts)
        {
            bool auto = e.Reglages.PartageAuto;
            if (EntrePc.Permis) { defauts++; return "Partage-1.5.3 : INTERRUPTEUR OUVERT (EntrePc.Permis) : rien n'est essayé, pour n'ouvrir aucun port"; }
            Task t = vue.PartagerAuDemarrage();
            bool lance = e.Partage != null || !t.IsCompleted;
            int tcp, udp;
            Ecoutes.DeCeProcessus(out tcp, out udp);
            var vus = new List<string>();
            foreach (int page in new[] { 0, 1, VuePrincipale.PageTelechargementNo })
            {
                vue.Dire("", "Accent");
                vue.FermerQuestion();
                vue.Aller(page);
                Format f = Formats[0];
                vue.Measure(new Size(f.Largeur, f.Hauteur));
                vue.Arrange(new Rect(0, 0, f.Largeur, f.Hauteur));
                vue.UpdateLayout();
                Vider();
                vue.UpdateLayout();
                foreach (string texte in Descendants(vue).OfType<TextBlock>().Select(x => x.Text ?? "").Distinct())
                    foreach (string mot in MotsDuPartage)
                        if (texte.IndexOf(mot, StringComparison.OrdinalIgnoreCase) >= 0) vus.Add("page " + page + " : « " + mot + " » dans « " + (texte.Length > 80 ? texte.Substring(0, 80) + "…" : texte) + " »");
            }
            if (!auto || lance || tcp + udp > 0 || vus.Count > 0) defauts++;
            return "Partage-1.5.3 : partage_auto=" + (auto ? "oui" : "non") + " ; lance=" + (lance ? "OUI" : "non") + " ; ports-ecoute=" + (tcp + udp) + " (tcp " + tcp + ", udp " + udp + ") ; textes-partage="
                + (vus.Count == 0 ? "aucun" : string.Join(" | ", vus));
        }

        // Les ports de ce processus : TCP en écoute et UDP liés (GetExtendedTcpTable, GetExtendedUdpTable).
        static class Ecoutes
        {
            [DllImport("iphlpapi.dll")]
            static extern uint GetExtendedTcpTable(IntPtr table, ref int taille, bool trie, int af, int classe, uint reserve);
            [DllImport("iphlpapi.dll")]
            static extern uint GetExtendedUdpTable(IntPtr table, ref int taille, bool trie, int af, int classe, uint reserve);
            const int Ipv4 = 2, Ipv6 = 23, TcpEcoutePid = 3, UdpPid = 1;

            public static void DeCeProcessus(out int tcp, out int udp)
            {
                int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
                tcp = Compter(true, Ipv4, pid) + Compter(true, Ipv6, pid);
                udp = Compter(false, Ipv4, pid) + Compter(false, Ipv6, pid);
            }

            // Une table : le nombre de lignes (4 octets), puis les lignes. TCP IPv4 : 24 octets, le processus à +20 ;
            // TCP IPv6 : 56, à +52 ; UDP IPv4 : 12, à +8 ; UDP IPv6 : 28, à +24.
            static int Compter(bool estTcp, int af, int pid)
            {
                for (int essai = 0; essai < 3; essai++)
                {
                    int taille = 0;
                    if (estTcp) GetExtendedTcpTable(IntPtr.Zero, ref taille, false, af, TcpEcoutePid, 0);
                    else GetExtendedUdpTable(IntPtr.Zero, ref taille, false, af, UdpPid, 0);
                    taille += 4096;
                    IntPtr t = Marshal.AllocHGlobal(taille);
                    try
                    {
                        uint r = estTcp ? GetExtendedTcpTable(t, ref taille, false, af, TcpEcoutePid, 0) : GetExtendedUdpTable(t, ref taille, false, af, UdpPid, 0);
                        if (r == 122) continue;   // (la table a grandi entre-temps)
                        if (r != 0) throw new InvalidOperationException("table des ports illisible (code " + r + ")");
                        int n = Marshal.ReadInt32(t), ligne, ou;
                        if (estTcp) { ligne = af == Ipv4 ? 24 : 56; ou = af == Ipv4 ? 20 : 52; }
                        else { ligne = af == Ipv4 ? 12 : 28; ou = af == Ipv4 ? 8 : 24; }
                        int c = 0;
                        for (int i = 0; i < n; i++) if (Marshal.ReadInt32(t, 4 + i * ligne + ou) == pid) c++;
                        return c;
                    }
                    finally { Marshal.FreeHGlobal(t); }
                }
                throw new InvalidOperationException("table des ports illisible");
            }
        }

        // Rend le nombre de textes coupés trouvés (0 : tout est lisible).
        public static int Faire(string dossier, Arguments a)
        {
            Directory.CreateDirectory(dossier);
            // (--autre-pc : seulement sur une installation d'essai, la scène f06 y écrit une copie protégée.)
            bool autrePc = a.A("autre-pc");
            // (Revue 64, remarque R5 : le chemin normalisé, « ..\ » résolu, comme le fait essais.ps1.)
            string installation = "";
            try { if (a.Valeur("installation").Length > 0) installation = Path.GetFullPath(a.Valeur("installation")); }
            catch (Exception) { installation = ""; }
            if (autrePc && (!a.A("vodka") || installation.IndexOf("hnh-launcher-essai", StringComparison.OrdinalIgnoreCase) < 0))
            {
                File.WriteAllText(Path.Combine(dossier, "controle-textes.txt"), "--autre-pc : seulement avec --vodka et sur une installation d'essai (un chemin qui contient hnh-launcher-essai) ; rien n'est dessiné.\r\nTotal : 1 défaut(s).\r\n", new UTF8Encoding(true));
                return 1;
            }
            if (autrePc) Diagnostiquer.MaterielEssai = MaterielAutrePc;
            try { return Dessiner(dossier, a, autrePc); }
            finally { Diagnostiquer.MaterielEssai = null; }
        }

        static int Dessiner(string dossier, Arguments a, bool autrePc)
        {
            var compte = new StringBuilder();
            int total = 0;
            var vue = new VuePrincipale();
            Etat e = vue.E;
            Horizon.Contexte(e, a);
            string exeMateriel = a.Valeur("exe-materiel").Length > 0 ? a.Valeur("exe-materiel") : null;
            Horizon.ToutLire(e, null, CancellationToken.None, null, exeMateriel);
            Journal.Info("Aperçus : état lu (installation " + e.Racine + ", source " + e.DossierSource + ").");

            var scenes = new List<KeyValuePair<string, Action>>();
            Action<string, Action> scene = (nom, prepare) => scenes.Add(new KeyValuePair<string, Action>(nom, prepare));
            // (La section que la scène montre en haut de la fenêtre : la page défile jusqu'à elle.)
            var cibles = new Dictionary<string, string>();
            // (--vodka --autre-pc : les pages d'un autre PC, sans banc ni secours, matériel en Series S.)
            if (autrePc)
            {
                Journal.Info("Aperçus d'un autre PC : base " + e.Vodka.Base + (e.Vodka.ModeVodka ? " (" + e.Vodka.Actif.Dossier + ")" : "") + ", banc « " + e.Vodka.BancJouer + " », secours " + e.Vodka.Secours + ", préréglage conseillé " + (e.Diag != null ? e.Diag.Prereglage : "?"));
                scene("f01-accueil", () => vue.Aller(0));
                scene("f02-lancement", () => vue.Aller(4));
                scene("f02a-lancement-milieu", () => vue.Aller(4));
                scene("f02b-lancement-bas", () => vue.Aller(4));
                scene("f03-image-et-reglages", () => vue.Aller(5));
                scene("f03b-reglages", () => vue.Aller(5));
                cibles["f03b-reglages"] = "Fluidité et réglages de l'image";
                scene("f04-touches", () => vue.Aller(5));
                cibles["f04-touches"] = "Touches du clavier et de la souris";
                scene("f04b-touches-bas", () => vue.Aller(5));
                scene("f05-question-touches-origine", () => { vue.Aller(5); vue.QuestionTouchesOrigine(); });
                scene("f06-jeu-pas-demarre", () => { vue.FermerQuestion(); PartiePasDemarree(vue, e); vue.Aller(0); });
                scene("f06b-lancement-apres-refus-bas", () => { vue.Dire("", "Accent"); vue.Aller(4); });
            }
            // (--vodka : les pages du jeu sous VODKA, sur une installation qui a notre build VODKA.)
            else if (a.A("vodka"))
            {
                Journal.Info("Aperçus VODKA : base " + e.Vodka.Base + (e.Vodka.ModeVodka ? " (" + e.Vodka.Actif.Dossier + ")" : ""));
                scene("v01-accueil", () => vue.Aller(0));
                scene("v02-lancement", () => vue.Aller(4));
                scene("v02b-lancement-bas", () => vue.Aller(4));
                scene("v03-reglages-jeu", () => vue.Aller(5));
                scene("v03a-reglages-jeu-quart", () => vue.Aller(5));
                scene("v03b-reglages-jeu-milieu", () => vue.Aller(5));
                scene("v03c-reglages-jeu-trois-quarts", () => vue.Aller(5));
                scene("v03d-reglages-jeu-bas", () => vue.Aller(5));
                scene("v04-question-mesure", () => { vue.Aller(0); vue.QuestionMesure(); });
                scene("v05-question-touches-origine", () => { vue.FermerQuestion(); vue.Aller(5); vue.QuestionTouchesOrigine(); });
                scene("v06-secours-lancement", () => { vue.FermerQuestion(); Vodka.Choisir(e.Vodka, Vodka.Secours); vue.Aller(4); });
                scene("v07-secours-accueil", () => vue.Aller(0));
                // (1.8.0, relecture du 15 déc. 2026) Le coop choisi : sa page, prête puis incomplète, puis le retour vers une autre
                // version par la carte « Version du jeu ». L'état est donné d'avance : aucun fichier du coop n'est écrit ni cherché.
                string baseAvant = e.Vodka.Base;
                Func<bool, EtatCoop> etatCoop = pret =>
                {
                    var x = new EtatCoop { Dossier = Coop.DossierDe(e.Racine), Present = true, Pret = pret, VersionMod = "1.1.0", BaseMod = "LarpCity 1.2.4", InstalleLe = "16/12/2026 15:30", DossierJeu = Path.Combine(e.Racine, "jeu") };
                    if (!pret) x.Manques.Add(Coop.Exe);
                    return x;
                };
                scene("v08-coop-accueil", () => { Vodka.Choisir(e.Vodka, baseAvant); Coop.EtatForce = r => etatCoop(true); e.Reglages.BaseCoop = true; vue.Aller(0); });
                scene("v09-coop-lancement-bas", () => vue.Aller(4));
                scene("v10-coop-incomplet", () => { Coop.EtatForce = r => etatCoop(false); vue.Aller(0); });
                scene("v11-coop-retour", () => { Coop.EtatForce = r => etatCoop(true); e.Reglages.BaseCoop = false; vue.Aller(4); });
            }
            else
            {
            scene("01-accueil", () => vue.Aller(0));
            scene("02-installation", () => vue.Aller(1));
            scene("02b-installation-bas", () => vue.Aller(1));
            scene("03-installation-copie-en-cours", () =>
            {
                // Une copie en cours : 37 % de 209 Go, 412 Mo/s.
                var s = new Suivi();
                long total2 = 224001114630L;
                s.Commencer("Mise à jour depuis la source", total2, 109);
                s.Ajouter((long)(total2 * 0.37));
                for (int i = 0; i < 41; i++) s.FichierFait();
                s.Courant = "jeu/levels.rpf";
                vue.MontrerActivite("Mise à jour depuis la source", s);
                vue.Aller(1);
            });
            scene("04-verifier", () =>
            {
                vue.CacherActivite();
                if (e.M != null && e.InstallationPresente)
                {
                    e.Verification = Installation.Comparer(e.M, e.Racine, Controle.Complet, null, null, CancellationToken.None);
                    Horizon.ChercherProblemes(e);
                }
                vue.Aller(2);
            });
            scene("05-diagnostic", () => vue.Aller(3));
            scene("05b-diagnostic-milieu", () => vue.Aller(3));
            scene("05c-diagnostic-bas", () => vue.Aller(3));
            scene("06-lancement", () => vue.Aller(4));
            scene("06b-lancement-bas", () => vue.Aller(4));
            scene("06c-reglages-jeu", () => vue.Aller(5));
            scene("06d-reglages-jeu-milieu", () => vue.Aller(5));
            scene("06e-reglages-jeu-bas", () => vue.Aller(5));
            scene("07-rapport", () =>
            {
                e.DernierRapport = Rapport.Creer(e.Racine, Path.Combine(Chemins.DonneesAppli, "rapports"), e.Diag, e.Plantage);
                e.DossierRapport = Rapport.DossierParDefaut(e.Racine);
                vue.Aller(6);
            });
            scene("08-journal", () => vue.Aller(7));
            scene("09-question", () =>
            {
                vue.Aller(3);
                vue.Demander("Vider le cache de shaders ?", "Le dossier du cache de shaders va être renommé en « cache.ancien-date » : rien n'est supprimé. L'outil en refera un neuf ; la préparation des shaders sera à refaire (plusieurs minutes). Taille actuelle du cache : 2,3 Go.", "Vider le cache de shaders");
            });
            scene("10-assistant-place", () =>
            {
                // (La question de la scène précédente reste sans réponse : une nouvelle la remplace, puis est fermée.)
                e.Assistant = 3;
                e.AssistantDossier = "D:\\GTA6-PC";
                e.AssistantPlaceSuffit = false;
                e.AssistantPlace = "Il manque 41,2 Go sur D:\\ : il faut 215,6 Go (208,6 Go à copier, 3 Go de marge, 4 Go pour les shaders) et il reste 174,4 Go. Libère de la place ou choisis un autre dossier, puis recommence : rien n'a été copié. Disque : SSD NVMe (Samsung SSD 990 PRO 2TB).";
                vue.Dire("", "Accent");
                vue.FermerQuestion();
                vue.Aller(1);
            });
            scene("11-assistant-copie", () =>
            {
                e.Assistant = 4;
                var s = new Suivi();
                s.Commencer("Copie des fichiers", 224001114630L, 109);
                s.Ajouter(61203283968L);
                for (int i = 0; i < 12; i++) s.FichierFait();
                s.Courant = "jeu/levels.rpf";
                vue.MontrerActivite("Copie des fichiers", s);
                vue.Aller(1);
            });
            scene("12-sans-installation", () =>
            {
                vue.CacherActivite();
                e.Assistant = 0;
                e.InstallationPresente = false;
                e.Racine = "";
                e.Comp = null;
                e.Pont = null;
                e.Plantage = null;
                vue.Dire("La mise à jour du launcher vers la version 1.3.0 a échoué : la nouvelle version n'a pas confirmé qu'elle fonctionne en 30 secondes. C'est l'ancienne version (" + Appli.VersionTexte + ") qui est en place ; tout fonctionne comme avant.", "Mauvais");
                vue.Aller(0);
            });
            // (Revue 55, remarque 3.6 : le bandeau rouge de la scène 12 est fermé, il n'a rien à faire ici.)
            scene("13-telechargement", () => { vue.Dire("", "Accent"); vue.Aller(VuePrincipale.PageTelechargementNo); });
            scene("14-carte-graphique", () => { vue.Dire("", "Accent"); vue.ApercuCarteRefusee(); });
            }

            // D'abord l'ambiance à deux instants, tant que l'état lu est intact.
            string ligneAmbiance;
            try { ligneAmbiance = AmbianceADeuxInstants(vue, dossier); }
            catch (Exception x) { Journal.Erreur("Aperçu de l'ambiance à deux instants", x); ligneAmbiance = "Ambiance à deux instants : NON DESSINÉE : " + x.Message; }

            foreach (var s in scenes)
            {
                try { s.Value(); }
                catch (Exception x) { Journal.Erreur("Aperçu « " + s.Key + " » : préparation impossible", x); compte.AppendLine(s.Key + " : PRÉPARATION IMPOSSIBLE : " + x.Message); total++; continue; }
                double ou = s.Key.EndsWith("-bas", StringComparison.Ordinal) ? 1 : s.Key.EndsWith("-milieu", StringComparison.Ordinal) ? 0.5
                    : s.Key.EndsWith("-trois-quarts", StringComparison.Ordinal) ? 0.75 : s.Key.EndsWith("-quart", StringComparison.Ordinal) ? 0.25 : 0;
                string cible;
                cibles.TryGetValue(s.Key, out cible);
                foreach (Format f in Formats)
                {
                    string fichier = Path.Combine(dossier, s.Key + "-" + f.Nom + ".png");
                    try
                    {
                        Enregistrer(vue, f, fichier, ou, cible);
                        List<string> fautes = TextesCoupes(vue);
                        // (Sur un autre PC : aucun mot de l'équipe hors de l'encadré « Technique ».)
                        if (autrePc) fautes.AddRange(MotsTechniques(vue));
                        compte.AppendLine(Path.GetFileName(fichier) + " (" + f.Largeur + " x " + f.Hauteur + " unités, " + f.Ppp + " ppp, " + new FileInfo(fichier).Length + " octets) : " + (fautes.Count == 0 ? "aucun texte coupé" : fautes.Count + " texte(s) coupé(s)"));
                        foreach (string faute in fautes) compte.AppendLine("    " + faute);
                        total += fautes.Count;
                    }
                    catch (Exception x)
                    {
                        Journal.Erreur("Aperçu « " + s.Key + " » non dessiné", x);
                        compte.AppendLine(Path.GetFileName(fichier) + " : NON DESSINÉ : " + x);
                        total++;
                    }
                }
            }
            // (1.5.3, décision I : après les scènes, pour que leurs images ne changent pas.)
            string lignePartage = null;
            if (!autrePc && !a.A("vodka"))
            {
                try { lignePartage = PartageDecisionI(vue, e, ref total); }
                catch (Exception x) { Journal.Erreur("Aperçus : partage (décision I)", x); lignePartage = "Partage-1.5.3 : NON CONTRÔLÉ : " + x.Message; total++; }
            }
            // (P4, revue 68 : après les scènes, pour que leurs images ne changent pas.)
            string ligneCartes = null;
            if (autrePc || a.A("vodka"))
            {
                try { ligneCartes = CartesDeVersion(vue); }
                catch (Exception x) { Journal.Erreur("Aperçus : cartes de version", x); ligneCartes = "Cartes de version : NON LUES : " + x.Message; total++; }
            }
            compte.AppendLine();
            if (ligneCartes != null) compte.AppendLine(ligneCartes);
            if (lignePartage != null) compte.AppendLine(lignePartage);
            compte.AppendLine(ligneAmbiance);
            compte.AppendLine("Total : " + total + " défaut(s).");
            File.WriteAllText(Path.Combine(dossier, "controle-textes.txt"), compte.ToString(), new UTF8Encoding(true));
            Journal.Info("Aperçus : " + scenes.Count + " scènes x " + Formats.Length + " formats dans " + dossier + " ; " + total + " défaut(s).");
            return total == 0 ? 0 : 1;
        }
    }
}
