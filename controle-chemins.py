# -*- coding: ascii -*-
r"""HNH Launcher : aucun chemin de ce PC dans ce qui part (14 dec. 2026). Ecrit par Claude pour HNH.

Pourquoi : les vodka.exe de HNH-2026.12.14.1, .2 et .3 portaient 163 chemins du dossier du compte Windows (les sources
des bibliotheques Rust) et 29 du dossier des compilations (compiles sans --remap-path-prefix), et aucun controle ne
lisait les programmes ni les archives.

Cherche, dans chaque fichier qui part (programmes compris) et dans chaque membre des archives .zip (a toute
profondeur, jusqu'a 4), en ASCII/UTF-8 et en UTF-16 (aux deux alignements : petit et grand boutiste), sans tenir
compte de la casse, avec \ ou / (une ou plusieurs fois) :
  - Users\<compte> : le dossier du compte Windows de ce PC (USERNAME et le nom du dossier de USERPROFILE, lus au
    lancement ; --compte-windows <nom> en plus) ;
  - <lecteur>:\HNH-code : le dossier des compilations ;
  - <lecteur>:\GTA6-PC : le projet. Sauf ses chemins voulus : dans le launcher (un fichier HNH Launcher.exe ou
    HNH.Launcher.exe, ou nomme ainsi par le manifeste a cote de lui) et dans le depot du launcher (--git : son code,
    ses scripts) ; ils sont comptes a part et ne bloquent pas. Les deux autres motifs bloquent partout.

  --fichier <f>          un fichier qui part ; s'il est nomme par son empreinte, hnh-publication.json ou
                         hnh-publication-vodka.json a cote de lui donne son nom ;
  --launcher <f>         le launcher qui part ;
  --dossier <d>          tous les fichiers de <d> (et de ses sous-dossiers) ;
  --git <depot> --ref <ref> | --travail : l'arbre de <ref>, ou les fichiers suivis tels qu'ils sont sur le disque ;
  --compte-windows <nom> un nom de compte de plus.
Une archive que ce controle ne sait pas ouvrir (7z, rar, gzip, bzip2, xz, zstd, cab), un .zip illisible ou un membre
chiffre bloquent aussi. Les extraits affiches ne disent jamais le nom du compte (<compte>).
Code de sortie : 0 rien trouve ; 1 au moins un chemin (ou une archive illisible) ; 2 erreur d'usage ou de lecture.
"""
import argparse, io, json, os, re, subprocess, sys, zipfile

SEP = r'[\\/]+'
LANCEUR = {'hnh launcher.exe', 'hnh.launcher.exe'}
MANIFESTES = ('hnh-publication.json', 'hnh-publication-vodka.json')
PROFONDEUR = 4
EXTRAITS = 3
NOMS_MOTIFS = {'compte': 'Users\\<compte>', 'compilation': '<lecteur>:\\HNH-code', 'projet': '<lecteur>:\\GTA6-PC'}


def archive_inconnue(b):
    """Le format d'une archive que ce controle ne sait pas ouvrir, ou ''."""
    if b[:6] == b'7z\xbc\xaf\x27\x1c':
        return '7z'
    if b[:6] == b'Rar!\x1a\x07':
        return 'rar'
    if b[:3] == b'\x1f\x8b\x08':
        return 'gzip'
    if b[:3] == b'BZh' and b[3:4].isdigit():
        return 'bzip2'
    if b[:6] == b'\xfd7zXZ\x00':
        return 'xz'
    if b[:4] == b'\x28\xb5\x2f\xfd':
        return 'zstd'
    if b[:4] == b'MSCF':
        return 'cab'
    return ''


