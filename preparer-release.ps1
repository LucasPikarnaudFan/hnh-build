# HNH Launcher : prepare la publication qui accompagne un NOUVEAU launcher quand le build du jeu ne change pas
# (1.8.0 : le coop a 4 joueurs), et dit exactement ce que la release porterait. PowerShell 5.1, ASCII.
# N'ENVOIE RIEN : ni lecture ni ecriture sur GitHub, aucun appel au reseau. La publication, c'est publier.ps1, par le
# chef de projet, apres la relecture et le controle qualite, avec l'accord du joueur.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File preparer-release.ps1 -Exe "<HNH Launcher.exe>" -Commit <commit>
#   ... -AvecArchives                  la forme "avec archives" (seulement si le joueur le dit)
#   ... -AvecArchives -AvecLarpCity    avec en plus l'archive de LarpCity (question encore ouverte)
#   ... -DifferencesVoulues "<manifeste> : <fichier> a change"   les seules differences admises avec la precedente, mot pour mot
#   ... -Simuler                       la meme chose dans <Sortie>\simulations (a refaire autant de fois qu'on veut)
#
# Deux formes (decision du chef de projet, 15 dec. 2026, 19h45) :
#  1. "sans archive tierce" (par defaut) : la release ne porte que ce que portait la precedente, avec le nouveau launcher.
#     Le launcher prend le mod a l'adresse de la release 1.1.0 de son auteur (taille et SHA-256 de sa propre liste) ou
#     dans un fichier du PC ; LarpCity dans un fichier du PC seulement.
#  2. "avec archives" (-AvecArchives) : en plus, les archives d'origine du mod, non modifiees (le paquet Windows ET sa
#     source correspondante : GPL), COOP-SOURCES.txt et la liste signee du coop (hnh-coop-4joueurs.json et .sig).
#
# Ce que fait ce script, dans <Sortie>\[simulations\]<version>-<forme> :
#  1. la publication <version>, signee par le nouveau launcher (--preparer-setup ; cle "HNH-Publication" de Windows,
#     jamais creee ici), a partir du paquet du build de la precedente : le build du jeu ne change pas ;
#  2. la preuve que seul le launcher change : memes fichiers et memes SHA-256 que la precedente, vodka.exe compris ;
#  3. (forme 2) le pack coop (--preparer-coop), reverifie ici par une liste exacte (noms, tailles, SHA-256) ;
#  4. les audits : audit-depot.py, controle-noms.py, controle-chemins.py ;
#  5. la liste exacte de ce que la release porterait (nom, taille, SHA-256), dans liste-release.txt, et la commande de
#     publication, dans COMMANDE-PUBLICATION.txt.
# Le launcher donne (-Exe) n'est jamais celui qui est installe ; il ne lance ni le jeu ni aucun programme de larp, de
# VODKA ou du mod. Pendant une partie : priorite basse, coeurs econes (regle 29) ; quelques centaines de Mo lus et ecrits, sur D:.
# Codes de sortie : 0 pret ; 1 refus ou erreur.
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [string]$Commit = '',
    [string]$Precedente = 'D:\HNH-publier-build\publications\HNH-2026.12.16.1',
    [string]$Version = '',
    [string]$Sortie = 'D:\HNH-publier-launcher',
    [switch]$AvecArchives,
    [string]$ArchivesCoop = 'D:\HNH-telechargements\4playerscoop-1.1.0\archives',
    [switch]$AvecLarpCity,
    [string[]]$DifferencesVoulues = @(),
    [switch]$Simuler,
    [string]$ReleaseVodka = 'D:\HNH-publier-build\vodka-officiel\0.7.6\vodka-win64.zip',
    [string]$Racine = 'C:\GTA6-PC'
)
$ErrorActionPreference = 'Stop'
$ici = $PSScriptRoot
$audit = 'C:\GTA6-PC\tools\audit-depot.py'
$controleNoms = Join-Path $ici 'controle-noms.py'
$controleChemins = Join-Path $ici 'controle-chemins.py'
$script:journal = ''
$script:compte = ''
$script:Lu = @()
$script:LuErreurs = @()
$sansFenetreAvant = [Environment]::GetEnvironmentVariable('HNH_LAUNCHER_SANS_FENETRE', 'Process')

