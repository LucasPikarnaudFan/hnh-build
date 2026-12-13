// HNH Launcher : les essais des mises à jour par le dépôt, sans réseau ni fenêtre.
//   "HNH Launcher.exe" --essai-depot <dossier> [--modele-vodka <dossier de VODKA : noms et tailles lus seulement>]
// Publication, signature, lecture du manifeste, plan différentiel, téléchargement avec reprise,
// mise en place, coupure de courant simulée, refus, source injoignable, retour arrière,
// réparation, jeton gardé par DPAPI. Tout ce que l'essai écrit reste dans <dossier> (LOCALAPPDATA
// et TEMP y sont redirigés par Programme.cs). Les clés de signature sont éphémères : en mémoire,
// jamais enregistrées dans Windows. Résultat : <dossier>\essai-depot-resultat.txt ; code de
// sortie : le nombre de contrôles en échec.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Hnh
{
    static class EssaisDepot
    {
        static readonly StringBuilder sortie = new StringBuilder();
        static int echecs, reussis;
        static string fichierResultat;

        static void Ecrire(string ligne)
        {
            sortie.AppendLine(ligne);
            Journal.Info("ESSAI-DEPOT " + ligne);
            try { File.WriteAllText(fichierResultat, sortie.ToString(), new UTF8Encoding(true)); } catch { }
        }

        static void Titre(string t) { Ecrire(""); Ecrire("== " + t + " =="); }

        static bool Verif(string nom, bool bon, string detail = "")
        {
            if (bon) reussis++; else echecs++;
            Ecrire((bon ? "OK    " : "ECHEC ") + nom + (string.IsNullOrEmpty(detail) ? "" : " : " + detail));
            return bon;
        }

        static void Remplir(string fichier, long taille, int graine)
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

        static void EcrireTexte(string fichier, string contenu)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            File.WriteAllText(fichier, contenu, new UTF8Encoding(false));
        }

        // Copie un vrai fichier (jamais de faux programme dans un arbre d'essai).
        static void Vrai(string de, string vers)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(vers));
            File.Copy(de, vers, true);
        }

        static void CopierDossier(string de, string vers)
        {
            foreach (string f in Directory.GetFiles(de, "*", SearchOption.AllDirectories))
                Vrai(f, Path.Combine(vers, f.Substring(de.Length).TrimStart('\\')));
        }

        static string Sha(string f) { return Hachage.Fichier(f, null, CancellationToken.None); }
        static string P(string racine, string chemin) { return Path.Combine(racine, chemin.Replace('/', '\\')); }

        // (1.6.1) Un shader de la release officielle de VODKA sur ce PC (lu seulement ; le plus petit), ou null.
        static string ShaderOfficiel()
        {
            foreach (string dossier in new[] { @"C:\GTA6-PC\outil\hnh-vodka\VODKA\shader-replace", @"C:\GTA6-PC\references-copie\vodka-0.6.3\VODKA\shader-replace" })
            {
                if (!Directory.Exists(dossier)) continue;
                foreach (string f in Directory.GetFiles(dossier).OrderBy(x => new FileInfo(x).Length))
                    using (var h = System.Security.Cryptography.SHA256.Create())
                        if (VodkaOfficiel.Contient(BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(f))).Replace("-", "").ToLowerInvariant())) return f;
            }
            return null;
        }
        const long Mo = 1024 * 1024;
        const string V1 = "HNH-2026.12.12.1", V2 = "HNH-2026.12.12.2", V3 = "HNH-2026.12.12.3", V4 = "HNH-2026.12.12.4", V5 = "HNH-2026.12.12.5";

        // Ce qui est en place (chemin, taille, date), sans les téléchargements ni ce qui est mis de côté.
        static string Etat(string racine)
        {
            var sb = new StringBuilder();
            string r = Chemins.Propre(racine);
            foreach (string f in Directory.GetFiles(r, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                string rel = f.Substring(r.Length + 1).Replace('\\', '/');
                string bas = rel.ToLowerInvariant();
                if (bas.StartsWith("maj-hnh/telechargement/", StringComparison.Ordinal) || bas.StartsWith("maj-hnh/mis-de-cote/", StringComparison.Ordinal)) continue;
                var i = new FileInfo(f);
                sb.Append(rel).Append('|').Append(i.Length).Append('|').Append(i.LastWriteTimeUtc.Ticks).Append('\n');
            }
            return sb.ToString();
        }

        // Les écarts entre l'installation et une publication, et les fichiers qui devraient être partis.
        static List<string> Ecarts(string racine, ManifestePublication m, params string[] absents)
        {
            var l = new List<string>();
            foreach (FichierPublie f in m.Fichiers)
            {
                string loc = P(racine, f.Chemin);
                if (!File.Exists(loc)) { l.Add("absent : " + f.Chemin); continue; }
                if (new FileInfo(loc).Length != f.Taille || Sha(loc) != f.Sha256) l.Add("différent : " + f.Chemin);
            }
            foreach (string a in absents) if (File.Exists(P(racine, a))) l.Add("encore là : " + a);
            return l;
        }

        static string Dire(List<string> ecarts) { return ecarts.Count == 0 ? "conforme" : string.Join(" ; ", ecarts.Take(4)); }

        static readonly string[] aUtilisateur = { "outil/touches.ini", "journal/notes.txt", "mes-notes.txt" };

        static string EmpreinteUtilisateur(string racine)
        {
            return string.Join("\n", aUtilisateur.Select(x =>
            {
                var i = new FileInfo(P(racine, x));
                return x + "|" + (i.Exists ? i.Length + "|" + i.LastWriteTimeUtc.Ticks + "|" + Sha(i.FullName) : "absent");
            }));
        }

        static string VersionEnPlace(string racine) { PublicationLocale p = MajDepot.Installee(racine); return p == null ? "(aucune)" : p.M.Version; }

        static string ListeRetours(string racine) { return string.Join(",", MajDepot.Retours(racine).Select(r => Path.GetFileName(r.Key))); }

        static bool Contient(byte[] botte, byte[] aiguille)
        {
            for (int i = 0; i + aiguille.Length <= botte.Length; i++)
            {
                int k = 0;
                while (k < aiguille.Length && botte[i + k] == aiguille[k]) k++;
                if (k == aiguille.Length) return true;
            }
            return false;
        }

        static BilanPublication Publier(string paquet, string depot, string version, Func<byte[], byte[]> signer, string jeu, string launcherMinimum = "")
        {
            return Publication.Preparer(new OptionsPublication
            {
                Paquet = paquet, Sortie = Path.Combine(depot, version), Version = version, Base = "essai", Signer = signer, DossierJeu = jeu, LauncherMinimum = launcherMinimum
            }, CancellationToken.None);
        }

        static string Refus(Func<object> lire)
        {
            try { lire(); return null; }
            catch (FormatException e) { return e.Message; }
        }

        public static int Lancer(string d, Arguments a)
        {
            fichierResultat = Path.Combine(d, "essai-depot-resultat.txt");
            var chrono = Stopwatch.StartNew();
            Programmes.JeuEnCoursEssai = () => false;
            string exeReel = Chemins.Exe;
            Ecrire("Essais du dépôt, " + Appli.Nom + " " + Appli.VersionTexte + ", dans " + d + " ; LOCALAPPDATA = " + Chemins.LocalAppData + " ; données = " + Chemins.DonneesAppli);
            bool cleWindowsAvant = false;
            try { cleWindowsAvant = CngKey.Exists(Signatures.NomCleWindows); } catch { }
            ECDsaCng cleA = null, cleB = null;
            try
            {
                // ---------- Classement ----------
                Titre("Ce qui ne part jamais dans une publication");
                foreach (string c in new[] { "jeu/common.rpf", "outil/vodka/cache/larp-image-1.dll", "outil/vodka/bindings.ini", "game-dir.txt", "outil/vodka/scripts/get-runtimes.ps1",
                    "outil/x.rpf", "outil/vodka-launcher.exe", "journal/x.txt", "outil/touches.ini", "maj-hnh/installee/hnh-publication.json", "jeton-github.dat", "../x", "C:/x", "outil/a.dll.ancien" })
                    Verif("refusé : " + c, Classement.Jamais(c) != null, Classement.Jamais(c) ?? "accepté");
                foreach (string c in new[] { "HNH Launcher.exe", "outil/vodka/vodka.exe", "outil/vodka/shader-replace/a.dxil", "outil/vodka/D3D12/D3D12Core.dll", "outil/vodka/LICENSE" })
                    Verif("accepté : " + c, Classement.Jamais(c) == null, Classement.Jamais(c) ?? "");
                Verif("classes : runtimes et licences « redistribuable », notre build « a-nous »",
                    Classement.ClasseParDefaut("outil/vodka/D3D12/D3D12Core.dll") == ManifestePublication.ClasseRedistribuable && Classement.ClasseParDefaut("outil/vodka/licenses/D3D12MA-LICENSE.txt") == ManifestePublication.ClasseRedistribuable
                    && Classement.ClasseParDefaut("outil/vodka/LICENSE") == ManifestePublication.ClasseRedistribuable && Classement.ClasseParDefaut("outil/vodka/vodka.exe") == ManifestePublication.ClasseANous);
                List<string> sansLicence = Classement.LicencesManquantes(new[] { "v/D3D12/D3D12Core.dll", "v/dlss/nvngx_dlss.dll", "v/dlss/LICENSE.txt", "v/fsr/a.dll", "v/shader-replace/a.dxil" });
                Verif("runtimes sans texte de licence repérés", string.Join(",", sansLicence) == "v/D3D12,v/fsr", string.Join(",", sansLicence));

                // ---------- Clés et signatures ----------
                Titre("Signature du manifeste (clés éphémères, en mémoire)");
                cleA = new ECDsaCng(256);
                cleB = new ECDsaCng(256);
                byte[] pubA = cleA.Key.Export(CngKeyBlobFormat.EccPublicBlob);
                Verif("clés éphémères (jamais enregistrées dans Windows)", cleA.Key.IsEphemeral && cleB.Key.IsEphemeral);
                List<CleConfiance> clesA = Signatures.LireCles("# essai\r\n" + Signatures.EcrireCle("essai-a", pubA) + "\r\n");
                Verif("clé publique écrite puis relue", clesA.Count == 1 && clesA[0].Id == Signatures.Id(pubA) && Signatures.BlobValide(pubA), clesA.Count + " clé(s) ; id " + Signatures.Id(pubA));
                // Les clés rangées à la compilation : exactement celles de ressources\cles-publication.txt (aucune si le
                // fichier manque). essais.ps1 passe leurs identifiants par --cles-attendues.
                string clesRangees = string.Join(",", Signatures.ClesDeConfiance().Select(c => c.Id));
                string clesAttendues = a.Valeur("cles-attendues");
                Verif("clés de publication rangées dans ce launcher : celles de ressources\\cles-publication.txt, rien d'autre (" + (clesRangees.Length == 0 ? "aucune" : clesRangees) + ")",
                    string.Equals(clesRangees, clesAttendues, StringComparison.OrdinalIgnoreCase), "attendues : " + (clesAttendues.Length == 0 ? "aucune" : clesAttendues));
                Signatures.ClesEssai = clesA;
                byte[] donnees = Encoding.UTF8.GetBytes("{\"essai\": 1}");
                byte[] sigA = Signatures.Signer(donnees, cleA), sigB = Signatures.Signer(donnees, cleB);
                Verif("signature bonne", Signatures.Verifier(donnees, sigA, clesA) == null);
                byte[] change = (byte[])donnees.Clone();
                change[3] ^= 1;
                Verif("un octet changé dans le manifeste : refusé", Signatures.Verifier(change, sigA, clesA) != null, Signatures.Verifier(change, sigA, clesA));
                Verif("signée par une autre clé : refusée", Signatures.Verifier(donnees, sigB, clesA) != null, Signatures.Verifier(donnees, sigB, clesA));
                object sB = Json.Lire(Encoding.UTF8.GetString(sigB));
                byte[] usurpee = Encoding.UTF8.GetBytes(Json.Ecrire(new JsonObjet().Avec("format", 1L).Avec("algorithme", Signatures.Algorithme).Avec("cle", clesA[0].Id).Avec("signature", Json.Txt(sB, "signature"))));
                Verif("signature d'une autre clé qui se dit la nôtre : refusée", Signatures.Verifier(donnees, usurpee, clesA) != null, Signatures.Verifier(donnees, usurpee, clesA));
                Verif("signature illisible, absente ou démesurée : refusée", Signatures.Verifier(donnees, Encoding.UTF8.GetBytes("n'importe quoi"), clesA) != null
                    && Signatures.Verifier(donnees, null, clesA) != null && Signatures.Verifier(donnees, new byte[Signatures.TailleSignatureMax + 1], clesA) != null);
                Verif("sans clé de confiance : rien n'est accepté", Signatures.Verifier(donnees, sigA, new List<CleConfiance>()) != null);
                Func<byte[], byte[]> signerA = o => Signatures.Signer(o, cleA);
                Func<byte[], byte[]> signerB = o => Signatures.Signer(o, cleB);

                // ---------- Les paquets et leurs publications ----------
                Titre("Préparation des publications");
                string paquets = Path.Combine(d, "paquets"), jeu = Path.Combine(d, "jeu-essai");
                Remplir(Path.Combine(jeu, "common.bin"), 1234, 77);         // (le « jeu » de l'essai : de simples données)
                string p1 = Path.Combine(paquets, "v1");
                Vrai(exeReel, P(p1, Appli.NomExe));
                Remplir(P(p1, "outil/hnh/donnees.bin"), 3 * Mo + 7, 1);
                Remplir(P(p1, "outil/hnh/gros.bin"), 5 * Mo + 3, 2);
                // (1.6.1, règle 33) Un shader ne part que s'il est celui de la release officielle de VODKA : le plus petit de ce PC.
                string shOff = ShaderOfficiel();
                if (shOff != null) { Directory.CreateDirectory(Path.GetDirectoryName(P(p1, "outil/hnh/shader-replace/a.dxil"))); File.Copy(shOff, P(p1, "outil/hnh/shader-replace/a.dxil"), true); }
                else Remplir(P(p1, "outil/hnh/shader-replace/a.dxil"), 64 * 1024 + 1, 3);
                Vrai(P(p1, "outil/hnh/shader-replace/a.dxil"), P(p1, "outil/hnh/shader-replace/b.dxil"));
                File.WriteAllBytes(P(p1, "outil/hnh/vide.txt"), new byte[0]);
                EcrireTexte(P(p1, "outil/hnh/LISEZ-MOI.txt"), "Publication d'essai, version 1.\r\n");
                EcrireTexte(P(p1, "outil/hnh/licenses/essai-LICENSE.txt"), "Licence d'essai.\r\n");
                string p2 = Path.Combine(paquets, "v2");
                CopierDossier(p1, p2);
                Remplir(P(p2, "outil/hnh/donnees.bin"), 3 * Mo + 9, 11);
                File.Delete(P(p2, "outil/hnh/vide.txt"));
                Remplir(P(p2, "outil/hnh/nouveau.bin"), Mo + 1, 12);
                string p3 = Path.Combine(paquets, "v3");
                CopierDossier(p2, p3);
                Remplir(P(p3, "outil/hnh/gros2.bin"), 70 * Mo + 123, 13);
                EcrireTexte(P(p3, "outil/hnh/LISEZ-MOI.txt"), "Publication d'essai, version 3.\r\n");
                string p4 = Path.Combine(paquets, "v4");
                CopierDossier(p3, p4);
                Remplir(P(p4, "outil/hnh/donnees.bin"), 2 * Mo + 5, 21);
                File.Delete(P(p4, "outil/hnh/nouveau.bin"));
                Remplir(P(p4, "outil/hnh/petit.bin"), 10 * 1024 + 3, 22);
                string p5 = Path.Combine(paquets, "v5");
                Vrai(exeReel, P(p5, Appli.NomExe));
                Remplir(P(p5, "outil/hnh/abime.bin"), 2 * Mo + 1, 31);
                EcrireTexte(P(p5, "outil/hnh/LISEZ-MOI.txt"), "Publication d'essai, version 5.\r\n");

                string depot1 = Path.Combine(d, "depot-1"), depot2 = Path.Combine(d, "depot-2"), depot3 = Path.Combine(d, "depot-3"), depot4 = Path.Combine(d, "depot-4"), depot5 = Path.Combine(d, "depot-5");
                var sw = Stopwatch.StartNew();
                BilanPublication b1 = Publier(p1, depot1, V1, signerA, jeu);
                Verif("v1 publiée", b1.Reussi, b1.Message + " en " + sw.Elapsed.TotalSeconds.ToString("0.00", Texte.Inv) + " s");
                ManifestePublication m1 = b1.M;
                Verif("v1 : 8 fichiers, 7 contenus distincts (a.dxil = b.dxil), rangés par empreinte",
                    m1.Fichiers.Count == 8 && Directory.GetFiles(Path.Combine(depot1, V1)).Length == 7 + 2 && File.Exists(Path.Combine(depot1, V1, m1.Chercher("outil/hnh/donnees.bin").Sha256)),
                    m1.Fichiers.Count + " fichiers ; " + Directory.GetFiles(Path.Combine(depot1, V1)).Length + " dans la publication");
                byte[] octetsM1 = File.ReadAllBytes(Path.Combine(depot1, V1, ManifestePublication.NomFichier));
                Verif("v1 : manifeste relu et signature bonne", ManifestePublication.Lire(Encoding.UTF8.GetString(octetsM1)).Fichiers.Count == 8
                    && Signatures.Verifier(octetsM1, File.ReadAllBytes(Path.Combine(depot1, V1, ManifestePublication.NomSignature)), clesA) == null);
                Verif("v1 : classes notées", m1.Chercher("outil/hnh/licenses/essai-LICENSE.txt").Classe == ManifestePublication.ClasseRedistribuable && m1.Chercher("outil/hnh/gros.bin").Classe == ManifestePublication.ClasseANous);
                BilanPublication b1bis = Publier(p1, depot1, V1, signerA, jeu);
                Verif("v1 publiée une seconde fois : aucun contenu réécrit", b1bis.Reussi && b1bis.Nouveaux == 0, b1bis.Message);

                string pRefus = Path.Combine(paquets, "refus");
                EcrireTexte(P(pRefus, "outil/hnh/bindings.ini"), "[touches]\r\n");
                Remplir(P(pRefus, "cache/pipelines.bin"), 4096, 41);
                Remplir(P(pRefus, "outil/hnh/common.bin"), 1234, 42);
                EcrireTexte(P(pRefus, "outil/hnh/LISEZ-MOI.txt"), "refus\r\n");
                BilanPublication bRefus = Publier(pRefus, Path.Combine(d, "depot-refus"), V1, signerA, jeu);
                Verif("paquet avec des fichiers interdits : refusé en entier, rien d'écrit", !bRefus.Reussi && bRefus.Refus.Count == 3 && !Directory.Exists(Path.Combine(d, "depot-refus")),
                    bRefus.Refus.Count + " refus : " + string.Join(" | ", bRefus.Refus));

                BilanPublication b2 = Publier(p2, depot2, V2, signerA, jeu), b3 = Publier(p3, depot3, V3, signerA, jeu), b4 = Publier(p4, depot4, V4, signerA, jeu), b5 = Publier(p5, depot5, V5, signerA, jeu);
                Verif("v2, v3, v4, v5 publiées", b2.Reussi && b3.Reussi && b4.Reussi && b5.Reussi, b2.Message + " | " + b3.Message + " | " + b4.Message + " | " + b5.Message);
                ManifestePublication m2 = b2.M, m3 = b3.M, m4 = b4.M, m5 = b5.M;

                // ---------- Manifestes refusés à la lecture ----------
                Titre("Manifestes refusés à la lecture");
                string t1 = Encoding.UTF8.GetString(octetsM1);
                Func<Action<JsonObjet>, string> variante = changer =>
                {
                    var o = (JsonObjet)Json.Lire(t1);
                    changer(o);
                    return Json.Ecrire(o);
                };
                Func<JsonObjet, JsonObjet> premier = o => (JsonObjet)((List<object>)o["fichiers"])[0];
                var cas = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("chemin dans le jeu", variante(o => premier(o)["chemin"] = "jeu/common.rpf")),
                    new KeyValuePair<string, string>("chemin qui remonte", variante(o => premier(o)["chemin"] = "../x.bin")),
                    new KeyValuePair<string, string>("chemin absolu", variante(o => premier(o)["chemin"] = "C:/Windows/x.bin")),
                    new KeyValuePair<string, string>("fichier propre au PC", variante(o => premier(o)["chemin"] = "outil/lanceur-reglages.json")),
                    new KeyValuePair<string, string>("fichier listé deux fois", variante(o => ((List<object>)o["fichiers"]).Add(premier(o)))),
                    new KeyValuePair<string, string>("empreinte illisible", variante(o => premier(o)["sha256"] = "xyz")),
                    new KeyValuePair<string, string>("taille négative", variante(o => premier(o)["taille"] = -1L)),
                    new KeyValuePair<string, string>("taille écrite en texte", variante(o => premier(o)["taille"] = "12")),
                    new KeyValuePair<string, string>("classe inconnue", variante(o => premier(o)["classe"] = "autre")),
                    new KeyValuePair<string, string>("format plus récent", variante(o => o["format"] = 2L)),
                    new KeyValuePair<string, string>("autre produit", variante(o => o["produit"] = "autre chose")),
                    new KeyValuePair<string, string>("version illisible", variante(o => o["version"] = "1.2.3")),
                    new KeyValuePair<string, string>("aucun fichier", variante(o => o["fichiers"] = new List<object>())),
                    new KeyValuePair<string, string>("pas un objet", "[1, 2, 3]")
                };
                foreach (var c in cas)
                {
                    string r = Refus(() => ManifestePublication.Lire(c.Value));
                    Verif("refusé : " + c.Key, r != null, r ?? "accepté");
                }

                // ---------- Première installation ----------
                Titre("Première installation par le dépôt");
                string installe = Path.Combine(d, "installe");
                EcrireTexte(P(installe, "outil/touches.ini"), "[touches]\r\nsauter=espace\r\n");
                EcrireTexte(P(installe, "journal/notes.txt"), "Notes de l'utilisateur.\r\n");
                EcrireTexte(P(installe, "mes-notes.txt"), "À garder.\r\n");
                Vrai(exeReel, P(installe, Appli.NomExe));
                string empreinteAvant = EmpreinteUtilisateur(installe);
                string journalMaj = Path.Combine(MajDepot.DossierMaj(installe), "application.json");
                var src1 = new DepotDossier(depot1);
                sw.Restart();
                ResultatMaj r1 = MajDepot.MettreAJour(installe, src1, false, new Suivi(), CancellationToken.None);
                Verif("v1 installée", r1.Etat == EtatMaj.Installee, r1.Etat + " : " + r1.Message + " (" + sw.Elapsed.TotalSeconds.ToString("0.00", Texte.Inv) + " s)");
                Verif("v1 : 7 fichiers ajoutés, le launcher en place reconnu", r1.Plan != null && r1.Plan.Nombre(ActionMaj.Ajouter) == 7 && r1.Plan.Launcher == null);
                long attendu = m1.Fichiers.Where(f => !f.EstLauncher).GroupBy(f => f.Sha256).Sum(g => g.First().Taille);
                Verif("v1 : chaque contenu lu une seule fois", src1.OctetsLus == attendu, Texte.Nombre(src1.OctetsLus) + " octets lus, " + Texte.Nombre(attendu) + " attendus");
                Verif("v1 : installation conforme au manifeste", Ecarts(installe, m1).Count == 0, Dire(Ecarts(installe, m1)));
                Verif("v1 : fichiers de l'utilisateur intacts (touches, journal, fichier inconnu)", EmpreinteUtilisateur(installe) == empreinteAvant);
                Verif("v1 : version notée, ni journal ni fichier partiel laissés", VersionEnPlace(installe) == V1 && !File.Exists(journalMaj)
                    && Directory.GetFiles(MajDepot.DossierMaj(installe), "*" + Copie.Suffixe, SearchOption.AllDirectories).Length == 0, VersionEnPlace(installe));

                var src1b = new DepotDossier(depot1);
                ResultatMaj r1b = MajDepot.MettreAJour(installe, src1b, false, null, CancellationToken.None);
                Verif("relancé : à jour, aucun contenu lu", r1b.Etat == EtatMaj.AJour && src1b.OctetsLus == 0, r1b.Etat + " : " + r1b.Message);

                ManifestePublication mL = ManifestePublication.Lire(t1);
                mL.Fichiers.First(f => f.EstLauncher).Sha256 = new string('a', 64);
                PlanMaj pl = MajDepot.Planifier(installe, mL, m1, null, null, CancellationToken.None);
                Verif("un autre launcher est repéré (il passera par son propre programme de mise à jour)", pl.Launcher != null && !pl.RienAFaire && pl.Etapes.All(e => e.Action == ActionMaj.Garder));
                mL.LauncherMinimum = "99.0.0";
                pl = MajDepot.Planifier(installe, mL, m1, null, null, CancellationToken.None);
                Verif("une publication qui demande un launcher plus récent est repérée", pl.LauncherDAbord);

                // ---------- Mise à jour différentielle ----------
                Titre("Mise à jour v1 -> v2 : seulement ce qui change");
                var src2 = new DepotDossier(depot2);
                ResultatMaj r2 = MajDepot.MettreAJour(installe, src2, false, null, CancellationToken.None);
                Verif("v2 installée", r2.Etat == EtatMaj.Installee, r2.Etat + " : " + r2.Message);
                Verif("v2 : plan 5 gardés, 1 remplacé, 1 ajouté, 1 retiré", r2.Plan != null && r2.Plan.Nombre(ActionMaj.Garder) == 5 && r2.Plan.Nombre(ActionMaj.Remplacer) == 1
                    && r2.Plan.Nombre(ActionMaj.Ajouter) == 1 && r2.Plan.Nombre(ActionMaj.Retirer) == 1, r2.Plan != null ? r2.Plan.Resume() : "");
                attendu = m2.Chercher("outil/hnh/donnees.bin").Taille + m2.Chercher("outil/hnh/nouveau.bin").Taille;
                Verif("v2 : seuls les contenus changés sont lus", src2.OctetsLus == attendu, Texte.Nombre(src2.OctetsLus) + " octets lus, " + Texte.Nombre(attendu) + " attendus");
                Verif("v2 : installation conforme, vide.txt retiré", Ecarts(installe, m2, "outil/hnh/vide.txt").Count == 0, Dire(Ecarts(installe, m2, "outil/hnh/vide.txt")));
                string retour2 = Path.Combine(MajDepot.DossierRetour(installe), V2);
                Verif("v2 : l'ancien donnees.bin et vide.txt gardés pour le retour arrière", File.Exists(P(retour2, "fichiers/outil/hnh/donnees.bin")) && Sha(P(retour2, "fichiers/outil/hnh/donnees.bin")) == m1.Chercher("outil/hnh/donnees.bin").Sha256
                    && File.Exists(P(retour2, "fichiers/outil/hnh/vide.txt")) && File.Exists(Path.Combine(retour2, "avant.json")) && File.Exists(Path.Combine(retour2, "application.json")));
                Verif("v2 : fichiers de l'utilisateur intacts", EmpreinteUtilisateur(installe) == empreinteAvant);

                // ---------- Téléchargement coupé puis repris ----------
                Titre("Mise à jour v2 -> v3 : téléchargement coupé, puis repris");
                var src3 = new DepotDossier(depot3);
                ResultatMaj v3 = MajDepot.Verifier(installe, src3, false, CancellationToken.None);
                Verif("v3 proposée : 2 contenus à télécharger", v3.Etat == EtatMaj.Disponible && v3.Plan.ATelecharger.Count == 2, v3.Etat + " : " + v3.Message);
                FichierPublie gros2 = m3.Chercher("outil/hnh/gros2.bin");
                string dest = Path.Combine(MajDepot.DossierTelechargement(installe), gros2.Sha256);
                string etatAvant = Etat(installe);
                using (var cts = new CancellationTokenSource())
                {
                    Copie.PointDeControle = (f, taille) => { if (string.Equals(f, dest, StringComparison.OrdinalIgnoreCase) && taille >= 66 * Mo) cts.Cancel(); };
                    BilanTelechargement tc = MajDepot.Telecharger(v3.Plan, src3, installe, null, cts.Token);
                    Copie.PointDeControle = null;
                    long partiel = File.Exists(dest + Copie.Suffixe) ? new FileInfo(dest + Copie.Suffixe).Length : -1;
                    Verif("coupure : téléchargement arrêté, fichier partiel gardé", tc.Annule && !tc.Reussi && partiel >= 64 * Mo, tc.Message + " ; partiel " + Texte.Nombre(partiel) + " octets");
                }
                Verif("coupure : rien n'a changé dans l'installation", Etat(installe) == etatAvant);
                long lusAvant = src3.OctetsLus;
                BilanTelechargement tr = MajDepot.Telecharger(v3.Plan, src3, installe, null, CancellationToken.None);
                long relus = src3.OctetsLus - lusAvant;
                attendu = gros2.Taille - 64 * Mo + m3.Chercher("outil/hnh/LISEZ-MOI.txt").Taille;
                Verif("reprise : 64 Mo gardés, seul le reste est lu", tr.Reussi && tr.OctetsRepris == 64 * Mo && relus == attendu,
                    tr.Message + " ; " + Texte.Nombre(relus) + " octets lus, " + Texte.Nombre(attendu) + " attendus");
                string e3 = MajDepot.Appliquer(v3.Plan, installe, CancellationToken.None);
                Verif("v3 posée", e3 == null && VersionEnPlace(installe) == V3 && Ecarts(installe, m3, "outil/hnh/vide.txt").Count == 0, e3 ?? Dire(Ecarts(installe, m3)));

                // ---------- Coupure de courant pendant la mise en place ----------
                Titre("Mise à jour v3 -> v4 : coupure de courant pendant la mise en place");
                var src4 = new DepotDossier(depot4);
                ResultatMaj v4 = MajDepot.Verifier(installe, src4, false, CancellationToken.None);
                BilanTelechargement t4 = v4.Etat == EtatMaj.Disponible ? MajDepot.Telecharger(v4.Plan, src4, installe, null, CancellationToken.None) : new BilanTelechargement();
                Verif("v4 proposée et téléchargée (1 remplacé, 1 ajouté, 1 retiré)", t4.Reussi && v4.Plan.Nombre(ActionMaj.Remplacer) == 1 && v4.Plan.Nombre(ActionMaj.Ajouter) == 1 && v4.Plan.Nombre(ActionMaj.Retirer) == 1,
                    v4.Message + " ; " + t4.Message);
                string etatV3 = Etat(installe);
                bool coupe = false;
                MajDepot.PointDeControle = i => { if (i == 2) throw new CoupureSimulee(); };
                try { MajDepot.Appliquer(v4.Plan, installe, CancellationToken.None); }
                catch (CoupureSimulee) { coupe = true; }
                finally { MajDepot.PointDeControle = null; }
                Verif("coupure après 2 des 3 étapes : journal resté, installation à moitié changée", coupe && File.Exists(journalMaj) && Etat(installe) != etatV3);
                string rep = MajDepot.Reprendre(installe);
                Verif("au démarrage suivant : la mise en place coupée est défaite, v3 exactement comme avant", rep == null && !File.Exists(journalMaj) && Etat(installe) == etatV3
                    && VersionEnPlace(installe) == V3 && Ecarts(installe, m3, "outil/hnh/petit.bin").Count == 0, rep ?? Dire(Ecarts(installe, m3, "outil/hnh/petit.bin")));
                var src4b = new DepotDossier(depot4);
                ResultatMaj r4 = MajDepot.MettreAJour(installe, src4b, false, null, CancellationToken.None);
                Verif("v4 posée ensuite sans rien retélécharger", r4.Etat == EtatMaj.Installee && src4b.OctetsLus == 0 && Ecarts(installe, m4, "outil/hnh/nouveau.bin", "outil/hnh/vide.txt").Count == 0,
                    r4.Etat + " : " + r4.Message + " ; " + Texte.Nombre(src4b.OctetsLus) + " octets lus");
                Verif("deux points de retour gardés (v4, v3), les plus anciens retirés", ListeRetours(installe) == V4 + "," + V3, ListeRetours(installe));
                Verif("v4 : fichiers de l'utilisateur intacts", EmpreinteUtilisateur(installe) == empreinteAvant);

                // ---------- Ce qui est refusé ----------
                Titre("Refus : rien ne change dans l'installation");
                string etatV4 = Etat(installe);
                Programmes.JeuEnCoursEssai = () => true;
                var src5 = new DepotDossier(depot5);
                ResultatMaj rj = MajDepot.MettreAJour(installe, src5, false, null, CancellationToken.None);
                Programmes.JeuEnCoursEssai = () => false;
                Verif("le jeu tourne : rien n'est lu ni changé", rj.Etat == EtatMaj.Refusee && src5.OctetsLus == 0 && Etat(installe) == etatV4, rj.Message);

                string depotAbime = Path.Combine(d, "depot-abime");
                BilanPublication ba = Publier(p5, depotAbime, V5, signerA, jeu);
                string shaAbime = m5.Chercher("outil/hnh/abime.bin").Sha256;
                string fa = Path.Combine(depotAbime, V5, shaAbime);
                byte[] oa = File.ReadAllBytes(fa);
                oa[12345] ^= 0xFF;
                File.WriteAllBytes(fa, oa);
                ResultatMaj ra = MajDepot.MettreAJour(installe, new DepotDossier(depotAbime), false, null, CancellationToken.None);
                string tel = MajDepot.DossierTelechargement(installe);
                Verif("contenu abîmé dans la publication : refusé après deux essais", ba.Reussi && ra.Etat == EtatMaj.Echec && Etat(installe) == etatV4
                    && !File.Exists(Path.Combine(tel, shaAbime)) && !File.Exists(Path.Combine(tel, shaAbime + Copie.Suffixe)), ra.Message);

                string depotFalsifie = Path.Combine(d, "depot-falsifie");
                BilanPublication bf = Publier(p5, depotFalsifie, V5, signerA, jeu);
                string ff = Path.Combine(depotFalsifie, V5, ManifestePublication.NomFichier);
                string tf = File.ReadAllText(ff, Encoding.UTF8), tf2 = tf.Replace("\"essai\"", "\"essai falsifié\"");
                File.WriteAllText(ff, tf2, new UTF8Encoding(false));
                var srcF = new DepotDossier(depotFalsifie);
                ResultatMaj rf = MajDepot.MettreAJour(installe, srcF, false, null, CancellationToken.None);
                Verif("manifeste modifié après signature : refusé, rien téléchargé", bf.Reussi && tf2 != tf && rf.Etat == EtatMaj.Refusee && srcF.OctetsLus == 0 && Etat(installe) == etatV4, rf.Message);

                string depotCleB = Path.Combine(d, "depot-cle-b");
                BilanPublication bb = Publier(p5, depotCleB, V5, signerB, jeu);
                var srcB = new DepotDossier(depotCleB);
                ResultatMaj rb = MajDepot.MettreAJour(installe, srcB, false, null, CancellationToken.None);
                Verif("signée par une clé inconnue : refusée, rien téléchargé", bb.Reussi && rb.Etat == EtatMaj.Refusee && srcB.OctetsLus == 0 && Etat(installe) == etatV4, rb.Message);

                var srcAncien = new DepotDossier(depot2);
                ResultatMaj ro = MajDepot.MettreAJour(installe, srcAncien, false, null, CancellationToken.None);
                Verif("publication plus ancienne : refusée sans demande expresse", ro.Etat == EtatMaj.Refusee && srcAncien.OctetsLus == 0 && Etat(installe) == etatV4, ro.Message);
                ResultatMaj ro2 = MajDepot.Verifier(installe, new DepotDossier(depot2), true, CancellationToken.None);
                Verif("publication plus ancienne : proposée sur demande expresse (sans rien poser)", ro2.Etat == EtatMaj.Disponible && Etat(installe) == etatV4, ro2.Message);

                string occupe;
                using (var pris = new ManualResetEventSlim())
                using (var lacher = new ManualResetEventSlim())
                {
                    var autre = new Thread(() => { using (VerrouMaj v = VerrouMaj.Prendre(installe)) { pris.Set(); lacher.Wait(15000); } });
                    autre.Start();
                    pris.Wait(15000);
                    occupe = MajDepot.RetourArriere(installe);
                    BilanTelechargement to = MajDepot.Telecharger(ro2.Plan, new DepotDossier(depot2), installe, null, CancellationToken.None);
                    // (1.6.0 : un verrou par dossier d'installation ; un autre dossier ne l'attend pas.)
                    bool autreDossierLibre;
                    using (VerrouMaj v2 = VerrouMaj.Prendre(Path.Combine(d, "autre-installation"))) autreDossierLibre = v2 != null;
                    lacher.Set();
                    autre.Join(15000);
                    Verif("une autre mise à jour en cours (autre launcher) : retour arrière et téléchargement refusés, rien changé ; un autre dossier d'installation n'attend pas",
                        occupe == VerrouMaj.Occupe && to.Message == VerrouMaj.Occupe && !to.Reussi && Etat(installe) == etatV4 && autreDossierLibre
                        && VerrouMaj.Nom(installe) == VerrouMaj.Nom(installe.ToUpperInvariant() + "\\") && VerrouMaj.Nom(installe) != VerrouMaj.Nom(Path.Combine(d, "autre-installation")), occupe);
                }

                string depotMin = Path.Combine(d, "depot-launcher-min");
                BilanPublication bm = Publier(p5, depotMin, V5, signerA, jeu, "99.0.0");
                ResultatMaj rm = MajDepot.MettreAJour(installe, new DepotDossier(depotMin), false, null, CancellationToken.None);
                Verif("publication qui demande un launcher plus récent sans l'apporter : refusée", bm.Reussi && rm.Etat == EtatMaj.Refusee && Etat(installe) == etatV4, rm.Message);

                Signatures.ClesEssai = new List<CleConfiance>();
                var srcK = new DepotDossier(depot5);
                ResultatMaj rk = MajDepot.MettreAJour(installe, srcK, false, null, CancellationToken.None);
                Signatures.ClesEssai = clesA;
                Verif("launcher sans clé de publication : rien n'est installé", rk.Etat == EtatMaj.Refusee && srcK.OctetsLus == 0 && Etat(installe) == etatV4, rk.Message);

                // ---------- Source injoignable ----------
                Titre("Source injoignable");
                sw.Restart();
                ResultatMaj rx = MajDepot.MettreAJour(installe, new DepotDossier(Path.Combine(d, "depot-absent")), false, null, CancellationToken.None);
                double secondes = sw.Elapsed.TotalSeconds;
                Verif("injoignable : la version installée reste telle quelle, sans attendre", rx.Etat == EtatMaj.Injoignable && rx.Message.Contains(V4) && secondes < 5 && Etat(installe) == etatV4,
                    rx.Message + " (" + secondes.ToString("0.000", Texte.Inv) + " s)");

                // ---------- Retour arrière ----------
                Titre("Retour arrière (sans réseau)");
                string ea = MajDepot.RetourArriere(installe);
                Verif("retour arrière 1 : v3 exactement", ea == null && VersionEnPlace(installe) == V3 && Ecarts(installe, m3, "outil/hnh/petit.bin").Count == 0, ea ?? Dire(Ecarts(installe, m3, "outil/hnh/petit.bin")));
                string eb = MajDepot.RetourArriere(installe);
                Verif("retour arrière 2 : v2 exactement", eb == null && VersionEnPlace(installe) == V2 && Ecarts(installe, m2, "outil/hnh/petit.bin", "outil/hnh/gros2.bin").Count == 0,
                    eb ?? Dire(Ecarts(installe, m2, "outil/hnh/petit.bin", "outil/hnh/gros2.bin")));
                string etatV2 = Etat(installe);
                string ec = MajDepot.RetourArriere(installe);
                Verif("retour arrière 3 : refusé (deux versions gardées), rien changé", ec != null && Etat(installe) == etatV2, ec);
                Verif("après les retours : fichiers de l'utilisateur intacts", EmpreinteUtilisateur(installe) == empreinteAvant);
                var src4c = new DepotDossier(depot4);
                ResultatMaj r4c = MajDepot.MettreAJour(installe, src4c, false, null, CancellationToken.None);
                Verif("de v2 à v4 d'un coup, sans rien retélécharger", r4c.Etat == EtatMaj.Installee && src4c.OctetsLus == 0 && Ecarts(installe, m4, "outil/hnh/nouveau.bin", "outil/hnh/vide.txt").Count == 0,
                    r4c.Etat + " : " + r4c.Message + " ; " + Texte.Nombre(src4c.OctetsLus) + " octets lus");

                // ---------- Réparation ----------
                Titre("Réparation d'un fichier abîmé sur ce PC");
                FichierPublie gros = m4.Chercher("outil/hnh/gros.bin");
                Remplir(P(installe, gros.Chemin), gros.Taille, 99);
                string shaAbimeLocal = Sha(P(installe, gros.Chemin));
                var srcR = new DepotDossier(depot4);
                ResultatMaj rr = MajDepot.MettreAJour(installe, srcR, false, null, CancellationToken.None);
                Verif("réparé : le seul fichier abîmé est relu et remplacé", rr.Etat == EtatMaj.Installee && rr.Plan.Nombre(ActionMaj.Remplacer) == 1 && srcR.OctetsLus == gros.Taille
                    && Ecarts(installe, m4).Count == 0, rr.Etat + " : " + rr.Message + " ; " + Texte.Nombre(srcR.OctetsLus) + " octets lus");
                string deCote = Path.Combine(MajDepot.DossierMaj(installe), "mis-de-cote");
                bool garde = Directory.Exists(deCote) && Directory.GetFiles(deCote, "gros.bin", SearchOption.AllDirectories).Any(f => Sha(f) == shaAbimeLocal);
                Verif("réparé : le fichier abîmé est mis de côté (jamais effacé), les points de retour sont inchangés", garde && ListeRetours(installe) == V4 && VersionEnPlace(installe) == V4, ListeRetours(installe));
                Verif("à la fin : fichiers de l'utilisateur intacts", EmpreinteUtilisateur(installe) == empreinteAvant);

                // ---------- Jeton GitHub ----------
                Titre("Jeton GitHub gardé par DPAPI");
                Verif("les données du launcher sont dans le dossier d'essai", Chemins.DonneesAppli.IndexOf("hnh-launcher-essai", StringComparison.OrdinalIgnoreCase) >= 0 && JetonGitHub.Fichier.StartsWith(d, StringComparison.OrdinalIgnoreCase), JetonGitHub.Fichier);
                const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
                byte[] hasard = new byte[81];
                using (var g = new RNGCryptoServiceProvider()) g.GetBytes(hasard);
                var sj = new StringBuilder(JetonGitHub.Prefixe + "11ESSAI");
                for (int i = 0; i < hasard.Length; i++) sj.Append(i == 22 ? '_' : alphabet[hasard[i] % alphabet.Length]);
                string jeton = sj.ToString();
                Verif("forme : jeton « classique » refusé", JetonGitHub.Forme("ghp_" + new string('A', 36)) != null, JetonGitHub.Forme("ghp_" + new string('A', 36)));
                Verif("forme : texte quelconque, jeton coupé, accent ou espace refusés", JetonGitHub.Forme("bonjour") != null && JetonGitHub.Forme(JetonGitHub.Prefixe + "abc") != null
                    && JetonGitHub.Forme(jeton.Substring(0, 50) + "é" + jeton.Substring(51)) != null && JetonGitHub.Forme(jeton.Substring(0, 50) + " " + jeton.Substring(51)) != null && JetonGitHub.Forme("") != null);
                Verif("forme : jeton « fine-grained » accepté", JetonGitHub.Forme(jeton) == null, JetonGitHub.Masquer(jeton));
                string raison;
                Verif("jeton enregistré", JetonGitHub.Enregistrer(jeton, out raison) && JetonGitHub.Present, raison ?? "");
                byte[] brut = File.ReadAllBytes(JetonGitHub.Fichier);
                bool enClair = Contient(brut, Encoding.UTF8.GetBytes(jeton.Substring(11))) || Contient(brut, Encoding.Unicode.GetBytes(jeton.Substring(11)))
                    || Contient(brut, Encoding.ASCII.GetBytes(Convert.ToBase64String(Encoding.UTF8.GetBytes(jeton)).Substring(0, 40)));
                Verif("le fichier ne contient le jeton ni en clair ni en base64", !enClair, brut.Length + " octets chiffrés");
                Verif("relu tel quel sur ce compte", JetonGitHub.Lire() == jeton);
                bool autreEntropie = false;
                try { ProtectedData.Unprotect(brut, Encoding.ASCII.GetBytes("HNH-Launcher/autre/1"), DataProtectionScope.CurrentUser); }
                catch (CryptographicException) { autreEntropie = true; }
                Verif("illisible avec une autre entropie (un autre programme de ce compte ne le lit pas par erreur)", autreEntropie);
                string masque = JetonGitHub.Masquer(jeton);
                Verif("forme masquée : ni le jeton ni son milieu", !masque.Contains(jeton.Substring(11, 30)) && masque.Length <= JetonGitHub.Prefixe.Length + 5, masque);
                string dossierJournal = Path.Combine(Chemins.DonneesAppli, "journal");
                bool dansJournal = Directory.Exists(dossierJournal) && Directory.GetFiles(dossierJournal).Any(f => File.ReadAllText(f, Encoding.UTF8).Contains(jeton.Substring(11, 30)));
                Verif("le jeton n'est pas dans le journal", !dansJournal);
                Verif("jeton effacé", JetonGitHub.Effacer() && !File.Exists(JetonGitHub.Fichier) && JetonGitHub.Lire() == null);

                // ---------- Le dossier VODKA réel : noms et tailles seulement ----------
                string vodka = a.Valeur("modele-vodka");
                if (vodka.Length > 0 && Directory.Exists(vodka))
                {
                    Titre("Classement du dossier de jeu de notre VODKA (noms et tailles lus seulement)");
                    vodka = Chemins.Propre(vodka);
                    List<string> chemins = Publication.Parcourir(vodka).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
                    var lignes = new List<string> { "classe\toctets\tchemin\traison" };
                    var parClasse = new SortedDictionary<string, long[]>(StringComparer.Ordinal);
                    foreach (string c in chemins)
                    {
                        long t = new FileInfo(P(vodka, c)).Length;
                        string r = Classement.Jamais(c);
                        string classe = r != null ? "jamais" : Classement.ClasseParDefaut(c);
                        long[] n;
                        if (!parClasse.TryGetValue(classe, out n)) parClasse[classe] = n = new long[2];
                        n[0]++;
                        n[1] += t;
                        lignes.Add(classe + "\t" + t + "\t" + c + "\t" + (r ?? ""));
                    }
                    List<string> manquantes = Classement.LicencesManquantes(chemins);
                    lignes.Add("");
                    lignes.Add("runtimes sans texte de licence : " + string.Join(", ", manquantes));
                    File.WriteAllLines(Path.Combine(d, "classement-vodka.txt"), lignes, new UTF8Encoding(true));
                    foreach (var kv in parClasse) Ecrire("  " + kv.Key + " : " + kv.Value[0] + " fichier(s), " + Texte.Nombre(kv.Value[1]) + " octets");
                    Ecrire("  runtimes sans texte de licence : " + string.Join(", ", manquantes));
                    Verif("bindings.ini (touches de ce PC) : jamais", chemins.Contains("bindings.ini") && Classement.Jamais("bindings.ini") != null);
                    Verif("scripts/get-runtimes.ps1 (télécharge) : jamais", !chemins.Contains("scripts/get-runtimes.ps1") || Classement.Jamais("scripts/get-runtimes.ps1") != null);
                    Verif("vodka.exe et shader-replace : à nous", chemins.Contains("vodka.exe") && Classement.ClasseParDefaut("vodka.exe") == ManifestePublication.ClasseANous
                        && chemins.Where(c => c.StartsWith("shader-replace/", StringComparison.OrdinalIgnoreCase)).All(c => Classement.Jamais(c) == null && Classement.ClasseParDefaut(c) == ManifestePublication.ClasseANous));
                    Verif("D3D12, dlss, fsr : redistribuables, chacun avec le texte de sa licence (joints le 12 déc.)", manquantes.Count == 0, string.Join(",", manquantes));
                }
                else Ecrire("(Pas de --modele-vodka : le classement du dossier VODKA réel n'est pas fait.)");
            }
            catch (Exception e)
            {
                Verif("essai sans erreur inattendue", false, e.GetType().Name + " : " + e.Message + " " + e.StackTrace);
            }
            finally
            {
                Copie.PointDeControle = null;
                MajDepot.PointDeControle = null;
                Signatures.ClesEssai = null;
                if (cleA != null) cleA.Dispose();
                if (cleB != null) cleB.Dispose();
            }
            bool cleWindowsApres = false;
            try { cleWindowsApres = CngKey.Exists(Signatures.NomCleWindows); } catch { }
            Verif("aucune clé « " + Signatures.NomCleWindows + " » créée dans Windows", cleWindowsApres == cleWindowsAvant, cleWindowsApres ? "elle existe (déjà là avant : " + cleWindowsAvant + ")" : "absente");
            Ecrire("");
            Ecrire("BILAN : " + reussis + " contrôle(s) bon(s), " + echecs + " en échec, en " + chrono.Elapsed.TotalSeconds.ToString("0.0", Texte.Inv) + " s.");
            return echecs;
        }
    }
}
