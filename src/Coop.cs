// HNH Launcher 1.8.0 : le coop à 4 joueurs sur le même écran (15 déc. 2026).
//
// Le mod « 4PlayersCoop » 1.1.0 de vyksav (GPL-3.0-or-later) tourne sur LarpCity 1.2.4, avec son propre programme
// (bin\larp-coop.exe) : ni VODKA ni HNH build. Tous les joueurs sont sur le même PC ; aucun réseau, aucun serveur.
//
// Ce que fait ce fichier :
//  - la liste du pack (ManifesteCoop.ParDefaut) : le launcher porte LA liste, la seule qui compte : les archives par
//    leur nom, leur taille et leur SHA-256, les fichiers du mod relus (ses trois programmes, son script de lancement,
//    ses deux listes), les bibliothèques de bin\. Une seule version : la 1.1.0, relue le 15 déc. 2026 (revue de
//    sécurité du mod, conditions C1 à C3 et D1). Une autre version du mod demande un autre launcher ;
//  - trois sources par archive, dans cet ordre : un fichier déjà sur ce PC (désigné par la personne, ou trouvé par
//    son nom dans le dossier d'archives du pack, Téléchargements, le dossier du launcher) ; un fichier de notre
//    release, si elle le porte (hnh-coop-4joueurs.json, signée comme nos publications, que seuls les launchers 1.8.0
//    et suivants demandent : elle dit seulement quelles archives de la liste du launcher sont dans la release) ;
//    l'adresse de la release 1.1.0 de l'auteur du mod (une seule origine admise). LarpCity 1.2.4 n'a plus
//    d'adresse : le dépôt de son auteur n'était plus en ligne le 15 déc. 2026 ;
//  - taille et SHA-256 vérifiés AVANT toute extraction ; un fichier donné par la personne n'est que lu ;
//  - extraction dans un dossier neuf (outil\coop-4joueurs.nouveau), jamais hors de lui (ni « .. », ni chemin absolu,
//    ni lien) ; de LarpCity, le dossier « Larp/ » est retiré, et ni le script d'exclusion de Defender ni les scripts
//    de LarpCity (configure, launch, series-s, series-x, update-from-old-folder) ne sont sortis ; le mod se pose
//    par-dessus ; puis tout est relu ;
//  - game-dir.txt et options.ini : écrits par le launcher, avec des valeurs connues (le script du mod met une valeur
//    d'options.ini telle quelle sur la ligne de commande du jeu) ;
//  - avant chaque partie : les mêmes empreintes relues, et le refus si un fichier que le launcher n'a pas installé
//    serait chargé dans le jeu (une extension de plus, une bibliothèque inconnue dans bin\) ;
//  - l'ancien dossier reste à côté (outil\coop-4joueurs.avant-<date>) : rien n'est effacé ;
//  - le lancement : le script du mod (scripts\launch-coop.ps1), comme launch-banc.ps1 pour VODKA, depuis un
//    environnement propre ; jamais de droits d'administrateur, jamais de règle de pare-feu ;
//  - la copie protégée des sauvegardes du coop (profile\data) avant chaque partie. La partie du jeu normal n'est
//    jamais copiée vers le coop d'ici : cela reste au banc.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Hnh
{
    sealed class ArchiveCoop
    {
        public const string Base = "base", Mod = "mod", Source = "source";
        public string Role = "", Nom = "", Sha256 = "", Adresse = "", Prefixe = "";
        public long Taille;
        public bool Release;                                   // elle est dans notre release, nommée par son SHA-256
        public List<string> Sauter = new List<string>();       // noms de fichiers jamais sortis de l'archive
    }

    sealed class FichierCoop
    {
        public string Chemin = "", Sha256 = "";
        public long Taille;
    }

    sealed class ManifesteCoop
    {
        public const string Produit = "hnh-coop";
        public const long TailleArchiveMax = 2L * 1024 * 1024 * 1024;
        // La seule origine externe admise : la release du mod chez son auteur.
        public const string OrigineMod = "https://github.com/vyksav/4PlayersCoop/releases/download/";

        // Le premier launcher qui sait lire la liste du coop d'une release. (Essais seulement : le launcher que compile
        // essais.ps1 porte une version plus ancienne, 1.1.0 ; la valeur d'essai le dit, comme Publication.LauncherReleaseVodkaEssai.)
        public const string LauncherMinimumVrai = "1.8.0";
        public static string LauncherMinimumEssai;

        public string Cle = Coop.Cle, Nom = Coop.Nom, Mod = "", VersionMod = "", Auteur = "", Licence = "", Base = "", LauncherMinimum = LauncherMinimumEssai ?? LauncherMinimumVrai;
        public List<ArchiveCoop> Archives = new List<ArchiveCoop>();
        public List<FichierCoop> Verifies = new List<FichierCoop>();          // les fichiers du mod relus après l'extraction et avant chaque partie
        public List<FichierCoop> Bibliotheques = new List<FichierCoop>();     // les .dll de bin\ : relues aussi ; toute autre .dll de bin\ empêche de lancer
        public bool DuLauncher;
        public bool ReleaseLue;                                                // notre release a dit lesquelles de ces archives elle porte

        public ArchiveCoop De(string role) { return Archives.FirstOrDefault(a => a.Role == role); }
        public IEnumerable<ArchiveCoop> AInstaller { get { return new[] { De(ArchiveCoop.Base), De(ArchiveCoop.Mod) }; } }

        // Le pack 1.1.0, le seul que ce launcher installe et lance (revue de sécurité du mod, 15 déc. 2026, condition C1) :
        // tailles et SHA-256 des archives d'origine, des fichiers du mod (ses trois programmes, son script de lancement,
        // Play-Coop.cmd, PROVENANCE.json, SHA256SUMS.txt) et des onze bibliothèques que LarpCity 1.2.4 range dans bin\.
        public static ManifesteCoop ParDefaut()
        {
            const string v = OrigineMod + "v1.1.0/";
            var m = new ManifesteCoop { Mod = "4PlayersCoop", VersionMod = "1.1.0", Auteur = "vyksav", Licence = "GPL-3.0-or-later", Base = "LarpCity 1.2.4", DuLauncher = true };
            m.Archives.Add(new ArchiveCoop
            {
                Role = ArchiveCoop.Base, Nom = "larp-v1.2.4-windows-FULL.zip", Taille = 133985603, Sha256 = "fedad17e1312dbd43ced5534c3f766c4b52fd7abc42a477ed6ff1cb60e022f67",
                Prefixe = "Larp/",
                // Jamais sortis : le script d'exclusion de Defender, et les scripts de LarpCity (le launcher n'en lance aucun).
                Sauter = new List<string> { "2b-Optional-Defender-Exclusion-RunAsAdmin.bat", "configure.cmd", "configure.ps1", "launch.ps1", "series-s.cmd", "series-x.cmd", "update-from-old-folder.cmd", "update-from-old-folder.ps1" }
            });
            m.Archives.Add(new ArchiveCoop
            {
                Role = ArchiveCoop.Mod, Nom = "4PlayersCoop-v1.1.0-Windows-x64.zip", Taille = 8591389, Sha256 = "d0de64e46e6bf94604fb63b93d0cbfb317afed0f3459c5cfbc023a9eb6982220",
                Adresse = v + "4PlayersCoop-v1.1.0-Windows-x64.zip"
            });
            m.Archives.Add(new ArchiveCoop
            {
                Role = ArchiveCoop.Source, Nom = "4PlayersCoop-v1.1.0-Corresponding-Source.zip", Taille = 47670757, Sha256 = "ec066c88432460f7bdad643d4012c275e16d980a36bfcebdeb80ce75ab67ff91",
                Adresse = v + "4PlayersCoop-v1.1.0-Corresponding-Source.zip"
            });
            Action<string, long, string> relu = (c, t, s) => m.Verifies.Add(new FichierCoop { Chemin = c, Taille = t, Sha256 = s });
            relu("bin/larp-coop.exe", 17783296, "536408f81e535677299dd09c2387fefeab2dc5e5b03e16686e6c45532f2d9cd0");
            relu("runtime/shvi/shvi_core.dll", 945152, "4266c7f3e6cd6aa2df39e6780ed6605bac715b5f961d953d33baaceda8ba37b1");
            relu("runtime/shvi/plugins/story_probe.asi", 700928, "65283f77d6028d952dc82102d3e7796077001e8cfc1d7ceefad8956c3c873a37");
            relu("scripts/launch-coop.ps1", 4227, "c8c4609084ece18e07ac6a2b4b93be55c8b67221e1e4aea9f1757fc8c51254b2");
            relu("Play-Coop.cmd", 160, "0b5125d5335e2249af3de6cb84db322390e73ddc05575a4eac7e4ac20464cf82");
            relu("PROVENANCE.json", 3111, "da57e3cfbf0cfb43f2b90383a80a2be911fe6dcca988daf8e0cd507e2955ea57");
            relu("SHA256SUMS.txt", 22671, "c129edb43b2ad1cf97b84c41b76ad15418ed4a99e4e160c46f8555631ccfef7f");
            Action<string, long, string> dll = (c, t, s) => m.Bibliotheques.Add(new FichierCoop { Chemin = c, Taille = t, Sha256 = s });
            dll("bin/D3D12/D3D12Core.dll", 4874024, "70a6d47d335b4a15180544c01a35b84474522a369dc582d85fe057313a3aeaa0");
            dll("bin/D3D12/d3d12SDKLayers.dll", 5832504, "3140822f550003d322b0a0681e0c40af7364c561296a1d7eeb96b3258c9cd32d");
            dll("bin/dlss/nvngx_dlss.dll", 58956912, "d00b5b0ab29c3ca101b70c3a5ecb3a01b7ef33766a3383a28a18623083e6123e");
            dll("bin/dlss/nvngx_dlssd.dll", 48343664, "b49435ae346f227feafe7bbe937d88277ea0ee7323975ec06488f377fdb46cee");
            dll("bin/dlss/nvngx_dlssg.dll", 7506544, "8d59d49b36410dd6b62fef2503a5871d347415bd85d943fa0848563a95dd50c7");
            dll("bin/fsr/amd_fidelityfx_framegeneration_dx12.dll", 29679376, "e6843252f58b0341a0d80f6a20bc0d840643ee95bc48c22cac08745344577bb6");
            dll("bin/fsr/amd_fidelityfx_loader_dx12.dll", 39184, "e2191d3c0828be45eb8affd4e3ec0378f2293adc345b772a7170edcf3b021ecb");
            dll("bin/fsr/amd_fidelityfx_upscaler_dx12.dll", 57664272, "aad4fccccb29084a655f9a4f9f613bd22c8c03fb4a0f8840148cc6543b4ccace");
            dll("bin/msvcp140.dll", 553552, "def46aa6a8f72f27bafac0c43334419486a4d1dcdb6c479a8ef7034b3e1fa4cb");
            dll("bin/vcruntime140.dll", 123472, "184146852727a9db4eea06178716bec3cdbb1015c911f6b0f915b184ad7775b2");
            dll("bin/vcruntime140_1.dll", 47264, "e6bfb3662ab4b1969a73441dbe35c96d51441b6bff8cf1fe7430bd5b246ca605");
            return m;
        }

        // Le même pack : même mod, même version, mêmes archives (rôle, nom, taille, SHA-256).
        public bool MemePack(ManifesteCoop autre)
        {
            return autre != null && Mod == autre.Mod && VersionMod == autre.VersionMod && Archives.Count == autre.Archives.Count
                && Archives.All(a => autre.Archives.Any(b => b.Role == a.Role && b.Nom == a.Nom && b.Taille == a.Taille && b.Sha256 == a.Sha256));
        }

        static readonly Regex formeNom = new Regex(@"^[A-Za-z0-9][A-Za-z0-9._-]{0,150}\.zip\z", RegexOptions.CultureInvariant);
        static readonly Regex formeTexte = new Regex(@"^[A-Za-z0-9][A-Za-z0-9 ._+-]{0,60}\z", RegexOptions.CultureInvariant);

        static bool Sha(string s) { return s != null && s.Length == 64 && s.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')); }

        // null si cette adresse est admise (ou vide) ; sinon la raison.
        public static string RefusAdresse(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return "adresse illisible";
            if (u.Scheme != Uri.UriSchemeHttps || !u.IsDefaultPort || u.UserInfo.Length > 0 || u.Query.Length > 0 || u.Fragment.Length > 0) return "adresse refusée (https seulement, sans identifiants ni paramètres)";
            if (!url.StartsWith(OrigineMod, StringComparison.Ordinal)) return "adresse hors de la release du mod chez son auteur";
            if (url.IndexOf("/../", StringComparison.Ordinal) >= 0 || url.IndexOf("/./", StringComparison.Ordinal) >= 0 || url.IndexOf('\\') >= 0 || url.IndexOf('%') >= 0) return "adresse refusée (chemin relatif ou caractère encodé)";
            return null;
        }

        // La liste d'une release (strict : au moindre doute, toute la liste est refusée ; InvalidDataException). Elle ne
        // donne ni adresse, ni fichier à relire : seulement les archives, et lesquelles sont dans la release.
        public static ManifesteCoop Lire(byte[] octets)
        {
            if (octets == null || octets.Length == 0 || octets.Length > 64 * 1024) throw new InvalidDataException("liste du coop absente ou trop grande");
            object o;
            if (!Json.Essayer(new UTF8Encoding(false, false).GetString(octets), out o) || !(o is JsonObjet)) throw new InvalidDataException("liste du coop illisible");
            if ((Json.Entier(o, "format") ?? 0) != 1) throw new InvalidDataException("liste du coop d'un format inconnu");
            if (Json.Txt(o, "produit", "") != Produit) throw new InvalidDataException("ce fichier n'est pas une liste du coop");
            if (Json.Txt(o, "cle", "") != Coop.Cle) throw new InvalidDataException("liste d'un autre pack (« " + Json.Txt(o, "cle", "") + " »)");
            var m = new ManifesteCoop
            {
                Mod = Json.Txt(o, "mod", "") ?? "", VersionMod = Json.Txt(o, "version_mod", "") ?? "", Auteur = Json.Txt(o, "auteur", "") ?? "",
                Licence = Json.Txt(o, "licence", "") ?? "", Base = Json.Txt(o, "base", "") ?? "", LauncherMinimum = Json.Txt(o, "launcher_minimum", "") ?? ""
            };
            foreach (string t in new[] { m.Mod, m.VersionMod, m.Auteur, m.Licence, m.Base, m.LauncherMinimum })
                if (!formeTexte.IsMatch(t)) throw new InvalidDataException("liste du coop : texte illisible (« " + t + " »)");
            List<object> la = Json.Liste(o, "archives");
            if (la == null || la.Count == 0 || la.Count > 8) throw new InvalidDataException("liste du coop sans archive");
            foreach (object x in la)
            {
                if (!(x is JsonObjet)) throw new InvalidDataException("liste du coop : archive illisible");
                var a = new ArchiveCoop { Role = Json.Txt(x, "role", "") ?? "", Nom = Json.Txt(x, "nom", "") ?? "", Sha256 = Json.Txt(x, "sha256", "") ?? "", Taille = Json.Entier(x, "taille") ?? 0, Release = Json.Bool(x, "release") ?? false };
                if (a.Role != ArchiveCoop.Base && a.Role != ArchiveCoop.Mod && a.Role != ArchiveCoop.Source) throw new InvalidDataException("liste du coop : rôle inconnu (« " + a.Role + " »)");
                if (!formeNom.IsMatch(a.Nom)) throw new InvalidDataException("liste du coop : nom d'archive illisible");
                if (!Sha(a.Sha256)) throw new InvalidDataException("liste du coop : empreinte illisible pour " + a.Nom);
                if (a.Taille <= 0 || a.Taille > TailleArchiveMax) throw new InvalidDataException("liste du coop : taille refusée pour " + a.Nom);
                if (m.Archives.Any(y => y.Role == a.Role || y.Nom.Equals(a.Nom, StringComparison.OrdinalIgnoreCase) || y.Sha256 == a.Sha256)) throw new InvalidDataException("liste du coop : archive en double (" + a.Nom + ")");
                m.Archives.Add(a);
            }
            if (m.De(ArchiveCoop.Base) == null || m.De(ArchiveCoop.Mod) == null) throw new InvalidDataException("liste du coop : il faut une archive « base » et une archive « mod »");
            return m;
        }

        public byte[] Ecrire()
        {
            var archives = new List<object>();
            foreach (ArchiveCoop a in Archives)
                archives.Add(new JsonObjet().Avec("role", a.Role).Avec("nom", a.Nom).Avec("taille", a.Taille).Avec("sha256", a.Sha256).Avec("release", a.Release));
            var o = new JsonObjet().Avec("format", 1L).Avec("produit", Produit).Avec("cle", Cle).Avec("nom", Nom).Avec("mod", Mod).Avec("version_mod", VersionMod).Avec("auteur", Auteur)
                .Avec("licence", Licence).Avec("base", Base).Avec("launcher_minimum", LauncherMinimum).Avec("archives", archives);
            return new UTF8Encoding(false).GetBytes(Json.Ecrire(o));
        }
    }

    sealed class OptionsCoop
    {
        public string Racine = "";                                       // l'installation (le jeu est dans <Racine>\jeu)
        public ManifesteCoop Manifeste;                                  // null : la liste du launcher (les essais donnent la leur)
        public List<string> FichiersDonnes = new List<string>();         // « Choisir le fichier… » : lus seulement
        public List<string> DossiersLocaux;                              // null : Coop.DossiersParDefaut
        public Func<ArchiveCoop, long, CancellationToken, Stream> OuvrirRelease;   // null : pas de release
        public Func<ArchiveCoop, long, CancellationToken, Stream> OuvrirAdresse;   // null : pas de réseau
        public DateTime? Quand;                                          // (essais)
    }

    sealed class ResultatCoop
    {
        public bool Reussi;
        public string Message = "", Dossier = "", Ancien = "";
        public readonly List<string> Lignes = new List<string>();
        public readonly List<ArchiveCoop> Manquantes = new List<ArchiveCoop>();
        public readonly List<string> Sautes = new List<string>();
        public readonly List<string> Refuses = new List<string>();     // fichiers donnés qui ne sont pas une archive du pack
        public int Fichiers;
        public long Octets;
    }

    sealed class EtatCoop
    {
        public string Dossier = "", DossierJeu = "", VersionMod = "", BaseMod = "", InstalleLe = "";
        public bool Present, Pret;
        public readonly List<string> Manques = new List<string>();
    }

    sealed class CopieCoop
    {
        public string Dossier = "", Erreur = "";
        public int Fichiers;
        public long Octets;
        public bool Reussie, Rien, DejaFaite;
        public string Phrase
        {
            get
            {
                if (Rien) return "copie protégée : pas encore de partie en coop, rien à copier";
                if (DejaFaite) return "copie protégée : rien n'a changé depuis la dernière (" + Dossier + ")";
                return "copie protégée : " + Texte.Pluriel(Fichiers, "fichier", "fichiers") + " du coop, relus, dans " + Dossier;
            }
        }
    }

    static class Coop
    {
        public const string Cle = "coop-4joueurs";
        public const string Nom = "Coop 4 joueurs (même écran)";
        public const string Dossier = @"outil\coop-4joueurs";
        public const string DossierArchives = @"outil\coop-4joueurs-archives";
        public const string NomManifeste = "hnh-coop-4joueurs.json", NomSignature = "hnh-coop-4joueurs.sig";
        public const string Marque = "hnh-coop.json";
        public const string ScriptZip = "scripts/launch-coop.ps1";
        public const string Script = @"scripts\launch-coop.ps1", Exe = @"bin\larp-coop.exe", Manuel = "CONTROLS.md";
        public const string Donnees = @"profile\data", JournalJeu = @"profile\logs\play.log";
        public const string DossierExtensions = @"runtime\shvi\plugins";
        // options.ini : le script du mod met sa valeur « stream_budget » telle quelle sur la ligne de commande du jeu.
        // Le launcher écrit donc ce fichier lui-même, avec ces valeurs connues (celles de l'auteur ; revue de sécurité, C3).
        public const string NomOptions = "options.ini";
        public const string TexteOptions = "; Ecrit par HNH Launcher avant chaque partie en coop : ne pas le modifier, il est reecrit.\r\nframe_rate = 60\r\nstream_budget = default\r\n";
        // Avant le script du mod (qui retire lui-même LARP_*, puis pose les siennes) : aucune de ces variables n'est héritée.
        public static readonly string[] VariablesRetirees = { "VICTORY_", "SHVI_", "DARNER_" };
        public const string SeriesX = "series-x", SeriesS = "series-s";
        public const int EntreesMax = 20000;
        public const long ExtraitMax = 4L * 1024 * 1024 * 1024;

        // Les phrases de la carte (les mêmes partout ; jamais un prénom).
        public const string Phrase = "Tous les joueurs sont sur ce PC, devant le même écran : une manette par joueur (le clavier et la souris comptent pour un). Dans le jeu : F8, puis P2, puis Créer P2. Pas de jeu en réseau.";
        public const string PhraseMod = "Mod de vyksav, version 1.1.0, sur LarpCity 1.2.4 : les FPS ne sont pas ceux du HNH build.";
        public const string PhraseLarpCity = "L'archive de LarpCity (larp-v1.2.4-windows-FULL.zip) n'est plus proposée par son auteur : il faut l'avoir déjà. Donne-la avec « Choisir le fichier… », ou copie-la depuis le PC qui l'a déjà, dans Téléchargements ou dans le dossier d'archives du coop.";

        public static string DossierDe(string racine) { return Path.Combine(racine, Dossier); }
        public static string ArchivesDe(string racine) { return Path.Combine(racine, DossierArchives); }
        public static string CopiesDe(string racine) { return Path.Combine(racine, "journal", "sauvegardes-coop"); }

        // ---------- Les chemins sûrs ----------

        static readonly string[] reserves = { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };

        // Le chemin relatif (séparateurs de Windows) d'une entrée d'archive ; null si elle pourrait sortir du dossier ou
        // n'est pas un nom ordinaire : barre inverse, « : », barre en tête, « . » ou « .. », nom vide, caractère de
        // contrôle ou interdit par Windows, nom réservé, nom qui finit par un point ou un blanc.
        public static string CheminEntree(string nom)
        {
            if (string.IsNullOrEmpty(nom) || nom.Length > 400) return null;
            if (nom.IndexOf('\\') >= 0 || nom.IndexOf(':') >= 0 || nom[0] == '/') return null;
            string n = nom.EndsWith("/", StringComparison.Ordinal) ? nom.Substring(0, nom.Length - 1) : nom;
            if (n.Length == 0) return null;
            string[] parts = n.Split('/');
            if (parts.Length > 32) return null;
            foreach (string s in parts)
            {
                if (s.Length == 0 || s == "." || s == ".." || s.Length > 200) return null;
                if (s[s.Length - 1] == '.' || s[s.Length - 1] == ' ' || s[0] == ' ') return null;
                foreach (char c in s) if (c < 32 || c == 127 || "<>\"|?*".IndexOf(c) >= 0) return null;
                int k = s.IndexOf('.');
                if (Array.IndexOf(reserves, (k >= 0 ? s.Substring(0, k) : s).Trim().ToUpperInvariant()) >= 0) return null;
            }
            return string.Join("\\", parts);
        }

        // Jamais sorti d'une archive : le script d'exclusion de Defender (et tout fichier « defender »), et les noms
        // que la liste donne.
        public static bool ASauter(string feuille, ArchiveCoop a)
        {
            if (feuille.IndexOf("defender", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return a != null && a.Sauter.Any(s => s.Equals(feuille, StringComparison.OrdinalIgnoreCase));
        }

        static bool EstUnLien(string chemin)
        {
            try { return (File.GetAttributes(chemin) & FileAttributes.ReparsePoint) != 0; } catch { return false; }
        }

        // ---------- L'extraction ----------

        // Sort l'archive (déjà vérifiée : taille et SHA-256) dans « destination », un dossier à nous. Toute l'archive est
        // relue avant d'écrire le premier fichier : une seule entrée douteuse, et rien n'est sorti. Rend le nombre de fichiers.
        public static int Extraire(string archive, ArchiveCoop a, string destination, Suivi suivi, CancellationToken arret, List<string> sautes, ref long octets)
        {
            string racine = Path.GetFullPath(destination).TrimEnd('\\');
            int n = 0;
            using (ZipArchive z = ZipFile.OpenRead(archive))
            {
                if (z.Entries.Count > EntreesMax) throw new InvalidDataException("archive refusée : trop d'entrées (" + z.Entries.Count + ")");
                var plan = new List<KeyValuePair<ZipArchiveEntry, string>>();
                long total = 0;
                string prefixe = a != null ? a.Prefixe ?? "" : "";
                foreach (ZipArchiveEntry e in z.Entries)
                {
                    string nom = e.FullName;
                    if (CheminEntree(nom) == null) throw new InvalidDataException("archive refusée : une entrée sortirait du dossier ou porte un nom interdit (« " + Montrer(nom) + " »)");
                    // (Un lien symbolique d'Unix : jamais.)
                    if (((e.ExternalAttributes >> 16) & 0xF000) == 0xA000) throw new InvalidDataException("archive refusée : elle contient un lien (« " + Montrer(nom) + " »)");
                    if (prefixe.Length > 0)
                    {
                        if (nom.Equals(prefixe, StringComparison.Ordinal)) continue;
                        if (!nom.StartsWith(prefixe, StringComparison.Ordinal)) throw new InvalidDataException("archive refusée : une entrée est hors du dossier « " + prefixe + " » (« " + Montrer(nom) + " »)");
                        nom = nom.Substring(prefixe.Length);
                    }
                    bool dossier = nom.EndsWith("/", StringComparison.Ordinal);
                    string rel = CheminEntree(nom);
                    if (rel == null) throw new InvalidDataException("archive refusée : entrée illisible (« " + Montrer(e.FullName) + " »)");
                    string plein = Path.GetFullPath(Path.Combine(racine, rel));
                    if (!plein.StartsWith(racine + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("archive refusée : une entrée sortirait du dossier (« " + Montrer(e.FullName) + " »)");
                    if (!dossier && ASauter(Path.GetFileName(rel), a)) { if (sautes != null) sautes.Add(rel); continue; }
                    total += Math.Max(0, e.Length);
                    if (total > ExtraitMax) throw new InvalidDataException("archive refusée : son contenu dépasse " + Texte.Taille(ExtraitMax));
                    plan.Add(new KeyValuePair<ZipArchiveEntry, string>(e, dossier ? plein + "\\" : plein));
                }
                Directory.CreateDirectory(racine);
                byte[] t = new byte[1 << 16];
                foreach (KeyValuePair<ZipArchiveEntry, string> p in plan)
                {
                    arret.ThrowIfCancellationRequested();
                    if (p.Value.EndsWith("\\", StringComparison.Ordinal)) { Directory.CreateDirectory(p.Value); continue; }
                    string parent = Path.GetDirectoryName(p.Value);
                    Directory.CreateDirectory(parent);
                    if (EstUnLien(parent)) throw new InvalidDataException("extraction refusée : « " + parent + " » est un lien");
                    long attendu = p.Key.Length, ecrit = 0;
                    using (Stream s = p.Key.Open())
                    using (var f = new FileStream(p.Value, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
                    {
                        int k;
                        while ((k = s.Read(t, 0, t.Length)) > 0)
                        {
                            arret.ThrowIfCancellationRequested();
                            ecrit += k;
                            if (ecrit > attendu) throw new InvalidDataException("archive refusée : « " + Montrer(p.Key.FullName) + " » est plus longue qu'annoncé");
                            f.Write(t, 0, k);
                            if (suivi != null) suivi.Ajouter(k);
                        }
                    }
                    if (ecrit != attendu) throw new InvalidDataException("archive refusée : « " + Montrer(p.Key.FullName) + " » est incomplète");
                    octets += ecrit;
                    n++;
                    if (suivi != null) suivi.FichierFait();
                }
            }
            return n;
        }

        static string Montrer(string nom)
        {
            var sb = new StringBuilder();
            foreach (char c in nom ?? "") sb.Append(c < 32 || c == 127 ? '?' : c);
            return sb.Length > 120 ? sb.ToString(0, 120) + "…" : sb.ToString();
        }

        // ---------- Les sources d'une archive ----------

        static readonly Guid dossierTelechargements = new Guid("374DE290-123F-4565-9164-39C4925E467B");

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);

        // Le dossier Téléchargements de la personne (celui que Windows connaît, même déplacé) ; « » s'il ne se lit pas.
        public static string Telechargements()
        {
            IntPtr p = IntPtr.Zero;
            try
            {
                if (SHGetKnownFolderPath(dossierTelechargements, 0, IntPtr.Zero, out p) == 0 && p != IntPtr.Zero) return Marshal.PtrToStringUni(p) ?? "";
            }
            catch { }
            finally { if (p != IntPtr.Zero) Marshal.FreeCoTaskMem(p); }
            try
            {
                string u = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                return string.IsNullOrEmpty(u) ? "" : Path.Combine(u, "Downloads");
            }
            catch { return ""; }
        }

        // Où une archive déjà sur ce PC est cherchée, par son nom : le dossier d'archives du pack, Téléchargements, le
        // dossier du launcher, l'installation. Jamais plus profond (aucun parcours du disque).
        public static List<string> DossiersParDefaut(string racine)
        {
            var l = new List<string>();
            foreach (string d in new[] { string.IsNullOrEmpty(racine) ? "" : ArchivesDe(racine), Telechargements(), Chemins.DossierExe ?? "", racine ?? "" })
                if (d.Length > 0 && !l.Any(x => Chemins.Memes(x, d))) l.Add(d);
            return l;
        }

        // Les fichiers de ce nom (ou « nom (1).zip », comme un navigateur renomme un doublon) et de cette taille.
        public static List<string> Candidats(ArchiveCoop a, IEnumerable<string> dossiers)
        {
            var l = new List<string>();
            string sans = Path.GetFileNameWithoutExtension(a.Nom);
            var forme = new Regex("^" + Regex.Escape(sans) + @"( \(\d{1,3}\))?\.zip\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            foreach (string d in dossiers ?? new string[0])
            {
                try
                {
                    if (string.IsNullOrEmpty(d) || !Directory.Exists(d)) continue;
                    foreach (string f in Directory.EnumerateFiles(d, sans + "*.zip", SearchOption.TopDirectoryOnly).OrderBy(x => x.Length).ThenBy(x => x, StringComparer.OrdinalIgnoreCase))
                        if (forme.IsMatch(Path.GetFileName(f)) && new FileInfo(f).Length == a.Taille) l.Add(f);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            }
            return l;
        }

        // null si ce fichier est bien l'archive (taille, puis SHA-256) ; sinon la raison. Le fichier n'est que lu.
        public static string RefusFichier(string fichier, ArchiveCoop a, CancellationToken arret)
        {
            try
            {
                var i = new FileInfo(fichier);
                if (!i.Exists) return "le fichier n'existe pas";
                if (i.Length != a.Taille) return "ce n'est pas le bon fichier : " + i.Length.ToString("N0", Texte.Fr) + " octets au lieu de " + a.Taille.ToString("N0", Texte.Fr);
                string sha;
                using (var f = new FileStream(fichier, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan)) sha = Hachage.Flux(f, long.MaxValue, null, arret);
                return sha == a.Sha256 ? null : "ce n'est pas le bon fichier : son empreinte (SHA-256) n'est pas celle attendue";
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return "le fichier ne se lit pas (" + e.Message + ")"; }
        }

        // Fait venir l'archive dans le dossier d'archives du pack (« .partiel », avec reprise), puis la vérifie. Rend son
        // chemin, ou null (la raison est dans « lignes »). Un téléchargement abîmé est retiré et repris une fois de zéro.
        static string FaireVenir(ArchiveCoop a, string dossierArchives, Func<long, Stream> ouvrir, string source, Suivi suivi, CancellationToken arret, List<string> lignes)
        {
            string fin = Path.Combine(dossierArchives, a.Nom), partiel = fin + ".partiel";
            Directory.CreateDirectory(dossierArchives);
            for (int essai = 0; essai < 2; essai++)
            {
                arret.ThrowIfCancellationRequested();
                try
                {
                    long position = File.Exists(partiel) ? new FileInfo(partiel).Length : 0;
                    if (position > a.Taille) { File.Delete(partiel); position = 0; }
                    if (position < a.Taille)
                    {
                        if (suivi != null) { suivi.Commencer("Téléchargement de " + a.Nom + " (" + source + ")", a.Taille, 1); suivi.Ajouter(position); }
                        using (Stream s = ouvrir(position))
                        using (var f = new FileStream(partiel, FileMode.Append, FileAccess.Write, FileShare.Read, 1 << 16))
                        {
                            byte[] t = new byte[1 << 16];
                            long recu = position;
                            int k;
                            while ((k = s.Read(t, 0, t.Length)) > 0)
                            {
                                arret.ThrowIfCancellationRequested();
                                recu += k;
                                if (recu > a.Taille) throw new InvalidDataException("plus long qu'annoncé");
                                f.Write(t, 0, k);
                                if (suivi != null) suivi.Ajouter(k);
                            }
                            f.Flush(true);
                        }
                    }
                    string refus = RefusFichier(partiel, a, arret);
                    if (refus == null)
                    {
                        if (File.Exists(fin)) File.Delete(fin);      // (un ancien téléchargement de ce nom, à nous, qui n'était pas le bon)
                        File.Move(partiel, fin);
                        lignes.Add(a.Nom + " : téléchargée (" + source + "), taille et empreinte vérifiées");
                        return fin;
                    }
                    lignes.Add(a.Nom + " : reçue de " + source + ", refusée (" + refus + ")" + (essai == 0 ? " ; reprise de zéro" : ""));
                    try { File.Delete(partiel); } catch (IOException) { }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException || e is System.Net.WebException || e is DepotInjoignable || e is InvalidOperationException)
                {
                    lignes.Add(a.Nom + " : " + source + " ne l'a pas donnée (" + e.Message + ")");
                    if (e is InvalidDataException) { try { File.Delete(partiel); } catch (IOException) { } }
                    else return null;       // (une coupure : le « .partiel » reste, la prochaine fois reprend où il en est)
                }
            }
            return null;
        }

        // L'archive, vérifiée : un fichier donné par la personne, un fichier déjà sur ce PC, notre release, puis
        // l'adresse de l'auteur du mod. null si aucune source ne la donne.
        static string Obtenir(ArchiveCoop a, OptionsCoop o, Suivi suivi, CancellationToken arret, List<string> lignes, List<string> refuses)
        {
            var vus = new List<string>();
            IEnumerable<string> donnes = o.FichiersDonnes.Where(f => !string.IsNullOrEmpty(f));
            foreach (string f in donnes.Concat(Candidats(a, o.DossiersLocaux ?? DossiersParDefaut(o.Racine))))
            {
                if (vus.Any(x => Chemins.Memes(x, f))) continue;
                vus.Add(f);
                bool donne = o.FichiersDonnes.Any(x => Chemins.Memes(x, f));
                // (Un fichier donné pour une autre archive du pack : sa taille le dit tout de suite, sans le relire.)
                try { if (donne && new FileInfo(f).Exists && new FileInfo(f).Length != a.Taille) continue; } catch (IOException) { continue; }
                if (suivi != null) { suivi.Etape = "Vérification de " + a.Nom; suivi.Courant = f; }
                string refus = RefusFichier(f, a, arret);
                if (refus == null) { lignes.Add(a.Nom + " : " + (donne ? "le fichier donné" : "trouvée sur ce PC") + " (" + f + "), taille et empreinte vérifiées"); return f; }
                lignes.Add(a.Nom + " : " + f + " refusé (" + refus + ")");
                if (donne && refuses != null && !refuses.Any(x => Chemins.Memes(x, f))) refuses.Add(f);
            }
            string da = ArchivesDe(o.Racine);
            if (a.Release && o.OuvrirRelease != null)
            {
                string r = FaireVenir(a, da, p => o.OuvrirRelease(a, p, arret), "notre release GitHub", suivi, arret, lignes);
                if (r != null) return r;
            }
            if (!string.IsNullOrEmpty(a.Adresse) && o.OuvrirAdresse != null && ManifesteCoop.RefusAdresse(a.Adresse) == null)
            {
                string r = FaireVenir(a, da, p => o.OuvrirAdresse(a, p, arret), "la release de l'auteur du mod", suivi, arret, lignes);
                if (r != null) return r;
            }
            return null;
        }

        // L'adresse de l'auteur du mod, lue à partir de « position » (redirections suivies à la main, seulement vers
        // GitHub et son stockage, en https ; aucun jeton).
        public static Stream OuvrirAdresse(ArchiveCoop a, long position, CancellationToken arret)
        {
            string refus = ManifesteCoop.RefusAdresse(a.Adresse);
            if (refus != null || string.IsNullOrEmpty(a.Adresse)) throw new RefusHttp(0, "adresse du mod refusée : " + (refus ?? "absente"));
            Http.Preparer();
            var u = new Uri(a.Adresse);
            ReponseHttp r = Http.Suivre(u, new DemandeHttp { Accept = "application/octet-stream", Position = position, DelaiMs = Http.DelaiMs }, arret);
            if (r.Statut == 404) { r.Dispose(); throw new RefusHttp(404, "l'auteur du mod ne propose plus ce fichier (404)"); }
            return Http.Contenu(r, position, a.Nom);
        }

        // La liste du launcher, complétée par ce que dit notre dernière release (lesquelles de ces archives elle porte),
        // si elle a une liste du coop, signée par nous, lisible par ce launcher et qui décrit bien LE pack de ce launcher.
        // Sinon null (« pourquoi » le dit) : la liste du launcher sert seule. Une release ne change jamais une empreinte.
        public static ManifesteCoop LireRelease(ISourceDepot source, CancellationToken arret, out PublicationDistante pub, out string pourquoi)
        {
            pub = null;
            pourquoi = "";
            try
            {
                PublicationDistante p = source.Derniere(arret);
                string refus = Signatures.Verifier(p.Manifeste, p.Signature, Signatures.ClesDeConfiance());
                if (refus != null) { pourquoi = "la liste du coop de la release est refusée (" + refus + ")"; return null; }
                ManifesteCoop m = ManifesteCoop.Lire(p.Manifeste);
                if (Appli.Comparer(m.LauncherMinimum, Appli.VersionTexte) > 0) { pourquoi = "la liste du coop de la release demande le launcher " + m.LauncherMinimum; return null; }
                ManifesteCoop l = ManifesteCoop.ParDefaut();
                if (!l.MemePack(m)) { pourquoi = "la liste du coop de la release décrit un autre pack (" + m.Mod + " " + m.VersionMod + ") que celui de ce launcher (" + l.Mod + " " + l.VersionMod + ") : elle ne sert pas"; return null; }
                foreach (ArchiveCoop a in l.Archives) a.Release = m.De(a.Role).Release;
                l.ReleaseLue = true;
                pub = p;
                return l;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is DepotInjoignable || e is System.Net.WebException || e is InvalidOperationException || e is ArgumentException)
            {
                pourquoi = "pas de liste du coop dans la release (" + e.Message + ")";
                return null;
            }
        }

        public static DepotGitHub SourceGitHub() { return new DepotGitHub { NomManifeste = NomManifeste, NomSignatureBuild = NomSignature }; }

        // ---------- L'état ----------

        // (Aperçus seulement : un état donné d'avance, sans rien écrire sur le disque ; null partout ailleurs.)
        internal static Func<string, EtatCoop> EtatForce;

        public static EtatCoop Etat(string racine)
        {
            if (EtatForce != null) return EtatForce(racine);
            var e = new EtatCoop();
            if (string.IsNullOrEmpty(racine)) return e;
            try
            {
                e.Dossier = DossierDe(racine);
                e.Present = Directory.Exists(e.Dossier) && File.Exists(Path.Combine(e.Dossier, Marque));
                if (!e.Present) return e;
                object o;
                if (Json.Essayer(File.ReadAllText(Path.Combine(e.Dossier, Marque), Encoding.UTF8), out o))
                {
                    e.VersionMod = Json.Txt(o, "version_mod", "") ?? "";
                    e.BaseMod = Json.Txt(o, "base", "") ?? "";
                    e.InstalleLe = Json.Txt(o, "installe_le", "") ?? "";
                }
                foreach (string f in new[] { Script, Exe })
                    if (!File.Exists(Path.Combine(e.Dossier, f))) e.Manques.Add(f);
                e.DossierJeu = LireDossierJeu(e.Dossier);
                if (e.DossierJeu.Length == 0 || !File.Exists(Path.Combine(e.DossierJeu, InstallUnClic.ExeDuJeu))) e.Manques.Add(InstallUnClic.NomDossierJeu);
                e.Pret = e.Manques.Count == 0;
            }
            catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { e.Manques.Add("dossier illisible (" + x.Message + ")"); }
            return e;
        }

        // La première ligne de game-dir.txt (comme la lit le script du mod) ; « » s'il manque.
        public static string LireDossierJeu(string dossierCoop)
        {
            try
            {
                string f = Path.Combine(dossierCoop, InstallUnClic.NomDossierJeu);
                if (!File.Exists(f)) return "";
                string l = File.ReadLines(f, Encoding.UTF8).FirstOrDefault() ?? "";
                return l.Trim().Trim('﻿').Trim();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return ""; }
        }

        // game-dir.txt (une ligne : le dossier du jeu, <installation>\jeu) et options.ini (TexteOptions) : toujours ceux du
        // launcher, réécrits s'ils diffèrent (après l'extraction, puis avant chaque partie). Rend vrai si l'un a été écrit.
        // (PowerShell 5.1 lit un fichier sans marque comme de l'ANSI : un chemin avec un accent est écrit en UTF-8 avec sa marque.)
        public static bool EcrireReglages(string racine, string dossierCoop)
        {
            bool ecrit = false;
            Func<string, byte[], bool> poser = (f, voulu) =>
            {
                if (File.Exists(f) && new FileInfo(f).Length == voulu.Length && File.ReadAllBytes(f).SequenceEqual(voulu)) return false;
                Publication.EcrireAtomique(f, voulu);
                return true;
            };
            if (poser(Path.Combine(dossierCoop, NomOptions), Encoding.ASCII.GetBytes(TexteOptions))) { ecrit = true; Journal.Info("Coop : options.ini écrit par le launcher."); }
            string jeu = Path.Combine(racine, InstallJeu.DossierJeu);
            if (File.Exists(Path.Combine(jeu, InstallUnClic.ExeDuJeu)))
            {
                bool ascii = jeu.All(c => c < 128);
                byte[] v = (ascii ? new byte[0] : new UTF8Encoding(true).GetPreamble()).Concat(new UTF8Encoding(false).GetBytes(jeu + "\r\n")).ToArray();
                if (poser(Path.Combine(dossierCoop, InstallUnClic.NomDossierJeu), v)) { ecrit = true; Journal.Info("Coop : game-dir.txt écrit, le jeu est dans « " + jeu + " »."); }
            }
            return ecrit;
        }

        // Les fichiers relus (programmes du mod, script de lancement, ses listes, bibliothèques de bin\) qui manquent ou
        // ne sont plus ceux de la liste du launcher.
        public static List<string> Abimes(string dossierCoop, ManifesteCoop m, CancellationToken arret)
        {
            var l = new List<string>();
            foreach (FichierCoop f in m.Verifies.Concat(m.Bibliotheques))
            {
                string rel = CheminEntree(f.Chemin);
                string p = rel == null ? null : Path.Combine(dossierCoop, rel);
                try
                {
                    if (p == null || !File.Exists(p)) { l.Add(f.Chemin + " (absent)"); continue; }
                    if (new FileInfo(p).Length != f.Taille || Hachage.Fichier(p, null, arret) != f.Sha256) l.Add(f.Chemin + " (autre contenu)");
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { l.Add(f.Chemin + " (illisible : " + e.Message + ")"); }
            }
            return l;
        }

        // (Revue de sécurité, D1.) Ce que le launcher n'a pas installé et qui serait chargé dans le jeu : un fichier de plus
        // dans le dossier des extensions du mod ; une bibliothèque (.dll) de bin\ qui n'est pas dans la liste ; un dossier
        // « LarpCity » (le script du mod y prendrait ses programmes, à la place de ceux qui sont relus).
        public static List<string> Intrus(string dossierCoop, ManifesteCoop m)
        {
            var l = new List<string>();
            try
            {
                string racine = dossierCoop.TrimEnd('\\');
                var connus = new HashSet<string>(m.Verifies.Concat(m.Bibliotheques).Select(f => CheminEntree(f.Chemin) ?? ""), StringComparer.OrdinalIgnoreCase);
                string extensions = Path.Combine(racine, DossierExtensions);
                if (Directory.Exists(extensions))
                    foreach (string f in Directory.EnumerateFileSystemEntries(extensions, "*", SearchOption.TopDirectoryOnly))
                    {
                        string rel = f.Substring(racine.Length).TrimStart('\\');
                        if (Directory.Exists(f) || !connus.Contains(rel)) l.Add(rel + " (pas un fichier du mod)");
                    }
                string bin = Path.Combine(racine, "bin");
                if (Directory.Exists(bin))
                    foreach (string f in Directory.EnumerateFiles(bin, "*", SearchOption.AllDirectories))
                    {
                        if (!f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
                        string rel = f.Substring(racine.Length).TrimStart('\\');
                        if (!connus.Contains(rel)) l.Add(rel + " (bibliothèque que le launcher n'a pas installée)");
                    }
                string larpcity = Path.Combine(racine, "LarpCity");
                if (Directory.Exists(larpcity) || File.Exists(larpcity)) l.Add("LarpCity (ce dossier n'a rien à faire là : le script du mod y prendrait ses programmes)");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { l.Add("dossier illisible (" + e.Message + ")"); }
            return l;
        }

        // Tout ce qui empêche de lancer le coop (liste vide : il peut l'être). Après l'extraction, et avant chaque partie.
        public static List<string> Refus(string dossierCoop, ManifesteCoop m, CancellationToken arret)
        {
            List<string> l = Abimes(dossierCoop, m, arret);
            l.AddRange(Intrus(dossierCoop, m));
            return l;
        }

        // ---------- L'installation ----------

        static void CopierDossier(string de, string vers, CancellationToken arret)
        {
            foreach (string f in Directory.EnumerateFiles(de, "*", SearchOption.AllDirectories))
            {
                arret.ThrowIfCancellationRequested();
                string v = Path.Combine(vers, f.Substring(de.Length).TrimStart('\\'));
                Directory.CreateDirectory(Path.GetDirectoryName(v));
                using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var d = new FileStream(v, FileMode.Create, FileAccess.Write, FileShare.None)) s.CopyTo(d);
            }
        }

        // Installe (ou réinstalle) le coop. Rien n'est sorti d'une archive avant que toutes soient là et vérifiées ;
        // l'ancien dossier n'est déplacé qu'une fois le nouveau complet et relu.
        public static ResultatCoop Installer(OptionsCoop o, Suivi suivi, CancellationToken arret)
        {
            var r = new ResultatCoop();
            string nouveau = null;
            try
            {
                if (string.IsNullOrEmpty(o.Racine) || !Directory.Exists(o.Racine)) { r.Message = "Le dossier d'installation n'existe pas."; return r; }
                if (Programmes.JeuEnCours()) { r.Message = "Le jeu tourne : ferme-le d'abord."; return r; }
                ManifesteCoop m = o.Manifeste ?? ManifesteCoop.ParDefaut();
                r.Lignes.Add("liste du pack : " + m.Mod + " " + m.VersionMod + " sur " + m.Base + (m.DuLauncher ? " (la liste du launcher)" : "")
                    + (m.ReleaseLue ? " ; dans notre release : " + (m.Archives.Any(a => a.Release) ? string.Join(", ", m.Archives.Where(a => a.Release).Select(a => a.Nom)) : "aucune archive") : ""));
                string outil = Path.Combine(o.Racine, "outil");
                Directory.CreateDirectory(outil);
                if (EstUnLien(outil)) { r.Message = "Le dossier « outil » de l'installation est un lien : rien n'est installé."; return r; }

                // 1. Toutes les archives, vérifiées, avant d'en sortir quoi que ce soit.
                var fichiers = new Dictionary<ArchiveCoop, string>();
                foreach (ArchiveCoop a in m.AInstaller)
                {
                    string f = Obtenir(a, o, suivi, arret, r.Lignes, r.Refuses);
                    if (f == null) r.Manquantes.Add(a); else fichiers[a] = f;
                }
                foreach (string f in o.FichiersDonnes.Where(x => !string.IsNullOrEmpty(x)))
                    if (!fichiers.Values.Any(x => Chemins.Memes(x, f)) && !r.Refuses.Any(x => Chemins.Memes(x, f))) r.Refuses.Add(f);
                string refuses = r.Refuses.Count == 0 ? "" : " « " + string.Join(" », « ", r.Refuses.Select(Path.GetFileName)) + " » n'est pas une archive du coop (autre taille ou autre empreinte) : ce fichier n'a pas servi, et il n'a pas été touché.";
                if (r.Manquantes.Count > 0)
                {
                    r.Message = "Il manque " + (r.Manquantes.Count == 1 ? "une archive" : "des archives") + " : " + string.Join(", ", r.Manquantes.Select(a => a.Nom)) + "."
                        + (r.Manquantes.Any(a => a.Role == ArchiveCoop.Base) ? " " + PhraseLarpCity : " Donne le fichier avec « Choisir le fichier… ».") + refuses;
                    return r;
                }
                // (Une archive trouvée ailleurs est copiée dans le dossier d'archives du pack : une réinstallation, ou un
                // autre PC de la maison, la trouvera là. L'original n'est que lu.)
                string da = ArchivesDe(o.Racine);
                foreach (ArchiveCoop a in m.AInstaller)
                {
                    string garde = Path.Combine(da, a.Nom);
                    if (Chemins.Memes(Path.GetDirectoryName(fichiers[a]), da)) continue;
                    try
                    {
                        if (File.Exists(garde) && RefusFichier(garde, a, arret) == null) continue;
                        Directory.CreateDirectory(da);
                        if (suivi != null) { suivi.Etape = "Copie de " + a.Nom + " dans le dossier d'archives du coop"; suivi.Courant = garde; }
                        File.Copy(fichiers[a], garde + ".copie", true);
                        if (RefusFichier(garde + ".copie", a, arret) == null) { if (File.Exists(garde)) File.Delete(garde); File.Move(garde + ".copie", garde); r.Lignes.Add(a.Nom + " : gardée dans " + da); }
                        else File.Delete(garde + ".copie");
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { r.Lignes.Add(a.Nom + " : pas gardée dans " + da + " (" + e.Message + ")"); }
                }

                // 2. L'extraction, dans un dossier neuf.
                string final = DossierDe(o.Racine);
                nouveau = final + ".nouveau";
                if (Directory.Exists(nouveau)) Directory.Delete(nouveau, true);       // (le reste d'une installation coupée : à nous)
                if (File.Exists(nouveau)) { r.Message = "« " + nouveau + " » est un fichier : rien n'est installé."; nouveau = null; return r; }
                Directory.CreateDirectory(nouveau);
                long octets = 0;
                foreach (ArchiveCoop a in m.AInstaller)
                {
                    if (suivi != null) suivi.Commencer("Extraction de " + a.Nom, 0, 0);
                    int n = Extraire(fichiers[a], a, nouveau, suivi, arret, r.Sautes, ref octets);
                    r.Fichiers += n;
                    r.Lignes.Add(a.Nom + " : " + Texte.Pluriel(n, "fichier sorti", "fichiers sortis") + (a.Prefixe.Length > 0 ? " (dossier « " + a.Prefixe + " » retiré)" : ""));
                }
                r.Octets = octets;
                if (r.Sautes.Count > 0) r.Lignes.Add("jamais sorti des archives : " + string.Join(", ", r.Sautes));

                // 3. Ce qui est sorti est relu ; aucun script « defender » n'est là.
                if (suivi != null) suivi.Etape = "Vérification des programmes du mod";
                List<string> abimes = Refus(nouveau, m, arret);
                if (abimes.Count > 0) { r.Message = "Le coop n'est pas installé : après extraction, " + string.Join(", ", abimes) + ". Les archives ne correspondent pas à la liste du pack."; return r; }
                string interdit = Directory.EnumerateFiles(nouveau, "*", SearchOption.AllDirectories).FirstOrDefault(f => ASauter(Path.GetFileName(f), null));
                if (interdit != null) { r.Message = "Le coop n'est pas installé : un fichier interdit a été sorti (" + Path.GetFileName(interdit) + ")."; return r; }

                // 4. Ce qui est propre à ce PC : la partie en coop et ses journaux (copiés de l'ancien dossier, qui les
                // garde aussi) ; la préparation des effets graphiques (déplacée : elle se refait seule si elle manque).
                DateTime quand = o.Quand ?? DateTime.Now;
                if (Directory.Exists(final))
                {
                    string profil = Path.Combine(final, "profile");
                    if (Directory.Exists(profil)) { if (suivi != null) suivi.Etape = "Reprise de la partie en coop"; CopierDossier(profil, Path.Combine(nouveau, "profile"), arret); r.Lignes.Add("la partie en coop de l'ancien dossier est reprise (profile)"); }
                }
                EcrireReglages(o.Racine, nouveau);
                var marque = new JsonObjet().Avec("format", 1L).Avec("cle", Cle).Avec("mod", m.Mod).Avec("version_mod", m.VersionMod).Avec("base", m.Base)
                    .Avec("installe_le", quand.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Avec("launcher", Appli.VersionTexte)
                    .Avec("archives", m.AInstaller.Select(a => (object)new JsonObjet().Avec("nom", a.Nom).Avec("sha256", a.Sha256)).ToList());
                Publication.EcrireAtomique(Path.Combine(nouveau, Marque), new UTF8Encoding(false).GetBytes(Json.Ecrire(marque)));

                // 5. L'échange : l'ancien dossier reste à côté.
                if (Directory.Exists(final))
                {
                    string avant = final + ".avant-" + quand.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                    for (int k = 2; Directory.Exists(avant) || File.Exists(avant); k++) avant = final + ".avant-" + quand.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + k;
                    Directory.Move(final, avant);
                    r.Ancien = avant;
                    try
                    {
                        string cache = Path.Combine(avant, "cache");
                        Directory.Move(nouveau, final);
                        nouveau = null;
                        if (Directory.Exists(cache) && !Directory.Exists(Path.Combine(final, "cache"))) { try { Directory.Move(cache, Path.Combine(final, "cache")); } catch (IOException) { } }
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                        Directory.Move(avant, final);      // (retour : l'ancien dossier reprend sa place)
                        r.Ancien = "";
                        r.Message = "Le coop n'est pas installé : le nouveau dossier n'a pas pu prendre sa place (" + e.Message + "). L'ancien est resté.";
                        return r;
                    }
                    r.Lignes.Add("l'ancien dossier est gardé : " + avant);
                }
                else { Directory.Move(nouveau, final); nouveau = null; }
                r.Dossier = final;
                r.Reussi = true;
                r.Message = "Le coop est installé (" + Texte.Pluriel(r.Fichiers, "fichier", "fichiers") + ", " + Texte.Taille(r.Octets) + ")." + (r.Ancien.Length > 0 ? " L'ancien dossier est gardé à côté." : "") + refuses;
                Journal.Info("Coop installé dans " + final + " : " + string.Join(" | ", r.Lignes));
                return r;
            }
            catch (OperationCanceledException) { r.Message = "Installation du coop arrêtée : rien n'a changé."; return r; }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
            {
                r.Message = "Le coop n'est pas installé : " + e.Message;
                Journal.Erreur("Installation du coop", e);
                return r;
            }
            finally
            {
                // (Le dossier de travail d'une installation qui n'a pas abouti : à nous, retiré.)
                if (nouveau != null) { try { if (Directory.Exists(nouveau)) Directory.Delete(nouveau, true); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
            }
        }

        // ---------- Le lancement ----------

        // Series S (le choix de l'auteur du mod) sauf sur une grosse config, ou si la personne a choisi.
        public static bool EnSeriesS(string reglage, string niveau)
        {
            if (reglage == SeriesX) return false;
            if (reglage == SeriesS) return true;
            return niveau != ConfigPc.Grosse;
        }

        static string PowerShell()
        {
            string s = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
            return File.Exists(s) ? s : "powershell.exe";
        }

        // Le script du mod, appelé comme launch-banc.ps1 : sans « -SeriesS », il lance en Series X. Jamais Play-Coop.cmd (il
        // impose -SeriesS et finit par « pause »). Le script pose lui-même LARP_NO_MODS=1, LARP_DATA_DIR, LARP_CACHE_DIR et
        // VICTORY_SCRIPTHOOK_DIR : le launcher n'en pose, n'en retire et n'en remplace aucune après lui ; il ne fait que
        // partir d'un environnement propre (aucune variable LARP_, VICTORY_, SHVI_ ni DARNER_ héritée).
        public static LancementVodka.Commande Commande(string racine, bool seriesS)
        {
            string d = DossierDe(racine);
            return new LancementVodka.Commande
            {
                Programme = PowerShell(), Dossier = d, SansVariables = VariablesRetirees,
                Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(d, Script) + "\"" + (seriesS ? " -SeriesS" : "")
            };
        }

        public static string FichierSortie(DateTime quand)
        {
            return Path.Combine(Chemins.DonneesAppli, "parties", quand.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-partie-" + Cle + ".txt");
        }

        // ---------- Les sauvegardes du coop ----------

        public static List<string> Copies(string racine)
        {
            try
            {
                string d = CopiesDe(racine);
                if (!Directory.Exists(d)) return new List<string>();
                return Directory.GetDirectories(d).Where(x => File.Exists(Path.Combine(x, "empreintes.txt"))).OrderByDescending(x => Path.GetFileName(x), StringComparer.Ordinal).ToList();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return new List<string>(); }
        }

        // La copie protégée de profile\data (la partie en coop, ses options, ses réglages), relue. Rien n'est jamais
        // effacé ; quand rien n'a changé depuis la dernière copie, elle n'est pas refaite.
        public static CopieCoop GarderSauvegardes(string racine, string pourquoi, DateTime quand)
        {
            var c = new CopieCoop();
            try
            {
                string data = Path.Combine(DossierDe(racine), Donnees);
                List<string> fichiers = Directory.Exists(data) ? Directory.EnumerateFiles(data, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal).ToList() : new List<string>();
                if (fichiers.Count == 0) { c.Rien = true; c.Reussie = true; return c; }
                var lignes = new List<string>();
                foreach (string f in fichiers) lignes.Add(Hachage.Fichier(f, null, CancellationToken.None) + "  " + f.Substring(data.Length).TrimStart('\\'));
                string empreintes = string.Join("\r\n", lignes) + "\r\n";
                string derniere = Copies(racine).FirstOrDefault();
                if (derniere != null && File.ReadAllText(Path.Combine(derniere, "empreintes.txt"), Encoding.UTF8) == empreintes) { c.DejaFaite = true; c.Reussie = true; c.Dossier = derniere; c.Fichiers = fichiers.Count; return c; }
                string d = Path.Combine(CopiesDe(racine), quand.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + pourquoi);
                for (int k = 2; Directory.Exists(d); k++) d = Path.Combine(CopiesDe(racine), quand.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + pourquoi + "-" + k);
                CopierDossier(data, Path.Combine(d, "data"), CancellationToken.None);
                foreach (string l in lignes)
                {
                    string rel = l.Substring(66), copie = Path.Combine(d, "data", rel);
                    if (Hachage.Fichier(copie, null, CancellationToken.None) != l.Substring(0, 64)) { c.Erreur = "la copie de " + rel + " n'est pas identique à l'original"; return c; }
                    c.Octets += new FileInfo(copie).Length;
                }
                Publication.EcrireAtomique(Path.Combine(d, "empreintes.txt"), new UTF8Encoding(false).GetBytes(empreintes));
                c.Dossier = d;
                c.Fichiers = fichiers.Count;
                c.Reussie = true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { c.Erreur = e.Message; }
            return c;
        }

        // ---------- La préparation de la publication (le chef de projet publie ; rien ne part d'ici) ----------
        //
        // Deux formes. « Sans archive tierce » (par défaut) : la release ne porte rien du coop, il n'y a rien à préparer ici ;
        // le launcher prend le mod à l'adresse de la release 1.1.0 de son auteur (taille et SHA-256 de sa propre liste) ou
        // dans un fichier déjà sur le PC, et LarpCity dans un fichier du PC. « Avec archives » (seulement si le joueur le
        // dit) : ce que prépare PreparerPublication.

        public sealed class BilanPublicationCoop
        {
            public bool Reussi;
            public string Message = "";
            public readonly List<string> Lignes = new List<string>();     // « nom | octets | sha256 | ce que c'est »
        }

        // La forme « avec archives » : écrit dans « sortie » ce que la release porterait de plus : les archives d'origine,
        // octet pour octet, nommées par leur SHA-256 comme nos autres contenus (le mod ET sa source correspondante, toujours
        // ensemble : GPL ; LarpCity seulement avec « avecLarpCity ») ; COOP-SOURCES.txt ; la liste signée du coop
        // (hnh-coop-4joueurs.json et .sig), qui dit aux launchers 1.8.0 et suivants que ces archives sont dans la release.
        public static BilanPublicationCoop PreparerPublication(string sortie, string dossierArchives, bool avecLarpCity, Func<byte[], byte[]> signer, IList<CleConfiance> cles, CancellationToken arret)
        {
            var b = new BilanPublicationCoop();
            try
            {
                ManifesteCoop m = ManifesteCoop.ParDefaut();
                foreach (ArchiveCoop a in m.Archives)
                {
                    a.Release = a.Role != ArchiveCoop.Base || avecLarpCity;
                    string f = Path.Combine(dossierArchives, a.Nom);
                    string refus = RefusFichier(f, a, arret);
                    if (refus != null && a.Release) { b.Message = a.Nom + " : " + refus + " (" + f + ")"; return b; }
                }
                Directory.CreateDirectory(sortie);
                if (Directory.EnumerateFileSystemEntries(sortie).Any()) { b.Message = "le dossier de sortie n'est pas vide : " + sortie; return b; }
                foreach (ArchiveCoop a in m.Archives.Where(x => x.Release))
                {
                    string v = Path.Combine(sortie, a.Sha256);
                    File.Copy(Path.Combine(dossierArchives, a.Nom), v, false);
                    string refus = RefusFichier(v, a, arret);
                    if (refus != null) { b.Message = "copie de " + a.Nom + " : " + refus; return b; }
                    b.Lignes.Add(a.Sha256 + " | " + a.Taille + " | " + a.Sha256 + " | " + a.Nom + " (archive d'origine, non modifiée)");
                }
                byte[] sources = Encoding.ASCII.GetBytes(TexteSources(m));
                Publication.EcrireAtomique(Path.Combine(sortie, NomSources), sources);
                b.Lignes.Add(NomSources + " | " + sources.Length + " | " + Hachage.Octets(sources) + " | ce que c'est, auteurs, licences, origines, où est le code source");
                byte[] liste = m.Ecrire();
                ManifesteCoop relu = ManifesteCoop.Lire(liste);
                if (!m.MemePack(relu)) { b.Message = "la liste écrite n'est pas celle du launcher"; return b; }
                byte[] signature = signer(liste);
                string refusS = Signatures.Verifier(liste, signature, cles);
                if (refusS != null) { b.Message = "la signature de la liste n'est pas reconnue par ce launcher : " + refusS; return b; }
                Publication.EcrireAtomique(Path.Combine(sortie, NomSignature), signature);
                Publication.EcrireAtomique(Path.Combine(sortie, NomManifeste), liste);
                b.Lignes.Add(NomSignature + " | " + signature.Length + " | " + Hachage.Octets(signature) + " | signature de la liste du coop");
                b.Lignes.Add(NomManifeste + " | " + liste.Length + " | " + Hachage.Octets(liste) + " | la liste du coop (" + relu.Archives.Count + " archives, " + relu.Archives.Count(x => x.Release) + " dans la release)");
                b.Reussi = true;
                b.Message = "pack coop « avec archives » prêt dans " + sortie + " : " + b.Lignes.Count + " fichiers ; LarpCity " + (avecLarpCity ? "DANS la release" : "hors de la release (chaque PC donne son fichier)");
            }
            catch (OperationCanceledException) { b.Message = "arrêté"; }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException) { b.Message = e.Message; }
            return b;
        }

        public const string NomSources = "COOP-SOURCES.txt";

        // COOP-SOURCES.txt (ASCII) : ce que c'est, les auteurs, les licences, les origines, où est le code source.
        public static string TexteSources(ManifesteCoop m)
        {
            ArchiveCoop b = m.De(ArchiveCoop.Base), mod = m.De(ArchiveCoop.Mod), src = m.De(ArchiveCoop.Source);
            var s = new StringBuilder();
            Action<string> l = t => s.Append(t).Append("\r\n");
            l("COOP-SOURCES.txt - le pack \"Coop 4 joueurs (meme ecran)\" de HNH Launcher");
            l("");
            l("Ce que c'est");
            l("  Un mod de coop sur ecran partage : 2 a 4 joueurs sur le meme PC, une manette par joueur (le clavier et la souris");
            l("  comptent pour un). Aucun jeu en reseau, aucun serveur. Il ne contient aucun fichier du jeu : le jeu doit deja etre");
            l("  installe sur le PC. Ces archives sont celles de leurs auteurs, non modifiees ; HNH Launcher ne fait que les verifier");
            l("  (taille et SHA-256), les extraire et lancer le script du mod.");
            l("");
            l("Le mod");
            l("  Nom      : " + m.Mod + " " + m.VersionMod);
            l("  Auteur   : " + m.Auteur);
            l("  Licence  : " + m.Licence + " (texte : LICENSE dans l'archive du mod)");
            l("  Origine  : https://github.com/vyksav/4PlayersCoop (release v" + m.VersionMod + ")");
            l("  Mentions : LICENSE, THIRD_PARTY_NOTICES.md, le dossier licenses, PROVENANCE.json, SHA256SUMS.txt et BUILD.md sont");
            l("             dans l'archive du mod, laissee telle quelle.");
            l("");
            l("La base du mod");
            l("  Nom      : " + m.Base + " (larp), GPL-3.0");
            l("  Commit   : larpcity/larp 00af3db58c7dd218888584cac1f94c7232286f49 (PROVENANCE.json du mod)");
            l("  Origine  : https://github.com/larpcity/larp/releases/tag/v1.2.4 (archive telechargee le 7 dec. 2026).");
            l("             Le depot amont de LarpCity n'etait plus en ligne le 15 dec. 2026 : cette adresse ne repond plus.");
            l("");
            l("Ou est le code source");
            l("  Le code source correspondant du mod, et celui du larp tel que le mod le modifie, sont dans l'archive");
            l("  \"" + src.Nom + "\" (dossier source/larp pour le larp modifie).");
            l("  Elle est jointe a cette release (voir ci-dessous) et publiee par l'auteur du mod avec sa release.");
            l("");
            l("Les fichiers (nom d'origine, taille en octets, SHA-256, ou le trouver)");
            foreach (ArchiveCoop a in new[] { mod, src, b })
            {
                l("  " + a.Nom);
                l("    taille  : " + a.Taille.ToString(CultureInfo.InvariantCulture));
                l("    SHA-256 : " + a.Sha256);
                l("    ici     : " + (a.Release ? "dans cette release, sous le nom " + a.Sha256 + " (nos contenus sont nommes par leur SHA-256)"
                    : "PAS dans cette release : chaque PC donne son propre exemplaire, que le launcher verifie (taille et SHA-256)"));
                l("    auteur  : " + (string.IsNullOrEmpty(a.Adresse) ? "plus propose par son auteur (depot hors ligne le 15 dec. 2026)" : a.Adresse));
            }
            l("");
            l("Ce que le launcher ne sort jamais de l'archive de LarpCity");
            l("  " + b.Sauter[0] + " (il change un reglage de securite de Windows), ni aucun fichier dont le nom contient");
            l("  \"defender\" ; et les scripts de LarpCity, que le launcher ne lance jamais : " + string.Join(", ", b.Sauter.Skip(1)) + ".");
            l("");
            l("Usage strictement personnel. Aucun logo, police, image ni element officiel de l'editeur du jeu.");
            return s.ToString();
        }
    }
}