function Remettre-Environnement { [Environment]::SetEnvironmentVariable('HNH_LAUNCHER_SANS_FENETRE', $sansFenetreAvant, 'Process') }
# Le nom du compte GitHub ne s'ecrit pas (noms neutres) : <compte>.
function Masquer([string]$t) {
    if (-not $t) { return '' }
    if ($script:compte) { $t = $t -replace ([regex]::Escape($script:compte) + '/'), '<compte>/' }
    return $t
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
    $script:Lu = $out.ToArray()
    $script:LuErreurs = $err.ToArray()
    return $code
}
function Lancer-Python([string[]]$a) { return (Lancer 'py.exe' (@('-3', '-I', '-X', 'utf8', '-B') + $a)) }
function Verdict { return [string](@($script:Lu | Where-Object { $_ -like 'VERDICT*' }) | Select-Object -Last 1) }
function Sha([string]$f) { return (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash.ToLowerInvariant() }
function Lire-Json([string]$f) {
    try { return ([IO.File]::ReadAllText($f, [Text.Encoding]::UTF8) | ConvertFrom-Json) } catch { Arreter ("illisible : $f : " + $_.Exception.Message) }
}
function Ordre-Publication([string]$n) { return [version](($n -replace '^HNH-', '') -replace '\.0+(\d)', '.$1') }
# D'ou vient un fichier du manifeste (comme publier.ps1) : seuls les contenus "depot" partent dans la release.
function Source-De($f) {
    if ($f.PSObject.Properties['vodka_url'] -and $f.vodka_url) { return 'officiel' }
    if ($f.PSObject.Properties['source'] -and $f.source) { return [string]$f.source }
    return 'depot'
}
# Le launcher donne, sans fenetre, en priorite basse sur les coeurs econes ; rend son code de sortie.
function Lancer-Launcher([string[]]$a, [string]$dossier, [int]$delai = 1800) {
    $env:HNH_LAUNCHER_SANS_FENETRE = '1'
    try {
        $p = Start-Process -FilePath $exePlein -ArgumentList ($a | ForEach-Object { '"' + $_ + '"' }) -WorkingDirectory $dossier -WindowStyle Hidden -PassThru
        $null = $p.Handle
        try { $p.PriorityClass = 'Idle'; $p.ProcessorAffinity = [IntPtr][long]4294901760 } catch { }
        if (-not $p.WaitForExit($delai * 1000)) { Stop-Process -Id $p.Id -Force; return -999 }
        return $p.ExitCode
    } finally { Remettre-Environnement }
}
trap { Arreter ('erreur : ' + $_.Exception.Message) }

# 0. Les entrees.
foreach ($pre in @($controleNoms, $controleChemins, $audit)) { if (-not (Test-Path -LiteralPath $pre)) { Arreter "manque : $pre" } }
$exePlein = [IO.Path]::GetFullPath($Exe)
if (-not (Test-Path -LiteralPath $exePlein)) { Arreter "-Exe : introuvable : $exePlein" }
if ($exePlein -match '(?i)^C:\\GTA6-PC\\(outil\\)?HNH[ .]Launcher\.exe$') { Arreter "-Exe : jamais le launcher installe ($exePlein)" }
if ($AvecLarpCity -and -not $AvecArchives) { Arreter '-AvecLarpCity va avec -AvecArchives' }
# Regle 29 (13 dec. 2026) : ce script ne compile rien et n'envoie rien ; pendant une partie, il continue en priorite basse
# sur les coeurs econes (processeurs logiques 16 a 31), et le launcher qu'il lance en herite. Tout s'ecrit sur D:.
$jeu = @(Get-Process -Name vodka, victory, larp, larp-coop, larpcity, game_scarlett_master -ErrorAction SilentlyContinue)
if ($jeu.Count -gt 0) {
    try { $moi = Get-Process -Id $PID; $moi.PriorityClass = 'Idle'; $moi.ProcessorAffinity = [IntPtr][long]4294901760 } catch { }
    Write-Host ('(une partie est en cours : ' + (($jeu | ForEach-Object { $_.ProcessName }) -join ', ') + ' ; priorite basse, coeurs econes)')
}
$cf = 'C:\GTA6-PC\outil\gh\connexion-faite.txt'
$depot = ''
if (Test-Path -LiteralPath $cf) {
    $l = Get-Content -LiteralPath $cf | Where-Object { $_ -match '^depot\s*:\s*([A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+)' } | Select-Object -First 1
    if ($l -and $l -match '^depot\s*:\s*([A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+)') { $depot = $Matches[1] }
}
$script:compte = $(if ($depot -match '^([A-Za-z0-9][A-Za-z0-9-]*)/') { $Matches[1] } else { '' })
$compteNoms = $(if ($script:compte) { @('--compte', $script:compte) } else { @() })

$versionExe = [string](Get-Item -LiteralPath $exePlein).VersionInfo.ProductVersion
$shaExe = Sha $exePlein
$tailleExe = (Get-Item -LiteralPath $exePlein).Length
if ($versionExe -notmatch '^\d+\.\d+\.\d+$') { Arreter "-Exe : version illisible ($versionExe)" }

$tr = Join-Path $Precedente 'travail'
$entree = Join-Path $tr 'entree.json'
$paquet = Join-Path $tr 'paquet'
$nomPrec = Split-Path -Leaf $Precedente.TrimEnd('\')
if ($nomPrec -notmatch '^HNH-\d{4}\.\d{2}\.\d{2}\.\d+$') { Arreter "-Precedente : le dossier de travail d'une publication HNH-AAAA.MM.JJ.N est attendu ($Precedente)" }
foreach ($x in @($entree, $paquet)) { if (-not (Test-Path -LiteralPath $x)) { Arreter "-Precedente : manque $x" } }
$e = Lire-Json $entree
$officiel = @(Get-ChildItem -LiteralPath $tr -Directory | Where-Object { $_.Name -like 'vodka-officiel-*' }) | Select-Object -First 1
if ($null -eq $officiel) { Arreter "-Precedente : manque le dossier vodka-officiel-* dans $tr" }
$zipCs = Join-Path (Join-Path $Precedente 'release') ([IO.Path]::GetFileName([string]$e.code_source))
if (-not (Test-Path -LiteralPath $zipCs) -or (Sha $zipCs) -ne [string]$e.code_source_sha256) { Arreter "le code source de vodka.exe de la precedente manque ou a change : $zipCs" }
if (-not (Test-Path -LiteralPath $ReleaseVodka)) { Arreter "-ReleaseVodka : introuvable : $ReleaseVodka" }
# La precedente telle qu'elle est sur GitHub (rangee par la publication) : c'est a elle que la nouvelle se compare.
$rangee = Join-Path $Racine ('maj-hnh\publications-github\' + $nomPrec)
foreach ($n in 'hnh-publication.json', 'hnh-publication-vodka.json') { if (-not (Test-Path -LiteralPath (Join-Path $rangee $n))) { Arreter "la precedente n'est pas rangee sur ce PC : manque $rangee\$n" } }
$mPrec = Lire-Json (Join-Path $rangee 'hnh-publication.json')
if ([string]$mPrec.version -ne $nomPrec) { Arreter "la precedente rangee n'est pas $nomPrec" }

if (-not $Version) {
    $jour = Get-Date -Format 'yyyy.MM.dd'
    $connus = @($nomPrec)
    $dp = Join-Path $Racine 'maj-hnh\publications-github'
    if (Test-Path -LiteralPath $dp) { $connus += @(Get-ChildItem -LiteralPath $dp -Directory | Where-Object { $_.Name -match '^HNH-\d{4}\.\d{2}\.\d{2}\.\d+$' } | ForEach-Object { $_.Name }) }
    $n = 1 + (@($connus | Where-Object { $_ -like "HNH-$jour.*" } | ForEach-Object { [int]($_.Split('.')[-1]) }) + 0 | Measure-Object -Maximum).Maximum
    $Version = "HNH-$jour.$n"
}
if ($Version -notmatch '^HNH-\d{4}\.\d{2}\.\d{2}\.\d+$') { Arreter "-Version : HNH-AAAA.MM.JJ.N attendu ($Version)" }
if ((Ordre-Publication $Version) -le (Ordre-Publication $nomPrec)) { Arreter "-Version $Version ne suit pas la precedente $nomPrec" }

$forme = $(if ($AvecArchives) { $(if ($AvecLarpCity) { 'avec-archives-et-larpcity' } else { 'avec-archives' }) } else { 'sans-archive-tierce' })
$dossier = Join-Path $(if ($Simuler) { Join-Path $Sortie 'simulations' } else { $Sortie }) ($Version + '-' + $forme)
if (Test-Path -LiteralPath $dossier) { Remove-Item -LiteralPath $dossier -Recurse -Force }
New-Item -ItemType Directory -Force $dossier | Out-Null
$script:journal = Join-Path $dossier 'preparer-release.txt'
Noter ("preparer-release.ps1, le " + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + " : publication $Version (precedente $nomPrec), launcher $versionExe (sha256 $shaExe, $tailleExe octets), forme : $forme" + $(if ($Simuler) { ' ; SIMULATION' } else { '' }))
Noter '   Rien ne part : ce script ne lit ni n''ecrit rien sur GitHub.'

# 1. La publication, signee par le nouveau launcher, depuis le paquet du build de la precedente.
$prep = Join-Path $dossier 'preparation'
$donnees = Join-Path $dossier 'donnees'
$res = Join-Path $dossier 'preparation-resultat.txt'
New-Item -ItemType Directory -Force $donnees | Out-Null
$a = @('--preparer-setup', $prep, '--vodka', $paquet, '--version', $Version, '--cle-windows', '--sans-zip', '--exe-launcher', $exePlein,
    '--vodka-officiel', $officiel.FullName, '--precedente', $nomPrec, '--donnees', $donnees, '--resultat', $res)
$jeuDossier = Join-Path $Racine 'jeu'
if (Test-Path -LiteralPath (Join-Path $jeuDossier 'MicrosoftGame.Config')) { $a += @('--jeu', $jeuDossier) }
$t0 = Get-Date
$codeP = Lancer-Launcher $a $dossier
$texteRes = $(if (Test-Path -LiteralPath $res) { (Get-Content -LiteralPath $res -Encoding UTF8 | Select-Object -First 1) } else { 'pas de resultat' })
Noter ("1. publication $Version signee par le launcher $versionExe : code $codeP en " + [int]((Get-Date) - $t0).TotalSeconds + ' s ; ' + $texteRes)
if ($codeP -ne 0) { Arreter '1. la preparation de la publication a echoue : rien n''est pret' }
$pub = Join-Path $prep ('HNH-Setup\paquet\' + $Version)
foreach ($n in 'hnh-publication.json', 'hnh-publication.sig', 'hnh-publication-vodka.json', 'hnh-publication-vodka.sig') { if (-not (Test-Path -LiteralPath (Join-Path $pub $n))) { Arreter "1. manque dans la publication : $n" } }
$mNouv = Lire-Json (Join-Path $pub 'hnh-publication.json')
if ([string]$mNouv.version -ne $Version -or [string]$mNouv.precedente -ne $nomPrec) { Arreter ('1. la publication preparee dit ' + $mNouv.version + ' / precedente ' + $mNouv.precedente) }
if ([string]$mNouv.launcher_version -ne $versionExe) { Arreter ('1. la publication preparee porte le launcher ' + $mNouv.launcher_version + ', pas ' + $versionExe) }

# 2. Seul le launcher change : memes fichiers, memes SHA-256 que la precedente (vodka.exe compris).
$differences = New-Object System.Collections.Generic.List[string]
$nFichiers = 0
foreach ($nomM in @('hnh-publication.json', 'hnh-publication-vodka.json')) {
    $m1 = Lire-Json (Join-Path $rangee $nomM)
    $m2 = Lire-Json (Join-Path $pub $nomM)
    $t1 = @{}
    foreach ($f in @($m1.fichiers)) { $t1[[string]$f.chemin] = [string]$f.sha256 }
    $t2 = @{}
    foreach ($f in @($m2.fichiers)) { $t2[[string]$f.chemin] = [string]$f.sha256; $nFichiers++ }
    foreach ($k in @($t1.Keys + $t2.Keys | Sort-Object -Unique)) {
        if ($k -match '(?i)^HNH[ .]Launcher\.exe$') { continue }
        if (-not $t2.ContainsKey($k)) { $differences.Add("$nomM : $k n'est plus la") }
        elseif (-not $t1.ContainsKey($k)) { $differences.Add("$nomM : $k est nouveau") }
        elseif ($t1[$k] -ne $t2[$k]) { $differences.Add("$nomM : $k a change") }
    }
}
$exeJeu = @(@($mNouv.fichiers) | Where-Object { [string]$_.chemin -match '(?i)(^|/)vodka\.exe$' }) | Select-Object -First 1
$shaJeu = $(if ($exeJeu) { [string]$exeJeu.sha256 } else { '' })
Noter ("2. compare a $nomPrec : " + $nFichiers + ' entrees dans les deux manifestes ; hors launcher, ' + $differences.Count + ' difference(s) ; vodka.exe ' + $shaJeu + $(if ($shaJeu -eq [string]$e.exe_sha256) { ' (le meme que ' + $nomPrec + ')' } else { ' (PAS celui de ' + $nomPrec + ')' }))
foreach ($d in $differences) { Noter "   DIFFERENCE : $d" }
# (16 dec. 2026) -DifferencesVoulues : les seules differences admises, nommees mot pour mot ; toute autre, ou une qui manque, arrete.
foreach ($v in @($DifferencesVoulues | Where-Object { $_ })) {
    if (-not $differences.Remove($v)) { Arreter "2. difference annoncee et pas trouvee : $v" }
    Noter "   difference voulue, admise : $v"
}
if ($differences.Count -gt 0 -or $shaJeu -ne [string]$e.exe_sha256) { Arreter '2. le build du jeu ne devait pas changer : rien n''est pret' }
$lanceurManifeste = @(@($mNouv.fichiers) | Where-Object { [string]$_.chemin -match '(?i)^HNH[ .]Launcher\.exe$' }) | Select-Object -First 1
if ($null -eq $lanceurManifeste -or [string]$lanceurManifeste.sha256 -ne $shaExe) { Arreter '2. le launcher du manifeste n''est pas l''exe donne' }

# 2 bis. La release rangee : les manifestes, leurs signatures et les seuls contenus "depot" (ceux qui partent), copies hors
# de la preparation (qui porte aussi les fichiers officiels de VODKA et les runtimes, pour le pack HNH-Setup : jamais
# publies). C'est ce dossier que publier.ps1 recoit (-Publication), audite, envoie, puis range sur ce PC.
$pubRel = Join-Path (Join-Path $dossier 'release') $Version
New-Item -ItemType Directory -Force $pubRel | Out-Null
foreach ($n in 'hnh-publication.json', 'hnh-publication.sig', 'hnh-publication-vodka.json', 'hnh-publication-vodka.sig') { Copy-Item -LiteralPath (Join-Path $pub $n) -Destination (Join-Path $pubRel $n) }
$vusR = @{}
foreach ($nomM in @('hnh-publication.json', 'hnh-publication-vodka.json')) {
    $m = Lire-Json (Join-Path $pub $nomM)
    foreach ($f in @($m.fichiers)) {
        if ((Source-De $f) -ne 'depot') { continue }
        $s = [string]$f.sha256
        if ($s -cnotmatch '^[0-9a-f]{64}$') { Arreter ('2 bis. empreinte illisible dans ' + $nomM + ' : ' + $f.chemin) }
        if ($vusR.ContainsKey($s)) { continue }
        $vusR[$s] = $true
        if (-not (Test-Path -LiteralPath (Join-Path $pub $s))) { Arreter ('2 bis. contenu absent de la preparation : ' + $f.chemin) }
        Copy-Item -LiteralPath (Join-Path $pub $s) -Destination (Join-Path $pubRel $s)
    }
}
Noter ("2 bis. release rangee dans $pubRel : " + $vusR.Count + ' contenus "depot" (les seuls qui partent), les 2 manifestes et leurs signatures')
$pub = $pubRel

# 3. La forme "avec archives" : le pack coop, prepare par le launcher, reverifie ici par une liste exacte.
$coop = Join-Path $dossier 'coop'
$fichiersCoop = New-Object System.Collections.Generic.List[object]
if ($AvecArchives) {
    $resC = Join-Path $dossier 'preparation-coop-resultat.txt'
    $a = @('--preparer-coop', $coop, '--archives', $ArchivesCoop, '--cle-windows', '--donnees', $donnees, '--resultat', $resC)
    if ($AvecLarpCity) { $a += '--avec-larpcity' }
    $codeC = Lancer-Launcher $a $dossier
    $texteC = $(if (Test-Path -LiteralPath $resC) { (Get-Content -LiteralPath $resC -Encoding UTF8 | Select-Object -First 1) } else { 'pas de resultat' })
    Noter "3. pack coop : code $codeC ; $texteC"
    if ($codeC -ne 0) { Arreter '3. la preparation du pack coop a echoue : rien n''est pret' }
    # (Les valeurs de la revue de securite du mod, journal\atelier\revues\revue-securite-coop-1512.md, C1 : les memes que
    # celles du launcher, ecrites ici une seconde fois, a la main.)
    $attendusCoop = @(
        @{ Nom = 'd0de64e46e6bf94604fb63b93d0cbfb317afed0f3459c5cfbc023a9eb6982220'; Taille = 8591389; Quoi = '4PlayersCoop-v1.1.0-Windows-x64.zip (archive d''origine du mod, non modifiee)' },
        @{ Nom = 'ec066c88432460f7bdad643d4012c275e16d980a36bfcebdeb80ce75ab67ff91'; Taille = 47670757; Quoi = '4PlayersCoop-v1.1.0-Corresponding-Source.zip (source correspondante, non modifiee)' }
    )
    if ($AvecLarpCity) { $attendusCoop += @{ Nom = 'fedad17e1312dbd43ced5534c3f766c4b52fd7abc42a477ed6ff1cb60e022f67'; Taille = 133985603; Quoi = 'larp-v1.2.4-windows-FULL.zip (archive d''origine de LarpCity, non modifiee)' } }
    foreach ($x in $attendusCoop) {
        $f = Join-Path $coop $x.Nom
        if (-not (Test-Path -LiteralPath $f) -or (Get-Item -LiteralPath $f).Length -ne [long]$x.Taille -or (Sha $f) -ne $x.Nom) { Arreter ('3. le pack coop n''a pas ' + $x.Quoi) }
        $fichiersCoop.Add([pscustomobject]@{ Nom = $x.Nom; Fichier = $f; Taille = [long]$x.Taille; Quoi = $x.Quoi; Sha = $x.Nom })
    }
    foreach ($n in @('COOP-SOURCES.txt', 'hnh-coop-4joueurs.sig', 'hnh-coop-4joueurs.json')) {
        $f = Join-Path $coop $n
        if (-not (Test-Path -LiteralPath $f)) { Arreter "3. manque dans le pack coop : $n" }
        $quoi = $(if ($n -like '*.sig') { 'signature de la liste du coop' } elseif ($n -like '*.json') { 'la liste du coop (signee)' } else { 'ce que c''est, auteurs, licences, origines, ou est le code source' })
        $fichiersCoop.Add([pscustomobject]@{ Nom = $n; Fichier = $f; Taille = (Get-Item -LiteralPath $f).Length; Quoi = $quoi; Sha = (Sha $f) })
    }
    $trop = @(Get-ChildItem -LiteralPath $coop -File | Where-Object { @($fichiersCoop | ForEach-Object { $_.Nom }) -notcontains $_.Name })
    if ($trop.Count -gt 0) { Arreter ('3. le pack coop a un fichier de trop : ' + (($trop | ForEach-Object { $_.Name }) -join ', ')) }
    $lc = Lire-Json (Join-Path $coop 'hnh-coop-4joueurs.json')
    $dansRelease = @(@($lc.archives) | Where-Object { $_.release } | ForEach-Object { [string]$_.sha256 } | Sort-Object)
    if (($dansRelease -join ',') -ne ((@($attendusCoop | ForEach-Object { $_.Nom }) | Sort-Object) -join ',')) { Arreter '3. la liste du coop ne dit pas les memes archives que le pack' }
    Noter ('   pack coop reverifie : ' + $fichiersCoop.Count + ' fichiers ; la liste du coop annonce ' + $dansRelease.Count + ' archive(s) dans la release')
} else { Noter '3. forme "sans archive tierce" : rien du coop dans la release (le launcher porte sa liste : le mod chez son auteur ou en fichier local, LarpCity en fichier local)' }

# 4. Les audits : un seul blocage, et rien n'est pret.
$notes = Join-Path $ici 'ressources\notes-release.md'
$c = Lancer-Python @($audit, '--publication', $pub, '--json', (Join-Path $dossier 'audit-publication.json'), '--release-vodka', $ReleaseVodka, '--paragraphe7', '--sources', $zipCs)
Noter ("4. audit de la publication et du code source : code $c ; " + (Verdict))
if ($c -ne 0) { Arreter '4. l''audit bloque un contenu de la publication' }
$c = Lancer-Python @($audit, '--actif', $exePlein, '--actif', $notes, '--json', (Join-Path $dossier 'audit-release.json'))
Noter ("4. audit du launcher et du modele des notes : code $c ; " + (Verdict))
if ($c -ne 0) { Arreter '4. l''audit bloque le launcher ou les notes' }
$c = Lancer-Python (@($controleNoms, '--paquet', $pub) + $compteNoms)
Noter ("4. mots interdits dans la publication : code $c ; " + (Verdict))
if ($c -ne 0) { Arreter '4. mots interdits dans la publication' }
$argsNoms = @($controleNoms, '--exe', $exePlein, '--texte', $notes)
if ($AvecArchives) { $argsNoms += @('--texte', (Join-Path $coop 'COOP-SOURCES.txt'), '--texte', (Join-Path $coop 'hnh-coop-4joueurs.json')) }
$c = Lancer-Python ($argsNoms + $compteNoms)
Noter ("4. mots interdits dans le launcher, les notes" + $(if ($AvecArchives) { ', COOP-SOURCES.txt et la liste du coop' } else { '' }) + " : code $c ; " + (Verdict))
if ($c -ne 0) { Arreter '4. mots interdits dans le launcher, les notes ou les textes du coop' }
if ($AvecArchives) {
    $c = Lancer-Python @($audit, '--actif', (Join-Path $coop 'COOP-SOURCES.txt'), '--actif', (Join-Path $coop 'hnh-coop-4joueurs.json'), '--actif', (Join-Path $coop 'hnh-coop-4joueurs.sig'), '--json', (Join-Path $dossier 'audit-coop.json'))
    Noter ("4. audit des textes du coop (COOP-SOURCES.txt, liste et signature) : code $c ; " + (Verdict))
    if ($c -ne 0) { Arreter '4. l''audit bloque un texte du coop' }
    Noter '   ATTENTION : les archives d''origine ne passent pas par audit-depot.py (il refuse toute archive dans une release, D6) : elles ne sont admises que par leur empreinte exacte, et seulement si le joueur l''a dit, apres le controle du contenu'
}

# 5. Ce que la release porterait : la liste exacte, dans l'ordre d'envoi (les manifestes en dernier).
$attendus = New-Object System.Collections.Generic.List[object]
$vus = @{}
foreach ($nomM in @('hnh-publication.json', 'hnh-publication-vodka.json')) {
    $m = Lire-Json (Join-Path $pub $nomM)
    foreach ($f in @($m.fichiers)) {
        if ((Source-De $f) -ne 'depot') { continue }
        $s = [string]$f.sha256
        if ($vus.ContainsKey($s)) { continue }
        $vus[$s] = $true
        $cfi = Join-Path $pub $s
        if (-not (Test-Path -LiteralPath $cfi) -or (Get-Item -LiteralPath $cfi).Length -ne [long]$f.taille -or (Sha $cfi) -ne $s) { Arreter ('5. contenu absent ou abime dans la publication : ' + $f.chemin) }
        # (Le launcher part deux fois, comme dans les releases precedentes : ici sous son empreinte, pour la mise a jour par
        # le launcher ; plus bas sous son nom, HNH.Launcher.exe, pour un PC neuf.)
        $quoi = [string]$f.chemin + $(if ([string]$f.chemin -match '(?i)^HNH[ .]Launcher\.exe$') { ' ' + $versionExe + ' (pour la mise a jour par le launcher)' } else { '' })
        $attendus.Add([pscustomobject]@{ Nom = $s; Fichier = $cfi; Taille = [long]$f.taille; Quoi = $quoi; Sha = $s })
    }
}
$attendus.Add([pscustomobject]@{ Nom = [IO.Path]::GetFileName($zipCs); Fichier = $zipCs; Taille = (Get-Item -LiteralPath $zipCs).Length; Quoi = 'code source de vodka.exe (GPL-3.0), le meme que ' + $nomPrec; Sha = [string]$e.code_source_sha256 })
foreach ($x in $fichiersCoop) { if ($x.Nom -notlike 'hnh-coop-4joueurs.*') { $attendus.Add($x) } }
$attendus.Add([pscustomobject]@{ Nom = 'HNH.Launcher.exe'; Fichier = $exePlein; Taille = $tailleExe; Quoi = 'HNH Launcher.exe ' + $versionExe + ' (sous son nom, pour un PC neuf)'; Sha = $shaExe })
foreach ($x in $fichiersCoop) { if ($x.Nom -like 'hnh-coop-4joueurs.sig') { $attendus.Add($x) } }
foreach ($x in $fichiersCoop) { if ($x.Nom -like 'hnh-coop-4joueurs.json') { $attendus.Add($x) } }
foreach ($x in @('hnh-publication-vodka.sig', 'hnh-publication-vodka.json', 'hnh-publication.sig', 'hnh-publication.json')) {
    $fx = Join-Path $pub $x
    $attendus.Add([pscustomobject]@{ Nom = $x; Fichier = $fx; Taille = (Get-Item -LiteralPath $fx).Length; Quoi = $(if ($x -like '*.sig') { 'signature' } else { 'manifeste signe' }); Sha = (Sha $fx) })
}
$total = ($attendus | Measure-Object -Property Taille -Sum).Sum
$liste = Join-Path $dossier 'liste-release.txt'
$lignes = @("Release du launcher $versionExe (publication $Version, precedente $nomPrec), forme : $forme", ("" + $attendus.Count + " fichiers, $total octets"), 'nom | octets | sha256 | ce que c''est')
foreach ($x in $attendus) { $lignes += ($x.Nom + ' | ' + $x.Taille + ' | ' + $x.Sha + ' | ' + $x.Quoi) }
[IO.File]::WriteAllLines($liste, $lignes, (New-Object System.Text.ASCIIEncoding))
Noter ("5. la release porterait " + $attendus.Count + " fichiers, $total octets (liste : $liste) :")
foreach ($x in $attendus) { Noter ('   ' + $x.Nom + ' | ' + $x.Taille + ' | ' + $x.Sha + ' | ' + $x.Quoi) }
$memesNoms = @($attendus | Where-Object { $_.Nom -notmatch '^[0-9a-f]{64}$' } | ForEach-Object { $_.Nom })
Noter ('   noms qui ne sont pas un SHA-256 : ' + ($memesNoms -join ', '))

# 5 bis. Aucun chemin de ce PC dans ce qui part (nos fichiers ; les archives du mod sont celles de leur auteur, par leur empreinte).
$argsChemins = @($controleChemins)
foreach ($x in $attendus) {
    if ($x.Quoi -like '*archive d''origine*' -or $x.Quoi -like '*source correspondante*') { continue }
    $argsChemins += @($(if ($x.Nom -eq 'HNH.Launcher.exe') { '--launcher' } else { '--fichier' }), $x.Fichier)
}
$argsChemins += @('--fichier', $notes)
$c = Lancer-Python $argsChemins
Noter ("5 bis. chemins de ce PC dans ce qui part (controle-chemins.py) : code $c ; " + (Verdict))
if ($c -ne 0) { Arreter '5 bis. un chemin de ce PC est dans ce qui part, ou le controle n''a pas tout lu' }

# 6. La commande de publication (jamais lancee d'ici).
$commitTexte = $(if ($Commit) { $Commit } else { '<commit>' })
$cmd = 'powershell -NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $ici 'publier.ps1') + '" -Version ' + $versionExe + ' -GitHub -Publication "' + $pub + '" -Sources "' + $zipCs + '" -ReleaseVodka "' + $ReleaseVodka + '" -Exe "' + $exePlein + '" -Commit ' + $commitTexte + $(if ($AvecArchives) { ' -Coop "' + $coop + '"' } else { '' }) + $(if ($AvecLarpCity) { ' -CoopAvecLarpCity' } else { '' })
$texteCmd = @(
    "Publication du launcher $versionExe (publication $Version, forme : $forme) : la commande exacte.",
    'ETAT : PAS PUBLIEE. Le chef de projet la lance apres la relecture et le controle qualite, avec l''accord du joueur.',
    '',
    $cmd,
    '',
    '(La meme avec -Simuler a la fin dit seulement ce qu''elle ferait ; elle fait alors une seule lecture sur GitHub, sans identifiants : git ls-remote de main et des tags.)',
    "La release s'appellerait v$versionExe (c'est publier.ps1 qui nomme la release d'un nouveau launcher) ; elle porte la publication $Version.",
    ("Ce qui part : " + $attendus.Count + " fichiers, $total octets (liste-release.txt, a cote).")
)
[IO.File]::WriteAllLines((Join-Path $dossier 'COMMANDE-PUBLICATION.txt'), $texteCmd, (New-Object System.Text.ASCIIEncoding))
Noter '6. la commande de publication (jamais lancee d''ici) :'
Noter ('   ' + $cmd)
Noter ("PRET" + $(if ($Simuler) { ' (SIMULATION)' } else { '' }) + " : rien n'a ete lu ni ecrit sur GitHub. Dossier : $dossier")
Remettre-Environnement
exit 0
