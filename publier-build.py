# publier-build.py : la mise a jour du build seul (HNH build), pour publier-build.ps1. Ecrit par Claude pour HNH le
# 14 dec. 2026. ASCII uniquement (les accents des textes sont ecrits en \u).
#
# Ne lance aucun programme, sauf git en lecture dans le depot du code de VODKA, et n'ecrit rien sur GitHub. Il lit le
# build, la publication precedente, la release officielle de VODKA et le depot du code ; il n'ecrit que dans --travail
# et --sortie.
#
#   preparer : le paquet du build (VODKA officiel + notre vodka.exe + notre launch-banc.ps1 + les runtimes de la
#              precedente + un BUILD.txt sans chemin du PC), l'archive du code source GPL, le launcher de la precedente
#              et entree.json. Le launcher ne change pas : c'est celui de la publication precedente.
#   ranger   : apres "HNH Launcher.exe --preparer-setup" : la release (manifestes signes, contenus "depot", launcher,
#              code source), les notes en francais et le controle du paragraphe 7.
# Sortie : "ARRET : ..." et code 1 au premier probleme ; "ATTENTION : ..." pour ce qui est a regarder sans bloquer.
import argparse, hashlib, json, os, re, shutil, subprocess, sys, zipfile

# Les bases de VODKA connues : la branche "vodka" de outil\code-vodka (VODKA tel quel) et le commit exact chez son auteur.
BASES = {
    '0.7.1': {
        'base': 'ae06276',
        'amont': '0585b4086b34ce767e0e2e16274ddab240ceba9a',
        'archive_amont_sha': '3cbc2e5131e075f3ea7a879d24c4738499db35a050df0030df3ba2e5f06862de',
        'archive_amont_fichiers': 1063,
    },
    # (16 dec. 2026) La 0.7.6 : l'archive lue est celle de la branche main de l'auteur, a ce commit.
    '0.7.6': {
        'base': '40d68b3',
        'amont': '0f331e0875b1fec4acfb663a098a4d4bd7bc0fdc',
        'archive_amont_sha': 'fbcc70e9be0f2b42c78ef8e852bd25b2cd16f22e657a451322429e2e09626cdc',
        'archive_amont_fichiers': 1217,
    },
}
URL_VODKA = 'https://github.com/skuza-oss/vodka/releases/download/v%s/vodka-win64.zip'
# Les sources des shaders de remplacement (si le build les change, ses shaders ne sont plus ceux de la release officielle).
SOURCES_SHADERS = ['shaders', 'apps/larp/build.rs', 'crates/larp-gpu/build.rs', ':(glob)**/*.hlsl', ':(glob)**/*.hlsli']
RACINE_PAQUET = 'outil/vodka/'
RETOUR = '# Retour arriere : dans le launcher HNH, "Revenir a la version precedente" (la publication d\'avant reste sur ce PC).'
RE_ENV = re.compile(r"^\$env:(LARP_[A-Z0-9_]+) = '([^']*)'$")
RE_MESURE = re.compile(r'^LARP_HNH_(SONDE|LATENCE)')
# (14 dec.) tools\faire-launch-banc.ps1 et outil\installer-build-hnh.ps1 (base VODKA 0.7.1) refont une ligne hors du bloc
# HNH-REGLAGES, apres lui : le texte de la console "Write-Host ('VODKA 0.6.3 (skuza) : '" devient "Write-Host ('HNH build
# sur VODKA 0.7.1 (skuza) : '" (-replace de PowerShell : sans tenir compte de la casse, en debut de ligne).
# (16 dec. 2026) Toutes les versions : le kit du launcher 1.8.0 dit "VODKA 0.7.6 (skuza)", celui d'avant "VODKA 0.6.3 (skuza)".
RE_CONSOLE_063 = re.compile(r"^Write-Host \('VODKA \d+\.\d+\.\d+ \(skuza\) : '", re.IGNORECASE | re.ASCII)
CONSOLE_VODKA = "Write-Host ('HNH build sur VODKA %s (skuza) : '"
DOSSIERS_RUNTIMES = ('d3d12', 'dlss', 'fsr', 'xess', 'streamline')
LAISSES_OFFICIELS = ('vodka-launcher.exe', 'vodka.exe')
PREFIXES_LAISSES = ('linux/', 'scripts/')


def sha(p):
    h = hashlib.sha256()
    with open(p, 'rb') as f:
        for b in iter(lambda: f.read(1 << 20), b''):
            h.update(b)
    return h.hexdigest()


def stop(m):
    print('ARRET : ' + m)
    sys.exit(1)


def attention(m):
    print('ATTENTION : ' + m)


def ecrire(chemin, octets):
    os.makedirs(os.path.dirname(chemin), exist_ok=True)
    with open(chemin, 'wb') as f:
        f.write(octets)


def propre(d, travail):
    # Seulement nos dossiers de travail (sous --travail).
    a = os.path.normcase(os.path.abspath(d))
    t = os.path.normcase(os.path.abspath(travail))
    if not a.startswith(t + os.sep):
        stop('dossier hors du travail : ' + d)
    if os.path.exists(d):
        shutil.rmtree(d)
    os.makedirs(d)


def lire_json(p):
    try:
        with open(p, encoding='utf-8') as f:
            return json.load(f)
    except (OSError, ValueError) as e:
        stop('illisible : %s (%s)' % (p, e))


def source_de(f):
    if f.get('vodka_url'):
        return 'vodka'
    return f.get('source', 'depot')


def version_tuple(v):
    m = re.match(r'^(\d+)\.(\d+)\.(\d+)', v or '')
    return tuple(int(x) for x in m.groups()) if m else (0, 0, 0)


def git(code, *a):
    r = subprocess.run(['git', '-C', code] + list(a), capture_output=True)
    if r.returncode != 0:
        stop('git ' + ' '.join(a) + ' : ' + r.stderr.decode('utf-8', 'replace').strip()[:300])
    return r.stdout


def git_ok(code, *a):
    return subprocess.run(['git', '-C', code] + list(a), capture_output=True).returncode == 0