class Controle:
    def __init__(self, comptes):
        self.comptes = comptes
        alt = [r'(?P<projet>[A-Za-z]:' + SEP + r'GTA6-PC)', r'(?P<compilation>[A-Za-z]:' + SEP + r'HNH-code)',
               r'(?P<compte>Users' + SEP + '(?:' + '|'.join(re.escape(c) for c in comptes) + r')(?![A-Za-z0-9]))']
        self.motif = re.compile('(?i)' + '|'.join(alt))
        self.masque = re.compile('(?i)' + '|'.join(re.escape(c) for c in comptes))
        self.trouves = {}      # ou -> {motif: [nombre, vues, extraits]}
        self.bloques = []      # (ou, raison)
        self.fichiers = 0
        self.membres = 0
        self.octets = 0
        self.voulus_lanceur = 0
        self.voulus_depot = 0
        self.noms = {}         # dossier -> {sha256: chemin}

    def extrait(self, t, a, z):
        x = re.sub(r'[\x00-\x1f\x7f-\x9f\ufffd]', ' ', t[max(0, a - 30):min(len(t), z + 70)]).strip()
        return self.masque.sub('<compte>', x)

    def octets_(self, ou, b, lanceur=False, depot=False, profondeur=0):
        if profondeur:
            self.membres += 1
        else:
            self.fichiers += 1
        self.octets += len(b)
        vues = (('ASCII/UTF-8', b.decode('latin-1')), ('UTF-16', b.decode('utf-16-le', 'replace')),
                ('UTF-16 decale', b[1:].decode('utf-16-le', 'replace')))
        for vue, t in vues:
            for m in self.motif.finditer(t):
                k = m.lastgroup
                if k == 'projet' and (lanceur or depot):
                    if lanceur:
                        self.voulus_lanceur += 1
                    else:
                        self.voulus_depot += 1
                    continue
                e = self.trouves.setdefault(ou, {}).setdefault(k, [0, [], []])
                e[0] += 1
                if vue not in e[1]:
                    e[1].append(vue)
                if len(e[2]) < EXTRAITS:
                    e[2].append(self.extrait(t, m.start(), m.end()))
        inconnue = archive_inconnue(b)
        if inconnue:
            self.bloques.append((ou, 'archive ' + inconnue + ' : ce controle ne sait pas lire ce qu\'elle contient'))
            return
        if not zipfile.is_zipfile(io.BytesIO(b)):
            return
        try:
            z = zipfile.ZipFile(io.BytesIO(b))
            infos = z.infolist()
        except (zipfile.BadZipFile, OSError, ValueError, NotImplementedError) as e:
            if ou.lower().endswith('.zip'):
                self.bloques.append((ou, 'archive .zip illisible (%s)' % e))
            return
        if profondeur >= PROFONDEUR:
            self.bloques.append((ou, 'archive .zip dans des archives a plus de %d niveaux : pas lue' % PROFONDEUR))
            return
        for i in infos:
            if i.is_dir():
                continue
            nom_m = ou + '!' + i.filename
            if i.flag_bits & 0x1:
                self.bloques.append((nom_m, 'membre chiffre : pas lu'))
                continue
            try:
                d = z.read(i)
            except (zipfile.BadZipFile, OSError, ValueError, NotImplementedError, RuntimeError) as e:
                self.bloques.append((nom_m, 'membre illisible (%s)' % e))
                continue
            feuille = i.filename.replace('\\', '/').split('/')[-1].lower()
            self.octets_(nom_m, d, lanceur=feuille in LANCEUR, depot=depot, profondeur=profondeur + 1)

    def nom_publie(self, p):
        """Le chemin que donne un manifeste a cote de ce fichier, s'il est nomme par son empreinte."""
        d, n = os.path.split(os.path.abspath(p))
        if not re.fullmatch(r'[0-9a-fA-F]{64}', n):
            return ''
        if d not in self.noms:
            noms = {}
            for mf in MANIFESTES:
                pm = os.path.join(d, mf)
                if os.path.isfile(pm):
                    with open(pm, encoding='utf-8') as f:
                        j = json.load(f)
                    for e in j.get('fichiers', []):
                        noms[str(e.get('sha256', '')).lower()] = str(e.get('chemin', ''))
            self.noms[d] = noms
        return self.noms[d].get(n.lower(), '')

    def fichier(self, p, lanceur=False, depot=False, ou=None):
        with open(p, 'rb') as f:
            b = f.read()
        publie = self.nom_publie(p)
        feuille = (publie or os.path.basename(p)).replace('\\', '/').split('/')[-1].lower()
        ou = ou or (p + (' (' + publie + ')' if publie else ''))
        self.octets_(ou, b, lanceur=lanceur or feuille in LANCEUR, depot=depot)


def git(depot, *args, entree=None):
    r = subprocess.run(['git', '-C', depot] + list(args), input=entree, capture_output=True)
    if r.returncode != 0:
        raise RuntimeError('git %s : %s' % (' '.join(args), r.stderr.decode('utf-8', 'replace').strip()))
    return r.stdout


