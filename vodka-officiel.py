# Ecrit src/VodkaOfficiel.Liste.cs : la liste (chemin, taille, SHA-256) des fichiers de la release officielle de VODKA
# (vodka-win64.zip de skuza), lue seulement, avec sa version (premier titre "## x.y.z" de son CHANGELOG.md), son adresse
# officielle (https://github.com/skuza-oss/vodka/releases/download/v<version>/vodka-win64.zip), sa taille et son SHA-256.
# (1.6.1, regle 33) Seul un fichier identique octet pour octet a l'un d'eux part sur GitHub comme "fichier de VODKA tel que
# publie par son auteur". (1.7.0, mission du 14 dec., paragraphe 7) Plus aucun : ces fichiers viennent de cette release
# officielle elle-meme (adresse ci-dessus, empreintes dans le manifeste signe), seuls nos fichiers partent sur GitHub.
# Usage : py -3 -I -B -X utf8 vodka-officiel.py <vodka-win64.zip> <SHA256SUMS.txt>
import hashlib, os, re, sys, zipfile

DEPOT = 'skuza-oss/vodka'

def sha(b):
    return hashlib.sha256(b).hexdigest()

def main():
    zf, sums = sys.argv[1], sys.argv[2]
    with open(zf, 'rb') as f:
        brut = f.read()
    sz = sha(brut)
    attendu = None
    for ligne in open(sums, encoding='utf-8'):
        p = ligne.split()
        if len(p) == 2 and p[1].lstrip('*') == 'vodka-win64.zip':
            attendu = p[0].lower()
    if attendu != sz:
        sys.exit('vodka-win64.zip : SHA-256 %s, SHA256SUMS.txt dit %s : arret' % (sz, attendu))
    lignes = []
    version = None
    with zipfile.ZipFile(zf) as z:
        for i in sorted(z.infolist(), key=lambda i: i.filename):
            if i.is_dir():
                continue
            b = z.read(i)
            if not re.fullmatch(r'[A-Za-z0-9_][A-Za-z0-9._-]{0,99}(/[A-Za-z0-9_][A-Za-z0-9._-]{0,99}){0,15}', i.filename):
                sys.exit('entree illisible dans l archive : %r : arret' % i.filename)
            if i.filename == 'CHANGELOG.md':
                m = re.search(r'(?m)^##\s+v?(\d+\.\d+\.\d+)\b', b.decode('utf-8', 'replace'))
                version = m.group(1) if m else None
            lignes.append('            new FichierVodka("%s", %d, "%s"),' % (i.filename, len(b), sha(b)))
    if not version:
        sys.exit('CHANGELOG.md absent de l archive, ou sans titre "## x.y.z" : arret')
    url = 'https://github.com/%s/releases/download/v%s/vodka-win64.zip' % (DEPOT, version)
    ici = os.path.dirname(os.path.abspath(__file__))
    t = ('// Ecrit par vodka-officiel.py (ne pas modifier a la main). Source, lue seulement : la release officielle de VODKA ' + version + '\n'
         '// (skuza, GPL-3.0-or-later) vodka-win64.zip, ' + str(len(brut)) + ' octets, SHA-256 ' + sz + ' (celui de son SHA256SUMS.txt),\n'
         '// ' + str(len(lignes)) + ' fichiers.\n'
         'namespace Hnh\n{\n'
         '    static partial class VodkaOfficiel\n    {\n'
         '        public const string Release = "vodka-win64.zip";\n'
         '        public const string Version = "' + version + '";\n'
         '        public const string Url = "' + url + '";\n'
         '        public const long TailleRelease = ' + str(len(brut)) + ';\n'
         '        public const string Sha256Release = "' + sz + '";\n'
         '        public static readonly FichierVodka[] Fichiers =\n        {\n'
         + '\n'.join(lignes) + '\n        };\n    }\n}\n')
    with open(os.path.join(ici, 'src', 'VodkaOfficiel.Liste.cs'), 'wb') as f:
        f.write(t.encode('ascii'))
    print(len(lignes), 'fichiers ; VODKA', version, '; release', sz, len(brut), 'octets ;', url)

main()
