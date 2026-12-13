// HNH Launcher 1.6.0 : les essais de la copie du jeu par le réseau (T2 ; plan 1.6.0, B.4 à B.6 et C.5 point 9 ;
// tâche 107, T6), en boucle locale, sur des données au hasard fabriquées sur D: (jamais le jeu, jamais sur C: :
// règles 20 et 29). Le partage du launcher écoute sur 127.0.0.1 ; un relais TCP, sur 127.0.0.1 aussi, se met entre le
// client et le partage : il compte les connexions (combien à la fois) et les octets, et sait freiner (par connexion :
// l'hypothèse H1 du plan ; en tout : H2 et H3), couper toutes les connexions puis refuser un moment (une coupure du
// réseau), ou changer un octet en route (un morceau abîmé). Ces mesures ne dépendent pas de la façon dont la copie est
// écrite : les mêmes essais, passés sur la 1.5.2 puis sur la branche de T2, montrent ce que T2 change.
// Le pair 1.5.x est un vrai 1.5.2 : le même programme d'essai, compilé depuis le commit 0a2684d (essais.ps1 le
// fabrique), lancé à part comme serveur ou comme client (--serveur-partage-essai, --client-partage-essai).
//
// Ce fichier n'entre que dans le programme d'essai (essai-160.exe), compilé à part par essais.ps1 avec HNH_ESSAIS_160 :
// le launcher publié n'en contient rien. HNH_AVEC_MORCEAU (src\Partage.cs connaît MORCEAU) ajoute les essais propres
// au protocole de T2, quand il est là.
//
//   essai-160.exe --essai-copie-reseau <dossier « hnh-launcher-essai »> [--donnees-copie D:\HNH-essais-copie]
//                 [--pair-152 <essai-160.exe compilé depuis 0a2684d>] [--rapide]
// Résultat : <dossier>\essai-copie-resultat.txt ; code de sortie : le nombre de contrôles en échec.
#if HNH_ESSAIS_160
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Hnh
{
    // Un relais TCP sur 127.0.0.1, entre le client et le partage.
    sealed class Relais : IDisposable
    {
        sealed class Liaison
        {
            public Socket Client, Serveur;
            public long VersClient;
            public double Prochain;   // (frein par connexion) l'instant, en secondes, où le prochain octet peut partir
            public readonly MemoryStream Debut = new MemoryStream();   // le début de ce que le client envoie (son verbe)
            public bool VerbeLu;
        }

        readonly TcpListener ecoute;
        readonly int portServeur;
        readonly object verrou = new object();
        readonly List<Liaison> liaisons = new List<Liaison>();
        readonly Stopwatch horloge = Stopwatch.StartNew();
        volatile bool arrete;
        double prochainTotal;
        DateTime refusJusqua = DateTime.MinValue;

        public int Port { get; private set; }
        public int Connexions, Actives, ActivesMax, Refusees, Coupures;
        public long VersClient, VersServeur;
        public long LimiteParConnexion;     // octets par seconde, sens partage -> client (0 : sans frein)
        public long LimiteTotale;           // octets par seconde, toutes connexions (0 : sans frein)
        public long CouperApres = -1;       // au total, sens partage -> client : toutes les connexions sont coupées, une fois
        public int RefusMs = 3000;          // après la coupure, les nouvelles connexions sont refusées pendant ce temps
        public long AbimerA = -1;           // cet octet d'une connexion (sens partage -> client) est changé, une fois
        public volatile bool Abime;
        // Les verbes reçus du client (le premier mot de sa deuxième ligne : BONJOUR, MANIFESTE, FICHIER, PUBLICATION,
        // CONTENU... ; « GET » pour la page), lus au passage sans rien changer.
        public readonly System.Collections.Concurrent.ConcurrentQueue<string> Verbes = new System.Collections.Concurrent.ConcurrentQueue<string>();
        public string VerbesVus { get { return string.Join(",", Verbes.ToArray()); } }

        public Relais(int portServeur)
        {
            this.portServeur = portServeur;
            ecoute = new TcpListener(IPAddress.Loopback, 0);
            ecoute.Start(64);
            Port = ((IPEndPoint)ecoute.LocalEndpoint).Port;
            new Thread(Accueillir) { IsBackground = true, Name = "relais-accueil" }.Start();
        }

        public void Remettre()
        {
            lock (verrou)
            {
                Connexions = ActivesMax = Refusees = Coupures = 0;
                VersClient = VersServeur = 0;
                LimiteParConnexion = LimiteTotale = 0;
                CouperApres = AbimerA = -1;
                Abime = false;
                refusJusqua = DateTime.MinValue;
                prochainTotal = 0;
                string x;
                while (Verbes.TryDequeue(out x)) { }
            }
        }

        // Le verbe d'une connexion : le premier mot de la deuxième ligne du client (la première dit le protocole).
        void Lire(Liaison l, byte[] t, int n)
        {
            if (l.VerbeLu) return;
            l.Debut.Write(t, 0, Math.Min(n, 8192 - (int)Math.Min(8192, l.Debut.Length)));
            string texte = Encoding.ASCII.GetString(l.Debut.GetBuffer(), 0, (int)l.Debut.Length);
            if (texte.StartsWith("GET ", StringComparison.Ordinal)) { l.VerbeLu = true; Verbes.Enqueue("GET"); return; }
            string[] lignes = texte.Split('\n');
            if (lignes.Length >= 3 || (lignes.Length == 2 && texte.EndsWith("\n", StringComparison.Ordinal)))
            {
                l.VerbeLu = true;
                string v = lignes[1].Trim().Split(' ')[0];
                Verbes.Enqueue(v.Length > 0 ? v : "?");
            }
            else if (l.Debut.Length >= 8192) { l.VerbeLu = true; Verbes.Enqueue("?"); }
        }

        void Accueillir()
        {
            while (!arrete)
            {
                Socket c;
                try { c = ecoute.AcceptSocket(); }
                catch { if (arrete) return; continue; }
                bool refus;
                lock (verrou) refus = DateTime.UtcNow < refusJusqua;
                if (refus) { Interlocked.Increment(ref Refusees); Brutal(c); continue; }
                Socket s = null;
                try
                {
                    s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    s.Connect(IPAddress.Loopback, portServeur);
                }
                catch { Brutal(c); if (s != null) Brutal(s); continue; }
                c.NoDelay = s.NoDelay = true;
                var l = new Liaison { Client = c, Serveur = s };
                lock (verrou)
                {
                    liaisons.Add(l);
                    Connexions++;
                    Actives++;
                    if (Actives > ActivesMax) ActivesMax = Actives;
                }
                int restants = 2;
                Action fin = () =>
                {
                    if (Interlocked.Decrement(ref restants) > 0) return;
                    lock (verrou) { if (liaisons.Remove(l)) Actives--; }
                    try { c.Close(); } catch { }
                    try { s.Close(); } catch { }
                };
                new Thread(() => { Pomper(l, false); fin(); }) { IsBackground = true, Name = "relais-vers-partage" }.Start();
                new Thread(() => { Pomper(l, true); fin(); }) { IsBackground = true, Name = "relais-vers-client" }.Start();
            }
        }

        static void Brutal(Socket s)
        {
            try { s.LingerState = new LingerOption(true, 0); } catch { }
            try { s.Close(); } catch { }
        }

        void Pomper(Liaison l, bool versClient)
        {
            Socket de = versClient ? l.Serveur : l.Client, vers = versClient ? l.Client : l.Serveur;
            byte[] t = new byte[64 * 1024];
            try
            {
                while (!arrete)
                {
                    int n = de.Receive(t);
                    if (n <= 0) break;
                    if (versClient)
                    {
                        long a = AbimerA;
                        if (a >= 0 && !Abime && l.VersClient <= a && a < l.VersClient + n)
                        {
                            lock (verrou) { if (!Abime) { t[a - l.VersClient] ^= 0x55; Abime = true; } }
                        }
                        l.VersClient += n;
                        long total = Interlocked.Add(ref VersClient, n);
                        long coupe = CouperApres;
                        if (coupe >= 0 && total >= coupe) { CouperTout(); return; }
                        Freiner(l, n);
                    }
                    else { Interlocked.Add(ref VersServeur, n); Lire(l, t, n); }
                    int envoye = 0;
                    while (envoye < n) envoye += vers.Send(t, envoye, n - envoye, SocketFlags.None);
                }
                try { vers.Shutdown(SocketShutdown.Send); } catch { }
            }
            catch (Exception e) when (e is SocketException || e is ObjectDisposedException)
            {
                try { vers.Shutdown(SocketShutdown.Both); } catch { }
            }
        }

        // Le frein : chaque paquet attend son tour, par connexion et au total (une file à débit fixe).
        void Freiner(Liaison l, int n)
        {
            double attendre = 0, maintenant = horloge.Elapsed.TotalSeconds;
            if (LimiteParConnexion > 0)
            {
                l.Prochain = Math.Max(l.Prochain, maintenant) + n / (double)LimiteParConnexion;
                attendre = Math.Max(attendre, l.Prochain - maintenant);
            }
            if (LimiteTotale > 0)
            {
                lock (verrou)
                {
                    prochainTotal = Math.Max(prochainTotal, maintenant) + n / (double)LimiteTotale;
                    attendre = Math.Max(attendre, prochainTotal - maintenant);
                }
            }
            if (attendre > 0.001) Thread.Sleep((int)(attendre * 1000));
        }

        public void CouperTout()
        {
            List<Liaison> l;
            lock (verrou)
            {
                if (CouperApres < 0) return;
                CouperApres = -1;
                refusJusqua = DateTime.UtcNow.AddMilliseconds(RefusMs);
                Coupures++;
                l = liaisons.ToList();
            }
            foreach (Liaison x in l) { Brutal(x.Client); Brutal(x.Serveur); }
        }

        public void Dispose()
        {
            arrete = true;
            try { ecoute.Stop(); } catch { }
            List<Liaison> l;
            lock (verrou) l = liaisons.ToList();
            foreach (Liaison x in l) { Brutal(x.Client); Brutal(x.Serveur); }
        }
    }

#if HNH_AVEC_PARTAGE
    // (Décision I, 13 déc. vers 02h55 : ce PC ne donne plus rien à un autre PC. Ces essais ne se compilent que si
    // l'arbre essayé a encore le partage, src\Partage.cs avec ServeurPartage : ce que regarde essais.ps1.)
    // ---------------------------------------------------------------------------------------------------------------
    static class EssaisCopie
    {
        static CompteRendu cr;
        const long Mo = 1024 * 1024, Go = 1024 * Mo;

        static bool Verif(string nom, bool bon, string detail = "") { return cr.Verif(nom, bon, detail); }
        static void Titre(string t) { cr.Titre(t); }
        static void Note(string t) { cr.Note(t); }

        // ---------- Le jeu d'essai : des données au hasard, reproductibles, fabriquées une fois sur D: ----------

        sealed class JeuEssai
        {
            public string Racine = "";      // contient jeu\ (c'est ce que le partage sert)
            public readonly List<KeyValuePair<string, long>> Fichiers = new List<KeyValuePair<string, long>>();
            public readonly Dictionary<string, string> Sha = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public long Taille { get { return Fichiers.Sum(f => f.Value); } }
            public string Plus(string rel) { return Path.Combine(Racine, rel.Replace('/', '\\')); }
        }

        static string Config()
        {
            return "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<Game configVersion=\"1\">\r\n  <Identity Name=\"Essai.HNH\" Publisher=\"CN=Essai\" Version=\"1.0.2.1\" />\r\n"
                + "  <ExecutableList>\r\n    <Executable Name=\"jeu-essai.bin\" Id=\"Game\" />\r\n  </ExecutableList>\r\n</Game>\r\n";
        }

        static List<KeyValuePair<string, long>> Plan(string genre)
        {
            var l = new List<KeyValuePair<string, long>>();
            Action<string, long> f = (rel, taille) => l.Add(new KeyValuePair<string, long>(rel, taille));
            f("jeu/jeu-essai.bin", Mo + 7);
            if (genre == "complet")
            {
                f("jeu/data/gros-6g.bin", 6 * Go + 7);              // (plus de 8 fois 256 Mio : la fenêtre glissante se voit)
                f("jeu/data/moyen-1g-a.bin", Go + 3);
                f("jeu/data/moyen-1g-b.bin", Go - 5);
                long[] petits = { 0, 1, 1000, 4096, 65537, Mo - 1, 3 * Mo, 7 * Mo + 1, 16 * Mo, 33 * Mo + 3, 64 * Mo, 64 * Mo + 1, 100 * Mo + 9, 200 * Mo - 7 };
                for (int i = 0; i < petits.Length; i++) f("jeu/petits/p-" + i.ToString("00", CultureInfo.InvariantCulture) + ".bin", petits[i]);
                f("jeu/sous/dossier/données é.bin", 100 * 1024 + 5);
            }
            else
            {
                f("jeu/data/moyen-1g.bin", Go + 3);
                long[] petits = { 0, 1, 65537, 3 * Mo, 16 * Mo, 64 * Mo + 1 };
                for (int i = 0; i < petits.Length; i++) f("jeu/petits/p-" + i.ToString("00", CultureInfo.InvariantCulture) + ".bin", petits[i]);
            }
            return l;
        }

        // Fabrique (ou relit) le jeu d'essai : la liste « liste-essai.txt » (chemin|taille|sha256) est à côté de jeu\.
        static JeuEssai Preparer(string racine, string genre)
        {
            var j = new JeuEssai { Racine = racine };
            string liste = Path.Combine(racine, "liste-essai.txt");
            string config = j.Plus("jeu/" + InstallJeu.NomConfig);
            List<KeyValuePair<string, long>> plan = Plan(genre);
            plan.Insert(0, new KeyValuePair<string, long>("jeu/" + InstallJeu.NomConfig, Encoding.UTF8.GetByteCount(Config())));
            bool bon = File.Exists(liste);
            if (bon)
            {
                foreach (string ligne in File.ReadAllLines(liste, Encoding.UTF8))
                {
                    string[] p = ligne.Split('|');
                    if (p.Length == 3) j.Sha[p[0]] = p[2];
                }
                foreach (KeyValuePair<string, long> f in plan)
                    if (!j.Sha.ContainsKey(f.Key) || !File.Exists(j.Plus(f.Key)) || new FileInfo(j.Plus(f.Key)).Length != f.Value) { bon = false; break; }
            }
            if (!bon)
            {
                var sw = Stopwatch.StartNew();
                if (Directory.Exists(Path.Combine(racine, "jeu"))) Directory.Delete(Path.Combine(racine, "jeu"), true);
                j.Sha.Clear();
                Directory.CreateDirectory(Path.GetDirectoryName(config));
                File.WriteAllText(config, Config(), new UTF8Encoding(false));
                j.Sha["jeu/" + InstallJeu.NomConfig] = Hachage.Fichier(config, null, CancellationToken.None);
                int graine = 1;
                foreach (KeyValuePair<string, long> f in plan.Skip(1)) j.Sha[f.Key] = Remplir(j.Plus(f.Key), f.Value, (ulong)(graine++) + (genre == "complet" ? 1000UL : 2000UL));
                File.WriteAllLines(liste, plan.Select(f => f.Key + "|" + f.Value + "|" + j.Sha[f.Key]), new UTF8Encoding(false));
                Note("jeu d'essai « " + genre + " » fabriqué : " + Texte.Taille(plan.Sum(f => f.Value)) + " en " + sw.Elapsed.TotalSeconds.ToString("0.0", Texte.Inv) + " s, dans " + racine);
            }
            else Note("jeu d'essai « " + genre + " » déjà là : " + Texte.Taille(plan.Sum(f => f.Value)) + " (" + plan.Count + " fichiers), dans " + racine);
            j.Fichiers.AddRange(plan);
            return j;
        }

        // Des octets au hasard (xorshift64*, une graine par fichier), écrits en 4 Mio, avec leur SHA-256 au passage.
        static string Remplir(string fichier, long taille, ulong graine)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            byte[] b = new byte[4 << 20];
            ulong[] u = new ulong[b.Length / 8];
            ulong x = graine * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL;
            using (var sha = new SHA256Cng())
            using (var s = new FileStream(fichier, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, FileOptions.SequentialScan))
            {
                long reste = taille;
                while (reste > 0)
                {
                    for (int i = 0; i < u.Length; i++) { x ^= x >> 12; x ^= x << 25; x ^= x >> 27; u[i] = x * 0x2545F4914F6CDD1DUL; }
                    Buffer.BlockCopy(u, 0, b, 0, b.Length);
                    int n = (int)Math.Min(b.Length, reste);
                    s.Write(b, 0, n);
                    sha.TransformBlock(b, 0, n, null, 0);
                    reste -= n;
                }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                return Texte.Hex(sha.Hash).ToLowerInvariant();
            }
        }

        // Ce qui est arrivé dans <dest>\jeu, comparé au jeu d'essai (tailles et SHA-256, relus sur le disque).
        static string Ecarts(string dest, JeuEssai j)
        {
            var l = new List<string>();
            string jeu = Path.Combine(dest, InstallJeu.DossierJeu);
            foreach (KeyValuePair<string, long> f in j.Fichiers)
            {
                string loc = Path.Combine(jeu, f.Key.Substring("jeu/".Length).Replace('/', '\\'));
                if (!File.Exists(loc)) { l.Add("absent : " + f.Key); continue; }
                if (new FileInfo(loc).Length != f.Value) { l.Add("taille : " + f.Key); continue; }
                if (Hachage.Fichier(loc, null, CancellationToken.None) != j.Sha[f.Key]) l.Add("empreinte : " + f.Key);
            }
            int enTrop = Directory.Exists(jeu) ? Directory.GetFiles(jeu, "*", SearchOption.AllDirectories).Count(x => !x.EndsWith(Copie.Suffixe, StringComparison.OrdinalIgnoreCase)) - j.Fichiers.Count : 0;
            if (enTrop > 0) l.Add(enTrop + " fichier(s) en trop");
            return l.Count == 0 ? "conforme (" + j.Fichiers.Count + " fichiers, tailles et SHA-256)" : string.Join(" ; ", l.Take(5));
        }

        static void Effacer(string dossier)
        {
            for (int i = 0; i < 5 && Directory.Exists(dossier); i++)
            {
                try { Directory.Delete(dossier, true); }
                catch (IOException) { Thread.Sleep(500); }
                catch (UnauthorizedAccessException) { Thread.Sleep(500); }
            }
        }

        // ---------- Une copie, comme l'étape 3 de l'installation en un clic ----------

        sealed class Mesure
        {
            public bool Reussi, Annule;
            public string Message = "";
            public double Secondes;
            public long Ecrits, Repris, DejaLa;
            public int Attentes;
            public double MoParS { get { return Secondes > 0 ? Ecrits / Secondes / Mo : 0; } }
            public override string ToString()
            {
                return (Reussi ? "fini" : Annule ? "arrêté" : "échec") + " en " + Secondes.ToString("0.0", Texte.Inv) + " s ; " + Texte.Taille(Ecrits) + " écrits (" + MoParS.ToString("0.0", Texte.Inv) + " Mo/s)"
                    + (Repris > 0 ? ", " + Texte.Taille(Repris) + " repris" : "") + (DejaLa > 0 ? ", " + DejaLa + " déjà là" : "") + (Attentes > 0 ? ", " + Attentes + " attente(s)" : "") + (Message.Length > 0 ? " ; " + Message : "");
            }
        }

        static Mesure Copier(string adresse, string code, string dest, CancellationToken arret)
        {
            var m = new Mesure();
            int attentesAvant = InstallJeu.Attentes;
            var sw = Stopwatch.StartNew();
            try
            {
                SourceJeu s = InstallJeu.Examiner(adresse, code, null, new Suivi(), arret);
                Directory.CreateDirectory(dest);
                JournalInstallation j = JournalInstallation.Lire(dest) ?? new JournalInstallation { Destination = dest, Debut = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) };
                j.Source = s.Choisi;
                j.Genre = s.GenreTexte;
                j.Identite = s.Identite;
                j.Version = s.Version;
                j.Prefixe = s.Prefixe;
                j.CodeProtege = CodePartage.Proteger(CodePartage.Normaliser(code));
                InstallJeu.Bilan b = InstallJeu.CopierReseau(s, j, () => j.Enregistrer(false), new Suivi(), arret);
                j.Enregistrer(true);
                m.Ecrits = b.OctetsEcrits;
                m.Repris = b.OctetsRepris;
                m.DejaLa = b.DejaLa;
                m.Annule = b.Annule;
                m.Reussi = !b.Annule;
                m.Message = b.Message;
            }
            catch (OperationCanceledException) { m.Annule = true; m.Message = "arrêtée"; }
            catch (InstallRefusee e) { m.Message = e.Message + " | " + e.Conseil; }
            catch (Exception e) when (e is IOException || e is InvalidOperationException || e is SocketException || e is UnauthorizedAccessException) { m.Message = e.GetType().Name + " : " + e.Message; }
            m.Secondes = sw.Elapsed.TotalSeconds;
            m.Attentes = InstallJeu.Attentes - attentesAvant;
            return m;
        }

        static ServeurPartage Partager(JeuEssai j, string code)
        {
            var sp = new ServeurPartage(j.Racine, code, Protocole.Octets(16), IPAddress.Loopback, 0);
            var sw = Stopwatch.StartNew();
            sp.Construire(new Suivi(), CancellationToken.None);
            sp.Demarrer();
            Note("partage en marche sur 127.0.0.1:" + sp.Port + " (" + j.Fichiers.Count + " fichiers, liste et empreintes en " + sw.Elapsed.TotalSeconds.ToString("0.0", Texte.Inv) + " s)");
            return sp;
        }

        static string Adresse(int port) { return AdresseReseau.Ecrire("127.0.0.1", port); }

        // ---------- L'essai ----------

        public static int Lancer(string d, Arguments a)
        {
            cr = new CompteRendu(Path.Combine(d, "essai-copie-resultat.txt"), "ESSAI-COPIE");
            var chrono = Stopwatch.StartNew();
            bool rapide = a.A("rapide");
            string donnees = a.Valeur("donnees-copie", @"D:\HNH-essais-copie");
            string pair = a.Valeur("pair-152");
            cr.Ecrire("Essais de la copie du jeu par le réseau (boucle locale, relais), " + Appli.Nom + " " + Appli.VersionTexte + ", dans " + d + (rapide ? " (rapide : petit jeu d'essai seulement)" : ""));
#if HNH_AVEC_MORCEAU
            cr.Ecrire("Protocole de T2 (MORCEAU) présent dans cette compilation.");
#else
            cr.Ecrire("Protocole de T2 (MORCEAU) absent de cette compilation : c'est la copie de la 1.5.x qui est mesurée.");
#endif
            // Les gros fichiers vont sur D:, jamais sur C: (règle 29).
            string volume = Path.GetPathRoot(Chemins.Propre(donnees)) ?? "";
            if (!volume.StartsWith("D:", StringComparison.OrdinalIgnoreCase) || !Directory.Exists(@"D:\"))
            {
                Verif("le jeu d'essai est sur D: (règle 29)", false, donnees);
                return Fin(chrono);
            }
            string dests = Path.Combine(donnees, Essais160.Marque + "-t6-" + Process.GetCurrentProcess().Id);   // (à côté de ceux de T2, jamais les siens)
            InstallJeu.AttenteSecondes = 1;
            try
            {
                Titre("Le jeu d'essai (données au hasard, jamais un fichier du jeu), sur D:");
                JeuEssai petit = Preparer(Path.Combine(donnees, "t6-donnees-v1", "petit"), "petit");
                JeuEssai grand = rapide ? petit : Preparer(Path.Combine(donnees, "t6-donnees-v1", "complet"), "complet");
                Verif("jeux d'essai prêts", petit.Fichiers.Count > 0 && grand.Fichiers.Count > 0, Texte.Taille(petit.Taille) + " et " + Texte.Taille(grand.Taille));
                string code = CodePartage.Nouveau();

                using (ServeurPartage sp = Partager(grand, code))
                using (var relais = new Relais(sp.Port))
                {
                    // C1. Copie de référence, sans frein.
                    Titre("C1. Copie de référence, sans frein (« " + (rapide ? "petit" : "complet") + " », " + Texte.Taille(grand.Taille) + ")");
                    string dA = Path.Combine(dests, "A");
                    relais.Remettre();
                    Mesure mA = Copier(Adresse(relais.Port), code, dA, CancellationToken.None);
                    Note(mA.ToString());
                    Verif("la copie finit, conforme", mA.Reussi && Ecarts(dA, grand).StartsWith("conforme", StringComparison.Ordinal), Ecarts(dA, grand));
                    Verif("mesuré : connexions à la fois, débit", true, relais.ActivesMax + " connexion(s) à la fois au plus, " + relais.Connexions + " en tout ; " + mA.MoParS.ToString("0.0", Texte.Inv) + " Mo/s de bout en bout (D: vers D:, relecture comprise)");
                    Effacer(dA);

                    // C2. Arrêt au milieu du plus gros fichier, puis reprise.
                    string gros = grand.Fichiers.OrderByDescending(f => f.Value).First().Key;
                    long tGros = grand.Fichiers.First(f => f.Key == gros).Value;
                    Titre("C2. Arrêt à 30 % de « " + gros + " » (" + Texte.Taille(tGros) + "), puis reprise");
                    string dB = Path.Combine(dests, "B");
                    var cts = new CancellationTokenSource();
                    long vu = 0;
                    Copie.PointDeControle = (f, pos) => { if (vu == 0 && f.Replace('\\', '/').EndsWith(gros.Substring("jeu/".Length), StringComparison.OrdinalIgnoreCase) && pos >= tGros * 3 / 10) { vu = pos; cts.Cancel(); } };
                    Mesure mB1 = Copier(Adresse(relais.Port), code, dB, cts.Token);
                    Copie.PointDeControle = null;
                    Mesure mB2 = Copier(Adresse(relais.Port), code, dB, CancellationToken.None);
                    Note("arrêt à " + Texte.Nombre(vu) + " octets ; " + mB1 + " | reprise : " + mB2);
                    long perte = vu - mB2.Repris;
                    Verif("arrêtée, puis reprise : conforme", mB1.Annule && mB2.Reussi && Ecarts(dB, grand).StartsWith("conforme", StringComparison.Ordinal), Ecarts(dB, grand));
#if HNH_AVEC_MORCEAU
                    Verif("B.4 : la reprise perd au plus k fois 16 Mio (k = 8 : 128 Mio)", vu > 0 && perte >= 0 && perte <= 128 * Mo, Texte.Taille(perte) + " refaits");
#else
                    Verif("1.5.x : la reprise perd au plus 64 Mio (début arrondi au multiple de 64 Mio)", vu > 0 && perte >= 0 && perte <= 64 * Mo, Texte.Taille(perte) + " refaits (" + Texte.Taille(mB2.Repris) + " repris)");
#endif
                    Effacer(dB);

                    // C3. Coupure du réseau au milieu : la copie attend, puis reprend seule.
                    Titre("C3. Coupure du réseau à 40 % (toutes les connexions coupées, refus pendant 3 s) : la copie reprend seule");
                    string dC = Path.Combine(dests, "C");
                    relais.Remettre();
                    relais.CouperApres = grand.Taille * 4 / 10;
                    relais.RefusMs = 3000;
                    Mesure mC = Copier(Adresse(relais.Port), code, dC, CancellationToken.None);
                    Note(mC.ToString() + " ; relais : " + relais.Coupures + " coupure(s), " + relais.Refusees + " connexion(s) refusée(s), " + Texte.Taille(relais.VersClient) + " envoyés");
                    Verif("coupure : la copie attend, reprend dans le même appel, et finit conforme", mC.Reussi && relais.Coupures == 1 && mC.Attentes >= 1 && Ecarts(dC, grand).StartsWith("conforme", StringComparison.Ordinal), Ecarts(dC, grand));
                    Verif("mesuré : ce que la coupure a coûté", true, Texte.Taille(Math.Max(0, relais.VersClient - grand.Taille)) + " envoyés en plus du jeu (chiffrement et protocole compris)");
                    Effacer(dC);

                    // C4. Un octet abîmé en route.
                    Titre("C4. Un octet changé en route (à 300 Mio dans une connexion) : détecté, recopié, conforme");
                    string dD = Path.Combine(dests, "D");
                    relais.Remettre();
                    relais.AbimerA = 300 * Mo;
                    Mesure mD = Copier(Adresse(relais.Port), code, dD, CancellationToken.None);
                    long enPlus = relais.VersClient - grand.Taille;
                    Note(mD.ToString() + " ; octet changé : " + (relais.Abime ? "oui" : "non"));
                    Verif("l'octet changé est détecté, la copie finit conforme", relais.Abime && mD.Reussi && Ecarts(dD, grand).StartsWith("conforme", StringComparison.Ordinal), Ecarts(dD, grand));
#if HNH_AVEC_MORCEAU
                    Verif("B.4 : seul le morceau abîmé est recopié (au plus 256 Mio de plus)", enPlus <= 256 * Mo + 16 * Mo, Texte.Taille(enPlus) + " envoyés en plus");
#else
                    Verif("1.5.x : mesuré, ce qu'un octet abîmé fait recopier", true, Texte.Taille(enPlus) + " envoyés en plus (le fichier entier est recopié)");
#endif
                    Effacer(dD);
                }

                // C5 et C6. Le frein par connexion (H1) et le frein total (H2/H3), sur le petit jeu.
                using (ServeurPartage sp = Partager(petit, code))
                using (var relais = new Relais(sp.Port))
                {
                    const long frein = 40 * Mo;
                    Titre("C5. Frein par connexion à 40 Mo/s (hypothèse H1 : la limite est propre à chaque connexion), « petit » (" + Texte.Taille(petit.Taille) + ")");
                    string dE = Path.Combine(dests, "E");
                    relais.Remettre();
                    relais.LimiteParConnexion = frein;
                    Mesure mE = Copier(Adresse(relais.Port), code, dE, CancellationToken.None);
                    double debitE = relais.VersClient / mE.Secondes / Mo;
                    Note(mE.ToString() + " ; " + relais.ActivesMax + " connexion(s) à la fois au plus ; " + debitE.ToString("0.0", Texte.Inv) + " Mo/s au relais");
                    Verif("freinée par connexion : finit conforme", mE.Reussi && Ecarts(dE, petit).StartsWith("conforme", StringComparison.Ordinal), Ecarts(dE, petit));
#if HNH_AVEC_MORCEAU
                    Verif("C1 du plan (B.6), en boucle locale : avec plusieurs connexions, au moins 1,5 fois le débit d'une seule (60 Mo/s)", debitE >= 1.5 * frein / Mo, debitE.ToString("0.0", Texte.Inv) + " Mo/s ; " + relais.ActivesMax + " connexions à la fois");
#else
                    Verif("1.5.x : une seule connexion à la fois, donc le débit d'une connexion (40 Mo/s au plus)", relais.ActivesMax <= 2 && debitE <= frein / Mo * 1.1, debitE.ToString("0.0", Texte.Inv) + " Mo/s");
#endif
                    Effacer(dE);

                    Titre("C6. Frein total à 40 Mo/s (H2 ou H3 : le chemin plafonne), « petit »");
                    string dF = Path.Combine(dests, "F");
                    relais.Remettre();
                    relais.LimiteTotale = frein;
                    Mesure mF = Copier(Adresse(relais.Port), code, dF, CancellationToken.None);
                    double debitF = relais.VersClient / mF.Secondes / Mo;
                    Note(mF.ToString() + " ; " + relais.ActivesMax + " connexion(s) à la fois au plus ; " + debitF.ToString("0.0", Texte.Inv) + " Mo/s au relais");
                    Verif("freinée en tout : finit conforme, sans dépasser le frein", mF.Reussi && Ecarts(dF, petit).StartsWith("conforme", StringComparison.Ordinal) && debitF <= frein / Mo * 1.1, debitF.ToString("0.0", Texte.Inv) + " Mo/s ; " + Ecarts(dF, petit));
                    Effacer(dF);
                }

                // C7. Le pair 1.5.2, dans les deux sens.
                Titre("C7. Un vrai pair 1.5.2 (programme d'essai compilé depuis 0a2684d), dans les deux sens, « petit »");
                if (pair.Length == 0 || !File.Exists(pair)) Note("pas de programme 1.5.2 (--pair-152) : essai non fait");
                else Pair152(d, pair, petit, dests);

#if HNH_AVEC_MORCEAU
                Titre("C8. Le protocole de T2 (MORCEAU, MESURE, RAPPORT ; k = 1, 4, 8) : à écrire sur son interface, dès son commit");
                Note("src\\Partage.cs connaît MORCEAU : les essais propres à T2 se branchent ici.");
#endif
            }
            finally
            {
                Copie.PointDeControle = null;
                Effacer(dests);
            }
            return Fin(chrono);
        }

        static int Fin(Stopwatch chrono)
        {
            cr.Ecrire("");
            cr.Ecrire("BILAN COPIE : " + cr.Reussis + " bon(s), " + cr.Echecs + " en échec, en " + chrono.Elapsed.TotalSeconds.ToString("0.0", Texte.Inv) + " s.");
            return cr.Echecs;
        }

        // ---------- Le pair 1.5.2 : un autre processus (le même programme d'essai, compilé depuis la 1.5.2) ----------

        internal static Process Lancer152(string exe, string arguments)
        {
            var psi = new ProcessStartInfo(exe, arguments) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe) };
            return Process.Start(psi);
        }

        static void Pair152(string d, string exe, JeuEssai petit, string dests)
        {
            int moi = Process.GetCurrentProcess().Id;
            // a) Le partage en 1.5.2 ; le client, celui de cette compilation.
            string dosS = Path.Combine(dests, Essais160.Marque + "-pair-serveur");
            string fichierPort = Path.Combine(dests, "port-pair.txt");
            string code = CodePartage.Nouveau();
            Process ps = Lancer152(exe, "--serveur-partage-essai --dossier \"" + dosS + "\" --racine \"" + petit.Racine + "\" --code " + code + " --port-fichier \"" + fichierPort + "\" --parent " + moi);
            try
            {
                int port = 0;
                var sw = Stopwatch.StartNew();
                while (sw.Elapsed.TotalSeconds < 120 && !ps.HasExited)
                {
                    if (File.Exists(fichierPort) && int.TryParse(File.ReadAllText(fichierPort).Trim(), out port) && port > 0) break;
                    Thread.Sleep(200);
                }
                if (port <= 0) { Verif("a) le partage 1.5.2 démarre", false, ps.HasExited ? "arrêté, code " + ps.ExitCode : "pas de port en 120 s"); }
                else
                {
                    string dG = Path.Combine(dests, "G");
                    Mesure mG = Copier(Adresse(port), code, dG, CancellationToken.None);
                    Note("partage 1.5.2 -> client " + Appli.VersionTexte + " : " + mG);
                    Verif("a) partage 1.5.2, client de cette version : la copie finit conforme", mG.Reussi && Ecarts(dG, petit).StartsWith("conforme", StringComparison.Ordinal), Ecarts(dG, petit));
                    Effacer(dG);
                }
            }
            finally
            {
                try { File.WriteAllText(fichierPort + ".stop", "fin"); } catch { }
                if (!ps.WaitForExit(10000)) { try { ps.Kill(); } catch { } }
                ps.Dispose();
            }

            // b) Le partage de cette compilation ; le client en 1.5.2.
            string code2 = CodePartage.Nouveau();
            using (ServeurPartage sp = Partager(petit, code2))
            {
                string dosC = Path.Combine(dests, Essais160.Marque + "-pair-client");
                string dH = Path.Combine(dests, "H");
                string resultat = Path.Combine(dests, "resultat-pair-client.txt");
                Process pc = Lancer152(exe, "--client-partage-essai --dossier \"" + dosC + "\" --adresse " + Adresse(sp.Port) + " --code " + code2 + " --destination \"" + dH + "\" --resultat \"" + resultat + "\"");
                bool fini = pc.WaitForExit(900000);
                if (!fini) { try { pc.Kill(); } catch { } }
                string r = File.Exists(resultat) ? File.ReadAllText(resultat, Encoding.UTF8).Trim() : "(pas de résultat)";
                Note("partage " + Appli.VersionTexte + " -> client 1.5.2 : " + r);
                Verif("b) partage de cette version, client 1.5.2 : la copie finit conforme", fini && pc.ExitCode == 0 && r.StartsWith("REUSSI", StringComparison.Ordinal) && Ecarts(dH, petit).StartsWith("conforme", StringComparison.Ordinal), Ecarts(dH, petit));
                pc.Dispose();
                Effacer(dH);
            }
        }

        // Le partage seul (pair 1.5.x) : écrit son port, sert jusqu'au fichier « .stop », ou la fin du processus parent.
        public static int Serveur(string d, Arguments a)
        {
            string racine = a.Valeur("racine"), code = a.Valeur("code"), fichierPort = a.Valeur("port-fichier");
            int parent;
            int.TryParse(a.Valeur("parent"), out parent);
            using (var sp = new ServeurPartage(racine, code, Protocole.Octets(16), IPAddress.Loopback, 0))
            {
                sp.Construire(new Suivi(), CancellationToken.None);
                sp.Demarrer();
                File.WriteAllText(fichierPort + ".tmp", sp.Port.ToString(CultureInfo.InvariantCulture));
                File.Move(fichierPort + ".tmp", fichierPort);
                Journal.Info("Partage d'essai (pair " + Appli.VersionTexte + ") sur 127.0.0.1:" + sp.Port);
                var sw = Stopwatch.StartNew();
                while (sw.Elapsed.TotalMinutes < 30 && !File.Exists(fichierPort + ".stop"))
                {
                    if (parent > 0) { try { using (Process p = Process.GetProcessById(parent)) { if (p.HasExited) break; } } catch (ArgumentException) { break; } }
                    Thread.Sleep(250);
                }
            }
            return 0;
        }

        // Le client d'une mise à jour du build (pair 1.5.x) : depuis un dossier de publications (--depot-dossier), ou depuis
        // le PC qui partage (PUBLICATION, CONTENU : --hote, --port, --code). La clé de publication d'essai (publique) est
        // donnée par --cle-essai. Écrit son résultat (« REUSSI » ou « ECHEC », l'état, la version en place, le launcher).
        public static int ClientMaj(string d, Arguments a)
        {
            // (Sans --cle-essai : les clés de confiance compilées, celles des vraies publications.)
            if (a.Valeur("cle-essai").Length > 0) Signatures.ClesEssai = Signatures.LireCles(a.Valeur("cle-essai") + "\r\n");
            string racine = a.Valeur("racine");
            ISourceDepot source;
            if (a.Valeur("depot-dossier").Length > 0) source = new DepotDossier(a.Valeur("depot-dossier"));
            else source = new DepotPartage(new SourceReseau(a.Valeur("hote"), int.Parse(a.Valeur("port"), CultureInfo.InvariantCulture), a.Valeur("code")));
            ResultatMaj r = MajDepot.MettreAJour(racine, source, false, new Suivi(), CancellationToken.None);
            for (int i = 0; i < 10 && r.Message != null && r.Message.Contains(VerrouMaj.Occupe); i++)
            {
                Thread.Sleep(2000);   // (le verrou des mises à jour est commun à la session : un autre essai le tient)
                r = MajDepot.MettreAJour(racine, source, false, new Suivi(), CancellationToken.None);
            }
            PublicationLocale p = MajDepot.Installee(racine);
            string tel = MajDepot.DossierTelechargement(racine), lanceur = Path.Combine(racine, Appli.NomExe);
            bool bon = r.Etat == EtatMaj.Installee || r.Etat == EtatMaj.AJour;
            string texte = (bon ? "REUSSI" : "ECHEC") + " | " + r.Etat + " | " + r.Message + " | en place : " + (p != null ? p.M.Version : "rien")
                + " | launcher de l'installation : " + (File.Exists(lanceur) ? Hachage.Fichier(lanceur, null, CancellationToken.None) : "absent")
                + " | contenus gardés : " + (Directory.Exists(tel) ? string.Join(",", Directory.GetFiles(tel).Select(Path.GetFileName)) : "");
            File.WriteAllText(a.Valeur("resultat"), texte, new UTF8Encoding(true));
            return bon ? 0 : 1;
        }

        // Le client seul (pair 1.5.x) : copie, puis écrit son résultat.
        public static int Client(string d, Arguments a)
        {
            InstallJeu.AttenteSecondes = 1;
            Mesure m = Copier(a.Valeur("adresse"), a.Valeur("code"), a.Valeur("destination"), CancellationToken.None);
            File.WriteAllText(a.Valeur("resultat"), (m.Reussi ? "REUSSI" : "ECHEC") + " ; " + m, new UTF8Encoding(true));
            return m.Reussi ? 0 : 1;
        }
    }
#endif
}
#endif