# ---------------------------------------------------------------------------------------------------------------------
# BUILD.txt de notre build (celui du dossier du build : il peut porter des chemins de ce PC, il ne part jamais tel quel).
def lire_build_txt(p):
    if not os.path.isfile(p):
        stop('BUILD.txt absent : ' + p)
    t = open(p, 'rb').read().decode('utf-8', 'replace')
    b = {}
    m = re.search(r'commit\s+([0-9a-f]{40})', t) or re.search(r'\(([0-9a-f]{40})[,)]', t) or re.search(r'\b([0-9a-f]{40})\b', t)
    if not m:
        stop('BUILD.txt : pas de commit complet (40 caracteres) : ' + p)
    b['commit'] = m.group(1)
    m = re.search(r'vodka\.exe SHA-256 ([0-9A-Fa-f]{64})\s*;\s*(\d+) octets', t)
    if not m:
        stop('BUILD.txt : pas de ligne "vodka.exe SHA-256 ... ; ... octets" : ' + p)
    b['exe_sha'] = m.group(1).lower()
    b['exe_taille'] = int(m.group(2))
    m = re.search(r'compile le\s+(\d{4}-\d{2}-\d{2}\s+\d{2}:\d{2})', t)
    b['compile'] = re.sub(r'\s+', ' ', m.group(1)) if m else ''
    m = re.search(r'identifiant\s+(?:VODKA-BUILD-ID:)?([A-Za-z0-9._-]+)', t)
    b['identifiant'] = m.group(1) if m else ''
    m = re.search(r'branche\s+([A-Za-z0-9._/-]+)', t)
    b['branche'] = m.group(1) if m else ''
    m = re.search(r'VODKA (\d+\.\d+\.\d+)', t.split('\n', 1)[0])
    b['vodka'] = m.group(1) if m else ''
    b['x86_64_v3'] = 'target-cpu=x86-64-v3' in t
    b['lto'] = 'LTO complete' in t
    b['une_unite'] = '1 unite de code' in t
    return b


# Notre launch-banc.ps1 : le kit du banc + le bloc HNH-REGLAGES (nos reglages). La ligne de retour arriere du bloc
# (des chemins de ce PC) devient celle du launcher ; hors du bloc, le texte doit etre le kit, octet pour octet, ou le kit
# refait par la regle de faire-launch-banc.ps1 (14 dec., base 0.7.1 : RE_CONSOLE_063 sur toutes ses lignes qui suivent le
# bloc) ; rien d'autre. Ce qui part est notre texte, tel quel.
def neutre_launch_banc(chemin, kit, vv='0.7.1'):
    try:
        texte = open(chemin, 'rb').read().decode('ascii')
    except UnicodeDecodeError:
        stop('launch-banc.ps1 : pas en ASCII : ' + chemin)
    try:
        kit_t = kit.decode('ascii')
    except UnicodeDecodeError:
        stop('launch-banc.ps1 du kit : pas en ASCII')
    fin = '\r\n' if '\r\n' in kit_t else '\n'
    lignes = texte.replace('\r\n', '\n').split('\n')
    debut = [i for i, l in enumerate(lignes) if l.startswith('# HNH-REGLAGES debut')]
    finb = [i for i, l in enumerate(lignes) if l == '# HNH-REGLAGES fin']
    if len(debut) != 1 or len(finb) != 1 or finb[0] < debut[0]:
        stop('launch-banc.ps1 : bloc HNH-REGLAGES absent, double ou incomplet : ' + chemin)
    d0, d1 = debut[0], finb[0]
    sortie, reglages, autres, retours = [], [], [], 0
    for i, l in enumerate(lignes):
        if d0 < i < d1:
            if l.startswith('# Retour arriere'):
                l = RETOUR
                retours += 1
            else:
                m = RE_ENV.match(l)
                if m:
                    reglages.append((m.group(1), m.group(2)))
                elif l.strip() and not l.lstrip().startswith('#') and not l.startswith("Write-Host 'reglages HNH : "):
                    autres.append(l)
        sortie.append(l)
    neutre = fin.join(sortie)
    hors = fin.join(l for i, l in enumerate(sortie) if not (d0 <= i <= d1))
    if hors != kit_t:
        # Les lignes du kit qui suivent le bloc sont celles d'apres "# HNH-REGLAGES fin" dans le notre (la regle ne touche
        # qu'elles) ; celles d'avant restent le kit.
        kl = kit_t.split(fin)
        kit_071 = fin.join(kl[:d0] + [RE_CONSOLE_063.sub(lambda m: CONSOLE_VODKA % vv, l, count=1) for l in kl[d0:]])
        if kit_071 == kit_t or hors != kit_071:
            stop('launch-banc.ps1 : hors du bloc HNH-REGLAGES, il differe du kit du banc de la precedente : ' + chemin)
        print('launch-banc.ps1 : hors du bloc, le kit avec la ligne de la console de la base ' + vv + ' ("HNH build sur VODKA ' + vv +
              ' (skuza)", regle de faire-launch-banc.ps1) : accepte, il part tel quel')
    chemins = [l for l in sortie if re.search(r'[A-Za-z]:\\', l)]
    if chemins:
        stop('launch-banc.ps1 : un chemin de disque reste dans le bloc : ' + chemins[0][:160])
    if not reglages:
        stop('launch-banc.ps1 : aucun reglage dans le bloc HNH-REGLAGES')
    noms = [k for k, _ in reglages]
    if len(set(noms)) != len(noms):
        stop('launch-banc.ps1 : un reglage est pose deux fois dans le bloc')
    for l in autres:
        attention('launch-banc.ps1 : ligne de code dans le bloc HNH-REGLAGES (ni reglage ni commentaire) : ' + l[:120])
    if retours == 0:
        attention('launch-banc.ps1 : pas de ligne "# Retour arriere" dans le bloc')
    return neutre.encode('ascii'), reglages


def lister_fichiers(racine):
    out = {}
    for r, ds, fs in os.walk(racine):
        for f in fs:
            p = os.path.join(r, f)
            out[os.path.relpath(p, racine).replace('\\', '/')] = p
    return out


