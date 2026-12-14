// HNH Launcher 1.6.0 : un faux GitHub sur 127.0.0.1, et les essais du moteur GitHub (T1), sans Internet.
//   "HNH Launcher.exe" --essai-moteur-github <dossier> [--runtimes <dossier de VODKA : D3D12, dlss, fsr, lus seulement>]
// Le faux GitHub a quatre écoutes sur 127.0.0.1 (un port chacune, donc quatre « origines ») : le site (github.com),
// l'API (api.github.com), le stockage des fichiers (objects.githubusercontent.com) et les sources officielles des
// runtimes (NuGet, dépôts de NVIDIA et d'AMD). Cas joués : dépôt public, dépôt privé (404), connexion de ce PC, jeton
// révoqué (401), compte sans accès, limite (403), GitHub muet, redirections, reprise par Range, coupure, fichier
// abîmé, signature fausse, mauvais signataire Authenticode, partie en cours, pause, connexion par code.
// Aucun programme n'est lancé ; les runtimes sont de vraies copies (jamais de faux programme dans un arbre d'essai) ;
// les clés de signature sont éphémères. Tout ce que l'essai écrit reste dans <dossier> (Programme.cs).
// Résultat : <dossier>\essai-moteur-github-resultat.txt ; code de sortie : le nombre de contrôles en échec.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Hnh
{
    sealed class RequeteFaux
    {
        public string Serveur = "", Methode = "", Chemin = "", Requete = "";
        public readonly Dictionary<string, string> Entetes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public byte[] Corps = new byte[0];

        public string Entete(string n) { string v; return Entetes.TryGetValue(n, out v) ? v : null; }

        // « Range: bytes=N- » : N ; 0 sinon.
        public long Debut
        {
            get
            {
                string r = Entete("Range");
                long n;
                if (r == null || !r.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase)) return 0;
                string x = r.Substring(6);
                int t = x.IndexOf('-');
                return t > 0 && long.TryParse(x.Substring(0, t), NumberStyles.None, CultureInfo.InvariantCulture, out n) ? n : 0;
            }
        }
    }

    sealed class ReponseFaux
    {
        public int Statut = 200;
        public readonly List<KeyValuePair<string, string>> Entetes = new List<KeyValuePair<string, string>>();
        public byte[] Corps = new byte[0];
        public long CouperApres = -1;     // n'envoie que ces octets du corps, puis coupe la connexion
        public bool Muet;                 // ne répond jamais
        public int LentMs;                // pause après chaque bloc de 64 Kio (téléchargement lent)

        public ReponseFaux Avec(string n, string v) { Entetes.Add(new KeyValuePair<string, string>(n, v)); return this; }
    }

    sealed class FauxGitHub : IDisposable
    {
        sealed class Ecoute
        {
            public string Nom;
            public TcpListener L;
            public Func<RequeteFaux, ReponseFaux> Gestion;
            public int Port;
        }

        readonly List<Ecoute> ecoutes = new List<Ecoute>();
        readonly CancellationTokenSource fin = new CancellationTokenSource();
        public readonly ConcurrentQueue<RequeteFaux> Vues = new ConcurrentQueue<RequeteFaux>();

        public int Ouvrir(string nom, Func<RequeteFaux, ReponseFaux> gestion)
        {
            var e = new Ecoute { Nom = nom, Gestion = gestion, L = new TcpListener(IPAddress.Loopback, 0) };
            e.L.Start();
            e.Port = ((IPEndPoint)e.L.LocalEndpoint).Port;
            new Thread(() => Accepter(e)) { IsBackground = true, Name = "faux-github-" + nom }.Start();
            ecoutes.Add(e);
            return e.Port;
        }

        void Accepter(Ecoute e)
        {
            while (!fin.IsCancellationRequested)
            {
                TcpClient c;
                try { c = e.L.AcceptTcpClient(); }
                catch { return; }
                ThreadPool.QueueUserWorkItem(_ => Servir(e, c));
            }
        }

        void Servir(Ecoute e, TcpClient c)
        {
            try
            {
                c.ReceiveTimeout = 15000;
                c.SendTimeout = 15000;
                NetworkStream s = c.GetStream();
                RequeteFaux q = Lire(s, e.Nom);
                if (q == null) return;
                Vues.Enqueue(q);
                ReponseFaux r;
                try { r = e.Gestion(q) ?? new ReponseFaux { Statut = 404 }; }
                catch (Exception x) { r = new ReponseFaux { Statut = 500, Corps = Encoding.UTF8.GetBytes(x.Message) }; }
                if (r.Muet) { fin.Token.WaitHandle.WaitOne(60000); return; }
                Ecrire(s, q, r, c);
            }
            catch (IOException) { }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
            finally { try { c.Close(); } catch { } }
        }

        static RequeteFaux Lire(NetworkStream s, string serveur)
        {
            var tete = new List<byte>();
            int b;
            while ((b = s.ReadByte()) >= 0)
            {
                tete.Add((byte)b);
                int n = tete.Count;
                if (n >= 4 && tete[n - 4] == 13 && tete[n - 3] == 10 && tete[n - 2] == 13 && tete[n - 1] == 10) break;
                if (n > 65536) return null;
            }
            if (tete.Count < 4) return null;
            string[] lignes = Encoding.ASCII.GetString(tete.ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] premiere = lignes[0].Split(' ');
            if (premiere.Length < 2) return null;
            var q = new RequeteFaux { Serveur = serveur, Methode = premiere[0] };
            string cible = premiere[1];
            int i = cible.IndexOf('?');
            q.Chemin = Uri.UnescapeDataString(i >= 0 ? cible.Substring(0, i) : cible);
            q.Requete = i >= 0 ? cible.Substring(i + 1) : "";
            for (int k = 1; k < lignes.Length; k++)
            {
                int p = lignes[k].IndexOf(':');
                if (p > 0) q.Entetes[lignes[k].Substring(0, p).Trim()] = lignes[k].Substring(p + 1).Trim();
            }
            int longueur;
            string lg = q.Entete("Content-Length");
            if (lg != null && int.TryParse(lg, out longueur) && longueur > 0 && longueur < (1 << 20))
            {
                q.Corps = new byte[longueur];
                int lu = 0;
                while (lu < longueur)
                {
                    int n = s.Read(q.Corps, lu, longueur - lu);
                    if (n <= 0) break;
                    lu += n;
                }
            }
            return q;
        }

        static void Ecrire(NetworkStream s, RequeteFaux q, ReponseFaux r, TcpClient c)
        {
            var t = new StringBuilder();
            t.Append("HTTP/1.1 ").Append(r.Statut).Append(' ').Append(r.Statut == 200 ? "OK" : r.Statut == 206 ? "Partial Content" : r.Statut == 302 ? "Found" : r.Statut == 404 ? "Not Found" : "Status").Append("\r\n");
            foreach (KeyValuePair<string, string> h in r.Entetes) t.Append(h.Key).Append(": ").Append(h.Value).Append("\r\n");
            t.Append("Content-Length: ").Append(r.Corps.Length).Append("\r\n");
            t.Append("Connection: close\r\n\r\n");
            byte[] e = Encoding.ASCII.GetBytes(t.ToString());
            s.Write(e, 0, e.Length);
            if (q.Methode == "HEAD") { s.Flush(); return; }
            long n = r.CouperApres >= 0 ? Math.Min(r.CouperApres, r.Corps.Length) : r.Corps.Length;
            for (long fait = 0; fait < n;)
            {
                int bloc = (int)Math.Min(65536, n - fait);
                s.Write(r.Corps, (int)fait, bloc);
                fait += bloc;
                if (r.LentMs > 0) Thread.Sleep(r.LentMs);
            }
            s.Flush();
            if (r.CouperApres >= 0) c.Client.LingerState = new LingerOption(true, 0);   // (coupure franche : RST)
        }

        // Un fichier, avec la reprise (Range : 206 et Content-Range).
        public static ReponseFaux Donnees(RequeteFaux q, byte[] d)
        {
            long debut = q.Debut;
            if (debut <= 0) return new ReponseFaux { Corps = d }.Avec("Content-Type", "application/octet-stream").Avec("Accept-Ranges", "bytes");
            if (debut >= d.Length) return new ReponseFaux { Statut = 416 }.Avec("Content-Range", "bytes */" + d.Length);
            byte[] reste = new byte[d.Length - debut];
            Array.Copy(d, debut, reste, 0, reste.Length);
            return new ReponseFaux { Statut = 206, Corps = reste }.Avec("Content-Range", "bytes " + debut + "-" + (d.Length - 1) + "/" + d.Length).Avec("Accept-Ranges", "bytes");
        }

        public static ReponseFaux Json(string texte, int statut = 200)
        {
            return new ReponseFaux { Statut = statut, Corps = Encoding.UTF8.GetBytes(texte) }.Avec("Content-Type", "application/json; charset=utf-8");
        }

        public List<RequeteFaux> Liste(string serveur) { return Vues.Where(v => v.Serveur == serveur).ToList(); }

        public void Dispose()
        {
            fin.Cancel();
            foreach (Ecoute e in ecoutes) { try { e.L.Stop(); } catch { } }
        }
    }

    static class EssaiMoteurGitHub
    {
        static readonly StringBuilder sortie = new StringBuilder();
        static int echecs, reussis;
        static string fichierResultat;

        static void Ecrire(string ligne)
        {
            sortie.AppendLine(ligne);
            Journal.Info("ESSAI-MOTEUR-GITHUB " + ligne);
            try { File.WriteAllText(fichierResultat, sortie.ToString(), new UTF8Encoding(true)); } catch { }
        }

        static void Titre(string t) { Ecrire(""); Ecrire("== " + t + " =="); }

        static bool Verif(string nom, bool bon, string detail = "")
        {
            if (bon) reussis++; else echecs++;
            Ecrire((bon ? "OK    " : "ECHEC ") + nom + (string.IsNullOrEmpty(detail) ? "" : " : " + detail));
            return bon;
        }

        const string Proprio = "proprio-essai", NomDepot = "hnh-build", Depot = Proprio + "/" + NomDepot;
        const string V1 = "HNH-2026.12.13.1", V2 = "HNH-2026.12.13.2", V3 = "HNH-2026.12.13.3", V4 = "HNH-2026.12.13.4", V5 = "HNH-2026.12.13.5", V6 = "HNH-2026.12.13.6", V7 = "HNH-2026.12.13.7", V8 = "HNH-2026.12.13.8", V9 = "HNH-2026.12.13.9";
        const string ClientIdFaux = "Iv1.essai0123456789";

        sealed class Scenario
        {
            public string Etiquette = "v1.6.0-essai";
            public volatile bool Prive, SansManifeste, SansRelease, Muet;
            public int ApiSansJeton;
            public string JetonBon, JetonSansAcces, JetonRevoque;
            public byte[] Manifeste, Signature;
            public readonly ConcurrentDictionary<string, byte[]> Contenus = new ConcurrentDictionary<string, byte[]>(StringComparer.Ordinal);
            public readonly ConcurrentDictionary<string, int> Couper = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
            public readonly ConcurrentDictionary<string, int> Abimer = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
            public readonly ConcurrentDictionary<string, byte[]> Officiels = new ConcurrentDictionary<string, byte[]>(StringComparer.Ordinal);
            public readonly ConcurrentDictionary<string, string> Redirections = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
            public readonly ConcurrentDictionary<string, byte[]> Autres = new ConcurrentDictionary<string, byte[]>(StringComparer.Ordinal);   // (1.6.1) les manifestes des autres builds
            public int Limiter;
            public int LentMs;
            public int AuthStockage, AuthSite, Sondages;
            public long OctetsServis;
            public int ActifsDansRelease = 2;
            public string JetonDonne = "ghu_" + new string('e', 36);
            public string Web, Stockage;

            public List<string> Actifs()
            {
                var l = new List<string>();
                if (!SansManifeste) l.Add(ManifestePublication.NomFichier);
                l.Add(ManifestePublication.NomSignature);
                l.AddRange(Autres.Keys.OrderBy(x => x, StringComparer.Ordinal));
                l.AddRange(Contenus.Keys.OrderBy(x => x, StringComparer.Ordinal));
                return l;
            }

            public byte[] Octets(string nom)
            {
                if (nom == ManifestePublication.NomFichier) return SansManifeste ? null : Manifeste;
                if (nom == ManifestePublication.NomSignature) return Signature;
                byte[] d;
                if (Autres.TryGetValue(nom, out d)) return d;
                return Contenus.TryGetValue(nom, out d) ? d : null;
            }

            public string NomActif(long id)
            {
                List<string> l = Actifs();
                long i = id - 1000;
                return i >= 0 && i < l.Count ? l[(int)i] : null;
            }
        }

        static string Epoch(DateTime t) { return ((long)(t - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds).ToString(CultureInfo.InvariantCulture); }

        static ReponseFaux Site(Scenario sc, RequeteFaux q)
        {
            if (q.Entete("Authorization") != null) Interlocked.Increment(ref sc.AuthSite);
            if (sc.Muet) return new ReponseFaux { Muet = true };
            string pre = "/" + Depot + "/";
            if (q.Methode == "POST" && q.Chemin == "/login/device/code")
            {
                string corps = Encoding.ASCII.GetString(q.Corps);
                if (!corps.Contains("client_id=" + Uri.EscapeDataString(ClientIdFaux))) return FauxGitHub.Json("{\"error\":\"unauthorized_client\"}");
                return FauxGitHub.Json("{\"device_code\":\"dc-essai-0123456789abcdef\",\"user_code\":\"WDJB-MJHT\",\"verification_uri\":\"" + sc.Web + "/login/device\",\"expires_in\":900,\"interval\":5}");
            }
            if (q.Methode == "POST" && q.Chemin == "/login/oauth/access_token")
            {
                string corps = Encoding.ASCII.GetString(q.Corps);
                if (!corps.Contains("device_code=dc-essai-0123456789abcdef") || !corps.Contains("grant_type=" + Uri.EscapeDataString("urn:ietf:params:oauth:grant-type:device_code")))
                    return FauxGitHub.Json("{\"error\":\"incorrect_device_code\"}");
                int n = Interlocked.Increment(ref sc.Sondages);
                if (n <= 2) return FauxGitHub.Json("{\"error\":\"authorization_pending\"}");
                if (n == 3) return FauxGitHub.Json("{\"error\":\"slow_down\",\"interval\":10}");
                return FauxGitHub.Json("{\"access_token\":\"" + sc.JetonDonne + "\",\"token_type\":\"bearer\",\"scope\":\"\"}");
            }
            if (sc.Prive) return new ReponseFaux { Statut = 404 };
            if (sc.Limiter > 0 && q.Chemin.StartsWith(pre + "releases/", StringComparison.Ordinal))
            {
                Interlocked.Decrement(ref sc.Limiter);
                return new ReponseFaux { Statut = 403 }.Avec("X-RateLimit-Remaining", "0").Avec("X-RateLimit-Reset", Epoch(DateTime.UtcNow.AddSeconds(2)));
            }
            string derniere = pre + "releases/latest/download/";
            if (q.Chemin.StartsWith(derniere, StringComparison.Ordinal))
            {
                if (sc.SansRelease) return new ReponseFaux { Statut = 404 };
                return new ReponseFaux { Statut = 302 }.Avec("Location", sc.Web + pre + "releases/download/" + sc.Etiquette + "/" + q.Chemin.Substring(derniere.Length));
            }
            string parEtiquette = pre + "releases/download/" + sc.Etiquette + "/";
            if (q.Chemin.StartsWith(parEtiquette, StringComparison.Ordinal))
            {
                string nom = q.Chemin.Substring(parEtiquette.Length);
                if (sc.Octets(nom) == null) return new ReponseFaux { Statut = 404 };
                return new ReponseFaux { Statut = 302 }.Avec("Location", sc.Stockage + "/s/" + sc.Etiquette + "/" + nom + "?X-Amz-Signature=essai&X-Amz-Expires=300");
            }
            return new ReponseFaux { Statut = 404 };
        }

        static ReponseFaux Api(Scenario sc, RequeteFaux q)
        {
            string auth = q.Entete("Authorization");
            string jeton = auth != null && auth.StartsWith("Bearer ", StringComparison.Ordinal) ? auth.Substring(7) : null;
            if (jeton != null && jeton == sc.JetonRevoque) return FauxGitHub.Json("{\"message\":\"Bad credentials\"}", 401);
            string pre = "/repos/" + Depot;
            // (Sans jeton, GitHub dit seulement si le dépôt est public : 200, ou 404.)
            if (jeton == null && q.Chemin == pre && !sc.Prive) { Interlocked.Increment(ref sc.ApiSansJeton); return FauxGitHub.Json("{\"id\":1,\"private\":false}"); }
            if (jeton == null) Interlocked.Increment(ref sc.ApiSansJeton);
            if (jeton == null || jeton != sc.JetonBon) return FauxGitHub.Json("{\"message\":\"Not Found\"}", 404);
            if (q.Chemin == pre) return FauxGitHub.Json("{\"id\":1,\"private\":true}");
            List<string> actifs = sc.Actifs();
            if (q.Chemin == pre + "/releases/latest")
            {
                if (sc.SansRelease) return FauxGitHub.Json("{\"message\":\"Not Found\"}", 404);
                var a = new StringBuilder();
                for (int i = 0; i < actifs.Count && i < sc.ActifsDansRelease; i++) a.Append(i > 0 ? "," : "").Append("{\"id\":").Append(1000 + i).Append(",\"name\":\"").Append(actifs[i]).Append("\"}");
                return FauxGitHub.Json("{\"id\":77,\"tag_name\":\"" + sc.Etiquette + "\",\"assets\":[" + a + "]}");
            }
            if (q.Chemin == pre + "/releases/77/assets")
            {
                System.Text.RegularExpressions.Match mp = System.Text.RegularExpressions.Regex.Match("&" + q.Requete, "&page=([0-9]+)");
                int page = mp.Success ? int.Parse(mp.Groups[1].Value, CultureInfo.InvariantCulture) : 1;
                var a = new StringBuilder();
                if (page == 1) for (int i = 0; i < actifs.Count; i++) a.Append(i > 0 ? "," : "").Append("{\"id\":").Append(1000 + i).Append(",\"name\":\"").Append(actifs[i]).Append("\"}");
                return FauxGitHub.Json("[" + a + "]");
            }
            string parId = pre + "/releases/assets/";
            if (q.Chemin.StartsWith(parId, StringComparison.Ordinal))
            {
                long id;
                if (q.Entete("Accept") != "application/octet-stream" || !long.TryParse(q.Chemin.Substring(parId.Length), out id) || sc.NomActif(id) == null) return FauxGitHub.Json("{\"message\":\"Not Found\"}", 404);
                return new ReponseFaux { Statut = 302 }.Avec("Location", sc.Stockage + "/a/" + id + "?sig=essai");
            }
            return FauxGitHub.Json("{\"message\":\"Not Found\"}", 404);
        }

        static ReponseFaux Stockage(Scenario sc, RequeteFaux q)
        {
            if (q.Entete("Authorization") != null) Interlocked.Increment(ref sc.AuthStockage);
            string nom = null;
            string s = "/s/" + sc.Etiquette + "/";
            if (q.Chemin.StartsWith(s, StringComparison.Ordinal)) nom = q.Chemin.Substring(s.Length);
            else if (q.Chemin.StartsWith("/a/", StringComparison.Ordinal)) { long id; if (long.TryParse(q.Chemin.Substring(3), out id)) nom = sc.NomActif(id); }
            byte[] d = nom != null ? sc.Octets(nom) : null;
            if (d == null) return new ReponseFaux { Statut = 404 };
            int reste;
            if (sc.Abimer.TryGetValue(nom, out reste) && reste > 0)
            {
                sc.Abimer[nom] = reste - 1;
                d = (byte[])d.Clone();
                d[d.Length / 2] ^= 0x5A;
            }
            ReponseFaux r = FauxGitHub.Donnees(q, d);
            if ((r.Statut == 200 || r.Statut == 206) && sc.Couper.TryGetValue(nom, out reste) && reste > 0)
            {
                sc.Couper[nom] = reste - 1;
                r.CouperApres = r.Corps.Length / 2;
            }
            r.LentMs = sc.LentMs;
            Interlocked.Add(ref sc.OctetsServis, r.CouperApres >= 0 ? r.CouperApres : r.Corps.Length);
            return r;
        }

        static ReponseFaux Officiel(Scenario sc, RequeteFaux q)
        {
            string chemin = q.Chemin.TrimStart('/');
            string vers;
            if (sc.Redirections.TryGetValue(chemin, out vers)) return new ReponseFaux { Statut = 302 }.Avec("Location", "/" + vers);
            byte[] d;
            if (!sc.Officiels.TryGetValue(chemin, out d)) return new ReponseFaux { Statut = 404 };
            return FauxGitHub.Donnees(q, d);
        }

        // ---------- Préparation ----------

        static byte[] Alea(int taille, int graine) { var b = new byte[taille]; new Random(graine).NextBytes(b); return b; }
        static string Sha(byte[] d) { return Hachage.Octets(d); }
        static string ShaF(string f) { return Hachage.Fichier(f, null, CancellationToken.None); }
        static string P(string racine, string chemin) { return Path.Combine(racine, chemin.Replace('/', '\\')); }

        sealed class Publi
        {
            public ManifestePublication M;
            public readonly Dictionary<string, byte[]> Octets = new Dictionary<string, byte[]>(StringComparer.Ordinal);   // sha -> contenu
        }

        static FichierPublie Entree(Publi p, string chemin, byte[] d, string source = SourcesOfficielles.Depot)
        {
            string sha = Sha(d);
            var f = new FichierPublie { Chemin = chemin, Taille = d.Length, Sha256 = sha, Classe = Classement.ClasseParDefaut(chemin), Source = source };
            p.M.Fichiers.Add(f);
            p.Octets[sha] = d;
            return f;
        }

        // Range la publication : dans le faux GitHub (les contenus « depot » seulement) et, si on le demande, dans un dossier (qui a tout).
        static void Ranger(Scenario sc, Publi p, ECDsaCng cle, string partage)
        {
            byte[] m = new UTF8Encoding(false).GetBytes(p.M.Ecrire());
            ManifestePublication.Lire(Encoding.UTF8.GetString(m));
            sc.Manifeste = m;
            sc.Signature = Signatures.Signer(m, cle);
            sc.Contenus.Clear();
            foreach (FichierPublie f in p.M.ContenusPourGitHub()) sc.Contenus[f.Sha256] = p.Octets[f.Sha256];
            if (partage != null)
            {
                string d = Path.Combine(partage, p.M.Version);
                Directory.CreateDirectory(d);
                File.WriteAllBytes(Path.Combine(d, ManifestePublication.NomFichier), m);
                File.WriteAllBytes(Path.Combine(d, ManifestePublication.NomSignature), sc.Signature);
                foreach (KeyValuePair<string, byte[]> kv in p.Octets) File.WriteAllBytes(Path.Combine(d, kv.Key), kv.Value);
            }
        }

        static string Etat(string racine)
        {
            var sb = new StringBuilder();
            string r = Chemins.Propre(racine);
            if (!Directory.Exists(r)) return "";
            foreach (string f in Directory.GetFiles(r, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                string rel = f.Substring(r.Length + 1).Replace('\\', '/');
                string bas = rel.ToLowerInvariant();
                if (bas.StartsWith("maj-hnh/", StringComparison.Ordinal)) continue;
                var i = new FileInfo(f);
                sb.Append(rel).Append('|').Append(i.Length).Append('|').Append(i.LastWriteTimeUtc.Ticks).Append('\n');
            }
            return sb.ToString();
        }

        static List<string> Ecarts(string racine, ManifestePublication m, Func<FichierPublie, bool> garder = null)
        {
            var l = new List<string>();
            foreach (FichierPublie f in m.Fichiers)
            {
                if (garder != null && !garder(f)) continue;
                string loc = P(racine, f.Chemin);
                if (!File.Exists(loc)) { l.Add("absent : " + f.Chemin); continue; }
                if (new FileInfo(loc).Length != f.Taille || ShaF(loc) != f.Sha256) l.Add("différent : " + f.Chemin);
            }
            return l;
        }

        static string Dire(List<string> e) { return e.Count == 0 ? "conforme" : string.Join(" ; ", e.Take(4)); }

        static string Refus(Func<object> f)
        {
            try { f(); return null; }
            catch (FormatException e) { return e.Message; }
        }

        public static int Lancer(string d, Arguments a)
        {
            fichierResultat = Path.Combine(d, "essai-moteur-github-resultat.txt");
            var chrono = Stopwatch.StartNew();
            string runtimes = Chemins.Propre(a.Valeur("runtimes", @"C:\GTA6-PC\outil\hnh-vodka\VODKA"));
            Ecrire("Essais du moteur GitHub, " + Appli.Nom + " " + Appli.VersionTexte + ", dans " + d + " ; runtimes lus dans " + runtimes + " ; LOCALAPPDATA = " + Chemins.LocalAppData);
            bool jeu = false;
            Programmes.JeuEnCoursEssai = () => jeu;
            ECDsaCng cleA = null, cleB = null;
            var faux = new FauxGitHub();
            var sc = new Scenario();
            try
            {
                Http.BoucleLocale = true;
                ConnexionGitHub.ClientIdEssai = ClientIdFaux;
                ConnexionGitHub.EchelleAttenteEssai = 0.01;
                int pSite = faux.Ouvrir("site", q => Site(sc, q));
                int pApi = faux.Ouvrir("api", q => Api(sc, q));
                int pStock = faux.Ouvrir("stockage", q => Stockage(sc, q));
                int pOff = faux.Ouvrir("officiel", q => Officiel(sc, q));
                sc.Web = "http://127.0.0.1:" + pSite;
                sc.Stockage = "http://127.0.0.1:" + pStock;
                var adresses = new AdressesGitHub { Web = sc.Web, Api = "http://127.0.0.1:" + pApi };
                SourcesOfficielles.AdresseEssai = url => "http://127.0.0.1:" + pOff + "/" + url.Substring("https://".Length);
                Ecrire("Faux GitHub : site " + pSite + ", API " + pApi + ", stockage " + pStock + ", sources officielles " + pOff + " (127.0.0.1).");

                // ---------- Les adresses permises ----------
                Titre("Adresses permises (https vers GitHub et NuGet seulement)");
                foreach (string u in new[] { "https://github.com/x/y", "https://api.github.com/repos", "https://objects.githubusercontent.com/a?b=c", "https://release-assets.githubusercontent.com/x", "https://media.githubusercontent.com/m", "https://api.nuget.org/v3-flatcontainer/x" })
                    Verif("permise : " + u, Http.Refus(new Uri(u)) == null, Http.Refus(new Uri(u)) ?? "");
                foreach (string u in new[] { "http://github.com/x", "https://github.com.exemple.net/x", "https://exemple.com/x", "https://github.com:8443/x", "https://user:mdp@github.com/x", "ftp://github.com/x", "http://192.168.1.10/x" })
                    Verif("refusée : " + u, Http.Refus(new Uri(u)) != null, Http.Refus(new Uri(u)) ?? "permise !");
                Verif("127.0.0.1 en http : permis seulement pendant un essai", Http.Refus(new Uri(sc.Web)) == null);
                Http.BoucleLocale = false;
                Verif("127.0.0.1 en http : refusé hors essai", Http.Refus(new Uri(sc.Web)) != null);
                Http.BoucleLocale = true;

                // ---------- Sources officielles ----------
                Titre("Sources officielles des runtimes");
                Verif("table : 10 fichiers connus, empreintes en minuscules, chaque adresse dans une origine connue",
                    SourcesOfficielles.Connus.Length == 10 && SourcesOfficielles.Connus.All(f => Manifeste.ShaValide(f.Sha256) && f.Sha256 == f.Sha256.ToLowerInvariant() && SourcesOfficielles.Origine(f.Url) != null
                        && SourcesOfficielles.Refus("x/" + f.Nom, f.Url, f.Dans, f.Sha256Archive, f.Signataire) == null));
                Verif("DLL de DLSS et de FSR : 194 683 408 octets (plan A.4)", SourcesOfficielles.Connus.Where(f => f.Paquet != "Agility SDK 1.620.2" && f.Nom.EndsWith(".dll", StringComparison.Ordinal)).Sum(f => f.Taille) == 194683408L);
                string urlFsr = SourcesOfficielles.Connus.First(f => f.Nom == "amd_fidelityfx_loader_dx12.dll").Url;
                Verif("refus : programme sans signataire", SourcesOfficielles.Refus("a/x.dll", urlFsr, null, null, null) != null);
                Verif("refus : signataire d'un autre éditeur", SourcesOfficielles.Refus("a/x.dll", urlFsr, null, null, SourcesOfficielles.Nvidia) != null);
                Verif("refus : adresse hors des origines", SourcesOfficielles.Refus("a/x.txt", "https://github.com/autre/depot/raw/x/LICENSE", null, null, null) != null);
                Verif("refus : paramètres dans l'adresse", SourcesOfficielles.Refus("a/x.txt", urlFsr + "?x=1", null, null, null) != null);
                Verif("refus : « dans » sans empreinte d'archive", SourcesOfficielles.Refus("a/x.txt", urlFsr, "LICENSE.txt", null, null) != null);
                Verif("refus : « .. » dans l'archive", !SourcesOfficielles.EntreeLisible("../x.dll") && !SourcesOfficielles.EntreeLisible("a/../../x") && !SourcesOfficielles.EntreeLisible("/x") && !SourcesOfficielles.EntreeLisible("a\\x") && SourcesOfficielles.EntreeLisible("build/native/bin/x64/D3D12Core.dll"));

                // ---------- Jetons ----------
                Titre("Formes de jeton acceptées");
                Verif("github_pat_ et ghu_ acceptés", JetonGitHub.Forme("github_pat_" + new string('a', 60)) == null && JetonGitHub.Forme("ghu_" + new string('b', 36)) == null);
                Verif("ghp_, gho_, ghs_ et texte libre refusés", JetonGitHub.Forme("ghp_" + new string('a', 36)) != null && JetonGitHub.Forme("gho_" + new string('a', 36)) != null
                    && JetonGitHub.Forme("ghs_" + new string('a', 36)) != null && JetonGitHub.Forme("bonjour") != null);
                Verif("forme masquée d'un ghu_ : début et 4 derniers caractères", JetonGitHub.Masquer("ghu_" + new string('b', 32) + "WXYZ") == "ghu_…WXYZ");

                // ---------- Authenticode ----------
                Titre("Authenticode (vrais fichiers lus sur place ; copies d'essai en .bin)");
                string d3d = Path.Combine(runtimes, "D3D12", "D3D12Core.dll"), amd = Path.Combine(runtimes, "fsr", "amd_fidelityfx_loader_dx12.dll"), nv = Path.Combine(runtimes, "dlss", "nvngx_dlss.dll");
                bool runtimesLa = File.Exists(d3d) && File.Exists(amd);
                Verif("runtimes de référence présents (" + runtimes + ")", runtimesLa);
                if (runtimesLa)
                {
                    Verif("D3D12Core.dll : Microsoft Corporation", Authenticode.Verifier(d3d, SourcesOfficielles.Microsoft) == null, Authenticode.Verifier(d3d, SourcesOfficielles.Microsoft) ?? Authenticode.Signataire(d3d));
                    Verif("chargeur FSR : Advanced Micro Devices", Authenticode.Verifier(amd, SourcesOfficielles.Amd) == null, Authenticode.Verifier(amd, SourcesOfficielles.Amd) ?? Authenticode.Signataire(amd));
                    if (File.Exists(nv)) Verif("nvngx_dlss.dll : NVIDIA Corporation", Authenticode.Verifier(nv, SourcesOfficielles.Nvidia) == null, Authenticode.Verifier(nv, SourcesOfficielles.Nvidia) ?? "");
                    Verif("mauvais signataire attendu : refusé", Authenticode.Verifier(amd, SourcesOfficielles.Nvidia) != null, Authenticode.Verifier(amd, SourcesOfficielles.Nvidia) ?? "accepté !");
                    string copie = Path.Combine(d, "authenticode", "chargeur.bin");
                    Directory.CreateDirectory(Path.GetDirectoryName(copie));
                    File.Copy(amd, copie, true);
                    Verif("copie sans extension .dll : signature toujours reconnue", Authenticode.Verifier(copie, SourcesOfficielles.Amd) == null, Authenticode.Verifier(copie, SourcesOfficielles.Amd) ?? "");
                    byte[] change = File.ReadAllBytes(copie);
                    change[change.Length / 3] ^= 0x01;
                    string abime = Path.Combine(d, "authenticode", "chargeur-change.bin");
                    File.WriteAllBytes(abime, change);
                    Verif("un octet changé : refusé", Authenticode.Verifier(abime, SourcesOfficielles.Amd) != null, Authenticode.Verifier(abime, SourcesOfficielles.Amd) ?? "accepté !");
                    string alea = Path.Combine(d, "authenticode", "alea.bin");
                    File.WriteAllBytes(alea, Alea(50000, 7));
                    Verif("fichier sans signature : refusé", Authenticode.Verifier(alea, SourcesOfficielles.Amd) != null, Authenticode.Verifier(alea, SourcesOfficielles.Amd) ?? "accepté !");
                }

                // ---------- Clés ----------
                cleA = new ECDsaCng(256);
                cleB = new ECDsaCng(256);
                Signatures.ClesEssai = Signatures.LireCles(Signatures.EcrireCle("essai-a", cleA.Key.Export(CngKeyBlobFormat.EccPublicBlob)));
                Verif("clés éphémères (jamais enregistrées dans Windows)", cleA.Key.IsEphemeral && cleB.Key.IsEphemeral);

                // ---------- La publication d'essai ----------
                Titre("Manifeste : champs « source » (format 1, lus par 1.6.0, ignorés par 1.5.x)");
                string zip = Path.Combine(d, "nupkg", "agility-essai.nupkg");
                Directory.CreateDirectory(Path.GetDirectoryName(zip));
                byte[] octD3d = runtimesLa ? File.ReadAllBytes(d3d) : Alea(1000, 1), octLicD3d = Encoding.UTF8.GetBytes("Licence d'essai du paquet Agility\n");
                using (var z = new ZipArchive(new FileStream(zip, FileMode.Create), ZipArchiveMode.Create))
                {
                    using (Stream s = z.CreateEntry("build/native/bin/x64/D3D12Core.dll").Open()) s.Write(octD3d, 0, octD3d.Length);
                    using (Stream s = z.CreateEntry("LICENSE.txt").Open()) s.Write(octLicD3d, 0, octLicD3d.Length);
                    using (Stream s = z.CreateEntry("../evasion.txt").Open()) s.Write(octLicD3d, 0, octLicD3d.Length);
                }
                byte[] octZip = File.ReadAllBytes(zip), octAmd = runtimesLa ? File.ReadAllBytes(amd) : Alea(1000, 2);
                byte[] octLicFsr = Encoding.UTF8.GetBytes("Licence d'essai de FidelityFX\n"), octLicDlss = Encoding.UTF8.GetBytes("Licence d'essai de DLSS\n");
                string urlAgility = SourcesOfficielles.Connus[0].Url;
                string urlLicFsr = SourcesOfficielles.Connus.First(f => f.Nom == "LICENSE.md").Url, urlLicDlss = SourcesOfficielles.Connus.First(f => f.Paquet == "DLSS 310.9.16" && f.Nom == "LICENSE.txt").Url;
                string urlDlss = SourcesOfficielles.Connus.First(f => f.Nom == "nvngx_dlss.dll").Url;
                Func<string, string> sansHttps = u => u.Substring("https://".Length);
                sc.Officiels[sansHttps(urlAgility)] = octZip;
                foreach (KeyValuePair<string, byte[]> kv in new[] { new KeyValuePair<string, byte[]>(urlFsr, octAmd), new KeyValuePair<string, byte[]>(urlLicFsr, octLicFsr), new KeyValuePair<string, byte[]>(urlLicDlss, octLicDlss), new KeyValuePair<string, byte[]>(urlDlss, octAmd) })
                {
                    // github.com/<o>/<r>/raw/<commit>/<chemin> -> raw.githubusercontent.com/<o>/<r>/<commit>/<chemin> (comme GitHub)
                    string avant = sansHttps(kv.Key);
                    string apres = "raw.githubusercontent.com/" + avant.Substring("github.com/".Length).Replace("/raw/", "/");
                    sc.Redirections[avant] = apres;
                    sc.Officiels[apres] = kv.Value;
                }
                byte[] octLauncher = File.ReadAllBytes(Chemins.Exe);
                Func<string, int, Publi> nouvelle = (version, graine) =>
                {
                    var p = new Publi { M = new ManifestePublication { Version = version, Date = "2026-12-13T02:00:00Z", Base = "essai", LauncherVersion = Appli.VersionTexte } };
                    Entree(p, Appli.NomExe, octLauncher);
                    Entree(p, "outil/vodka/donnees-essai.bin", Alea(3 * 1024 * 1024 + 123, graine));
                    Entree(p, "outil/vodka/shader-replace/main.hlsl", Encoding.UTF8.GetBytes("// écrit à la main, version " + version + "\nfloat4 main() : SV_Target { return 1; }\n"));
                    Entree(p, "outil/vodka/rendu-jeu/traduit-1.hlsl", Alea(150000, 11), SourcesOfficielles.Partage);
                    Entree(p, "outil/vodka/rendu-jeu/traduit-2.hlsl", Alea(90000, 12), SourcesOfficielles.Partage);
                    FichierPublie f = Entree(p, "outil/vodka/D3D12/D3D12Core.dll", octD3d, SourcesOfficielles.Officiel);
                    f.Url = urlAgility; f.Dans = "build/native/bin/x64/D3D12Core.dll"; f.Sha256Archive = Sha(octZip); f.TailleArchive = octZip.Length; f.Signataire = SourcesOfficielles.Microsoft;
                    f = Entree(p, "outil/vodka/D3D12/LICENSE.txt", octLicD3d, SourcesOfficielles.Officiel);
                    f.Url = urlAgility; f.Dans = "LICENSE.txt"; f.Sha256Archive = Sha(octZip); f.TailleArchive = octZip.Length;
                    f = Entree(p, "outil/vodka/fsr/amd_fidelityfx_loader_dx12.dll", octAmd, SourcesOfficielles.Officiel);
                    f.Url = urlFsr; f.Signataire = SourcesOfficielles.Amd;
                    f = Entree(p, "outil/vodka/fsr/LICENSE.md", octLicFsr, SourcesOfficielles.Officiel);
                    f.Url = urlLicFsr;
                    f = Entree(p, "outil/vodka/dlss/LICENSE.txt", octLicDlss, SourcesOfficielles.Officiel);
                    f.Url = urlLicDlss;
                    return p;
                };
                Publi p1 = nouvelle(V1, 101);
                string texte1 = p1.M.Ecrire();
                ManifestePublication relu = ManifestePublication.Lire(texte1);
                Verif("écrit puis relu : sources, adresses, archive, signataires, version du launcher",
                    relu.Fichiers.Count(f => f.EstOfficiel) == 5 && relu.Fichiers.Count(f => f.EstDuPartage) == 2 && relu.Fichiers.Count(f => f.Source == SourcesOfficielles.Depot) == 3
                    && relu.Chercher("outil/vodka/D3D12/D3D12Core.dll").Dans == "build/native/bin/x64/D3D12Core.dll" && relu.Chercher("outil/vodka/D3D12/D3D12Core.dll").TailleArchive == octZip.Length
                    && relu.Chercher("outil/vodka/fsr/amd_fidelityfx_loader_dx12.dll").Signataire == SourcesOfficielles.Amd && relu.LauncherVersion == Appli.VersionTexte);
                Verif("contenus pour GitHub : les 3 « depot » seulement (ni runtime officiel ni fichier tiré du jeu)", relu.ContenusPourGitHub().Count == 3 && relu.ContenusPourGitHub().All(f => f.Source == SourcesOfficielles.Depot));
                var sansSource = new ManifestePublication { Version = V1 };
                sansSource.Fichiers.Add(new FichierPublie { Chemin = "outil/a.txt", Taille = 1, Sha256 = new string('a', 64), Classe = ManifestePublication.ClasseANous });
                Verif("un manifeste sans runtime officiel ni fichier tiré du jeu s'écrit comme avant (aucun champ nouveau)", !sansSource.Ecrire().Contains("\"source\"") && !sansSource.Ecrire().Contains("launcher_version") && !sansSource.Ecrire().Contains("signataire"));
                Func<string, string, string, string> remplacer = (t, de, vers) => t.Replace(de, vers);
                string ent = "\"chemin\": \"outil/vodka/shader-replace/main.hlsl\"";
                Verif("texte du manifeste lu tel qu'attendu", texte1.Contains(ent), ent);
                Verif("refus : source inconnue", Refus(() => ManifestePublication.Lire(texte1.Replace("\"source\": \"partage\"", "\"source\": \"internet\""))) != null);
                Verif("refus : adresse officielle hors des origines", Refus(() => ManifestePublication.Lire(texte1.Replace(urlLicDlss, "https://github.com/autre/x/raw/0/LICENSE.txt"))) != null);
                Verif("refus : signataire inconnu", Refus(() => ManifestePublication.Lire(texte1.Replace("\"signataire\": \"Advanced Micro Devices\"", "\"signataire\": \"Quelqu'un\""))) != null);
                Verif("refus : la DLL de FSR sans signataire", Refus(() => ManifestePublication.Lire(texte1.Replace(",\n      \"signataire\": \"Advanced Micro Devices\"", ""))) != null || !texte1.Contains(",\n      \"signataire\": \"Advanced Micro Devices\""));
                {
                    ManifestePublication mx = ManifestePublication.Lire(texte1);
                    mx.Fichiers.First(f => f.EstLauncher).Source = SourcesOfficielles.Partage;
                    Verif("refus : le launcher ailleurs que dans notre dépôt", Refus(() => ManifestePublication.Lire(mx.Ecrire())) != null);
                    mx = ManifestePublication.Lire(texte1);
                    FichierPublie dbl = mx.Fichiers.First(f => f.Chemin == "outil/vodka/shader-replace/main.hlsl");
                    mx.Fichiers.Add(new FichierPublie { Chemin = "outil/vodka/shader-replace/copie.hlsl", Taille = dbl.Taille, Sha256 = dbl.Sha256, Classe = dbl.Classe, Source = SourcesOfficielles.Partage });
                    Verif("refus : un même contenu avec deux provenances", Refus(() => ManifestePublication.Lire(mx.Ecrire())) != null);
                    mx = ManifestePublication.Lire(texte1);
                    mx.Fichiers.First(f => f.Chemin == "outil/vodka/shader-replace/main.hlsl").Url = urlLicDlss;
                    Verif("refus : une adresse sur un contenu de notre dépôt", Refus(() => ManifestePublication.Lire(mx.Ecrire())) != null);
                }

                // ---------- Préparation : annotations ----------
                Titre("Préparation d'une publication : runtimes officiels et fichiers tirés du jeu repérés");
                if (runtimesLa && File.Exists(Path.Combine(runtimes, "fsr", "LICENSE.md")))
                {
                    string paquet = Path.Combine(d, "paquet-prepa");
                    File.Copy(amd, Path.Combine(Directory.CreateDirectory(Path.Combine(paquet, "outil", "vodka", "fsr")).FullName, "amd_fidelityfx_loader_dx12.dll"), true);
                    File.Copy(Path.Combine(runtimes, "fsr", "LICENSE.md"), Path.Combine(paquet, "outil", "vodka", "fsr", "LICENSE.md"), true);
                    string sr = Path.Combine(paquet, "outil", "vodka", "shader-replace");
                    Directory.CreateDirectory(sr);
                    File.WriteAllText(Path.Combine(sr, "b.hlsl"), "// traduit\n");
                    File.Copy(Chemins.Exe, Path.Combine(paquet, Appli.NomExe), true);
                    // (1.6.1, règle 33) Un vrai shader de la release officielle de VODKA (lu dans <runtimes>\shader-replace), le runtime
                    // Visual C++ de Windows (signé par Microsoft) et sa notice.
                    Func<string, string> sha = x => { using (var h = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(x))).Replace("-", "").ToLowerInvariant(); };
                    string srOff = Path.Combine(runtimes, "shader-replace");
                    string off = Directory.Exists(srOff) ? Directory.GetFiles(srOff).OrderBy(x => new FileInfo(x).Length).FirstOrDefault(x => VodkaOfficiel.Contient(sha(x))) : null;
                    // (1.6.1, consigne du joueur du 13 déc.) Les 3 DLL du runtime Visual C++ (celles de Visual Studio, comme le pack)
                    // partent en « depot » quelle que soit leur signature.
                    string redist = Setup.TrouverRedistVc();
                    string vcSys = redist != null ? Path.Combine(redist, "vcruntime140.dll") : "";
                    if (off != null && File.Exists(vcSys))
                    {
                        string nomOff = Path.GetFileName(off), cOff = "outil/vodka/shader-replace/" + nomOff;
                        File.Copy(off, Path.Combine(sr, nomOff), true);
                        foreach (string n in InstallUnClic.RuntimeVodka) File.Copy(Path.Combine(redist, n), Path.Combine(paquet, "outil", "vodka", n), true);
                        string notice = Path.Combine(Directory.CreateDirectory(Path.Combine(paquet, "outil", "vodka", "licenses")).FullName, Publication.NoticeVc);
                        File.WriteAllText(notice, "Runtime Microsoft Visual C++ (essai)\r\n");
                        string[] tous = new[] { "outil/vodka/shader-replace/b.hlsl", cOff }.Concat(InstallUnClic.RuntimeVodka.Select(n => "outil/vodka/" + n)).ToArray();
                        Func<string, string[], BilanPublication> preparer = (sortie, partage) => Publication.Preparer(new OptionsPublication
                        {
                            Paquet = paquet, Sortie = Path.Combine(d, "publi-prepa", sortie), Version = V1, Base = "essai", Signer = o => Signatures.Signer(o, cleA),
                            CheminsDuPartage = partage
                        }, CancellationToken.None);
                        BilanPublication bp = preparer(V1, tous);
                        Verif("préparée", bp.Reussi, bp.Message);
                        if (bp.Reussi)
                        {
                            FichierPublie fl = bp.M.Chercher("outil/vodka/fsr/amd_fidelityfx_loader_dx12.dll"), fm = bp.M.Chercher("outil/vodka/fsr/LICENSE.md");
                            Verif("chargeur FSR et sa licence : « officiel », adresse et signataire de la table", fl.EstOfficiel && fl.Url == urlFsr && fl.Signataire == SourcesOfficielles.Amd && fm.EstOfficiel && fm.Signataire == null);
                            Verif("b.hlsl (tiré du jeu, pas dans la release de VODKA) : « partage » ; le launcher : « depot »", bp.M.Chercher("outil/vodka/shader-replace/b.hlsl").EstDuPartage
                                && bp.M.Chercher(Appli.NomExe).Source == SourcesOfficielles.Depot);
                            Verif("règle 33 : " + nomOff + ", identique à la release officielle de VODKA, accepté en « depot » même rangé au partage", bp.M.Chercher(cOff).Source == SourcesOfficielles.Depot);
                            var fvs = InstallUnClic.RuntimeVodka.Select(n => bp.M.Chercher("outil/vodka/" + n)).ToList();
                            Verif("règle 33 : les 3 DLL du runtime Visual C++ en « depot », quelle que soit leur signature (ici « " + Authenticode.Signataire(vcSys) + " »), avec leur notice",
                                fvs.All(x => x != null && x.Source == SourcesOfficielles.Depot && x.Signataire == null) && bp.M.Chercher("outil/vodka/licenses/" + Publication.NoticeVc) != null);
                            Verif("version du launcher notée dans le manifeste", bp.M.LauncherVersion == Appli.VersionTexte, bp.M.LauncherVersion);
                        }
                        // Le même fichier modifié d'un octet : « partage » s'il est rangé au partage, refusé s'il partirait sur GitHub.
                        byte[] octets = File.ReadAllBytes(off);
                        octets[octets.Length - 1] ^= 1;
                        File.WriteAllBytes(Path.Combine(sr, nomOff), octets);
                        BilanPublication bm = preparer("modifie-partage", tous);
                        Verif("règle 22 : le même fichier modifié reste « partage » (jamais sur GitHub)", bm.Reussi && bm.M.Chercher(cOff).EstDuPartage, bm.Message);
                        bm = preparer("modifie-depot", new[] { "outil/vodka/shader-replace/b.hlsl" });
                        Verif("règle 22 : le même fichier modifié, hors du partage : refusé, aucun manifeste", !bm.Reussi && bm.Refus.Count == 1 && bm.Refus[0].Contains(nomOff)
                            && !File.Exists(Path.Combine(d, "publi-prepa", "modifie-depot", ManifestePublication.NomFichier)), string.Join(" | ", bm.Refus));
                        File.Copy(off, Path.Combine(sr, nomOff), true);
                        // Un .dxil qui n'est pas dans la release officielle, et le runtime Visual C++ sans sa notice : refusés.
                        File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(Path.Combine(paquet, "outil", "vodka", "autre")).FullName, "pas-officiel.compute.dxil"), Alea(4096, 21));
                        File.Delete(notice);
                        bm = preparer("dxil-et-notice", tous);
                        Verif("règle 22 : un .dxil qui n'est pas officiel est refusé ; règle 33 : Visual C++ sans sa notice refusé", !bm.Reussi && bm.Refus.Count == 2
                            && bm.Refus.Any(r => r.Contains("pas-officiel.compute.dxil")) && bm.Refus.Any(r => r.Contains(Publication.NoticeVc)), string.Join(" | ", bm.Refus));
                    }
                    else Verif("règle 33 (sautée : aucun shader de la release officielle de VODKA dans " + srOff + ", ou pas de runtime Visual C++ de Visual Studio)", false);
                }
                else Verif("préparation avec de vrais runtimes (sautée : runtimes absents)", false);

                // ---------- Dépôt public ----------
                Titre("Dépôt public : sans compte, sans l'API");
                Ranger(sc, p1, cleA, null);
                string jetonEnMemoire = null;
                bool oublie = false;
                Func<DepotGitHub> nouveauDepot = () => new DepotGitHub(Depot, adresses, () => jetonEnMemoire, () => { oublie = true; jetonEnMemoire = null; }) { BudgetMs = 5000 };
                DepotGitHub g = nouveauDepot();
                int apiAvant = faux.Liste("api").Count;
                PublicationDistante pd = g.Derniere(CancellationToken.None);
                Verif("dernière publication : étiquette lue dans la redirection, manifeste et signature", pd.Nom == sc.Etiquette && pd.Manifeste.SequenceEqual(sc.Manifeste) && pd.Signature.SequenceEqual(sc.Signature), pd.Nom);
                Verif("diagnostic : public ; aucune demande à l'API", g.Diagnostic == DiagnosticGitHub.Public && faux.Liste("api").Count == apiAvant && g.DemandesApi == 0, g.Diagnostic + " ; API " + g.DemandesApi + ", site " + g.DemandesWeb);
                Verif("signature HNH-Publication de la publication lue : bonne", Signatures.Verifier(pd.Manifeste, pd.Signature, Signatures.ClesDeConfiance()) == null);
                FichierPublie fd = p1.M.Chercher("outil/vodka/donnees-essai.bin");
                using (Stream s = g.Ouvrir(pd, fd.Sha256, 1000, CancellationToken.None))
                {
                    var m = new MemoryStream();
                    s.CopyTo(m);
                    byte[] attendu = p1.Octets[fd.Sha256];
                    Verif("contenu lu à partir de l'octet 1000 (Range, après 2 redirections)", m.Length == attendu.Length - 1000 && m.ToArray().SequenceEqual(attendu.Skip(1000)), Texte.Nombre(m.Length) + " octets");
                }
                Verif("stockage : aucun en-tête Authorization reçu", sc.AuthStockage == 0 && sc.AuthSite == 0);

                // ---------- Dépôt privé ----------
                Titre("Dépôt qui ne se lit pas sans compte (404)");
                sc.Prive = true;
                sc.JetonBon = "github_pat_" + new string('k', 70);
                sc.JetonRevoque = "github_pat_" + new string('r', 70);
                sc.JetonSansAcces = "github_pat_" + new string('s', 70);
                g = nouveauDepot();
                int sansJetonAvant = sc.ApiSansJeton;
                Verif("sans jeton : « connexion demandée » (une seule demande à l'API, sans jeton : GET /repos/<dépôt> répond 404)", Leve(() => g.Derniere(CancellationToken.None)) is DepotInjoignable && g.Diagnostic == DiagnosticGitHub.ConnexionDemandee && g.DemandesApi == 1 && sc.ApiSansJeton == sansJetonAvant + 1, g.Diagnostic + " ; " + g.Raison + " ; API " + g.DemandesApi);
                jetonEnMemoire = sc.JetonBon;
                g = nouveauDepot();
                pd = g.Derniere(CancellationToken.None);
                Verif("avec le jeton de ce PC : lue par l'API", g.Diagnostic == DiagnosticGitHub.AvecJeton && pd.Nom == sc.Etiquette && pd.Manifeste.SequenceEqual(sc.Manifeste), g.Diagnostic.ToString());
                using (Stream s = g.Ouvrir(pd, fd.Sha256, 0, CancellationToken.None))
                {
                    var m = new MemoryStream();
                    s.CopyTo(m);
                    Verif("contenu par l'API (liste des actifs par pages, puis redirection vers le stockage)", m.ToArray().SequenceEqual(p1.Octets[fd.Sha256]), Texte.Nombre(m.Length) + " octets");
                }
                Verif("le jeton n'est jamais parti vers le stockage ni vers le site", sc.AuthStockage == 0 && sc.AuthSite == 0, "stockage " + sc.AuthStockage + ", site " + sc.AuthSite);
                jetonEnMemoire = sc.JetonRevoque;
                g = nouveauDepot();
                Leve(() => g.Derniere(CancellationToken.None));
                Verif("jeton révoqué (401) : effacé de ce PC, « reconnecte-toi »", g.Diagnostic == DiagnosticGitHub.JetonRefuse && oublie && jetonEnMemoire == null, g.Diagnostic.ToString());
                jetonEnMemoire = sc.JetonSansAcces;
                g = nouveauDepot();
                Leve(() => g.Derniere(CancellationToken.None));
                Verif("compte sans accès (404 avec un jeton) : « pas d'accès »", g.Diagnostic == DiagnosticGitHub.PasInvite, g.Diagnostic.ToString());
                sc.Prive = false;
                jetonEnMemoire = null;
                sc.SansRelease = true;
                g = nouveauDepot();
                Leve(() => g.Derniere(CancellationToken.None));
                Verif("dépôt public sans release : « aucune publication » (GET /repos/<dépôt> sans jeton répond 200 : une seule demande à l'API)", g.Diagnostic == DiagnosticGitHub.SansPublication && g.DemandesApi == 1, g.Diagnostic + " ; " + g.Raison + " ; API " + g.DemandesApi);
                sc.SansRelease = false;
                sc.SansManifeste = true;
                g = nouveauDepot();
                Leve(() => g.Derniere(CancellationToken.None));
                Verif("dernière release sans manifeste : « aucune publication »", g.Diagnostic == DiagnosticGitHub.SansPublication, g.Diagnostic + " ; " + g.Raison);
                sc.SansManifeste = false;

                // ---------- Limites et pannes ----------
                Titre("Limite de GitHub, GitHub muet ou absent");
                sc.Limiter = 1;
                g = nouveauDepot();
                Leve(() => g.Derniere(CancellationToken.None));
                Verif("403 avec X-RateLimit-Remaining: 0 : limite, reprise notée (jamais en boucle)", g.Diagnostic == DiagnosticGitHub.Limite && g.Reprise > DateTime.UtcNow.AddSeconds(-1) && g.Reprise < DateTime.UtcNow.AddMinutes(2), g.Diagnostic + " ; reprise à " + g.Reprise.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture));
                sc.Limiter = 0;
                sc.Muet = true;
                g = nouveauDepot();
                g.BudgetMs = 1500;
                var sw = Stopwatch.StartNew();
                Leve(() => g.Derniere(CancellationToken.None));
                sw.Stop();
                Verif("GitHub muet : « injoignable » en moins de 3 s (budget 1,5 s)", g.Diagnostic == DiagnosticGitHub.Injoignable && sw.Elapsed.TotalSeconds < 3, sw.Elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s");
                sc.Muet = false;
                Verif("le dépôt du build est rangé à la compilation (propriétaire/nom), jamais écrit dans le code",
                    System.Text.RegularExpressions.Regex.IsMatch(DepotGitHub.DepotParDefaut, "^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9._-]{1,100}$"), DepotGitHub.DepotParDefaut.Length == 0 ? "aucun (compilé sans dépôt)" : "rangé");
                int vuesSansDepot = faux.Vues.Count;
                var gv = new DepotGitHub("", adresses, () => null, () => { });
                Leve(() => gv.Derniere(CancellationToken.None));
                Verif("launcher compilé sans dépôt : « injoignable », aucune demande", gv.Diagnostic == DiagnosticGitHub.Injoignable && faux.Vues.Count == vuesSansDepot && gv.PageReleases == "", gv.Raison);
                var ferme = new TcpListener(IPAddress.Loopback, 0);
                ferme.Start();
                int pFerme = ((IPEndPoint)ferme.LocalEndpoint).Port;
                ferme.Stop();
                var gf = new DepotGitHub(Depot, new AdressesGitHub { Web = "http://127.0.0.1:" + pFerme, Api = "http://127.0.0.1:" + pFerme }, () => null, () => { }) { BudgetMs = 5000 };
                sw.Restart();
                Leve(() => gf.Derniere(CancellationToken.None));
                Verif("port fermé : « injoignable » en moins de 5 s", gf.Diagnostic == DiagnosticGitHub.Injoignable && sw.Elapsed.TotalSeconds < 5.5, sw.Elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s");
                // (1.6.1, revue de la 1.6.0, M1) Un DNS muet : la résolution ne finit jamais ; « injoignable » au bout du budget, sans
                // aucune demande (le nom n'est jamais résolu, rien ne sort du PC).
                var resoudre = DepotGitHub.Resoudre;
                DepotGitHub.Resoudre = h => new System.Threading.Tasks.TaskCompletionSource<IPAddress[]>().Task;
                try
                {
                    var gd = new DepotGitHub(Depot, new AdressesGitHub { Web = "https://dns-muet.essai.invalid", Api = "https://dns-muet.essai.invalid" }, () => null, () => { }) { BudgetMs = 1500 };
                    sw.Restart();
                    Leve(() => gd.Derniere(CancellationToken.None));
                    Verif("1.6.1 (M1) : DNS muet : « injoignable » à la fin du budget (1,5 s), en moins de 3 s", gd.Diagnostic == DiagnosticGitHub.Injoignable && sw.Elapsed.TotalSeconds < 3 && gd.Raison.Contains("DNS"),
                        sw.Elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s ; " + gd.Raison);
                }
                finally { DepotGitHub.Resoudre = resoudre; }

                // ---------- Le bouton, de bout en bout ----------
                Titre("« Télécharger le build » sur un PC vierge (dépôt public ; décisions H et I : GitHub seulement, jamais un autre PC)");
                string racine = Path.Combine(d, "installation");
                var etapesVues = new ConcurrentQueue<EtapeBuild>();
                var ob = new OptionsBuild { BuildPourPcNeuf = true, Racine = racine, Depot = Depot, Adresses = adresses, EchelleAttentes = 0.01, CoupureMaxSecondes = 20, LireJeton = () => jetonEnMemoire, OublierJeton = () => { jetonEnMemoire = null; } };
                var tb = new TelechargementBuild(ob);
                var suivi = new Suivi();
                long faitsAvantMiseEnPlace = -1, totalAvantMiseEnPlace = -1;
                tb.Change += e =>
                {
                    etapesVues.Enqueue(e.Etape);
                    if (e.Etape == EtapeBuild.Installation && faitsAvantMiseEnPlace < 0) { faitsAvantMiseEnPlace = suivi.OctetsFaits; totalAvantMiseEnPlace = suivi.OctetsTotal; }
                };
                EtatBuild eb = tb.Verifier(CancellationToken.None);
                Verif("vérification : rien d'installé, « Environ N », 2 fichiers tirés du jeu attendent le jeu", eb.Etape == EtapeBuild.RienInstalle && eb.OctetsAFaire > 0 && eb.Message.Contains("Environ") && eb.FichiersDuPartageEnAttente == 2 && eb.Source == "GitHub" && !eb.JeuPresent, eb.ToString() + " ; " + Texte.Nombre(eb.OctetsAFaire) + " octets");
                int apiAvantBouton = faux.Liste("api").Count;
                eb = tb.Executer(suivi, CancellationToken.None);
                Verif("téléchargé et installé ; jeu absent : la suite est l'installation du jeu (6.7)", eb.Etape == EtapeBuild.BuildInstalleJeuAbsent && eb.VersionInstallee == V1, eb.ToString() + " ; " + eb.Detail);
                Verif("les fichiers en place ont les bonnes empreintes (sauf ceux tirés du jeu)", Ecarts(racine, p1.M, f => !f.EstDuPartage).Count == 0, Dire(Ecarts(racine, p1.M, f => !f.EstDuPartage)));
                Verif("les fichiers tirés du jeu ne sont pas venus de GitHub ; leur dossier est créé quand même (VODKA l'exige)", !File.Exists(P(racine, "outil/vodka/rendu-jeu/traduit-1.hlsl")) && Directory.Exists(P(racine, "outil/vodka/rendu-jeu"))
                    && faux.Liste("stockage").All(v => !p1.M.Fichiers.Any(f => f.EstDuPartage && v.Chemin.Contains(f.Sha256))));
                Verif("les runtimes officiels ne sont pas venus de la release (sources officielles seulement)", faux.Liste("stockage").All(v => !p1.M.Fichiers.Any(f => f.EstOfficiel && v.Chemin.Contains(f.Sha256))) && faux.Liste("officiel").Count >= 6, faux.Liste("officiel").Count + " demande(s) aux sources officielles");
                Verif("l'archive n'a donné que ses entrées attendues (« ../evasion.txt » jamais sorti)", !File.Exists(Path.Combine(d, "evasion.txt")) && !File.Exists(Path.Combine(racine, "evasion.txt")) && !Directory.GetFiles(racine, "evasion.txt", SearchOption.AllDirectories).Any());
                Verif("aucune demande à l'API (dépôt public)", faux.Liste("api").Count == apiAvantBouton);
                Verif("progression : tous les octets comptés avant la mise en place", faitsAvantMiseEnPlace == totalAvantMiseEnPlace && totalAvantMiseEnPlace > 3 * 1024 * 1024, Texte.Nombre(faitsAvantMiseEnPlace) + " / " + Texte.Nombre(totalAvantMiseEnPlace));
                Verif("le launcher est posé dans le dossier d'installation (il ne tourne pas de là)", File.Exists(P(racine, Appli.NomExe)) && ShaF(P(racine, Appli.NomExe)) == Sha(octLauncher) && !eb.LauncherEnAttente);
                Verif("états vus : vérification, téléchargement, mise en place", etapesVues.Contains(EtapeBuild.Verification) && etapesVues.Contains(EtapeBuild.Telechargement) && etapesVues.Contains(EtapeBuild.Installation));
                Directory.CreateDirectory(Path.Combine(racine, "jeu"));
                File.WriteAllText(Path.Combine(racine, "jeu", InstallJeu.NomConfig), "<Game configVersion=\"1\"></Game>", new UTF8Encoding(false));
                eb = tb.Verifier(CancellationToken.None);
                Verif("jeu présent : « Build à jour », les 2 fichiers tirés du jeu arrivent avec le jeu", eb.Etape == EtapeBuild.AJour && eb.JeuPresent && eb.FichiersDuPartageEnAttente == 2
                    && eb.Message.EndsWith(" " + TelechargementBuild.TexteFichiersDuJeu, StringComparison.Ordinal), eb.ToString());
                int vuesAJour = faux.Liste("stockage").Count;
                eb = tb.Executer(new Suivi(), CancellationToken.None);
                Verif("« Mettre à jour » quand tout est là : aucun contenu téléchargé (le manifeste et sa signature seulement), les fichiers tirés du jeu attendent toujours",
                    eb.Etape == EtapeBuild.AJour && eb.FichiersDuPartageEnAttente == 2 && faux.Liste("stockage").Skip(vuesAJour).All(v => v.Chemin.EndsWith(ManifestePublication.NomFichier, StringComparison.Ordinal) || v.Chemin.EndsWith(ManifestePublication.NomSignature, StringComparison.Ordinal)), eb.ToString());

                // (1.6.1, revue de la 1.6.0, N1) La liste des fichiers en place, illisible : la carte le dit, et « Télécharger le build »
                // la refait sans retélécharger les fichiers déjà bons.
                string listeN1 = Path.Combine(MajDepot.DossierMaj(racine), "installee", ManifestePublication.NomFichier);
                File.WriteAllText(listeN1, "{ illisible", new UTF8Encoding(false));
                eb = tb.Verifier(CancellationToken.None);
                Verif("1.6.1 (N1) : liste des fichiers en place illisible : la carte le dit, « Télécharger le build » est proposé", eb.Etape == EtapeBuild.RienInstalle && eb.Message.Contains(TelechargementBuild.TexteListeIllisible), eb.ToString());
                int vuesN1 = faux.Liste("stockage").Count;
                eb = tb.Executer(new Suivi(), CancellationToken.None);
                List<RequeteFaux> demandesN1 = faux.Liste("stockage").Skip(vuesN1).ToList();
                Verif("1.6.1 (N1) : « Télécharger le build » refait la liste ; aucun contenu retéléchargé (les fichiers en place sont bons)",
                    eb.Etape == EtapeBuild.AJour && eb.VersionInstallee == V1 && MajDepot.Installee(racine) != null
                    && demandesN1.All(v => v.Chemin.EndsWith(ManifestePublication.NomFichier, StringComparison.Ordinal) || v.Chemin.EndsWith(ManifestePublication.NomSignature, StringComparison.Ordinal)),
                    eb.ToString() + " ; demandes : " + string.Join(", ", demandesN1.Select(v => Path.GetFileName(v.Chemin))));

                Titre("Version 2 : seulement ce qui change, reprise après coupure, fichier abîmé une fois");
                Publi p2 = nouvelle(V2, 202);
                Ranger(sc, p2, cleA, null);
                FichierPublie gros = p2.M.Chercher("outil/vodka/donnees-essai.bin"), petit = p2.M.Chercher("outil/vodka/shader-replace/main.hlsl");
                sc.Couper[gros.Sha256] = 2;
                sc.Abimer[petit.Sha256] = 1;
                long servisAvant = Interlocked.Read(ref sc.OctetsServis);
                int vuesAvant = faux.Liste("stockage").Count;
                eb = tb.Verifier(CancellationToken.None);
                Verif("vérification : mise à jour disponible (« Version X disponible »)", eb.Etape == EtapeBuild.MiseAJourDisponible && eb.Message.StartsWith("Version " + V2 + " disponible", StringComparison.Ordinal), eb.ToString());
                suivi = new Suivi();
                faitsAvantMiseEnPlace = -1;
                eb = tb.Executer(suivi, CancellationToken.None);
                Verif("progression juste malgré 2 coupures et un fichier abîmé (abîmé : retiré puis recompté)", faitsAvantMiseEnPlace == totalAvantMiseEnPlace && totalAvantMiseEnPlace == gros.Taille + petit.Taille,
                    Texte.Nombre(faitsAvantMiseEnPlace) + " / " + Texte.Nombre(totalAvantMiseEnPlace));
                long servis = Interlocked.Read(ref sc.OctetsServis) - servisAvant;
                List<RequeteFaux> vues2 = faux.Liste("stockage").Skip(vuesAvant).ToList();
                Verif("installée", eb.Etape == EtapeBuild.AJour && eb.VersionInstallee == V2 && Ecarts(racine, p2.M, f => !f.EstDuPartage).Count == 0, eb.ToString() + " ; " + Dire(Ecarts(racine, p2.M, f => !f.EstDuPartage)));
                Verif("après les 2 coupures, la reprise part du bon octet (Range)", vues2.Count(v => v.Chemin.Contains(gros.Sha256) && v.Debut > 0) >= 2, string.Join(", ", vues2.Where(v => v.Chemin.Contains(gros.Sha256)).Select(v => v.Debut.ToString(CultureInfo.InvariantCulture))));
                Verif("rien n'est téléchargé deux fois (octets servis < taille des 2 contenus changés + 1 Mo)", servis < gros.Taille + petit.Taille * 2 + 1024 * 1024, Texte.Nombre(servis) + " octets servis");
                Verif("le launcher, inchangé, n'est pas retéléchargé", vues2.All(v => !v.Chemin.Contains(Sha(octLauncher))));
                Verif("version précédente gardée (retour possible vers " + V1 + ")", eb.RetourPossible && eb.VersionPrecedente == V1, eb.VersionPrecedente);
                string fichiersUtilisateur = Path.Combine(racine, "outil", "vodka", "hnh-pc.ini");
                File.WriteAllText(fichiersUtilisateur, "reglage=1\n");

                Titre("Revenir à la version précédente (sans réseau)");
                int toutesVues = faux.Vues.Count;
                eb = tb.RevenirEnArriere(CancellationToken.None);
                Verif("version 1 de nouveau en place, sans aucune demande réseau", eb.VersionInstallee == V1 && Ecarts(racine, p1.M, f => !f.EstDuPartage).Count == 0 && faux.Vues.Count == toutesVues, eb.ToString());
                Verif("les réglages de ce PC ne sont pas touchés", File.ReadAllText(fichiersUtilisateur) == "reglage=1\n");
                eb = tb.Executer(new Suivi(), CancellationToken.None);
                Verif("puis de nouveau la version 2", eb.VersionInstallee == V2 && Ecarts(racine, p2.M, f => !f.EstDuPartage).Count == 0, eb.ToString());

                Titre("Fichier abîmé à chaque fois : arrêt, rien ne change");
                Publi p3 = nouvelle(V3, 303);
                Ranger(sc, p3, cleA, null);
                FichierPublie f3 = p3.M.Chercher("outil/vodka/donnees-essai.bin");
                sc.Abimer[f3.Sha256] = 99;
                string avant3 = Etat(racine);
                eb = tb.Executer(new Suivi(), CancellationToken.None);
                Verif("« Un fichier arrive abîmé à chaque fois »", eb.Etape == EtapeBuild.Echec && eb.Erreur == ErreurBuild.FichierAbime && eb.Message == "Un fichier arrive abîmé à chaque fois : réessaie plus tard.", eb.ToString() + " ; " + eb.Detail);
                Verif("3 essais exactement", faux.Liste("stockage").Count(v => v.Chemin.Contains(f3.Sha256)) == 3, faux.Liste("stockage").Count(v => v.Chemin.Contains(f3.Sha256)) + " demande(s)");
                Verif("l'installation n'a pas bougé", Etat(racine) == avant3 && MajDepot.Installee(racine).M.Version == V2);
                sc.Abimer[f3.Sha256] = 0;

                Titre("Signature fausse : rien n'est téléchargé");
                Publi p4 = nouvelle(V4, 404);
                Ranger(sc, p4, cleB, null);
                int stockAvant = faux.Liste("stockage").Count, offAvant = faux.Liste("officiel").Count;
                eb = tb.Executer(new Suivi(), CancellationToken.None);
                Verif("refusée : « ne porte pas la bonne signature »", eb.Etape == EtapeBuild.Echec && eb.Erreur == ErreurBuild.SignatureRefusee, eb.ToString() + " ; " + eb.Detail);
                Verif("aucun contenu demandé (seuls le manifeste et sa signature)", faux.Liste("stockage").Skip(stockAvant).All(v => v.Chemin.EndsWith(ManifestePublication.NomFichier, StringComparison.Ordinal) || v.Chemin.EndsWith(ManifestePublication.NomSignature, StringComparison.Ordinal)) && faux.Liste("officiel").Count == offAvant);
                Verif("l'installation n'a pas bougé", Etat(racine) == avant3);

                Titre("Mauvais signataire Authenticode : refusé, même avec la bonne empreinte");
                Publi p5 = nouvelle(V5, 505);
                FichierPublie faux5 = Entree(p5, "outil/vodka/dlss/nvngx_dlss.dll", octAmd, SourcesOfficielles.Officiel);
                faux5.Url = urlDlss;
                faux5.Signataire = SourcesOfficielles.Nvidia;
                // (Même contenu que le chargeur FSR : la règle « un contenu, une provenance » le refuserait. On change le
                // chargeur FSR de cette version pour un autre fichier.)
                p5.M.Fichiers.Remove(p5.M.Chercher("outil/vodka/fsr/amd_fidelityfx_loader_dx12.dll"));
                Ranger(sc, p5, cleA, null);
                eb = tb.Executer(new Suivi(), CancellationToken.None);
                Verif("« ne porte pas la bonne signature » (signé AMD, NVIDIA attendu)", eb.Etape == EtapeBuild.Echec && eb.Erreur == ErreurBuild.SignatureRefusee && eb.Detail.Contains("Advanced Micro Devices"), eb.ToString() + " ; " + eb.Detail);
                Verif("l'installation n'a pas bougé", Etat(racine) == avant3);

                Titre("Pause, puis reprise au même octet");
                Publi p6 = nouvelle(V6, 606);
                Ranger(sc, p6, cleA, null);
                FichierPublie f6 = p6.M.Chercher("outil/vodka/donnees-essai.bin");
                sc.LentMs = 40;
                var arret = new CancellationTokenSource();
                EtatBuild ep = null;
                var fil = new Thread(() => { ep = tb.Executer(new Suivi(), arret.Token); }) { IsBackground = true };
                fil.Start();
                string partiel6 = Path.Combine(MajDepot.DossierTelechargement(racine), f6.Sha256 + Copie.Suffixe);
                var attente = Stopwatch.StartNew();
                while (attente.Elapsed.TotalSeconds < 20 && !(File.Exists(partiel6) && new FileInfo(partiel6).Length > 200000)) Thread.Sleep(50);
                arret.Cancel();
                fil.Join(30000);
                long recu = File.Exists(partiel6) ? new FileInfo(partiel6).Length : 0;
                Verif("« Pause » : en pause, le morceau reçu est gardé", ep != null && ep.Etape == EtapeBuild.EnPause && recu > 0 && recu < f6.Taille, (ep == null ? "(rien)" : ep.ToString()) + " ; " + Texte.Nombre(recu) + " octets gardés");
                sc.LentMs = 0;
                int vuesPause = faux.Liste("stockage").Count;
                suivi = new Suivi();
                faitsAvantMiseEnPlace = -1;
                eb = tb.Executer(suivi, CancellationToken.None);
                Verif("reprise : installée, la suite demandée à partir de l'octet gardé", eb.Etape == EtapeBuild.AJour && eb.VersionInstallee == V6 && faux.Liste("stockage").Skip(vuesPause).Any(v => v.Chemin.Contains(f6.Sha256) && v.Debut == recu), eb.ToString());
                Verif("progression de la reprise : ce qui restait seulement, compté jusqu'au bout", faitsAvantMiseEnPlace == totalAvantMiseEnPlace && totalAvantMiseEnPlace > 0 && totalAvantMiseEnPlace < p6.M.Fichiers.Where(f => f.Source == SourcesOfficielles.Depot && f.Sha256 != Sha(octLauncher)).Sum(f => f.Taille),
                    Texte.Nombre(faitsAvantMiseEnPlace) + " / " + Texte.Nombre(totalAvantMiseEnPlace));

                Titre("Partie en cours : pause, puis reprise à la fin de la partie");
                Publi p7 = nouvelle(V7, 707);
                Ranger(sc, p7, cleA, null);
                while (etapesVues.TryDequeue(out EtapeBuild _)) { }
                jeu = true;
                var finPartie = new Timer(_ => jeu = false, null, 600, Timeout.Infinite);
                eb = tb.Executer(new Suivi(), CancellationToken.None);
                finPartie.Dispose();
                Verif("en pause pendant la partie, puis installée", etapesVues.Contains(EtapeBuild.PauseJeu) && eb.Etape == EtapeBuild.AJour && eb.VersionInstallee == V7, eb.ToString());
                jeu = false;

                Titre("Connexion par code (dépôt qui ne se lit plus sans compte)");
                sc.Prive = true;
                sc.JetonBon = sc.JetonDonne;
                jetonEnMemoire = null;
                string range = null;
                ob.EnregistrerJeton = j => { range = j; jetonEnMemoire = j; return null; };
                eb = tb.Verifier(CancellationToken.None);
                Verif("vérification : « connexion demandée »", eb.Etape == EtapeBuild.ConnexionRequise && eb.Erreur == ErreurBuild.ConnexionRequise && TelechargementBuild.ConnexionParCodeDisponible, eb.ToString());
                CodeGitHub code = tb.DemanderCode(CancellationToken.None);
                eb = tb.Etat;
                Verif("code demandé : à afficher en grand, page de GitHub contrôlée", code != null && code.CodeUtilisateur == "WDJB-MJHT" && eb.Etape == EtapeBuild.CodeAffiche && eb.Code != null && eb.Code.CodeUtilisateur == "WDJB-MJHT", code == null ? "(aucun)" : code.CodeUtilisateur + " " + code.Adresse);
                sw.Restart();
                eb = tb.AttendreConnexion(code, CancellationToken.None);
                Verif("code tapé : jeton ghu_ rangé, puis le dépôt se lit avec lui", range == sc.JetonDonne && eb.Etape == EtapeBuild.AJour && eb.Source == "GitHub", eb.ToString() + " ; " + sc.Sondages + " sondage(s) en " + sw.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s");
                Verif("attente polie : « authorization_pending » deux fois, puis « slow_down » respecté", sc.Sondages == 4);
                Verif("le jeton n'est jamais parti vers le stockage ni vers le site", sc.AuthStockage == 0 && sc.AuthSite == 0, "stockage " + sc.AuthStockage + ", site " + sc.AuthSite);
                sc.Prive = false;
                ConnexionGitHub.ClientIdEssai = "";
                CodeGitHub sansAppli = tb.DemanderCode(CancellationToken.None);
                Verif("sans application GitHub (aucun Client ID) : pas de code, le texte le dit", sansAppli == null && !TelechargementBuild.ConnexionParCodeDisponible && tb.Etat.Message.Length > 0, tb.Etat.Message);
                ConnexionGitHub.ClientIdEssai = ClientIdFaux;

                Titre("GitHub injoignable : la version installée reste");
                sc.Muet = true;
                ob.BudgetVerificationMs = 1500;
                sw.Restart();
                eb = tb.Verifier(CancellationToken.None);
                Verif("« " + TelechargementBuild.TexteInjoignable + " » en moins de 3 s", eb.Etape == EtapeBuild.Injoignable && eb.Message == TelechargementBuild.TexteInjoignable && sw.Elapsed.TotalSeconds < 3,
                    eb.ToString() + " ; " + sw.Elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s");
                sc.Muet = false;

                Titre("Archive officielle sans taille annoncée (« taille_archive » absente) : bornée, puis seulement ses entrées");
                Publi p8 = nouvelle(V8, 808);
                foreach (FichierPublie f in p8.M.Fichiers.Where(x => x.Dans != null)) f.TailleArchive = 0;
                Ranger(sc, p8, cleA, null);
                string texte8 = p8.M.Ecrire();
                Verif("manifeste sans « taille_archive » : accepté", !texte8.Contains("taille_archive") && Refus(() => ManifestePublication.Lire(texte8)) == null);
                string racine2 = Path.Combine(d, "installation-2");
                var tb2 = new TelechargementBuild(new OptionsBuild { BuildPourPcNeuf = true, Racine = racine2, Depot = Depot, Adresses = adresses, EchelleAttentes = 0.01, CoupureMaxSecondes = 20, LireJeton = () => null, OublierJeton = () => { } });
                EtatBuild e8 = tb2.Verifier(CancellationToken.None);
                Verif("estimation : l'archive comptée une fois (somme de ses entrées)", e8.Etape == EtapeBuild.RienInstalle && e8.ContenusAFaire == p8.M.ContenusPourGitHub().Count + 4, e8.ContenusAFaire + " élément(s), " + Texte.Nombre(e8.OctetsAFaire) + " octets");
                e8 = tb2.Executer(new Suivi(), CancellationToken.None);
                Verif("installé ; D3D12Core.dll et sa licence sortis de l'archive", e8.Etape == EtapeBuild.BuildInstalleJeuAbsent && Ecarts(racine2, p8.M, f => !f.EstDuPartage).Count == 0, e8.ToString() + " ; " + Dire(Ecarts(racine2, p8.M, f => !f.EstDuPartage)));

                // (1.6.1) « VODKA » : un second manifeste signé de la même release (hnh-publication-vodka.json), installé dans sa
                // propre racine, à côté de l'installation ; HNH build (son manifeste installé) n'est pas touché.
                Titre("1.6.1 : « VODKA », un second manifeste de la même release, installé dans sa propre racine");
                {
                    var pv = new Publi { M = new ManifestePublication { Version = V8, Date = "2026-12-13T02:00:00Z", Base = "VODKA 0.6.3 (essai)" } };
                    Entree(pv, "VODKA/LISEZ-MOI.txt", Encoding.UTF8.GetBytes("VODKA, essai\r\n"));
                    Entree(pv, "VODKA/donnees-vodka.bin", Alea(200000, 61));
                    byte[] mv = new UTF8Encoding(false).GetBytes(pv.M.Ecrire());
                    sc.Autres[Builds.Vodka.Manifeste] = mv;
                    sc.Autres[Builds.Vodka.Signature] = Signatures.Signer(mv, cleA);
                    foreach (FichierPublie f in pv.M.ContenusPourGitHub()) sc.Contenus[f.Sha256] = pv.Octets[f.Sha256];
                    string racineV = Path.Combine(racine2, "outil", "vodka-officiel");
                    PublicationLocale hnhAvant = MajDepot.Installee(racine2);
                    Func<string, TelechargementBuild> moteurVodka = r => new TelechargementBuild(new OptionsBuild { BuildPourPcNeuf = true, Racine = r, RacineJeu = racine2, Build = Builds.Vodka.Cle,
                        Depot = Depot, Adresses = adresses, EchelleAttentes = 0.01, CoupureMaxSecondes = 20, LireJeton = () => null, OublierJeton = () => { } });
                    EtatBuild ev = moteurVodka(racineV).Executer(new Suivi(), CancellationToken.None);
                    PublicationLocale hnhApres = MajDepot.Installee(racine2), vodkaLa = MajDepot.Installee(racineV);
                    Verif("« VODKA » installé dans outil\\vodka-officiel, depuis " + Builds.Vodka.Manifeste, ev.VersionInstallee == V8 && vodkaLa != null && vodkaLa.M.Base.StartsWith("VODKA", StringComparison.Ordinal)
                        && Ecarts(racineV, pv.M, f => true).Count == 0, ev.ToString());
                    Verif("HNH build : son manifeste installé n'a pas changé", hnhAvant != null && hnhApres != null && hnhAvant.M.Version == hnhApres.M.Version && hnhApres.M.Base == hnhAvant.M.Base,
                        (hnhApres != null ? hnhApres.M.Version + " " + hnhApres.M.Base : "rien"));
                    sc.Autres.Clear();
                    string racineV2 = Path.Combine(racine2, "outil", "vodka-officiel-2");
                    EtatBuild ev2 = moteurVodka(racineV2).Executer(new Suivi(), CancellationToken.None);
                    Verif("sans « VODKA » dans la release : rien d'installé", ev2.VersionInstallee.Length == 0 && !Directory.Exists(Path.Combine(racineV2, "VODKA")), ev2.ToString());
                }

                Titre("Un runtime officiel qui manque n'est pas une mise à jour (plan H6) : « Vérifier les fichiers » le reprend");
                string licFsr = P(racine2, "outil/vodka/fsr/LICENSE.md");
                File.Delete(licFsr);
                int off8 = faux.Liste("officiel").Count;
                e8 = tb2.Verifier(CancellationToken.None);
                Verif("vérification : rien à mettre à jour, 1 runtime manque, rien demandé à sa source", e8.Etape == EtapeBuild.BuildInstalleJeuAbsent && e8.RuntimesEnAttente == 1 && e8.FichiersDuPartageEnAttente == 2
                    && e8.Message.EndsWith("Un runtime de tiers manque sur ce PC : « Vérifier les fichiers » le reprend à sa source officielle.", StringComparison.Ordinal) && faux.Liste("officiel").Count == off8, e8.ToString());
                e8 = tb2.Executer(new Suivi(), CancellationToken.None);
                Verif("« Mettre à jour » : il manque toujours, rien demandé à sa source officielle", e8.RuntimesEnAttente == 1 && !File.Exists(licFsr) && faux.Liste("officiel").Count == off8, e8.ToString());
                e8 = tb2.VerifierFichiers(new Suivi(), CancellationToken.None);
                Verif("« Vérifier les fichiers » : repris à sa source officielle ; tout est conforme", e8.RuntimesEnAttente == 0 && File.Exists(licFsr) && Ecarts(racine2, p8.M, f => !f.EstDuPartage).Count == 0
                    && faux.Liste("officiel").Skip(off8).Any(v => v.Chemin.EndsWith("docs/license.md", StringComparison.Ordinal)), e8.ToString() + " ; " + Dire(Ecarts(racine2, p8.M, f => !f.EstDuPartage)));

                Titre("Source officielle en panne (404) : arrêt, aucun secours ailleurs (décision H)");
                Publi p9 = nouvelle(V9, 909);
                FichierPublie lic9 = p9.M.Chercher("outil/vodka/fsr/LICENSE.md");
                byte[] octLic9 = Encoding.UTF8.GetBytes("Licence d'essai de FidelityFX, autre version\n");
                p9.Octets.Remove(lic9.Sha256);
                lic9.Sha256 = Sha(octLic9);
                lic9.Taille = octLic9.Length;
                lic9.Url = urlLicFsr.Replace("docs/license.md", "docs/license-absente.md");
                p9.Octets[lic9.Sha256] = octLic9;
                Ranger(sc, p9, cleA, null);
                string avant9 = Etat(racine2);
                int stock9 = faux.Liste("stockage").Count, off9 = faux.Liste("officiel").Count;
                e8 = tb2.Executer(new Suivi(), CancellationToken.None);
                List<RequeteFaux> vues9 = faux.Liste("officiel").Skip(off9).ToList();
                Verif("« Un runtime ne se télécharge pas depuis sa source officielle »", e8.Etape == EtapeBuild.Echec && e8.Erreur == ErreurBuild.Autre && e8.Message.StartsWith("Un runtime ne se télécharge pas depuis sa source officielle", StringComparison.Ordinal), e8.ToString() + " ; " + e8.Detail);
                Verif("ce runtime n'a été demandé qu'à sa source officielle, et à rien d'autre", vues9.Count(v => v.Chemin.Contains("license-absente")) >= 1 && faux.Liste("stockage").Skip(stock9).All(v => !v.Chemin.Contains(lic9.Sha256)), vues9.Count + " demande(s) aux sources officielles");
                Verif("l'installation n'a pas bougé", Etat(racine2) == avant9 && MajDepot.Installee(racine2).M.Version == V8);

                // ---------- (1.7.0, mission du 14 déc., paragraphe 7) Les fichiers officiels de VODKA, pris à sa release ----------
                Titre("1.7.0 : fichiers officiels de VODKA pris à la release GitHub de son auteur (« vodka_url »), jamais à notre dépôt");
                {
                    const string W0 = "HNH-2026.12.13.10", W1 = "HNH-2026.12.14.1";
                    // Une release de VODKA d'essai : deux textes et un shader au hasard (aucun programme : jamais d'exe factice).
                    byte[] octChangelog = Encoding.UTF8.GetBytes("# Changelog\n\n## 0.7.1 - essai\n"), octShader = Alea(70000, 71), octLisez = Encoding.UTF8.GetBytes("VODKA, essai\n");
                    var entreesV = new[] { new KeyValuePair<string, byte[]>("CHANGELOG.md", octChangelog), new KeyValuePair<string, byte[]>("shader-replace/0123456789abcdef.compute.dxil", octShader),
                        new KeyValuePair<string, byte[]>("README.md", octLisez) };
                    string zipV = Path.Combine(d, "vodka-release", "vodka-win64.zip");
                    Directory.CreateDirectory(Path.GetDirectoryName(zipV));
                    using (var z = new ZipArchive(new FileStream(zipV, FileMode.Create), ZipArchiveMode.Create))
                        foreach (KeyValuePair<string, byte[]> kv in entreesV)
                            using (Stream s = z.CreateEntry(kv.Key).Open()) s.Write(kv.Value, 0, kv.Value.Length);
                    byte[] octZipV = File.ReadAllBytes(zipV);
                    string urlV = SourcesOfficielles.PrefixeVodka + "v0.7.1/vodka-win64.zip";
                    // (Comme GitHub : l'adresse de la release redirige vers son stockage.)
                    string avantV = urlV.Substring("https://".Length), apresV = "release-assets.githubusercontent.com/essai-vodka/vodka-win64.zip";
                    sc.Redirections[avantV] = apresV;
                    sc.Officiels[apresV] = octZipV;
                    Func<string, int, string, Publi> avecVodka = (version, graine, minimum) =>
                    {
                        Publi p = nouvelle(version, graine);
                        foreach (KeyValuePair<string, byte[]> kv in entreesV)
                        {
                            FichierPublie f = Entree(p, "outil/vodka/VODKA/" + kv.Key, kv.Value, SourcesOfficielles.Officiel);
                            f.Url = urlV; f.Dans = kv.Key; f.Sha256Archive = Sha(octZipV); f.TailleArchive = octZipV.Length; f.DeLaReleaseVodka = true;
                        }
                        p.M.LauncherMinimum = minimum;
                        return p;
                    };
                    Publi w1 = avecVodka(W1, 1401, Appli.VersionTexte);
                    string texteW1 = w1.M.Ecrire();
                    ManifestePublication reluW = ManifestePublication.Lire(texteW1);
                    Verif("écrits sans « source », avec « vodka_url », « vodka_dans », « vodka_sha256_archive » et « vodka_taille_archive » ; relus « officiel », de la release de VODKA ; pas des contenus pour GitHub",
                        texteW1.Contains("\"vodka_url\": \"" + urlV + "\"") && texteW1.Contains("\"vodka_dans\": \"shader-replace/0123456789abcdef.compute.dxil\"") && !texteW1.Contains("\"url\": \"" + urlV)
                        && reluW.Fichiers.Count(f => f.DeLaReleaseVodka) == 3 && reluW.Fichiers.Where(f => f.DeLaReleaseVodka).All(f => f.EstOfficiel && f.Url == urlV && f.Sha256Archive == Sha(octZipV) && f.TailleArchive == octZipV.Length && f.Signataire == null)
                        && !reluW.ContenusPourGitHub().Any(f => f.DeLaReleaseVodka));
                    // (Le manifeste est écrit indenté, un champ par ligne : chaque cas change le texte, ce qui est vérifié aussi.)
                    string texteAutre = texteW1.Replace(urlV, "https://github.com/autre/vodka/releases/download/v0.7.1/vodka-win64.zip");
                    string texteSource = texteW1.Replace("\"vodka_url\":", "\"source\": \"officiel\", \"vodka_url\":");
                    string texteSansDans = System.Text.RegularExpressions.Regex.Replace(texteW1, "\"vodka_dans\": \"README\\.md\",\\s*", "");
                    string refusAutre = Refus(() => ManifestePublication.Lire(texteAutre)), refusSource = Refus(() => ManifestePublication.Lire(texteSource)), refusDans = Refus(() => ManifestePublication.Lire(texteSansDans));
                    Verif("refus : « vodka_url » hors des releases de VODKA ; avec une « source » ; sans « vodka_dans »",
                        texteAutre != texteW1 && texteSource != texteW1 && texteSansDans != texteW1 && refusAutre != null && refusSource != null && refusDans != null,
                        (refusAutre ?? "accepté") + " | " + (refusSource ?? "accepté") + " | " + (refusDans ?? "accepté"));

                    // Un launcher plus ancien que « launcher_minimum » (comme une 1.6.x devant une publication de la 1.7.0) : seulement le nouveau launcher.
                    Titre("1.7.0 : un launcher plus ancien que « launcher_minimum » (une 1.6.x devant la 1.7.0) ne prend que le nouveau launcher");
                    Publi wAncien = avecVodka(W1, 1401, "99.0.0");
                    Ranger(sc, wAncien, cleA, null);
                    string racineA = Path.Combine(d, "installation-p7-ancien");
                    int offA = faux.Liste("officiel").Count, stockA = faux.Liste("stockage").Count;
                    EtatBuild ea = new TelechargementBuild(new OptionsBuild { BuildPourPcNeuf = true, Racine = racineA, Depot = Depot, Adresses = adresses, EchelleAttentes = 0.01, CoupureMaxSecondes = 20, LireJeton = () => null, OublierJeton = () => { } })
                        .Executer(new Suivi(), CancellationToken.None);
                    Verif("seul le nouveau launcher est téléchargé et posé ; rien de VODKA demandé, rien d'installé",
                        File.Exists(P(racineA, Appli.NomExe)) && ShaF(P(racineA, Appli.NomExe)) == Sha(octLauncher) && MajDepot.Installee(racineA) == null && !File.Exists(P(racineA, "outil/vodka/VODKA/CHANGELOG.md"))
                        && faux.Liste("officiel").Count == offA && faux.Liste("stockage").Skip(stockA).All(v => !wAncien.M.Fichiers.Any(f => !f.EstLauncher && v.Chemin.Contains(f.Sha256))), ea.ToString());

                    Titre("1.7.0 : « Télécharger le build » sur un PC vierge : nos fichiers de GitHub, ceux de VODKA de sa release, les runtimes de leur source");
                    Ranger(sc, w1, cleA, null);
                    string racineN = Path.Combine(d, "installation-p7");
                    int offN = faux.Liste("officiel").Count, stockN = faux.Liste("stockage").Count;
                    EtatBuild en = new TelechargementBuild(new OptionsBuild { BuildPourPcNeuf = true, Racine = racineN, Depot = Depot, Adresses = adresses, EchelleAttentes = 0.01, CoupureMaxSecondes = 20, LireJeton = () => null, OublierJeton = () => { } })
                        .Executer(new Suivi(), CancellationToken.None);
                    List<RequeteFaux> offVues = faux.Liste("officiel").Skip(offN).ToList();
                    Verif("installé ; les 3 fichiers de VODKA sortis de sa release, conformes", en.VersionInstallee == W1 && Ecarts(racineN, w1.M, f => !f.EstDuPartage).Count == 0
                        && entreesV.All(kv => File.Exists(P(racineN, "outil/vodka/VODKA/" + kv.Key))), en.ToString() + " ; " + Dire(Ecarts(racineN, w1.M, f => !f.EstDuPartage)));
                    Verif("la release de VODKA demandée à son adresse officielle (redirigée vers le stockage de GitHub), une archive pour ses 3 fichiers",
                        offVues.Count(v => v.Chemin.Contains("skuza-oss/vodka/releases/download/v0.7.1/vodka-win64.zip")) >= 1 && offVues.Count(v => v.Chemin.Contains("essai-vodka/vodka-win64.zip")) == offVues.Count(v => v.Chemin.Contains("skuza-oss/vodka/releases/download/")),
                        string.Join(", ", offVues.Select(v => v.Chemin)));
                    Verif("aucun fichier de VODKA demandé à notre dépôt", faux.Liste("stockage").Skip(stockN).All(v => !w1.M.Fichiers.Any(f => f.DeLaReleaseVodka && v.Chemin.Contains(f.Sha256))));

                    // La release de VODKA absente (404), puis différente (empreinte de l'archive fausse) : arrêt, rien ne change.
                    Titre("1.7.0 : la release de VODKA absente (404), puis changée (empreinte fausse) : arrêt, rien ne change, aucun secours ailleurs");
                    sc.Officiels.TryRemove(apresV, out byte[] gardee);
                    Publi w2 = avecVodka("HNH-2026.12.14.2", 1402, Appli.VersionTexte);
                    foreach (FichierPublie f in w2.M.Fichiers.Where(x => x.DeLaReleaseVodka && x.Dans == "README.md"))
                    {
                        // (Un autre README.md : la nouvelle version doit retélécharger l'archive.)
                        byte[] autre = Encoding.UTF8.GetBytes("VODKA, essai, autre version\n");
                        w2.Octets.Remove(f.Sha256);
                        f.Sha256 = Sha(autre); f.Taille = autre.Length;
                        w2.Octets[f.Sha256] = autre;
                    }
                    Ranger(sc, w2, cleA, null);
                    string avantW2 = Etat(racineN);
                    int stock2 = faux.Liste("stockage").Count;
                    Func<EtatBuild> essaiW2 = () => new TelechargementBuild(new OptionsBuild { BuildPourPcNeuf = true, Racine = racineN, Depot = Depot, Adresses = adresses, EchelleAttentes = 0.01, CoupureMaxSecondes = 20, LireJeton = () => null, OublierJeton = () => { } })
                        .Executer(new Suivi(), CancellationToken.None);
                    EtatBuild e2 = essaiW2();
                    Verif("404 : « " + TelechargementBuild.TexteReleaseVodka + " » ; rien demandé à notre dépôt pour VODKA ; l'installation n'a pas bougé", e2.Etape == EtapeBuild.Echec && e2.Message == TelechargementBuild.TexteReleaseVodka
                        && faux.Liste("stockage").Skip(stock2).All(v => !w2.M.Fichiers.Any(f => f.DeLaReleaseVodka && v.Chemin.Contains(f.Sha256))) && Etat(racineN) == avantW2 && MajDepot.Installee(racineN).M.Version == W1, e2.ToString() + " ; " + e2.Detail);
                    sc.Officiels[apresV] = Alea(octZipV.Length, 72);
                    e2 = essaiW2();
                    Verif("archive changée : « fichier abîmé à chaque fois », arrêt ; l'installation n'a pas bougé", e2.Etape == EtapeBuild.Echec && e2.Erreur == ErreurBuild.FichierAbime
                        && Etat(racineN) == avantW2 && MajDepot.Installee(racineN).M.Version == W1, e2.ToString() + " ; " + e2.Detail);
                    sc.Officiels[apresV] = octZipV;

                    // Un PC en 1.6.x : le runtime Visual C++ (règle 33) à côté de vodka.exe. La 1.7.0 ne le publie plus : il reste sur ce PC.
                    Titre("1.7.0 : mise à jour d'un PC en 1.6.x qui a le runtime Visual C++ à côté de vodka.exe : il reste ; puis retour arrière");
                    string redistV = Setup.TrouverRedistVc();
                    if (redistV != null && InstallUnClic.RuntimeVodka.All(n => File.Exists(Path.Combine(redistV, n))))
                    {
                        string racineM = Path.Combine(d, "installation-p7-maj");
                        Publi w0 = nouvelle(W0, 1400);
                        // (Copies des DLL de Visual Studio, comme le pack d'une 1.6.x ; elles ne sont jamais chargées ici.)
                        foreach (string n in InstallUnClic.RuntimeVodka) Entree(w0, "outil/vodka/VODKA/" + n, File.ReadAllBytes(Path.Combine(redistV, n)));
                        Entree(w0, "outil/vodka/VODKA/licenses/" + Publication.NoticeVc, Encoding.UTF8.GetBytes("Runtime Microsoft Visual C++ (essai)\r\n"));
                        Ranger(sc, w0, cleA, null);
                        var tbM = new TelechargementBuild(new OptionsBuild { BuildPourPcNeuf = true, Racine = racineM, Depot = Depot, Adresses = adresses, EchelleAttentes = 0.01, CoupureMaxSecondes = 20, LireJeton = () => null, OublierJeton = () => { } });
                        EtatBuild em = tbM.Executer(new Suivi(), CancellationToken.None);
                        Func<bool> vcLa = () => InstallUnClic.RuntimeVodka.All(n => File.Exists(P(racineM, "outil/vodka/VODKA/" + n))) && File.Exists(P(racineM, "outil/vodka/VODKA/licenses/" + Publication.NoticeVc));
                        Verif("la publication d'une 1.6.x en place (" + W0 + "), avec le runtime Visual C++ à côté de vodka.exe", em.VersionInstallee == W0 && vcLa(), em.ToString());
                        Ranger(sc, w1, cleA, null);
                        em = tbM.Executer(new Suivi(), CancellationToken.None);
                        Verif("mise à jour vers " + W1 + " : les fichiers de VODKA de sa release en place ; le runtime Visual C++ et sa notice restent sur ce PC",
                            em.VersionInstallee == W1 && Ecarts(racineM, w1.M, f => !f.EstDuPartage).Count == 0 && vcLa(), em.ToString() + " ; " + Dire(Ecarts(racineM, w1.M, f => !f.EstDuPartage)));
                        Verif("version précédente gardée (retour possible vers " + W0 + ")", em.RetourPossible && em.VersionPrecedente == W0, em.VersionPrecedente);
                        int vuesR = faux.Vues.Count;
                        em = tbM.RevenirEnArriere(CancellationToken.None);
                        Verif("retour arrière sans réseau : " + W0 + " de nouveau en place, conforme ; les fichiers de VODKA de la 1.7.0 retirés ; le runtime Visual C++ là",
                            em.VersionInstallee == W0 && Ecarts(racineM, w0.M, f => !f.EstDuPartage).Count == 0 && faux.Vues.Count == vuesR && !File.Exists(P(racineM, "outil/vodka/VODKA/CHANGELOG.md")) && vcLa(), em.ToString());
                        em = tbM.Executer(new Suivi(), CancellationToken.None);
                        Verif("puis de nouveau " + W1, em.VersionInstallee == W1 && Ecarts(racineM, w1.M, f => !f.EstDuPartage).Count == 0 && vcLa(), em.ToString());
                        // Le plan seulement (rien n'est posé ; aucun exe dans l'arbre d'essai) : une publication dont vodka.exe vient de la
                        // release de VODKA (« VODKA » 0.7.1, compilé avec un Visual C++ plus récent) retire ces DLL et leur notice.
                        ManifestePublication avecExeOfficiel = ManifestePublication.Lire(w1.M.Ecrire());
                        avecExeOfficiel.Fichiers.Add(new FichierPublie { Chemin = "outil/vodka/VODKA/vodka.exe", Taille = 28000000, Sha256 = Sha(Encoding.UTF8.GetBytes("vodka.exe de la release, essai")), Classe = "a-nous",
                            Source = SourcesOfficielles.Officiel, Url = urlV, Dans = "vodka.exe", Sha256Archive = Sha(octZipV), TailleArchive = octZipV.Length, DeLaReleaseVodka = true });
                        // (La version en place est celle d'une 1.6.x, qui liste ces DLL : w0. Les DLL sont encore sur le disque.)
                        PlanMaj planOff = MajDepot.Planifier(racineM, avecExeOfficiel, w0.M, null, null, CancellationToken.None);
                        PlanMaj planNotre = MajDepot.Planifier(racineM, w1.M, w0.M, null, null, CancellationToken.None);
                        var retiresOff = planOff.Etapes.Where(x => x.Action == ActionMaj.Retirer).Select(x => Path.GetFileName(x.Chemin)).ToList();
                        var retiresNotre = planNotre.Etapes.Where(x => x.Action == ActionMaj.Retirer).Select(x => Path.GetFileName(x.Chemin)).ToList();
                        Verif("à côté d'un vodka.exe de la release de VODKA, le runtime Visual C++ et sa notice partent (plan) ; à côté du nôtre, ils restent",
                            InstallUnClic.RuntimeVodka.All(n => retiresOff.Contains(n)) && retiresOff.Contains(Publication.NoticeVc) && !MajDepot.GarderVc(avecExeOfficiel) && MajDepot.GarderVc(w1.M)
                            && !retiresNotre.Any(n => MajDepot.GardeSurCePc(n)) && vcLa(), "retirés (vodka.exe officiel) : " + string.Join(", ", retiresOff) + " ; retirés (le nôtre) : " + string.Join(", ", retiresNotre));
                    }
                    else Verif("mise à jour d'un PC en 1.6.x (sautée : pas de runtime Visual C++ de Visual Studio sur ce PC)", false);
                }
            }
            catch (Exception e)
            {
                Verif("essai interrompu par une erreur", false, e.GetType().Name + " : " + e.Message + " " + e.StackTrace);
            }
            finally
            {
                faux.Dispose();
                Http.BoucleLocale = false;
                SourcesOfficielles.AdresseEssai = null;
                ConnexionGitHub.ClientIdEssai = null;
                Signatures.ClesEssai = null;
                Programmes.JeuEnCoursEssai = null;
                if (cleA != null) cleA.Dispose();
                if (cleB != null) cleB.Dispose();
            }
            Ecrire("");
            Ecrire("BILAN : " + reussis + " contrôle(s) bon(s), " + echecs + " en échec, en " + chrono.Elapsed.TotalSeconds.ToString("0.0", Texte.Inv) + " s.");
            return echecs;
        }

        static Exception Leve(Action a)
        {
            try { a(); return null; }
            catch (Exception e) { return e; }
        }
    }
}
