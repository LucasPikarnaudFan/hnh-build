# Essai de publier.ps1 -GitHub, sans GitHub. Ecrit par Claude pour HNH le 12 dec. 2026. ASCII uniquement.
#
# Revue A du 12 dec. 2026 (B1, B2, m1 et la reprise) : tout le chemin -GitHub de publier.ps1 passe contre un
# depot nu local (file:///) a la place de GitHub, avec un faux gh (gh-essai.cmd et gh-essai.ps1, ecrits dans le
# dossier d'essai) a la place du vrai, pour les identifiants et la release. Rien ne va sur Internet ; le vrai gh,
# sa connexion (outil\gh) et le depot du launcher ne servent pas : publier.ps1 tourne dans un clone du depot,
# avec le travail en cours, et ses references refs/hnh/* restent dans ce clone.
#
# Ce qui est essaye :
#  A. GitHub injoignable : arret avant la compilation, rien d'ecrit ;
#  B. pas d'identifiants : arret clair, sans question ni attente ;
#  C. les garde-fous de -UrlEssai (jamais le vrai gh, ni la vraie connexion, ni la publication pour les autres PC, ni les vrais rapports,
#     ni un code source) ; -Publication et -Sources seulement avec -GitHub ;
#  D. -Simuler : rien d'ecrit ; le parent montre est main du depot (git ls-remote, sans identifiants) ; les mots
#     interdits sont relus ;
#  E. une console en page 65001 (P1, revue 68 : PowerShell 5.1 y mettait la marque UTF-8 EF BB BF en tete de
#     l'entree de git, qui refusait alors les identifiants) : publier.ps1 tourne dans une console a lui, sans
#     fenetre, mise en 65001 par chcp ; les identifiants de gh doivent arriver a git ;
#  S8. publier.ps1 lance par & dans une session (revue de la 1.5.2) : les variables d'environnement qu'il pose sont
#     remises comme avant ;
#  F. -AutresPC -Simuler (controle qualite du 12 dec. 2026, point 6 ; decision I du 13 dec.) : -AutresPC n'a plus
#     d'effet, un message le dit ; le plan montre la commande de la publication que ferait -GitHub (--exe-launcher,
#     --precedente cherchee dans maj-hnh\publications et maj-hnh\publications-github, --jeu), rangee dans
#     maj-hnh\publications-github ; rien d'ecrit, rien de lance ;
#  1 a 5. un premier passage arrete au tag (refuse une fois par le depot), puis a la release (gh echoue), puis par
#     un exe modifie apres l'audit (m1), puis par une release laissee en brouillon sans fichier ; enfin la reprise :
#     un seul commit "HNH Launcher 1.5.1" sur main, le tag, la release avec la copie auditee, refs/hnh/publie ;
#  6. relance une fois tout fait (refs/hnh/publie efface) : rien n'est refait, refs/hnh/publie revient ;
#  7. la meme version avec un autre contenu : refusee, main ne bouge pas ;
#  8. la version suivante d'un trait : un commit de plus sur main, dont le parent est l'instantane precedent ;
#  9. un mot interdit dans le code (tache 95) : refuse avant tout envoi, main ne bouge pas ;
# 10. un mot interdit cache dans l'historique de main sur GitHub (un README piege, puis remis propre ; revue de la
#     1.5.2, S6) : refuse avant tout envoi ;
# 11. le controle des publications (controle-noms.py --paquet, comme publier.ps1 avant de ranger et d'envoyer la
#     publication du build ; S6) : propre, puis un mot dans un contenu nomme par son empreinte ; et l'exception du
#     nom du compte (M1) : le nom exact seulement, rien sans compte connu ;
# 12. la release de la 1.6.0 (T3) : -Publication sans manifeste refusee ; un fichier "partage" change par rapport a
#     la publication precedente refuse (plan H2) ; puis une release en brouillon, coupee pendant l'envoi, et sa
#     reprise : les contenus "depot" nommes par leur SHA-256, HNH.Launcher.exe, la signature, le manifeste en
#     dernier, publiee ensuite ; jamais un fichier "partage" ni "officiel".
# 13. (1.7.1, revue de la 1.7.1, B1) l'ordre des publications : une publication du launcher dont la precedente est la
#     derniere release ; une mise a jour du build seul passee avant (release et tag build-<nom> du meme nom, son tag
#     seul, une autre derniere release, une autre publication de ce nom rangee) : refusee avant tout envoi, -Simuler le
#     dit (code 1) ; le bon ordre : publiee avec --latest, relue comme la derniere, rangee dans -Racine ; relancee :
#     rien de plus.
# 14. (14 dec.) les chemins de ce PC (controle-chemins.py) : 4 ter propre (l'instantane, l'exe, les notes ; les chemins
#     voulus du launcher comptes a part) ; une publication dont un contenu "depot" porte un chemin de ce PC (fait au
#     lancement de l'essai : ce fichier n'en porte pas) est refusee a l'etape 5 bis, et rien ne va sur GitHub.
# Apres le cas 5 : P2 (revue 68), la marche "Nouvelle version" a les memes gestes, mot pour mot, aux 4 endroits ou
# on la lit sur un autre PC (la carte du launcher, LISEZMOI.html, les notes de la release, outil\gh\README-depot.md) ; P5,
# l'instantane porte LICENSE (le texte de VODKA, a l'octet pres) et le README.md de outil\gh\README-depot.md.
# Partout : les sorties de publier.ps1 sont redirigees (stderr de git compris : la condition de B1) ; aucun jeton
# dans un fichier ni dans une sortie ; la configuration globale de git et les refs/hnh du depot inchangees ; la
# page de code de la console de l'essai inchangee (publier.ps1 change celle de l'entree le temps d'un appel).
# A lancer depuis une console en page 65001 (l'outil PowerShell des sessions) et depuis une en page 850 (Git Bash).
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File essai-publier.ps1 [-Garder]
# Dossier d'essai : essai-tmp\hnh-publier-essai-<pid> (efface a la fin si tout va bien, sauf avec -Garder) ;
# resume dans resultats\essai-publier.txt. Code de sortie : 0 tout bon, 1 au moins un echec.
param([switch]$Garder)
$ErrorActionPreference = 'Stop'
$ici = $PSScriptRoot
$dossier = Join-Path $ici ('essai-tmp\hnh-publier-essai-' + $PID)
$script:bons = 0
$script:echecs = 0
$script:lignes = New-Object System.Collections.Generic.List[string]
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Ecrire([string]$t) { Write-Host $t; $script:lignes.Add($t) }
function Verif([bool]$c, [string]$t) {
    if ($c) { $script:bons++; Ecrire ('  OK     ' + $t) } else { $script:echecs++; Ecrire ('  ECHEC  ' + $t) }
}
# git sans arret sur stderr : rend stdout ; le code est dans $script:codeGit.
function G {
    $ErrorActionPreference = 'Continue'
    $global:LASTEXITCODE = 9999
    $o = @(& git @args 2>$null)
    $script:codeGit = $LASTEXITCODE
    return $o
}
function Premier { $r = @(G @args); if ($script:codeGit -eq 0 -and $r.Count) { return ([string]$r[0]).Trim() }; return '' }
function Ref([string]$gitdir, [string]$ref) { return (Premier --git-dir $gitdir rev-parse --verify --quiet $ref) }
function Empreinte([string]$f) { if (Test-Path -LiteralPath $f) { return (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash.ToLowerInvariant() }; return 'absent' }
function Fatal([string]$t) { Ecrire ('ARRET DE L''ESSAI : ' + $t); $script:echecs++; Finir }
function Finir {
    Ecrire ''
    Ecrire ('essai-publier : ' + ($script:bons + $script:echecs) + ' verifications, ' + $script:echecs + ' echec(s)')
    $res = Join-Path $ici 'resultats'
    New-Item -ItemType Directory -Force $res | Out-Null
    [IO.File]::WriteAllLines((Join-Path $res 'essai-publier.txt'), $script:lignes.ToArray(), $utf8)
    foreach ($v in 'HNH_ESSAI_GH_ETAT', 'HNH_ESSAI_GH_DEPOT', 'HNH_ESSAI_GH_JETON', 'HNH_ESSAI_GH_SANS_JETON', 'HNH_ESSAI_RAPPORTS', 'GIT_INDEX_FILE') { Remove-Item -LiteralPath ('Env:' + $v) -ErrorAction SilentlyContinue }
    if ($script:echecs -eq 0 -and -not $Garder) { Remove-Item -LiteralPath $dossier -Recurse -Force -ErrorAction SilentlyContinue }
    else { Write-Host "Dossier d'essai garde : $dossier" }
    if ($script:echecs -eq 0) { exit 0 } else { exit 1 }
}

# Lance publier.ps1 du clone dans un autre PowerShell, sorties redirigees dans des fichiers (5 min au plus).
function Publier([string]$nom, [string[]]$parametres, [hashtable]$plus = @{}) {
    $o = Join-Path $dossier ('sortie-' + $nom + '.txt')
    $e = Join-Path $dossier ('stderr-' + $nom + '.txt')
    foreach ($k in $plus.Keys) { Set-Item -LiteralPath ('Env:' + $k) -Value $plus[$k] }
    $liste = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $publier) + $parametres
    $ligne = ($liste | ForEach-Object { if ($_ -eq '' -or $_ -match '[\s"]') { '"' + $_ + '"' } else { $_ } }) -join ' '
    $debut = Get-Date
    $p = Start-Process -FilePath 'powershell.exe' -ArgumentList $ligne -NoNewWindow -PassThru -RedirectStandardOutput $o -RedirectStandardError $e
    $null = $p.Handle
    $fini = $p.WaitForExit(300000)
    foreach ($k in $plus.Keys) { Remove-Item -LiteralPath ('Env:' + $k) -ErrorAction SilentlyContinue }
    if (-not $fini) { try { $p.Kill() } catch { } ; $p.WaitForExit(10000) | Out-Null }
    $texte = ''
    foreach ($f in $o, $e) { if (Test-Path -LiteralPath $f) { $texte += [IO.File]::ReadAllText($f) + "`n" } }
    $code = if ($fini) { $p.ExitCode } else { -1 }
    $sec = [math]::Round(((Get-Date) - $debut).TotalSeconds, 1)
    Ecrire ('-- ' + $nom + ' : publier.ps1 rend ' + $code + ' en ' + $sec + ' s (sortie : ' + (Split-Path -Leaf $o) + ')')
    return [pscustomobject]@{ Code = $code; Texte = $texte; Secondes = $sec }
}
# Comme Publier, mais dans une console a part, sans fenetre (CreateNoWindow), mise en page 65001 par chcp (P1,
# revue 68). La console de cet essai n'est pas touchee. La premiere ligne de la sortie est celle de chcp.
function Publier65001([string]$nom, [string[]]$parametres) {
    $o = Join-Path $dossier ('sortie-' + $nom + '.txt')
    $e = Join-Path $dossier ('stderr-' + $nom + '.txt')
    $liste = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $publier) + $parametres
    $ligne = ($liste | ForEach-Object { if ($_ -eq '' -or $_ -match '[\s"]') { '"' + $_ + '"' } else { $_ } }) -join ' '
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = Join-Path $env:SystemRoot 'System32\cmd.exe'
    $psi.Arguments = '/d /s /c "chcp 65001 >nul & (chcp & powershell.exe ' + $ligne + ') 1>"' + $o + '" 2>"' + $e + '""'
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $debut = Get-Date
    $p = [System.Diagnostics.Process]::Start($psi)
    $fini = $p.WaitForExit(300000)
    if (-not $fini) { try { $p.Kill() } catch { } ; $p.WaitForExit(10000) | Out-Null }
    $texte = ''
    foreach ($f in $o, $e) { if (Test-Path -LiteralPath $f) { $texte += [IO.File]::ReadAllText($f) + "`n" } }
    $page = ''
    if ($texte -match '^[^\r\n]*?(\d{3,5})') { $page = $Matches[1] }
    $code = if ($fini) { $p.ExitCode } else { -1 }
    $sec = [math]::Round(((Get-Date) - $debut).TotalSeconds, 1)
    Ecrire ('-- ' + $nom + ' : publier.ps1 rend ' + $code + ' en ' + $sec + ' s, console en page ' + $page + ' (sortie : ' + (Split-Path -Leaf $o) + ')')
    return [pscustomobject]@{ Code = $code; Texte = $texte; Secondes = $sec; Page = $page }
}
# La page de code de la console de cet essai (entree/sortie), lue par un PowerShell neuf qui la partage.
function Page-Console {
    $ErrorActionPreference = 'Continue'
    $p = @(& powershell.exe -NoProfile -NonInteractive -Command '[string][Console]::InputEncoding.CodePage + ''/'' + [Console]::OutputEncoding.CodePage' 2>$null)
    if ($p.Count) { return ([string]$p[-1]).Trim() }
    return '?'
}
function Trace { $f = Join-Path $etat 'trace.txt'; if (Test-Path -LiteralPath $f) { return @([IO.File]::ReadAllLines($f)) }; return @() }
function Release([string]$tag) { $f = Join-Path $etat ('release-' + $tag + '.json'); if (Test-Path -LiteralPath $f) { return ([IO.File]::ReadAllText($f) | ConvertFrom-Json) }; return $null }
# (1.7.1) Une release posee directement dans le faux GitHub, avec un manifeste ; $derniere : la seule "latest".
function Marquer-Derniere([string]$tag) {
    foreach ($f in @(Get-ChildItem -LiteralPath $etat -Filter 'release-*.json')) {
        $x = [IO.File]::ReadAllText($f.FullName) | ConvertFrom-Json
        $oui = ([string]$x.tagName -eq $tag)
        if ($x.PSObject.Properties['isLatest']) { $x.isLatest = $oui } else { $x | Add-Member -NotePropertyName isLatest -NotePropertyValue $oui }
        [IO.File]::WriteAllText($f.FullName, ($x | ConvertTo-Json -Depth 5), $utf8)
    }
}
function Nouvelle-Release([string]$tag, [string]$manifeste, [bool]$derniere) {
    $d = Join-Path $etat ('fichiers-' + $tag)
    New-Item -ItemType Directory -Force $d | Out-Null
    Copy-Item -LiteralPath $manifeste -Destination (Join-Path $d 'hnh-publication.json') -Force
    $r = [pscustomobject]@{ tagName = $tag; isDraft = $false; isLatest = $false; url = ''; title = $tag; assets = @([pscustomobject]@{ name = 'hnh-publication.json'; label = ''; size = (Get-Item -LiteralPath $manifeste).Length; state = 'uploaded' }) }
    [IO.File]::WriteAllText((Join-Path $etat ('release-' + $tag + '.json')), ($r | ConvertTo-Json -Depth 5), $utf8)
    if ($derniere) { Marquer-Derniere $tag }
}
function Derniere-Release {
    foreach ($f in @(Get-ChildItem -LiteralPath $etat -Filter 'release-*.json')) { $x = [IO.File]::ReadAllText($f.FullName) | ConvertFrom-Json; if ($x.PSObject.Properties['isLatest'] -and $x.isLatest) { return [string]$x.tagName } }
    return ''
}
function Dernier-Rapport([string]$version) { return (Get-ChildItem -LiteralPath $rapports -Directory | Where-Object { $_.Name -like ('v' + $version + '-*') } | Sort-Object Name | Select-Object -Last 1) }
function Compte-Main { $r = @(G --git-dir $nu rev-list --count refs/heads/main); if ($r.Count) { return [int]([string]$r[0]).Trim() }; return -1 }