def depot(c, x):
    if x.travail:
        for n in [n for n in git(x.git, 'ls-files', '-z').decode('utf-8').split('\x00') if n]:
            p = os.path.join(x.git, n)
            if os.path.isfile(p):
                c.fichier(p, depot=True, ou='depot ' + n)
        return 'fichiers suivis de ' + x.git + ' (sur le disque)'
    liste = []
    for l in git(x.git, 'ls-tree', '-r', '-z', '--full-tree', x.ref).split(b'\x00'):
        if l:
            meta, chemin = l.split(b'\t', 1)
            mode, typ, oid = meta.split(b' ')
            if typ == b'blob':
                liste.append((oid.decode(), chemin.decode('utf-8', 'replace')))
    if liste:
        s = git(x.git, 'cat-file', '--batch', entree=('\n'.join(o for o, _ in liste) + '\n').encode())
        i = 0
        for oid, chemin in liste:
            j = s.index(b'\n', i)
            n = int(s[i:j].split(b' ')[2])
            c.octets_('depot ' + chemin, s[j + 1:j + 1 + n], depot=True)
            i = j + 1 + n + 1
    return 'l\'arbre de ' + x.ref


def comptes_windows(extra):
    c = set()
    for v in [os.environ.get('USERNAME', ''), os.path.basename(os.environ.get('USERPROFILE', '').rstrip('\\/'))] + list(extra):
        v = v.strip()
        if v:
            c.add(v)
    return sorted(c, key=len, reverse=True)


def main():
    ap = argparse.ArgumentParser(description='Aucun chemin de ce PC dans ce qui part (rien n\'est modifie).')
    ap.add_argument('--fichier', action='append', default=[]); ap.add_argument('--launcher', action='append', default=[])
    ap.add_argument('--dossier', action='append', default=[])
    ap.add_argument('--git'); ap.add_argument('--ref'); ap.add_argument('--travail', action='store_true')
    ap.add_argument('--compte-windows', action='append', default=[])
    x = ap.parse_args()
    if x.git and not (x.ref or x.travail) or (x.ref or x.travail) and not x.git or (x.ref and x.travail):
        ap.print_usage(); return 2
    if not (x.git or x.fichier or x.launcher or x.dossier):
        ap.print_usage(); return 2
    comptes = comptes_windows(x.compte_windows)
    if not comptes:
        print('ERREUR : le nom du compte Windows est inconnu (USERNAME, USERPROFILE) : --compte-windows <nom>')
        return 2
    c = Controle(comptes)
    lu = []
    try:
        if x.git:
            lu.append(depot(c, x))
        for p in x.launcher:
            c.fichier(p, lanceur=True)
        for p in x.fichier:
            c.fichier(p)
        if x.launcher or x.fichier:
            lu.append('%d fichier(s) donne(s)' % (len(x.launcher) + len(x.fichier)))
        for d in x.dossier:
            if not os.path.isdir(d):
                raise OSError('dossier introuvable : ' + d)
            for r, _, fs in os.walk(d):
                for n in sorted(fs):
                    c.fichier(os.path.join(r, n))
            lu.append('dossier ' + d)
    except (OSError, RuntimeError, ValueError, KeyError) as e:
        print('ERREUR : %s' % c.masque.sub('<compte>', str(e)))
        return 2
    n_trouves = 0
    for ou in sorted(c.trouves):
        for k in ('compte', 'compilation', 'projet'):
            if k in c.trouves[ou]:
                nb, vues, ex = c.trouves[ou][k]
                n_trouves += nb
                print('TROUVE %s : %s, %d fois (%s) ; %s' % (c.masque.sub('<compte>', ou), NOMS_MOTIFS[k], nb, ', '.join(vues), ' | '.join(ex)))
    for ou, raison in c.bloques:
        print('BLOQUE %s : %s' % (c.masque.sub('<compte>', ou), raison))
    print('lu : %s ; %d fichiers et %d membres d\'archives, %.1f Mo ; chemins voulus du launcher (GTA6-PC) ignores : %d ; '
          'dans le depot du launcher (GTA6-PC) ignores : %d' % (c.masque.sub('<compte>', ' ; '.join(lu)), c.fichiers, c.membres,
                                                              c.octets / 1048576, c.voulus_lanceur, c.voulus_depot))
    if n_trouves or c.bloques:
        print('VERDICT : CHEMINS DE CE PC (%d occurrences dans %d fichiers%s)' % (
            n_trouves, len(c.trouves), ' ; %d archive(s) ou membre(s) illisible(s)' % len(c.bloques) if c.bloques else ''))
        return 1
    print('VERDICT : PROPRE')
    return 0


if __name__ == '__main__':
    sys.exit(main())
