// HNH Launcher : les mises à jour par le dépôt GitHub, partie « publication » (sans réseau).
//  - Classement : ce qui ne va jamais dans une publication (le jeu, ce qui en est tiré, ce qui est
//    propre à un PC, les programmes de larp ou de VODKA qu'on ne lance ni ne distribue) ;
//  - ManifestePublication : hnh-publication.json, la liste d'une publication (version, fichiers,
//    tailles, SHA-256) ;
//  - Signatures : la signature ECDSA P-256 de ce manifeste, et les clés de confiance du launcher ;
//  - Publication.Preparer : range un paquet (notre build) en publication dans un dossier : le
//    manifeste, sa signature, et un fichier par contenu, nommé par son empreinte. C'est ce que
//    publier.ps1 enverra dans une release, chaque fois avec l'accord du propriétaire du dépôt.
// Le format est décrit dans FORMAT.md (« Publication par le dépôt GitHub »).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Hnh
{
    // Ce qui ne part jamais dans une publication, avec la raison dite en clair. Le contrôle est fait
    // deux fois : par la préparation (rien n'est écrit si un seul fichier est refusé) et par chaque
    // launcher qui lit une publication (un manifeste qui en nomme un est refusé en entier).
    static class Classement
    {
        // Des dossiers (n'importe où dans le chemin), en minuscules.
        static readonly Dictionary<string, string> dossiers = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "cache", "cache tiré des fichiers du jeu (code traduit, shaders, DirectStorage)" },
            { "journal", "journal de ce PC" }, { "logs", "journaux de ce PC" }, { "parties", "parties mesurées de ce PC" },
            { "sauvegardes", "sauvegardes du jeu" }, { "saves", "sauvegardes du jeu" }, { "savegames", "sauvegardes du jeu" },
            { "images-enregistrees", "captures de ce PC" }, { "code-source", "code source de travail" }, { "code-source-original", "code source de travail" },
            { "maj-hnh", "dossier des mises à jour de ce PC" },
            { ".hnh-extraction", "extraction du jeu en cours sur ce PC" }
        };

        // Des noms de fichiers, en minuscules.
        static readonly Dictionary<string, string> noms = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "game-dir.txt", "réglage de ce PC (le dossier du jeu)" },
            { "hnh-pc.ini", "réglage de ce PC (console et fils de rendu de VODKA, d'après son matériel)" },
            { "bindings.ini", "touches de ce PC" }, { "touches.ini", "touches de ce PC" },
            { "lanceur-reglages.json", "réglages de ce PC" }, { "reglages.json", "réglages de ce PC" },
            { "victory-settings.txt", "réglages de ce PC" }, { "materiel-hnh.json", "relevé du matériel de ce PC" },
            { JetonGitHub.NomFichier, "jeton GitHub de ce PC" },
            { "installation-hnh.json", "journal d'installation de ce PC (liste du jeu copié)" },
            { "installation-en-cours.json", "installation en cours sur ce PC" },
            { "microsoftgame.config", "fichier du jeu" }, { "appxmanifest.xml", "fichier du jeu" },
            { "game_scarlett_master.exe", "fichier du jeu" }, { "catalog000.bin", "fichier du jeu" },
            { "vodka-launcher.exe", "programme de VODKA : pas à nous, inutile ici, jamais lancé par l'équipe" },
            { "vodka-setup.exe", "programme de VODKA : pas à nous, inutile ici, jamais lancé par l'équipe" },
            { "get-runtimes.ps1", "script de larp ou de VODKA qui télécharge : jamais distribué ni lancé" },
            { "launch.ps1", "script de larp ou de VODKA : jamais distribué ni lancé" },
            { "configure.ps1", "script de larp ou de VODKA : jamais distribué ni lancé" },
            { "update-from-old-folder.ps1", "script de larp ou de VODKA : jamais distribué ni lancé" }
        };

        // Des extensions, en minuscules.
        static readonly Dictionary<string, string> extensions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { ".rpf", "archive du jeu" }, { ".ttpf", "fichier du jeu" }, { ".xvd", "paquet Xbox du jeu" }, { ".xvc", "paquet Xbox du jeu" },
            { ".pri", "fichier du paquet Xbox du jeu" }, { ".alignmentchunk", "fichier du paquet Xbox du jeu" },
            { ".cdxil", "shader de la console, tiré du jeu" },
            { ".log", "journal de ce PC" }, { ".dmp", "fichier de vidage de ce PC" }, { ".sav", "sauvegarde" }
        };

        // Les dossiers des fichiers de tiers (runtimes) : ils partent avec le texte de leur licence.
        public static readonly string[] DossiersDeTiers = { "d3d12", "dlss", "fsr", "streamline", "xess", "dstorage", "sdl3", "prerequis" };

        // null si ce chemin peut aller dans une publication ; sinon la raison.
        public static string Jamais(string chemin)
        {
            string c = Manifeste.CheminSur(chemin);
            if (c == null) return "chemin refusé (absolu, « .. », nom réservé ou caractère interdit)";
            string[] morceaux = c.ToLowerInvariant().Split('/');
            if (morceaux[0] == "jeu") return "fichier du jeu : le jeu ne sort jamais de ce PC";
            string r;
            for (int i = 0; i < morceaux.Length - 1; i++) if (dossiers.TryGetValue(morceaux[i], out r)) return "dossier « " + morceaux[i] + " » : " + r;
            string nom = morceaux[morceaux.Length - 1];
            if (noms.TryGetValue(nom, out r)) return r;
            // (1.5.1 : tout fichier dont le nom parle de Defender, comme le « 2b-Optional-Defender-Exclusion » de
            // larp et VODKA, plutôt que ce seul nom : le launcher ne touche jamais à la sécurité de Windows.)
            if (nom.IndexOf("defender", StringComparison.Ordinal) >= 0) return "script qui touche à Defender : jamais";
            if (nom.StartsWith("larp-image-", StringComparison.Ordinal)) return "code du jeu traduit (cache de larp ou de VODKA) : tiré du jeu";
            if (nom.StartsWith("layout_", StringComparison.Ordinal) && nom.EndsWith(".xml", StringComparison.Ordinal)) return "fichier du paquet Xbox du jeu";
            int point = nom.LastIndexOf('.');
            if (point >= 0 && extensions.TryGetValue(nom.Substring(point), out r)) return r;
            if (ParPc.EstUneSauvegarde(nom)) return "copie de secours ou fichier de passage";
            return null;
        }

        // « redistribuable » : un fichier de tiers (dossier d'un runtime) ou un texte de licence ;
        // « a-nous » : le reste (notre build, nos outils, le launcher).
        public static string ClasseParDefaut(string chemin)
        {
            string bas = chemin.ToLowerInvariant();
            string[] m = bas.Split('/');
            for (int i = 0; i < m.Length - 1; i++) if (Array.IndexOf(DossiersDeTiers, m[i]) >= 0 || m[i] == "licenses" || m[i] == "licences") return ManifestePublication.ClasseRedistribuable;
            string nom = m[m.Length - 1];
            if (nom.StartsWith("license", StringComparison.Ordinal) || nom.StartsWith("licence", StringComparison.Ordinal) || nom.Contains("notice")) return ManifestePublication.ClasseRedistribuable;
            if (EstRuntimeVc(nom)) return ManifestePublication.ClasseRedistribuable;
            return ManifestePublication.ClasseANous;
        }

        // Les DLL du runtime Visual C++ 2015-2022 (liste REDIST de Visual Studio, déploiement à côté du
        // programme) : redistribuables, avec leur notice.
        public static readonly string[] RuntimeVc = { "msvcp140.dll", "msvcp140_1.dll", "msvcp140_2.dll", "msvcp140_atomic_wait.dll", "msvcp140_codecvt_ids.dll", "vcruntime140.dll", "vcruntime140_1.dll", "concrt140.dll", "vccorlib140.dll" };

        public static bool EstRuntimeVc(string nom)
        {
            return Array.IndexOf(RuntimeVc, (nom ?? "").ToLowerInvariant()) >= 0;
        }

        // Les dossiers de tiers qui portent une DLL ou un programme sans aucun texte de licence à côté.
        public static List<string> LicencesManquantes(IEnumerable<string> chemins)
        {
            var parDossier = new Dictionary<string, bool[]>(StringComparer.OrdinalIgnoreCase);   // [0] : un binaire ; [1] : une licence
            foreach (string c in chemins)
            {
                int barre = c.LastIndexOf('/');
                if (barre < 0) continue;
                string dossier = c.Substring(0, barre);
                string dernier = dossier.Substring(dossier.LastIndexOf('/') + 1).ToLowerInvariant();
                if (Array.IndexOf(DossiersDeTiers, dernier) < 0) continue;
                bool[] e;
                if (!parDossier.TryGetValue(dossier, out e)) parDossier[dossier] = e = new bool[2];
                string nom = c.Substring(barre + 1).ToLowerInvariant();
                if (nom.EndsWith(".dll", StringComparison.Ordinal) || nom.EndsWith(".exe", StringComparison.Ordinal)) e[0] = true;
                if (nom.Contains("licen") || nom.Contains("notice")) e[1] = true;
            }
            return parDossier.Where(kv => kv.Value[0] && !kv.Value[1]).Select(kv => kv.Key).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    sealed class FichierPublie
    {
        public string Chemin;        // relatif au dossier d'installation, barres obliques
        public long Taille;
        public string Sha256;        // minuscules ; c'est aussi le nom du fichier dans la publication
        public string Classe;        // « a-nous » ou « redistribuable »

        public string Cle { get { return Chemin.ToLowerInvariant(); } }
        public bool EstLauncher { get { return string.Equals(Chemin, Appli.NomExe, StringComparison.OrdinalIgnoreCase); } }
    }

    sealed class ManifestePublication
    {
        public const int FormatConnu = 1;
        public const string NomFichier = "hnh-publication.json";
        public const string NomSignature = "hnh-publication.sig";
        public const string ProduitAttendu = "HNH build";
        public const long TailleMax = 4L * 1024 * 1024;
        public const long TailleFichierMax = 16L * 1024 * 1024 * 1024;
        public const string ClasseANous = "a-nous";
        public const string ClasseRedistribuable = "redistribuable";

        public int Format = FormatConnu;
        public string Produit = ProduitAttendu;
        public string Version = "";          // « HNH-2026.12.12.1 »
        public string Date = "";
        public string Base = "";             // « VODKA 0.6.3, hnh-vodka 5ebc7a0b »
        public string Precedente = "";
        public string LauncherMinimum = "";  // le launcher le plus ancien qui sait l'installer
        public readonly List<FichierPublie> Fichiers = new List<FichierPublie>();

        public long TailleTotale { get { long t = 0; foreach (var f in Fichiers) t += f.Taille; return t; } }

        public FichierPublie Chercher(string chemin)
        {
            foreach (var f in Fichiers) if (string.Equals(f.Chemin, chemin, StringComparison.OrdinalIgnoreCase)) return f;
            return null;
        }

        static readonly Regex formeVersion = new Regex(@"^HNH-\d{4}\.\d{2}\.\d{2}\.\d{1,4}\z", RegexOptions.CultureInvariant);

        // « HNH-2026.12.12.1 », et rien d'autre (ni espace, ni texte autour).
        public static bool VersionLisible(string v) { return v != null && formeVersion.IsMatch(v); }

        // Lit un manifeste. Une entrée douteuse fait refuser tout le manifeste (FormatException).
        public static ManifestePublication Lire(string texte)
        {
            object o = Json.Lire(texte);
            if (!(o is JsonObjet)) throw new FormatException("le manifeste n'est pas un objet JSON");
            var m = new ManifestePublication();
            m.Format = (int)(Json.Entier(o, "format") ?? 0);
            if (m.Format < 1) throw new FormatException("le manifeste ne dit pas son format");
            if (m.Format > FormatConnu) throw new FormatException("publication d'un format plus récent (" + m.Format + ") que ce launcher (" + FormatConnu + ") : il faut d'abord un launcher plus récent");
            m.Produit = Json.Txt(o, "produit", "");
            if (m.Produit != ProduitAttendu) throw new FormatException("ce n'est pas une publication de " + ProduitAttendu + " (« " + m.Produit + " »)");
            m.Version = Json.Txt(o, "version", "");
            if (!VersionLisible(m.Version)) throw new FormatException("version illisible : « " + m.Version + " » (attendu : HNH-AAAA.MM.JJ.N)");
            m.Date = Json.Txt(o, "date", "");
            m.Base = Json.Txt(o, "base", "");
            m.Precedente = Json.Txt(o, "precedente", "");
            m.LauncherMinimum = Json.Txt(o, "launcher_minimum", "");
            List<object> fichiers = Json.Liste(o, "fichiers");
            if (fichiers == null || fichiers.Count == 0) throw new FormatException("le manifeste ne liste aucun fichier");
            var vus = new HashSet<string>(StringComparer.Ordinal);
            foreach (object e in fichiers)
            {
                var f = new FichierPublie();
                string brut = Json.Txt(e, "chemin", null);
                f.Chemin = Manifeste.CheminSur(brut);
                if (f.Chemin == null) throw new FormatException("chemin refusé dans le manifeste : « " + brut + " »");
                string jamais = Classement.Jamais(f.Chemin);
                if (jamais != null) throw new FormatException("« " + f.Chemin + " » ne peut pas être dans une publication : " + jamais);
                if (ParPc.Est(f.Chemin)) throw new FormatException("« " + f.Chemin + " » est propre à chaque PC : jamais dans une publication");
                object taille = Json.Champ(e, "taille");
                if (!(taille is long) || (long)taille < 0 || (long)taille > TailleFichierMax) throw new FormatException("taille absente ou impossible pour « " + f.Chemin + " »");
                f.Taille = (long)taille;
                f.Sha256 = Json.Txt(e, "sha256", "") ?? "";
                if (!Manifeste.ShaValide(f.Sha256) || f.Sha256 != f.Sha256.ToLowerInvariant()) throw new FormatException("empreinte SHA-256 illisible pour « " + f.Chemin + " »");
                f.Classe = Json.Txt(e, "classe", "");
                if (f.Classe != ClasseANous && f.Classe != ClasseRedistribuable) throw new FormatException("classe inconnue « " + f.Classe + " » pour « " + f.Chemin + " »");
                if (!vus.Add(f.Cle)) throw new FormatException("fichier listé deux fois : « " + f.Chemin + " »");
                m.Fichiers.Add(f);
            }
            return m;
        }

        public string Ecrire()
        {
            var liste = new List<object>();
            foreach (FichierPublie f in Fichiers)
                liste.Add(new JsonObjet().Avec("chemin", f.Chemin).Avec("taille", f.Taille).Avec("sha256", f.Sha256).Avec("classe", f.Classe));
            var o = new JsonObjet()
                .Avec("format", (long)Format).Avec("produit", Produit).Avec("version", Version).Avec("date", Date).Avec("base", Base)
                .Avec("precedente", Precedente).Avec("launcher_minimum", LauncherMinimum)
                .Avec("nombre", (long)Fichiers.Count).Avec("taille_totale", TailleTotale).Avec("fichiers", liste);
            return Json.Ecrire(o);
        }
    }

    sealed class CleConfiance
    {
        public string Nom;
        public string Id;          // 16 chiffres hexadécimaux : le début du SHA-256 de la clé publique
        public byte[] Public;      // BCRYPT_ECCPUBLIC_BLOB de 72 octets : « ECS1 », 32, X, Y
    }

    // La signature d'une publication : ECDSA sur la courbe P-256, empreinte SHA-256, sur les octets
    // exacts de hnh-publication.json. La clé privée ne quitte jamais le PC principal (magasin de clés
    // de Windows, compte de l'utilisateur, non exportable) ; chaque launcher porte les clés publiques de
    // confiance (ressource cles-publication.txt, écrite à la compilation). Sans clé : pas de mise à
    // jour par GitHub (tout le reste du launcher marche).
    static class Signatures
    {
        public const string Algorithme = "ECDSA-P256-SHA256";
        public const string RessourceCles = "cles-publication.txt";
        public const string NomCleWindows = "HNH-Publication";
        public const int TailleSignatureMax = 4096;

        // (Remplaçable pendant un essai seulement.)
        public static List<CleConfiance> ClesEssai;

        public static string Id(byte[] blobPublic) { return Hachage.Octets(blobPublic).Substring(0, 16); }

        public static bool BlobValide(byte[] b)
        {
            return b != null && b.Length == 72 && b[0] == (byte)'E' && b[1] == (byte)'C' && b[2] == (byte)'S' && b[3] == (byte)'1' && BitConverter.ToInt32(b, 4) == 32;
        }

        // Une ligne « <nom> <clé publique en base64> » par clé ; « # » : commentaire.
        public static List<CleConfiance> LireCles(string texte)
        {
            var l = new List<CleConfiance>();
            foreach (string ligne in (texte ?? "").Split('\n'))
            {
                string t = ligne.Trim();
                if (t.Length == 0 || t.StartsWith("#", StringComparison.Ordinal)) continue;
                string[] p = t.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                byte[] b;
                try { b = Convert.FromBase64String(p[p.Length - 1]); } catch (FormatException) { continue; }
                if (!BlobValide(b)) continue;
                l.Add(new CleConfiance { Nom = p.Length > 1 ? p[0] : Id(b), Id = Id(b), Public = b });
            }
            return l;
        }

        public static string EcrireCle(string nom, byte[] blobPublic) { return nom + " " + Convert.ToBase64String(blobPublic); }

        public static List<CleConfiance> ClesDeConfiance()
        {
            if (ClesEssai != null) return ClesEssai;
            byte[] r = Installation.Ressource(RessourceCles);
            return r == null ? new List<CleConfiance>() : LireCles(Encoding.ASCII.GetString(r));
        }

        // Le fichier de signature (JSON) de ces octets, avec cette clé.
        public static byte[] Signer(byte[] donnees, ECDsaCng cle)
        {
            cle.HashAlgorithm = CngAlgorithm.Sha256;
            byte[] s = cle.SignData(donnees);
            byte[] pub = cle.Key.Export(CngKeyBlobFormat.EccPublicBlob);
            var o = new JsonObjet().Avec("format", 1L).Avec("algorithme", Algorithme).Avec("cle", Id(pub)).Avec("signature", Convert.ToBase64String(s));
            return new UTF8Encoding(false).GetBytes(Json.Ecrire(o));
        }

        // null si la signature est bonne et vient d'une clé de confiance ; sinon la raison.
        public static string Verifier(byte[] donnees, byte[] fichierSignature, IList<CleConfiance> cles)
        {
            if (cles == null || cles.Count == 0) return "ce launcher n'a aucune clé de publication : il ne peut rien vérifier";
            if (donnees == null) return "manifeste absent";
            if (fichierSignature == null || fichierSignature.Length == 0 || fichierSignature.Length > TailleSignatureMax) return "signature absente ou trop grande";
            object o;
            if (!Json.Essayer(Encoding.UTF8.GetString(fichierSignature), out o) || !(o is JsonObjet)) return "signature illisible";
            if ((Json.Entier(o, "format") ?? 0) != 1) return "signature d'un format inconnu";
            if (Json.Txt(o, "algorithme", "") != Algorithme) return "algorithme de signature inconnu (« " + Json.Txt(o, "algorithme", "") + " »)";
            string id = Json.Txt(o, "cle", "") ?? "";
            CleConfiance c = cles.FirstOrDefault(k => k.Id == id);
            if (c == null) return "signée par une clé que ce launcher ne connaît pas (" + id + ")";
            byte[] s;
            try { s = Convert.FromBase64String(Json.Txt(o, "signature", "") ?? ""); }
            catch (FormatException) { return "signature illisible"; }
            if (s.Length != 64) return "signature de longueur inattendue (" + s.Length + " octets)";
            try
            {
                using (CngKey k = CngKey.Import(c.Public, CngKeyBlobFormat.EccPublicBlob))
                using (var e = new ECDsaCng(k))
                {
                    e.HashAlgorithm = CngAlgorithm.Sha256;
                    return e.VerifyData(donnees, s) ? null : "la signature ne correspond pas au manifeste (modifié, abîmé ou d'une autre origine)";
                }
            }
            catch (CryptographicException e) { return "signature impossible à contrôler : " + e.Message; }
        }
    }

    sealed class OptionsPublication
    {
        public string Paquet;                  // notre build, rangé comme dans le dossier d'installation
        public string Sortie;                  // le dossier de la publication : ce qui partira dans la release
        public string Version = "";
        public string Precedente = "";
        public string Base = "";
        public string LauncherMinimum = "";
        public Func<byte[], byte[]> Signer;    // octets du manifeste -> fichier de signature
        public string DossierJeu;              // (facultatif) le jeu de ce PC : un fichier du paquet qui a le nom et la taille d'un de ses fichiers est refusé
        // (Au lieu de Paquet) la liste des fichiers : chemin dans l'installation -> fichier sur ce PC.
        // Sert au pack HNH-Setup, qui prend ses fichiers à plusieurs endroits sans les recopier d'abord.
        public Dictionary<string, string> Fichiers;
    }

    sealed class BilanPublication
    {
        public bool Reussi;
        public string Message = "";
        public ManifestePublication M;
        public readonly List<string> Refus = new List<string>();
        public int Nouveaux;           // fichiers écrits dans la sortie par cette préparation
        public long OctetsNouveaux;
        public double Secondes;
    }

    static class Publication
    {
        public static IEnumerable<string> Parcourir(string racine)
        {
            racine = Chemins.Propre(racine);
            foreach (string f in Directory.GetFiles(racine, "*", SearchOption.AllDirectories))
                yield return f.Substring(racine.Length).TrimStart('\\').Replace('\\', '/');
        }

        // Range le paquet en publication. Rien n'est écrit si un seul fichier est refusé ; le
        // manifeste et sa signature sont écrits en dernier.
        public static BilanPublication Preparer(OptionsPublication o, CancellationToken arret)
        {
            var b = new BilanPublication();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                bool parListe = o.Fichiers != null;
                string paquet = parListe ? "" : Chemins.Propre(o.Paquet), sortie = Chemins.Propre(o.Sortie);
                var origines = new Dictionary<string, string>(StringComparer.Ordinal);
                if (parListe)
                {
                    foreach (KeyValuePair<string, string> kv in o.Fichiers)
                    {
                        string c = Manifeste.CheminSur(kv.Key);
                        if (c == null) { b.Refus.Add(kv.Key + " : chemin refusé (absolu, « .. », nom réservé ou caractère interdit)"); continue; }
                        if (origines.Keys.Any(x => string.Equals(x, c, StringComparison.OrdinalIgnoreCase))) { b.Refus.Add(c + " : en double"); continue; }
                        if (!File.Exists(kv.Value)) { b.Refus.Add(c + " : introuvable sur ce PC (" + kv.Value + ")"); continue; }
                        if (Chemins.Memes(Path.GetDirectoryName(Chemins.Propre(kv.Value)), sortie)) { b.Refus.Add(c + " : déjà dans la sortie"); continue; }
                        origines[c] = Chemins.Propre(kv.Value);
                    }
                    if (b.Refus.Count > 0) throw new InvalidOperationException(b.Refus.Count + " fichier(s) refusé(s) : rien n'a été écrit");
                }
                else if (!Directory.Exists(paquet)) throw new InvalidOperationException("le paquet « " + paquet + " » n'existe pas");
                if (!ManifestePublication.VersionLisible(o.Version)) throw new InvalidOperationException("version illisible : « " + o.Version + " » (attendu : HNH-AAAA.MM.JJ.N)");
                if (o.Signer == null) throw new InvalidOperationException("aucune clé pour signer");
                if (!parListe && (Chemins.Memes(paquet, sortie) || (sortie + "\\").StartsWith(paquet + "\\", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("la publication ne peut pas être rangée dans le paquet lui-même");
                Func<string, string> origineDe = c => parListe ? origines[c] : Path.Combine(paquet, c.Replace('/', '\\'));

                // 1. Ce qui part, et ce qui est refusé.
                var jeu = new Dictionary<string, HashSet<long>>(StringComparer.OrdinalIgnoreCase);
                if (!string.IsNullOrEmpty(o.DossierJeu) && Directory.Exists(o.DossierJeu))
                    foreach (string f in Directory.GetFiles(o.DossierJeu, "*", SearchOption.AllDirectories))
                    {
                        HashSet<long> t;
                        string n = Path.GetFileName(f);
                        if (!jeu.TryGetValue(n, out t)) jeu[n] = t = new HashSet<long>();
                        t.Add(new FileInfo(f).Length);
                    }
                var chemins = (parListe ? origines.Keys.ToList() : Parcourir(paquet)).OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToList();
                if (chemins.Count == 0) throw new InvalidOperationException("le paquet est vide");
                foreach (string c in chemins)
                {
                    string r = Classement.Jamais(c);
                    if (r == null && ParPc.Est(c)) r = "propre à chaque PC";
                    if (r != null) { b.Refus.Add(c + " : " + r); continue; }
                    HashSet<long> tailles;
                    if (jeu.TryGetValue(Path.GetFileName(c), out tailles) && tailles.Contains(new FileInfo(origineDe(c)).Length))
                        b.Refus.Add(c + " : a le nom et la taille d'un fichier du jeu de ce PC");
                }
                foreach (string d in Classement.LicencesManquantes(chemins)) b.Refus.Add(d + "/ : fichiers de tiers sans le texte de leur licence (le joindre avant de publier)");
                if (b.Refus.Count > 0) throw new InvalidOperationException(b.Refus.Count + " fichier(s) ou dossier(s) refusé(s) : rien n'a été écrit");

                // 2. Les fichiers, rangés par empreinte (un même contenu n'est rangé qu'une fois).
                Directory.CreateDirectory(sortie);
                var m = new ManifestePublication
                {
                    Version = o.Version, Precedente = o.Precedente ?? "", Base = o.Base ?? "", LauncherMinimum = o.LauncherMinimum ?? "",
                    Date = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)
                };
                foreach (string c in chemins)
                {
                    arret.ThrowIfCancellationRequested();
                    string origine = origineDe(c);
                    var i = new FileInfo(origine);
                    string sha = Hachage.Fichier(origine, null, arret);
                    string dest = Path.Combine(sortie, sha);
                    if (!(File.Exists(dest) && new FileInfo(dest).Length == i.Length && Hachage.Fichier(dest, null, arret) == sha))
                    {
                        string o2 = origine;
                        ResultatCopie r = Copie.Copier(pos => { var f = new FileStream(o2, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan); if (pos > 0) f.Seek(pos, SeekOrigin.Begin); return f; },
                            dest, i.Length, sha, DateTime.MinValue, null, arret);
                        if (r.Annule) throw new OperationCanceledException();
                        if (!r.Reussi) throw new IOException(c + " : " + r.Erreur);
                        b.Nouveaux++;
                        b.OctetsNouveaux += i.Length;
                    }
                    m.Fichiers.Add(new FichierPublie { Chemin = c, Taille = i.Length, Sha256 = sha, Classe = Classement.ClasseParDefaut(c) });
                }

                // 3. Le manifeste (relu avant d'être posé), puis sa signature.
                string texte = m.Ecrire();
                ManifestePublication.Lire(texte);
                byte[] octets = new UTF8Encoding(false).GetBytes(texte);
                byte[] signature = o.Signer(octets);
                EcrireAtomique(Path.Combine(sortie, ManifestePublication.NomFichier), octets);
                EcrireAtomique(Path.Combine(sortie, ManifestePublication.NomSignature), signature);
                b.M = m;
                b.Reussi = true;
                b.Message = "Publication " + m.Version + " prête dans " + sortie + " : " + m.Fichiers.Count + " fichiers, " + Texte.Taille(m.TailleTotale)
                    + " (" + m.Fichiers.Select(f => f.Sha256).Distinct().Count() + " contenus distincts ; " + b.Nouveaux + " écrit(s) par cette préparation, " + Texte.Taille(b.OctetsNouveaux) + ").";
            }
            catch (OperationCanceledException) { b.Message = "Préparation arrêtée : aucun manifeste n'est écrit."; }
            catch (InvalidOperationException e) { b.Message = e.Message; }
            catch (IOException e) { b.Message = "La préparation s'est arrêtée : " + e.Message; }
            catch (UnauthorizedAccessException e) { b.Message = "La préparation s'est arrêtée : " + e.Message; }
            b.Secondes = sw.Elapsed.TotalSeconds;
            Journal.Info("Préparation d'une publication : " + (b.Reussi ? "faite" : "non faite") + ". " + b.Message);
            foreach (string r in b.Refus) Journal.Alerte("Publication, refusé : " + r);
            return b;
        }

        // Écrit un fichier sous un nom provisoire, vidé sur le disque, puis le met en place d'un seul geste.
        public static void EcrireAtomique(string fichier, byte[] octets)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            string tmp = fichier + ".tmp-hnh";
            using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                f.Write(octets, 0, octets.Length);
                f.Flush(true);
            }
            Natif.Remplacer(tmp, fichier);
        }
    }
}
