# -*- coding: ascii -*-
"""HNH Launcher : les mots interdits, dans tout ce qui part (tache 95, 13 dec. 2026). Ecrit par Claude pour HNH.

Cherche MOTIF (trois mots, ecrits ici de facon a ne pas se trouver eux-memes : ce fichier part avec le code)
dans ce qui va sur GitHub, sur les autres PC, ou s'affiche :

  --git <depot> --ref <ref>        l'arbre de <ref> (l'instantane) ;
        avec --historique          tous les fichiers de son historique (comme audit-depot.py --historique) ;
  --git <depot> --travail          les fichiers suivis, tels qu'ils sont sur le disque ;
  --readme <fichier>               lu comme README.md si l'arbre n'en a pas (publier.ps1 l'ajoute ainsi) ;
  --exe <fichier>                  un programme a nous : ses textes en UTF-8 et en UTF-16 ;
  --paquet <dossier>               un pack HNH-Setup ou une publication : ses textes et nos programmes. Les
                                   contenus nommes par leur empreinte sont lus sous le nom que leur donne
                                   hnh-publication.json ; les programmes et bibliotheques de tiers ne sont pas lus
                                   (ils sont comptes) ;
  --texte <fichier>                un texte (les notes de la release).

Deux exceptions seulement :
  - le nom du compte dans l'adresse du depot (github.com/<compte>/..., <compte>/hnh-build) ;
  - le nom francais de l'edition Home de Windows : une seule ligne de src/Diagnostic.cs, et sa chaine dans le
    programme compile. Il ne designe personne.
Code de sortie : 0 rien trouve ; 1 au moins un mot trouve ; 2 erreur d'usage ou de lecture.
"""
import argparse, json, os, re, subprocess, sys

MOTIF = re.compile(r'(?i)l[u]cas|fr[e\u00e8\u00e9]res?\b|famill[e]')
# (Seul le nom du compte est ignore : le reste de l'adresse est lu comme le reste du texte.)
ADRESSE = re.compile(r'(?i)(?<=github\.com/)[A-Za-z0-9-]+|\b[A-Za-z0-9-]+(?=/hnh-build\b)')
EDITION_FICHIER = 'src/Diagnostic.cs'
EDITION_LIGNE = re.compile(r'\.Replace\(" Home", " Famill[e]"\)')
# La meme chaine dans le programme : une entree du tas #US (longueur, UTF-16, octet de fin). (Le mot est ecrit
# en deux morceaux pour que ce fichier ne le contienne pas.)
EDITION_MOT = ' Famill' + 'e'
EDITION_US = bytes([2 * len(EDITION_MOT) + 1]) + EDITION_MOT.encode('utf-16-le') + b'\x00'
EXT_TEXTE = {'', '.txt', '.md', '.html', '.htm', '.json', '.ps1', '.psm1', '.cmd', '.bat', '.ini', '.cfg',
             '.toml', '.xml', '.csv', '.yml', '.yaml', '.sig', '.cs', '.rs', '.py', '.manifest', '.config'}
NOS_PROGRAMMES = {'hnh launcher.exe', 'hnh-setup.exe', 'hnh-maj.exe'}
EXTRAITS_PAR_FICHIER = 3


class Controle:
    def __init__(self):
        self.trouves = {}        # ou -> [extraits]
        self.fichiers = 0
        self.octets = 0
        self.adresses = 0
        self.edition = 0
        self.tiers = []

    def texte(self, ou, t, chemin=''):
        n = len(ADRESSE.findall(t))
        if n:
            self.adresses += n
            t = ADRESSE.sub(lambda m: ' ' * len(m.group(0)), t)
        if chemin == EDITION_FICHIER:
            n = len(EDITION_LIGNE.findall(t))
            if n:
                self.edition += n
                t = EDITION_LIGNE.sub(lambda m: ' ' * len(m.group(0)), t)
        for m in MOTIF.finditer(t):
            a, z = max(0, m.start() - 40), min(len(t), m.end() + 40)
            extrait = re.sub(r'[\x00-\x1f\ufffd]', ' ', t[a:z]).strip()
            self.trouves.setdefault(ou, []).append(extrait)

    def octets_(self, ou, b, chemin='', programme=False):
        """Un fichier : en UTF-8, et en UTF-16 (aux deux alignements) pour un programme ou un fichier binaire."""
        self.fichiers += 1
        self.octets += len(b)
        if programme:
            n = b.count(EDITION_US)
            if n:
                self.edition += n
                b = b.replace(EDITION_US, b'\x00' * len(EDITION_US))
        self.texte(ou, b.decode('utf-8', 'replace'), chemin)
        if programme or b'\x00' in b[:65536] or b[:2] in (b'\xff\xfe', b'\xfe\xff'):
            self.texte(ou + ' (UTF-16)', b.decode('utf-16-le', 'replace'), chemin)
            self.texte(ou + ' (UTF-16, decale)', b[1:].decode('utf-16-le', 'replace'), chemin)


def git(depot, *args, entree=None):
    r = subprocess.run(['git', '-C', depot] + list(args), input=entree, capture_output=True)
    if r.returncode != 0:
        raise RuntimeError('git %s : %s' % (' '.join(args), r.stderr.decode('utf-8', 'replace').strip()))
    return r.stdout


def blobs_arbre(depot, ref):
    out = []
    for l in git(depot, 'ls-tree', '-r', '-z', '--full-tree', ref).split(b'\x00'):
        if l:
            meta, chemin = l.split(b'\t', 1)
            mode, typ, oid = meta.split(b' ')
            if typ == b'blob':
                out.append((oid.decode(), chemin.decode('utf-8', 'replace')))
    return out