def extraire_release(zipf, dest, travail):
    # La release officielle de VODKA, extraite dans le travail (lue seulement ensuite ; jamais lancee).
    z = zipfile.ZipFile(zipf)
    noms = [i.filename for i in z.infolist() if not i.is_dir()]
    for n in noms:
        if n.startswith(('/', '\\')) or '..' in n.replace('\\', '/').split('/') or ':' in n:
            stop('entree refusee dans la release officielle : ' + n)
    marque = dest + '.json'      # (a cote du dossier extrait : rien de plus dans la release extraite)
    if os.path.isfile(marque):
        liste = lire_json(marque)
        if sorted(liste) == sorted(noms) and all(os.path.isfile(os.path.join(dest, *n.split('/'))) and
                                                os.path.getsize(os.path.join(dest, *n.split('/'))) == liste[n][0] for n in noms):
            return {n: tuple(v) for n, v in liste.items()}
    propre(dest, travail)
    liste = {}
    for n in noms:
        d = os.path.join(dest, *n.split('/'))
        os.makedirs(os.path.dirname(d), exist_ok=True)
        h = hashlib.sha256()
        with z.open(n) as src, open(d, 'wb') as dst:
            for b in iter(lambda: src.read(1 << 20), b''):
                h.update(b)
                dst.write(b)
        liste[n] = (os.path.getsize(d), h.hexdigest())
    with open(marque, 'w', encoding='utf-8') as f:
        json.dump(liste, f, indent=0, sort_keys=True)
    return liste


