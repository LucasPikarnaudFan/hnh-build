# Ecrit src/VodkaOfficiel.cs : la liste (chemin, taille, SHA-256) des fichiers de la release officielle de VODKA
# (vodka-win64.zip de skuza), lue seulement. Regle 33 : seul un fichier identique octet pour octet a l'un d'eux part
# sur GitHub comme "fichier de VODKA tel que publie par son auteur".
# Usage : py -3 -I -B -X utf8 vodka-officiel.py <vodka-win64.zip> <SHA256SUMS.txt>
import hashlib, os, sys, zipfile

def sha(b):
    return hashlib.sha256(b).hexdigest()

def main():
    zf, sums = sys.argv[1], sys.argv[2]
    with open(zf, 'rb') as f:
        sz = sha(f.read())
    attendu = None
    for ligne in open(sums, encoding='utf-8'):
        p = ligne.split()
        if len(p) == 2 and p[1].lstrip('*') == 'vodka-win64.zip':
            attendu = p[0].lower()
    if attendu != sz:
        sys.exit('vodka-win64.zip : SHA-256 %s, SHA256SUMS.txt dit %s : arret' % (sz, attendu))
    lignes = []
    with zipfile.ZipFile(zf) as z:
        for i in sorted(z.infolist(), key=lambda i: i.filename):
            if i.is_dir():
                continue
            b = z.read(i)
            lignes.append('            new FichierVodka("%s", %d, "%s"),' % (i.filename, len(b), sha(b)))
    ici = os.path.dirname(os.path.abspath(__file__))
    t = ('// Ecrit par vodka-officiel.py (ne pas modifier a la main). Source, lue seulement : la release officielle de VODKA 0.6.3\n'
         '// (skuza, GPL-3.0-or-later) vodka-win64.zip, SHA-256 ' + sz + ' (celui de son SHA256SUMS.txt),\n'
         '// ' + str(len(lignes)) + ' fichiers.\n'
         'namespace Hnh\n{\n'
         '    static partial class VodkaOfficiel\n    {\n'
         '        public const string Release = "vodka-win64.zip";\n'
         '        public const string Version = "0.6.3";\n'
         '        public const string Sha256Release = "' + sz + '";\n'
         '        public static readonly FichierVodka[] Fichiers =\n        {\n'
         + '\n'.join(lignes) + '\n        };\n    }\n}\n')
    with open(os.path.join(ici, 'src', 'VodkaOfficiel.Liste.cs'), 'wb') as f:
        f.write(t.encode('ascii'))
    print(len(lignes), 'fichiers ; release', sz)

main()