def blobs_historique(depot, ref):
    out, vus = [], set()
    for l in git(depot, 'rev-list', '--objects', ref).decode('utf-8', 'replace').splitlines():
        p = l.split(' ', 1)
        if len(p) == 2 and p[0] not in vus:
            vus.add(p[0])
            out.append((p[0], p[1]))
    if not out:
        return out
    verif = git(depot, 'cat-file', '--batch-check', entree=('\n'.join(o for o, _ in out) + '\n').encode()).decode().splitlines()
    return [(o, c) for (o, c), v in zip(out, verif) if v.split(' ')[1:2] == ['blob']]


def lire_blobs(depot, oids):
    if not oids:
        return {}
    s = git(depot, 'cat-file', '--batch', entree=('\n'.join(oids) + '\n').encode())
    d, i = {}, 0
    for oid in oids:
        j = s.index(b'\n', i)
        tete = s[i:j].split(b' ')
        n = int(tete[2])
        d[oid] = s[j + 1:j + 1 + n]
        i = j + 1 + n + 1
    return d


def depot(c, x):
    if x.travail:
        noms = [n for n in git(x.git, 'ls-files', '-z').decode('utf-8').split('\x00') if n]
        for n in noms:
            p = os.path.join(x.git, n)
            if os.path.isfile(p):
                with open(p, 'rb') as f:
                    c.octets_(n, f.read(), n)
        quoi = 'fichiers suivis (sur le disque)'
    else:
        liste = blobs_arbre(x.git, x.ref)
        noms = [n for _, n in liste]
        if x.historique:
            dans = {o for o, _ in liste}
            for o, n in blobs_historique(x.git, x.ref):
                if o not in dans:
                    liste.append((o, n + ' (historique)'))
                    dans.add(o)
        contenus = lire_blobs(x.git, [o for o, _ in liste])
        for o, n in liste:
            c.octets_(n, contenus[o], n.replace(' (historique)', ''))
        quoi = x.ref + (' avec son historique' if x.historique else '')
    if x.readme and 'README.md' not in noms:
        with open(x.readme, 'rb') as f:
            c.octets_('README.md (' + x.readme + ')', f.read(), 'README.md')
    return quoi


def paquet(c, racine):
    noms = {}
    for d, _, fs in os.walk(racine):
        if 'hnh-publication.json' in fs:
            with open(os.path.join(d, 'hnh-publication.json'), encoding='utf-8') as f:
                m = json.load(f)
            for e in m.get('fichiers', []):
                noms[os.path.normcase(os.path.join(d, e['sha256']))] = e['chemin']
    for d, _, fs in os.walk(racine):
        for n in sorted(fs):
            p = os.path.join(d, n)
            publie = noms.get(os.path.normcase(p), n)
            feuille = publie.replace('\\', '/').split('/')[-1]
            ext = os.path.splitext(feuille)[1].lower()
            ou = 'paquet ' + os.path.relpath(p, racine) + ('' if publie == n else ' (' + publie + ')')
            if feuille.lower() in NOS_PROGRAMMES:
                with open(p, 'rb') as f:
                    c.octets_(ou, f.read(), '', programme=True)
            elif ext in EXT_TEXTE:
                with open(p, 'rb') as f:
                    c.octets_(ou, f.read(), '')
            else:
                c.tiers.append(feuille)


def main():
    ap = argparse.ArgumentParser(description='Les mots interdits, dans tout ce qui part (rien n\'est modifie).')
    ap.add_argument('--git'); ap.add_argument('--ref'); ap.add_argument('--travail', action='store_true')
    ap.add_argument('--historique', action='store_true'); ap.add_argument('--readme')
    ap.add_argument('--exe', action='append', default=[]); ap.add_argument('--paquet', action='append', default=[])
    ap.add_argument('--texte', action='append', default=[])
    x = ap.parse_args()
    if x.git and not (x.ref or x.travail) or (x.ref or x.travail or x.historique) and not x.git or (x.travail and x.historique):
        ap.print_usage(); return 2
    if not (x.git or x.exe or x.paquet or x.texte):
        ap.print_usage(); return 2
    c = Controle()
    lu = []
    try:
        if x.git:
            lu.append(depot(c, x))
        for p in x.exe:
            with open(p, 'rb') as f:
                c.octets_(os.path.basename(p), f.read(), '', programme=True)
            lu.append(os.path.basename(p))
        for p in x.paquet:
            if not os.path.isdir(p):
                raise OSError('paquet introuvable : ' + p)
            paquet(c, p)
            lu.append('paquet ' + p)
        for p in x.texte:
            with open(p, 'rb') as f:
                c.octets_(os.path.basename(p), f.read(), '')
            lu.append(os.path.basename(p))
    except (OSError, RuntimeError, ValueError, KeyError) as e:
        print('ERREUR : %s' % e)
        return 2
    total = sum(len(v) for v in c.trouves.values())
    for ou in sorted(c.trouves):
        v = c.trouves[ou]
        print('TROUVE %s : %d fois ; %s' % (ou, len(v), ' | '.join(v[:EXTRAITS_PAR_FICHIER])))
    print('lu : %s ; %d fichiers, %.1f Mo ; noms de compte dans une adresse GitHub ignores : %d ; edition de Windows ignoree : %d ; '
          'fichiers de tiers non lus : %d' % (' ; '.join(lu), c.fichiers, c.octets / 1048576, c.adresses, c.edition,
                                              len(c.tiers)))
    if total:
        print('VERDICT : TROUVE (%d occurrences dans %d fichiers)' % (total, len(c.trouves)))
        return 1
    print('VERDICT : PROPRE')
    return 0


if __name__ == '__main__':
    sys.exit(main())