# ---------------------------------------------------------------------------------------------------------------------
def preparer(a):
    travail = os.path.abspath(a.travail)
    os.makedirs(travail, exist_ok=True)
    prec = os.path.abspath(a.precedente)
    nom_prec = os.path.basename(prec.rstrip('\\/'))
    if not re.match(r'^HNH-\d{4}\.\d{2}\.\d{2}\.\d+$', nom_prec):
        stop('la precedente n\'est pas un dossier de publication HNH-AAAA.MM.JJ.N : ' + prec)
    mp = lire_json(os.path.join(prec, 'hnh-publication.json'))
    mpv = lire_json(os.path.join(prec, 'hnh-publication-vodka.json'))
    for x in ('hnh-publication.sig', 'hnh-publication-vodka.sig'):
        if not os.path.isfile(os.path.join(prec, x)):
            stop('la precedente n\'a pas sa signature : ' + x)
    if mp.get('version') != nom_prec or mpv.get('version') != nom_prec:
        stop('la precedente %s porte la version %s' % (nom_prec, mp.get('version')))
    lv = mp.get('launcher_version', '')
    if version_tuple(lv) < (1, 7, 0):
        stop('la precedente %s a le launcher %s : la mise a jour du build seul demande une publication du launcher 1.7.0 '
             'ou plus recent (publier d\'abord la 1.7.0, commande 1)' % (nom_prec, lv or '?'))
    fichiers = {f['chemin']: f for f in mp['fichiers']}
    lanceur = fichiers.get('HNH Launcher.exe')
    if not lanceur or source_de(lanceur) != 'depot':
        stop('la precedente n\'a pas de launcher')
    src_l = os.path.join(prec, lanceur['sha256'])
    if not os.path.isfile(src_l) or sha(src_l) != lanceur['sha256']:
        stop('le launcher de la precedente manque ou est abime : ' + src_l)
    # La release officielle de VODKA : celle des entrees "vodka_url" de la precedente.
    urls = {(f.get('vodka_url'), f.get('vodka_sha256_archive')) for f in mp['fichiers'] if source_de(f) == 'vodka'}
    if len(urls) != 1:
        stop('la precedente ne nomme pas une seule release officielle de VODKA : %d' % len(urls))
    url_vodka, sha_archive = urls.pop()
    if a.vodka:
        # (16 dec. 2026) Le build passe a une VODKA plus recente que celle de la precedente : sa release officielle, dont
        # l'empreinte doit etre celle du SHA256SUMS.txt de l'auteur, range a cote de l'archive.
        m = re.search(r'/download/v(\d+\.\d+\.\d+)/', url_vodka or '')
        if not m or version_tuple(a.vodka) <= version_tuple(m.group(1)):
            stop('--vodka %s n\'est pas plus recente que celle de la precedente (%s)' % (a.vodka, m.group(1) if m else '?'))
        sommes = os.path.join(os.path.dirname(os.path.abspath(a.zip)), 'SHA256SUMS.txt')
        dits = [l.split()[0].lower() for l in open(sommes, encoding='utf-8') if l.split()[1:] and l.split()[1].lstrip('*') == 'vodka-win64.zip'] if os.path.isfile(sommes) else []
        if len(dits) != 1:
            stop('pas d\'empreinte de vodka-win64.zip dans ' + sommes)
        url_vodka, sha_archive = URL_VODKA % a.vodka, dits[0]
    if sha(a.zip) != sha_archive:
        stop('la release officielle donnee (%s) n\'est pas celle de la precedente (SHA-256 %s)' % (a.zip, sha_archive))
    m = re.search(r'/download/v(\d+\.\d+\.\d+)/', url_vodka or '')
    vv = m.group(1) if m else ''
    if vv not in BASES:
        stop('VODKA %s : base inconnue de publier-build.py (ajouter sa branche et son commit chez son auteur)' % (vv or '?'))
    base = BASES[vv]
    code = a.code
    base_commit = git(code, 'rev-parse', '--verify', base['base'] + '^{commit}').decode().strip()

    # 1. Le build.
    bd = os.path.abspath(a.build)
    assemble = os.path.isfile(os.path.join(bd, 'VODKA', 'vodka.exe'))
    exe = os.path.join(bd, 'VODKA', 'vodka.exe') if assemble else os.path.join(bd, 'vodka.exe')
    if not os.path.isfile(exe):
        stop('pas de vodka.exe dans le build : ' + bd)
    if assemble and os.path.isfile(os.path.join(bd, 'vodka.exe')) and sha(os.path.join(bd, 'vodka.exe')) != sha(exe):
        stop('le build a deux vodka.exe differents (a la racine et dans VODKA) : ' + bd)
    b = lire_build_txt(os.path.join(bd, 'BUILD.txt'))
    s_exe = sha(exe)
    t_exe = os.path.getsize(exe)
    if s_exe != b['exe_sha'] or t_exe != b['exe_taille']:
        stop('vodka.exe du build (%s, %d octets) n\'est pas celui de son BUILD.txt (%s)' % (s_exe[:16], t_exe, b['exe_sha'][:16]))
    if b['vodka'] and b['vodka'] != vv:
        stop('le build est sur VODKA %s, la precedente sur VODKA %s' % (b['vodka'], vv))
    if not git_ok(code, 'cat-file', '-e', b['commit'] + '^{commit}'):
        stop('le commit du build (%s) n\'est pas dans %s' % (b['commit'], code))
    if not git_ok(code, 'merge-base', '--is-ancestor', base_commit, b['commit']):
        stop('le commit du build (%s) ne part pas de VODKA %s (%s)' % (b['commit'][:12], vv, base_commit[:12]))

    # 2. Le kit du banc (celui de "VODKA" dans la precedente) et notre launch-banc.ps1.
    kits = [f for f in mpv['fichiers'] if f['chemin'].lower().endswith('/launch-banc.ps1') and source_de(f) == 'depot']
    if len(kits) != 1:
        stop('la precedente n\'a pas un seul launch-banc.ps1 du kit dans hnh-publication-vodka.json')
    p_kit = os.path.join(prec, kits[0]['sha256'])
    if not os.path.isfile(p_kit) or sha(p_kit) != kits[0]['sha256']:
        stop('le launch-banc.ps1 du kit manque dans la precedente : ' + p_kit)
    lb = os.path.abspath(a.launch_banc) if a.launch_banc else os.path.join(bd, 'VODKA', 'launch-banc.ps1')
    if not os.path.isfile(lb):
        stop('pas de launch-banc.ps1 pour ce build (-LaunchBanc) : ' + lb)
    lb_neutre, reglages = neutre_launch_banc(lb, open(p_kit, 'rb').read(), vv)
    mesure = [k for k, _ in reglages if RE_MESURE.match(k)]
    if mesure:
        attention('reglages de mesure dans le bloc (sondes, latence) : ' + ', '.join(mesure) + ' : ils partiront sur les autres PC')

    # 3. La release officielle extraite.
    officiel = extraire_release(a.zip, os.path.join(travail, 'vodka-officiel-' + vv), travail)
    ext = os.path.join(travail, 'vodka-officiel-' + vv)
    if 'CHANGELOG.md' not in officiel or ('## ' + vv) not in open(os.path.join(ext, 'CHANGELOG.md'), encoding='utf-8', errors='replace').read():
        stop('la release officielle n\'est pas VODKA ' + vv)
    par_sha_off = {}
    for n, (t, s) in officiel.items():
        par_sha_off.setdefault(s, []).append(n)

    # 4. Le paquet : VODKA officiel (sans son exe, son launcher, linux ni scripts) + nos fichiers + les runtimes.
    paquet = os.path.join(travail, 'paquet')
    propre(paquet, travail)
    pv = os.path.join(paquet, 'VODKA')
    for n in officiel:
        nl = n.lower()
        if nl in LAISSES_OFFICIELS or nl.startswith(PREFIXES_LAISSES):
            continue
        d = os.path.join(pv, *n.split('/'))
        os.makedirs(os.path.dirname(d), exist_ok=True)
        shutil.copyfile(os.path.join(ext, *n.split('/')), d)
    ecrire(os.path.join(pv, 'vodka.exe'), open(exe, 'rb').read())
    ecrire(os.path.join(pv, 'launch-banc.ps1'), lb_neutre)
    # Les shaders de remplacement.
    change_src = [l for l in git(code, 'diff', '--name-only', '--no-renames', base_commit, b['commit'], '--', *SOURCES_SHADERS).decode('utf-8').splitlines() if l]
    off_sh = {n: v for n, v in officiel.items() if n.startswith('shader-replace/')}
    nos_shaders = []
    sh_build = os.path.join(bd, 'VODKA', 'shader-replace')
    if assemble and os.path.isdir(sh_build):
        lus = {('shader-replace/' + r): p for r, p in lister_fichiers(sh_build).items()}
        manquent = sorted(set(off_sh) - set(lus))
        if manquent:
            stop('le paquet du build n\'a pas tous les shaders de la release officielle (%d manquent, dont %s)' % (len(manquent), manquent[0]))
        for n, p in sorted(lus.items()):
            s = sha(p)
            if n in off_sh and off_sh[n][1] == s:
                continue
            nos_shaders.append(n)
            shutil.copyfile(p, os.path.join(pv, *n.split('/')))
        if nos_shaders and not change_src:
            attention('%d shader(s) du build different de la release officielle sans changement de leur source (%s) : '
                      'ils partent comme les notres' % (len(nos_shaders), nos_shaders[0]))
    elif change_src:
        stop('ce build change les sources des shaders (%s) : assembler d\'abord son paquet complet (VODKA\\shader-replace)' % change_src[0])
    # Les runtimes et leurs textes de licence : ceux de la precedente (entrees "officiel"), trouves sur ce PC par leur SHA-256.
    runtimes = [f for f in mp['fichiers'] if source_de(f) == 'officiel']
    racines = [os.path.abspath(r) for r in (a.runtimes or [])] + [os.path.abspath(a.licences)]
    pris = {}
    for f in runtimes:
        if not f['chemin'].startswith(RACINE_PAQUET + 'VODKA/'):
            stop('entree "officiel" inattendue dans la precedente : ' + f['chemin'])
        rel = f['chemin'][len(RACINE_PAQUET + 'VODKA/'):]
        src = None
        pb = os.path.join(bd, 'VODKA', *rel.split('/'))
        if assemble and os.path.isfile(pb):
            if sha(pb) != f['sha256']:
                stop('le runtime %s du build n\'est pas celui de la precedente : il faut un launcher qui le connait' % rel)
            src = pb
        else:
            for r in racines:
                c = os.path.join(r, *rel.split('/'))
                if os.path.isfile(c) and os.path.getsize(c) == f['taille'] and sha(c) == f['sha256']:
                    src = c
                    break
        if src is None:
            stop('runtime ou texte de licence introuvable sur ce PC (SHA-256 %s) : %s' % (f['sha256'][:16], rel))
        ecrire(os.path.join(pv, *rel.split('/')), open(src, 'rb').read())
        pris[rel.lower()] = src
    if assemble:
        for r, p in lister_fichiers(os.path.join(bd, 'VODKA')).items():
            if r.split('/')[0].lower() in DOSSIERS_RUNTIMES and r.lower() not in pris:
                stop('le build a un runtime que la precedente n\'a pas : %s (il faut un launcher qui le connait)' % r)
    # Ce qui reste du build sans partir (dit, pas copie).
    laisses = []
    if assemble:
        for r in sorted(lister_fichiers(os.path.join(bd, 'VODKA'))):
            rl = r.lower()
            if rl in ('vodka.exe', 'launch-banc.ps1') or rl in pris or rl.startswith('shader-replace/') or r in officiel:
                continue
            laisses.append('VODKA/' + r)
    # Les entrees "depot" de la precedente : publier-build sait refaire celles-ci, pas d'autres.
    connus = re.compile(r'^(HNH Launcher\.exe|outil/vodka/(BUILD\.txt|SOURCES\.txt|VODKA/(vodka\.exe|launch-banc\.ps1|LICENSE|licenses/.+|shader-replace/.+)))$')
    for f in mp['fichiers']:
        s = source_de(f)
        if s == 'partage':
            stop('la precedente a des fichiers tires du jeu ("partage") : publier-build.py ne les refait pas : ' + f['chemin'])
        if s == 'depot' and not connus.match(f['chemin']):
            stop('entree "depot" de la precedente que publier-build.py ne sait pas refaire : ' + f['chemin'])

    # 5. BUILD.txt sans chemin du PC.
    c8 = b['commit'][:8]
    compil = ', '.join(x for x in (
        'RUSTFLAGS=-C target-cpu=x86-64-v3' if b['x86_64_v3'] else '',
        'LTO complete' if b['lto'] else '',
        '1 unite de code' if b['une_unite'] else '') if x)
    txt = ('HNH build sur VODKA ' + vv + ' (skuza, GPL-3.0-or-later) : VODKA ' + vv + ' et nos changements, chacun derriere son interrupteur\r\n'
           'commit ' + c8 + ' (' + b['commit'] + (', branche ' + b['branche'] if b['branche'] else '') + ')'
           + (' ; identifiant ' + b['identifiant'] if b['identifiant'] else '')
           + (' ; compile le ' + b['compile'] if b['compile'] else '') + '\r\n'
           'vodka.exe SHA-256 ' + s_exe + ' ; ' + str(t_exe) + ' octets ; Rust x86_64-pc-windows-msvc' + (', ' + compil if compil else '') + '\r\n'
           'Reglages HNH (bloc HNH-REGLAGES de VODKA\\launch-banc.ps1) : ' + ', '.join(k + '=' + v for k, v in reglages) + '\r\n'
           'Code source correspondant (GPL-3.0-or-later) : l\'archive du code source jointe a la release GitHub de cette version (CODE-SOURCE.txt).\r\n')
    try:
        txt.encode('ascii')
    except UnicodeEncodeError:
        stop('BUILD.txt : un caractere hors ASCII')
    if re.search(r'[A-Za-z]:\\', txt):
        stop('BUILD.txt : un chemin de disque')
    ecrire(os.path.join(paquet, 'BUILD.txt'), txt.encode('ascii'))

    # 6. Le code source correspondant de vodka.exe (GPL-3.0) : la base chez son auteur + nos changements.
    patch = git(code, 'diff', '--binary', '--no-color', '--no-ext-diff', base_commit, b['commit'])
    changes = [l for l in git(code, 'diff', '--name-only', '--no-renames', base_commit, b['commit']).decode('utf-8').splitlines() if l]
    vus = []
    # (Revue de la 1.7.1, m2) Le nom du compte Windows de ce PC ne s'ecrit jamais dans ce fichier, qui part sur le depot :
    # il est lu au lancement (USERNAME, et le dossier du profil). Le prenom s'ecrit l[u]cas, comme dans controle-noms.py.
    motifs = [rb'[A-Za-z]:\\\\', rb'[A-Za-z]:\\[A-Za-z]', rb'GTA6-PC', rb'HNH-code', rb'(?i)l[u]cas']
    for compte in {os.environ.get('USERNAME', '').strip(), os.path.basename(os.environ.get('USERPROFILE', '').rstrip('\\/')).strip()}:
        if len(compte) >= 3:
            motifs.append(b'(?i)' + re.escape(compte.encode('utf-8')))
    for motif in motifs:
        for mm in re.finditer(motif, patch):
            d = patch.rfind(b'\n', 0, mm.start()) + 1
            e = patch.find(b'\n', mm.end())
            vus.append(patch[d:e if e >= 0 else len(patch)].decode('utf-8', 'replace')[:160])
    if vus:
        for l in vus[:8]:
            print('   dans le patch : ' + l)
        stop('chemin ou nom de ce PC dans le patch du code source (%d ligne(s)) : rien ne part' % len(vus))
    cs = 'hnh-vodka-' + vv.replace('.', '') + '-' + c8
    texte_cs = (
        'HNH build sur VODKA ' + vv + ' : code source correspondant de VODKA\\vodka.exe (GPL-3.0-or-later)\r\n\r\n'
        'VODKA\\vodka.exe de HNH build (SHA-256 ' + s_exe + ', ' + str(t_exe) + ' octets) est compile depuis\r\n'
        'VODKA ' + vv + ' (projet de skuza, derive de larp et de VIctory, GPL-3.0-or-later) avec nos changements.\r\n\r\n'
        '1. La base : le code source de VODKA tel que publie par skuza, https://github.com/skuza-oss/vodka, au commit\r\n'
        '   ' + base['amont'] + ' (version ' + vv + '),\r\n'
        '   https://github.com/skuza-oss/vodka/archive/' + base['amont'] + '.zip (' + str(base['archive_amont_fichiers']) + ' fichiers ; l\'archive\r\n'
        '   a le SHA-256 ' + base['archive_amont_sha'] + ').\r\n'
        '2. Nos changements : ' + cs + '.patch (git diff de cette base a notre commit\r\n'
        '   ' + b['commit'] + ', ' + str(len(changes)) + ' fichiers), et ces fichiers en entier dans modifies\\.\r\n'
        '   Pour les appliquer : dans le dossier de la base, git apply ' + cs + '.patch\r\n'
        '3. La compilation : Rust (cargo) pour x86_64-pc-windows-msvc' + (', ' + compil if compil else '') + ', profil release :\r\n'
        '   cargo build --release --locked -p larp --target x86_64-pc-windows-msvc ; dxc du Windows SDK pour les shaders de\r\n'
        '   remplacement (build.rs de VODKA).\r\n'
        '4. Licence : GPL-3.0-or-later (texte complet : VODKA\\LICENSE, a cote de vodka.exe ; credits et notices : VODKA\\licenses).\r\n'
        '   Nos changements sont sous la meme licence.\r\n\r\n'
        'Usage strictement personnel. Aucun fichier du jeu n\'est dans cette archive.\r\n')
    texte_cs.encode('ascii')
    dcs = os.path.join(travail, 'code-source')
    propre(dcs, travail)
    zs = os.path.join(dcs, cs + '-code-source.zip')
    y, mo, j = (int(x) for x in (b['compile'][:10] or '2026-01-01').split('-'))
    hh, mi = (int(x) for x in (b['compile'][11:16] or '00:00').split(':'))
    with zipfile.ZipFile(zs, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as out:
        def ajouter(nom, octets):
            i = zipfile.ZipInfo(nom, date_time=(y, mo, j, hh, mi, 0))
            i.compress_type = zipfile.ZIP_DEFLATED
            i.external_attr = 0o644 << 16
            out.writestr(i, octets)
        ajouter('CODE-SOURCE.txt', texte_cs.encode('ascii'))
        ajouter(cs + '.patch', patch)
        for c in changes:
            ajouter('modifies/' + c, git(code, 'show', b['commit'] + ':' + c))

    # 7. Le launcher de la precedente (il ne change pas) et ce qui change par rapport a elle.
    dl = os.path.join(travail, 'lanceur')
    propre(dl, travail)
    shutil.copyfile(src_l, os.path.join(dl, 'HNH Launcher.exe'))
    avant = {f['chemin']: f['sha256'] for f in mp['fichiers']}
    s_lb = hashlib.sha256(lb_neutre).hexdigest()
    rien = (avant.get(RACINE_PAQUET + 'VODKA/vodka.exe') == s_exe and avant.get(RACINE_PAQUET + 'VODKA/launch-banc.ps1') == s_lb
            and not nos_shaders)
    entree = {
        'precedente': nom_prec, 'precedente_dossier': prec,
        'precedente_manifeste_sha256': sha(os.path.join(prec, 'hnh-publication.json')),
        'lanceur_sha256': lanceur['sha256'], 'lanceur_version': lv, 'launcher_minimum': mp.get('launcher_minimum', ''),
        'vodka': vv, 'vodka_url': url_vodka, 'vodka_sha256_archive': sha_archive,
        'build': bd, 'assemble': assemble, 'commit': b['commit'], 'branche': b['branche'], 'identifiant': b['identifiant'],
        'compile': b['compile'], 'exe_sha256': s_exe, 'exe_taille': t_exe,
        'launch_banc_source': lb, 'launch_banc_sha256': s_lb, 'reglages': [k + '=' + v for k, v in reglages],
        'reglages_mesure': mesure, 'shaders': 'officiels' if not nos_shaders else 'nos %d' % len(nos_shaders),
        'nos_shaders': nos_shaders, 'runtimes': len(runtimes), 'laisses': laisses,
        'code_source': zs, 'code_source_sha256': sha(zs), 'code_source_fichiers': len(changes),
        'rien_de_nouveau': rien,
    }
    with open(os.path.join(travail, 'entree.json'), 'w', encoding='utf-8') as f:
        json.dump(entree, f, indent=1, ensure_ascii=True)
    print('precedente : %s (launcher %s, %s...) ; VODKA %s officiel : %d fichiers' % (nom_prec, lv, lanceur['sha256'][:12], vv, len(officiel)))
    print('build : %s (%s) : commit %s%s, compile le %s ; vodka.exe %s... (%d octets)'
          % (bd, 'paquet complet' if assemble else 'exe seul', c8, ' (' + b['branche'] + ')' if b['branche'] else '', b['compile'] or '?', s_exe[:16], t_exe))
    print('launch-banc.ps1 : %s -> %s... ; %d reglages : %s' % (lb, s_lb[:16], len(reglages), ', '.join(k + '=' + v for k, v in reglages)))
    print('shaders : %s ; runtimes et textes de licence : %d (ceux de la precedente)' % (entree['shaders'], len(runtimes)))
    print('code source : %s (%d octets, SHA-256 %s ; %d fichiers modifies + patch de %d octets)' % (zs, os.path.getsize(zs), entree['code_source_sha256'], len(changes), len(patch)))
    for l in laisses:
        print('laisse sur ce PC (ne part pas) : ' + l)
    if rien:
        attention('rien de nouveau : vodka.exe et les reglages sont ceux de la precedente ' + nom_prec)
    print('PAQUET PRET : ' + paquet)
    return 0


# ---------------------------------------------------------------------------------------------------------------------
def quoi(chemin, nom_m):
    c = chemin.lower()
    if chemin == 'HNH Launcher.exe':
        return ('le launcher HNH (le meme que dans la precedente)', 'le launcher')
    if c.endswith('/vodka.exe'):
        return ('notre vodka.exe (HNH build), compile depuis notre code', 'notre code (GPL-3.0 : son code source est joint)')
    if c.endswith('/launch-banc.ps1'):
        if nom_m == 'hnh-publication-vodka.json':
            return ('le script de lancement du kit du banc, sans bloc HNH (VODKA tel quel)', 'nos scripts')
        return ('notre script de lancement : le kit + le bloc HNH-REGLAGES (nos reglages)', 'nos scripts')
    if c.endswith('/build.txt'):
        return ('la fiche du build (version, commit, SHA-256 de vodka.exe, reglages)', 'nos textes')
    if c.endswith('sources.txt'):
        return ('ce qui vient de nous, de VODKA et des runtimes, et ou est le code source', 'nos textes')
    if c.endswith('/license'):
        return ('le texte de la GPL-3.0 (celui de VODKA)', 'le texte de la GPL qui accompagne vodka.exe')
    if '/licenses/' in c:
        return ('notice de licence de VODKA (' + chemin.rsplit('/', 1)[1] + ')', 'les notices obligatoires avec un exe GPL')
    if '/shader-replace/' in c:
        return ('un shader de remplacement compile par notre build (source dans le code joint)', 'notre code (GPL-3.0)')
    return ('?', 'A REGARDER')


def ranger(a):
    travail = os.path.abspath(a.travail)
    e = lire_json(os.path.join(travail, 'entree.json'))
    prepa = os.path.abspath(a.prepa)
    sortie = os.path.abspath(a.sortie)
    v = a.version
    if not re.match(r'^HNH-\d{4}\.\d{2}\.\d{2}\.\d+$', v):
        stop('version illisible : ' + v)
    pub = os.path.join(sortie, v)
    if os.path.exists(sortie):
        shutil.rmtree(sortie)
    os.makedirs(pub)
    ms = {}
    for nom in ('hnh-publication.json', 'hnh-publication-vodka.json'):
        m = lire_json(os.path.join(prepa, nom))
        if m.get('version') != v:
            stop('version inattendue dans ' + nom + ' : ' + str(m.get('version')))
        if m.get('precedente') != e['precedente']:
            stop(nom + ' : precedente ' + str(m.get('precedente')) + ' au lieu de ' + e['precedente'])
        ms[nom] = m
        for x in (nom, nom.replace('.json', '.sig')):
            shutil.copyfile(os.path.join(prepa, x), os.path.join(pub, x))
    m = ms['hnh-publication.json']
    f = {x['chemin']: x for x in m['fichiers']}
    if f.get('HNH Launcher.exe', {}).get('sha256') != e['lanceur_sha256'] or m.get('launcher_version') != e['lanceur_version']:
        stop('le launcher de la publication n\'est pas celui de la precedente : la mise a jour du build seul ne change pas le launcher')
    if f.get(RACINE_PAQUET + 'VODKA/vodka.exe', {}).get('sha256') != e['exe_sha256']:
        stop('vodka.exe de la publication n\'est pas celui du build')
    if f.get(RACINE_PAQUET + 'VODKA/launch-banc.ps1', {}).get('sha256') != e['launch_banc_sha256']:
        stop('launch-banc.ps1 de la publication n\'est pas celui prepare')
    for x in m['fichiers']:
        if source_de(x) == 'partage':
            stop('un fichier tire du jeu dans la publication : ' + x['chemin'])
    vus = {}
    for nom, mm in ms.items():
        for x in mm['fichiers']:
            if source_de(x) != 'depot':
                continue
            s = x['sha256']
            if s in vus:
                vus[s][1].append((nom, x['chemin']))
                continue
            src = os.path.join(prepa, s)
            if not os.path.isfile(src) or os.path.getsize(src) != x['taille'] or sha(src) != s:
                stop('contenu abime dans la preparation : ' + x['chemin'])
            shutil.copyfile(src, os.path.join(pub, s))
            vus[s] = (x['taille'], [(nom, x['chemin'])])
    lanceur = os.path.join(travail, 'lanceur', 'HNH Launcher.exe')
    if sha(lanceur) != e['lanceur_sha256']:
        stop('le launcher du travail a change')
    shutil.copyfile(lanceur, os.path.join(sortie, 'HNH.Launcher.exe'))
    zs = e['code_source']
    if sha(zs) != e['code_source_sha256']:
        stop('l\'archive du code source a change depuis sa preparation')
    nom_zip = os.path.basename(zs)
    shutil.copyfile(zs, os.path.join(sortie, nom_zip))

    # Ce qui change par rapport a la precedente (manifeste principal).
    mp = lire_json(os.path.join(e['precedente_dossier'], 'hnh-publication.json'))
    avant = {x['chemin']: x['sha256'] for x in mp['fichiers']}
    apres = {x['chemin']: x['sha256'] for x in m['fichiers']}
    changes = sorted(c for c in apres if c in avant and avant[c] != apres[c])
    ajoutes = sorted(c for c in apres if c not in avant)
    retires = sorted(c for c in avant if c not in apres)
    court = lambda c: c[len(RACINE_PAQUET):] if c.startswith(RACINE_PAQUET) else c

    # Les notes de la release (francais).
    c8 = e['commit'][:8]
    lignes_n = [
        '# HNH build ' + v,
        '',
        '**Mise \u00e0 jour du build seul** : le launcher reste en ' + e['lanceur_version'] + '.',
        '',
        '- Build : HNH build sur VODKA ' + e['vodka'] + ', commit ' + c8 + (' (branche ' + e['branche'] + ')' if e['branche'] else '')
        + (', compil\u00e9 le ' + e['compile'] if e['compile'] else '') + '.',
        '- `vodka.exe` : SHA-256 `' + e['exe_sha256'] + '`, ' + format(e['exe_taille'], ',').replace(',', ' ') + ' octets.',
        '- R\u00e9glages HNH (`VODKA\\launch-banc.ps1`, bloc HNH-REGLAGES) : ' + ', '.join('`' + r + '`' for r in e['reglages']) + '.',
        '- Ce qui change depuis ' + e['precedente'] + ' : ' + (', '.join('`' + court(c) + '`' for c in changes) or 'rien')
        + ('' if not ajoutes else ' ; ajout\u00e9 : ' + ', '.join('`' + court(c) + '`' for c in ajoutes))
        + ('' if not retires else ' ; retir\u00e9 : ' + ', '.join('`' + court(c) + '`' for c in retires)) + '.',
        '- Code source correspondant (GPL-3.0-or-later) : `' + nom_zip + '`, joint \u00e0 cette release (nos changements, et l\'adresse exacte '
        'du code de VODKA ' + e['vodka'] + ' chez son auteur).',
        '',
        'Les launchers HNH ' + (e['launcher_minimum'] or e['lanceur_version']) + ' et plus r\u00e9cents trouvent cette mise \u00e0 jour d\'eux-m\u00eames. '
        'Pour revenir en arri\u00e8re : dans le launcher, \u00ab Revenir \u00e0 la version pr\u00e9c\u00e9dente \u00bb.',
        '',
        'Cette release ne contient que nos fichiers : les fichiers officiels de VODKA viennent de la release de son auteur, les runtimes '
        '(DirectX 12, DLSS, FidelityFX) de leur source officielle. Aucun fichier du jeu, de larp ni de VODKA officiel n\'y est. '
        'Usage strictement personnel.',
        '',
    ]
    notes = os.path.join(sortie, 'notes-' + v + '.md')
    with open(notes, 'w', encoding='utf-8', newline='\n') as fn:
        fn.write('\n'.join(lignes_n))

    # Le controle du paragraphe 7 : chaque fichier de la release, et pourquoi il est permis.
    L = ['# Release ' + a.etiquette + ' : mise a jour du build seul, contenu et paragraphe 7', '',
         'Publication ' + v + ' (precedente : ' + e['precedente'] + ', launcher ' + e['lanceur_version'] + ' inchange, launcher_minimum '
         + str(m.get('launcher_minimum', '')) + '), signee par la cle de projet HNH-Publication. Seuls les fichiers ci-dessous partent sur GitHub.', '',
         '| fichier de la release | octets | SHA-256 | ce que c\'est | pourquoi il est permis (paragraphe 7) |', '|---|---:|---|---|---|']
    total = [0]

    def ligne(nom, taille, s, q, p):
        total[0] += taille
        L.append('| ' + nom + ' | ' + format(taille, ',').replace(',', ' ') + ' | `' + s + '` | ' + q + ' | ' + p + ' |')
    ligne('HNH.Launcher.exe', os.path.getsize(lanceur), e['lanceur_sha256'], 'le launcher HNH ' + e['lanceur_version'] + ' (inchange)', 'le launcher')
    for x in ('hnh-publication.json', 'hnh-publication.sig', 'hnh-publication-vodka.json', 'hnh-publication-vodka.sig'):
        p = os.path.join(pub, x)
        q = 'manifeste signe de HNH build' if x == 'hnh-publication.json' else 'manifeste signe de "VODKA"' if x.endswith('.json') else 'sa signature (cle HNH-Publication)'
        ligne(x, os.path.getsize(p), sha(p), q, 'un manifeste signe (fichiers, tailles, SHA-256, version)')
    a_regarder = 0
    for s, (t, refs) in sorted(vus.items(), key=lambda kv: -kv[1][0]):
        nom_m, chemin = refs[0]
        q, p = quoi(chemin, nom_m)
        if p == 'A REGARDER':
            a_regarder += 1
        autres = '' if len(refs) == 1 else ' (aussi : ' + ', '.join(r[1] for r in refs[1:]) + ')'
        ligne(s[:16] + '...', t, s, '`' + chemin + '`' + autres + ' : ' + q, p)
    ligne(nom_zip, os.path.getsize(zs), e['code_source_sha256'], 'le code source correspondant de notre vodka.exe (patch, fichiers modifies, adresse de la base)', 'notre code (obligation de la GPL-3.0)')
    L += ['', 'Total : ' + format(total[0], ',').replace(',', ' ') + ' octets. Notes en francais : ' + os.path.basename(notes) + ' (le texte de la release).', '',
          '## Ce qui ne part pas (pris a sa source par chaque launcher, controle fichier par fichier)', '']
    for nom, mm in ms.items():
        n_v = [x for x in mm['fichiers'] if source_de(x) == 'vodka']
        n_o = [x for x in mm['fichiers'] if source_de(x) == 'officiel']
        L.append('- ' + nom + ' : ' + str(len(mm['fichiers'])) + ' fichiers ; ' + str(len(n_v)) + ' fichiers officiels de VODKA pris a sa release ('
                 + (n_v[0]['vodka_url'] if n_v else '-') + ') ; ' + str(len(n_o)) + ' runtimes et textes de licence pris a leur source officielle ; '
                 '0 fichier tire du jeu.')
    L.append('- Aucun fichier du jeu, de larp ni de VODKA officiel (ni son exe, ni ses shaders, ni ses textes, hors le texte de la GPL et les notices), aucune DLL de tiers.')
    if e['reglages_mesure']:
        L.append('- A REGARDER : reglages de mesure dans le bloc HNH-REGLAGES : ' + ', '.join(e['reglages_mesure']) + '.')
    controle = os.path.join(sortie, 'controle-paragraphe-7.md')
    with open(controle, 'w', encoding='utf-8', newline='\n') as fc:
        fc.write('\n'.join(L) + '\n')
    print('release rangee dans %s : %d contenus "depot", %d octets en tout' % (sortie, len(vus), total[0]))
    print('ce qui change depuis %s : %s%s%s' % (e['precedente'], ', '.join(court(c) for c in changes) or 'rien',
                                                 ' ; ajoute : ' + ', '.join(ajoutes) if ajoutes else '', ' ; retire : ' + ', '.join(retires) if retires else ''))
    if a_regarder:
        stop('%d contenu(s) "depot" que publier-build.py ne sait pas nommer : rien ne part' % a_regarder)
    print('RELEASE PRETE : ' + sortie)
    return 0


def main():
    ap = argparse.ArgumentParser(description='La mise a jour du build seul (rien ne part d\'ici).')
    sp = ap.add_subparsers(dest='quoi', required=True)
    p = sp.add_parser('preparer')
    p.add_argument('--build', required=True)
    p.add_argument('--launch-banc', default='')
    p.add_argument('--precedente', required=True)
    p.add_argument('--zip', required=True)
    p.add_argument('--vodka', default='')
    p.add_argument('--code', required=True)
    p.add_argument('--travail', required=True)
    p.add_argument('--licences', required=True)
    p.add_argument('--runtimes', action='append', default=[])
    r = sp.add_parser('ranger')
    r.add_argument('--travail', required=True)
    r.add_argument('--prepa', required=True)
    r.add_argument('--version', required=True)
    r.add_argument('--etiquette', required=True)
    r.add_argument('--sortie', required=True)
    a = ap.parse_args()
    return preparer(a) if a.quoi == 'preparer' else ranger(a)


if __name__ == '__main__':
    sys.exit(main())
