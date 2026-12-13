// HNH Launcher (1.6.1, règle 33) : les fichiers de VODKA tels que son auteur les publie.
// Tout ce que VODKA publie lui-même part sur GitHub : un fichier identique octet pour octet (même SHA-256) à un fichier de
// la release officielle vodka-win64.zip (liste dans VodkaOfficiel.Liste.cs, écrite par vodka-officiel.py) est « depot ».
// Un shader tiré du jeu qui n'en fait pas partie (fait sur ce PC, ou modifié) ne part jamais (règle 22).
using System;
using System.Collections.Generic;
using System.Linq;

namespace Hnh
{
    sealed class FichierVodka
    {
        public readonly string Chemin;
        public readonly long Taille;
        public readonly string Sha256;
        public FichierVodka(string chemin, long taille, string sha256) { Chemin = chemin; Taille = taille; Sha256 = sha256; }
    }

    static partial class VodkaOfficiel
    {
        static HashSet<string> empreintes;

        // Vrai si ce contenu est celui d'un fichier de la release officielle de VODKA.
        public static bool Contient(string sha256)
        {
            if (string.IsNullOrEmpty(sha256)) return false;
            if (empreintes == null) empreintes = new HashSet<string>(Fichiers.Select(f => f.Sha256), StringComparer.OrdinalIgnoreCase);
            return empreintes.Contains(sha256);
        }

        // Un shader du jeu ou tiré du jeu : un .dxil, tout fichier d'un dossier shader-replace, shaders/replace ou shaders/disabled.
        public static bool EstShaderDuJeu(string chemin)
        {
            string c = (chemin ?? "").Replace('\\', '/').ToLowerInvariant();
            string[] p = c.Split('/');
            for (int k = 0; k + 1 < p.Length; k++)
                if (p[k] == "shader-replace" || (p[k] == "shaders" && (p[k + 1] == "replace" || p[k + 1] == "disabled"))) return true;
            return c.EndsWith(".dxil", StringComparison.Ordinal);
        }
    }
}
