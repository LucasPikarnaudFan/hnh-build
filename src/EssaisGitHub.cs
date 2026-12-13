// HNH Launcher 1.6.0 : les essais du build depuis GitHub (exigence 6.8 ; plan 1.6.0, C.5 ; tâche 107, T6), sans
// Internet ni fenêtre. Un faux GitHub écoute sur 127.0.0.1 seulement, sur trois ports (le site, l'API et le stockage
// des fichiers des releases), avec les mêmes formes d'adresses que le vrai ; aucune règle de pare-feu, aucun réglage
// de Windows. Il sait faire les redirections 302, Range (206, 416), les réponses 404, 401, 403 et 429, une panne 503,
// un serveur muet, une coupure au milieu d'un fichier, un fichier abîmé une fois, une adresse signée qui expire, une
// redirection vers un hôte étranger, la connexion par code. Il note chaque demande (port, chemin, Range, en-tête
// Authorization présent ou non) : les essais comptent ce qui est demandé, et à qui.
//
// Ce fichier n'entre que dans le programme d'essai (essai-160.exe), compilé à part par essais.ps1 avec HNH_ESSAIS_160
// (étapes github et copie) : le launcher publié n'en contient rien. Les parties qui essaient le moteur de T1 ne se
// compilent que si son code est là : HNH_AVEC_DEPOT_GITHUB (src\DepotGitHub.cs) et HNH_AVEC_TELECHARGEMENT_BUILD
// (src\TelechargementBuild.cs), ce que regarde essais.ps1 avant de compiler.
//
//   essai-160.exe --essai-github <dossier contenant « hnh-launcher-essai »> [--exe-launcher <HNH Launcher.exe compilé>]
// Résultat : <dossier>\essai-github-resultat.txt ; code de sortie : le nombre de contrôles en échec.
#if HNH_ESSAIS_160
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Hnh
{
    // ---------------------------------------------------------------------------------------------------------------
    // Le programme d'essai : son point d'entrée (compilé avec /main:Hnh.Essais160). Tout ce qu'il écrit reste dans le
    // dossier d'essai (LOCALAPPDATA, TEMP et les données du launcher y sont redirigés, comme pour les autres essais).
    static class Essais160
    {
        public const string Marque = "hnh-launcher-essai";

        [STAThread]
        static int Main(string[] args)
        {
            var a = new Arguments(args);
            string[] modes = { "essai-github", "essai-copie-reseau", "serveur-partage-essai", "client-partage-essai", "client-maj-essai", "essai-github-reel" };
            string mode = modes.FirstOrDefault(m => a.A(m));
            if (mode == null) return 2;
            string d = Chemins.Propre(mode == "essai-github" || mode == "essai-copie-reseau" ? a.Valeur(mode) : a.Valeur("dossier"));
            if (d.IndexOf(Marque, StringComparison.OrdinalIgnoreCase) < 0) return 90;   // jamais ailleurs que dans un dossier d'essai
            Natif.SansBoitesDErreur();
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                try { Journal.Erreur("Erreur non traitée (programme d'essai 1.6.0)", e.ExceptionObject as Exception); } catch { }
                Natif.Arreter(98);
            };
            Directory.CreateDirectory(d);
            foreach (string sous in new[] { "localappdata", "temp", "donnees" }) Directory.CreateDirectory(Path.Combine(d, sous));
            Environment.SetEnvironmentVariable("LOCALAPPDATA", Path.Combine(d, "localappdata"));
            Environment.SetEnvironmentVariable("TEMP", Path.Combine(d, "temp"));
            Environment.SetEnvironmentVariable("TMP", Path.Combine(d, "temp"));
            Environment.SetEnvironmentVariable("HNH_LAUNCHER_SANS_FENETRE", "1");
            Chemins.DonneesForcees = Path.Combine(d, "donnees");
            Journal.Initialiser(Path.Combine(Chemins.DonneesAppli, "journal"));
            // (Règle 29 : une vraie partie peut tourner pendant les essais ; ils ne la regardent pas, ils la simulent.)
            Programmes.JeuEnCoursEssai = () => false;
            // (Tâche 119 seulement : le vrai GitHub, en lecture, sans garde-fou ; tous les autres modes l'ont.)
            using (var garde = mode == "essai-github-reel" ? null : new GardeReseau())
            {
                // Le garde-fou : toute demande vers un autre hôte que 127.0.0.1 passe par le proxy du système, ici le garde.
                Garde = garde;
                if (garde != null) WebRequest.DefaultWebProxy = new WebProxy(new Uri("http://127.0.0.1:" + garde.Port.ToString(CultureInfo.InvariantCulture) + "/"), false);
                try
                {
                    switch (mode)
                    {
                        case "essai-github": return EssaisGitHub.Lancer(d, a);
#if HNH_AVEC_DEPOT_GITHUB && HNH_AVEC_TELECHARGEMENT_BUILD
                        case "essai-github-reel": return EssaisGitHub.LancerReel(d, a);
#endif
#if HNH_AVEC_PARTAGE
                        case "essai-copie-reseau": return EssaisCopie.Lancer(d, a);
                        case "serveur-partage-essai": return EssaisCopie.Serveur(d, a);
                        case "client-maj-essai": return EssaisCopie.ClientMaj(d, a);
                        case "client-partage-essai": return EssaisCopie.Client(d, a);
#endif
                        default: return 3;   // (décision I : plus de partage dans cet arbre, rien à essayer)
                    }
                }
                catch (Exception e)
                {
                    Journal.Erreur("Arrêt inattendu du programme d'essai", e);
                    try { File.AppendAllText(Path.Combine(d, "arret-inattendu.txt"), DateTime.Now.ToString("o", CultureInfo.InvariantCulture) + " " + e + "\r\n", new UTF8Encoding(true)); } catch { }
                    return 99;
                }
            }
        }

        public static GardeReseau Garde;
    }

    // Ce que ce programme ouvre sur le réseau : la table TCP et UDP de Windows (GetExtendedTcpTable et
    // GetExtendedUdpTable, IPv4 et IPv6), relevée toutes les 10 ms pendant un essai, pour ce processus seulement.
    // Sont mis à part : les ports à soi (le faux GitHub, le garde-fou, le faux PC qui partage) et les connexions vers
    // les ports du faux GitHub. Tout le reste est noté : un port en écoute (TCP ou UDP), une connexion vers une autre
    // adresse (réseau de la maison, Radmin 26.x, Internet), même une tentative (SYN envoyé).
    sealed class SondeReseau : IDisposable
    {
        [DllImport("iphlpapi.dll")]
        static extern uint GetExtendedTcpTable(IntPtr table, ref int taille, bool trier, int af, int classe, uint reserve);
        [DllImport("iphlpapi.dll")]
        static extern uint GetExtendedUdpTable(IntPtr table, ref int taille, bool trier, int af, int classe, uint reserve);

        readonly int pid = Process.GetCurrentProcess().Id;
        readonly HashSet<int> aMoi, versGitHub;
        readonly HashSet<string> vus = new HashSet<string>();
        readonly object verrou = new object();
        volatile bool arrete;
        public int Releves;

        public SondeReseau(IEnumerable<int> portsAMoi, IEnumerable<int> portsGitHub)
        {
            aMoi = new HashSet<int>(portsAMoi);
            versGitHub = new HashSet<int>(portsGitHub);
            new Thread(() => { while (!arrete) { Relever(); Interlocked.Increment(ref Releves); Thread.Sleep(10); } }) { IsBackground = true, Name = "sonde-reseau" }.Start();
        }

        public List<string> Vus { get { lock (verrou) return vus.OrderBy(x => x, StringComparer.Ordinal).ToList(); } }
        public void Vider() { lock (verrou) vus.Clear(); }
        public void Dispose() { arrete = true; }

        static int Port(uint brut) { return (int)(((brut & 0xFF) << 8) | ((brut >> 8) & 0xFF)); }

        static byte[] Table(bool tcp, int af)
        {
            int taille = 0;
            uint r = tcp ? GetExtendedTcpTable(IntPtr.Zero, ref taille, false, af, 5, 0) : GetExtendedUdpTable(IntPtr.Zero, ref taille, false, af, 1, 0);
            for (int essai = 0; essai < 4; essai++)
            {
                if (taille <= 0) return new byte[0];
                IntPtr p = Marshal.AllocHGlobal(taille);
                try
                {
                    r = tcp ? GetExtendedTcpTable(p, ref taille, false, af, 5, 0) : GetExtendedUdpTable(p, ref taille, false, af, 1, 0);
                    if (r == 0) { var b = new byte[taille]; Marshal.Copy(p, b, 0, taille); return b; }
                    if (r != 122) return new byte[0];   // (122 : la table a grandi entre-temps)
                }
                finally { Marshal.FreeHGlobal(p); }
            }
            return new byte[0];
        }

        void Relever()
        {
            var notes = new List<string>();
            foreach (int af in new[] { 2, 23 })
            {
                bool v6 = af == 23;
                byte[] t = Table(true, af);
                if (t.Length >= 4)
                {
                    int n = BitConverter.ToInt32(t, 0), taille = v6 ? 56 : 24;
                    for (int i = 0; i < n && 4 + (i + 1) * taille <= t.Length; i++)
                    {
                        int o = 4 + i * taille;
                        uint etat, proprietaire;
                        int portLocal, portDistant;
                        string local, distant;
                        if (v6)
                        {
                            local = new IPAddress(t.Skip(o).Take(16).ToArray()).ToString();
                            portLocal = Port(BitConverter.ToUInt32(t, o + 20));
                            distant = new IPAddress(t.Skip(o + 24).Take(16).ToArray()).ToString();
                            portDistant = Port(BitConverter.ToUInt32(t, o + 44));
                            etat = BitConverter.ToUInt32(t, o + 48);
                            proprietaire = BitConverter.ToUInt32(t, o + 52);
                        }
                        else
                        {
                            etat = BitConverter.ToUInt32(t, o);
                            local = new IPAddress(BitConverter.ToUInt32(t, o + 4)).ToString();
                            portLocal = Port(BitConverter.ToUInt32(t, o + 8));
                            distant = new IPAddress(BitConverter.ToUInt32(t, o + 12)).ToString();
                            portDistant = Port(BitConverter.ToUInt32(t, o + 16));
                            proprietaire = BitConverter.ToUInt32(t, o + 20);
                        }
                        if (proprietaire != pid) continue;
                        if (etat == 2) { if (!aMoi.Contains(portLocal)) notes.Add("écoute TCP " + local + ":" + portLocal); continue; }
                        if (aMoi.Contains(portLocal)) continue;                                   // (une demande reçue par un serveur d'essai)
                        bool boucle = distant == "127.0.0.1" || distant == "::1";
                        if (boucle && versGitHub.Contains(portDistant)) continue;                // (vers le faux GitHub)
                        notes.Add("connexion TCP vers " + distant + ":" + portDistant + (etat == 3 ? " (tentative, SYN envoyé)" : " (état " + etat + ")"));
                    }
                }
                byte[] u = Table(false, af);
                if (u.Length >= 4)
                {
                    int n = BitConverter.ToInt32(u, 0), taille = v6 ? 28 : 12;
                    for (int i = 0; i < n && 4 + (i + 1) * taille <= u.Length; i++)
                    {
                        int o = 4 + i * taille;
                        uint proprietaire = BitConverter.ToUInt32(u, o + (v6 ? 24 : 8));
                        if (proprietaire != pid) continue;
                        string local = v6 ? new IPAddress(u.Skip(o).Take(16).ToArray()).ToString() : new IPAddress(BitConverter.ToUInt32(u, o)).ToString();
                        int portLocal = Port(BitConverter.ToUInt32(u, o + (v6 ? 20 : 4)));
                        notes.Add("port UDP " + local + ":" + portLocal);
                    }
                }
            }
            if (notes.Count > 0) lock (verrou) foreach (string x in notes) vus.Add(x);
        }
    }

    // Le garde-fou réseau des essais (aucune demande vers le vrai GitHub, ni ailleurs hors de 127.0.0.1) : il est le
    // proxy du système pour ce programme ; une demande vers un autre hôte y arrive au lieu d'Internet, est notée et
    // refusée (403). Les essais vérifient à la fin qu'il n'en a vu aucune.
    sealed class GardeReseau : IDisposable
    {
        readonly TcpListener ecoute;
        volatile bool arrete;
        public readonly System.Collections.Concurrent.ConcurrentQueue<string> Tentatives = new System.Collections.Concurrent.ConcurrentQueue<string>();
        public int Port { get; private set; }

        public GardeReseau()
        {
            ecoute = new TcpListener(IPAddress.Loopback, 0);
            ecoute.Start(16);
            Port = ((IPEndPoint)ecoute.LocalEndpoint).Port;
            new Thread(Accueillir) { IsBackground = true, Name = "garde-reseau" }.Start();
        }

        void Accueillir()
        {
            while (!arrete)
            {
                TcpClient c;
                try { c = ecoute.AcceptTcpClient(); }
                catch { if (arrete) return; continue; }
                ThreadPool.QueueUserWorkItem(_ => Refuser(c));
            }
        }

        void Refuser(TcpClient c)
        {
            string premiere = "(rien lu)";
            try
            {
                using (c)
                {
                    c.ReceiveTimeout = 5000;
                    NetworkStream s = c.GetStream();
                    byte[] b = new byte[4096];
                    int n = s.Read(b, 0, b.Length);
                    if (n > 0) premiere = Encoding.ASCII.GetString(b, 0, n).Split('\r', '\n')[0];
                    byte[] r = Encoding.ASCII.GetBytes("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                    s.Write(r, 0, r.Length);
                }
            }
            catch (Exception e) { premiere += " (" + e.GetType().Name + ")"; }
            Tentatives.Enqueue(premiere);
            Journal.Alerte("GARDE-FOU RÉSEAU : une demande a voulu sortir de 127.0.0.1 : " + premiere);
        }

        public void Dispose() { arrete = true; try { ecoute.Stop(); } catch { } }
    }

    // Le compte rendu d'un essai : une ligne par contrôle, réécrit à chaque ligne (un essai arrêté garde ce qu'il a fait).
    sealed class CompteRendu
    {
        readonly StringBuilder sortie = new StringBuilder();
        readonly string fichier, prefixe;
        public int Echecs, Reussis;
        readonly object verrou = new object();

        public CompteRendu(string fichier, string prefixe) { this.fichier = fichier; this.prefixe = prefixe; }

        public void Ecrire(string ligne)
        {
            lock (verrou)
            {
                sortie.AppendLine(ligne);
                try { File.WriteAllText(fichier, sortie.ToString(), new UTF8Encoding(true)); } catch { }
            }
            Journal.Info(prefixe + " " + ligne);
        }

        public void Titre(string t) { Ecrire(""); Ecrire("== " + t + " =="); }

        public bool Verif(string nom, bool bon, string detail = "")
        {
            lock (verrou) { if (bon) Reussis++; else Echecs++; }
            Ecrire((bon ? "OK    " : "ECHEC ") + nom + (string.IsNullOrEmpty(detail) ? "" : " : " + detail));
            return bon;
        }

        public void Note(string texte) { Ecrire("      " + texte); }
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Le faux GitHub. HTTP/1.1 simple, une demande par connexion (Connection: close).
    sealed class GitHubSimule : IDisposable
    {
        public sealed class Demande
        {
            public string Ecoute = "", Methode = "", Chemin = "", Autorisation, Plage, Accept, Agent, VersionApi, Actif;
            public int Statut;
            public long Envoyes;
            public bool Coupee, Abimee;
            public DateTime Quand = DateTime.UtcNow;

            public override string ToString()
            {
                return Ecoute + " " + Methode + " " + Chemin + (Plage != null ? " [Range " + Plage + "]" : "") + (Autorisation != null ? " [Authorization]" : "")
                    + " -> " + Statut + " (" + Envoyes + " o" + (Coupee ? ", coupée" : "") + (Abimee ? ", abîmée" : "") + ")";
            }
        }

        public sealed class Actif
        {
            public long Id;
            public string Nom = "";
            public string Fichier = "";
            public long Taille;
        }

        public sealed class Release
        {
            public long Id;
            public string Etiquette = "";
            public readonly List<Actif> Actifs = new List<Actif>();
            public Actif Chercher(string nom) { return Actifs.FirstOrDefault(x => x.Nom == nom); }
        }

        public const string Proprietaire = "proprietaire-essai", NomDepot = "hnh-build";
        public static string Depot { get { return Proprietaire + "/" + NomDepot; } }

        readonly TcpListener web, api, stockage;
        readonly List<Release> releases = new List<Release>();
        readonly List<Demande> demandes = new List<Demande>();
        readonly List<TcpClient> ouvertes = new List<TcpClient>();
        readonly byte[] secret = new byte[32];
        readonly object verrou = new object();
        readonly ManualResetEvent fin = new ManualResetEvent(false);
        volatile bool arrete;
        long prochainId = 4000;

        // Ce que fait le faux GitHub (changeable entre deux essais).
        public volatile bool Public = true;              // lisible sans compte
        public volatile string JetonValide;              // le jeton que l'API accepte (« Bearer … »)
        public volatile bool JetonRevoque;               // 401 pour tout jeton
        public volatile bool PasInvite;                  // 404 pour le bon jeton (compte sans accès)
        public volatile int Panne;                       // 0, ou le statut rendu partout (503)
        public volatile bool Muet;                       // accepte la connexion, lit la demande, ne répond jamais
        public volatile int LimiteStatut;                // 0, 403 ou 429 : réponse de l'API (et du site si LimiteSite)
        public volatile bool LimiteSite;
        public volatile int RetryAfterS;                 // 0 : pas d'en-tête Retry-After
        public long ResetEpoch;                          // X-RateLimit-Reset (0 : pas d'en-tête)
        public volatile int ExpirationS = 300;           // durée de vie d'une adresse signée du stockage
        public volatile int ActifsParReponse = 1000;     // combien d'actifs « releases/latest » de l'API donne
        public volatile string RedirectionEtrangere;     // non null : les téléchargements du site sont redirigés là
        public volatile int PauseCoupureMs = 300;        // avant de couper : le temps que le client lise ce qui est parti
        public volatile bool PanneApresCoupure;          // une coupure laisse GitHub en panne (503) jusqu'à « Panne = 0 »
        public string ClientId = "Iv1.essai0123456789ab";
        public string CodeUtilisateur = "WDJB-MJHT";
        public volatile int IntervalleCode = 5;
        public string JetonAccorde = "";
        readonly Queue<string> reponsesJeton = new Queue<string>();     // « pending », « slow_down », « ok », « expired », « denied »
        readonly Dictionary<string, Queue<long>> coupures = new Dictionary<string, Queue<long>>(StringComparer.Ordinal);
        readonly Dictionary<string, int> abimes = new Dictionary<string, int>(StringComparer.Ordinal);
        readonly Dictionary<string, long> servis = new Dictionary<string, long>(StringComparer.Ordinal);

        public int PortWeb { get; private set; }
        public int PortApi { get; private set; }
        public int PortStockage { get; private set; }
        public string Web { get { return "http://127.0.0.1:" + PortWeb; } }
        public string Api { get { return "http://127.0.0.1:" + PortApi; } }
        public string Stockage { get { return "http://127.0.0.1:" + PortStockage; } }

        public GitHubSimule()
        {
            using (var g = RandomNumberGenerator.Create()) g.GetBytes(secret);
            web = Ecouter("web", p => PortWeb = p);
            api = Ecouter("api", p => PortApi = p);
            stockage = Ecouter("stockage", p => PortStockage = p);
        }

        TcpListener Ecouter(string nom, Action<int> port)
        {
            // (127.0.0.1 seulement : rien n'écoute sur une carte réseau ; Windows ne demande rien, aucune règle n'est ajoutée.)
            var t = new TcpListener(IPAddress.Loopback, 0);
            t.Start(64);
            port(((IPEndPoint)t.LocalEndpoint).Port);
            new Thread(() => Accueillir(t, nom)) { IsBackground = true, Name = "faux-github-" + nom }.Start();
            return t;
        }

        public void Dispose()
        {
            arrete = true;
            fin.Set();
            foreach (TcpListener t in new[] { web, api, stockage }) { try { t.Stop(); } catch { } }
            lock (ouvertes) { foreach (TcpClient c in ouvertes) { try { c.Close(); } catch { } } ouvertes.Clear(); }
        }

        // ---------- Ce que les essais préparent ----------

        // Une release faite des fichiers d'un dossier de publication (hnh-publication.json, .sig, un fichier par contenu).
        public Release AjouterRelease(string etiquette, string dossier, params string[] sansCesActifs)
        {
            var r = new Release { Id = Interlocked.Increment(ref prochainId), Etiquette = etiquette };
            foreach (string f in Directory.GetFiles(dossier).OrderBy(x => x, StringComparer.Ordinal))
            {
                string nom = Path.GetFileName(f);
                if (sansCesActifs.Contains(nom)) continue;
                r.Actifs.Add(new Actif { Id = Interlocked.Increment(ref prochainId), Nom = nom, Fichier = f, Taille = new FileInfo(f).Length });
            }
            lock (verrou) releases.Add(r);
            return r;
        }

        public void ViderReleases() { lock (verrou) releases.Clear(); }

        // Un actif de plus dans une release (le launcher sous son nom lisible, comme le lien que suit un PC en 1.5.x).
        public void AjouterActif(Release r, string nom, string fichier)
        {
            lock (verrou) r.Actifs.Add(new Actif { Id = Interlocked.Increment(ref prochainId), Nom = nom, Fichier = fichier, Taille = new FileInfo(fichier).Length });
        }
        public Release Derniere { get { lock (verrou) return releases.Count == 0 ? null : releases[releases.Count - 1]; } }

        // Coupe le prochain envoi de cet actif quand il atteint cette position (dans le fichier) ; une position par envoi.
        public void CouperA(string actif, params long[] positions)
        {
            lock (verrou)
            {
                Queue<long> q;
                if (!coupures.TryGetValue(actif, out q)) coupures[actif] = q = new Queue<long>();
                foreach (long p in positions) q.Enqueue(p);
            }
        }

        // Le prochain envoi de cet actif qui passe par son milieu a un octet changé (une seule fois).
        public void AbimerUneFois(string actif) { Abimer(actif, 1); }
        public void Abimer(string actif, int fois) { lock (verrou) abimes[actif] = fois; }

        public void ReponsesJeton(params string[] r) { lock (verrou) { reponsesJeton.Clear(); foreach (string x in r) reponsesJeton.Enqueue(x); } }

        public void Effacer() { lock (verrou) { demandes.Clear(); servis.Clear(); coupures.Clear(); abimes.Clear(); } }

        public List<Demande> Demandes(Func<Demande, bool> filtre = null)
        {
            lock (verrou) return demandes.Where(x => filtre == null || filtre(x)).ToList();
        }

        public long OctetsServis(string actif) { lock (verrou) { long n; return servis.TryGetValue(actif, out n) ? n : 0; } }

        // ---------- Le service ----------

        void Accueillir(TcpListener t, string nom)
        {
            while (!arrete)
            {
                TcpClient c;
                try { c = t.AcceptTcpClient(); }
                catch { if (arrete) return; continue; }
                lock (ouvertes) ouvertes.Add(c);
                new Thread(() => Servir(c, nom)) { IsBackground = true, Name = "faux-github-" + nom + "-demande" }.Start();
            }
        }

        static readonly Dictionary<int, string> raisons = new Dictionary<int, string>
        {
            { 200, "OK" }, { 206, "Partial Content" }, { 302, "Found" }, { 400, "Bad Request" }, { 401, "Unauthorized" }, { 403, "Forbidden" },
            { 404, "Not Found" }, { 416, "Range Not Satisfiable" }, { 429, "Too Many Requests" }, { 500, "Internal Server Error" }, { 503, "Service Unavailable" }
        };

        sealed class Requete
        {
            public string Methode = "", Chemin = "", Requete_ = "";
            public readonly Dictionary<string, string> Entetes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public byte[] Corps = new byte[0];
            public string Entete(string n) { string v; return Entetes.TryGetValue(n, out v) ? v : null; }
            public Dictionary<string, string> Parametres()
            {
                var p = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string morceau in Requete_.Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int i = morceau.IndexOf('=');
                    if (i > 0) p[Uri.UnescapeDataString(morceau.Substring(0, i).Replace('+', ' '))] = Uri.UnescapeDataString(morceau.Substring(i + 1).Replace('+', ' '));
                }
                return p;
            }
        }

        static Requete Lire(NetworkStream s)
        {
            var tampon = new MemoryStream();
            byte[] t = new byte[8192];
            int finEntetes = -1;
            while (finEntetes < 0)
            {
                int n = s.Read(t, 0, t.Length);
                if (n <= 0) return null;
                tampon.Write(t, 0, n);
                if (tampon.Length > 65536) return null;
                byte[] b = tampon.GetBuffer();
                for (int i = 3; i < tampon.Length; i++)
                    if (b[i - 3] == '\r' && b[i - 2] == '\n' && b[i - 1] == '\r' && b[i] == '\n') { finEntetes = i + 1; break; }
            }
            byte[] tout = tampon.ToArray();
            string tete = Encoding.ASCII.GetString(tout, 0, finEntetes);
            string[] lignes = tete.Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] premiere = lignes[0].Split(' ');
            if (premiere.Length < 3) return null;
            var r = new Requete { Methode = premiere[0] };
            string cible = premiere[1];
            int q = cible.IndexOf('?');
            r.Chemin = q >= 0 ? cible.Substring(0, q) : cible;
            r.Requete_ = q >= 0 ? cible.Substring(q + 1) : "";
            for (int i = 1; i < lignes.Length; i++)
            {
                int c = lignes[i].IndexOf(':');
                if (c > 0) r.Entetes[lignes[i].Substring(0, c).Trim()] = lignes[i].Substring(c + 1).Trim();
            }
            long longueur;
            if (long.TryParse(r.Entete("Content-Length") ?? "0", NumberStyles.None, CultureInfo.InvariantCulture, out longueur) && longueur > 0 && longueur < 1 << 20)
            {
                var corps = new MemoryStream();
                corps.Write(tout, finEntetes, tout.Length - finEntetes);
                while (corps.Length < longueur)
                {
                    int n = s.Read(t, 0, t.Length);
                    if (n <= 0) break;
                    corps.Write(t, 0, n);
                }
                r.Corps = corps.ToArray();
            }
            return r;
        }

        void Servir(TcpClient c, string ecoute)
        {
            var dm = new Demande { Ecoute = ecoute };
            bool notee = false;
            try
            {
                c.ReceiveTimeout = 30000;
                c.SendTimeout = 30000;
                NetworkStream s = c.GetStream();
                Requete r = Lire(s);
                if (r == null) return;
                dm.Methode = r.Methode;
                dm.Chemin = r.Chemin + (r.Requete_.Length > 0 ? "?" + r.Requete_ : "");
                dm.Autorisation = r.Entete("Authorization");
                dm.Plage = r.Entete("Range");
                dm.Accept = r.Entete("Accept");
                dm.Agent = r.Entete("User-Agent");
                dm.VersionApi = r.Entete("X-GitHub-Api-Version");
                // (Notée avant la réponse : le client peut compter dès qu'il l'a reçue.)
                lock (verrou) demandes.Add(dm);
                notee = true;
                if (Muet)
                {
                    dm.Statut = -1;
                    fin.WaitOne(120000);
                    return;
                }
                if (Panne != 0) { Repondre(s, dm, Panne, "text/plain", Encoding.ASCII.GetBytes("panne d'essai")); return; }
                if (LimiteStatut != 0 && (ecoute == "api" || LimiteSite)) { Limite(s, dm); return; }
                if (ecoute == "web") ServirWeb(s, c, r, dm);
                else if (ecoute == "api") ServirApi(s, c, r, dm);
                else ServirStockage(s, c, r, dm);
            }
            catch (Exception e)
            {
                if (dm.Statut == 0) dm.Statut = -2;
                if (!arrete) Journal.Info("FAUX-GITHUB " + ecoute + " : " + e.GetType().Name + " " + e.Message);
            }
            finally
            {
                if (!notee) lock (verrou) demandes.Add(dm);
                try { c.Close(); } catch { }
                lock (ouvertes) ouvertes.Remove(c);
            }
        }

        void Limite(NetworkStream s, Demande dm)
        {
            var e = new List<string> { "X-RateLimit-Limit: 60", "X-RateLimit-Remaining: 0" };
            if (ResetEpoch > 0) e.Add("X-RateLimit-Reset: " + ResetEpoch.ToString(CultureInfo.InvariantCulture));
            if (RetryAfterS > 0) e.Add("Retry-After: " + RetryAfterS.ToString(CultureInfo.InvariantCulture));
            Repondre(s, dm, LimiteStatut, "application/json", Encoding.UTF8.GetBytes("{\"message\":\"API rate limit exceeded (essai)\"}"), e.ToArray());
        }

        void Repondre(NetworkStream s, Demande dm, int statut, string type, byte[] corps, params string[] entetes)
        {
            corps = corps ?? new byte[0];
            var t = new StringBuilder();
            string raison;
            if (!raisons.TryGetValue(statut, out raison)) raison = "Essai";
            t.Append("HTTP/1.1 ").Append(statut).Append(' ').Append(raison).Append("\r\n");
            t.Append("Server: faux-github-essai\r\n");
            if (type != null) t.Append("Content-Type: ").Append(type).Append("\r\n");
            foreach (string e in entetes) t.Append(e).Append("\r\n");
            t.Append("Content-Length: ").Append(corps.Length).Append("\r\nConnection: close\r\n\r\n");
            byte[] tete = Encoding.ASCII.GetBytes(t.ToString());
            dm.Statut = statut;
            s.Write(tete, 0, tete.Length);
            s.Write(corps, 0, corps.Length);
            s.Flush();
            dm.Envoyes = corps.Length;
        }

        void Rediriger(NetworkStream s, Demande dm, string adresse) { Repondre(s, dm, 302, "text/html", Encoding.ASCII.GetBytes("<a href=\"" + adresse + "\">redirection</a>"), "Location: " + adresse); }

        static byte[] JsonOctets(object o) { return new UTF8Encoding(false).GetBytes(Json.Ecrire(o, false)); }

        Release Chercher(string etiquette)
        {
            lock (verrou) return releases.LastOrDefault(x => x.Etiquette == etiquette);
        }

        string AdresseSignee(Release r, Actif a)
        {
            long exp = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds + ExpirationS;
            return Stockage + "/releases-essai/" + r.Id + "/" + a.Id + "?exp=" + exp + "&sig=" + Sig(r.Id + "/" + a.Id + "/" + exp);
        }

        string Sig(string texte)
        {
            using (var h = new HMACSHA256(secret)) return Texte.Hex(h.ComputeHash(Encoding.ASCII.GetBytes(texte))).Substring(0, 32);
        }

        void ServirWeb(NetworkStream s, TcpClient c, Requete r, Demande dm)
        {
            string racine = "/" + Proprietaire + "/" + NomDepot + "/";
            string ch = r.Chemin;
            if (r.Methode == "POST" && ch == "/login/device/code") { CodeAppareil(s, r, dm); return; }
            if (r.Methode == "POST" && ch == "/login/oauth/access_token") { JetonAppareil(s, r, dm); return; }
            if (r.Methode == "GET" && ch == "/login/device") { Repondre(s, dm, 200, "text/html", Encoding.ASCII.GetBytes("<html>page de connexion (essai)</html>")); return; }
            if (r.Methode != "GET" || !ch.StartsWith(racine, StringComparison.Ordinal)) { Repondre(s, dm, 404, "text/plain", Encoding.ASCII.GetBytes("Not Found")); return; }
            string reste = ch.Substring(racine.Length);
            if (!Public) { Repondre(s, dm, 404, "text/html", Encoding.ASCII.GetBytes("Not Found")); return; }
            Release derniere = Derniere;
            if (reste.StartsWith("releases/latest/download/", StringComparison.Ordinal))
            {
                string nom = Uri.UnescapeDataString(reste.Substring("releases/latest/download/".Length));
                if (derniere == null || derniere.Chercher(nom) == null) { Repondre(s, dm, 404, "text/plain", Encoding.ASCII.GetBytes("Not Found")); return; }
                Rediriger(s, dm, Web + racine + "releases/download/" + Uri.EscapeDataString(derniere.Etiquette) + "/" + Uri.EscapeDataString(nom));
                return;
            }
            if (reste.StartsWith("releases/download/", StringComparison.Ordinal))
            {
                string[] p = reste.Substring("releases/download/".Length).Split('/');
                Release rel = p.Length == 2 ? Chercher(Uri.UnescapeDataString(p[0])) : null;
                Actif act = rel != null ? rel.Chercher(Uri.UnescapeDataString(p[1])) : null;
                dm.Actif = act != null ? act.Nom : null;
                if (act == null) { Repondre(s, dm, 404, "text/plain", Encoding.ASCII.GetBytes("Not Found")); return; }
                string etrangere = RedirectionEtrangere;
                Rediriger(s, dm, etrangere ?? AdresseSignee(rel, act));
                return;
            }
            if (reste == "releases/latest")
            {
                if (derniere == null) { Rediriger(s, dm, Web + racine + "releases"); return; }
                Rediriger(s, dm, Web + racine + "releases/tag/" + Uri.EscapeDataString(derniere.Etiquette));
                return;
            }
            if (reste == "releases" || reste.StartsWith("releases/tag/", StringComparison.Ordinal)) { Repondre(s, dm, 200, "text/html", Encoding.ASCII.GetBytes("<html>releases (essai)</html>")); return; }
            Repondre(s, dm, 404, "text/plain", Encoding.ASCII.GetBytes("Not Found"));
        }

        void CodeAppareil(NetworkStream s, Requete r, Demande dm)
        {
            var p = new Requete { Requete_ = Encoding.ASCII.GetString(r.Corps) }.Parametres();
            string id;
            if (!p.TryGetValue("client_id", out id) || id != ClientId) { Repondre(s, dm, 404, "application/json", JsonOctets(new JsonObjet().Avec("error", "Not Found"))); return; }
            var o = new JsonObjet().Avec("device_code", "dc-essai-" + Texte.Hex(Protocole.Octets(8))).Avec("user_code", CodeUtilisateur)
                .Avec("verification_uri", Web + "/login/device").Avec("expires_in", 900L).Avec("interval", (long)IntervalleCode);
            Repondre(s, dm, 200, "application/json", JsonOctets(o));
        }

        void JetonAppareil(NetworkStream s, Requete r, Demande dm)
        {
            var p = new Requete { Requete_ = Encoding.ASCII.GetString(r.Corps) }.Parametres();
            string gt, dc;
            if (!p.TryGetValue("grant_type", out gt) || gt != "urn:ietf:params:oauth:grant-type:device_code" || !p.TryGetValue("device_code", out dc) || !dc.StartsWith("dc-essai-", StringComparison.Ordinal))
            { Repondre(s, dm, 200, "application/json", JsonOctets(new JsonObjet().Avec("error", "incorrect_device_code_essai"))); return; }
            string suite;
            lock (verrou) suite = reponsesJeton.Count > 0 ? reponsesJeton.Dequeue() : "pending";
            JsonObjet o;
            switch (suite)
            {
                case "ok": o = new JsonObjet().Avec("access_token", JetonAccorde).Avec("token_type", "bearer").Avec("scope", ""); break;
                case "slow_down": o = new JsonObjet().Avec("error", "slow_down").Avec("interval", 10L); break;
                case "expired": o = new JsonObjet().Avec("error", "expired_token"); break;
                case "denied": o = new JsonObjet().Avec("error", "access_denied"); break;
                default: o = new JsonObjet().Avec("error", "authorization_pending"); break;
            }
            Repondre(s, dm, 200, "application/json", JsonOctets(o));
        }

        // L'API : Authorization présent : 401 si ce n'est pas le bon jeton ; sans : seulement si le dépôt est public.
        void ServirApi(NetworkStream s, TcpClient c, Requete r, Demande dm)
        {
            string racine = "/repos/" + Proprietaire + "/" + NomDepot;
            string ch = r.Chemin;
            string auth = r.Entete("Authorization");
            if (auth != null)
            {
                string j = auth.StartsWith("Bearer ", StringComparison.Ordinal) ? auth.Substring(7) : auth.StartsWith("token ", StringComparison.Ordinal) ? auth.Substring(6) : "";
                if (JetonRevoque || JetonValide == null || j != JetonValide) { Repondre(s, dm, 401, "application/json", JsonOctets(new JsonObjet().Avec("message", "Bad credentials"))); return; }
                if (PasInvite) { Repondre(s, dm, 404, "application/json", JsonOctets(new JsonObjet().Avec("message", "Not Found"))); return; }
            }
            else if (!Public) { Repondre(s, dm, 404, "application/json", JsonOctets(new JsonObjet().Avec("message", "Not Found"))); return; }
            if (r.Methode != "GET" || !(ch == racine || ch.StartsWith(racine + "/", StringComparison.Ordinal))) { Repondre(s, dm, 404, "application/json", JsonOctets(new JsonObjet().Avec("message", "Not Found"))); return; }
            string reste = ch.Substring(racine.Length).TrimStart('/');
            if (reste.Length == 0) { Repondre(s, dm, 200, "application/json", JsonOctets(new JsonObjet().Avec("full_name", Depot).Avec("private", !Public))); return; }
            Release derniere = Derniere;
            if (reste == "releases/latest")
            {
                if (derniere == null) { Repondre(s, dm, 404, "application/json", JsonOctets(new JsonObjet().Avec("message", "Not Found"))); return; }
                var liste = new List<object>();
                foreach (Actif a in derniere.Actifs.Take(ActifsParReponse)) liste.Add(DecrireActif(a));
                Repondre(s, dm, 200, "application/json", JsonOctets(new JsonObjet().Avec("id", derniere.Id).Avec("tag_name", derniere.Etiquette).Avec("assets", liste)));
                return;
            }
            if (reste.StartsWith("releases/assets/", StringComparison.Ordinal))
            {
                long id;
                long.TryParse(reste.Substring("releases/assets/".Length), NumberStyles.None, CultureInfo.InvariantCulture, out id);
                Release rel = null;
                Actif act = null;
                lock (verrou)
                    foreach (Release x in releases) { Actif y = x.Actifs.FirstOrDefault(z => z.Id == id); if (y != null) { rel = x; act = y; } }
                dm.Actif = act != null ? act.Nom : null;
                if (act == null) { Repondre(s, dm, 404, "application/json", JsonOctets(new JsonObjet().Avec("message", "Not Found"))); return; }
                if ((r.Entete("Accept") ?? "").IndexOf("application/octet-stream", StringComparison.OrdinalIgnoreCase) >= 0) { Rediriger(s, dm, AdresseSignee(rel, act)); return; }
                Repondre(s, dm, 200, "application/json", JsonOctets(DecrireActif(act)));
                return;
            }
            if (reste.StartsWith("releases/", StringComparison.Ordinal) && reste.EndsWith("/assets", StringComparison.Ordinal))
            {
                long id;
                long.TryParse(reste.Substring("releases/".Length, reste.Length - "releases/".Length - "/assets".Length), NumberStyles.None, CultureInfo.InvariantCulture, out id);
                Release rel;
                lock (verrou) rel = releases.FirstOrDefault(x => x.Id == id);
                if (rel == null) { Repondre(s, dm, 404, "application/json", JsonOctets(new JsonObjet().Avec("message", "Not Found"))); return; }
                Dictionary<string, string> p = r.Parametres();
                string v;
                int parPage = p.TryGetValue("per_page", out v) ? Math.Max(1, Math.Min(100, int.Parse(v, CultureInfo.InvariantCulture))) : 30;
                int page = p.TryGetValue("page", out v) ? Math.Max(1, int.Parse(v, CultureInfo.InvariantCulture)) : 1;
                var liste = new List<object>();
                foreach (Actif a in rel.Actifs.Skip((page - 1) * parPage).Take(parPage)) liste.Add(DecrireActif(a));
                Repondre(s, dm, 200, "application/json", JsonOctets(liste));
                return;
            }
            Repondre(s, dm, 404, "application/json", JsonOctets(new JsonObjet().Avec("message", "Not Found")));
        }

        static JsonObjet DecrireActif(Actif a) { return new JsonObjet().Avec("id", a.Id).Avec("name", a.Nom).Avec("size", a.Taille).Avec("content_type", "application/octet-stream"); }

        // Le stockage : seulement par une adresse signée encore valable, jamais avec un en-tête Authorization (comme le
        // vrai, qui refuse deux façons de s'identifier à la fois).
        void ServirStockage(NetworkStream s, TcpClient c, Requete r, Demande dm)
        {
            string[] p = r.Chemin.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            long idR = 0, idA = 0;
            if (r.Methode != "GET" || p.Length != 3 || p[0] != "releases-essai" || !long.TryParse(p[1], out idR) || !long.TryParse(p[2], out idA))
            { Repondre(s, dm, 404, "text/plain", Encoding.ASCII.GetBytes("NoSuchKey")); return; }
            if (r.Entete("Authorization") != null) { Repondre(s, dm, 400, "text/plain", Encoding.ASCII.GetBytes("Only one auth mechanism allowed (essai)")); return; }
            Dictionary<string, string> q = r.Parametres();
            string exp, sig;
            long e;
            if (!q.TryGetValue("exp", out exp) || !q.TryGetValue("sig", out sig) || !long.TryParse(exp, out e) || sig != Sig(idR + "/" + idA + "/" + exp))
            { Repondre(s, dm, 403, "text/plain", Encoding.ASCII.GetBytes("SignatureDoesNotMatch")); return; }
            if (e < (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds) { Repondre(s, dm, 403, "text/plain", Encoding.ASCII.GetBytes("Request has expired")); return; }
            Actif act = null;
            lock (verrou) { Release rel = releases.FirstOrDefault(x => x.Id == idR); if (rel != null) act = rel.Actifs.FirstOrDefault(x => x.Id == idA); }
            if (act == null) { Repondre(s, dm, 404, "text/plain", Encoding.ASCII.GetBytes("NoSuchKey")); return; }
            dm.Actif = act.Nom;
            long debut = 0, finP = act.Taille - 1;
            string plage = r.Entete("Range");
            bool partiel = false;
            if (plage != null)
            {
                System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(plage, @"^bytes=(\d+)-(\d*)$");
                if (!m.Success) { Repondre(s, dm, 416, "text/plain", new byte[0], "Content-Range: bytes */" + act.Taille); return; }
                debut = long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                if (m.Groups[2].Value.Length > 0) finP = Math.Min(finP, long.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));
                if (debut >= act.Taille || debut > finP) { Repondre(s, dm, 416, "text/plain", new byte[0], "Content-Range: bytes */" + act.Taille); return; }
                partiel = true;
            }
            long longueur = finP - debut + 1;
            long coupe = -1;
            bool abimer = false;
            lock (verrou)
            {
                Queue<long> qc;
                if (coupures.TryGetValue(act.Nom, out qc))
                {
                    while (qc.Count > 0 && qc.Peek() <= debut) qc.Dequeue();
                    if (qc.Count > 0 && qc.Peek() <= finP) coupe = qc.Dequeue();
                }
                long milieu = act.Taille / 2;
                int reste;
                if (abimes.TryGetValue(act.Nom, out reste) && reste > 0 && milieu >= debut && milieu <= finP && (coupe < 0 || milieu < coupe))
                {
                    abimer = true;
                    if (reste <= 1) abimes.Remove(act.Nom); else abimes[act.Nom] = reste - 1;
                }
            }
            var t = new StringBuilder();
            t.Append(partiel ? "HTTP/1.1 206 Partial Content\r\n" : "HTTP/1.1 200 OK\r\n");
            t.Append("Server: faux-github-essai\r\nContent-Type: application/octet-stream\r\nAccept-Ranges: bytes\r\n");
            if (partiel) t.Append("Content-Range: bytes ").Append(debut).Append('-').Append(finP).Append('/').Append(act.Taille).Append("\r\n");
            t.Append("Content-Length: ").Append(longueur).Append("\r\nConnection: close\r\n\r\n");
            byte[] tete = Encoding.ASCII.GetBytes(t.ToString());
            s.Write(tete, 0, tete.Length);
            dm.Statut = partiel ? 206 : 200;
            long jusqua = coupe >= 0 ? coupe : finP + 1;   // (exclu)
            using (var f = new FileStream(act.Fichier, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16))
            {
                f.Seek(debut, SeekOrigin.Begin);
                byte[] b = new byte[1 << 16];
                long pos = debut;
                while (pos < jusqua)
                {
                    int n = f.Read(b, 0, (int)Math.Min(b.Length, jusqua - pos));
                    if (n <= 0) break;
                    if (abimer && act.Taille / 2 >= pos && act.Taille / 2 < pos + n) { b[act.Taille / 2 - pos] ^= 0x55; dm.Abimee = true; }
                    s.Write(b, 0, n);
                    pos += n;
                    dm.Envoyes += n;
                }
            }
            s.Flush();
            lock (verrou) { long deja; servis.TryGetValue(act.Nom, out deja); servis[act.Nom] = deja + dm.Envoyes; }
            if (coupe >= 0)
            {
                // Une coupure franche : ce qui est parti arrive (le client le lit), puis la connexion se ferme avant la fin annoncée.
                dm.Coupee = true;
                if (PanneApresCoupure) Panne = 503;
                Thread.Sleep(PauseCoupureMs);
                try { c.Client.Shutdown(SocketShutdown.Send); } catch { }
                Thread.Sleep(50);
            }
        }
    }

    // ---------------------------------------------------------------------------------------------------------------
    static class EssaisGitHub
    {
        static CompteRendu cr;
        const long Mo = 1024 * 1024;
        const string V1 = "HNH-2026.12.13.1", V2 = "HNH-2026.12.13.2", V3 = "HNH-2026.12.13.3";

        static bool Verif(string nom, bool bon, string detail = "") { return cr.Verif(nom, bon, detail); }
        static void Titre(string t) { cr.Titre(t); AttendreVerrou(); }

        // Le verrou des mises à jour (« Local\HNH-Launcher-maj-depot ») est commun à toute la session Windows : les essais
        // des autres lots, ou un launcher ouvert, le prennent aussi. Avant chaque partie, on attend qu'il soit libre
        // (60 s au plus) ; l'attente est notée.
        static bool AttendreVerrou()
        {
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < 60)
            {
                using (VerrouMaj v = VerrouMaj.Prendre())
                {
                    if (v != null)
                    {
                        if (sw.ElapsedMilliseconds > 300) Note("(le verrou des mises à jour était pris par un autre programme : " + sw.Elapsed.TotalSeconds.ToString("0.0", Texte.Inv) + " s d'attente)");
                        return true;
                    }
                }
                Thread.Sleep(200);
            }
            Note("(le verrou des mises à jour est encore pris par un autre programme après 60 s)");
            return false;
        }

        static bool OccM(ResultatMaj r) { return r != null && r.Message != null && r.Message.Contains(VerrouMaj.Occupe); }
