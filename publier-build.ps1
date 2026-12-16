# Publie la mise a jour du build seul (HNH build) sur GitHub, sans changer de version du launcher. Ecrit par Claude
# pour HNH le 14 dec. 2026. ASCII uniquement.
#
# Une publication par "parfait", "ca marche" ou "c'est mieux" du joueur : il la lance lui-meme, en une ligne, essayee
# en -Simuler juste avant. Le launcher reste celui de la derniere publication ; changent seulement vodka.exe,
# launch-banc.ps1 (les reglages), BUILD.txt et SOURCES.txt (et nos shaders, si le build en change).
# Les launchers 1.7.0 lisent releases/latest/download/hnh-publication.json : la release de chaque publication porte
# donc tous les contenus "depot" de son manifeste, HNH.Launcher.exe (le lien deja donne aux autres PC), les deux
# manifestes signes et le code source ; elle est marquee "latest" seulement quand tout y est.
#
#  0. Refus si le jeu tourne, ou si une mesure du banc est en cours (journal\banc\BANC-EN-COURS, d'un processus vivant) ;
#     avec -Simuler : un avertissement.
#  1. (-GitHub) GitHub d'abord, en lecture : la derniere release (gh release list) et son manifeste (gh release
#     download), qui doit etre celui de la publication precedente de ce PC (meme SHA-256) ; sinon rien n'est fait.
#  2. publier-build.py preparer : le paquet du build (VODKA officiel + notre vodka.exe + notre launch-banc.ps1 + les
#     runtimes de la precedente + BUILD.txt sans chemin du PC), le code source GPL, le launcher de la precedente.
#  3. Le launcher de la precedente --preparer-setup : la publication signee par la cle HNH-Publication de Windows
#     (jamais creee ici), en priorite Idle sur les coeurs 16 a 31.
#  4. publier-build.py ranger : la release, les notes en francais et le controle du paragraphe 7.
#  5. Audits : tools\audit-depot.py (--publication --release-vodka --paragraphe7 --sources ; --actif sur le launcher et
#     les notes) et controle-noms.py : au premier blocage, rien ne part.
#  5 ter. (14 dec.) controle-chemins.py : aucun chemin de ce PC (Users\<compte>, <lecteur>:\HNH-code, et
#     <lecteur>:\GTA6-PC hors des chemins voulus du launcher) dans un fichier de la release (programmes compris, membres
#     de l'archive du code source), ni dans les notes, en ASCII comme en UTF-16 : bloquant, avec -Simuler aussi.
#  6. (-GitHub) gh release create build-<version> --target main --draft ; chaque fichier, les manifestes en dernier ;
#     tout relu sur GitHub ; gh release edit --draft=false --latest ; la derniere release relue (celle-ci) ; la
#     publication rangee dans maj-hnh\publications-github. Relancee apres un arret, la meme commande reprend la meme
#     publication (meme build, memes reglages, meme precedente) ou elle en etait.
#
#  (1.7.1, revue de la 1.7.1, B1) L'ordre avec les publications du launcher (publier.ps1) : une publication du
#     launcher preparee dans journal\atelier\release-*\HNH-*, plus recente que la precedente et pas encore rangee dans
#     maj-hnh\publications-github (donc pas encore sur GitHub), part d'abord : refus, le meme avec -Simuler et avec
#     -GitHub. Ses noms comptent aussi pour le nom de celle-ci. Avec -Simuler, la precedente est la plus recente des
#     publications rangees (comme la derniere release de GitHub) : la simulation donne le meme nom que l'envoi.
#   -Simuler                 etapes 0 a 5 sur ce PC ; rien n'est lu ni ecrit sur GitHub
#   -GitHub                  la vraie publication (le joueur la lance lui-meme)
#   -Build <dossier>         le build ; par defaut celui que joue le joueur : C:\GTA6-PC\outil\hnh-vodka. Un dossier de
#                            builds-banc : paquet complet (VODKA\), ou vodka.exe + BUILD.txt si ses shaders sont ceux de VODKA
#   -LaunchBanc <fichier>    notre launch-banc.ps1 (les reglages) ; par defaut VODKA\launch-banc.ps1 du build
#   -Precedente <dossier>    la publication precedente ; par defaut la derniere de maj-hnh\publications-github
#   -ReleaseVodka <zip>      vodka-win64.zip officiel ; par defaut <Travail>\vodka-officiel\<version de VODKA>\vodka-win64.zip
#   -Vodka <x.y.z>           (16 dec. 2026) le build passe a une VODKA plus recente que celle de la precedente ; sa release
#                            officielle (et son SHA256SUMS.txt) dans <Travail>\vodka-officiel\<x.y.z>\
#   -Preparateur <exe>       avec -Vodka : la copie du launcher qui connait la liste de cette release ; elle prepare et signe,
#                            et ne part pas (le launcher publie reste celui de la precedente)
#   -Travail, -Code, -Licences, -Runtimes, -Racine, -Depot, -Rapports : voir param()
#   -Gh, -GhConfig           ESSAIS SEULEMENT (essai-publier-build.ps1) : un faux gh et un dossier d'essai, avec -Depot essai/...
#                            et -Racine, -Travail, -Rapports d'essai ; jamais le vrai gh avec un depot d'essai
# Codes de sortie : 0 fait (ou simule), 1 arret.
param(
    [switch]$Simuler,
    [switch]$GitHub,
    [string]$Build = 'C:\GTA6-PC\outil\hnh-vodka',
    [string]$LaunchBanc = '',
    [string]$Precedente = '',
    [string]$ReleaseVodka = '',
    [ValidatePattern('^(|\d+\.\d+\.\d+)$')][string]$Vodka = '',
    [string]$Preparateur = '',
    [string]$Travail = 'D:\HNH-publier-build',
    [string]$Code = 'C:\GTA6-PC\outil\code-vodka',
    [string]$Licences = 'C:\GTA6-PC\outil\gh\licences-runtimes',
    [string]$Runtimes = 'C:\GTA6-PC\outil\hnh-vodka\VODKA',
    [string]$Racine = 'C:\GTA6-PC',
    [string]$Depot = '',
    [string]$Rapports = 'C:\GTA6-PC\journal\atelier\launcher\publications',
    [string]$Gh = 'C:\GTA6-PC\outil\gh\bin\gh.exe',
    [string]$GhConfig = 'C:\GTA6-PC\outil\gh\config'
)
$ErrorActionPreference = 'Stop'
$ici = $PSScriptRoot
$aide = Join-Path $ici 'publier-build.py'
$controleNoms = Join-Path $ici 'controle-noms.py'
$controleChemins = Join-Path $ici 'controle-chemins.py'
$audit = 'C:\GTA6-PC\tools\audit-depot.py'
$vraiGh = 'C:\GTA6-PC\outil\gh\bin\gh.exe'
$vraiGhConfig = 'C:\GTA6-PC\outil\gh\config'
$script:journal = ''
$script:compte = ''
$script:Sortie = @()
$script:Erreurs = @()