Ecrire ('essai-publier.ps1, le ' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' : ' + $dossier)
if (Test-Path -LiteralPath $dossier) { Remove-Item -LiteralPath $dossier -Recurse -Force }
$clone = Join-Path $dossier 'code'
$nu = Join-Path $dossier 'github.git'
$faux = Join-Path $dossier 'faux-gh'
$etat = Join-Path $faux 'etat'
$config = Join-Path $dossier 'gh-config'
$rapports = Join-Path $dossier 'rapports'
New-Item -ItemType Directory -Force $etat, $config, $rapports | Out-Null
$url = 'file:///' + $nu.Replace('\', '/')
$ghFaux = Join-Path $faux 'gh-essai.cmd'
$jeton = 'jeton-essai-' + [guid]::NewGuid().ToString('N')
$ident = @('-c', 'user.name=essai', '-c', 'user.email=essai@localhost')

# Ce qui ne doit pas changer.
$gitconfig = Join-Path $env:USERPROFILE '.gitconfig'
$avantGlobal = Empreinte $gitconfig
$commun = Premier -C $ici rev-parse --path-format=absolute --git-common-dir
if (-not $commun) { Fatal "depot du launcher introuvable depuis $ici" }
$avantRefs = (@(G --git-dir $commun for-each-ref refs/hnh) -join "`n")
$avantPage = Page-Console
$pubsReelles = 'C:\GTA6-PC\maj-hnh\publications-github'
$avantPubsReelles = (@(Get-ChildItem -LiteralPath $pubsReelles -ErrorAction SilentlyContinue | ForEach-Object { $_.Name }) -join '|')
Ecrire ('page de code de la console de l essai (entree/sortie) : ' + $avantPage)

# 1. Le clone : la branche du worktree, puis le travail en cours (fichiers suivis modifies ou effaces, nouveaux
# fichiers non ignores) dans un commit d'essai. Plus de remote : rien ne peut repartir vers le depot du launcher.
$branche = Premier -C $ici rev-parse --abbrev-ref HEAD
G clone --quiet --no-local --no-tags --single-branch --branch $branche $commun $clone | Out-Null
if ($script:codeGit -ne 0) { Fatal "git clone du depot ($branche) : code $($script:codeGit)" }
G -C $clone remote remove origin | Out-Null
$enCours = @(G -C $ici -c core.quotepath=off diff --name-only HEAD) + @(G -C $ici -c core.quotepath=off ls-files --others --exclude-standard)
foreach ($f in $enCours) {
    $src = Join-Path $ici $f
    $dst = Join-Path $clone $f
    if (Test-Path -LiteralPath $src) { New-Item -ItemType Directory -Force (Split-Path -Parent $dst) | Out-Null; Copy-Item -LiteralPath $src -Destination $dst -Force }
    elseif (Test-Path -LiteralPath $dst) { Remove-Item -LiteralPath $dst -Force }
}
# (L'identite des commits : celle du depot du launcher, comme pour une vraie publication.)
foreach ($cle in 'user.name', 'user.email') {
    $v = Premier -C $ici config --get $cle
    if (-not $v) { $v = $(if ($cle -eq 'user.name') { 'essai' } else { 'essai@localhost' }) }
    G -C $clone config $cle $v | Out-Null
}
G -C $clone add -A | Out-Null
G -C $clone @ident commit --quiet --allow-empty -m 'essai : le travail en cours' | Out-Null
if ($script:codeGit -ne 0) { Fatal 'commit du travail en cours dans le clone' }
$publier = Join-Path $clone 'publier.ps1'
Ecrire ('clone de ' + $branche + ' + ' + $enCours.Count + ' fichier(s) du travail en cours')

# 2. Le faux GitHub : un depot nu avec main (un commit README), et un crochet qui refuse un tag une fois.
G init --quiet --bare $nu | Out-Null
$readme = Join-Path $dossier 'README-essai.md'
[IO.File]::WriteAllText($readme, "# Depot d'essai de publier.ps1`n", $utf8)
$blob = Premier --git-dir $nu hash-object -w $readme
$env:GIT_INDEX_FILE = Join-Path $dossier 'index-nu'
G --git-dir $nu update-index --add --cacheinfo "100644,$blob,README.md" | Out-Null
$arbre0 = Premier --git-dir $nu write-tree
Remove-Item Env:GIT_INDEX_FILE
$r0 = Premier --git-dir $nu @ident commit-tree $arbre0 -m 'README'
G --git-dir $nu update-ref refs/heads/main $r0 | Out-Null
G --git-dir $nu symbolic-ref HEAD refs/heads/main | Out-Null
if (-not $r0 -or (Ref $nu 'refs/heads/main') -ne $r0) { Fatal 'depot nu : main introuvable' }
$crochet = @'
#!/bin/sh
# Essai : refuse une fois l'envoi d'un tag si le fichier refuser-tag existe dans ce depot nu.
while read ancien nouveau ref; do
  case "$ref" in
    refs/tags/*)
      if [ -f refuser-tag ]; then rm -f refuser-tag; echo "essai : tag refuse (une fois)" >&2; exit 1; fi ;;
  esac
done
exit 0
'@
[IO.File]::WriteAllText((Join-Path $nu 'hooks\pre-receive'), $crochet.Replace("`r`n", "`n"), $utf8)

# 3. Le faux gh : un .cmd (comme gh.exe pour git et pour PowerShell) et son script.
[IO.File]::WriteAllText($ghFaux, "@echo off`r`npowershell -NoProfile -ExecutionPolicy Bypass -File `"%~dp0gh-essai.ps1`" %*`r`nexit /b %ERRORLEVEL%`r`n", (New-Object System.Text.ASCIIEncoding))
$scriptFaux = @'
# Faux gh de essai-publier.ps1 (jamais le vrai) : auth git-credential, release view, create, upload et edit.
# Son etat est dans HNH_ESSAI_GH_ETAT ; chaque appel est note dans trace.txt (arguments et environnement, jamais
# le jeton). Un fichier-marque de l'etat fait echouer un appel, une fois.
$ErrorActionPreference = 'Continue'
$etat = $env:HNH_ESSAI_GH_ETAT
$a = @($args | ForEach-Object { [string]$_ })
Add-Content -LiteralPath (Join-Path $etat 'trace.txt') -Encoding UTF8 -Value (($a -join ' | ') + ' || GH_CONFIG_DIR=' + $env:GH_CONFIG_DIR + ' || GIT_TERMINAL_PROMPT=' + $env:GIT_TERMINAL_PROMPT + ' || GH_PROMPT_DISABLED=' + $env:GH_PROMPT_DISABLED)
function Marque([string]$nom) { $f = Join-Path $etat $nom; if (Test-Path -LiteralPath $f) { Remove-Item -LiteralPath $f -Force; return $true }; return $false }
function Erreur([string]$t) { [Console]::Error.WriteLine($t); exit 1 }
function Option([string]$nom) { for ($i = 0; $i -lt $a.Count - 1; $i++) { if ($a[$i] -eq $nom) { return $a[$i + 1] } }; return $null }
function Lire([string]$tag) { $f = Join-Path $etat ('release-' + $tag + '.json'); if (Test-Path -LiteralPath $f) { return ([IO.File]::ReadAllText($f) | ConvertFrom-Json) }; return $null }
function Garder($r) { [IO.File]::WriteAllText((Join-Path $etat ('release-' + $r.tagName + '.json')), ($r | ConvertTo-Json -Depth 5), (New-Object System.Text.UTF8Encoding($false))) }
function Joindre($r, [string]$spec) {
    $i = $spec.LastIndexOf('#'); $chemin = $spec; $etiquette = ''
    if ($i -gt 0) { $chemin = $spec.Substring(0, $i); $etiquette = $spec.Substring($i + 1) }
    if (-not (Test-Path -LiteralPath $chemin)) { Erreur ('fichier introuvable : ' + $chemin) }
    $nom = [IO.Path]::GetFileName($chemin).Replace(' ', '.')
    $d = Join-Path $etat ('fichiers-' + $r.tagName)
    New-Item -ItemType Directory -Force $d | Out-Null
    Copy-Item -LiteralPath $chemin -Destination (Join-Path $d $nom) -Force
    $f = [pscustomobject]@{ name = $nom; label = $etiquette; size = (Get-Item -LiteralPath $chemin).Length; state = 'uploaded'; source = $chemin; sha256 = (Get-FileHash -LiteralPath $chemin -Algorithm SHA256).Hash.ToLowerInvariant() }
    $r.assets = @(@($r.assets | Where-Object { $_ -and $_.name -ne $nom }) + $f)
    Add-Content -LiteralPath (Join-Path $etat ('ordre-' + $r.tagName + '.txt')) -Encoding UTF8 -Value $nom
}
function Toutes { return @(Get-ChildItem -LiteralPath $etat -Filter 'release-*.json' | ForEach-Object { [IO.File]::ReadAllText($_.FullName) | ConvertFrom-Json }) }
# (1.7.1) La derniere release (latest) : celle-ci seule, comme GitHub pour une release qu'on vient de publier.
function Derniere([string]$t) {
    foreach ($x in @(Toutes)) {
        $oui = ([string]$x.tagName -eq $t)
        if ($x.PSObject.Properties['isLatest']) { $x.isLatest = $oui } else { $x | Add-Member -NotePropertyName isLatest -NotePropertyValue $oui }
        Garder $x
    }
}
if ($a.Count -ge 2 -and $a[0] -eq 'release' -and $a[1] -eq 'list') {
    $l = @(Toutes | ForEach-Object { [pscustomobject]@{ tagName = $_.tagName; isDraft = [bool]$_.isDraft; isLatest = [bool]($_.PSObject.Properties['isLatest'] -and $_.isLatest); isPrerelease = $false } })
    Write-Output (ConvertTo-Json -InputObject $l -Depth 3 -Compress)
    exit 0
}
if ($a.Count -ge 2 -and $a[0] -eq 'auth' -and $a[1] -eq 'git-credential') {
    if ($a.Count -lt 3 -or $a[2] -ne 'get') { exit 0 }
    if ($env:HNH_ESSAI_GH_SANS_JETON -eq '1') { exit 1 }
    Write-Output 'protocol=https'
    Write-Output 'host=github.com'
    Write-Output 'username=compte-essai'
    Write-Output ('password=' + $env:HNH_ESSAI_GH_JETON)
    exit 0
}
if ($a.Count -lt 3 -or $a[0] -ne 'release') { Erreur ('faux gh : commande inconnue : ' + ($a -join ' ')) }
$tag = $a[2]
switch ($a[1]) {
    'download' {
        if ($null -eq (Lire $tag)) { Erreur 'release not found' }
        $p = Option '--pattern'; $d = Option '--dir'
        $f = Join-Path $etat ('fichiers-' + $tag + '\' + $p)
        if (-not (Test-Path -LiteralPath $f)) { Erreur 'no assets match the file pattern' }
        New-Item -ItemType Directory -Force $d | Out-Null
        Copy-Item -LiteralPath $f -Destination (Join-Path $d $p) -Force
        exit 0
    }
    'view' {
        if (Marque 'alterer-exe') {
            $x = Get-ChildItem -LiteralPath $env:HNH_ESSAI_RAPPORTS -Recurse -Filter 'HNH Launcher.exe' | Sort-Object LastWriteTime | Select-Object -Last 1
            if ($x) { $fs = [IO.File]::Open($x.FullName, [IO.FileMode]::Append, [IO.FileAccess]::Write); $fs.WriteByte(0); $fs.Close() }
        }
        # (1.6.1, O3) "alterer-fichier" : le chemin d'un fichier a qui un octet est ajoute, une fois (entre l'audit et l'envoi).
        $fa = Join-Path $etat 'alterer-fichier'
        if (Test-Path -LiteralPath $fa) {
            $cible = [IO.File]::ReadAllText($fa).Trim(); Remove-Item -LiteralPath $fa -Force
            if (Test-Path -LiteralPath $cible) { $fs = [IO.File]::Open($cible, [IO.FileMode]::Append, [IO.FileAccess]::Write); $fs.WriteByte(0); $fs.Close() }
        }
        $r = Lire $tag
        if ($null -eq $r) { Erreur 'release not found' }
        Write-Output ($r | ConvertTo-Json -Depth 5 -Compress)
        exit 0
    }
    'create' {
        if (Lire $tag) { Erreur 'HTTP 422: Validation Failed (already_exists)' }
        if ($a -contains '--verify-tag') {
            & git --git-dir $env:HNH_ESSAI_GH_DEPOT rev-parse --verify --quiet ('refs/tags/' + $tag) 2>$null | Out-Null
            if ($LASTEXITCODE -ne 0) { Erreur ('tag ' + $tag + ' does not exist in the repo') }
        }
        if (Marque 'echec-create') { Erreur 'HTTP 502: essai, rien de cree' }
        $notes = Option '--notes-file'
        if ($notes) { Copy-Item -LiteralPath $notes -Destination (Join-Path $etat ('notes-' + $tag + '.md')) -Force }
        $r = [pscustomobject]@{ tagName = $tag; isDraft = $true; url = ('https://github.invalid/' + (Option '--repo') + '/releases/tag/' + $tag); title = (Option '--title'); assets = @() }
        if (Marque 'brouillon-sans-fichier') { Garder $r; Erreur 'essai : arret pendant l envoi du fichier (brouillon laisse)' }
        # (1.6.0 : "create --draft" sans fichier ; le brouillon le reste.)
        if ($a.Count -gt 3 -and -not $a[3].StartsWith('--')) { Joindre $r $a[3] }
        if (-not ($a -contains '--draft')) { $r.isDraft = $false }
        Garder $r
        if (-not $r.isDraft) { Derniere $tag }
        Write-Output $r.url
        exit 0
    }
    'upload' {
        $r = Lire $tag; if ($null -eq $r) { Erreur 'release not found' }
        # (1.6.0 : "echec-upload-apres" = n : n envois passent, le suivant echoue, une fois.)
        $fc = Join-Path $etat 'echec-upload-apres'
        if (Test-Path -LiteralPath $fc) {
            $k = [int]([IO.File]::ReadAllText($fc).Trim())
            if ($k -le 0) { Remove-Item -LiteralPath $fc -Force; Erreur 'HTTP 502: essai, envoi coupe' }
            [IO.File]::WriteAllText($fc, [string]($k - 1))
        }
        Joindre $r $a[3]; Garder $r; exit 0
    }
    'edit' {
        $r = Lire $tag; if ($null -eq $r) { Erreur 'release not found' }
        $publiee = $false
        if ($a -contains '--draft=false') { $publiee = [bool]$r.isDraft; $r.isDraft = $false; Add-Content -LiteralPath (Join-Path $etat ('ordre-' + $tag + '.txt')) -Encoding UTF8 -Value 'PUBLIEE' }
        Garder $r
        if ($publiee -or ($a -contains '--latest')) { Derniere $tag }
        Write-Output $r.url; exit 0
    }
}
Erreur ('faux gh : commande inconnue : ' + ($a -join ' '))
'@
[IO.File]::WriteAllText((Join-Path $faux 'gh-essai.ps1'), $scriptFaux, $utf8)
$env:HNH_ESSAI_GH_ETAT = $etat
$env:HNH_ESSAI_GH_DEPOT = $nu
$env:HNH_ESSAI_GH_JETON = $jeton
$env:HNH_ESSAI_RAPPORTS = $rapports
$communs = @('-GitHub', '-UrlEssai', $url, '-Gh', $ghFaux, '-GhConfig', $config, '-Depot', 'essai/hnh-essai', '-Rapports', $rapports)
# (1.6.0, D13 revisee : les notes de la release reprennent mot pour mot la phrase de la carte "HNH build",
# PhraseNouvelleVersionBuild de src\PagesUnClic.cs, lue dans le clone au controle 5 ; elle remplace celle de la
# 1.5 : "Pour une nouvelle version, reprends HNH Launcher.exe sur la meme page GitHub. La mise a jour automatique
# viendra plus tard.", accents compris.)
$phraseM1 = ''

# A. GitHub injoignable.
$r = Publier 'A-injoignable' (@('-Version', '1.5.1', '-GitHub', '-UrlEssai', ($url -replace 'github\.git$', 'absent.git'), '-Gh', $ghFaux, '-GhConfig', $config, '-Depot', 'essai/hnh-essai', '-Rapports', $rapports))
Verif ($r.Code -eq 1) 'A. GitHub injoignable : publier.ps1 rend 1'
Verif ($r.Texte -match "GitHub ne repond pas ou refuse l'acces") 'A. message clair (GitHub ne repond pas)'
Verif ($r.Texte -notmatch '1\. compile') 'A. arret avant la compilation'
Verif ((Ref (Join-Path $clone '.git') 'refs/hnh/instantane/v1.5.1') -eq '') 'A. aucun instantane'

# B. Pas d'identifiants : arret clair, sans attendre une reponse au clavier.
$r = Publier 'B-sans-identifiants' (@('-Version', '1.5.1') + $communs) @{ HNH_ESSAI_GH_SANS_JETON = '1' }
Verif ($r.Code -eq 1) 'B. sans identifiants : publier.ps1 rend 1'
Verif ($r.Texte -match "git ne recoit pas d'identifiants de gh") 'B. message clair (identifiants)'
Verif ($r.Secondes -lt 60) ('B. aucune attente (' + $r.Secondes + ' s)')
Verif ((Ref $nu 'refs/heads/main') -eq $r0 -and $r.Texte -notmatch '1\. compile') 'B. rien de compile ni d envoye'
$t = Trace
Verif ($t.Count -ge 1 -and $t[0] -like 'auth | git-credential | get ||*' -and $t[0] -like ('*GH_CONFIG_DIR=' + $config + ' ||*') -and $t[0] -like '*GIT_TERMINAL_PROMPT=0*') 'B. premier appel de gh : identifiants, avec GH_CONFIG_DIR et GIT_TERMINAL_PROMPT=0 deja poses (B2)'
Verif ($r.Texte -match "ne recoit pas d'identifiants de gh[^\r\n]* ; git : [^\r\n]*\S") 'B. le message d arret garde ce que git a dit sur stderr (P1, revue 68)'

# E. Une console en page 65001 (P1, revue 68) : le cas A, mais les identifiants de gh doivent passer avant.
$traceAvant = (Trace).Count
$r = Publier65001 'E-page-65001' (@('-Version', '1.5.1', '-GitHub', '-UrlEssai', ($url -replace 'github\.git$', 'absent.git'), '-Gh', $ghFaux, '-GhConfig', $config, '-Depot', 'essai/hnh-essai', '-Rapports', $rapports))
Verif ($r.Page -eq '65001') ('E. publier.ps1 tourne dans une console en page 65001 (lue par chcp : ' + $r.Page + ')')
$t = @(Trace)
Verif ($t.Count -gt $traceAvant -and $t[$traceAvant] -like 'auth | git-credential | get ||*') 'E. page 65001 : git appelle l aide de gh (auth git-credential get)'
Verif ($r.Code -eq 1 -and $r.Texte -match 'identifiants : gh les donne a git' -and $r.Texte -match "GitHub ne repond pas ou refuse l'acces" -and $r.Texte -notmatch "ne recoit pas d'identifiants") 'E. page 65001 : identifiants recus, puis arret clair sur le depot injoignable'

# C. Les garde-fous de -UrlEssai.
$sansRapports = @('-Version', '1.5.1', '-GitHub', '-UrlEssai', $url, '-Gh', $ghFaux, '-GhConfig', $config, '-Depot', 'essai/hnh-essai')
$cas = @(
    @('C1', 'https://', (@('-Version', '1.5.1', '-GitHub', '-UrlEssai', 'https://github.com/essai/hnh-essai.git', '-Gh', $ghFaux, '-GhConfig', $config, '-Depot', 'essai/hnh-essai', '-Rapports', $rapports)), "n'accepte qu'un depot local"),
    @('C2', 'un gh.exe', (@('-Version', '1.5.1', '-GitHub', '-UrlEssai', $url, '-Gh', (Join-Path $dossier 'gh.exe'), '-GhConfig', $config, '-Depot', 'essai/hnh-essai', '-Rapports', $rapports)), 'jamais le vrai'),
    @('C3', 'la vraie connexion', (@('-Version', '1.5.1', '-GitHub', '-UrlEssai', $url, '-Gh', $ghFaux, '-GhConfig', 'C:\GTA6-PC\outil\gh\config', '-Depot', 'essai/hnh-essai', '-Rapports', $rapports)), "-GhConfig doit etre un dossier d'essai"),
    @('C4', '-AutresPC', (@('-AutresPC') + @('-Version', '1.5.1') + $communs), 'sans -AutresPC'),
    @('C5', 'les vrais rapports', $sansRapports, "-Rapports doit etre un dossier d'essai"),
    @('C6', '-Gh sans -UrlEssai', (@('-Version', '1.5.1', '-Gh', $ghFaux, '-GhConfig', $config)), 'ne servent qu'),
    @('C7', '-Sources avec -UrlEssai', (@('-Sources', (Join-Path $dossier 'sources.zip'), '-Version', '1.5.1') + $communs), 'sans -Sources'),
    @('C8', '-Publication sans -GitHub', (@('-Version', '1.5.1', '-Publication', (Join-Path $dossier 'aucune'), '-Depot', 'essai/hnh-essai', '-Rapports', $rapports)), 'ne servent qu avec -GitHub')
)
$traceAvant = (Trace).Count
$rapportsAvant = @(Get-ChildItem -LiteralPath $rapports).Count
foreach ($c in $cas) {
    $r = Publier ($c[0] + '-garde-fou') $c[2]
    Verif ($r.Code -eq 1 -and $r.Texte.Contains($c[3])) ($c[0] + '. refuse : ' + $c[1])
}
Verif ((Trace).Count -eq $traceAvant -and @(Get-ChildItem -LiteralPath $rapports).Count -eq $rapportsAvant) 'C. aucun appel de gh, aucun rapport'

# D. -Simuler.
$r = Publier 'D-simuler' (@('-Version', '1.5.1', '-Simuler') + $communs)
Verif ($r.Code -eq 0 -and $r.Texte -match 'SIMULATION' -and $r.Texte -match '6\. GitHub') 'D. -Simuler : rend 0 et dit les etapes'
Verif ((Ref $nu 'refs/heads/main') -eq $r0 -and @(Get-ChildItem -LiteralPath $rapports).Count -eq $rapportsAvant -and (Trace).Count -eq $traceAvant) 'D. -Simuler : rien d ecrit, aucun appel de gh'
$ligne2 = [string](@($r.Texte -split "`r?`n" | Where-Object { $_ -match '^2\. Instantane' }) | Select-Object -First 1)
Verif ($ligne2.Contains('parent : ' + $r0.Substring(0, 12) + ' (main de GitHub, lu sans identifiants')) ('D. -Simuler : le parent montre est main du depot, lu sans identifiants (' + $ligne2.Trim() + ')')
Verif ((Ref (Join-Path $clone '.git') 'refs/hnh/github-main') -eq '') 'D. -Simuler : refs/hnh/github-main n est pas ecrit'
Verif ($r.Texte -match '4 bis\. Mots interdits[^\r\n]*: VERDICT : PROPRE') 'D. -Simuler : les mots interdits sont relus (PROPRE)'

# S8 (revue de la 1.5.2) : publier.ps1 lance par & dans une session PowerShell (ici -Simuler -GitHub, qui pose
# GIT_TERMINAL_PROMPT et GCM_INTERACTIVE pour git ls-remote) : ses variables d'environnement sont remises comme avant.
# (L'enveloppe efface d'abord ces deux variables, que cet essai a deja : sinon avant et apres se ressembleraient.)
$enveloppe = Join-Path $dossier 'enveloppe-s8.ps1'
$noms8 = "'GIT_TERMINAL_PROMPT', 'GCM_INTERACTIVE', 'GIT_ASKPASS', 'SSH_ASKPASS', 'GH_CONFIG_DIR', 'GH_PROMPT_DISABLED', 'GH_NO_UPDATE_NOTIFIER', 'GIT_INDEX_FILE'"
$texte8 = "param([string]`$Script)`r`nfunction Lire-Env { return ((@(" + $noms8 + ") | ForEach-Object { `$_ + '=' + [Environment]::GetEnvironmentVariable(`$_, 'Process') }) -join ';') }`r`nforeach (`$n in 'GIT_TERMINAL_PROMPT', 'GCM_INTERACTIVE') { [Environment]::SetEnvironmentVariable(`$n, `$null, 'Process') }`r`n`$avant = Lire-Env`r`n& `$Script @args | Out-Null`r`n'CODE ' + `$LASTEXITCODE`r`n'AVANT ' + `$avant`r`n'APRES ' + (Lire-Env)`r`n"
[IO.File]::WriteAllText($enveloppe, $texte8, (New-Object System.Text.ASCIIEncoding))
$o8 = Join-Path $dossier 's8-sortie.txt'
$l8 = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $enveloppe, $publier, '-Version', '1.5.1', '-Simuler') + $communs
$ligne8 = ($l8 | ForEach-Object { if ($_ -eq '' -or $_ -match '[\s"]') { '"' + $_ + '"' } else { $_ } }) -join ' '
$p8 = Start-Process -FilePath 'powershell.exe' -ArgumentList $ligne8 -NoNewWindow -PassThru -RedirectStandardOutput $o8 -RedirectStandardError ($o8 + '.err')
$null = $p8.Handle
if (-not $p8.WaitForExit(300000)) { try { $p8.Kill() } catch { } }
$t8 = if (Test-Path -LiteralPath $o8) { [IO.File]::ReadAllText($o8) } else { '' }
$avant8 = [regex]::Match($t8, '(?m)^AVANT (.*)$').Groups[1].Value.Trim()
$apres8 = [regex]::Match($t8, '(?m)^APRES (.*)$').Groups[1].Value.Trim()
Verif ($t8 -match '(?m)^CODE 0' -and $avant8 -match '^GIT_TERMINAL_PROMPT=;GCM_INTERACTIVE=;' -and $avant8 -eq $apres8) ('S8. publier.ps1 lance par & : les variables d environnement de la session sont remises comme avant (' + $apres8 + ')')

# F. -AutresPC -Simuler, sur une racine d'essai : jeu\MicrosoftGame.Config (un texte, aucun programme) et une
# publication plus ancienne. Sans -GitHub : ni gh ni reseau ; -Depot donne, pour ne rien lire dans outil\gh.
$racineF = Join-Path $dossier 'racine-autres-pc'
New-Item -ItemType Directory -Force (Join-Path $racineF 'jeu') | Out-Null
New-Item -ItemType Directory -Force (Join-Path $racineF 'maj-hnh\publications\HNH-2026.12.01.1') | Out-Null
New-Item -ItemType Directory -Force (Join-Path $racineF 'maj-hnh\publications-github\HNH-2026.12.02.1') | Out-Null
[IO.File]::WriteAllText((Join-Path $racineF 'jeu\MicrosoftGame.Config'), "<Game>essai de publier.ps1</Game>`n", $utf8)
# (Les dossiers par leur nom seulement : NTFS met a jour en retard la date d'un dossier vue par son parent.)
$etatF = { @(Get-ChildItem -LiteralPath $racineF -Recurse | ForEach-Object { $_.FullName + '|' + $(if ($_.PSIsContainer) { 'd' } else { [string]$_.Length + '|' + $_.LastWriteTimeUtc.Ticks }) }) -join "`n" }
$avantF = & $etatF
$r = Publier 'F-autres-pc-simuler' @('-Version', '1.5.1', '-AutresPC', '-Simuler', '-Racine', $racineF, '-Depot', 'essai/hnh-essai')
$ligne5 = [string](@($r.Texte -split "`r?`n" | Where-Object { $_ -match '5\. Publication du build \(seulement avec -GitHub : ici, rien\)' }) | Select-Object -First 1)
$jeuF = Join-Path $racineF 'jeu'
$jourF = Get-Date -Format 'yyyy.MM.dd'
Verif ($r.Code -eq 0 -and $r.Texte -match 'SIMULATION' -and $r.Texte -match "-AutresPC n'a plus d'effet \(decision I" -and $ligne5 -ne '') 'F. -AutresPC -Simuler : rend 0 ; -AutresPC sans effet, le message le dit (decision I) ; l etape 5 dit seulement avec -GitHub'
Verif ($ligne5.Contains('"<rapport>\HNH Launcher.exe" --preparer-setup <temp> --vodka ') -and $ligne5.Contains(' --exe-launcher "<rapport>\HNH Launcher.exe" ') -and $ligne5.Contains(' --version HNH-' + $jourF + '.1 --cle-windows --sans-zip ') -and $ligne5.Contains(' --resultat <rapport>\publication.txt --precedente HNH-2026.12.02.1 --jeu ' + $jeuF + ',') -and $ligne5.Contains('copie dans ' + (Join-Path $racineF ('maj-hnh\publications-github\HNH-' + $jourF + '.1')) + ' (jamais servie')) ('F. le plan montre la commande de la publication : --exe-launcher, --precedente (cherchee dans les deux dossiers) et --jeu compris, rangee dans maj-hnh\publications-github (' + $ligne5.Trim() + ')')
Verif ((& $etatF) -eq $avantF) 'F. rien d ecrit dans la racine d essai'

# 1. Premier passage : main part, le tag est refuse.
[IO.File]::WriteAllText((Join-Path $nu 'refuser-tag'), 'une fois', $utf8)
$r = Publier '1-tag-refuse' (@('-Version', '1.5.1') + $communs)
$s1 = Ref $nu 'refs/heads/main'
Verif ($r.Code -eq 1 -and $r.Texte -match 'git push du tag v1\.5\.1 refuse') '1. tag refuse : publier.ps1 rend 1, message clair'
Verif ($r.Texte -match 'Pour reprendre : la meme commande') '1. il dit comment reprendre'
Verif ($r.Texte -match 'identifiants : gh les donne a git \(compte compte-essai\)') '1. identifiants de gh verifies avant tout envoi'
Verif ($r.Texte -match 'To file:///') '1. les lignes de git sur stderr ("To file:///...") n arretent pas le script (B1)'
Verif ($s1 -and $s1 -ne $r0 -and (Premier --git-dir $nu rev-parse "$s1^") -eq $r0 -and (Premier --git-dir $nu log -1 --format=%s $s1) -eq 'HNH Launcher 1.5.1') '1. main : l instantane "HNH Launcher 1.5.1", parent le README'
Verif ((Ref $nu 'refs/tags/v1.5.1') -eq '' -and $null -eq (Release 'v1.5.1') -and -not (Test-Path -LiteralPath (Join-Path $nu 'refuser-tag'))) '1. ni tag ni release'
Verif ((Ref (Join-Path $clone '.git') 'refs/hnh/publie') -eq '') '1. refs/hnh/publie absent'
Verif ($r.Texte -match '4 bis\. mots interdits \(controle-noms\.py\) : code 0 ; VERDICT : PROPRE') '1. mots interdits relus avant tout envoi (instantane avec son historique, exe, notes) : rien'

# 2. Reprise, la release echoue (gh rend une erreur, rien de cree).
[IO.File]::WriteAllText((Join-Path $etat 'echec-create'), 'une fois', $utf8)
$r = Publier '2-release-ratee' (@('-Version', '1.5.1') + $communs)
Verif ($r.Code -eq 1 -and $r.Texte -match 'gh release create a echoue') '2. release ratee : publier.ps1 rend 1, message clair'
Verif ($r.Texte -match "6a\. main : l'instantane de v1\.5\.1 y est deja") '2. main deja la : rien a pousser'
Verif ((Ref $nu 'refs/heads/main') -eq $s1 -and (Compte-Main) -eq 2) '2. aucun second commit sur main'
Verif ((Ref $nu 'refs/tags/v1.5.1') -eq $s1) '2. le tag v1.5.1 designe l instantane'
Verif ($null -eq (Release 'v1.5.1') -and @(Trace | Where-Object { $_ -like 'release | create | v1.5.1 |*' }).Count -eq 1) '2. un seul essai de release, rien de cree'

# 3. Reprise, l'exe est modifie entre l'audit et l'envoi (m1).
$creates = @(Trace | Where-Object { $_ -like 'release | create |*' }).Count
[IO.File]::WriteAllText((Join-Path $etat 'alterer-exe'), 'une fois', $utf8)
$r = Publier '3-exe-modifie' (@('-Version', '1.5.1') + $communs)
Verif ($r.Code -eq 1 -and $r.Texte -match "l'exe audite a change \(juste avant gh release create\)") '3. exe modifie apres l audit : arret avant l envoi (m1)'
Verif (@(Trace | Where-Object { $_ -like 'release | create |*' }).Count -eq $creates -and $null -eq (Release 'v1.5.1')) '3. rien d envoye'
Verif ($r.Texte -match '6b\. tag v1\.5\.1 : deja sur GitHub') '3. tag deja la : rien a pousser'

# 4. Reprise, la release reste en brouillon sans fichier (un arret pendant l'envoi).
[IO.File]::WriteAllText((Join-Path $etat 'brouillon-sans-fichier'), 'une fois', $utf8)
$r = Publier '4-brouillon' (@('-Version', '1.5.1') + $communs)
$rel = Release 'v1.5.1'
Verif ($r.Code -eq 1 -and $null -ne $rel -and $rel.isDraft -and @($rel.assets).Count -eq 0) '4. release laissee en brouillon sans fichier : publier.ps1 rend 1'

# 5. Reprise jusqu'au bout.
$r = Publier '5-reprise' (@('-Version', '1.5.1') + $communs)
$rel = Release 'v1.5.1'
$rapport = Dernier-Rapport '1.5.1'
$copie = if ($rapport) { Join-Path $rapport.FullName 'HNH Launcher.exe' } else { '' }
$noteSha = if ($rapport -and (Test-Path -LiteralPath (Join-Path $rapport.FullName 'publier.txt'))) { [regex]::Match([IO.File]::ReadAllText((Join-Path $rapport.FullName 'publier.txt')), 'sha256 ([0-9a-f]{64})').Groups[1].Value } else { '' }
$fichier = if ($rel) { @($rel.assets) | Where-Object { $_.name -eq 'HNH.Launcher.exe' } | Select-Object -First 1 } else { $null }
Verif ($r.Code -eq 0 -and $r.Texte -match 'Fait\. Rapport') '5. reprise : publier.ps1 rend 0'
Verif ($r.Texte -match 'HNH Launcher\.exe ajoute' -and $r.Texte -match 'publiee \(elle etait en brouillon\)') '5. la release en brouillon recoit le fichier puis est publiee'
Verif ((Ref $nu 'refs/heads/main') -eq $s1 -and (Compte-Main) -eq 2 -and (Ref $nu 'refs/tags/v1.5.1') -eq $s1) '5. main : toujours un seul commit "HNH Launcher 1.5.1" ; le tag dessus'
Verif ($null -ne $rel -and -not $rel.isDraft -and $null -ne $fichier -and $fichier.label -eq 'HNH Launcher.exe') '5. release v1.5.1 publiee avec HNH.Launcher.exe (etiquette "HNH Launcher.exe")'
$shaEnvoye = if ($fichier) { Empreinte (Join-Path $etat 'fichiers-v1.5.1\HNH.Launcher.exe') } else { 'absent' }
Verif ($null -ne $fichier -and $fichier.source -eq $copie -and $copie.StartsWith($rapports + '\') -and $shaEnvoye -eq (Empreinte $copie) -and $shaEnvoye -eq $noteSha) ('5. le fichier envoye est la copie auditee du rapport (sha256 ' + $shaEnvoye.Substring(0, [Math]::Min(12, $shaEnvoye.Length)) + '), pas sortie\ (m1)')
Verif (-not (Test-Path -LiteralPath (Join-Path $clone 'sortie'))) '5. sortie\ du clone jamais creee (m1)'
Verif ((Ref (Join-Path $clone '.git') 'refs/hnh/publie') -eq $s1) '5. refs/hnh/publie = l instantane'
$notesEnvoyees = Join-Path $etat 'notes-v1.5.1.md'
$phraseM1 = [regex]::Match([IO.File]::ReadAllText((Join-Path $clone 'src\PagesUnClic.cs'), [Text.Encoding]::UTF8), 'PhraseNouvelleVersionBuild\s*=\s*"([^"]*)"').Groups[1].Value
Verif ($phraseM1.Length -gt 40 -and (Test-Path -LiteralPath $notesEnvoyees) -and ([IO.File]::ReadAllText($notesEnvoyees, [Text.Encoding]::UTF8)).Contains($phraseM1) -and -not ([IO.File]::ReadAllText($notesEnvoyees, [Text.Encoding]::UTF8)).Contains('viendra plus tard')) '5. notes de la release : la phrase de la carte HNH build, mot pour mot (PhraseNouvelleVersionBuild de PagesUnClic.cs) ; plus de "viendra plus tard"'
Verif (@(Trace | Where-Object { $_ -like 'release | create | v1.5.1 |*' -and $_ -like '*| --verify-tag ||*' }).Count -ge 1) '5. gh release create avec --verify-tag'
# P2 (revue 68) : la marche "Nouvelle version", les memes gestes mot pour mot aux 4 endroits ou on la lit sur un autre PC.
function Etapes-Numerotees([string]$texte) {
    $l = New-Object System.Collections.Generic.List[string]
    $dans = $false
    foreach ($ligne in ($texte -split "`r?`n")) {
        # (1.6.1) Le README de outil\gh les range sous "## Les mises a jour" depuis le 13 dec. (le titre seul a change).
        if ($ligne -match '^#+ .*(ouvelle version|es mises . jour)') { $dans = $true; continue }
        if ($dans -and $ligne -match '^#') { break }
        if ($dans -and $ligne -match '^\d+\. (.+)$') { $l.Add(($Matches[1] -replace '\*\*', '').Trim()) }
    }
    return ,$l.ToArray()
}
$u8 = [Text.Encoding]::UTF8
$readmeDepot = 'C:\GTA6-PC\outil\gh\README-depot.md'
$cs = [IO.File]::ReadAllText((Join-Path $clone 'src\PagesUnClic.cs'), $u8)
$etapesCs = @([regex]::Matches([regex]::Match($cs, '(?s)EtapesNouvelleVersion\s*=\s*\{(.*?)\};').Groups[1].Value, '"([^"]*)"') | ForEach-Object { $_.Groups[1].Value })
$html = [IO.File]::ReadAllText((Join-Path $clone 'ressources\LISEZMOI.html'), $u8)
$ol = [regex]::Match($html, '(?s)<h2>5\. Une nouvelle version du launcher</h2>.*?<ol>(.*?)</ol>').Groups[1].Value
$etapesHtml = @([regex]::Matches($ol, '(?s)<li>(.*?)</li>') | ForEach-Object { ($_.Groups[1].Value -replace '<[^>]+>', '').Trim() })
$etapesNotes = Etapes-Numerotees ([IO.File]::ReadAllText((Join-Path $clone 'ressources\notes-release.md'), $u8))
$etapesReadme = Etapes-Numerotees ([IO.File]::ReadAllText($readmeDepot, $u8))
$memes = $etapesCs.Count -eq 7
foreach ($autre in @(, $etapesHtml) + @(, $etapesNotes) + @(, $etapesReadme)) {
    if (@($autre).Count -ne $etapesCs.Count) { $memes = $false; continue }
    for ($i = 0; $i -lt $etapesCs.Count; $i++) { if ([string]$autre[$i] -cne [string]$etapesCs[$i]) { $memes = $false } }
}
Verif $memes ('P2. la marche Nouvelle version : les memes gestes, mot pour mot, dans PagesUnClic.cs, LISEZMOI.html, notes-release.md et README-depot.md (' + $etapesCs.Count + ' / ' + @($etapesHtml).Count + ' / ' + @($etapesNotes).Count + ' / ' + @($etapesReadme).Count + ')')
# P5 (revue 68) : LICENSE (le texte de VODKA, a l'octet pres) et README.md (celui de outil\gh) dans l'instantane.
$blobLicence = Premier -C $clone rev-parse 'refs/hnh/instantane/v1.5.1:LICENSE'
$blobLicenceVodka = Premier hash-object --no-filters 'C:\GTA6-PC\references-copie\vodka-0.6.3\VODKA\LICENSE'
$blobReadme = Premier -C $clone rev-parse 'refs/hnh/instantane/v1.5.1:README.md'
$blobReadmeDepot = Premier hash-object --no-filters $readmeDepot
Verif ($blobLicence -ne '' -and $blobLicence -eq $blobLicenceVodka) ('P5. l instantane porte LICENSE, le texte de VODKA a l octet pres (blob ' + $blobLicence + ')')
Verif ($blobReadme -ne '' -and $blobReadme -eq $blobReadmeDepot) ('P5. l instantane porte README.md, celui de outil\gh\README-depot.md (blob ' + $blobReadme + ')')
$shas = @(Get-ChildItem -LiteralPath $rapports -Directory | Where-Object { $_.Name -like 'v1.5.1-*' } | ForEach-Object { $j = Join-Path $_.FullName 'publier.txt'; if (Test-Path -LiteralPath $j) { [regex]::Match([IO.File]::ReadAllText($j), 'sha256 ([0-9a-f]{64})').Groups[1].Value } } | Where-Object { $_ } | Select-Object -Unique)
Ecrire ('   (empreintes de l exe compile aux passages 1 a 5 : ' + $shas.Count + ' differente(s) : ' + (($shas | ForEach-Object { $_.Substring(0, 12) }) -join ', ') + ')')

# 6. Relance, tout est fait (refs/hnh/publie efface pour voir qu'il revient).
G -C $clone update-ref -d refs/hnh/publie | Out-Null
$avant6 = (Trace).Count
$r = Publier '6-deja-fait' (@('-Version', '1.5.1') + $communs)
$nouveaux = @(Trace | Select-Object -Skip $avant6)
Verif ($r.Code -eq 0 -and $r.Texte -match '6c\. release v1\.5\.1 : deja sur GitHub') '6. tout fait : publier.ps1 rend 0 et le dit'
Verif (@($nouveaux | Where-Object { $_ -match '^release \| (create|upload|edit) ' }).Count -eq 0 -and (Ref $nu 'refs/heads/main') -eq $s1 -and (Compte-Main) -eq 2) '6. rien de refait (ni commit, ni release, ni fichier)'
Verif ((Ref (Join-Path $clone '.git') 'refs/hnh/publie') -eq $s1) '6. refs/hnh/publie revient'

# 7. Meme version, autre contenu : refusee.
Add-Content -LiteralPath (Join-Path $clone 'FORMAT.md') -Value '(essai : une ligne de plus)' -Encoding UTF8
G -C $clone @ident commit --quiet -a -m 'essai : un autre contenu' | Out-Null
$r = Publier '7-autre-contenu' (@('-Version', '1.5.1') + $communs)
Verif ($r.Code -eq 1 -and $r.Texte -match 'avec un autre contenu') '7. meme version, autre contenu : refusee'
Verif ((Ref $nu 'refs/heads/main') -eq $s1 -and (Compte-Main) -eq 2) '7. main ne bouge pas'

# 8. La version suivante, d'un trait.
$r = Publier '8-version-suivante' (@('-Version', '1.5.2') + $communs)
$s2 = Ref $nu 'refs/heads/main'
$rel2 = Release 'v1.5.2'
Verif ($r.Code -eq 0 -and $s2 -and $s2 -ne $s1 -and (Premier --git-dir $nu rev-parse "$s2^") -eq $s1 -and (Compte-Main) -eq 3) '8. v1.5.2 : un commit de plus sur main, parent l instantane 1.5.1 (sans forcer)'
Verif ((Ref $nu 'refs/tags/v1.5.2') -eq $s2 -and $null -ne $rel2 -and -not $rel2.isDraft -and @($rel2.assets).Count -eq 1 -and $null -ne (Release 'v1.5.1')) '8. tag et release v1.5.2 ; la release v1.5.1 reste'
Verif ((Ref (Join-Path $clone '.git') 'refs/hnh/publie') -eq $s2) '8. refs/hnh/publie = l instantane 1.5.2'

# 9. Un mot interdit dans le code (tache 95) : refuse avant tout envoi. (Le mot est fait de codes de caracteres :
# ce script part avec le code.)
$mot = 'L' + [char]0x75 + 'cas'
[IO.File]::WriteAllText((Join-Path $clone 'essai-mot.txt'), ('Le PC de ' + $mot + "`n"), $utf8)
G -C $clone add essai-mot.txt | Out-Null
G -C $clone @ident commit --quiet -m 'essai : un mot interdit' | Out-Null
$r = Publier '9-mot-interdit' (@('-Version', '1.5.3') + $communs)
Verif ($r.Code -eq 1 -and $r.Texte -match 'mots interdits dans ce qui part' -and $r.Texte -match 'TROUVE essai-mot\.txt : 1 fois') '9. un mot interdit dans le code : refuse, le fichier est nomme'
Verif ((Ref $nu 'refs/heads/main') -eq $s2 -and (Compte-Main) -eq 3 -and (Ref $nu 'refs/tags/v1.5.3') -eq '' -and $null -eq (Release 'v1.5.3')) '9. rien d envoye : ni commit sur main, ni tag, ni release'
G -C $clone reset --quiet --hard HEAD~1 | Out-Null

# 10. Un mot interdit cache dans l'historique de main sur GitHub (S6) : un README piege sur l'instantane 1.5.2, puis
# le meme arbre que l'instantane (README propre). L'instantane suivant aurait ce commit pour parent : relu avec son
# historique, il est refuse avant tout envoi.
$piege = Join-Path $dossier 'README-piege.md'
[IO.File]::WriteAllText($piege, ('Le depot de ' + $mot + "`n"), $utf8)
$blobPiege = Premier --git-dir $nu hash-object -w $piege
$env:GIT_INDEX_FILE = Join-Path $dossier 'index-piege'
G --git-dir $nu read-tree $s2 | Out-Null
G --git-dir $nu update-index --add --cacheinfo "100644,$blobPiege,README.md" | Out-Null
$arbrePiege = Premier --git-dir $nu write-tree
Remove-Item Env:GIT_INDEX_FILE -ErrorAction SilentlyContinue
$cPiege = Premier --git-dir $nu @ident commit-tree $arbrePiege -p $s2 -m 'README'
$cPropre = Premier --git-dir $nu @ident commit-tree (Premier --git-dir $nu rev-parse ($s2 + '^{tree}')) -p $cPiege -m 'README'
if (-not $cPiege -or -not $cPropre) { Fatal 'cas 10 : commits du README piege' }
G --git-dir $nu update-ref refs/heads/main $cPropre | Out-Null
$r = Publier '10-historique-piege' (@('-Version', '1.5.4') + $communs)
Verif ($r.Code -eq 1 -and $r.Texte -match 'TROUVE README\.md \(historique\)') '10. un mot interdit dans l historique de main sur GitHub (README piege puis remis) : refuse, le fichier est nomme'
Verif ((Ref $nu 'refs/heads/main') -eq $cPropre -and (Ref $nu 'refs/tags/v1.5.4') -eq '' -and $null -eq (Release 'v1.5.4')) '10. rien d envoye : main ne bouge pas, ni tag ni release'
G --git-dir $nu update-ref refs/heads/main $s2 | Out-Null

# 11. Le controle des publications (controle-noms.py --paquet, S6) et l'exception du nom du compte (M1).
function Noms([string[]]$a) {
    $ErrorActionPreference = 'Continue'
    $global:LASTEXITCODE = 9999
    $o = @(& py -3 -I -X utf8 -B (Join-Path $clone 'controle-noms.py') @a 2>&1 | ForEach-Object { [string]$_ })
    return [pscustomobject]@{ Code = $LASTEXITCODE; Texte = ($o -join "`n") }
}
function Sha-Octets([byte[]]$b) { return -join ([Security.Cryptography.SHA256]::Create().ComputeHash($b) | ForEach-Object { $_.ToString('x2') }) }
$pub = Join-Path $dossier 'publication-essai\HNH-2026.12.13.9'
New-Item -ItemType Directory -Force $pub | Out-Null
$propre = $utf8.GetBytes("Notes du build.`n")
$shaPropre = Sha-Octets $propre
[IO.File]::WriteAllBytes((Join-Path $pub $shaPropre), $propre)
$manif = '{"format": 1, "version": "HNH-2026.12.13.9", "fichiers": [{"chemin": "outil/notes.txt", "taille": ' + $propre.Length + ', "sha256": "' + $shaPropre + '", "classe": "a-nous"}]}'
[IO.File]::WriteAllText((Join-Path $pub 'hnh-publication.json'), $manif, $utf8)
$r = Noms @('--paquet', (Split-Path -Parent $pub))
Verif ($r.Code -eq 0 -and $r.Texte -match 'VERDICT : PROPRE') ('11. une publication d essai propre passe (code ' + $r.Code + ')')
$sale = $utf8.GetBytes('Le PC de ' + $mot + ".`n")
$shaSale = Sha-Octets $sale
[IO.File]::WriteAllBytes((Join-Path $pub $shaSale), $sale)
$manif = $manif.Replace(']}', ', {"chemin": "outil/lisez-moi.txt", "taille": ' + $sale.Length + ', "sha256": "' + $shaSale + '", "classe": "a-nous"}]}')
[IO.File]::WriteAllText((Join-Path $pub 'hnh-publication.json'), $manif, $utf8)
$r = Noms @('--paquet', (Split-Path -Parent $pub))
Verif ($r.Code -eq 1 -and $r.Texte -match ('TROUVE [^\r\n]*' + $shaSale.Substring(0, 12) + '[^\r\n]*\(outil/lisez-moi\.txt\)')) ('11. un mot dans un contenu nomme par son empreinte est trouve, sous son nom publie (code ' + $r.Code + ')')
$adresse = Join-Path $dossier 'adresse-compte.txt'
[IO.File]::WriteAllText($adresse, ('https://github.com/' + $mot + 'Compte/hnh-build et ' + $mot + 'Compte/hnh-build' + "`n"), $utf8)
$r = Noms @('--texte', $adresse, '--compte', ($mot + 'Compte'))
Verif ($r.Code -eq 0 -and $r.Texte -match 'compte connu') ('11. M1 : le nom exact du compte, dans une adresse du depot, est permis (code ' + $r.Code + ')')
$r = Noms @('--texte', $adresse, '--compte', 'autre-compte')
Verif ($r.Code -eq 1) ('11. M1 : un autre compte connu : l adresse est lue (code ' + $r.Code + ')')
$r = Noms @('--texte', $adresse, '--compte=')
Verif ($r.Code -eq 1 -and $r.Texte -match 'aucun compte connu') ('11. M1 : aucun compte connu : rien n est ignore (code ' + $r.Code + ')')
$motCompte = 'fr' + 'eres'
$autre = Join-Path $dossier 'adresse-autre-mot.txt'
[IO.File]::WriteAllText($autre, ('https://github.com/' + $motCompte + '/hnh-build et ' + $motCompte + '/hnh-build' + "`n"), $utf8)
$r = Noms @('--texte', $autre, '--compte', ($mot + 'Compte'))
Verif ($r.Code -eq 1) ('11. M1 : un mot interdit a la place du compte est trouve (code ' + $r.Code + ')')
$r = Noms @('--texte', $adresse, '--compte', 'nom invalide/x')
Verif ($r.Code -eq 2) ('11. M1 : un nom de compte illisible arrete le controle (code ' + $r.Code + ')')

# 12. La release de la 1.6.0 (T3) : une publication d'essai (le vrai exe compile par publier.ps1, des textes ; la
# signature n'est pas verifiee par publier.ps1 : la publication vient de --preparer-setup et de la cle de Windows).
# 12a d'abord, refusee faute de manifeste : elle donne l'exe de cette version (la compilation est deterministe).
function Ecrire-Publication([string]$dir, [string]$version, [string]$precedente, [object[]]$entrees) {
    New-Item -ItemType Directory -Force $dir | Out-Null
    $fs = @()
    foreach ($e in $entrees) {
        $sha = Sha-Octets $e[1]
        [IO.File]::WriteAllBytes((Join-Path $dir $sha), $e[1])
        $o = [ordered]@{ chemin = $e[0]; taille = $e[1].Length; sha256 = $sha; classe = 'a-nous' }
        if ($e[2] -ne 'depot') { $o['source'] = $e[2] }
        $fs += [pscustomobject]$o
    }
    $m = [ordered]@{ format = 1; produit = 'HNH build'; version = $version; precedente = $precedente; fichiers = $fs }
    [IO.File]::WriteAllText((Join-Path $dir 'hnh-publication.json'), ($m | ConvertTo-Json -Depth 5), $utf8)
    [IO.File]::WriteAllBytes((Join-Path $dir 'hnh-publication.sig'), [byte[]](1..72))
}
$pubs12 = Join-Path $dossier 'publications-1.6.0'
$vide12 = Join-Path $pubs12 'vide'
New-Item -ItemType Directory -Force $vide12 | Out-Null
$r = Publier '12a-sans-manifeste' (@('-Version', '1.6.0', '-Publication', $vide12) + $communs)
Verif ($r.Code -eq 1 -and $r.Texte -match 'pas de publication \(hnh-publication\.json\)' -and (Ref $nu 'refs/tags/v1.6.0') -eq '' -and $null -eq (Release 'v1.6.0') -and (Ref $nu 'refs/heads/main') -eq $s2) '12a. -Publication sans manifeste : refusee, rien d envoye'
$rap12 = @(Get-ChildItem -LiteralPath $rapports -Directory | Where-Object { $_.Name -like 'v1.6.0-*' } | Sort-Object Name | Select-Object -Last 1)
$exe12 = if ($rap12.Count) { Join-Path $rap12[0].FullName 'HNH Launcher.exe' } else { '' }
if (-not $exe12 -or -not (Test-Path -LiteralPath $exe12)) { Fatal 'cas 12 : pas d exe 1.6.0 dans les rapports' }
$octetsExe = [IO.File]::ReadAllBytes($exe12)
$shaExe12 = Sha-Octets $octetsExe
$notes12 = $utf8.GetBytes("Notes du build 1.6.0.`n")
$partageA = $utf8.GetBytes("rendu tire du jeu (essai), version A`n")
$partageB = $utf8.GetBytes("rendu tire du jeu (essai), version B`n")
$officiel = $utf8.GetBytes("runtime de tiers (essai)`n")
$p19 = Join-Path $pubs12 'HNH-2026.12.13.19'
$p20mauvaise = Join-Path $pubs12 'mauvaise\HNH-2026.12.13.20'
$p20 = Join-Path $pubs12 'HNH-2026.12.13.20'
Ecrire-Publication $p19 'HNH-2026.12.13.19' $null @(@('outil/vodka/VODKA/notes.txt', $utf8.GetBytes("Notes d avant.`n"), 'depot'), @('outil/vodka/VODKA/shader-replace/rendu.txt', $partageA, 'partage'))
Ecrire-Publication $p20mauvaise 'HNH-2026.12.13.20' 'HNH-2026.12.13.19' @(@('HNH Launcher.exe', $octetsExe, 'depot'), @('outil/vodka/VODKA/notes.txt', $notes12, 'depot'), @('outil/vodka/VODKA/shader-replace/rendu.txt', $partageB, 'partage'))
# (La precedente de la mauvaise est cherchee a cote d'elle, puis dans les publications rangees : la, dans pubs12.)
Copy-Item -LiteralPath $p19 -Destination (Join-Path $pubs12 'mauvaise\HNH-2026.12.13.19') -Recurse -Force
Ecrire-Publication $p20 'HNH-2026.12.13.20' 'HNH-2026.12.13.19' @(@('HNH Launcher.exe', $octetsExe, 'depot'), @('outil/vodka/VODKA/notes.txt', $notes12, 'depot'), @('outil/vodka/VODKA/shader-replace/rendu.txt', $partageA, 'partage'), @('outil/vodka/VODKA/officiel.txt', $officiel, 'officiel'))
# (1.7.1, B1 : 5 ter lit la derniere release de GitHub ; ici, celle de la precedente HNH-2026.12.13.19.)
Nouvelle-Release 'build-HNH-2026.12.13.19' (Join-Path $p19 'hnh-publication.json') $true
$r = Publier '12b-partage-change' (@('-Version', '1.6.0', '-Publication', $p20mauvaise) + $communs)
Verif ($r.Code -eq 1 -and $r.Texte.Contains('un fichier tire du jeu a change : il faut le correctif (plan H2)') -and $r.Texte -match 'shader-replace/rendu\.txt \(autre contenu\)') '12b. un fichier "partage" change depuis la publication precedente : refuse avec le message du plan H2, le fichier est nomme'
Verif ((Ref $nu 'refs/tags/v1.6.0') -eq '' -and $null -eq (Release 'v1.6.0') -and (Ref $nu 'refs/heads/main') -eq $s2) '12b. rien d envoye : ni tag, ni release, main ne bouge pas'
# 12b2. (1.6.1, controle qualite de la 1.6.0, O3) Un contenu modifie entre l'audit et l'envoi : relu par son SHA-256 juste
# avant son envoi, arret, la release reste en brouillon. Puis le contenu est remis et la release d'essai oubliee (12c repart de zero).
$cible12 = Join-Path $p20 (Sha-Octets $notes12)
$creates12 = @(Trace | Where-Object { $_ -like 'release | create | v1.6.0 |*' -and $_ -like '*| --draft ||*' -and $_ -like '*| --verify-tag |*' }).Count
[IO.File]::WriteAllText((Join-Path $etat 'alterer-fichier'), $cible12, $utf8)
$r = Publier '12b2-contenu-modifie' (@('-Version', '1.6.0', '-Publication', $p20) + $communs)
$rel12 = Release 'v1.6.0'
Verif ($r.Code -eq 1 -and $r.Texte -match "a change depuis l'audit" -and $r.Texte -match 'reste en brouillon' -and $null -ne $rel12 -and $rel12.isDraft -and @(@($rel12.assets) | Where-Object { $_.name -eq (Sha-Octets $notes12) }).Count -eq 0) ('12b2. un contenu modifie entre l audit et l envoi : arret avant son envoi, release en brouillon sans lui (O3) : code ' + $r.Code)
[IO.File]::WriteAllBytes($cible12, $notes12)
Remove-Item -LiteralPath (Join-Path $etat 'release-v1.6.0.json') -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $etat 'ordre-v1.6.0.txt') -Force -ErrorAction SilentlyContinue
[IO.File]::WriteAllText((Join-Path $etat 'echec-upload-apres'), '2')
$r = Publier '12c-envoi-coupe' (@('-Version', '1.6.0', '-Publication', $p20) + $communs)
$rel12 = Release 'v1.6.0'
Verif ($r.Code -eq 1 -and $r.Texte -match 'reste en brouillon' -and $null -ne $rel12 -and $rel12.isDraft -and @($rel12.assets).Count -eq 2) ('12c. un envoi coupe : arret, la release reste en brouillon avec les 2 fichiers deja envoyes (' + $(if ($rel12) { @($rel12.assets).Count } else { 'pas de release' }) + ')')
Verif (@(Trace | Where-Object { $_ -like 'release | create | v1.6.0 |*' -and $_ -like '*| --draft ||*' -and $_ -like '*| --verify-tag |*' }).Count -eq $creates12 + 2) '12c. gh release create --draft --verify-tag, sans fichier'
$avant12 = @(Trace | Where-Object { $_ -like 'release | upload | v1.6.0 |*' }).Count
$r = Publier '12d-reprise' (@('-Version', '1.6.0', '-Publication', $p20) + $communs)
$rel12 = Release 'v1.6.0'
$noms12 = @()
if ($rel12) { $noms12 = @(@($rel12.assets) | ForEach-Object { [string]$_.name } | Sort-Object) }
$attendus12 = @($shaExe12, (Sha-Octets $notes12), 'HNH.Launcher.exe', 'hnh-publication.sig', 'hnh-publication.json' | Sort-Object)
Verif ($r.Code -eq 0 -and $null -ne $rel12 -and -not $rel12.isDraft -and (($noms12 -join ',') -eq ($attendus12 -join ','))) ('12d. reprise : release v1.6.0 publiee avec les contenus "depot" nommes par leur SHA-256, HNH.Launcher.exe, la signature et le manifeste (' + ($noms12 -join ', ') + ')')
Verif ($noms12 -notcontains (Sha-Octets $partageA) -and $noms12 -notcontains (Sha-Octets $officiel)) '12d. ni le fichier "partage" ni le runtime "officiel" sur GitHub'
$lanceur12 = @(if ($rel12) { @($rel12.assets) | Where-Object { $_.name -eq 'HNH.Launcher.exe' } }) | Select-Object -First 1
$contenu12 = @(if ($rel12) { @($rel12.assets) | Where-Object { $_.name -eq $shaExe12 } }) | Select-Object -First 1
Verif ($null -ne $lanceur12 -and $lanceur12.label -eq 'HNH Launcher.exe' -and $lanceur12.sha256 -eq $shaExe12 -and $null -ne $contenu12 -and $contenu12.sha256 -eq $shaExe12) '12d. HNH.Launcher.exe (etiquette "HNH Launcher.exe") et son contenu nomme par son SHA-256 : l exe compile, au meme SHA-256'
$envois12 = @(Trace | Where-Object { $_ -like 'release | upload | v1.6.0 |*' }).Count - $avant12
$fOrdre12 = Join-Path $etat 'ordre-v1.6.0.txt'
$ordre12 = @()
if (Test-Path -LiteralPath $fOrdre12) { $ordre12 = @(Get-Content -LiteralPath $fOrdre12 -Encoding UTF8) }
Verif ($envois12 -eq 3 -and $ordre12.Count -ge 2 -and $ordre12[-1] -eq 'PUBLIEE' -and $ordre12[-2] -eq 'hnh-publication.json') ('12d. la reprise n envoie que les 3 fichiers qui manquent ; le manifeste en dernier, puis la release est publiee (' + ($ordre12 -join ' > ') + ')')
Verif ((Ref $nu 'refs/tags/v1.6.0') -ne '' -and (Ref $nu 'refs/heads/main') -eq (Ref $nu 'refs/tags/v1.6.0') -and (Ref (Join-Path $clone '.git') 'refs/hnh/publie') -eq (Ref $nu 'refs/heads/main')) '12d. main et le tag v1.6.0 sur l instantane ; refs/hnh/publie a jour'

Verif ($r.Code -eq 0 -and $r.Texte -match '5 ter\. ordre : la derniere release de GitHub \(build-HNH-2026\.12\.13\.19\) porte la precedente HNH-2026\.12\.13\.19' -and $r.Texte -match '6d\. la derniere release de GitHub est v1\.6\.0' -and (Derniere-Release) -eq 'v1.6.0' -and $r.Texte -match "6e\. essai : rien n'est range dans la vraie racine") '12d. (1.7.1, B1) avant l envoi, la derniere release porte la precedente ; apres, v1.6.0 est la derniere (relue) ; rien de range dans la vraie racine'

# 13. (1.7.1, revue de la 1.7.1, B1) L'ordre des publications. Une publication du launcher 1.6.1 (HNH-2026.12.13.21),
# dont la precedente HNH-2026.12.13.20 est celle de v1.6.0, la derniere release ; une racine d'essai (-Racine) dont
# maj-hnh\publications-github porte HNH-2026.12.13.20.
$racine13 = Join-Path $dossier 'racine-13'
$pg13 = Join-Path $racine13 'maj-hnh\publications-github'
New-Item -ItemType Directory -Force $pg13 | Out-Null
Copy-Item -LiteralPath $p20 -Destination (Join-Path $pg13 'HNH-2026.12.13.20') -Recurse
$communs13 = $communs + @('-Racine', $racine13)
# 13a. L'exe de la 1.6.1 (refuse faute de manifeste, comme 12a : la compilation est deterministe).
$vide13 = Join-Path $dossier 'publications-1.6.1\vide'
New-Item -ItemType Directory -Force $vide13 | Out-Null
$r = Publier '13a-exe-1.6.1' (@('-Version', '1.6.1', '-Publication', $vide13) + $communs13)
$rap13 = Dernier-Rapport '1.6.1'
$exe13 = if ($rap13) { Join-Path $rap13.FullName 'HNH Launcher.exe' } else { '' }
if (-not $exe13 -or -not (Test-Path -LiteralPath $exe13)) { Fatal 'cas 13 : pas d exe 1.6.1 dans les rapports' }
$octets13 = [IO.File]::ReadAllBytes($exe13)
$p21 = Join-Path $dossier 'publications-1.6.1\HNH-2026.12.13.21'
Ecrire-Publication $p21 'HNH-2026.12.13.21' 'HNH-2026.12.13.20' @(@('HNH Launcher.exe', $octets13, 'depot'), @('outil/vodka/VODKA/notes.txt', $notes12, 'depot'), @('outil/vodka/VODKA/shader-replace/rendu.txt', $partageA, 'partage'))
$b21 = Join-Path $dossier 'build-seul\HNH-2026.12.13.21'
Ecrire-Publication $b21 'HNH-2026.12.13.21' 'HNH-2026.12.13.20' @(@('HNH Launcher.exe', $octetsExe, 'depot'), @('outil/vodka/VODKA/notes.txt', $utf8.GetBytes("Notes du build seul.`n"), 'depot'), @('outil/vodka/VODKA/shader-replace/rendu.txt', $partageA, 'partage'))
$b141 = Join-Path $dossier 'build-seul\HNH-2026.12.14.1'
Ecrire-Publication $b141 'HNH-2026.12.14.1' 'HNH-2026.12.13.20' @(@('HNH Launcher.exe', $octetsExe, 'depot'), @('outil/vodka/VODKA/notes.txt', $utf8.GetBytes("Notes d un autre jour.`n"), 'depot'), @('outil/vodka/VODKA/shader-replace/rendu.txt', $partageA, 'partage'))
$main13 = Ref $nu 'refs/heads/main'
function Rien-Envoye13 { return ((Ref $nu 'refs/tags/v1.6.1') -eq '' -and $null -eq (Release 'v1.6.1') -and (Ref $nu 'refs/heads/main') -eq $main13) }
Verif ((Derniere-Release) -eq 'v1.6.0' -and $r.Code -eq 1) ('13. depart : v1.6.0 (HNH-2026.12.13.20) est la derniere release ; 13a refuse faute de manifeste (' + $r.Code + ')')
# 13b. Le mauvais ordre, le meme jour : la mise a jour du build seul du meme nom est passee avant (release et tag).
Nouvelle-Release 'build-HNH-2026.12.13.21' (Join-Path $b21 'hnh-publication.json') $true
G --git-dir $nu tag 'build-HNH-2026.12.13.21' $main13 | Out-Null
$r = Publier '13b-build-seul-avant' (@('-Version', '1.6.1', '-Publication', $p21) + $communs13)
Verif ($r.Code -eq 1 -and $r.Texte -match 'la release build-HNH-2026\.12\.13\.21 existe deja sur GitHub' -and $r.Texte -match "rien n'est envoye" -and (Rien-Envoye13)) ('13b. le build seul du meme nom est passe avant : refuse avant tout envoi, avec un message clair (code ' + $r.Code + ')')
# 13c. Son tag seul (sans release) : refuse.
Remove-Item -LiteralPath (Join-Path $etat 'release-build-HNH-2026.12.13.21.json') -Force
Marquer-Derniere 'v1.6.0'
$r = Publier '13c-tag-seul' (@('-Version', '1.6.1', '-Publication', $p21) + $communs13)
Verif ($r.Code -eq 1 -and $r.Texte -match 'le tag build-HNH-2026\.12\.13\.21 existe deja sur GitHub' -and (Rien-Envoye13)) ('13c. le tag build-<nom> seul : refuse avant tout envoi (code ' + $r.Code + ')')
# 13d. -Simuler le voit aussi (le tag, lu sans identifiants) : ATTENTION, code 1.
$r = Publier '13d-simuler-tag' (@('-Version', '1.6.1', '-Simuler', '-Publication', $p21) + $communs13)
Verif ($r.Code -eq 1 -and $r.Texte -match 'la vraie publication refuserait : le tag build-HNH-2026\.12\.13\.21' -and (Rien-Envoye13)) ('13d. -Simuler : le tag du meme nom est vu, code 1 (' + $r.Code + ')')
G --git-dir $nu tag -d 'build-HNH-2026.12.13.21' | Out-Null
# 13e. Le mauvais ordre, un autre jour : un build seul plus recent est la derniere release.
Nouvelle-Release 'build-HNH-2026.12.14.1' (Join-Path $b141 'hnh-publication.json') $true
$r = Publier '13e-autre-derniere' (@('-Version', '1.6.1', '-Publication', $p21) + $communs13)
Verif ($r.Code -eq 1 -and $r.Texte -match "la derniere release de GitHub \(build-HNH-2026\.12\.14\.1, publication HNH-2026\.12\.14\.1\) n'est pas la precedente HNH-2026\.12\.13\.20" -and (Rien-Envoye13)) ('13e. une autre derniere release : refuse avant tout envoi (code ' + $r.Code + ')')
Remove-Item -LiteralPath (Join-Path $etat 'release-build-HNH-2026.12.14.1.json') -Force
Marquer-Derniere 'v1.6.0'
# 13f. Une autre publication de ce nom deja rangee sur ce PC : refuse ; -Simuler le dit.
Copy-Item -LiteralPath $b21 -Destination (Join-Path $pg13 'HNH-2026.12.13.21') -Recurse
$r = Publier '13f-rangee-autre' (@('-Version', '1.6.1', '-Publication', $p21) + $communs13)
Verif ($r.Code -eq 1 -and $r.Texte -match 'une autre publication HNH-2026\.12\.13\.21 est deja rangee' -and (Rien-Envoye13)) ('13f. une autre publication du meme nom rangee : refuse avant tout envoi (code ' + $r.Code + ')')
$r = Publier '13f-simuler' (@('-Version', '1.6.1', '-Simuler', '-Publication', $p21) + $communs13)
Verif ($r.Code -eq 1 -and $r.Texte -match 'la vraie publication refuserait \(une autre publication HNH-2026\.12\.13\.21 est rangee') ('13f. -Simuler le dit, code 1 (' + $r.Code + ')')
Remove-Item -LiteralPath (Join-Path $pg13 'HNH-2026.12.13.21') -Recurse -Force
# 13g. Le bon ordre : -Simuler rend 0 ; puis la publication part, publiee, derniere, rangee.
$r = Publier '13g-simuler' (@('-Version', '1.6.1', '-Simuler', '-Publication', $p21) + $communs13)
Verif ($r.Code -eq 0 -and $r.Texte -match '5 ter\. Avant tout envoi' -and $r.Texte -match 'aucun tag build-\*' -and (Rien-Envoye13)) ('13g. -Simuler, le bon ordre : code 0, 5 ter dit ce qui sera lu (' + $r.Code + ')')
$r = Publier '13g-bon-ordre' (@('-Version', '1.6.1', '-Publication', $p21) + $communs13)
$rel13 = Release 'v1.6.1'
$range13 = Join-Path $pg13 'HNH-2026.12.13.21\hnh-publication.json'
Verif ($r.Code -eq 0 -and $null -ne $rel13 -and -not $rel13.isDraft -and (Derniere-Release) -eq 'v1.6.1' -and $r.Texte -match '5 ter\. ordre : la derniere release de GitHub \(v1\.6\.0\) porte la precedente HNH-2026\.12\.13\.20' -and $r.Texte -match '6d\. la derniere release de GitHub est v1\.6\.1') ('13g. le bon ordre : v1.6.1 publiee avec --latest, relue comme la derniere (code ' + $r.Code + ')')
Verif (@(Trace | Where-Object { $_ -like 'release | edit | v1.6.1 |*' -and $_ -like '*| --draft=false | --latest ||*' }).Count -eq 1) '13g. gh release edit --draft=false --latest'
Verif ((Test-Path -LiteralPath $range13) -and (Empreinte $range13) -eq (Empreinte (Join-Path $p21 'hnh-publication.json')) -and $r.Texte -match '6e\. publication rangee dans') '13g. la publication est rangee dans maj-hnh\publications-github de -Racine (la precedente de la suivante)'
# 13h. La meme commande encore : la reprise, rien de plus.
$up13 = @(Trace | Where-Object { $_ -like 'release | upload | v1.6.1 |*' }).Count
$r = Publier '13h-reprise' (@('-Version', '1.6.1', '-Publication', $p21) + $communs13)
Verif ($r.Code -eq 0 -and $r.Texte -match 'porte deja la publication HNH-2026\.12\.13\.21 \(reprise\)' -and @(Trace | Where-Object { $_ -like 'release | upload | v1.6.1 |*' }).Count -eq $up13 -and (Derniere-Release) -eq 'v1.6.1' -and $r.Texte -match '6e\. publication deja rangee') ('13h. relancee : rien de plus, toujours la derniere, deja rangee (code ' + $r.Code + ')')

# 14. (14 dec.) Les chemins de ce PC (controle-chemins.py), dans une autre racine (-Racine) et une 1.6.2.
$racine14 = Join-Path $dossier 'racine-14'
New-Item -ItemType Directory -Force (Join-Path $racine14 'maj-hnh\publications-github') | Out-Null
$communs14 = $communs + @('-Racine', $racine14)
$vide14 = Join-Path $dossier 'publications-1.6.2\vide'
New-Item -ItemType Directory -Force $vide14 | Out-Null
$r = Publier '14a-exe-1.6.2' (@('-Version', '1.6.2', '-Publication', $vide14) + $communs14)
$rap14 = Dernier-Rapport '1.6.2'
$exe14 = if ($rap14) { Join-Path $rap14.FullName 'HNH Launcher.exe' } else { '' }
if (-not $exe14 -or -not (Test-Path -LiteralPath $exe14)) { Fatal 'cas 14 : pas d exe 1.6.2 dans les rapports' }
Verif ($r.Code -eq 1 -and $r.Texte -match '4 ter\. chemins de ce PC \(controle-chemins\.py\) : code 0 ; VERDICT : PROPRE' -and $r.Texte -match 'pas de publication \(hnh-publication\.json\)') ('14a. 4 ter : l instantane, l exe et les notes sans chemin de ce PC ; puis refus faute de manifeste (' + $r.Code + ')')
$p14 = Join-Path $dossier 'publications-1.6.2\HNH-2026.12.13.30'
$chemin14 = 'D' + ':\HNH-code\essai\notes.txt'
Ecrire-Publication $p14 'HNH-2026.12.13.30' '' @(@('HNH Launcher.exe', [IO.File]::ReadAllBytes($exe14), 'depot'), @('outil/vodka/VODKA/notes.txt', $utf8.GetBytes("Notes : $chemin14`n"), 'depot'))
$main14 = Ref $nu 'refs/heads/main'
$r = Publier '14b-chemin-dans-la-publication' (@('-Version', '1.6.2', '-Publication', $p14) + $communs14)
Verif ($r.Code -eq 1 -and $r.Texte -match '5 bis\. chemins de ce PC dans la publication \(controle-chemins\.py\) : code 1' -and $r.Texte -match '\(outil/vodka/VODKA/notes\.txt\) : <lecteur>:\\HNH-code, 1 fois' -and $r.Texte -match 'un chemin de ce PC dans la publication') ('14b. un contenu "depot" avec un chemin de ce PC : refuse a l etape 5 bis (' + $r.Code + ')')
Verif ((Ref $nu 'refs/tags/v1.6.2') -eq '' -and $null -eq (Release 'v1.6.2') -and (Ref $nu 'refs/heads/main') -eq $main14) '14b. rien sur GitHub : ni tag v1.6.2, ni release, main inchange'

# Partout.
$fuites = @()
foreach ($f in Get-ChildItem -LiteralPath $dossier -Recurse -File) {
    if ($f.Length -gt 50MB) { continue }
    $texte = [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes($f.FullName))
    if ($texte.Contains($jeton)) { $fuites += $f.FullName.Substring($dossier.Length + 1) }
}
Verif ($fuites.Count -eq 0) ('aucun jeton dans un fichier ni une sortie (' + @(Get-ChildItem -LiteralPath $dossier -Recurse -File).Count + ' fichiers lus)' + $(if ($fuites.Count) { ' : ' + ($fuites -join ', ') } else { '' }))
$journaux = @(Get-ChildItem -LiteralPath $rapports -Recurse -Filter 'publier.txt' | Where-Object { [IO.File]::ReadAllText($_.FullName) -match 'password=' })
Verif ($journaux.Count -eq 0) 'aucune ligne "password=" dans les journaux de publication'
Verif ((Empreinte $gitconfig) -eq $avantGlobal) 'configuration globale de git inchangee'
$aides = @(G -C $clone config --local --get-regexp '^credential')
Verif ($aides.Count -eq 0) 'aucune aide d identifiants ecrite dans la configuration du clone'
Verif ((@(G --git-dir $commun for-each-ref refs/hnh) -join "`n") -eq $avantRefs) 'refs/hnh du depot du launcher inchanges'
Verif ((@(Get-ChildItem -LiteralPath $pubsReelles -ErrorAction SilentlyContinue | ForEach-Object { $_.Name }) -join '|') -eq $avantPubsReelles) 'le vrai maj-hnh\publications-github inchange'
$apresPage = Page-Console
Verif ($apresPage -eq $avantPage) ('page de code de la console de l essai inchangee (' + $avantPage + ' avant, ' + $apresPage + ' apres)')
Finir