#if HNH_AVEC_TELECHARGEMENT_BUILD
        static bool Occ(EtatBuild e) { return e != null && e.Erreur == ErreurBuild.Occupe; }
#endif

        // Un appel rejoué (3 fois au plus) tant qu'il ne dit que « verrou pris par un autre programme ».
        static T Rejouer<T>(Func<T> f, Func<T, bool> occupe)
        {
            T r = f();
            for (int i = 0; i < 3 && occupe(r); i++) { Note("(verrou des mises à jour pris par un autre programme : nouvel essai)"); AttendreVerrou(); r = f(); }
            return r;
        }
        static void Note(string t) { cr.Note(t); }

        // Des données au hasard, reproductibles (jamais un programme).
        // (1.6.1) Un shader de la release officielle de VODKA sur ce PC (le plus petit), ou null (aussi dans un arbre d'avant la
        // règle 33, compilé pour les essais du pair : VodkaOfficiel y est cherché par réflexion).
        static string ShaderOfficielDeVodka()
        {
            Type tv = typeof(Signatures).Assembly.GetType("Hnh.VodkaOfficiel");
            System.Reflection.MethodInfo contient = tv != null ? tv.GetMethod("Contient") : null;
            if (contient == null) return null;
            foreach (string dossier in new[] { @"C:\GTA6-PC\outil\hnh-vodka\VODKA\shader-replace", @"C:\GTA6-PC\references-copie\vodka-0.6.3\VODKA\shader-replace" })
            {
                if (!Directory.Exists(dossier)) continue;
                foreach (string f in Directory.GetFiles(dossier).OrderBy(x => new FileInfo(x).Length))
                    using (var h = System.Security.Cryptography.SHA256.Create())
                        if ((bool)contient.Invoke(null, new object[] { BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(f))).Replace("-", "").ToLowerInvariant() })) return f;
            }
            return null;
        }

        internal static void Remplir(string fichier, long taille, int graine)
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

        internal static void EcrireTexte(string fichier, string contenu)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            File.WriteAllText(fichier, contenu, new UTF8Encoding(false));
        }

        static string Sha(string f) { return Hachage.Fichier(f, null, CancellationToken.None); }

        // (T1 bis, 943a4ca) Un 404 sans compte sur releases/latest/download est départagé par GET /repos/<dépôt>, sans
        // jeton (200 : dépôt public sans publication ; 404 : connexion demandée). C'est la seule demande à l'API permise
        // sans jeton, et seulement dans ce cas-là.
        static bool DemandeDepot(GitHubSimule.Demande x) { return x.Ecoute == "api" && x.Methode == "GET" && x.Chemin == "/repos/" + GitHubSimule.Depot && x.Autorisation == null; }
        static string DireApi(List<GitHubSimule.Demande> l) { return l.Count == 0 ? "aucune demande à l'API" : string.Join(", ", l.Select(x => x.Methode + " " + x.Chemin + (x.Autorisation != null ? " (avec jeton)" : " (sans jeton)"))); }

        // Un petit jeu d'essai (données au hasard, aucun programme) : ce que le launcher regarde pour « jeu présent ».
        static void PoserJeu(string racine)
        {
            string jeu = Path.Combine(racine, InstallJeu.DossierJeu);
            EcrireTexte(Path.Combine(jeu, InstallJeu.NomConfig), "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<Game configVersion=\"1\">\r\n  <Identity Name=\"Essai.HNH\" Publisher=\"CN=Essai\" Version=\"1.0.2.1\" />\r\n"
                + "  <ExecutableList>\r\n    <Executable Name=\"jeu-essai.bin\" Id=\"Game\" />\r\n  </ExecutableList>\r\n</Game>\r\n");
            Remplir(Path.Combine(jeu, "jeu-essai.bin"), 2 * Mo + 1, 77);
            Remplir(Path.Combine(jeu, "data", "monde-essai.bin"), 5 * Mo + 3, 78);
        }

        static void CopierDossier(string de, string vers)
        {
            foreach (string f in Directory.GetFiles(de, "*", SearchOption.AllDirectories))
            {
                string v = Path.Combine(vers, f.Substring(de.Length).TrimStart('\\'));
                Directory.CreateDirectory(Path.GetDirectoryName(v));
                File.Copy(f, v, true);
            }
        }

        static string P(string racine, string chemin) { return Path.Combine(racine, chemin.Replace('/', '\\')); }

        // ---------- Un petit client HTTP pour essayer le faux GitHub lui-même ----------

        sealed class Brut
        {
            public int Statut = -1;
            public WebHeaderCollection Entetes;
            public byte[] Corps = new byte[0];
            public string Erreur;
            public string Entete(string n) { return Entetes == null ? null : Entetes[n]; }
        }

        static Brut Demander(string adresse, string methode = "GET", string plage = null, string auth = null, string accept = null, byte[] corps = null, int delaiMs = 10000)
        {
            var b = new Brut();
            try
            {
                var q = (HttpWebRequest)WebRequest.Create(adresse);
                q.Method = methode;
                q.AllowAutoRedirect = false;
                q.Proxy = null;
                q.Timeout = delaiMs;
                q.ReadWriteTimeout = delaiMs;
                q.KeepAlive = false;
                q.UserAgent = "essai-faux-github";
                if (accept != null) q.Accept = accept;
                if (auth != null) q.Headers[HttpRequestHeader.Authorization] = auth;
                if (plage != null) q.AddRange(long.Parse(plage, CultureInfo.InvariantCulture));
                if (corps != null)
                {
                    q.ContentType = "application/x-www-form-urlencoded";
                    q.ContentLength = corps.Length;
                    using (Stream s = q.GetRequestStream()) s.Write(corps, 0, corps.Length);
                }
                HttpWebResponse r;
                try { r = (HttpWebResponse)q.GetResponse(); }
                catch (WebException e) when (e.Response is HttpWebResponse) { r = (HttpWebResponse)e.Response; }
                using (r)
                {
                    b.Statut = (int)r.StatusCode;
                    b.Entetes = r.Headers;
                    var m = new MemoryStream();
                    try { using (Stream s = r.GetResponseStream()) s.CopyTo(m); }
                    catch (Exception e) when (e is IOException || e is WebException) { b.Erreur = e.GetType().Name + " : " + e.Message; }
                    b.Corps = m.ToArray();
                }
            }
            catch (WebException e) { b.Erreur = e.Status + " : " + e.Message; }
            catch (IOException e) { b.Erreur = e.Message; }
            return b;
        }

        static string Formulaire(params string[] champs)
        {
            var s = new StringBuilder();
            for (int i = 0; i + 1 < champs.Length; i += 2) s.Append(s.Length > 0 ? "&" : "").Append(Uri.EscapeDataString(champs[i])).Append('=').Append(Uri.EscapeDataString(champs[i + 1]));
            return s.ToString();
        }

        static int PortFerme()
        {
            var t = new TcpListener(IPAddress.Loopback, 0);
            t.Start();
            int p = ((IPEndPoint)t.LocalEndpoint).Port;
            t.Stop();
            return p;
        }

        // ---------- Les publications de l'essai ----------

        static BilanPublication Publier(string paquet, string sortie, string version, Func<byte[], byte[]> signer)
        {
            return Publication.Preparer(new OptionsPublication { Paquet = paquet, Sortie = sortie, Version = version, Base = "essai", Signer = signer }, CancellationToken.None);
        }

        public static int Lancer(string d, Arguments a)
        {
            cr = new CompteRendu(Path.Combine(d, "essai-github-resultat.txt"), "ESSAI-GITHUB");
            var chrono = Stopwatch.StartNew();
            string exeLauncher = a.Valeur("exe-launcher");
            cr.Ecrire("Essais du build depuis GitHub (faux GitHub sur 127.0.0.1), " + Appli.Nom + " " + Appli.VersionTexte + ", dans " + d);
            var moteur = new List<string>();
#if HNH_AVEC_DEPOT_GITHUB
            moteur.Add("DepotGitHub");
#endif
#if HNH_AVEC_TELECHARGEMENT_BUILD
            moteur.Add("TelechargementBuild");
#endif
            cr.Ecrire("Moteur de T1 présent dans cette compilation : " + (moteur.Count == 0 ? "aucun (seul le faux GitHub est essayé)" : string.Join(", ", moteur)));
            ECDsaCng cleA = null, cleB = null;
            GitHubSimule g = null;
            try
            {
                // ---------- Les publications ----------
                Titre("Préparation : deux versions publiées et signées (clés éphémères, en mémoire), une signée par une autre clé");
                cleA = new ECDsaCng(256);
                cleB = new ECDsaCng(256);
                byte[] pubA = cleA.Key.Export(CngKeyBlobFormat.EccPublicBlob);
                Signatures.ClesEssai = Signatures.LireCles(Signatures.EcrireCle("essai-github", pubA) + "\r\n");
                Func<byte[], byte[]> signerA = o => Signatures.Signer(o, cleA), signerB = o => Signatures.Signer(o, cleB);
                string exe = exeLauncher.Length > 0 && File.Exists(exeLauncher) ? exeLauncher : null;
                string paquets = Path.Combine(d, "paquets"), pubs = Path.Combine(d, "publications");
                string p1 = Path.Combine(paquets, "v1");
                // (Le launcher de la publication : le vrai programme compilé, jamais lancé. Sans lui, la publication n'en a pas.)
                if (exe != null) { Directory.CreateDirectory(p1); File.Copy(exe, P(p1, Appli.NomExe), true); }
                Remplir(P(p1, "outil/vodka/donnees-essai.bin"), 3 * Mo + 7, 1);
                Remplir(P(p1, "outil/vodka/gros-essai.bin"), 100 * Mo + 3, 2);           // plus de 64 Mio : la reprise se voit
                // (1.6.1, règle 33) Dans shader-replace, seul un fichier de la release officielle de VODKA part sur GitHub : le plus
                // petit de ceux de ce PC (lus seulement), sinon un contenu d'essai, que la préparation refuse (règle 22).
                string shaderOfficiel = ShaderOfficielDeVodka();
                if (shaderOfficiel != null) { Directory.CreateDirectory(Path.GetDirectoryName(P(p1, "outil/vodka/shader-replace/a"))); File.Copy(shaderOfficiel, P(p1, "outil/vodka/shader-replace/" + Path.GetFileName(shaderOfficiel)), true); }
                else Remplir(P(p1, "outil/vodka/shader-replace/a.hlsl.bin"), 64 * 1024 + 1, 3);
                EcrireTexte(P(p1, "outil/vodka/LISEZ-MOI.txt"), "Publication d'essai, version 1.\r\n");
                string p2 = Path.Combine(paquets, "v2");
                foreach (string f in Directory.GetFiles(p1, "*", SearchOption.AllDirectories)) { string v = Path.Combine(p2, f.Substring(p1.Length + 1)); Directory.CreateDirectory(Path.GetDirectoryName(v)); File.Copy(f, v, true); }
                Remplir(P(p2, "outil/vodka/donnees-essai.bin"), 3 * Mo + 9, 11);
                Remplir(P(p2, "outil/vodka/nouveau-essai.bin"), 2 * Mo + 1, 12);
                EcrireTexte(P(p2, "outil/vodka/LISEZ-MOI.txt"), "Publication d'essai, version 2.\r\n");
                BilanPublication b1 = Publier(p1, Path.Combine(pubs, V1), V1, signerA), b2 = Publier(p2, Path.Combine(pubs, V2), V2, signerA), b3 = Publier(p2, Path.Combine(pubs, V3 + "-autre-cle"), V3, signerB);
                Verif("trois publications préparées (v1, v2 ; v3 signée par une autre clé)", b1.Reussi && b2.Reussi && b3.Reussi, b1.Message + " | " + b2.Message + " | " + b3.Message);
                if (!b1.Reussi || !b2.Reussi || !b3.Reussi) return Fin(chrono);
                ManifestePublication m1 = b1.M, m2 = b2.M;
                string shaGros = m1.Chercher("outil/vodka/gros-essai.bin").Sha256;
                string shaPetit = m1.Chercher("outil/vodka/donnees-essai.bin").Sha256;
                long tailleGros = m1.Chercher("outil/vodka/gros-essai.bin").Taille;
                Note("v1 : " + m1.Fichiers.Count + " fichiers ; v2 : " + m2.Fichiers.Count + " ; launcher dans la publication : " + (exe != null ? "oui (" + Path.GetFileName(exe) + ")" : "non"));

                g = new GitHubSimule();
                Note("faux GitHub : site " + g.Web + ", API " + g.Api + ", stockage " + g.Stockage + " (127.0.0.1 seulement)");
                GitHubSimule.Release r1 = g.AjouterRelease(V1, Path.Combine(pubs, V1));

                EssayerLeFaux(g, r1, Path.Combine(pubs, V1), shaGros, tailleGros);

#if HNH_AVEC_DEPOT_GITHUB
                MoteurDepot(d, g, pubs, m1, m2, shaGros, shaPetit, tailleGros);
#else
                Titre("Moteur GitHub (T1) : absent de cette compilation");
                Note("src\\DepotGitHub.cs n'est pas dans cet arbre : les essais du moteur se compilent quand il y est (essais.ps1 le voit tout seul).");
#endif
#if HNH_AVEC_DEPOT_GITHUB && HNH_AVEC_TELECHARGEMENT_BUILD
                CasDe68(d, g, pubs, exe, m1, m2, shaGros, shaPetit, tailleGros);
                DecisionH(d, g, pubs, exe, m1, m2, a.Valeur("pair-152"), signerA);
                CorrectifGameDir(d, g, pubs, signerA);
#else
                Titre("Les 3 cas de 6.8 (TelechargementBuild, T1) : absents de cette compilation");
                Note("src\\TelechargementBuild.cs n'est pas dans cet arbre : les 3 cas (PC vierge, PC qui a déjà le jeu, coupure) et le retour à la version précédente se compilent quand il y est.");
#endif
                Titre("Après les essais");
                List<GitHubSimule.Demande> toutes = g.Demandes();
                int stockageAvecJeton = toutes.Count(x => x.Ecoute == "stockage" && x.Autorisation != null);
                Verif("aucune demande au stockage n'a porté d'en-tête Authorization, de tout l'essai", stockageAvecJeton == 0, toutes.Count + " demandes au faux GitHub ; " + stockageAvecJeton + " au stockage avec Authorization");
                File.WriteAllLines(Path.Combine(d, "faux-github-demandes.txt"), toutes.Select(x => x.Quand.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + x), new UTF8Encoding(true));
                string[] sorties = Essais160.Garde != null ? Essais160.Garde.Tentatives.ToArray() : new string[0];
                Verif("aucune demande n'a voulu sortir de 127.0.0.1 (garde-fou : le proxy du système de ce programme)", Essais160.Garde != null && sorties.Length == 0, sorties.Length == 0 ? "0 tentative" : string.Join(" ; ", sorties));
            }
            finally
            {
                if (g != null) g.Dispose();
                Signatures.ClesEssai = null;
                if (cleA != null) cleA.Dispose();
                if (cleB != null) cleB.Dispose();
            }
            return Fin(chrono);
        }

        static int Fin(Stopwatch chrono)
        {
            cr.Ecrire("");
            cr.Ecrire("BILAN GITHUB : " + cr.Reussis + " bon(s), " + cr.Echecs + " en échec, en " + chrono.Elapsed.TotalSeconds.ToString("0.0", Texte.Inv) + " s.");
            return cr.Echecs;
        }