$script:envAvant = @{}
foreach ($v in 'GIT_TERMINAL_PROMPT', 'GH_CONFIG_DIR', 'GH_PROMPT_DISABLED', 'GH_NO_UPDATE_NOTIFIER', 'HNH_LAUNCHER_SANS_FENETRE') {
    $script:envAvant[$v] = [Environment]::GetEnvironmentVariable($v, 'Process')
}
function Remettre-Environnement {
    foreach ($v in @($script:envAvant.Keys)) { [Environment]::SetEnvironmentVariable($v, $script:envAvant[$v], 'Process') }
}
# Un jeton ne s'ecrit jamais, ni a l'ecran ni dans le journal.
# Le nom du compte GitHub ne s'ecrit pas non plus (noms neutres) : <compte>.
function Masquer([string]$t) {
    if (-not $t) { return '' }
    if ($script:compte) { $t = $t -replace ([regex]::Escape($script:compte) + '/'), '<compte>/' }
    $t = $t -replace '(gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,})', '<jeton masque>'
    return ($t -replace '(?i)(password=).+$', '$1<masque>')
}
function Noter([string]$t) {
    $t = Masquer $t
    Write-Host $t
    if ($script:journal) { Add-Content -LiteralPath $script:journal -Value $t -Encoding UTF8 }
}
function Arreter([string]$t) {
    Noter ('ARRET : ' + $t)
    Remettre-Environnement
    exit 1
}
# Lance un programme et rend son code de sortie ; stdout dans $script:Sortie, stderr dans $script:Erreurs (comme publier.ps1).
function Lancer {
    param([Parameter(Mandatory = $true)][string]$Programme, [string[]]$Arguments = @(), [switch]$Muet)
    $ErrorActionPreference = 'Continue'
    $out = New-Object System.Collections.Generic.List[string]
    $err = New-Object System.Collections.Generic.List[string]
    $global:LASTEXITCODE = 9999
    & $Programme @Arguments 2>&1 | ForEach-Object {
        if ($_ -is [System.Management.Automation.ErrorRecord]) { $t = [string]$_.Exception.Message; $err.Add($t) } else { $t = [string]$_; $out.Add($t) }
        if (-not $Muet) { Noter ('   ' + $t) }
    }
    $code = $LASTEXITCODE
    $script:Sortie = $out.ToArray()
    $script:Erreurs = $err.ToArray()
    return $code
}
function Lancer-Python([string[]]$a) { return (Lancer 'py.exe' (@('-3', '-I', '-X', 'utf8', '-B') + $a)) }
function Ordre-Publication([string]$n) { return [version](($n -replace '^HNH-', '') -replace '\.0+(\d)', '.$1') }
function Dossiers-Publications { return @((Join-Path $Racine 'maj-hnh\publications'), (Join-Path $Racine 'maj-hnh\publications-github')) }
function Noms-Publications {
    $l = @()
    foreach ($d in Dossiers-Publications) {
        if (Test-Path -LiteralPath $d) { $l += @(Get-ChildItem -LiteralPath $d -Directory | Where-Object { $_.Name -match '^HNH-\d{4}\.\d{2}\.\d{2}\.\d+$' } | ForEach-Object { $_.Name }) }
    }
    return @($l | Sort-Object -Unique)
}
function Sha([string]$f) { return (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash.ToLowerInvariant() }
function Lire-Json([string]$f) {
    try { return ([IO.File]::ReadAllText($f, [Text.Encoding]::UTF8) | ConvertFrom-Json) } catch { Arreter ("illisible : $f : " + $_.Exception.Message) }
}
trap { Arreter ('erreur : ' + $_.Exception.Message) }

if ($Simuler -and $GitHub) { Arreter '-Simuler et -GitHub ne vont pas ensemble : -Simuler essaie tout sur ce PC, -GitHub publie' }
if (-not $Simuler -and -not $GitHub) { Arreter 'dire -Simuler (essai sur ce PC) ou -GitHub (la vraie publication)' }
foreach ($pre in @($aide, $controleNoms, $controleChemins, $audit)) { if (-not (Test-Path -LiteralPath $pre)) { Arreter "manque : $pre" } }
if ($Depot -eq '') {
    $cf = 'C:\GTA6-PC\outil\gh\connexion-faite.txt'
    if (Test-Path -LiteralPath $cf) {
        $l = Get-Content -LiteralPath $cf | Where-Object { $_ -match '^depot\s*:\s*([A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+)' } | Select-Object -First 1
        if ($l -and $l -match '^depot\s*:\s*([A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+)') { $Depot = $Matches[1] }
    }
}
if ($GitHub -and $Depot -eq '') { Arreter 'le depot GitHub est inconnu (-Depot proprietaire/nom)' }
$script:compte = $(if ($Depot -match '^([A-Za-z0-9][A-Za-z0-9-]*)/') { $Matches[1] } else { '' })
# Les essais : un faux gh seulement avec un depot d'essai et des dossiers d'essai ; jamais le vrai gh avec un depot d'essai.
$ghPlein = [IO.Path]::GetFullPath($Gh)
$essai = ($ghPlein -ine $vraiGh) -or ([IO.Path]::GetFullPath($GhConfig).TrimEnd('\') -ine $vraiGhConfig)
if ($essai) {
    if ((Split-Path -Leaf $ghPlein) -ieq 'gh.exe') { Arreter "-Gh d'essai : un faux gh (.cmd ou .ps1), jamais gh.exe : $Gh" }
    if ($Depot -notlike 'essai/*') { Arreter "-Gh d'essai : seulement avec -Depot essai/... ($Depot)" }
    foreach ($x in @(@($Racine, 'C:\GTA6-PC'), @($Travail, 'D:\HNH-publier-build'), @($Rapports, 'C:\GTA6-PC\journal\atelier\launcher\publications'))) {
        if ([IO.Path]::GetFullPath($x[0]).TrimEnd('\') -ieq $x[1]) { Arreter "-Gh d'essai : un dossier d'essai a la place de $($x[1])" }
    }
} elseif ($Depot -like 'essai/*') { Arreter "le vrai gh ne publie jamais vers un depot d'essai ($Depot)" }
# Le compte que controle-noms.py laisse dans une adresse de ce depot ; dans un essai, aucun : il lit alors
# outil\gh\connexion-faite.txt (le launcher de la precedente porte l'adresse du vrai depot).
$compteNoms = $(if (-not $essai -and $Depot -match '^([A-Za-z0-9][A-Za-z0-9-]*)/') { @('--compte', $Matches[1]) } else { @() })

# 0. Ni jeu ni mesure du banc.
$jeu = @(Get-CimInstance Win32_Process | Where-Object { $_.Name -match '^(vodka|victory|larp|larpcity|game_scarlett_master)\.exe$' })
if ($jeu.Count -gt 0) {
    $qui = ($jeu | ForEach-Object { $_.Name }) -join ', '
    if ($Simuler) { Write-Host "ATTENTION : le jeu tourne ($qui) : la vraie publication attendrait" } else { Arreter "le jeu tourne ($qui) : fermer le jeu, puis relancer la meme commande" }
}
$drapeau = Join-Path $Racine 'journal\banc\BANC-EN-COURS'
if (Test-Path -LiteralPath $drapeau) {
    $pidBanc = 0
    $lp = Get-Content -LiteralPath $drapeau -ErrorAction SilentlyContinue | Where-Object { $_ -match '^pid=(\d+)' } | Select-Object -First 1
    if ($lp -and $lp -match '^pid=(\d+)') { $pidBanc = [int]$Matches[1] }
    $vivant = $pidBanc -gt 0 -and @(Get-Process -Id $pidBanc -ErrorAction SilentlyContinue).Count -gt 0
    if ($vivant) {
        if ($Simuler) { Write-Host "ATTENTION : une mesure du banc est en cours (BANC-EN-COURS, pid $pidBanc) : la vraie publication attendrait" } else { Arreter "une mesure du banc est en cours (BANC-EN-COURS, pid $pidBanc) : relancer la meme commande quand elle est finie" }
    }
}

# 1. GitHub, en lecture (la vraie publication seulement) : la derniere release et le SHA-256 de son manifeste.
$lus = @()
$shaGh = ''
$tagGh = ''
if ($GitHub) {
    $env:GH_CONFIG_DIR = $GhConfig
    $env:GH_PROMPT_DISABLED = '1'
    $env:GH_NO_UPDATE_NOTIFIER = '1'
    $env:GIT_TERMINAL_PROMPT = '0'
    $c = Lancer $Gh @('release', 'list', '--repo', $Depot, '--limit', '100', '--json', 'tagName,isDraft,isLatest,isPrerelease') -Muet
    if ($c -ne 0) { Arreter ("gh release list a echoue (code $c) : " + (Masquer ((@($script:Erreurs) + @($script:Sortie)) -join ' ')) + ' ; connexion GitHub de ce PC a refaire ?') }
    # (PowerShell 5.1 : ConvertFrom-Json rend un tableau JSON d'un seul bloc ; ForEach-Object le deroule.)
    try { $lus = @((@($script:Sortie) -join "`n") | ConvertFrom-Json | ForEach-Object { $_ }) } catch { Arreter ('reponse de gh release list illisible : ' + $_.Exception.Message) }
    $derniere = @($lus | Where-Object { $_.isLatest }) | Select-Object -First 1
    if ($null -eq $derniere) { Arreter "GitHub n'a pas de derniere release (latest) : rien n'est fait" }
    $dl = Join-Path $env:TEMP ('hnh-publier-build-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force $dl | Out-Null
    $c = Lancer $Gh @('release', 'download', [string]$derniere.tagName, '--repo', $Depot, '--pattern', 'hnh-publication.json', '--dir', $dl) -Muet
    $fm = Join-Path $dl 'hnh-publication.json'
    if ($c -ne 0 -or -not (Test-Path -LiteralPath $fm)) { Arreter ("le manifeste de la derniere release (" + $derniere.tagName + ") ne se lit pas (code $c) : rien n'est fait") }
    $shaGh = Sha $fm
    $mGh = Lire-Json $fm
    $tagGh = [string]$derniere.tagName
    Remove-Item -LiteralPath $dl -Recurse -Force
}

# La precedente. Donnee par -Precedente ; sinon, avec -GitHub, la publication de ce PC dont le manifeste est celui de la
# derniere release de GitHub (rangee, ou preparee pour une release) ; avec -Simuler, la plus recente des publications
# rangees (-Rangees : maj-hnh\publications et maj-hnh\publications-github seulement).
function Candidats-Publications([switch]$AvecPreparees, [switch]$Rangees) {
    $l = @()
    foreach ($d in Dossiers-Publications) { if (Test-Path -LiteralPath $d) { $l += @(Get-ChildItem -LiteralPath $d -Directory) } }
    $at = Join-Path $Racine 'journal\atelier'
    if (-not $Rangees -and (Test-Path -LiteralPath $at)) {
        foreach ($r in @(Get-ChildItem -LiteralPath $at -Directory -Filter 'release-*')) { $l += @(Get-ChildItem -LiteralPath $r.FullName -Directory) }
    }
    if ($AvecPreparees -and -not $Rangees) {
        $pp = Join-Path $Travail 'publications'
        if (Test-Path -LiteralPath $pp) {
            foreach ($r in @(Get-ChildItem -LiteralPath $pp -Directory)) { $x = Join-Path $r.FullName ('release\' + $r.Name); if (Test-Path -LiteralPath $x) { $l += @(Get-Item -LiteralPath $x) } }
        }
    }
    return @($l | Where-Object { $_.Name -match '^HNH-\d{4}\.\d{2}\.\d{2}\.\d+$' -and (Test-Path -LiteralPath (Join-Path $_.FullName 'hnh-publication.json')) })
}
if ($Precedente -eq '') {
    if ($GitHub) {
        foreach ($d in @(Candidats-Publications -AvecPreparees)) { if ((Sha (Join-Path $d.FullName 'hnh-publication.json')) -eq $shaGh) { $Precedente = $d.FullName; break } }
        if (-not $Precedente) { Arreter ("la publication de la derniere release de GitHub ($tagGh, " + [string]$mGh.version + ") n'est pas sur ce PC : -Precedente <dossier>") }
    } else {
        # (1.7.1, revue B1) La plus recente des publications rangees (celles qui sont sur GitHub), comme la derniere
        # release : jamais une publication seulement preparee, sinon la simulation prendrait un autre nom que l'envoi.
        $cands = @(Candidats-Publications -Rangees | Sort-Object { Ordre-Publication $_.Name })
        if ($cands.Count -eq 0) { $cands = @(Candidats-Publications | Sort-Object { Ordre-Publication $_.Name }) }
        if ($cands.Count -eq 0) { Arreter 'aucune publication sur ce PC : -Precedente <dossier>' }
        $Precedente = $cands[-1].FullName
    }
}
$Precedente = [IO.Path]::GetFullPath($Precedente).TrimEnd('\')
$nomPrec = Split-Path -Leaf $Precedente
if ($nomPrec -notmatch '^HNH-\d{4}\.\d{2}\.\d{2}\.\d+$') { Arreter "la precedente n'est pas un dossier de publication HNH-AAAA.MM.JJ.N : $Precedente" }
$manPrec = Join-Path $Precedente 'hnh-publication.json'
if (-not (Test-Path -LiteralPath $manPrec)) { Arreter "pas de manifeste dans la precedente : $manPrec" }
$mPrec = Lire-Json $manPrec
$shaManPrec = Sha $manPrec
$urlV = @(@($mPrec.fichiers) | Where-Object { $_.PSObject.Properties['vodka_url'] -and $_.vodka_url } | ForEach-Object { [string]$_.vodka_url } | Sort-Object -Unique)
$vv = ''
if ($urlV.Count -eq 1 -and $urlV[0] -match '/download/v(\d+\.\d+\.\d+)/') { $vv = $Matches[1] }
if (-not $vv) { Arreter "la precedente $nomPrec ne prend pas VODKA a la release de son auteur : elle n'est pas d'un launcher 1.7.0 ou plus recent" }
if (($Vodka -ne '') -ne ($Preparateur -ne '')) { Arreter '-Vodka et -Preparateur vont ensemble' }
if ($Vodka -ne '') { $vv = $Vodka; $Preparateur = [IO.Path]::GetFullPath($Preparateur); if (-not (Test-Path -LiteralPath $Preparateur -PathType Leaf)) { Arreter "pas de -Preparateur : $Preparateur" } }
if ($ReleaseVodka -eq '') { $ReleaseVodka = Join-Path $Travail ("vodka-officiel\$vv\vodka-win64.zip") }
if (-not (Test-Path -LiteralPath $ReleaseVodka)) { Arreter "la release officielle de VODKA $vv manque : $ReleaseVodka" }

if ($GitHub) {
    if ($shaGh -ne $shaManPrec) { Arreter ("la derniere release sur GitHub ($tagGh, publication " + [string]$mGh.version + ") n'est pas la precedente $nomPrec ($Precedente) : rien n'est fait") }
    Noter ("1. GitHub ($Depot) : derniere release $tagGh = publication $nomPrec (manifeste identique : $Precedente) ; " + $lus.Count + ' release(s) lue(s)')
}

# (1.7.1, revue de la 1.7.1, B1) Une publication du launcher preparee (journal\atelier\release-*\HNH-*), plus recente
# que la precedente et pas encore rangee dans maj-hnh\publications-github (donc pas encore sur GitHub), part d'abord :
# sinon les deux publications prendraient le meme nom (et un PC qui a l'une prendrait l'autre pour une reparation), ou
# celle du launcher deviendrait plus ancienne que la derniere. Le meme refus avec -Simuler et avec -GitHub.
function Preparees-Launcher {
    $l = @()
    $at = Join-Path $Racine 'journal\atelier'
    if (Test-Path -LiteralPath $at) {
        foreach ($r in @(Get-ChildItem -LiteralPath $at -Directory -Filter 'release-*')) {
            $l += @(Get-ChildItem -LiteralPath $r.FullName -Directory | Where-Object { $_.Name -match '^HNH-\d{4}\.\d{2}\.\d{2}\.\d+$' -and (Test-Path -LiteralPath (Join-Path $_.FullName 'hnh-publication.json')) })
        }
    }
    return $l
}
$preparees = @(Preparees-Launcher)
$enAttente = @()
foreach ($d in $preparees) {
    if ((Ordre-Publication $d.Name) -le (Ordre-Publication $nomPrec)) { continue }
    $shaD = Sha (Join-Path $d.FullName 'hnh-publication.json')
    $rangee = $false
    foreach ($dp in Dossiers-Publications) {
        $fr = Join-Path $dp ($d.Name + '\hnh-publication.json')
        if ((Test-Path -LiteralPath $fr) -and (Sha $fr) -eq $shaD) { $rangee = $true }
    }
    if (-not $rangee) { $enAttente += $d }
}
if ($enAttente.Count -gt 0) {
    $x = @($enAttente | Sort-Object { Ordre-Publication $_.Name })[0]
    $mx = Lire-Json (Join-Path $x.FullName 'hnh-publication.json')
    $dx = Split-Path -Parent $x.FullName
    $cmdX = Join-Path $dx 'COMMANDE-PUBLICATION.txt'
    Arreter ("une publication du launcher est preparee et pas encore sur GitHub : " + $x.Name + " (launcher " + [string]$mx.launcher_version + ", precedente " + [string]$mx.precedente + ", dans $dx) : la publier d'abord" + $(if (Test-Path -LiteralPath $cmdX) { " (sa commande : $cmdX)" } else { '' }) + ", puis relancer cette commande, qui prendra le nom suivant ; si elle est abandonnee, renommer son dossier (par exemple en abandonnee-" + (Split-Path -Leaf $dx) + ") ; rien n'est fait")
}

# La version : la suivante du jour (publications de ce PC, la precedente, les publications du launcher preparees, et les
# releases build-HNH-... de GitHub).
$jour = Get-Date -Format 'yyyy.MM.dd'
$connus = @(Noms-Publications) + @($nomPrec) + @($preparees | ForEach-Object { $_.Name }) + @($lus | ForEach-Object { ([string]$_.tagName) -replace '^build-', '' } | Where-Object { $_ -match '^HNH-\d{4}\.\d{2}\.\d{2}\.\d+$' })
$mode = $(if ($GitHub) { 'publications' } else { 'simulations' })
# Reprise : une publication deja preparee pour la meme entree (meme build, memes reglages, meme precedente), pas encore rangee.
$version = ''
$reprise = $false
$racineMode = Join-Path $Travail $mode
if ($GitHub -and (Test-Path -LiteralPath $racineMode)) {
    foreach ($d in @(Get-ChildItem -LiteralPath $racineMode -Directory | Where-Object { $_.Name -match '^HNH-\d{4}\.\d{2}\.\d{2}\.\d+$' } | Sort-Object { Ordre-Publication $_.Name } -Descending)) {
        $fe = Join-Path $d.FullName 'travail\entree.json'
        $fr = Join-Path $d.FullName ('release\' + $d.Name + '\hnh-publication.json')
        if (-not (Test-Path -LiteralPath $fe) -or -not (Test-Path -LiteralPath $fr)) { continue }
        if (Test-Path -LiteralPath (Join-Path $Racine ('maj-hnh\publications-github\' + $d.Name))) { continue }
        $e = Lire-Json $fe
        $exeB = $(if (Test-Path -LiteralPath (Join-Path $Build 'VODKA\vodka.exe')) { Join-Path $Build 'VODKA\vodka.exe' } else { Join-Path $Build 'vodka.exe' })
        if ([string]$e.precedente -eq $nomPrec -and (Test-Path -LiteralPath $exeB) -and [string]$e.exe_sha256 -eq (Sha $exeB)) {
            $version = $d.Name
            $reprise = $true
            break
        }
    }
}
if (-not $version) {
    $n = 1 + (@($connus | Where-Object { $_ -like "HNH-$jour.*" } | ForEach-Object { [int]($_.Split('.')[-1]) }) + 0 | Measure-Object -Maximum).Maximum
    $version = "HNH-$jour.$n"
}
$tag = 'build-' + $version
$dossier = Join-Path $racineMode $version
$tr = Join-Path $dossier 'travail'
$prep = Join-Path $dossier 'preparation'
$rel = Join-Path $dossier 'release'
$pub = Join-Path $rel $version
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$dossierRapport = Join-Path $Rapports ("build-$version-$stamp" + $(if ($Simuler) { '-simulation' } else { '' }))
New-Item -ItemType Directory -Force $dossierRapport | Out-Null
$script:journal = Join-Path $dossierRapport 'publier-build.txt'
Noter ("Mise a jour du build seul : $version (release $tag), precedente $nomPrec" + $(if ($Simuler) { ' : SIMULATION (rien ne part)' } elseif ($reprise) { ' : REPRISE de la publication deja preparee' } else { '' }))

if (-not $reprise) {
    # 2. Le paquet du build.
    if (Test-Path -LiteralPath $dossier) { Remove-Item -LiteralPath $dossier -Recurse -Force }
    New-Item -ItemType Directory -Force $tr | Out-Null
    $a = @($aide, 'preparer', '--build', $Build, '--precedente', $Precedente, '--zip', $ReleaseVodka, '--code', $Code, '--travail', $tr, '--licences', $Licences)
    if ($LaunchBanc) { $a += @('--launch-banc', $LaunchBanc) }
    if ($Vodka -ne '') { $a += @('--vodka', $Vodka) }
    if ($Runtimes -and (Test-Path -LiteralPath $Runtimes)) { $a += @('--runtimes', $Runtimes) }
    $c = Lancer-Python $a
    if ($c -ne 0) { Arreter "2. le paquet du build n'est pas pret (publier-build.py preparer, code $c) : rien ne part" }
    $e = Lire-Json (Join-Path $tr 'entree.json')
    if ($e.rien_de_nouveau) {
        if ($Simuler) { Noter "ATTENTION : rien de nouveau depuis $nomPrec (meme vodka.exe, memes reglages) : la vraie publication refuserait" } else { Arreter "rien de nouveau depuis $nomPrec (meme vodka.exe, memes reglages) : rien a publier" }
    }
    Noter ('2. paquet du build pret : commit ' + ([string]$e.commit).Substring(0, 8) + ', vodka.exe ' + ([string]$e.exe_sha256).Substring(0, 16) + '..., ' + @($e.reglages).Count + ' reglages, shaders ' + $e.shaders)

    # 3. La publication signee, par le launcher de la precedente (le meme launcher : il ne change pas).
    $lanceur = Join-Path $tr 'lanceur\HNH Launcher.exe'
    if ((Sha $lanceur) -ne [string]$e.lanceur_sha256) { Arreter 'le launcher de la precedente a change dans le travail' }
    $res = Join-Path $dossier 'preparation-resultat.txt'
    $donnees = Join-Path $dossier 'donnees'
    New-Item -ItemType Directory -Force $donnees | Out-Null
    $a = @('--preparer-setup', $prep, '--vodka', (Join-Path $tr 'paquet'), '--version', $version, '--cle-windows', '--sans-zip',
        '--exe-launcher', $lanceur, '--vodka-officiel', (Join-Path $tr ('vodka-officiel-' + $vv)), '--precedente', $nomPrec,
        '--donnees', $donnees, '--resultat', $res)
    $jeuDossier = Join-Path $Racine 'jeu'
    if (Test-Path -LiteralPath (Join-Path $jeuDossier 'MicrosoftGame.Config')) { $a += @('--jeu', $jeuDossier) }
    $env:HNH_LAUNCHER_SANS_FENETRE = '1'
    $t0 = Get-Date
    $p = Start-Process -FilePath $(if ($Preparateur -ne '') { $Preparateur } else { $lanceur }) -ArgumentList ($a | ForEach-Object { '"' + $_ + '"' }) -WorkingDirectory $dossier -WindowStyle Hidden -PassThru
    $null = $p.Handle
    try { $p.PriorityClass = 'Idle'; $p.ProcessorAffinity = [IntPtr][long]4294901760 } catch { }
    if (-not $p.WaitForExit(1800 * 1000)) { Stop-Process -Id $p.Id -Force; Arreter '3. la preparation de la publication ne finit pas (30 min) : arretee' }
    $codeP = $p.ExitCode
    [Environment]::SetEnvironmentVariable('HNH_LAUNCHER_SANS_FENETRE', $script:envAvant['HNH_LAUNCHER_SANS_FENETRE'], 'Process')
    $texteRes = $(if (Test-Path -LiteralPath $res) { (Get-Content -LiteralPath $res -Encoding UTF8) -join ' | ' } else { 'pas de resultat' })
    Noter ("3. publication $version signee par le launcher " + $e.lanceur_version + " : code $codeP en " + [int]((Get-Date) - $t0).TotalSeconds + ' s ; ' + $texteRes.Substring(0, [Math]::Min(600, $texteRes.Length)))
    if ($codeP -ne 0) { Arreter '3. la preparation de la publication a echoue : rien ne part' }

    # 4. La release.
    $c = Lancer-Python @($aide, 'ranger', '--travail', $tr, '--prepa', (Join-Path $prep ('HNH-Setup\paquet\' + $version)), '--version', $version, '--etiquette', $tag, '--sortie', $rel)
    if ($c -ne 0) { Arreter "4. la release n'est pas rangee (publier-build.py ranger, code $c) : rien ne part" }
} else {
    $e = Lire-Json (Join-Path $tr 'entree.json')
    Noter "2-4. reprise : la publication $version deja preparee pour ce build (commit $(([string]$e.commit).Substring(0, 8))) et cette precedente"
}

# 5. Audits : un seul blocage, et rien ne part.
$zipCs = Join-Path $rel ([IO.Path]::GetFileName([string]$e.code_source))
$notes = Join-Path $rel ("notes-$version.md")
$controle = Join-Path $rel 'controle-paragraphe-7.md'
$lanceur = Join-Path $tr 'lanceur\HNH Launcher.exe'
foreach ($f in @($zipCs, $notes, $controle, $lanceur, (Join-Path $rel 'HNH.Launcher.exe'))) { if (-not (Test-Path -LiteralPath $f)) { Arreter "5. manque dans la release : $f" } }
$c = Lancer-Python @($audit, '--publication', $pub, '--json', (Join-Path $dossierRapport 'audit-publication.json'), '--release-vodka', $ReleaseVodka, '--paragraphe7', '--sources', $zipCs)
$vA = [string](@($script:Sortie | Where-Object { $_ -like 'VERDICT*' }) | Select-Object -Last 1)
Noter "5. audit de la publication et du code source : code $c ; $vA"
if ($c -ne 0) { Arreter "5. l'audit bloque un contenu de la publication : rien ne part" }
$c = Lancer-Python @($audit, '--actif', $lanceur, '--actif', $notes, '--json', (Join-Path $dossierRapport 'audit-release.json'))
$vB = [string](@($script:Sortie | Where-Object { $_ -like 'VERDICT*' }) | Select-Object -Last 1)
Noter "5. audit du launcher et des notes : code $c ; $vB"
if ($c -ne 0) { Arreter "5. l'audit bloque le launcher ou les notes : rien ne part" }
$c = Lancer-Python (@($controleNoms, '--paquet', $pub) + $compteNoms)
$vN = [string](@($script:Sortie | Where-Object { $_ -like 'VERDICT*' }) | Select-Object -Last 1)
Noter "5. mots interdits dans la publication : code $c ; $vN"
if ($c -ne 0) { Arreter '5. mots interdits dans la publication : rien ne part' }
$c = Lancer-Python (@($controleNoms, '--exe', $lanceur, '--texte', $notes, '--texte', $controle) + $compteNoms)
$vN2 = [string](@($script:Sortie | Where-Object { $_ -like 'VERDICT*' }) | Select-Object -Last 1)
Noter "5. mots interdits dans le launcher, les notes et le controle : code $c ; $vN2"
if ($c -ne 0) { Arreter '5. mots interdits dans le launcher ou les notes : rien ne part' }

# Ce qui partirait : la liste exacte, dans l'ordre d'envoi (les manifestes en dernier).
$mNouv = Lire-Json (Join-Path $pub 'hnh-publication.json')
$attendus = New-Object System.Collections.Generic.List[object]
$vus = @{}
foreach ($nomM in @('hnh-publication.json', 'hnh-publication-vodka.json')) {
    $m = Lire-Json (Join-Path $pub $nomM)
    foreach ($f in @($m.fichiers)) {
        if ($f.PSObject.Properties['vodka_url'] -and $f.vodka_url) { continue }
        if ($f.PSObject.Properties['source'] -and $f.source -and [string]$f.source -ne 'depot') { continue }
        $s = [string]$f.sha256
        if ($vus.ContainsKey($s)) { continue }
        $vus[$s] = $true
        $cf = Join-Path $pub $s
        if (-not (Test-Path -LiteralPath $cf) -or (Get-Item -LiteralPath $cf).Length -ne [long]$f.taille -or (Sha $cf) -ne $s) { Arreter ('contenu absent ou abime dans la release : ' + $f.chemin) }
        $attendus.Add([pscustomobject]@{ Nom = $s; Fichier = $cf; Taille = [long]$f.taille; Quoi = [string]$f.chemin; Sha = $s })
    }
}
$attendus.Add([pscustomobject]@{ Nom = [IO.Path]::GetFileName($zipCs); Fichier = $zipCs; Taille = (Get-Item -LiteralPath $zipCs).Length; Quoi = 'code source de vodka.exe (GPL-3.0)'; Sha = [string]$e.code_source_sha256 })
$attendus.Add([pscustomobject]@{ Nom = 'HNH.Launcher.exe'; Fichier = (Join-Path $rel 'HNH.Launcher.exe'); Taille = (Get-Item -LiteralPath (Join-Path $rel 'HNH.Launcher.exe')).Length; Quoi = 'HNH Launcher.exe ' + $e.lanceur_version + ' (inchange)'; Sha = [string]$e.lanceur_sha256 })
foreach ($x in @('hnh-publication-vodka.sig', 'hnh-publication-vodka.json', 'hnh-publication.sig', 'hnh-publication.json')) {
    $fx = Join-Path $pub $x
    $attendus.Add([pscustomobject]@{ Nom = $x; Fichier = $fx; Taille = (Get-Item -LiteralPath $fx).Length; Quoi = $(if ($x -like '*.sig') { 'signature' } else { 'manifeste signe' }); Sha = (Sha $fx) })
}
$total = ($attendus | Measure-Object -Property Taille -Sum).Sum
Noter ("5 bis. la release $tag porterait " + $attendus.Count + " fichiers, $total octets :")
foreach ($x in $attendus) { Noter ('   ' + $x.Nom + ' : ' + $x.Taille + ' octets : ' + $x.Quoi) }

# 5 ter. (14 dec.) Aucun chemin de ce PC dans ce qui part : chacun de ces fichiers (vodka.exe et le launcher compris, les
# membres de l'archive du code source) et les notes. Le launcher garde ses chemins voulus (GTA6-PC).
$argsChemins = @($controleChemins)
foreach ($x in $attendus) { $argsChemins += @($(if ($x.Nom -eq 'HNH.Launcher.exe') { '--launcher' } else { '--fichier' }), $x.Fichier) }
$argsChemins += @('--fichier', $notes)
$c = Lancer-Python $argsChemins
$vC = [string](@($script:Sortie | Where-Object { $_ -like 'VERDICT*' }) | Select-Object -Last 1)
Noter "5 ter. chemins de ce PC dans ce qui part (controle-chemins.py) : code $c ; $vC"
if ($c -ne 0) { Arreter "5 ter. un chemin de ce PC est dans ce qui part, ou le controle n'a pas tout lu (ci-dessus) : rien ne part" }

if ($Simuler) {
    Noter ("6. GitHub ($(if ($Depot) { $Depot } else { 'depot inconnu' })) avec -GitHub seulement : lecture de la derniere release (elle doit etre $nomPrec, manifeste $($shaManPrec.Substring(0, 16))...) ; " +
        "gh release create $tag --target main --draft ; gh release upload de ces " + $attendus.Count + ' fichiers un par un (les manifestes en dernier) ; tout relu ; ' +
        "gh release edit $tag --draft=false --latest ; la derniere release relue ; copie dans maj-hnh\publications-github\$version")
    Noter "SIMULATION finie : rien n'a ete lu ni ecrit sur GitHub. Release preparee : $rel ; rapport : $dossierRapport"
    Remettre-Environnement
    exit 0
}

# 6. GitHub : la release en brouillon, ses fichiers, puis publiee et marquee "latest".
function Lire-Release([string]$t) {
    $c = Lancer $Gh @('release', 'view', $t, '--repo', $Depot, '--json', 'tagName,isDraft,assets,url') -Muet
    if ($c -eq 0) { try { return ((@($script:Sortie) -join "`n") | ConvertFrom-Json) } catch { Arreter ('reponse de gh release view illisible : ' + $_.Exception.Message) } }
    $msg = Masquer ((@($script:Erreurs) + @($script:Sortie)) -join ' ')
    if ($msg -match '(?i)not found') { return $null }
    Arreter "gh release view $t a echoue (code $c) : $msg"
}
$r = Lire-Release $tag
if ($null -ne $r -and -not $r.isDraft) {
    $tous = @($attendus | Where-Object { $n = $_.Nom; $t = $_.Taille; @($r.assets | Where-Object { [string]$_.name -eq $n -and [long]$_.size -eq $t }).Count -gt 0 }).Count -eq $attendus.Count
    if (-not $tous) { Arreter "la release $tag est deja publiee avec un autre contenu : rien n'est remplace" }
    Noter "6. la release $tag est deja publiee avec ces fichiers"
} else {
    if ($null -eq $r) {
        $c = Lancer $Gh @('release', 'create', $tag, '--repo', $Depot, '--target', 'main', '--title', ('HNH build ' + $version), '--notes-file', $notes, '--draft')
        if ($c -ne 0) { Arreter "gh release create a echoue (code $c) : rien n'est publie" }
        Noter "6a. release $tag creee en brouillon"
        $r = Lire-Release $tag
        if ($null -eq $r) { Arreter "la release $tag est introuvable juste apres sa creation" }
    } else { Noter "6a. release $tag : brouillon deja la (reprise)" }
    $deja = @{}
    foreach ($as in @($r.assets)) { if ($as -and ($null -eq $as.state -or $as.state -eq 'uploaded')) { $deja[[string]$as.name] = [long]$as.size } }
    $enTrop = @($deja.Keys | Where-Object { $n = $_; @($attendus | Where-Object { $_.Nom -eq $n }).Count -eq 0 })
    if ($enTrop.Count -gt 0) { Arreter ("le brouillon $tag a des fichiers qui ne sont pas de cette publication (" + (($enTrop | Select-Object -First 3) -join ', ') + ") : rien n'est publie") }
    $envoyes = 0
    foreach ($x in $attendus) {
        if ($deja.ContainsKey($x.Nom) -and $deja[$x.Nom] -eq [long]$x.Taille) { continue }
        if ((Sha $x.Fichier) -ne $x.Sha) { Arreter ($x.Quoi + ' (' + $x.Nom + ") a change depuis l'audit : la release $tag reste en brouillon") }
        $spec = $x.Fichier + $(if ($x.Nom -eq 'HNH.Launcher.exe') { '#HNH Launcher.exe' } else { '' })
        $c = Lancer $Gh @('release', 'upload', $tag, $spec, '--repo', $Depot, '--clobber') -Muet
        if ($c -ne 0) { Arreter ("gh release upload a echoue (code $c) pour " + $x.Nom + ' : ' + (Masquer ((@($script:Erreurs) + @($script:Sortie)) -join ' ')) + " ; la release $tag reste en brouillon : relancer la meme commande") }
        $envoyes++
    }
    $r = Lire-Release $tag
    if ($null -eq $r) { Arreter "la release $tag a disparu pendant l'envoi" }
    $vusGh = @{}
    foreach ($as in @($r.assets)) { if ($as -and ($null -eq $as.state -or $as.state -eq 'uploaded')) { $vusGh[[string]$as.name] = [long]$as.size } }
    $manquent = @($attendus | Where-Object { -not ($vusGh.ContainsKey($_.Nom) -and $vusGh[$_.Nom] -eq [long]$_.Taille) })
    if ($manquent.Count -gt 0) { Arreter ("la release $tag n'a pas tous ses fichiers sur GitHub (" + (($manquent | Select-Object -First 3 | ForEach-Object { $_.Nom }) -join ', ') + ") : elle reste en brouillon ; relancer la meme commande") }
    Noter ("6b. release ${tag} : " + $attendus.Count + " fichiers sur GitHub ($envoyes envoye(s) par ce passage), tailles relues")
    $c = Lancer $Gh @('release', 'edit', $tag, '--repo', $Depot, '--draft=false', '--latest')
    if ($c -ne 0) { Arreter "gh release edit --draft=false --latest a echoue (code $c) : la release $tag reste en brouillon, avec tous ses fichiers ; relancer la meme commande" }
    Noter "6c. release $tag publiee et marquee latest"
}
$c = Lancer $Gh @('release', 'list', '--repo', $Depot, '--limit', '20', '--json', 'tagName,isDraft,isLatest') -Muet
$derniere = $null
if ($c -eq 0) { try { $derniere = @((@($script:Sortie) -join "`n") | ConvertFrom-Json | ForEach-Object { $_ } | Where-Object { $_.isLatest }) | Select-Object -First 1 } catch { } }
if ($null -eq $derniere -or [string]$derniere.tagName -ne $tag) { Arreter ("la derniere release de GitHub n'est pas $tag (" + $(if ($derniere) { $derniere.tagName } else { 'illisible' }) + ") : les launchers ne la verraient pas ; relancer la meme commande") }
Noter "6d. la derniere release de GitHub est $tag : les launchers $($e.lanceur_version) la trouvent"
$range = Join-Path $Racine ('maj-hnh\publications-github\' + $version)
if (-not (Test-Path -LiteralPath $range)) {
    $tmp = $range + '.copie'
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force }
    Copy-Item -LiteralPath $pub -Destination $tmp -Recurse
    Rename-Item -LiteralPath $tmp -NewName $version
}
Noter "6e. publication rangee dans $range (la precedente de la prochaine)"
Noter ("Fait : https://github.com/$Depot/releases/tag/$tag ; rapport : $dossierRapport")
Remettre-Environnement
exit 0