#if HNH_AVEC_DEPOT_GITHUB && HNH_AVEC_TELECHARGEMENT_BUILD
        // ---------- Tâche 119 : le vrai GitHub (dépôt public, lu sans compte ni jeton), la publication en ligne ----------
        // Rien n'est écrit sur GitHub. Le PC d'essai : une ancienne publication posée par le code de la 1.5.2 (sinon par
        // celui de cet arbre), le launcher 1.5.2, puis le launcher 1.6.0 pris par le lien d'invitation ; pas de outil\gh.
        static TelechargementBuild BoutonReel(string racine)
        {
            return new TelechargementBuild(new OptionsBuild { Racine = racine, JeuEnCours = () => false, LireJeton = () => null, OublierJeton = () => { }, EnregistrerJeton = j => "pas de jeton dans cet essai" });
        }

        static Dictionary<string, string> Poses(string racine)
        {
            var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string f in Directory.GetFiles(racine, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(racine.Length + 1).Replace('\\', '/');
                if (rel.StartsWith(MajDepot.Dossier + "/", StringComparison.OrdinalIgnoreCase)) continue;
                var i = new FileInfo(f);
                r[rel] = i.Length + "|" + i.LastWriteTimeUtc.Ticks;
            }
            return r;
        }

        // Le plus haut compteur du Suivi pendant un appel (le moteur le remet à zéro pour la mise en place).
        static long Maximum(Suivi s, Action faire)
        {
            long max = 0;
            bool fini = false;
            var t = new Thread(() => { while (!Volatile.Read(ref fini)) { max = Math.Max(max, s.OctetsFaits); Thread.Sleep(1); } }) { IsBackground = true };
            t.Start();
            try { faire(); }
            finally { Volatile.Write(ref fini, true); t.Join(); }
            return Math.Max(max, s.OctetsFaits);
        }

        static byte[] Lien(string adresse, out string hoteFinal, out int statut)
        {
            var req = (HttpWebRequest)WebRequest.Create(adresse);
            req.AllowAutoRedirect = true;
            req.UserAgent = "HNH-Launcher-essai/" + Appli.VersionTexte;
            req.Timeout = 60000;
            req.ReadWriteTimeout = 60000;
            using (var r = (HttpWebResponse)req.GetResponse())
            using (var m = new MemoryStream())
            {
                r.GetResponseStream().CopyTo(m);
                hoteFinal = r.ResponseUri.Host;
                statut = (int)r.StatusCode;
                return m.ToArray();
            }
        }

        public static int LancerReel(string d, Arguments a)
        {
            cr = new CompteRendu(Path.Combine(d, "essai-github-reel-resultat.txt"), "ESSAI-GITHUB-REEL");
            var chrono = Stopwatch.StartNew();
            Signatures.ClesEssai = null;
            Http.BoucleLocale = false;
            string depot = DepotGitHub.DepotParDefaut, nomDepot = depot.Substring(depot.IndexOf('/') + 1);
            string anciennes = a.Valeur("anciennes"), exe160 = a.Valeur("exe-160"), pair = a.Valeur("pair-152"), exe152 = a.Valeur("exe-152");
            cr.Ecrire("Essai sur le vrai GitHub (lecture seule, sans compte ni jeton), moteur de " + Appli.Nom + " " + Appli.VersionTexte + " ; dépôt <compte>/" + nomDepot + " ; dans " + d);
            try
            {
                Titre("0. Le PC d'essai : une ancienne publication posée comme sur un PC en 1.5.x, puis son launcher 1.5.2");
                string vieille = Directory.GetDirectories(anciennes).Select(Path.GetFileName).Where(n => ManifestePublication.VersionLisible(n) && File.Exists(Path.Combine(anciennes, n, ManifestePublication.NomFichier))).OrderBy(n => n, StringComparer.Ordinal).LastOrDefault();
                if (vieille == null) { Verif("une ancienne publication est là", false, anciennes); return Fin(chrono); }
                string copie = Path.Combine(d, "publications-anciennes");
                CopierDossier(Path.Combine(anciennes, vieille), Path.Combine(copie, vieille));
                string pc = Path.Combine(d, "pc-15x");
                if (Directory.Exists(pc)) Directory.Delete(pc, true);
                PoserJeu(pc);
                int cp = -1;
                string tp = "";
                if (pair.Length > 0 && File.Exists(pair))
                {
                    string res = Path.Combine(d, "pair-ancienne.txt");
                    tp = LancerPair(pair, "--client-maj-essai --dossier \"" + Path.Combine(d, Essais160.Marque + "-pair") + "\" --racine \"" + pc + "\" --depot-dossier \"" + copie + "\" --resultat \"" + res + "\"", res, out cp);
                }
                else tp = MajDepot.MettreAJour(pc, new DepotDossier(copie), false, new Suivi(), CancellationToken.None).Message;
                PublicationLocale avant = MajDepot.Installee(pc);
                Verif(vieille + " posée par le code de " + (cp >= 0 ? "la 1.5.2" : "cet arbre") + ", conforme", avant != null && avant.M.Version == vieille && Ecarts(pc, avant.M) == "conforme", tp);
                if (avant == null) return Fin(chrono);
                if (exe152.Length > 0 && File.Exists(exe152)) File.Copy(exe152, P(pc, Appli.NomExe), true);
                Note("launcher de ce PC : " + (File.Exists(P(pc, Appli.NomExe)) ? Installation.VersionExe(P(pc, Appli.NomExe)) : "aucun") + " ; pas de outil\\gh : " + !Directory.Exists(P(pc, "outil/gh")));

                Titre("7. Le lien d'invitation : releases/latest/download/HNH.Launcher.exe, puis ce launcher posé à la place du 1.5.2");
                string hote;
                int st;
                var swl = Stopwatch.StartNew();
                byte[] l = Lien("https://github.com/" + depot + "/releases/latest/download/HNH.Launcher.exe", out hote, out st);
                double tl = swl.Elapsed.TotalSeconds;
                string shaLien = Hachage.Octets(l), sha160 = exe160.Length > 0 && File.Exists(exe160) ? Sha(exe160) : "";
                File.WriteAllBytes(P(pc, Appli.NomExe), l);
                string vLien = Installation.VersionExe(P(pc, Appli.NomExe));
                // (1.6.1) Le lien donne le dernier launcher publié (la 1.6.0 tant que la 1.6.1 n'est pas en ligne) : sa version et son
                // SHA-256 sont notés ; il n'est plus comparé à cet arbre, compilé en 1.6.0 pour le moteur seulement.
                Verif("le lien donne le dernier launcher publié (" + vLien + ")", st == 200 && vLien.Length > 0,
                    l.Length + " octets en " + tl.ToString("0.0", Texte.Inv) + " s, servi par " + hote + ", version " + vLien + ", SHA-256 " + shaLien);

                var bouton = BoutonReel(pc);
                Titre("1. Trouver la nouvelle publication en 5 s au plus");
                var sw = Stopwatch.StartNew();
                EtatBuild v = Rejouer(() => bouton.Verifier(CancellationToken.None), Occ);
                double tv = sw.Elapsed.TotalSeconds;
                Verif("« Mettre à jour le build » : " + v.VersionPubliee + " trouvée, en 5 s au plus", v.Etape == EtapeBuild.MiseAJourDisponible && string.CompareOrdinal(v.VersionPubliee, vieille) > 0 && tv <= 5.0,
                    tv.ToString("0.00", Texte.Inv) + " s ; " + v + " ; à faire : " + v.ContenusAFaire + " contenu(s), " + v.OctetsAFaire + " octets ; " + v.Detail);

                Titre("2 à 4. Télécharger seulement ce qui a changé ; signature et SHA-256 ; tout mettre en place");
                var suivi = new Suivi();
                Dictionary<string, string> posesAvant = Poses(pc);
                sw.Restart();
                EtatBuild x = null;
                long vus = Maximum(suivi, () => { x = Rejouer(() => bouton.Executer(suivi, CancellationToken.None), Occ); });
                double tx = sw.Elapsed.TotalSeconds;
                Dictionary<string, string> posesApres = Poses(pc);
                List<string> bouges = posesApres.Where(k => { string o; return !posesAvant.TryGetValue(k.Key, out o) || o != k.Value; }).Select(k => k.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
                PublicationLocale apres = MajDepot.Installee(pc);
                ManifestePublication m3 = apres != null ? apres.M : null;
                var locaux = new HashSet<string>(avant.M.Fichiers.Select(f => f.Sha256));
                List<FichierPublie> changes = m3 == null ? new List<FichierPublie>() : m3.Fichiers.Where(f => !f.EstLauncher && !locaux.Contains(f.Sha256)).GroupBy(f => f.Sha256).Select(k => k.First()).ToList();
                long attendu = changes.Sum(f => f.Taille);
                Verif("mise à jour faite : " + (m3 != null ? m3.Version : "rien") + " en place", x.Etape == EtapeBuild.AJour && m3 != null && m3.Version == v.VersionPubliee, x + " ; " + tx.ToString("0.0", Texte.Inv) + " s");
                var cheminsChanges = new HashSet<string>(m3 == null ? new string[0] : m3.Fichiers.Where(f => { FichierPublie o = avant.M.Chercher(f.Chemin); return !f.EstLauncher && (o == null || o.Sha256 != f.Sha256); }).Select(f => f.Chemin), StringComparer.OrdinalIgnoreCase);
                Verif("seuls les contenus changés : " + changes.Count + " contenu(s), " + attendu + " octets ; seuls leurs fichiers ont bougé dans l'installation", v.ContenusAFaire == changes.Count && v.OctetsAFaire == attendu && vus <= attendu && new HashSet<string>(bouges, StringComparer.OrdinalIgnoreCase).SetEquals(cheminsChanges),
                    "annoncé : " + v.ContenusAFaire + " contenu(s), " + v.OctetsAFaire + " octets ; compteur de téléchargement vu au plus haut : " + vus + " octets ; en " + tx.ToString("0.0", Texte.Inv) + " s ; fichiers qui ont bougé : " + string.Join(", ", bouges));
                string sig = apres != null ? Signatures.Verifier(apres.Manifeste, apres.Signature, Signatures.ClesDeConfiance()) : "pas de publication";
                Verif("signature de la publication en place : bonne (relue ici)", sig == null, sig ?? "bonne");
                string ecarts = m3 != null ? Ecarts(pc, m3) : "?";
                FichierPublie fl = m3 != null ? m3.Chercher(Appli.NomExe) : null;
                Verif("chaque fichier en place a le SHA-256 du manifeste (" + (m3 != null ? m3.Fichiers.Count : 0) + " fichiers, le launcher compris)", ecarts == "conforme" && fl != null && Sha(P(pc, Appli.NomExe)) == fl.Sha256, ecarts + (fl != null ? " ; launcher " + fl.Sha256.Substring(0, 8) + "…" : " ; pas de launcher dans la publication"));
                Verif("le jeu n'a pas bougé ; pas de outil\\gh créé", File.Exists(P(pc, "jeu/" + InstallJeu.NomConfig)) && !Directory.Exists(P(pc, "outil/gh")));

                Titre("5. Revenir à la version précédente, sur demande");
                sw.Restart();
                EtatBuild r = Rejouer(() => bouton.RevenirEnArriere(CancellationToken.None), Occ);
                PublicationLocale retour = MajDepot.Installee(pc);
                Verif("retour à " + vieille + ", conforme", retour != null && retour.M.Version == vieille && Ecarts(pc, avant.M) == "conforme", r + " ; " + sw.Elapsed.TotalSeconds.ToString("0.0", Texte.Inv) + " s");

                Titre("6. « Vérifier les fichiers » : à nouveau la dernière version, puis un fichier abîmé exprès est repris");
                var s2 = new Suivi();
                sw.Restart();
                EtatBuild x2 = Rejouer(() => bouton.Executer(s2, CancellationToken.None), Occ);
                Verif("de nouveau " + v.VersionPubliee + ", conforme", x2.Etape == EtapeBuild.AJour && m3 != null && Ecarts(pc, m3) == "conforme", x2 + " ; " + s2.OctetsFaits + " octets téléchargés en " + sw.Elapsed.TotalSeconds.ToString("0.0", Texte.Inv) + " s");
                FichierPublie petit = m3 != null ? m3.Fichiers.Where(f => !f.EstLauncher && !f.EstDuPartage && !f.EstOfficiel && f.Taille > 0).OrderBy(f => f.Taille).FirstOrDefault() : null;
                if (petit != null)
                {
                    string f = P(pc, petit.Chemin);
                    byte[] o = File.ReadAllBytes(f);
                    o[o.Length / 2] ^= 0x5A;
                    File.WriteAllBytes(f, o);
                    var s3 = new Suivi();
                    sw.Restart();
                    EtatBuild vf = Rejouer(() => bouton.VerifierFichiers(s3, CancellationToken.None), Occ);
                    Verif("le fichier abîmé (" + petit.Chemin + ", " + petit.Taille + " octets) est vu et repris ; tout est conforme", vf.Etape == EtapeBuild.AJour && Ecarts(pc, m3) == "conforme",
                        vf + " ; " + s3.OctetsFaits + " octets téléchargés en " + sw.Elapsed.TotalSeconds.ToString("0.0", Texte.Inv) + " s");
                }
                // Un fichier « partage » (tiré du jeu, jamais sur GitHub, décision I) abîmé : ce que dit « Vérifier les fichiers ».
                FichierPublie tire = m3 != null ? m3.Fichiers.Where(f => f.EstDuPartage && f.Taille > 0).OrderBy(f => f.Taille).FirstOrDefault() : null;
                if (tire != null)
                {
                    string f = P(pc, tire.Chemin);
                    byte[] sain = File.ReadAllBytes(f), o = (byte[])sain.Clone();
                    o[o.Length / 2] ^= 0x5A;
                    File.WriteAllBytes(f, o);
                    EtatBuild vp = Rejouer(() => bouton.VerifierFichiers(new Suivi(), CancellationToken.None), Occ);
                    bool encoreAbime = File.Exists(f) && Sha(f) != tire.Sha256;
                    Note("OBSERVATION : un fichier « partage » abîmé exprès (" + tire.Chemin + ") : « Vérifier les fichiers » dit « " + vp + " » ; le fichier est " + (!File.Exists(f) ? "retiré" : encoreAbime ? "laissé abîmé" : "réparé") + " (" + m3.Fichiers.Count(k => k.EstDuPartage) + " fichiers « partage » dans la publication)");
                    File.WriteAllBytes(f, sain);
                }
                sw.Restart();
                EtatBuild vf2 = Rejouer(() => bouton.VerifierFichiers(new Suivi(), CancellationToken.None), Occ);
                Verif("« Vérifier les fichiers » sur une installation saine : à jour, rien à télécharger", vf2.Etape == EtapeBuild.AJour, vf2 + " ; " + sw.Elapsed.TotalSeconds.ToString("0.0", Texte.Inv) + " s");

                // (1.6.1) Un PC neuf : rien d'installé, le jeu là. « Télécharger le build » (BuildPourPcNeuf) : les contenus « depot »
                // de la release, les runtimes de tiers de leurs serveurs officiels ; le runtime Visual C++ contrôlé s'il est dans la
                // publication (« depot » depuis la règle 33 ; « partage » dans une publication d'avant).
                Titre("8. PC neuf (1.6.1) : tout sauf le jeu, depuis GitHub et les serveurs officiels");
                string neuf = Path.Combine(d, "pc-neuf");
                if (Directory.Exists(neuf)) Directory.Delete(neuf, true);
                PoserJeu(neuf);
                var tn = new TelechargementBuild(new OptionsBuild { Racine = neuf, BuildPourPcNeuf = true, JeuEnCours = () => false, LireJeton = () => null, OublierJeton = () => { } });
                var sn = new Suivi();
                sw.Restart();
                EtatBuild en = Rejouer(() => tn.Executer(sn, CancellationToken.None), Occ);
                double tn1 = sw.Elapsed.TotalSeconds;
                PublicationLocale pn = MajDepot.Installee(neuf);
                if (pn == null) Verif("PC neuf : une publication installée", false, en.ToString());
                else
                {
                    int depots = 0, depotsBons = 0, officiels = 0, officielsBons = 0, partages = 0;
                    foreach (FichierPublie f in pn.M.Fichiers)
                    {
                        string pf = P(neuf, f.Chemin);
                        bool bon = File.Exists(pf) && Sha(pf) == f.Sha256;
                        if (f.EstDuPartage) partages++;
                        else if (f.EstOfficiel) { officiels++; if (bon) officielsBons++; }
                        else { depots++; if (bon) depotsBons++; }
                    }
                    Verif("PC neuf : " + pn.M.Version + " installée ; les « depot » viennent de GitHub et les « officiel » de leurs serveurs, tous conformes (SHA-256 relus)",
                        en.VersionInstallee == pn.M.Version && depotsBons == depots && officielsBons == officiels && depots > 0,
                        depotsBons + "/" + depots + " « depot », " + officielsBons + "/" + officiels + " « officiel », " + partages + " « partage » (pas de GitHub) ; "
                        + Texte.Taille(sn.OctetsFaits) + " reçus en " + tn1.ToString("0.0", Texte.Inv) + " s ; " + en);
                    var vc = pn.M.Fichiers.Where(f => Classement.EstRuntimeVc(Path.GetFileName(f.Chemin))).ToList();
                    if (vc.Count > 0 && vc.All(f => !f.EstDuPartage))
                        Verif("runtime Visual C++ à côté de vodka.exe, venu de GitHub, conforme (SHA-256 du manifeste)",
                            vc.All(f => File.Exists(P(neuf, f.Chemin)) && Sha(P(neuf, f.Chemin)) == f.Sha256),
                            string.Join(", ", vc.Select(f => Path.GetFileName(f.Chemin) + " : " + (Authenticode.Signataire(P(neuf, f.Chemin)) ?? "sans signature"))));
                    else Note("runtime Visual C++ : « partage » dans la publication en ligne (" + pn.M.Version + ", d'avant la règle 33) : il viendra de GitHub avec la publication de la 1.6.1");
                }
            }
            catch (Exception e) when (e is IOException || e is WebException || e is UnauthorizedAccessException || e is InvalidOperationException)
            {
                Verif("l'essai va jusqu'au bout", false, e.GetType().Name + " : " + e.Message);
            }
            return Fin(chrono);
        }
#endif

        // ---------- A. Le faux GitHub lui-même : s'il se trompe, les essais du moteur ne prouvent rien ----------

        static void EssayerLeFaux(GitHubSimule g, GitHubSimule.Release r1, string dossierV1, string shaGros, long tailleGros)
        {
            Titre("A. Le faux GitHub lui-même (un client HTTP simple)");
            string racine = g.Web + "/" + GitHubSimule.Depot;
            Brut x = Demander(racine + "/releases/latest/download/" + ManifestePublication.NomFichier);
            string loc = x.Entete("Location") ?? "";
            Verif("public : releases/latest/download/<nom> redirige (302) vers releases/download/<étiquette>/<nom>", x.Statut == 302 && loc == racine + "/releases/download/" + r1.Etiquette + "/" + ManifestePublication.NomFichier, x.Statut + " " + loc);
            Brut y = Demander(loc);
            string signee = y.Entete("Location") ?? "";
            Verif("public : releases/download/<étiquette>/<nom> redirige vers une adresse signée du stockage (autre port)", y.Statut == 302 && signee.StartsWith(g.Stockage + "/releases-essai/", StringComparison.Ordinal) && signee.Contains("sig="), y.Statut + " " + signee);
            Brut z = Demander(signee);
            byte[] attendu = File.ReadAllBytes(Path.Combine(dossierV1, ManifestePublication.NomFichier));
            Verif("stockage : le manifeste arrive tel quel (200)", z.Statut == 200 && z.Corps.SequenceEqual(attendu), z.Statut + ", " + z.Corps.Length + " octets");
            GitHubSimule.Actif gros = r1.Chercher(shaGros);
            string adresseGros = Demander(racine + "/releases/download/" + r1.Etiquette + "/" + shaGros).Entete("Location");
            long debut = tailleGros - 1000;
            Brut w = Demander(adresseGros, "GET", debut.ToString(CultureInfo.InvariantCulture));
            byte[] fin = new byte[1000];
            using (var f = File.OpenRead(gros.Fichier)) { f.Seek(debut, SeekOrigin.Begin); f.Read(fin, 0, 1000); }
            Verif("stockage : Range bytes=N- donne 206, Content-Range juste et la fin du fichier", w.Statut == 206 && w.Entete("Content-Range") == "bytes " + debut + "-" + (tailleGros - 1) + "/" + tailleGros && w.Corps.SequenceEqual(fin), w.Statut + " " + w.Entete("Content-Range"));
            Brut hors = Demander(adresseGros, "GET", tailleGros.ToString(CultureInfo.InvariantCulture));
            Verif("stockage : Range au-delà de la fin : 416", hors.Statut == 416, hors.Statut.ToString());
            Brut avecJeton = Demander(adresseGros, "GET", null, "Bearer ghu_ne_doit_jamais_venir_ici");
            Verif("stockage : une demande avec Authorization est refusée (400) et notée", avecJeton.Statut == 400 && g.Demandes(q => q.Ecoute == "stockage" && q.Autorisation != null).Count == 1, avecJeton.Statut.ToString());
            int exp = g.ExpirationS;
            g.ExpirationS = -5;
            string perimee = Demander(racine + "/releases/download/" + r1.Etiquette + "/" + shaGros).Entete("Location");
            g.ExpirationS = exp;
            Brut vieille = Demander(perimee);
            Brut fausse = Demander(adresseGros.Replace("sig=", "sig=0"));
            Verif("stockage : adresse signée expirée, ou signature fausse : 403", vieille.Statut == 403 && fausse.Statut == 403, vieille.Statut + " / " + fausse.Statut);
            g.CouperA(shaGros, tailleGros / 3);
            Brut coupe = Demander(adresseGros);
            Verif("coupure : le client reçoit exactement les octets avant la coupure, puis une erreur ou une fin avant Content-Length", coupe.Corps.Length == tailleGros / 3 && (coupe.Erreur != null || coupe.Entete("Content-Length") == tailleGros.ToString(CultureInfo.InvariantCulture)),
                coupe.Corps.Length + " octets sur " + tailleGros + " ; " + (coupe.Erreur ?? "fin de la connexion, Content-Length " + coupe.Entete("Content-Length")));
            g.AbimerUneFois(shaGros);
            Brut abime = Demander(adresseGros);
            byte[] vrai = File.ReadAllBytes(gros.Fichier);
            int differents = 0;
            if (abime.Corps.Length == vrai.Length) for (int i = 0; i < vrai.Length; i++) if (vrai[i] != abime.Corps[i]) differents++;
            Brut bon = Demander(adresseGros);
            Verif("fichier abîmé une fois : un seul octet change (au milieu), l'envoi suivant est bon", abime.Corps.Length == vrai.Length && differents == 1 && bon.Corps.SequenceEqual(vrai), differents + " octet(s) différent(s)");
            vrai = null;
            GC.Collect();

            g.Public = false;
            Brut prive1 = Demander(racine + "/releases/latest/download/" + ManifestePublication.NomFichier);
            Brut prive2 = Demander(racine + "/releases/latest");
            Brut prive3 = Demander(g.Api + "/repos/" + GitHubSimule.Depot + "/releases/latest", "GET", null, null, "application/vnd.github+json");
            Verif("privé : sans compte, le site et l'API répondent 404", prive1.Statut == 404 && prive2.Statut == 404 && prive3.Statut == 404, prive1.Statut + "/" + prive2.Statut + "/" + prive3.Statut);
            g.JetonValide = "ghu_essai_" + new string('a', 36);
            Brut api = Demander(g.Api + "/repos/" + GitHubSimule.Depot + "/releases/latest", "GET", null, "Bearer " + g.JetonValide, "application/vnd.github+json");
            object rel;
            bool lu = Json.Essayer(Encoding.UTF8.GetString(api.Corps), out rel);
            List<object> actifs = lu ? Json.Liste(rel, "assets") : null;
            Verif("privé : l'API avec le bon jeton donne la release et ses actifs", api.Statut == 200 && lu && Json.Txt(rel, "tag_name") == r1.Etiquette && actifs != null && actifs.Count == r1.Actifs.Count, api.Statut + " ; " + (actifs != null ? actifs.Count : 0) + " actifs");
            Brut actif = Demander(g.Api + "/repos/" + GitHubSimule.Depot + "/releases/assets/" + gros.Id, "GET", null, "Bearer " + g.JetonValide, "application/octet-stream");
            Verif("privé : l'actif par l'API (Accept octet-stream) redirige vers le stockage", actif.Statut == 302 && (actif.Entete("Location") ?? "").StartsWith(g.Stockage, StringComparison.Ordinal), actif.Statut + " " + actif.Entete("Location"));
            Brut faux = Demander(g.Api + "/repos/" + GitHubSimule.Depot + "/releases/latest", "GET", null, "Bearer ghu_autre_" + new string('b', 36), "application/vnd.github+json");
            g.PasInvite = true;
            Brut pasInvite = Demander(g.Api + "/repos/" + GitHubSimule.Depot + "/releases/latest", "GET", null, "Bearer " + g.JetonValide, "application/vnd.github+json");
            g.PasInvite = false;
            Verif("privé : mauvais jeton 401, compte sans accès 404", faux.Statut == 401 && pasInvite.Statut == 404, faux.Statut + " / " + pasInvite.Statut);
            g.Public = true;
            g.JetonValide = null;

            g.LimiteStatut = 403;
            g.ResetEpoch = (long)(DateTime.UtcNow.AddMinutes(10) - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            Brut lim1 = Demander(g.Api + "/repos/" + GitHubSimule.Depot + "/releases/latest");
            g.LimiteStatut = 429;
            g.ResetEpoch = 0;
            g.RetryAfterS = 120;
            Brut lim2 = Demander(g.Api + "/repos/" + GitHubSimule.Depot + "/releases/latest");
            g.LimiteStatut = 0;
            g.RetryAfterS = 0;
            Verif("limite : 403 avec X-RateLimit-Remaining: 0 et X-RateLimit-Reset ; 429 avec Retry-After", lim1.Statut == 403 && lim1.Entete("X-RateLimit-Remaining") == "0" && lim1.Entete("X-RateLimit-Reset") != null
                && lim2.Statut == 429 && lim2.Entete("Retry-After") == "120", lim1.Statut + " / " + lim2.Statut);
            g.Panne = 503;
            Brut panne = Demander(racine + "/releases/latest/download/" + ManifestePublication.NomFichier);
            g.Panne = 0;
            g.Muet = true;
            var sw = Stopwatch.StartNew();
            Brut muet = Demander(racine + "/releases/latest/download/" + ManifestePublication.NomFichier, "GET", null, null, null, null, 1000);
            double tMuet = sw.Elapsed.TotalSeconds;
            g.Muet = false;
            sw.Restart();
            Brut ferme = Demander("http://127.0.0.1:" + PortFerme() + "/x");
            double tFerme = sw.Elapsed.TotalSeconds;
            Verif("panne 503 ; serveur muet (délai du client, 1 s) ; port fermé (refus immédiat)", panne.Statut == 503 && muet.Statut == -1 && tMuet < 3 && ferme.Statut == -1 && tFerme < 3,
                panne.Statut + " ; muet " + tMuet.ToString("0.0", Texte.Inv) + " s (" + muet.Erreur + ") ; fermé " + tFerme.ToString("0.00", Texte.Inv) + " s");
            g.ReponsesJeton("pending", "slow_down", "expired", "denied", "ok");
            g.JetonAccorde = "ghu_essai_" + new string('c', 36);
            Brut code = Demander(g.Web + "/login/device/code", "POST", null, null, "application/json", Encoding.ASCII.GetBytes(Formulaire("client_id", g.ClientId)));
            object oc;
            Json.Essayer(Encoding.UTF8.GetString(code.Corps), out oc);
            string dc = Json.Txt(oc, "device_code", "") ?? "";
            var rep = new List<string>();
            for (int i = 0; i < 5; i++)
            {
                Brut j = Demander(g.Web + "/login/oauth/access_token", "POST", null, null, "application/json", Encoding.ASCII.GetBytes(Formulaire("client_id", g.ClientId, "device_code", dc, "grant_type", "urn:ietf:params:oauth:grant-type:device_code")));
                object oj;
                Json.Essayer(Encoding.UTF8.GetString(j.Corps), out oj);
                rep.Add(Json.Txt(oj, "error", null) ?? (Json.Txt(oj, "access_token", "") == g.JetonAccorde ? "jeton" : "?"));
            }
            Verif("connexion par code : un code (WDJB-MJHT, page /login/device), puis les réponses prévues dans l'ordre", code.Statut == 200 && Json.Txt(oc, "user_code") == g.CodeUtilisateur && (Json.Txt(oc, "verification_uri") ?? "").EndsWith("/login/device", StringComparison.Ordinal)
                && string.Join(",", rep) == "authorization_pending,slow_down,expired_token,access_denied,jeton", string.Join(",", rep));
            g.Effacer();
        }

#if HNH_AVEC_DEPOT_GITHUB
        // ---------- B. Le moteur de T1 (DepotGitHub, Http, ConnexionGitHub, JetonGitHub) contre le faux GitHub ----------

        static DepotGitHub Depot(GitHubSimule g, Func<string> jeton = null, Action oublier = null, int budgetMs = 0, int delaiMs = 0)
        {
            var dep = new DepotGitHub(GitHubSimule.Depot, new AdressesGitHub { Web = g.Web, Api = g.Api }, jeton ?? (() => null), oublier ?? (() => { }));
            if (budgetMs > 0) dep.BudgetMs = budgetMs;
            if (delaiMs > 0) dep.DelaiMs = delaiMs;
            return dep;
        }

        static string Ecarts(string racine, ManifestePublication m)
        {
            var l = new List<string>();
            foreach (FichierPublie f in m.Fichiers)
            {
                string loc = P(racine, f.Chemin);
                if (f.EstLauncher) continue;   // (le launcher se met en place par lui-même, à part)
                if (!File.Exists(loc)) { l.Add("absent : " + f.Chemin); continue; }
                if (new FileInfo(loc).Length != f.Taille || Sha(loc) != f.Sha256) l.Add("différent : " + f.Chemin);
            }
            return l.Count == 0 ? "conforme" : string.Join(" ; ", l.Take(4));
        }

        static string Etat(string racine)
        {
            if (!Directory.Exists(racine)) return "";
            var sb = new StringBuilder();
            string r = Chemins.Propre(racine);
            foreach (string f in Directory.GetFiles(r, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                string rel = f.Substring(r.Length + 1).Replace('\\', '/');
                if (rel.StartsWith("maj-hnh/", StringComparison.OrdinalIgnoreCase)) continue;
                var i = new FileInfo(f);
                sb.Append(rel).Append('|').Append(i.Length).Append('|').Append(i.LastWriteTimeUtc.Ticks).Append('\n');
            }
            return sb.ToString();
        }

        static string Contient(string dossier, string texte)
        {
            if (!Directory.Exists(dossier)) return null;
            foreach (string f in Directory.GetFiles(dossier, "*", SearchOption.AllDirectories))
            {
                try
                {
                    // (Un jeton ne peut être que dans un texte : journal, réglages, JSON. Les gros fichiers d'essai sont au hasard.)
                    if (new FileInfo(f).Length > 8 * Mo) continue;
                    byte[] o = File.ReadAllBytes(f);
                    if (Encoding.UTF8.GetString(o).Contains(texte) || Encoding.Unicode.GetString(o).Contains(texte)) return f;
                }
                catch (IOException) { }
            }
            return null;
        }

        static void MoteurDepot(string d, GitHubSimule g, string pubs, ManifestePublication m1, ManifestePublication m2, string shaGros, string shaPetit, long tailleGros)
        {
            Http.BoucleLocale = true;
            Func<GitHubSimule.Demande, bool> api = x => x.Ecoute == "api", stock = x => x.Ecoute == "stockage";

            // B0. Les adresses refusées (fonction pure : rien ne part sur le réseau).
            Titre("B0. Les adresses que le launcher refuse (sans rien demander au réseau)");
            var refusees = new[] { "https://example.org/x", "http://192.0.2.10/x", "https://github.com:8443/x", "https://utilisateur@github.com/x", "https://evilgithub.com/x", "ftp://github.com/x", "http://github.com/x" };
            var permises = new[] { "https://github.com/x", "https://api.github.com/x", "https://objects.githubusercontent.com/x", "https://api.nuget.org/v3/x", g.Web + "/x" };
            string mal = string.Join(", ", refusees.Where(u => Http.Refus(new Uri(u)) == null)) + string.Join(", ", permises.Where(u => Http.Refus(new Uri(u)) != null));
            Verif("hors de GitHub et NuGet, un autre port, des identifiants, http hors de la boucle locale : refusés ; GitHub, son stockage, NuGet et le faux GitHub (essai) : permis", mal.Length == 0, mal.Length == 0 ? refusees.Length + " refusées, " + permises.Length + " permises" : "à revoir : " + mal);
            Http.BoucleLocale = false;
            bool boucleFermee = Http.Refus(new Uri(g.Web + "/x")) != null;
            Http.BoucleLocale = true;
            Verif("hors essai, http://127.0.0.1 est refusé aussi (interrupteur BoucleLocale)", boucleFermee);

            // B1. Public.
            Titre("B1. Dépôt public : sans compte, sans aucune demande à l'API");
            g.Effacer();
            DepotGitHub dep = Depot(g);
            PublicationDistante pd = null;
            string err = null;
            try { pd = dep.Derniere(CancellationToken.None); } catch (Exception e) { err = e.Message; }
            Verif("la dernière publication est lue (manifeste et signature)", pd != null && pd.Nom == V1 && pd.Manifeste != null && pd.Signature != null, err ?? (pd.Nom + ", " + pd.Manifeste.Length + " octets"));
            Verif("diagnostic « Public », aucune demande à l'API", dep.Diagnostic == DiagnosticGitHub.Public && g.Demandes(api).Count == 0 && dep.DemandesApi == 0, dep.Diagnostic + " ; API : " + g.Demandes(api).Count);
            List<GitHubSimule.Demande> vues = g.Demandes();
            Verif("chaque demande dit « HNH-Launcher/<version> » et aucune ne porte d'Authorization", vues.Count > 0 && vues.All(x => (x.Agent ?? "").StartsWith("HNH-Launcher/", StringComparison.Ordinal) && x.Autorisation == null), vues.Count + " demandes ; agent « " + vues.Select(x => x.Agent).FirstOrDefault() + " »");
            string pc1 = Path.Combine(d, "pc-public");
            g.Effacer();
            ResultatMaj rm = Rejouer(() => MajDepot.MettreAJour(pc1, Depot(g), false, new Suivi(), CancellationToken.None), OccM);
            Verif("installation par le dépôt public : v1 en place, conforme", rm.Etat == EtatMaj.Installee && Ecarts(pc1, m1) == "conforme", rm.Etat + " : " + rm.Message);
            Verif("toujours aucune demande à l'API ; le stockage n'a vu aucun en-tête Authorization", g.Demandes(api).Count == 0 && g.Demandes(x => stock(x) && x.Autorisation != null).Count == 0, g.Demandes(stock).Count + " demandes au stockage");
            int contenus = m1.Fichiers.Select(f => f.Sha256).Distinct().Count();   // (le launcher compris : il attend sa propre mise à jour)
            int vusContenus = g.Demandes(x => stock(x) && x.Actif != null && x.Actif.Length == 64).Select(x => x.Actif).Distinct().Count();
            Verif("chaque contenu demandé une seule fois", vusContenus == contenus && g.Demandes(x => stock(x) && x.Actif != null && x.Actif.Length == 64).Count == contenus, vusContenus + " contenus pour " + contenus + " attendus");

            // B2. Coupures, à 30 % puis à 70 % du gros contenu.
            Titre("B2. Coupure au milieu d'un contenu (30 %, puis 70 %), puis reprise");
            string pc2 = Path.Combine(d, "pc-coupure");
            g.Effacer();
            long c30 = tailleGros * 3 / 10, c70 = tailleGros * 7 / 10;
            g.CouperA(shaGros, c30, c70);
            var essais = new List<ResultatMaj>();
            for (int i = 0; i < 4; i++)
            {
                ResultatMaj ri = Rejouer(() => MajDepot.MettreAJour(pc2, Depot(g), false, new Suivi(), CancellationToken.None), OccM);
                essais.Add(ri);
                if (ri.Etat == EtatMaj.Installee) break;
            }
            List<GitHubSimule.Demande> dGros = g.Demandes(x => stock(x) && x.Actif == shaGros);
            Note("demandes du gros contenu : " + string.Join(" ; ", dGros.Select(x => (x.Plage ?? "depuis 0") + " -> " + x.Envoyes + " o" + (x.Coupee ? " (coupée)" : ""))));
            Note("appels : " + string.Join(" | ", essais.Select(x => x.Etat + " : " + x.Message)));
            Verif("après les coupures, v1 finit en place et conforme", essais.Last().Etat == EtatMaj.Installee && Ecarts(pc2, m1) == "conforme", essais.Count + " appel(s)");
            long servi = g.OctetsServis(shaGros);
            // (Ce chemin-ci, MajDepot.Telecharger, est celui de la 1.5.x : Copie.Copier reprend au multiple de 64 Mio
            // d'avant la coupure. Celui du bouton « Télécharger le build » (TelechargementBuild, partie C) reprend à
            // l'octet près : c'est là que le plan A.2 est contrôlé strictement.)
            Verif("ancien chemin (MajDepot) : chaque reprise repart par Range, au plus 64 Mio avant la coupure (mesuré)", dGros.Count == 3 && Debut(dGros[1].Plage) > c30 - 64 * Mo && Debut(dGros[1].Plage) <= c30 && Debut(dGros[2].Plage) > c70 - 64 * Mo && Debut(dGros[2].Plage) <= c70,
                "reprises à " + string.Join(", ", dGros.Skip(1).Select(x => Debut(x.Plage).ToString("N0", Texte.Fr))) + " pour des coupures à " + c30.ToString("N0", Texte.Fr) + " et " + c70.ToString("N0", Texte.Fr)
                + " ; " + Texte.Taille(servi - tailleGros) + " envoyés en plus du contenu");

            // B3. Un contenu abîmé.
            Titre("B3. Un contenu arrive abîmé : seul ce contenu est redemandé");
            string pc3 = Path.Combine(d, "pc-abime");
            g.Effacer();
            g.AbimerUneFois(shaPetit);
            ResultatMaj ra = Rejouer(() => MajDepot.MettreAJour(pc3, Depot(g), false, new Suivi(), CancellationToken.None), OccM);
            int petit = g.Demandes(x => stock(x) && x.Actif == shaPetit).Count, autres = g.Demandes(x => stock(x) && x.Actif != null && x.Actif.Length == 64 && x.Actif != shaPetit).Count;
            Verif("le contenu abîmé est redemandé (2 fois), les autres une seule fois ; v1 conforme", ra.Etat == EtatMaj.Installee && petit == 2 && autres == contenus - 1 && Ecarts(pc3, m1) == "conforme", ra.Etat + " ; " + petit + " demande(s) du contenu abîmé, " + autres + " des autres");

            // B3 bis. SHA-256 faux à chaque fois.
            Titre("B3 bis. Un contenu faux à chaque fois (SHA-256 jamais bon) : refusé, rien n'est installé");
            string pcF = Path.Combine(d, "pc-sha-faux");
            g.Effacer();
            g.Abimer(shaPetit, 1000);
            ResultatMaj rf = Rejouer(() => MajDepot.MettreAJour(pcF, Depot(g), false, new Suivi(), CancellationToken.None), OccM);
            g.Abimer(shaPetit, 0);
            int nFaux = g.Demandes(x => stock(x) && x.Actif == shaPetit).Count;
            Verif("refusé ; aucune version en place ; aucun fichier du build posé", rf.Etat != EtatMaj.Installee && MajDepot.Installee(pcF) == null && !File.Exists(P(pcF, "outil/vodka/donnees-essai.bin")) && !File.Exists(P(pcF, "outil/vodka/gros-essai.bin")),
                rf.Etat + " : " + rf.Message + " ; " + nFaux + " demande(s) du contenu faux");

            // B3 ter. La mise en place s'arrête au milieu.
            Titre("B3 ter. La mise en place s'arrête au milieu (panne simulée au 2e fichier) : retour arrière complet");
            g.ViderReleases();
            g.AjouterRelease(V1, Path.Combine(pubs, V1));
            g.AjouterRelease(V2, Path.Combine(pubs, V2));
            string avantPanne = Etat(pc1);
            ResultatMaj rpanne;
            MajDepot.PointDeControle = i => { if (i == 1) throw new IOException("panne d'essai pendant la mise en place"); };
            try { rpanne = Rejouer(() => MajDepot.MettreAJour(pc1, Depot(g), false, new Suivi(), CancellationToken.None), OccM); }
            finally { MajDepot.PointDeControle = null; }
            PublicationLocale apresPanne = MajDepot.Installee(pc1);
            Verif("arrêt, tout revient comme avant : v1 en place, mêmes fichiers (noms, tailles, dates)", rpanne.Etat != EtatMaj.Installee && apresPanne != null && apresPanne.M.Version == V1 && Etat(pc1) == avantPanne && Ecarts(pc1, m1) == "conforme",
                rpanne.Etat + " : " + rpanne.Message);
            ResultatMaj rApres = Rejouer(() => MajDepot.MettreAJour(pc1, Depot(g), false, new Suivi(), CancellationToken.None), OccM);
            Verif("la fois suivante, sans panne : v2 en place, conforme", rApres.Etat == EtatMaj.Installee && Ecarts(pc1, m2) == "conforme", rApres.Etat + " : " + rApres.Message);
            g.ViderReleases();
            g.AjouterRelease(V1, Path.Combine(pubs, V1));

            // B4. Signature fausse.
            Titre("B4. Une release signée par une autre clé : refusée avant tout téléchargement");
            g.ViderReleases();
            g.AjouterRelease(V3, Path.Combine(pubs, V3 + "-autre-cle"));
            g.Effacer();
            string avantB4 = Etat(pc1);   // (v2 depuis B3 ter)
            ResultatMaj rs = Rejouer(() => MajDepot.MettreAJour(pc1, Depot(g), false, new Suivi(), CancellationToken.None), OccM);
            Verif("refusée (signature), aucun contenu demandé, rien n'a changé dans l'installation", rs.Etat == EtatMaj.Refusee && g.Demandes(x => stock(x) && x.Actif != null && x.Actif.Length == 64).Count == 0 && Etat(pc1) == avantB4,
                rs.Etat + " : " + rs.Message);
            g.ViderReleases();
            g.AjouterRelease(V1, Path.Combine(pubs, V1));
            g.AjouterRelease(V2, Path.Combine(pubs, V2));

            // B5. Dépôt privé.
            Titre("B5. Dépôt privé : 404 sans compte, puis l'API avec un jeton d'essai ; la redirection ne porte pas le jeton");
            g.Public = false;
            g.Effacer();
            DepotGitHub sans = Depot(g);
            string e5 = null;
            try { sans.Derniere(CancellationToken.None); } catch (DepotInjoignable e) { e5 = e.Message; }
            List<GitHubSimule.Demande> api5 = g.Demandes(api).ToList();
            Verif("sans jeton : « connexion demandée » ; à l'API, une seule demande : GET /repos/<dépôt>, sans jeton (le 404 départagé)", e5 != null && sans.Diagnostic == DiagnosticGitHub.ConnexionDemandee && api5.Count == 1 && DemandeDepot(api5[0]),
                sans.Diagnostic + " : " + e5 + " ; " + DireApi(api5));
            string jeton = "ghu_essai_" + Texte.Hex(Protocole.Octets(20));
            g.JetonValide = jeton;
            g.Effacer();
            string pc5 = Path.Combine(d, "pc-prive");
            g.CouperA(shaGros, c30);
            g.ExpirationS = 1;   // (l'adresse signée ne vit qu'une seconde : elle doit être redemandée à chaque reprise)
            ResultatMaj rp1 = Rejouer(() => MajDepot.MettreAJour(pc5, Depot(g, () => jeton), false, new Suivi(), CancellationToken.None), OccM);
            Thread.Sleep(2000);
            ResultatMaj rp2 = Rejouer(() => MajDepot.MettreAJour(pc5, Depot(g, () => jeton), false, new Suivi(), CancellationToken.None), OccM);
            g.ExpirationS = 300;
            List<GitHubSimule.Demande> dApi = g.Demandes(api), dStock = g.Demandes(stock);
            Verif("avec le jeton : v2 installée par l'API, conforme (après une coupure)", rp2.Etat == EtatMaj.Installee && Ecarts(pc5, m2) == "conforme", rp1.Etat + " puis " + rp2.Etat + " : " + rp2.Message);
            Verif("l'API a reçu le jeton (Bearer) et X-GitHub-Api-Version ; le stockage, jamais", dApi.Count > 0 && dApi.All(x => x.Autorisation == "Bearer " + jeton && x.VersionApi == "2022-11-28") && dStock.All(x => x.Autorisation == null),
                dApi.Count + " demandes à l'API, " + dStock.Count + " au stockage");
            Verif("l'adresse signée est redemandée à chaque essai : aucune adresse expirée présentée au stockage", dStock.All(x => x.Statut != 403), dStock.Count(x => x.Statut == 403) + " refus pour expiration");
            Verif("le jeton n'est écrit nulle part dans le dossier d'essai (journal compris)", Contient(d, jeton) == null, Contient(d, jeton) ?? "absent partout");

            // B6. Jeton refusé, compte sans accès, dépôt sans publication.
            Titre("B6. Jeton révoqué (401), compte sans accès (404), dépôt lisible sans publication");
            bool oublie = false;
            g.JetonRevoque = true;
            DepotGitHub rev = Depot(g, () => jeton, () => oublie = true);
            try { rev.Derniere(CancellationToken.None); } catch (DepotInjoignable) { }
            g.JetonRevoque = false;
            Verif("401 : le jeton est effacé de ce PC (oublierJeton appelé), diagnostic « JetonRefuse »", oublie && rev.Diagnostic == DiagnosticGitHub.JetonRefuse, rev.Diagnostic.ToString());
            g.PasInvite = true;
            DepotGitHub pi = Depot(g, () => jeton);
            try { pi.Derniere(CancellationToken.None); } catch (DepotInjoignable) { }
            g.PasInvite = false;
            Verif("404 avec le jeton : « PasInvite »", pi.Diagnostic == DiagnosticGitHub.PasInvite, pi.Diagnostic.ToString());
            g.Public = true;
            g.JetonValide = null;
            g.ViderReleases();
            string vide = Path.Combine(pubs, "sans-publication");
            Directory.CreateDirectory(vide);
            EcrireTexte(Path.Combine(vide, "notes.txt"), "une release sans publication\r\n");
            g.AjouterRelease("v-sans-publication", vide);
            DepotGitHub sp = Depot(g);
            g.Effacer();
            try { sp.Derniere(CancellationToken.None); } catch (DepotInjoignable) { }
            List<GitHubSimule.Demande> api6 = g.Demandes(x => x.Ecoute == "api").ToList();
            Verif("dépôt public dont la dernière release n'a pas de publication : « SansPublication » ; à l'API, une seule demande : GET /repos/<dépôt>, sans jeton", sp.Diagnostic == DiagnosticGitHub.SansPublication && api6.Count == 1 && DemandeDepot(api6[0]),
                sp.Diagnostic + " : " + sp.Raison + " ; " + DireApi(api6));
            g.ViderReleases();
            g.AjouterRelease(V1, Path.Combine(pubs, V1));
            g.AjouterRelease(V2, Path.Combine(pubs, V2));

            // B7. Limites.
            Titre("B7. GitHub limite les demandes (403, 429) : l'heure de reprise est notée, sans boucle");
            g.Public = false;
            g.JetonValide = jeton;
            g.LimiteStatut = 403;
            g.ResetEpoch = (long)(DateTime.UtcNow.AddMinutes(7) - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            g.Effacer();
            DepotGitHub l1 = Depot(g, () => jeton);
            var sw = Stopwatch.StartNew();
            try { l1.Derniere(CancellationToken.None); } catch (DepotInjoignable) { }
            double t1 = sw.Elapsed.TotalSeconds;
            int n1 = g.Demandes(api).Count;
            g.LimiteStatut = 429;
            g.ResetEpoch = 0;
            g.RetryAfterS = 90;
            g.Effacer();
            DepotGitHub l2 = Depot(g, () => jeton);
            try { l2.Derniere(CancellationToken.None); } catch (DepotInjoignable) { }
            int n2 = g.Demandes(api).Count;
            g.LimiteStatut = 0;
            g.RetryAfterS = 0;
            g.Public = true;
            g.JetonValide = null;
            double ecart1 = (l1.Reprise - DateTime.UtcNow).TotalSeconds, ecart2 = (l2.Reprise - DateTime.UtcNow).TotalSeconds;
            Verif("403 + X-RateLimit-Reset : « Limite », reprise dans environ 7 min, une seule demande à l'API", l1.Diagnostic == DiagnosticGitHub.Limite && ecart1 > 6 * 60 && ecart1 < 8 * 60 && n1 == 1 && t1 < 5, l1.Diagnostic + " ; reprise dans " + ecart1.ToString("0", Texte.Inv) + " s ; " + n1 + " demande(s)");
            Verif("429 + Retry-After 90 : « Limite », reprise dans environ 90 s, une seule demande", l2.Diagnostic == DiagnosticGitHub.Limite && ecart2 > 80 && ecart2 < 100 && n2 == 1, l2.Diagnostic + " ; reprise dans " + ecart2.ToString("0", Texte.Inv) + " s ; " + n2 + " demande(s)");

            // B8. GitHub injoignable : la version installée reste, en 5 s au plus.
            Titre("B8. GitHub injoignable : la version installée est gardée (et se lancerait), en 5 s au plus");
            string avant = Etat(pc1), versionAvant = MajDepot.Installee(pc1) != null ? MajDepot.Installee(pc1).M.Version : "";
            var cas = new List<KeyValuePair<string, Func<ResultatMaj>>>
            {
                new KeyValuePair<string, Func<ResultatMaj>>("port fermé", () => MajDepot.Verifier(pc1, new DepotGitHub(GitHubSimule.Depot, new AdressesGitHub { Web = "http://127.0.0.1:" + PortFerme(), Api = "http://127.0.0.1:" + PortFerme() }, () => null, () => { }) { BudgetMs = DepotGitHub.BudgetDemarrageMs }, false, CancellationToken.None)),
                new KeyValuePair<string, Func<ResultatMaj>>("serveur muet", () => { g.Muet = true; try { return Rejouer(() => MajDepot.Verifier(pc1, Depot(g, null, null, DepotGitHub.BudgetDemarrageMs), false, CancellationToken.None), OccM); } finally { g.Muet = false; } }),
                new KeyValuePair<string, Func<ResultatMaj>>("panne 503", () => { g.Panne = 503; try { return Rejouer(() => MajDepot.Verifier(pc1, Depot(g, null, null, DepotGitHub.BudgetDemarrageMs), false, CancellationToken.None), OccM); } finally { g.Panne = 0; } }),
                new KeyValuePair<string, Func<ResultatMaj>>("redirection vers un hôte étranger", () => { g.RedirectionEtrangere = "https://exemple-essai.invalid/fichier"; try { return Rejouer(() => MajDepot.Verifier(pc1, Depot(g, null, null, DepotGitHub.BudgetDemarrageMs), false, CancellationToken.None), OccM); } finally { g.RedirectionEtrangere = null; } })
            };
            foreach (var c in cas)
            {
                AttendreVerrou();
                var swc = Stopwatch.StartNew();
                ResultatMaj ri = c.Value();
                double s = swc.Elapsed.TotalSeconds;
                if (ri.Message.Contains(VerrouMaj.Occupe)) { AttendreVerrou(); swc.Restart(); ri = Rejouer(c.Value, x => x.Message.Contains(VerrouMaj.Occupe)); s = swc.Elapsed.TotalSeconds; }
                Verif(c.Key + " : « injoignable », la version installée reste et se lance, en 5 s au plus", ri.Etat == EtatMaj.Injoignable && s <= 5.5 && ri.VersionInstallee == versionAvant && ri.Message.Contains("telle quelle"),
                    s.ToString("0.00", Texte.Inv) + " s ; " + ri.Etat + " : " + ri.Message);
            }
            Verif("rien n'a changé dans l'installation", Etat(pc1) == avant);

            // B9. La connexion par code et le jeton gardé par DPAPI.
            Titre("B9. Connexion par code (dépôt privé) : attente, ralentissement, code expiré, refus ; jeton gardé par DPAPI");
            ConnexionGitHub.ClientIdEssai = g.ClientId;
            var adresses = new AdressesGitHub { Web = g.Web, Api = g.Api };
            string raison;
            CodeGitHub code = ConnexionGitHub.Demander(adresses, CancellationToken.None, out raison);
            Verif("un code est demandé : WDJB-MJHT, page du faux GitHub acceptée (essai), intervalle 5 s", code != null && code.CodeUtilisateur == g.CodeUtilisateur && code.IntervalleS == 5, raison ?? (code.CodeUtilisateur + " ; " + code.Adresse));
            if (code != null)
            {
                g.JetonAccorde = "ghu_essai_" + Texte.Hex(Protocole.Octets(20));
                g.ReponsesJeton("pending", "slow_down", "ok");
                string range = null;
                var swd = Stopwatch.StartNew();
                ResultatConnexion rc = ConnexionGitHub.Attendre(code, adresses, CancellationToken.None, j => { range = j; return null; });
                double sd = swd.Elapsed.TotalSeconds;
                Verif("attente, puis « slow_down » (intervalle allongé), puis le jeton (ghu_) rangé", rc.Fin == FinConnexion.Reussie && range == g.JetonAccorde && sd >= 19, rc.Fin + " en " + sd.ToString("0.0", Texte.Inv) + " s (5 + 5 + 10 s attendues)");
                g.ReponsesJeton("expired");
                ResultatConnexion re = ConnexionGitHub.Attendre(code, adresses, CancellationToken.None, j => null);
                g.ReponsesJeton("denied");
                ResultatConnexion rd = ConnexionGitHub.Attendre(code, adresses, CancellationToken.None, j => null);
                Verif("code expiré, puis connexion refusée sur la page : dits comme tels", re.Fin == FinConnexion.Expiree && rd.Fin == FinConnexion.Refusee, re.Fin + " (" + re.Message + ") ; " + rd.Fin + " (" + rd.Message + ")");
                var cts = new CancellationTokenSource(1500);
                g.ReponsesJeton("pending", "pending", "pending");
                ResultatConnexion rn = ConnexionGitHub.Attendre(code, adresses, cts.Token, j => null);
                Verif("« Annuler » pendant l'attente : arrêt tout de suite", rn.Fin == FinConnexion.Annulee, rn.Fin.ToString());
            }
            ConnexionGitHub.ClientIdEssai = null;
            string jd = "ghu_essai_" + Texte.Hex(Protocole.Octets(20));
            string rj;
            bool ok = JetonGitHub.Enregistrer(jd, out rj);
            byte[] brut = File.Exists(JetonGitHub.Fichier) ? File.ReadAllBytes(JetonGitHub.Fichier) : new byte[0];
            bool clair = Encoding.ASCII.GetString(brut).Contains(jd) || Encoding.Unicode.GetString(brut).Contains(jd);
            Verif("le jeton ghu_ est rangé chiffré (DPAPI) dans le dossier d'essai et se relit ; jamais en clair", ok && JetonGitHub.Lire() == jd && !clair && JetonGitHub.Fichier.IndexOf(Essais160.Marque, StringComparison.OrdinalIgnoreCase) >= 0, rj ?? JetonGitHub.Fichier);
            Verif("jetons « classiques » (ghp_, gho_, ghs_) refusés", JetonGitHub.Forme("ghp_" + new string('a', 36)) != null && JetonGitHub.Forme("gho_" + new string('a', 36)) != null && JetonGitHub.Forme("ghs_" + new string('a', 36)) != null);
            JetonGitHub.Effacer();
            Verif("le jeton d'essai n'est écrit en clair nulle part dans le dossier d'essai", Contient(d, jd) == null && Contient(d, jeton) == null, (Contient(d, jd) ?? "") + (Contient(d, jeton) ?? ""));
            Http.BoucleLocale = false;
        }

        static long Debut(string plage)
        {
            if (string.IsNullOrEmpty(plage)) return 0;
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(plage, @"bytes=(\d+)-");
            return m.Success ? long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : -1;
        }
#endif

#if HNH_AVEC_DEPOT_GITHUB && HNH_AVEC_TELECHARGEMENT_BUILD
        // ---------- C. Les 3 cas de 6.8 : le bouton « Télécharger le build » (TelechargementBuild de T1) ----------

        static string jetonRange;

        static TelechargementBuild Bouton(GitHubSimule g, string racine, List<EtatBuild> vus = null, int budgetMs = 0, int coupureMaxS = 20, ReglagesAppli reglages = null, bool pcNeuf = true)
        {
            var o = new OptionsBuild
            {
                Racine = racine,
                BuildPourPcNeuf = pcNeuf,     // (essais du moteur : le chemin de la 1.6.1 ; C2 essaie aussi l'interrupteur coupé)
                Reglages = reglages,
                Depot = GitHubSimule.Depot,
                Adresses = new AdressesGitHub { Web = g.Web, Api = g.Api },
                Paralleles = 4,
                JeuEnCours = () => false,
                EchelleAttentes = 0.01,
                CoupureMaxSecondes = coupureMaxS,
                LireJeton = () => jetonRange,
                OublierJeton = () => { jetonRange = null; },
                EnregistrerJeton = j => { jetonRange = j; return null; }
            };
            if (budgetMs > 0) o.BudgetVerificationMs = budgetMs;
            var t = new TelechargementBuild(o);
            if (vus != null) t.Change += e => { lock (vus) vus.Add(e); };
            return t;
        }

        // La liste d'un dossier : chemin, taille, date ; et l'empreinte si « empreintes » (petits dossiers seulement).
        static string Liste(string dossier, bool empreintes, out int n)
        {
            n = 0;
            if (!Directory.Exists(dossier)) return "absent";
            var sb = new StringBuilder();
            string r = Chemins.Propre(dossier);
            foreach (string f in Directory.EnumerateFiles(r, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var i = new FileInfo(f);
                sb.Append(f.Substring(r.Length + 1)).Append('|').Append(i.Length).Append('|').Append(i.LastWriteTimeUtc.Ticks);
                if (empreintes) sb.Append('|').Append(Sha(f));
                sb.Append('\n');
                n++;
            }
            return Hachage.Octets(Encoding.UTF8.GetBytes(sb.ToString()));
        }

        static string Etapes(List<EtatBuild> vus)
        {
            var l = new List<string>();
            lock (vus) foreach (EtatBuild e in vus) if (l.Count == 0 || l[l.Count - 1] != e.Etape.ToString()) l.Add(e.Etape.ToString());
            return string.Join(" > ", l);
        }

        static void CasDe68(string d, GitHubSimule g, string pubs, string exe, ManifestePublication m1, ManifestePublication m2, string shaGros, string shaPetit, long tailleGros)
        {
            Http.BoucleLocale = true;
            ConnexionGitHub.ClientIdEssai = g.ClientId;
            ConnexionGitHub.EchelleAttenteEssai = 0.01;
            Func<GitHubSimule.Demande, bool> api = x => x.Ecoute == "api", stock = x => x.Ecoute == "stockage";
            Func<GitHubSimule.Demande, bool> contenu = x => x.Ecoute == "stockage" && x.Actif != null && x.Actif.Length == 64;
            string shaNouveau = m2.Chercher("outil/vodka/nouveau-essai.bin").Sha256;
            // Le vrai dossier du jeu de ce PC : seulement lu (noms, tailles, dates), avant et après (plan, C.5 point 2).
            const string vraiJeu = @"C:\GTA6-PC\jeu";
            int nVrai;
            string vraiAvant = Liste(vraiJeu, false, out nVrai);
            try
            {
                // C1. PC vierge.
                Titre("C1. PC vierge : « Télécharger le build » (tout sauf le jeu)");
                g.Public = true;
                g.ViderReleases();
                g.AjouterRelease(V1, Path.Combine(pubs, V1));
                g.AjouterRelease(V2, Path.Combine(pubs, V2));
                g.Effacer();
                string pcV = Path.Combine(d, "pc-vierge-68");
                var vus = new List<EtatBuild>();
                TelechargementBuild t = Bouton(g, pcV, vus);
                EtatBuild e0 = Rejouer(() => t.Verifier(CancellationToken.None), Occ);
                Verif("avant : rien d'installé, « Télécharger le build », la taille dite", e0.Etape == EtapeBuild.RienInstalle && e0.OctetsAFaire > 0 && e0.VersionPubliee == V2 && e0.Message.StartsWith("Tout sauf le jeu", StringComparison.Ordinal) && !e0.JeuPresent, e0.ToString());
                var sw = Stopwatch.StartNew();
                EtatBuild e1 = Rejouer(() => t.Executer(new Suivi(), CancellationToken.None), Occ);
                Note("états vus : " + Etapes(vus) + " ; " + sw.Elapsed.TotalSeconds.ToString("0.0", Texte.Inv) + " s");
                Verif("après : v2 en place, conforme (SHA-256 relus) ; « Build installé. Il reste à installer le jeu… »", e1.Etape == EtapeBuild.BuildInstalleJeuAbsent && e1.VersionInstallee == V2 && Ecarts(pcV, m2) == "conforme"
                    && e1.Message.StartsWith("Build installé. Il reste à installer le jeu : choisis ton fichier ou branche ton disque", StringComparison.Ordinal), e1 + " ; " + Ecarts(pcV, m2));
                Verif("dossier shader-replace présent ; aucun dossier « jeu » créé", Directory.Exists(P(pcV, "outil/vodka/shader-replace")) && !Directory.Exists(Path.Combine(pcV, InstallJeu.DossierJeu)));
                FichierPublie lanceur = m2.Chercher(Appli.NomExe);
                Verif("le launcher de la publication est posé dans l'installation (jamais lancé)", lanceur == null || (File.Exists(P(pcV, Appli.NomExe)) && Sha(P(pcV, Appli.NomExe)) == lanceur.Sha256), lanceur == null ? "publication sans launcher" : P(pcV, Appli.NomExe));
                Verif("dépôt public : aucune demande à l'API, aucun en-tête Authorization", g.Demandes(api).Count == 0 && g.Demandes(x => x.Autorisation != null).Count == 0, g.Demandes().Count + " demandes");
                int distincts = m2.Fichiers.Where(f => !f.EstLauncher || exe != null).Select(f => f.Sha256).Distinct().Count();
                Verif("chaque contenu demandé une seule fois", g.Demandes(contenu).Count == distincts, g.Demandes(contenu).Count + " demandes pour " + distincts + " contenus");

                // C2. PC qui a déjà le jeu.
                Titre("C2. PC qui a déjà le jeu : le jeu n'est jamais touché ; avec un build en place, « Mettre à jour le build »");
                string pcJ = Path.Combine(d, "pc-avec-jeu-68");
                PoserJeu(pcJ);
                EcrireTexte(P(pcJ, "outil/touches.ini"), "[essai]\r\nsaut=Espace\r\n");
                int nJeu;
                string jeuAvant = Liste(Path.Combine(pcJ, InstallJeu.DossierJeu), true, out nJeu), touchesAvant = Sha(P(pcJ, "outil/touches.ini"));
                g.ViderReleases();
                g.AjouterRelease(V1, Path.Combine(pubs, V1));
                // (Revue de la 1.6.0, B1) Interrupteur BuildPourPcNeuf coupé (la 1.6.0) : pas de « Télécharger le build », et
                // « Executer » ne pose rien. Ensuite, le même PC avec l'interrupteur mis (la 1.6.1).
                EtatBuild kB1v = Rejouer(() => Bouton(g, pcJ, null, 0, 20, null, false).Verifier(CancellationToken.None), Occ);
                Verif("1.6.0, interrupteur coupé : jeu là, aucun build : pas de « Télécharger le build », la phrase HnhBuildViendra (la 1.6.1)",
                    kB1v.Etape == EtapeBuild.RienInstalle && kB1v.JeuPresent && kB1v.Message == InstallUnClic.HnhBuildViendra, kB1v.ToString());
                EtatBuild kB1x = Rejouer(() => Bouton(g, pcJ, null, 0, 20, null, false).Executer(new Suivi(), CancellationToken.None), Occ);
                int nJeuB1;
                Verif("1.6.0, interrupteur coupé : « Executer » ne pose rien (aucune publication installée, pas de outil\\vodka) ; jeu intact",
                    kB1x.Etape == EtapeBuild.RienInstalle && MajDepot.Installee(pcJ) == null && !Directory.Exists(P(pcJ, "outil/vodka"))
                    && Liste(Path.Combine(pcJ, InstallJeu.DossierJeu), true, out nJeuB1) == jeuAvant, kB1x.ToString());
                g.Effacer();
                EtatBuild j0 = Rejouer(() => Bouton(g, pcJ).Verifier(CancellationToken.None), Occ);
                Verif("1.6.1, interrupteur mis : jeu là, aucun build : « Télécharger le build » (RienInstalle), jeu vu", j0.Etape == EtapeBuild.RienInstalle && j0.JeuPresent, j0.ToString());
                EtatBuild j1 = Rejouer(() => Bouton(g, pcJ).Executer(new Suivi(), CancellationToken.None), Occ);
                Verif("v1 posée : « Build à jour » (pas « jeu absent »), conforme", j1.Etape == EtapeBuild.AJour && j1.JeuPresent && Ecarts(pcJ, m1) == "conforme", j1.ToString());
                g.AjouterRelease(V2, Path.Combine(pubs, V2));
                EtatBuild j2 = Rejouer(() => Bouton(g, pcJ).Verifier(CancellationToken.None), Occ);
                Verif("v2 publiée : « Mettre à jour le build » (MiseAJourDisponible) et « Le jeu n'est pas touché »", j2.Etape == EtapeBuild.MiseAJourDisponible && j2.JeuPresent && j2.Message.StartsWith("Version " + V2 + " disponible", StringComparison.Ordinal) && j2.Message.Contains("Le jeu n'est pas touché"), j2.ToString());
                g.Effacer();
                EtatBuild j3 = Rejouer(() => Bouton(g, pcJ).Executer(new Suivi(), CancellationToken.None), Occ);
                var attendus = new HashSet<string>(m2.Fichiers.Where(f => { FichierPublie v = m1.Chercher(f.Chemin); return v == null || v.Sha256 != f.Sha256; }).Select(f => f.Sha256));
                var demandes = new HashSet<string>(g.Demandes(contenu).Select(x => x.Actif));
                Verif("seuls les contenus changés entre v1 et v2 sont téléchargés (chacun une fois)", attendus.SetEquals(demandes) && g.Demandes(contenu).Count == attendus.Count,
                    demandes.Count + " contenu(s) demandé(s) pour " + attendus.Count + " changé(s) ; " + m2.Fichiers.Count + " fichiers dans v2");
                int nJeu2;
                Verif("après la mise à jour : à jour, v2 conforme, retour possible vers v1", j3.Etape == EtapeBuild.AJour && Ecarts(pcJ, m2) == "conforme" && j3.RetourPossible && j3.VersionPrecedente == V1, j3.ToString() + " ; retour vers « " + j3.VersionPrecedente + " »");
                Verif("le jeu : même liste (noms, tailles, dates, SHA-256) ; les touches du PC n'ont pas bougé", Liste(Path.Combine(pcJ, InstallJeu.DossierJeu), true, out nJeu2) == jeuAvant && nJeu2 == nJeu && Sha(P(pcJ, "outil/touches.ini")) == touchesAvant, nJeu + " fichiers du jeu d'essai");
                Verif("rien n'a été demandé au faux GitHub pour un fichier du jeu", g.Demandes(x => x.Chemin.IndexOf("jeu-essai", StringComparison.OrdinalIgnoreCase) >= 0 || x.Chemin.IndexOf(InstallJeu.NomConfig, StringComparison.OrdinalIgnoreCase) >= 0).Count == 0);

                // C4 (avant C3 : sur le même PC). Revenir à la version précédente, sans réseau.
                Titre("C4. « Revenir à la version précédente », GitHub en panne (sans réseau)");
                g.Panne = 503;
                EtatBuild r1 = Rejouer(() => Bouton(g, pcJ).RevenirEnArriere(CancellationToken.None), Occ);
                g.Panne = 0;
                PublicationLocale apres = MajDepot.Installee(pcJ);
                Verif("v1 revient, conforme ; le jeu et les touches n'ont pas bougé", apres != null && apres.M.Version == V1 && Ecarts(pcJ, m1) == "conforme" && Liste(Path.Combine(pcJ, InstallJeu.DossierJeu), true, out nJeu2) == jeuAvant && Sha(P(pcJ, "outil/touches.ini")) == touchesAvant,
                    r1 + " ; en place : " + (apres != null ? apres.M.Version : "rien"));
                EtatBuild r2 = Rejouer(() => Bouton(g, pcJ).Verifier(CancellationToken.None), Occ);
                Note("après le retour, la vérification dit : " + r2 + " (la v2 est-elle reproposée ? à confirmer avec T1)");

                // C10. Un échec de la mise en place : tout revient comme avant.
                Titre("C10. « Mettre à jour le build » s'arrête pendant la mise en place (panne simulée) : retour arrière complet");
                string avantC10 = Etat(pcJ);
                EtatBuild p10;
                MajDepot.PointDeControle = i => { if (i == 1) throw new IOException("panne d'essai pendant la mise en place"); };
                try { p10 = Rejouer(() => Bouton(g, pcJ).Executer(new Suivi(), CancellationToken.None), Occ); }
                finally { MajDepot.PointDeControle = null; }
                PublicationLocale apres10 = MajDepot.Installee(pcJ);
                Verif("« La mise en place s'est arrêtée : tout est revenu comme avant » ; v1, mêmes fichiers ; le jeu n'a pas bougé", p10.Etape == EtapeBuild.Echec && p10.Erreur == ErreurBuild.MiseEnPlace && apres10 != null && apres10.M.Version == V1
                    && Etat(pcJ) == avantC10 && Liste(Path.Combine(pcJ, InstallJeu.DossierJeu), true, out nJeu2) == jeuAvant, p10.ToString());

                // C11. Le launcher qui se met à jour lui-même : ce qui est refusé avant hnh-maj.
                Titre("C11. Le launcher qui se met à jour lui-même : refus avant hnh-maj (fichier absent, empreinte fausse, pas un launcher)");
                // (Seuls les refus sont essayés ici : ils arrivent avant tout lancement. L'échange par hnh-maj, son retour
                // arrière et la confirmation sont l'étape « maj » d'essais.ps1, sur de vrais exe compilés à part.)
                string nouveauLanceur = Chemins.Exe + ".nouveau";
                string bin = Path.Combine(d, "pas-un-launcher.bin");
                Remplir(bin, 300 * 1024 + 7, 91);
                string shaBin = Sha(bin);
                long tBin = new FileInfo(bin).Length;
                var reglages = new ReglagesAppli();
                string ra = MajLanceur.LancerDepuisFichier(Path.Combine(d, "absent.exe"), shaBin, tBin, reglages, "", CancellationToken.None);
                string rb = MajLanceur.LancerDepuisFichier(bin, new string('0', 64), tBin, reglages, "", CancellationToken.None);
                string rc = MajLanceur.LancerDepuisFichier(bin, shaBin, tBin, reglages, "", CancellationToken.None);
                Verif("trois refus, aucun fichier « .nouveau » laissé à côté du programme, le programme lui-même intact", ra != null && rb != null && rc != null && !File.Exists(nouveauLanceur),
                    "absent : « " + ra + " » ; empreinte fausse : « " + rb + " » ; pas un launcher : « " + rc + " »");

                // C3. Coupures en plein téléchargement.
                Titre("C3. Coupure en plein téléchargement (30 %, puis 70 % du gros contenu) et un octet abîmé : un seul clic, reprise à l'octet près");
                string pcC = Path.Combine(d, "pc-coupure-68");
                g.ViderReleases();
                g.AjouterRelease(V1, Path.Combine(pubs, V1));
                g.AjouterRelease(V2, Path.Combine(pubs, V2));
                g.Effacer();
                long c30 = tailleGros * 3 / 10, c70 = tailleGros * 7 / 10;
                g.CouperA(shaGros, c30, c70);
                g.AbimerUneFois(shaNouveau);
                var vusC = new List<EtatBuild>();
                EtatBuild c1 = Rejouer(() => Bouton(g, pcC, vusC).Executer(new Suivi(), CancellationToken.None), Occ);
                List<GitHubSimule.Demande> dGros = g.Demandes(x => stock(x) && x.Actif == shaGros);
                Note("demandes du gros contenu : " + string.Join(" ; ", dGros.Select(x => (x.Plage ?? "depuis 0") + " -> " + Texte.Nombre(x.Envoyes) + " o" + (x.Coupee ? " (coupée)" : ""))) + " ; états : " + Etapes(vusC));
                Verif("un seul clic : v2 en place et conforme", c1.Etape == EtapeBuild.BuildInstalleJeuAbsent && Ecarts(pcC, m2) == "conforme", c1.ToString());
                Verif("plan A.2 : chaque reprise demande exactement l'octet suivant (Range = octets déjà reçus)", dGros.Count == 3 && Debut(dGros[1].Plage) == c30 && Debut(dGros[2].Plage) == c70,
                    "reprises à " + string.Join(", ", dGros.Skip(1).Select(x => Texte.Nombre(Debut(x.Plage)))) + " ; coupures à " + Texte.Nombre(c30) + " et " + Texte.Nombre(c70));
                Verif("rien n'est retéléchargé : octets envoyés pour ce contenu = sa taille", g.OctetsServis(shaGros) == tailleGros, Texte.Nombre(g.OctetsServis(shaGros)) + " pour " + Texte.Nombre(tailleGros));
                int nNouveau = g.Demandes(x => contenu(x) && x.Actif == shaNouveau).Count, nAutres = g.Demandes(x => contenu(x) && x.Actif != shaNouveau && x.Actif != shaGros).Count;
                Verif("l'octet abîmé ne fait retélécharger que ce fichier (2 demandes ; les autres : 1)", nNouveau == 2 && nAutres == m2.Fichiers.Where(f => !f.EstLauncher || exe != null).Select(f => f.Sha256).Distinct().Count() - 2, nNouveau + " demande(s) du contenu abîmé, " + nAutres + " des autres");

                // C3 bis. Une coupure longue : arrêt propre, puis reprise au clic suivant.
                Titre("C3 bis. Coupure longue (GitHub en panne après une coupure, plus que le délai) : arrêt sans rien perdre, puis reprise");
                string pcL = Path.Combine(d, "pc-coupure-longue-68");
                g.Effacer();
                g.CouperA(shaGros, c30);
                g.PanneApresCoupure = true;
                var vusL = new List<EtatBuild>();
                var swl = Stopwatch.StartNew();
                EtatBuild l1 = Rejouer(() => Bouton(g, pcL, vusL, 0, 2).Executer(new Suivi(), CancellationToken.None), Occ);
                double sl = swl.Elapsed.TotalSeconds;
                g.PanneApresCoupure = false;
                g.Panne = 0;
                string partiel = Path.Combine(MajDepot.DossierTelechargement(pcL), shaGros + Copie.Suffixe);
                long garde = File.Exists(partiel) ? new FileInfo(partiel).Length : -1;
                Verif("après 2 s sans rien recevoir : « Echec (Reseau) », « Connexion coupée » montré, le morceau reçu gardé", l1.Etape == EtapeBuild.Echec && l1.Erreur == ErreurBuild.Reseau && Etapes(vusL).Contains("ConnexionCoupee") && garde == c30,
                    l1 + " ; " + sl.ToString("0.0", Texte.Inv) + " s ; gardé : " + Texte.Nombre(garde) + " octets ; états : " + Etapes(vusL));
                g.Effacer();
                EtatBuild l2 = Rejouer(() => Bouton(g, pcL).Executer(new Suivi(), CancellationToken.None), Occ);
                List<GitHubSimule.Demande> dL = g.Demandes(x => stock(x) && x.Actif == shaGros);
                Verif("clic suivant : reprise à l'octet gardé, v2 conforme", l2.Etape == EtapeBuild.BuildInstalleJeuAbsent && Ecarts(pcL, m2) == "conforme" && dL.Count == 1 && Debut(dL[0].Plage) == c30, l2 + " ; " + string.Join(" ; ", dL.Select(x => x.Plage ?? "depuis 0")));

                // C5. Un contenu abîmé à chaque fois.
                Titre("C5. Un contenu abîmé à chaque fois : 3 essais, puis « Un fichier arrive abîmé à chaque fois »");
                string pcA = Path.Combine(d, "pc-abime-68");
                g.ViderReleases();
                g.AjouterRelease(V1, Path.Combine(pubs, V1));
                g.AjouterRelease(V2, Path.Combine(pubs, V2));
                string shaAbime = m2.Chercher("outil/vodka/donnees-essai.bin").Sha256;
                g.Effacer();
                g.Abimer(shaAbime, 10);
                EtatBuild a1 = Rejouer(() => Bouton(g, pcA).Executer(new Suivi(), CancellationToken.None), Occ);
                int nPetit = g.Demandes(x => contenu(x) && x.Actif == shaAbime).Count;
                g.Abimer(shaAbime, 0);
                Verif("arrêt après 3 essais, rien n'est mis en place", a1.Etape == EtapeBuild.Echec && a1.Erreur == ErreurBuild.FichierAbime && nPetit == 3 && MajDepot.Installee(pcA) == null && a1.Message == "Un fichier arrive abîmé à chaque fois : réessaie plus tard.", a1 + " ; " + nPetit + " demande(s)");

                // C6. Signature fausse.
                Titre("C6. Une version signée par une autre clé : refusée avant tout téléchargement");
                g.ViderReleases();
                g.AjouterRelease(V3, Path.Combine(pubs, V3 + "-autre-cle"));
                g.Effacer();
                string avantV = Etat(pcV);
                EtatBuild s1 = Rejouer(() => Bouton(g, pcV).Executer(new Suivi(), CancellationToken.None), Occ);
                Verif("« SignatureRefusee », aucun contenu demandé, l'installation n'a pas bougé", s1.Etape == EtapeBuild.Echec && s1.Erreur == ErreurBuild.SignatureRefusee && g.Demandes(contenu).Count == 0 && Etat(pcV) == avantV, s1.ToString());

                // C7. GitHub injoignable au démarrage.
                Titre("C7. GitHub injoignable au démarrage : « Jouer » reste, la version installée est gardée, en 5 s au plus");
                g.ViderReleases();
                g.AjouterRelease(V2, Path.Combine(pubs, V2));
                foreach (string cas in new[] { "muet", "panne 503", "port fermé" })
                {
                    TelechargementBuild tb;
                    if (cas == "port fermé")
                    {
                        var o = new OptionsBuild { BuildPourPcNeuf = true, Racine = pcV, Depot = GitHubSimule.Depot, Adresses = new AdressesGitHub { Web = "http://127.0.0.1:" + PortFerme(), Api = "http://127.0.0.1:" + PortFerme() }, JeuEnCours = () => false, LireJeton = () => null, OublierJeton = () => { } };
                        tb = new TelechargementBuild(o);
                    }
                    else tb = Bouton(g, pcV);
                    if (cas == "muet") g.Muet = true;
                    if (cas == "panne 503") g.Panne = 503;
                    var swi = Stopwatch.StartNew();
                    EtatBuild i1 = Rejouer(() => tb.Verifier(CancellationToken.None), Occ);
                    double si = swi.Elapsed.TotalSeconds;
                    g.Muet = false;
                    g.Panne = 0;
                    Verif(cas + " : « Injoignable », la version installée (v2) est gardée, en 5 s au plus", i1.Etape == EtapeBuild.Injoignable && i1.VersionInstallee == V2 && si <= 5.5 && i1.Message.StartsWith("GitHub ne répond pas", StringComparison.Ordinal),
                        si.ToString("0.00", Texte.Inv) + " s ; " + i1);
                }

                // C8. Limite de GitHub.
                Titre("C8. GitHub limite les demandes (429, Retry-After 90) : « nouvel essai à HH:MM », sans boucle");
                g.Effacer();
                g.LimiteStatut = 429;
                g.LimiteSite = true;
                g.RetryAfterS = 90;
                EtatBuild lim = Rejouer(() => Bouton(g, pcV).Verifier(CancellationToken.None), Occ);
                int nLim = g.Demandes().Count;
                g.LimiteStatut = 0;
                g.LimiteSite = false;
                g.RetryAfterS = 0;
                double dans = (lim.ProchainEssai - DateTime.UtcNow).TotalSeconds;
                Verif("« LimiteGitHub », prochain essai dans environ 90 s, une seule demande", lim.Etape == EtapeBuild.LimiteGitHub && dans > 80 && dans < 100 && nLim == 1, lim + " ; dans " + dans.ToString("0", Texte.Inv) + " s ; " + nLim + " demande(s)");

                // C9. Dépôt privé : connexion par code, puis le build.
                Titre("C9. Dépôt privé : « Se connecter à GitHub », le code, puis le build par l'API (le stockage ne voit jamais le jeton)");
                string pcP = Path.Combine(d, "pc-prive-68");
                g.Public = false;
                g.JetonValide = null;
                jetonRange = null;
                g.Effacer();
                TelechargementBuild tp = Bouton(g, pcP);
                EtatBuild p0 = Rejouer(() => tp.Verifier(CancellationToken.None), Occ);
                Verif("sans connexion : « ConnexionRequise »", p0.Etape == EtapeBuild.ConnexionRequise && p0.Erreur == ErreurBuild.ConnexionRequise, p0.ToString());
                CodeGitHub code = tp.DemanderCode(CancellationToken.None);
                EtatBuild p1 = tp.Etat;
                Verif("le code est affiché (CodeAffiche) ; la page n'est pas ouverte pendant un essai", code != null && p1.Etape == EtapeBuild.CodeAffiche && p1.Code != null && p1.Code.CodeUtilisateur == g.CodeUtilisateur, p1.ToString());
                if (code != null)
                {
                    string jeton = "ghu_essai_" + Texte.Hex(Protocole.Octets(20));
                    g.JetonAccorde = jeton;
                    g.JetonValide = jeton;
                    g.ReponsesJeton("pending", "slow_down", "ok");
                    EtatBuild p2 = tp.AttendreConnexion(code, CancellationToken.None);
                    Verif("code tapé : jeton rangé, puis « Télécharger le build » (RienInstalle) par l'API", jetonRange == jeton && p2.Etape == EtapeBuild.RienInstalle, p2.ToString());
                    EtatBuild p3 = Rejouer(() => tp.Executer(new Suivi(), CancellationToken.None), Occ);
                    Verif("build privé en place, conforme", p3.Etape == EtapeBuild.BuildInstalleJeuAbsent && Ecarts(pcP, m2) == "conforme", p3.ToString());
                    Verif("le jeton va à l'API seulement (sauf la demande qui départage, avant la connexion) ; le stockage (après la redirection) ne l'a jamais reçu", g.Demandes(api).Count(DemandeDepot) == 1 && g.Demandes(api).Where(x => !DemandeDepot(x)).All(x => x.Autorisation == "Bearer " + jeton) && g.Demandes(api).Any(x => x.Autorisation == "Bearer " + jeton) && g.Demandes(stock).All(x => x.Autorisation == null),
                        g.Demandes(api).Count + " demandes à l'API (dont " + g.Demandes(api).Count(DemandeDepot) + " sans jeton, GET /repos/<dépôt>, avant la connexion), " + g.Demandes(stock).Count + " au stockage");
                    g.JetonRevoque = true;
                    EtatBuild p4 = Rejouer(() => tp.Verifier(CancellationToken.None), Occ);
                    g.JetonRevoque = false;
                    Verif("jeton révoqué (401) : effacé de ce PC, « reconnecte-toi une fois »", p4.Etape == EtapeBuild.ConnexionRequise && p4.Erreur == ErreurBuild.JetonRefuse && jetonRange == null, p4.ToString());
                    Verif("le jeton n'est écrit nulle part dans le dossier d'essai", Contient(d, jeton) == null, Contient(d, jeton) ?? "absent partout");
                }
                g.Public = true;
                g.JetonValide = null;
            }
            finally
            {
                g.Muet = false;
                g.Panne = 0;
                g.PanneApresCoupure = false;
                g.LimiteStatut = 0;
                g.Public = true;
                ConnexionGitHub.ClientIdEssai = null;
                ConnexionGitHub.EchelleAttenteEssai = 1.0;
                Http.BoucleLocale = false;
                int nVrai2;
                string vraiApres = Liste(vraiJeu, false, out nVrai2);
                Verif("le vrai dossier du jeu de ce PC (" + vraiJeu + ") : seulement lu, même liste avant et après (noms, tailles, dates)", vraiApres == vraiAvant && nVrai2 == nVrai, nVrai + " fichiers" + (vraiAvant == "absent" ? " (dossier absent)" : ""));
            }
        }
        // ---------- H et I. Décisions H (02h40) et I (02h55) : le build se met à jour par GitHub seulement ; ce PC ne
        // donne plus rien à un autre PC (plus de partage) ; le passage de 1.5.x à 1.6.0 se fait par le lien seulement.

        // Les réglages d'un PC qui prenait ses mises à jour chez un autre PC en 1.5.x, et qui partageait lui-même dès
        // l'ouverture (« partage_auto: true », par Radmin VPN aussi) : écrits comme la 1.5.2 les écrit (reglages.json),
        // relus par le code de cet arbre. L'adresse de « l'autre PC » est un faux PC qui partage sur 127.0.0.1.
        static ReglagesAppli Reglages15x(string installation, int portPartage, string code)
        {
            string protege = "";
            try
            {
                Type t = typeof(ReglagesAppli).Assembly.GetType("Hnh.CodePartage");
                System.Reflection.MethodInfo m = t != null ? t.GetMethod("Proteger", new[] { typeof(string) }) : null;
                if (m != null) protege = (string)m.Invoke(null, new object[] { code });
            }
            catch (Exception) { }
            var o = new JsonObjet()
                .Avec("installation", installation)
                .Avec("source", "hnh://127.0.0.1:" + portPartage.ToString(CultureInfo.InvariantCulture))
                .Avec("partage_auto", true)
                .Avec("partage_code", protege)
                .Avec("partage_sel", "0123456789abcdef0123456789abcdef")
                .Avec("partage_vpn", "Radmin VPN")
                .Avec("code_reseau", protege)
                .Avec("source_reseau_ip", "127.0.0.1");
            Directory.CreateDirectory(Path.GetDirectoryName(ReglagesAppli.Fichier));
            File.WriteAllText(ReglagesAppli.Fichier, Json.Ecrire(o, true, false), new UTF8Encoding(false));
            return ReglagesAppli.Charger();
        }

        static string LancerPair(string exe, string arguments, string resultat, out int code)
        {
            code = -1;
            var psi = new ProcessStartInfo(exe, arguments) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe) };
            using (Process p = Process.Start(psi))
            {
                if (!p.WaitForExit(600000)) { try { p.Kill(); } catch { } return "(le pair 1.5.2 n'a pas fini en 10 min : arrêté)"; }
                code = p.ExitCode;
            }
            return File.Exists(resultat) ? File.ReadAllText(resultat, Encoding.UTF8).Trim() : "(pas de résultat)";
        }

        static string Dire(SondeReseau s) { List<string> v = s.Vus; return v.Count == 0 ? "rien" : string.Join(" ; ", v.Take(6)) + (v.Count > 6 ? " ; …" : ""); }

        static void DecisionH(string d, GitHubSimule g, string pubs, string exe, ManifestePublication m1, ManifestePublication m2, string pair, Func<byte[], byte[]> signer)
        {
            const string V4 = "HNH-2026.12.13.4";
            Http.BoucleLocale = true;
            Func<GitHubSimule.Demande, bool> contenu = x => x.Ecoute == "stockage" && x.Actif != null && x.Actif.Length == 64;
            Relais ancien = null;
            SondeReseau sonde = null;
            try
            {
                // Le faux PC qui partage : un port sur 127.0.0.1 qui compte les connexions et lit les verbes (rien derrière).
                ancien = new Relais(PortFerme());
                int[] github = { g.PortWeb, g.PortApi, g.PortStockage };
                sonde = new SondeReseau(new[] { g.PortWeb, g.PortApi, g.PortStockage, ancien.Port, Essais160.Garde != null ? Essais160.Garde.Port : 0 }, github);

                Titre("I0. La sonde du réseau voit ce que ce programme ouvre (un port d'essai ouvert 0,3 s, puis refermé)");
                var temoin = new TcpListener(IPAddress.Loopback, 0);
                temoin.Start();
                int portTemoin = ((IPEndPoint)temoin.LocalEndpoint).Port;
                int r0 = sonde.Releves;
                Thread.Sleep(300);
                temoin.Stop();
                bool vu = sonde.Vus.Contains("écoute TCP 127.0.0.1:" + portTemoin);
                Verif("la sonde a vu le port d'essai en écoute", vu && sonde.Releves > r0 + 5, "port " + portTemoin + " ; " + (sonde.Releves - r0) + " relevés ; " + Dire(sonde));
                sonde.Vider();

                // H1. Le jeu est installé, v1 en place, v2 publiée : GitHub seulement, quel que soit son état.
                Titre("H1. Jeu installé, v1 en place, v2 publiée, réglages 1.5.x (« partage_auto: true », Radmin) : GitHub seulement, quel que soit son état");
                string pcH = Path.Combine(d, "pc-h-jeu-installe");
                PoserJeu(pcH);
                ReglagesAppli r15 = Reglages15x(pcH, ancien.Port, "ABCDEFGH23");
                g.ViderReleases();
                g.AjouterRelease(V1, Path.Combine(pubs, V1));
                g.Public = true;
                EtatBuild h0 = Rejouer(() => Bouton(g, pcH, null, 0, 20, r15).Executer(new Suivi(), CancellationToken.None), e => e.Erreur == ErreurBuild.Occupe);
                Note("v1 posée par GitHub : " + h0);
                g.AjouterRelease(V2, Path.Combine(pubs, V2));
                var cas = new List<KeyValuePair<string, Action<bool>>>
                {
                    new KeyValuePair<string, Action<bool>>("GitHub injoignable (panne 503)", oui => g.Panne = oui ? 503 : 0),
                    new KeyValuePair<string, Action<bool>>("GitHub injoignable (muet)", oui => g.Muet = oui),
                    new KeyValuePair<string, Action<bool>>("GitHub limite (403, X-RateLimit-Remaining: 0)", oui => { g.LimiteSite = oui; g.LimiteStatut = oui ? 403 : 0; g.ResetEpoch = oui ? (long)(DateTime.UtcNow.AddMinutes(10) - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds : 0; }),
                    new KeyValuePair<string, Action<bool>>("GitHub limite (429, Retry-After 120)", oui => { g.LimiteSite = oui; g.LimiteStatut = oui ? 429 : 0; g.RetryAfterS = oui ? 120 : 0; })
                };
                foreach (var c in cas)
                {
                    ancien.Remettre();
                    sonde.Vider();
                    g.Effacer();
                    c.Value(true);
                    var sw = Stopwatch.StartNew();
                    EtatBuild v = Rejouer(() => Bouton(g, pcH, null, 0, 20, r15).Verifier(CancellationToken.None), e => e.Erreur == ErreurBuild.Occupe);
                    double sv = sw.Elapsed.TotalSeconds;
                    int nv = g.Demandes().Count;
                    EtatBuild x = Rejouer(() => Bouton(g, pcH, null, 0, 20, r15).Executer(new Suivi(), CancellationToken.None), e => e.Erreur == ErreurBuild.Occupe);
                    int nx = g.Demandes().Count - nv;
                    c.Value(false);
                    PublicationLocale en = MajDepot.Installee(pcH);
                    Verif(c.Key + " : v1 reste en place (elle se lance), en 5 s au plus, sans boucle ; aucune connexion ailleurs qu'au faux GitHub ; aucun port ouvert",
                        en != null && en.M.Version == V1 && v.VersionInstallee == V1 && (v.Etape == EtapeBuild.Injoignable || v.Etape == EtapeBuild.LimiteGitHub) && sv <= 5.5 && nv <= 2 && nx <= 2 && ancien.Connexions == 0 && sonde.Vus.Count == 0,
                        "vérification : " + v + " (" + sv.ToString("0.0", Texte.Inv) + " s, " + nv + " demande(s) à GitHub) ; clic : " + x + " (" + nx + ") ; ancien PC qui partage : " + ancien.Connexions + " connexion(s) ; sonde : " + Dire(sonde));
                }
                ancien.Remettre();
                sonde.Vider();
                g.Effacer();
                EtatBuild h1 = Rejouer(() => Bouton(g, pcH, null, 0, 20, r15).Executer(new Suivi(), CancellationToken.None), e => e.Erreur == ErreurBuild.Occupe);
                Verif("GitHub joignable : v2 par GitHub, conforme ; aucune connexion ailleurs qu'au faux GitHub ; aucun port ouvert", h1.Etape == EtapeBuild.AJour && Ecarts(pcH, m2) == "conforme" && ancien.Connexions == 0 && sonde.Vus.Count == 0,
                    h1 + " ; ancien PC qui partage : " + ancien.Connexions + " connexion(s) [" + ancien.VerbesVus + "] ; sonde : " + Dire(sonde));
                sonde.Vider();
                EtatBuild h2 = Rejouer(() => Bouton(g, pcH, null, 0, 20, r15).VerifierFichiers(new Suivi(), CancellationToken.None), e => e.Erreur == ErreurBuild.Occupe);
                Verif("« Vérifier les fichiers » : à jour ; aucune connexion ailleurs qu'au faux GitHub", h2.Etape == EtapeBuild.AJour && ancien.Connexions == 0 && sonde.Vus.Count == 0, h2 + " ; sonde : " + Dire(sonde));

                // M2 (revue de la 1.6.0 ; le dépôt est public) : une DLL d'empreinte inconnue ne part jamais sur GitHub sans bruit.
                Titre("M2. Une DLL d'empreinte inconnue dans le paquet : publication refusée, aucun manifeste écrit");
                string pM2 = Path.Combine(d, "paquets", "v2-dll-inconnue"), sM2 = Path.Combine(d, "publi-dll-inconnue");
                CopierDossier(Path.Combine(d, "paquets", "v2"), pM2);
                Remplir(P(pM2, "outil/vodka/inconnu/x.dll"), 4096 + 5, 43);
                EcrireTexte(P(pM2, "outil/vodka/inconnu/LICENSE.txt"), "Licence d'essai.\r\n");
                BilanPublication bM2 = Publication.Preparer(new OptionsPublication { Paquet = pM2, Sortie = sM2, Version = V4, Base = "essai", Signer = signer }, CancellationToken.None);
                Verif("refusée : x.dll nommée (empreinte inconnue) ; aucun manifeste", !bM2.Reussi
                    && bM2.Refus.Any(rf => rf.StartsWith("outil/vodka/inconnu/x.dll : ", StringComparison.Ordinal) && rf.Contains("empreinte inconnue"))
                    && !File.Exists(Path.Combine(sM2, ManifestePublication.NomFichier)), bM2.Message + " | " + string.Join(" | ", bM2.Refus));

                // M6 (revue de la 1.6.0) : un launcher dont la mise en place a déjà échoué ici n'est plus reproposé tout seul.
                Titre("M6. Mise en place d'un nouveau launcher déjà échouée : plus reproposée à chaque ouverture");
                string shaM6a = new string('a', 64), shaM6b = new string('b', 64);
                var rM6echec = new ReglagesAppli { MajEchoueeVersion = "9.9.9", MajEchoueeSha = shaM6a, MajEchoueeRaison = "le nouveau launcher n'a pas démarré." };
                var rM6cours = new ReglagesAppli { MajEchoueeVersion = "9.9.9", MajEchoueeSha = shaM6a, MajEchoueeRaison = MajLanceur.EnCours };
                Verif("échec noté pour ce launcher : pas reproposé ; un autre launcher, une mise en place en cours ou aucun réglage : proposé",
                    MajLanceur.DejaEchouee(rM6echec, shaM6a) && !MajLanceur.DejaEchouee(rM6echec, shaM6b) && !MajLanceur.DejaEchouee(rM6cours, shaM6a) && !MajLanceur.DejaEchouee(null, shaM6a));

                // H1 ter. Seuls les fichiers « depot » changés viennent, et de GitHub ; un fichier « partage » (s'il y en a
                // encore dans cet arbre) ne vient de personne.
                Titre("H1 ter. v4 change un fichier « depot » (et ajoute un fichier tiré du jeu) : seul le contenu changé vient, de GitHub");
                string p4 = Path.Combine(d, "paquets", "v4");
                CopierDossier(Path.Combine(d, "paquets", "v2"), p4);
                const string relPartage = "outil/vodka/shader-replace/tire-du-jeu.bin";
                var o4 = new OptionsPublication { Paquet = p4, Sortie = Path.Combine(pubs, V4), Version = V4, Base = "essai", Signer = signer };
                System.Reflection.FieldInfo champ = typeof(OptionsPublication).GetField("CheminsDuPartage");
                if (champ != null) { Remplir(P(p4, relPartage), 200 * 1024 + 3, 41); champ.SetValue(o4, new List<string> { relPartage }); }
                else Note("(cet arbre ne connaît plus les fichiers « partage » : seul le contenu changé est essayé)");
                Remplir(P(p4, "outil/vodka/donnees-essai.bin"), 3 * Mo + 9, 42);
                BilanPublication b4 = Publication.Preparer(o4, CancellationToken.None);
                ManifestePublication m4 = b4.M;
                FichierPublie fd = m4 != null ? m4.Chercher("outil/vodka/donnees-essai.bin") : null;
                FichierPublie fp = m4 != null && champ != null ? m4.Chercher(relPartage) : null;
                System.Reflection.PropertyInfo estPartage = typeof(FichierPublie).GetProperty("EstDuPartage");
                bool fpPartage = fp != null && estPartage != null && (bool)estPartage.GetValue(fp);
                Verif("v4 préparée" + (champ != null ? " ; le fichier tiré du jeu y est marqué « partage »" : ""), b4.Reussi && fd != null && (champ == null || fpPartage), b4.Message);
                if (b4.Reussi && fd != null)
                {
                    g.AjouterRelease(V4, Path.Combine(pubs, V4));
                    ancien.Remettre();
                    sonde.Vider();
                    g.Effacer();
                    EtatBuild h4 = Rejouer(() => Bouton(g, pcH, null, 0, 20, r15).Executer(new Suivi(), CancellationToken.None), e => e.Erreur == ErreurBuild.Occupe);
                    var dem = new HashSet<string>(g.Demandes(contenu).Select(x => x.Actif));
                    PublicationLocale en4 = MajDepot.Installee(pcH);
                    Verif("à GitHub, le seul contenu changé" + (fp != null ? " ; le fichier « partage » n'est demandé à personne" : "") + " ; aucune connexion ailleurs qu'au faux GitHub",
                        dem.Count == 1 && dem.Contains(fd.Sha256) && (fp == null || !dem.Contains(fp.Sha256)) && ancien.Connexions == 0 && sonde.Vus.Count == 0,
                        h4 + " ; " + dem.Count + " contenu(s) demandé(s) ; en place : " + (en4 != null ? en4.M.Version : "rien") + (fp != null ? " ; fichier « partage » posé : " + (File.Exists(P(pcH, relPartage)) ? "oui" : "non") : "") + " ; sonde : " + Dire(sonde));
                    g.ViderReleases();
                    g.AjouterRelease(V1, Path.Combine(pubs, V1));
                    g.AjouterRelease(V2, Path.Combine(pubs, V2));
                }

                // H2. Le passage unique de 1.5.x à 1.6.0, par le lien seulement.
                Titre("H2. Le passage d'un PC en 1.5.x à 1.6.0, par le lien seulement : releases/latest/download/HNH.Launcher.exe, puis le build par GitHub");
                FichierPublie lanceur = m2.Chercher(Appli.NomExe);
                if (lanceur == null) Note("publication sans launcher (pas de --exe-launcher) : passage par le lien non essayé");
                else
                {
                    GitHubSimule.Release r2 = g.Derniere;
                    g.AjouterActif(r2, "HNH.Launcher.exe", exe);
                    string lien = g.Web + "/" + GitHubSimule.Depot + "/releases/latest/download/HNH.Launcher.exe";
                    Brut b1 = Demander(lien);
                    Brut b2 = b1.Statut == 302 ? Demander(b1.Entete("Location")) : b1;
                    Brut b3 = b2.Statut == 302 ? Demander(b2.Entete("Location")) : b2;
                    Verif("le lien releases/latest/download/HNH.Launcher.exe donne le launcher de la dernière publication (même SHA-256) ; la release doit porter cet actif", b3.Statut == 200 && Hachage.Octets(b3.Corps) == lanceur.Sha256,
                        b1.Statut + " > " + b2.Statut + " > " + b3.Statut + ", " + b3.Corps.Length + " octets");
                    // Le PC en 1.5.x : v1 posée par le code de la 1.5.2 (le programme pair), sinon par celui de cet arbre.
                    string pcL = Path.Combine(d, "pc-15x-lien");
                    PoserJeu(pcL);
                    string dossierV1 = Path.Combine(d, "publications-v1-seule");
                    CopierDossier(Path.Combine(pubs, V1), Path.Combine(dossierV1, V1));
                    if (pair.Length > 0 && File.Exists(pair))
                    {
                        string res = Path.Combine(d, "pair-v1.txt"), ligneCle = Signatures.EcrireCle("essai-github", Signatures.ClesEssai[0].Public);
                        int cp;
                        string tp = LancerPair(pair, "--client-maj-essai --dossier \"" + Path.Combine(d, Essais160.Marque + "-pair-1") + "\" --racine \"" + pcL + "\" --depot-dossier \"" + dossierV1 + "\" --cle-essai \"" + ligneCle + "\" --resultat \"" + res + "\"", res, out cp);
                        Verif("le code de la 1.5.2 pose v1 (comme un PC encore en 1.5.x)", cp == 0 && tp.StartsWith("REUSSI", StringComparison.Ordinal) && Ecarts(pcL, m1) == "conforme", tp);
                    }
                    else
                    {
                        Note("pas de programme 1.5.2 (--pair-152) : v1 posée par le code de cet arbre, depuis un dossier de publications");
                        Rejouer(() => MajDepot.MettreAJour(pcL, new DepotDossier(dossierV1), false, new Suivi(), CancellationToken.None), OccM);
                    }
                    ReglagesAppli rl = Reglages15x(pcL, ancien.Port, "ABCDEFGH23");
                    ancien.Remettre();
                    sonde.Vider();
                    g.Effacer();
                    EtatBuild l1 = Rejouer(() => Bouton(g, pcL, null, 0, 20, rl).Executer(new Suivi(), CancellationToken.None), e => e.Erreur == ErreurBuild.Occupe);
                    Verif("le launcher 1.6.0 (posé à la main) met ce PC à jour par GitHub : v2 conforme ; aucune connexion ailleurs qu'au faux GitHub (ni PUBLICATION, ni rien) ; aucun port ouvert",
                        l1.Etape == EtapeBuild.AJour && Ecarts(pcL, m2) == "conforme" && ancien.Connexions == 0 && sonde.Vus.Count == 0,
                        l1 + " ; ancien PC qui partage : " + ancien.Connexions + " connexion(s) [" + ancien.VerbesVus + "] ; sonde : " + Dire(sonde));
                }

                Titre("H3. publier.ps1 refuse une publication qui change un fichier « partage »");
                Note("pas dans ce programme : publier.ps1 (T3), avec la décision I (plus de fichiers « partage » ?) ; essai à brancher sur essai-publier.ps1 quand le refus y sera.");
            }
            finally
            {
                g.Muet = false;
                g.Panne = 0;
                g.LimiteStatut = 0;
                g.LimiteSite = false;
                g.RetryAfterS = 0;
                g.ResetEpoch = 0;
                if (sonde != null) sonde.Dispose();
                if (ancien != null) ancien.Dispose();
                try { File.Delete(ReglagesAppli.Fichier); } catch { }
                Http.BoucleLocale = false;
            }
        }

        // ---------- J. Correctif 1.6.2 : game-dir.txt après HNH build venu de GitHub ----------

        // Un PC neuf où le jeu est déjà en place ; HNH build vient du faux GitHub par l'onglet « Télécharger le build » (le moteur,
        // comme PagesBuildGitHub.ExecuterBuild). Avant la 1.6.2, rien n'écrivait game-dir.txt sur ce chemin, et le jeu ne se lançait
        // pas (« Il manque : game-dir.txt. »). La publication d'essai a un dossier outil/vodka/VODKA, comme la vraie. (Les noms
        // sont écrits en clair : ce fichier se compile aussi sur des arbres plus anciens, où cet essai doit échouer.)
        static void CorrectifGameDir(string d, GitHubSimule g, string pubs, Func<byte[], byte[]> signer)
        {
            const string V5 = "HNH-2026.12.13.5";
            Titre("J. Correctif 1.6.2 : PC neuf, le jeu en place, HNH build depuis le faux GitHub par l'onglet « Télécharger le build » : game-dir.txt à la fin");
            Http.BoucleLocale = true;
            Func<Diagnostic> materielAvant = InstallUnClic.MaterielEssai;
            // (Le profil de ce PC : le matériel d'un autre PC d'essai, jamais celui de ce PC.)
            InstallUnClic.MaterielEssai = () =>
            {
                var dg = new Diagnostic { Coeurs = 6, CoeursRapides = 0, RamInstallee = 16L << 30 };
                dg.Choisie = new CarteGraphique { Nom = "NVIDIA GeForce RTX 3060 Ti (essai)", Fabricant = "nvidia", Materielle = true, MemoireDediee = 8L << 30 };
                dg.Cartes.Add(dg.Choisie);
                return dg;
            };
            try
            {
                string p5 = Path.Combine(d, "paquets", "v5");
                CopierDossier(Path.Combine(d, "paquets", "v2"), p5);
                EcrireTexte(P(p5, "outil/vodka/VODKA/LISEZ-MOI-essai.txt"), "Publication d'essai : le dossier VODKA de HNH build.\r\n");
                BilanPublication b5 = Publier(p5, Path.Combine(pubs, V5), V5, signer);
                Verif("publication d'essai " + V5 + " préparée, avec un dossier outil/vodka/VODKA", b5.Reussi, b5.Message);
                if (!b5.Reussi) return;
                g.Public = true;
                g.ViderReleases();
                g.AjouterRelease(V5, Path.Combine(pubs, V5));
                g.Effacer();
                string pc = Path.Combine(d, "pc-neuf-avec-jeu-162");
                PoserJeu(pc);
                string jeu = Path.Combine(pc, InstallJeu.DossierJeu);
                File.Copy(Chemins.Exe, Path.Combine(jeu, "game_scarlett_master.exe"), true);   // (un vrai programme, celui-ci, jamais lancé)
                int nJeu;
                string jeuAvant = Liste(jeu, true, out nJeu);
                string paquet = P(pc, "outil/vodka"), gd = Path.Combine(paquet, "game-dir.txt"), pci = Path.Combine(paquet, InstallUnClic.ProfilPc.NomFichier);
                Verif("avant : le jeu est là, rien d'autre (ni outil\\vodka, ni game-dir.txt)", File.Exists(Path.Combine(jeu, "game_scarlett_master.exe")) && !Directory.Exists(paquet) && MajDepot.Installee(pc) == null);
                EtatBuild e = Rejouer(() => Bouton(g, pc).Executer(new Suivi(), CancellationToken.None), Occ);
                Verif("HNH build " + V5 + " installé depuis le faux GitHub : à jour, le jeu vu, conforme (SHA-256 relus)",
                    e.Etape == EtapeBuild.AJour && e.JeuPresent && e.VersionInstallee == V5 && Ecarts(pc, b5.M) == "conforme", e + " ; " + Ecarts(pc, b5.M));
                byte[] o = File.Exists(gd) ? File.ReadAllBytes(gd) : new byte[0];
                Verif("game-dir.txt est là à la fin : « " + jeu + " », puis CRLF, en UTF-8 sans marque",
                    o.SequenceEqual(new UTF8Encoding(false).GetBytes(jeu + "\r\n")), File.Exists(gd) ? o.Length + " octets : « " + Encoding.UTF8.GetString(o).Replace("\r\n", "\\r\\n") + " »" : "absent");
                string profil = File.Exists(pci) ? File.ReadAllText(pci, Encoding.ASCII) : "";
                Verif("le profil de ce PC (hnh-pc.ini), qui manquait, est écrit aussi (matériel d'essai : Series S, 6 fils)",
                    profil.Contains("\r\nconsole=series-s\r\nsubrender_workers=6\r\n"), profil.Length > 0 ? profil.Replace("\r\n", " | ") : "absent");
                PaquetVodka pv = Vodka.Lire("vodka-publie", paquet, Vodka.NomPublie);
                Verif("le paquet ne dit plus « Il manque : game-dir.txt » (il ne lui manque que ce que la publication d'essai n'a pas)",
                    !pv.Manques.Contains("game-dir.txt") && pv.Manques.All(x => x.StartsWith(@"VODKA\", StringComparison.Ordinal)) && Chemins.Memes(pv.DossierJeu, jeu), "manque : " + string.Join(", ", pv.Manques));
                int nJeu2;
                Verif("le jeu n'est pas touché (noms, tailles, dates, SHA-256)", Liste(jeu, true, out nJeu2) == jeuAvant && nJeu2 == nJeu, nJeu + " fichiers");
                Verif("ni game-dir.txt ni hnh-pc.ini ne sont demandés au faux GitHub ni dans la publication", b5.M.Chercher("outil/vodka/game-dir.txt") == null && b5.M.Chercher("outil/vodka/hnh-pc.ini") == null
                    && g.Demandes(x => x.Chemin.IndexOf("game-dir", StringComparison.OrdinalIgnoreCase) >= 0 || x.Chemin.IndexOf("hnh-pc", StringComparison.OrdinalIgnoreCase) >= 0).Count == 0);
            }
            finally
            {
                InstallUnClic.MaterielEssai = materielAvant;
                Http.BoucleLocale = false;
            }
        }
#endif
    }
}
#endif
