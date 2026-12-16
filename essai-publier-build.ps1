# Essai de publier-build.ps1 -GitHub, sans GitHub. Ecrit par Claude pour HNH le 14 dec. 2026. ASCII uniquement.
#
# Un faux gh (gh-essai.cmd et gh-essai.ps1, ecrits dans le dossier d'essai) a la place du vrai ; une racine d'essai dont
# maj-hnh\publications-github porte une copie de la publication precedente ; le launcher de cette precedente prepare et
# signe pour de vrai (priorite Idle, coeurs 16 a 31), comme pour une vraie publication. Rien ne va sur Internet ; le vrai
# gh, sa connexion (outil\gh) et les vrais dossiers (maj-hnh, rapports, D:\HNH-publier-build hors essai) ne servent pas.
#
#  1. la derniere release du faux GitHub n'est pas une publication de ce PC : arret, rien d'ecrit sur GitHub ;
#  2. un envoi coupe apres 5 fichiers : arret, la release reste en brouillon ;
#  3. la meme commande : reprise de la meme publication, tout envoye (les manifestes en dernier), publiee et "latest",
#     la derniere release relue, la publication rangee dans maj-hnh\publications-github ;
#  4. la meme commande encore : rien de nouveau, arret, aucune release de plus ;
#  5. les garde-fous : le vrai gh avec un depot d'essai ; un faux gh avec un autre depot ; un faux gh avec la vraie
#     racine ; -Simuler et -GitHub ensemble ; aucun appel a gh pour ces refus.
#  6. (1.7.1, revue de la 1.7.1, B1) l'ordre avec la publication du launcher : une autre racine, un autre travail et un
#     autre etat du faux gh, ou v1.7.0 (HNH-2026.12.14.1) est la derniere release et la publication du launcher 1.7.1
#     (une copie de la vraie, -Lanceur171) est preparee dans journal\atelier\release-1.7.1 : le build seul avant elle
#     est refuse, le meme refus avec -Simuler et avec -GitHub, rien sur GitHub ; puis la 1.7.1 publiee (sa release, la
#     derniere ; sa publication rangee, comme publier.ps1 le fait) : -Simuler et -GitHub prennent le meme nom, apres le
#     sien, avec elle pour precedente ; la release du build seul est la derniere.
#  7. (14 dec., base 0.7.1) la ligne de la console refaite par tools\faire-launch-banc.ps1 (et installer-build-hnh.ps1),
#     hors du bloc HNH-REGLAGES : "Write-Host ('HNH build sur VODKA 0.7.1 (skuza) : '" au lieu de "Write-Host ('VODKA
#     0.6.3 (skuza) : '". Avec -Simuler, sur la racine des essais 1 a 4 : le launch-banc fait par l'outil passe et part
#     tel quel ; cette ligne avec une autre difference hors du bloc, ou un autre texte a sa place, est refuse.
#  8. (14 dec.) un build compile sans --remap-path-prefix (des chemins de ce PC dans vodka.exe, -BuildAvecChemins) :
#     refuse a l'etape 5 ter (controle-chemins.py), avec -Simuler comme avec -GitHub ; rien sur GitHub, et le nom du
#     compte Windows ne s'affiche pas. Les essais 1 a 7 prennent donc un build compile sans ces chemins : -Build, par
#     defaut le plus recent de builds-banc\*-remap-*.
# -Seul8 : l'essai 8 seul (sans build propre : -Build n'est pas lu), apres la publication precedente mise en derniere
# release du faux GitHub, comme a la fin de l'essai 1.
# Code de sortie : 0 si tout est bon, 1 sinon.
param(
    [string]$Dossier = 'D:\HNH-publier-build\essai',
    [string]$Precedente = 'C:\GTA6-PC\journal\atelier\release-1.7.0\HNH-2026.12.14.1',
    [string]$Build = '',
    [string]$BuildAvecChemins = 'C:\GTA6-PC\builds-banc\point-etape-ea287c37',
    [string]$LaunchBanc = 'C:\GTA6-PC\journal\atelier\point-etape-071\launch-banc-point-etape.ps1',
    [string]$Lanceur171 = 'C:\GTA6-PC\journal\atelier\release-1.7.1\HNH-2026.12.14.2',
    [string]$FaireLaunchBanc = 'C:\GTA6-PC\tools\faire-launch-banc.ps1',
    [switch]$Seul8
)
$ErrorActionPreference = 'Stop'
$ici = $PSScriptRoot
$script:bons = 0
$script:echecs = 0
function Ecrire([string]$t) { Write-Host $t }
function Verif([string]$nom, [bool]$ok, [string]$detail = '') {
    if ($ok) { $script:bons++; Ecrire ('  bon    : ' + $nom) } else { $script:echecs++; Ecrire ('  ECHEC  : ' + $nom + $(if ($detail) { ' : ' + $detail } else { '' })) }
}
$Dossier = [IO.Path]::GetFullPath($Dossier).TrimEnd('\')
if ($Dossier -notlike 'D:\HNH-publier-build\essai*') { Ecrire "ARRET : le dossier d'essai doit etre sous D:\HNH-publier-build\essai : $Dossier"; exit 1 }
if (@(Get-Process -Name vodka -ErrorAction SilentlyContinue).Count -gt 0) { Ecrire 'ARRET : le jeu tourne'; exit 1 }
# (14 dec.) Un build sans chemins de ce PC (l'etape 5 ter refuse les autres) : par defaut le plus recent des remap.
if (-not $Build -and -not $Seul8) {
    $Build = [string](@(Get-ChildItem -LiteralPath 'C:\GTA6-PC\builds-banc' -Directory -Filter '*-remap-*' | Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'BUILD.txt') } | Sort-Object LastWriteTime -Descending | ForEach-Object { $_.FullName }) | Select-Object -First 1)
    if (-not $Build) { Ecrire 'ARRET : aucun build compile sans les chemins de ce PC (C:\GTA6-PC\builds-banc\*-remap-*) : le donner avec -Build'; exit 1 }
}
Ecrire ('build des essais 1 a 7 : ' + $Build + ' ; build avec des chemins (essai 8) : ' + $BuildAvecChemins)
if (Test-Path -LiteralPath $Dossier) { Remove-Item -LiteralPath $Dossier -Recurse -Force }
$racine = Join-Path $Dossier 'racine'
$pubs = Join-Path $racine 'maj-hnh\publications-github'
$travail = Join-Path $Dossier 'travail'
$rapports = Join-Path $Dossier 'rapports'
$faux = Join-Path $Dossier 'faux-gh'
$etat = Join-Path $faux 'etat'
$config = Join-Path $Dossier 'gh-config'
New-Item -ItemType Directory -Force $pubs, $travail, $rapports, $etat, $config | Out-Null
$nomPrec = Split-Path -Leaf $Precedente
Copy-Item -LiteralPath $Precedente -Destination (Join-Path $pubs $nomPrec) -Recurse
# La release officielle de VODKA, comme la vraie (son chemin par defaut est sous -Travail).
$zipVrai = 'D:\HNH-publier-build\vodka-officiel\0.7.1\vodka-win64.zip'
New-Item -ItemType Directory -Force (Join-Path $travail 'vodka-officiel\0.7.1') | Out-Null
Copy-Item -LiteralPath $zipVrai -Destination (Join-Path $travail 'vodka-officiel\0.7.1\vodka-win64.zip')

# Ce qui ne doit pas changer.
function Etat-Reel {
    $l = @()
    foreach ($d in @('C:\GTA6-PC\maj-hnh\publications-github', 'C:\GTA6-PC\journal\atelier\launcher\publications', 'D:\HNH-publier-build\publications')) {
        if (Test-Path -LiteralPath $d) { $l += @(Get-ChildItem -LiteralPath $d | ForEach-Object { $_.Name }) }
    }
    return ($l -join '|')
}
$avantReel = Etat-Reel

# Le faux gh : un .cmd (comme gh.exe pour PowerShell) et son script ; son etat dans HNH_ESSAI_GH_ETAT.
$ghFaux = Join-Path $faux 'gh-essai.cmd'
[IO.File]::WriteAllText($ghFaux, "@echo off`r`npowershell -NoProfile -ExecutionPolicy Bypass -File `"%~dp0gh-essai.ps1`" %*`r`nexit /b %ERRORLEVEL%`r`n", (New-Object System.Text.ASCIIEncoding))
$scriptFaux = @'
# Faux gh de essai-publier-build.ps1 (jamais le vrai) : release list, download, view, create, upload et edit.
$ErrorActionPreference = 'Continue'
$etat = $env:HNH_ESSAI_GH_ETAT
$a = @($args | ForEach-Object { [string]$_ })
Add-Content -LiteralPath (Join-Path $etat 'trace.txt') -Encoding UTF8 -Value (($a -join ' | ') + ' || GH_CONFIG_DIR=' + $env:GH_CONFIG_DIR + ' || GH_PROMPT_DISABLED=' + $env:GH_PROMPT_DISABLED)
function Erreur([string]$t) { [Console]::Error.WriteLine($t); exit 1 }
function Option([string]$nom) { for ($i = 0; $i -lt $a.Count - 1; $i++) { if ($a[$i] -eq $nom) { return $a[$i + 1] } }; return $null }
function Lire([string]$tag) { $f = Join-Path $etat ('release-' + $tag + '.json'); if (Test-Path -LiteralPath $f) { return ([IO.File]::ReadAllText($f) | ConvertFrom-Json) }; return $null }
function Toutes { return @(Get-ChildItem -LiteralPath $etat -Filter 'release-*.json' | ForEach-Object { [IO.File]::ReadAllText($_.FullName) | ConvertFrom-Json }) }
function Garder($r) { [IO.File]::WriteAllText((Join-Path $etat ('release-' + $r.tagName + '.json')), ($r | ConvertTo-Json -Depth 5), (New-Object System.Text.UTF8Encoding($false))) }
function Joindre($r, [string]$spec) {
    $i = $spec.LastIndexOf('#'); $chemin = $spec; $etiquette = ''
    if ($i -gt 0) { $chemin = $spec.Substring(0, $i); $etiquette = $spec.Substring($i + 1) }
    if (-not (Test-Path -LiteralPath $chemin)) { Erreur ('fichier introuvable : ' + $chemin) }
    $nom = [IO.Path]::GetFileName($chemin).Replace(' ', '.')
    $d = Join-Path $etat ('fichiers-' + $r.tagName)
    New-Item -ItemType Directory -Force $d | Out-Null
    Copy-Item -LiteralPath $chemin -Destination (Join-Path $d $nom) -Force
    $f = [pscustomobject]@{ name = $nom; label = $etiquette; size = (Get-Item -LiteralPath $chemin).Length; state = 'uploaded' }
    $r.assets = @(@($r.assets | Where-Object { $_ -and $_.name -ne $nom }) + $f)
    Add-Content -LiteralPath (Join-Path $etat ('ordre-' + $r.tagName + '.txt')) -Encoding UTF8 -Value $nom
}
if ($a.Count -lt 2 -or $a[0] -ne 'release') { Erreur ('faux gh : commande inconnue : ' + ($a -join ' ')) }
if ($a[1] -eq 'list') {
    Write-Output (@(Toutes | ForEach-Object { [pscustomobject]@{ tagName = $_.tagName; isDraft = $_.isDraft; isLatest = $_.isLatest; isPrerelease = $false } }) | ConvertTo-Json -Depth 3 -Compress)
    exit 0
}
$tag = $a[2]
switch ($a[1]) {
    'download' {
        $p = Option '--pattern'; $d = Option '--dir'
        $f = Join-Path $etat ('fichiers-' + $tag + '\' + $p)
        if (-not (Test-Path -LiteralPath $f)) { Erreur 'no assets match the file pattern' }
        New-Item -ItemType Directory -Force $d | Out-Null
        Copy-Item -LiteralPath $f -Destination (Join-Path $d $p) -Force
        exit 0
    }
    'view' {
        $r = Lire $tag
        if ($null -eq $r) { Erreur 'release not found' }
        Write-Output ($r | ConvertTo-Json -Depth 5 -Compress)
        exit 0
    }
    'create' {
        if (Lire $tag) { Erreur 'HTTP 422: Validation Failed (already_exists)' }
        $r = [pscustomobject]@{ tagName = $tag; isDraft = ($a -contains '--draft'); isLatest = $false; target = (Option '--target'); url = ('https://github.invalid/' + (Option '--repo') + '/releases/tag/' + $tag); title = (Option '--title'); assets = @() }
        $notes = Option '--notes-file'
        if ($notes) { Copy-Item -LiteralPath $notes -Destination (Join-Path $etat ('notes-' + $tag + '.md')) -Force }
        Garder $r
        Write-Output $r.url
        exit 0
    }
    'upload' {
        $r = Lire $tag; if ($null -eq $r) { Erreur 'release not found' }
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
        if ($a -contains '--draft=false') { $r.isDraft = $false; Add-Content -LiteralPath (Join-Path $etat ('ordre-' + $tag + '.txt')) -Encoding UTF8 -Value 'PUBLIEE' }
        if ($a -contains '--latest') {
            foreach ($x in @(Toutes)) { if ($x.tagName -ne $tag -and $x.isLatest) { $x.isLatest = $false; Garder $x } }
            $r.isLatest = $true
        }
        Garder $r; Write-Output $r.url; exit 0
    }
}
Erreur ('faux gh : commande inconnue : ' + ($a -join ' '))
'@
[IO.File]::WriteAllText((Join-Path $faux 'gh-essai.ps1'), $scriptFaux, (New-Object System.Text.ASCIIEncoding))
function Release([string]$tag) { $f = Join-Path $etat ('release-' + $tag + '.json'); if (Test-Path -LiteralPath $f) { return ([IO.File]::ReadAllText($f) | ConvertFrom-Json) }; return $null }
function Nouvelle-Release([string]$tag, [string]$manifeste, [bool]$derniere) {
    $d = Join-Path $etat ('fichiers-' + $tag)
    New-Item -ItemType Directory -Force $d | Out-Null
    Copy-Item -LiteralPath $manifeste -Destination (Join-Path $d 'hnh-publication.json') -Force
    $r = [pscustomobject]@{ tagName = $tag; isDraft = $false; isLatest = $derniere; url = ''; assets = @([pscustomobject]@{ name = 'hnh-publication.json'; size = (Get-Item -LiteralPath $manifeste).Length; state = 'uploaded' }) }
    [IO.File]::WriteAllText((Join-Path $etat ('release-' + $tag + '.json')), ($r | ConvertTo-Json -Depth 5), (New-Object System.Text.UTF8Encoding($false)))
}
function Trace { $f = Join-Path $etat 'trace.txt'; if (Test-Path -LiteralPath $f) { return @([IO.File]::ReadAllLines($f)) }; return @() }

# publier-build.ps1 dans sa propre console (son "exit" ne ferme pas l'essai), avec l'etat du faux gh.
$publier = Join-Path $ici 'publier-build.ps1'
$communs = @('-GitHub', '-Gh', $ghFaux, '-GhConfig', $config, '-Depot', 'essai/hnh-essai', '-Racine', $racine, '-Travail', $travail, '-Rapports', $rapports, '-Build', $Build, '-LaunchBanc', $LaunchBanc)
function Publier([string]$nom, [string[]]$a) {
    $out = Join-Path $Dossier ("sortie-$nom.txt")
    $env:HNH_ESSAI_GH_ETAT = $etat
    $p = Start-Process -FilePath 'powershell.exe' -ArgumentList (@('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $publier) + ($a | ForEach-Object { '"' + $_ + '"' })) -RedirectStandardOutput $out -RedirectStandardError ($out + '.err') -WindowStyle Hidden -PassThru
    $null = $p.Handle
    try { $p.PriorityClass = 'BelowNormal'; $p.ProcessorAffinity = [IntPtr][long]4294901760 } catch { }
    if (-not $p.WaitForExit(900 * 1000)) { Stop-Process -Id $p.Id -Force; return [pscustomobject]@{ Code = -1; Texte = 'delai depasse' } }
    $t = ''
    if (Test-Path -LiteralPath $out) { $t = [IO.File]::ReadAllText($out) }
    if (Test-Path -LiteralPath ($out + '.err')) { $t += [IO.File]::ReadAllText($out + '.err') }
    Ecrire ("  ($nom : code " + $p.ExitCode + ')')
    return [pscustomobject]@{ Code = $p.ExitCode; Texte = $t }
}

Ecrire ('essai-publier-build.ps1, le ' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' : ' + $Dossier)
$manPrec = Join-Path $pubs ($nomPrec + '\hnh-publication.json')

if (-not $Seul8) {
# 1. La derniere release de GitHub n'est pas une publication de ce PC.
$autre = Join-Path $Dossier 'autre-manifeste.json'
[IO.File]::WriteAllBytes($autre, ([IO.File]::ReadAllBytes($manPrec) + [byte]10))
Nouvelle-Release 'v1.7.0' $manPrec $false
Nouvelle-Release 'v9.9.9' $autre $true
$r = Publier '1-inconnue' $communs
Verif '1. derniere release inconnue de ce PC : arret' ($r.Code -eq 1 -and $r.Texte -match "n'est pas sur ce PC") ($r.Texte.Substring([Math]::Max(0, $r.Texte.Length - 300)))
Verif '1. rien de cree sur GitHub' (@(Trace | Where-Object { $_ -match '^release \| (create|upload|edit)' }).Count -eq 0)
Remove-Item -LiteralPath (Join-Path $etat 'release-v9.9.9.json') -Force
Nouvelle-Release 'v1.7.0' $manPrec $true

# 2. Un envoi coupe apres 5 fichiers.
[IO.File]::WriteAllText((Join-Path $etat 'echec-upload-apres'), '5')
$r = Publier '2-coupe' $communs
$tag = ''
if ($r.Texte -match '\(release (build-HNH-\d{4}\.\d{2}\.\d{2}\.\d+)\)') { $tag = $Matches[1] }
$rel = $(if ($tag) { Release $tag } else { $null })
Verif '2. envoi coupe : arret' ($r.Code -eq 1 -and $r.Texte -match 'gh release upload a echoue') ($r.Texte.Substring([Math]::Max(0, $r.Texte.Length - 300)))
Verif '2. la release reste en brouillon, avec 5 fichiers' ($null -ne $rel -and $rel.isDraft -and @($rel.assets).Count -eq 5) $(if ($rel) { 'brouillon ' + $rel.isDraft + ', ' + @($rel.assets).Count + ' fichiers' } else { 'pas de release ' + $tag })
Verif '2. creee depuis main, sans tag pousse' ($null -ne $rel -and $rel.target -eq 'main')
Verif '2. v1.7.0 reste la derniere' ((Release 'v1.7.0').isLatest)

# 3. La meme commande : la reprise.
$r = Publier '3-reprise' $communs
$rel = $(if ($tag) { Release $tag } else { $null })
$ordre = $(if ($tag -and (Test-Path -LiteralPath (Join-Path $etat ('ordre-' + $tag + '.txt')))) { @([IO.File]::ReadAllLines((Join-Path $etat ('ordre-' + $tag + '.txt')))) } else { @() })
Verif '3. reprise : code 0, la meme publication' ($r.Code -eq 0 -and $r.Texte -match 'REPRISE') ($r.Texte.Substring([Math]::Max(0, $r.Texte.Length - 400)))
Verif '3. publiee et derniere (latest)' ($null -ne $rel -and -not $rel.isDraft -and $rel.isLatest -and -not (Release 'v1.7.0').isLatest)
Verif '3. 17 fichiers sur la release' ($null -ne $rel -and @($rel.assets).Count -eq 17) $(if ($rel) { [string]@($rel.assets).Count } else { '' })
Verif '3. les manifestes en dernier, puis publiee' ($ordre.Count -ge 3 -and $ordre[-1] -eq 'PUBLIEE' -and $ordre[-2] -eq 'hnh-publication.json' -and $ordre[-3] -eq 'hnh-publication.sig') (($ordre | Select-Object -Last 4) -join ', ')
$version = $tag -replace '^build-', ''
$range = Join-Path $pubs $version
$envoye = Join-Path $etat ('fichiers-' + $tag + '\hnh-publication.json')
Verif '3. publication rangee dans maj-hnh\publications-github (celle envoyee)' ((Test-Path -LiteralPath (Join-Path $range 'hnh-publication.json')) -and (Test-Path -LiteralPath $envoye) -and
    (Get-FileHash -LiteralPath (Join-Path $range 'hnh-publication.json')).Hash -eq (Get-FileHash -LiteralPath $envoye).Hash)
$m = $(if (Test-Path -LiteralPath $envoye) { [IO.File]::ReadAllText($envoye) | ConvertFrom-Json } else { $null })
Verif '3. le manifeste envoye : precedente et launcher inchange' ($null -ne $m -and $m.precedente -eq $nomPrec -and $m.launcher_version -eq '1.7.0')
$notesEnvoyees = Join-Path $etat ('notes-' + $tag + '.md')
Verif '3. les notes de la release sont en francais (mise a jour du build seul)' ((Test-Path -LiteralPath $notesEnvoyees) -and ([IO.File]::ReadAllText($notesEnvoyees, [Text.Encoding]::UTF8) -match 'build seul'))
Verif '3. le compte ne s''ecrit pas (<compte>/)' ($r.Texte -notmatch 'essai/hnh-essai' -and $r.Texte -match '<compte>/hnh-essai')
Verif '3. GH_CONFIG_DIR est celui de l''essai pour chaque appel' (@(Trace | Where-Object { $_ -notmatch ([regex]::Escape('GH_CONFIG_DIR=' + $config)) }).Count -eq 0)

# 4. La meme commande encore : rien de nouveau.
$nAvant = @(Get-ChildItem -LiteralPath $etat -Filter 'release-*.json').Count
$r = Publier '4-rien' $communs
Verif '4. rien de nouveau : arret' ($r.Code -eq 1 -and $r.Texte -match 'rien de nouveau') ($r.Texte.Substring([Math]::Max(0, $r.Texte.Length - 300)))
Verif '4. aucune release de plus' (@(Get-ChildItem -LiteralPath $etat -Filter 'release-*.json').Count -eq $nAvant)

# 5. Les garde-fous (aucun appel a gh).
$nTrace = @(Trace).Count
$r = Publier '5a-vrai-gh' @('-GitHub', '-Depot', 'essai/hnh-essai', '-Racine', $racine, '-Travail', $travail, '-Rapports', $rapports)
Verif '5a. le vrai gh vers un depot d''essai : refuse' ($r.Code -eq 1 -and $r.Texte -match "le vrai gh ne publie jamais vers un depot d'essai")
$r = Publier '5b-autre-depot' @('-GitHub', '-Gh', $ghFaux, '-GhConfig', $config, '-Depot', 'proprietaire/hnh-build', '-Racine', $racine, '-Travail', $travail, '-Rapports', $rapports)
Verif '5b. un faux gh vers un autre depot : refuse' ($r.Code -eq 1 -and $r.Texte -match 'seulement avec -Depot essai/')
$r = Publier '5c-vraie-racine' @('-GitHub', '-Gh', $ghFaux, '-GhConfig', $config, '-Depot', 'essai/hnh-essai', '-Racine', 'C:\GTA6-PC', '-Travail', $travail, '-Rapports', $rapports)
Verif '5c. un faux gh avec la vraie racine : refuse' ($r.Code -eq 1 -and $r.Texte -match "un dossier d'essai a la place de C:\\GTA6-PC")
$r = Publier '5d-les-deux' @('-Simuler', '-GitHub', '-Gh', $ghFaux, '-GhConfig', $config, '-Depot', 'essai/hnh-essai', '-Racine', $racine, '-Travail', $travail, '-Rapports', $rapports)
Verif '5d. -Simuler et -GitHub ensemble : refuse' ($r.Code -eq 1 -and $r.Texte -match 'ne vont pas ensemble')
Verif '5. aucun appel a gh pour ces refus' (@(Trace).Count -eq $nTrace)

# 6. (1.7.1, revue de la 1.7.1, B1) L'ordre avec la publication du launcher preparee.
if (-not (Test-Path -LiteralPath (Join-Path $Lanceur171 'hnh-publication.json'))) { Verif '6. la publication du launcher 1.7.1 a copier existe' $false $Lanceur171 }
else {
    $nom171 = Split-Path -Leaf $Lanceur171
    $racineO = Join-Path $Dossier 'racine-ordre'
    $pubsO = Join-Path $racineO 'maj-hnh\publications-github'
    $prepO = Join-Path $racineO 'journal\atelier\release-1.7.1'
    New-Item -ItemType Directory -Force $pubsO, $prepO | Out-Null
    Copy-Item -LiteralPath $Precedente -Destination (Join-Path $pubsO $nomPrec) -Recurse
    Copy-Item -LiteralPath $Lanceur171 -Destination (Join-Path $prepO $nom171) -Recurse
    $travailO = Join-Path $Dossier 'travail-ordre'
    New-Item -ItemType Directory -Force (Join-Path $travailO 'vodka-officiel\0.7.1') | Out-Null
    Copy-Item -LiteralPath $zipVrai -Destination (Join-Path $travailO 'vodka-officiel\0.7.1\vodka-win64.zip')
    $etat = Join-Path $faux 'etat-ordre'
    New-Item -ItemType Directory -Force $etat | Out-Null
    Nouvelle-Release 'v1.7.0' $manPrec $true
    $communsO = @('-Gh', $ghFaux, '-GhConfig', $config, '-Depot', 'essai/hnh-essai', '-Racine', $racineO, '-Travail', $travailO, '-Rapports', $rapports, '-Build', $Build, '-LaunchBanc', $LaunchBanc)
    $motifAttente = 'une publication du launcher est preparee et pas encore sur GitHub : ' + [regex]::Escape($nom171)
    # 6a. Le build seul avant la 1.7.1 : refuse, pareil avec -Simuler et avec -GitHub.
    $r = Publier '6a-simuler-avant' (@('-Simuler') + $communsO)
    Verif '6a. -Simuler, la 1.7.1 preparee pas encore publiee : refuse, avec un message clair' ($r.Code -eq 1 -and $r.Texte -match $motifAttente -and $r.Texte -match "la publier d'abord") ($r.Texte.Substring([Math]::Max(0, $r.Texte.Length - 400)))
    $r = Publier '6a-github-avant' (@('-GitHub') + $communsO)
    Verif '6a. -GitHub : le meme refus' ($r.Code -eq 1 -and $r.Texte -match $motifAttente -and $r.Texte -match "rien n'est fait") ($r.Texte.Substring([Math]::Max(0, $r.Texte.Length - 400)))
    Verif '6a. rien de cree sur GitHub' (@(Trace | Where-Object { $_ -match '^release \| (create|upload|edit)' }).Count -eq 0)
    # 6b. La 1.7.1 publiee : sa release est la derniere, sa publication rangee.
    $man171 = Join-Path $prepO ($nom171 + '\hnh-publication.json')
    Nouvelle-Release 'v1.7.0' $manPrec $false
    Nouvelle-Release 'v1.7.1' $man171 $true
    Copy-Item -LiteralPath (Join-Path $prepO $nom171) -Destination (Join-Path $pubsO $nom171) -Recurse
    $r = Publier '6b-simuler-apres' (@('-Simuler') + $communsO)
    $nomSim = ''
    if ($r.Texte -match 'Mise a jour du build seul : (HNH-\d{4}\.\d{2}\.\d{2}\.\d+) \(release build-') { $nomSim = $Matches[1] }
    Verif '6b. -Simuler : code 0, la 1.7.1 pour precedente' ($r.Code -eq 0 -and $nomSim -ne '' -and $r.Texte -match ('precedente ' + [regex]::Escape($nom171))) ($r.Texte.Substring([Math]::Max(0, $r.Texte.Length - 400)))
    $r = Publier '6b-github-apres' (@('-GitHub') + $communsO)
    $nomReel = ''
    if ($r.Texte -match 'Mise a jour du build seul : (HNH-\d{4}\.\d{2}\.\d{2}\.\d+) \(release build-') { $nomReel = $Matches[1] }
    Verif '6b. -GitHub : publiee, au meme nom que la simulation' ($r.Code -eq 0 -and $nomSim -ne '' -and $nomReel -eq $nomSim) ("simulation $nomSim, envoi $nomReel ; " + $r.Texte.Substring([Math]::Max(0, $r.Texte.Length - 300)))
    Verif '6b. ce nom vient apres celui de la 1.7.1' ($nomReel -ne '' -and [version]($nomReel -replace '^HNH-', '') -gt [version]($nom171 -replace '^HNH-', '')) ("$nomReel apres $nom171")
    $relO = $(if ($nomReel) { Release ('build-' + $nomReel) } else { $null })
    Verif '6b. la release du build seul est publiee et la derniere' ($null -ne $relO -and -not $relO.isDraft -and $relO.isLatest -and -not (Release 'v1.7.1').isLatest)
    $envO = $(if ($nomReel) { Join-Path $etat ('fichiers-build-' + $nomReel + '\hnh-publication.json') } else { '' })
    $mO = $(if ($envO -and (Test-Path -LiteralPath $envO)) { [IO.File]::ReadAllText($envO) | ConvertFrom-Json } else { $null })
    Verif '6b. son manifeste : precedente la 1.7.1, launcher 1.7.1 inchange' ($null -ne $mO -and $mO.precedente -eq $nom171 -and $mO.launcher_version -eq '1.7.1') $(if ($mO) { [string]$mO.precedente + ' / ' + [string]$mO.launcher_version } else { 'pas de manifeste' })
}

# 7. (14 dec., base 0.7.1) La ligne de la console refaite par tools\faire-launch-banc.ps1, hors du bloc HNH-REGLAGES.
$etat = Join-Path $faux 'etat'
$ligne63 = 'Write-Host (''VODKA 0.6.3 (skuza) : '' + $exe)'
$ligne71 = 'Write-Host (''HNH build sur VODKA 0.7.1 (skuza) : '' + $exe)'
function Hors-Bloc([string[]]$l) {
    $d = -1; $f = -1
    for ($i = 0; $i -lt $l.Count; $i++) { if ($d -lt 0 -and $l[$i] -clike '# HNH-REGLAGES debut*') { $d = $i }; if ($l[$i] -ceq '# HNH-REGLAGES fin') { $f = $i } }
    if ($d -lt 0 -or $f -lt $d) { return @() }
    return @(for ($i = 0; $i -lt $l.Count; $i++) { if ($i -lt $d) { $l[$i] } elseif ($i -gt $f) { '+' + $l[$i] } })
}
$lb71 = Join-Path $Dossier 'launch-banc-071.ps1'
if (Test-Path -LiteralPath $FaireLaunchBanc) {
    $sortie7 = Join-Path $Dossier 'sortie-7-faire-launch-banc.txt'
    $p = Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + $FaireLaunchBanc + '"'), '-Sortie', ('"' + $lb71 + '"'), '-Base', ('"' + $LaunchBanc + '"')) -RedirectStandardOutput $sortie7 -RedirectStandardError ($sortie7 + '.err') -WindowStyle Hidden -PassThru
    $null = $p.Handle
    try { $p.PriorityClass = 'BelowNormal'; $p.ProcessorAffinity = [IntPtr][long]4294901760 } catch { }
    if (-not $p.WaitForExit(120 * 1000)) { Stop-Process -Id $p.Id -Force }
}
$h0 = Hors-Bloc ([IO.File]::ReadAllLines($LaunchBanc))
$h1 = $(if (Test-Path -LiteralPath $lb71) { Hors-Bloc ([IO.File]::ReadAllLines($lb71)) } else { @() })
$ecarts7 = @(for ($i = 0; $i -lt [Math]::Max($h0.Count, $h1.Count); $i++) { if ($i -ge $h0.Count -or $i -ge $h1.Count -or $h0[$i] -cne $h1[$i]) { $i } })
Verif '7. faire-launch-banc.ps1 : hors du bloc, seule la ligne de la console change (0.6.3 -> 0.7.1), apres le bloc' ($h0.Count -gt 0 -and $h0.Count -eq $h1.Count -and $ecarts7.Count -eq 1 -and $h0[$ecarts7[0]] -ceq ('+' + $ligne63) -and $h1[$ecarts7[0]] -ceq ('+' + $ligne71)) ($FaireLaunchBanc + ' : ' + $ecarts7.Count + ' ligne(s) changee(s) hors du bloc')
$communsS = @('-Simuler', '-Gh', $ghFaux, '-GhConfig', $config, '-Depot', 'essai/hnh-essai', '-Racine', $racine, '-Travail', $travail, '-Rapports', $rapports, '-Build', $Build)
$refus7 = 'hors du bloc HNH-REGLAGES, il differe du kit du banc de la precedente'
# 7a. Le launch-banc fait par l'outil : accepte, et notre launch-banc.ps1 part avec cette ligne.
$r = Publier '7a-console-071' ($communsS + @('-LaunchBanc', $lb71))
$nom7 = ''
if ($r.Texte -match 'Mise a jour du build seul : (HNH-\d{4}\.\d{2}\.\d{2}\.\d+) \(release build-') { $nom7 = $Matches[1] }
Verif '7a. -Simuler : la ligne de la console de la base 0.7.1 est acceptee, code 0' ($r.Code -eq 0 -and $nom7 -ne '' -and $r.Texte -match 'la ligne de la console de la base 0\.7\.1' -and $r.Texte -notmatch $refus7) ($r.Texte.Substring([Math]::Max(0, $r.Texte.Length - 400)))
$lbPart = $(if ($nom7) { Join-Path $travail ('simulations\' + $nom7 + '\travail\paquet\VODKA\launch-banc.ps1') } else { '' })
$tPart = $(if ($lbPart -and (Test-Path -LiteralPath $lbPart)) { @([IO.File]::ReadAllLines($lbPart)) } else { @() })
Verif '7a. notre launch-banc.ps1 part avec cette ligne, sans celle de la 0.6.3' (@($tPart | Where-Object { $_ -ceq $ligne71 }).Count -eq 1 -and @($tPart | Where-Object { $_ -ceq $ligne63 }).Count -eq 0) $lbPart
# 7b. Cette ligne et une autre difference hors du bloc (une ligne de plus a la fin) : refuse.
$lb71b = Join-Path $Dossier 'launch-banc-071-plus.ps1'
$t71 = $(if (Test-Path -LiteralPath $lb71) { [IO.File]::ReadAllText($lb71) } else { '' })
[IO.File]::WriteAllText($lb71b, ($t71 + "# une ligne de plus`r`n"), (New-Object System.Text.ASCIIEncoding))
$r = Publier '7b-console-071-et-une-autre' ($communsS + @('-LaunchBanc', $lb71b))
Verif '7b. cette ligne et une autre difference hors du bloc : refuse' ($t71 -ne '' -and $r.Code -eq 1 -and $r.Texte -match $refus7) ($r.Texte.Substring([Math]::Max(0, $r.Texte.Length - 300)))
# 7c. Un autre texte de la console a sa place (0.7.2) : refuse.
$lb72 = Join-Path $Dossier 'launch-banc-072.ps1'
[IO.File]::WriteAllText($lb72, $t71.Replace($ligne71, $ligne71.Replace('0.7.1', '0.7.2')), (New-Object System.Text.ASCIIEncoding))
$r = Publier '7c-autre-console' ($communsS + @('-LaunchBanc', $lb72))
Verif '7c. un autre texte de la console (0.7.2) : refuse' ([IO.File]::ReadAllText($lb72).Contains('VODKA 0.7.2 (skuza)') -and $r.Code -eq 1 -and $r.Texte -match $refus7) ($r.Texte.Substring([Math]::Max(0, $r.Texte.Length - 300)))

}
else { Nouvelle-Release 'v1.7.0' $manPrec $true }

# 8. (14 dec.) Un build compile sans --remap-path-prefix : refuse a l'etape 5 ter, rien sur GitHub.
$etat = Join-Path $faux 'etat'
$compte = [string]$env:USERNAME
$refus8 = '5 ter\. un chemin de ce PC est dans ce qui part'
$r = Publier '8a-simuler-chemins' @('-Simuler', '-Gh', $ghFaux, '-GhConfig', $config, '-Depot', 'essai/hnh-essai', '-Racine', $racine, '-Travail', $travail, '-Rapports', $rapports, '-Build', $BuildAvecChemins, '-LaunchBanc', $LaunchBanc)
Verif '8a. -Simuler, un vodka.exe avec des chemins de ce PC : refuse a l''etape 5 ter (Users\<compte> et <lecteur>:\HNH-code)' ($r.Code -eq 1 -and $r.Texte -match $refus8 -and $r.Texte -match 'vodka\.exe\) : Users\\<compte>, \d+ fois' -and $r.Texte -match 'vodka\.exe\) : <lecteur>:\\HNH-code, \d+ fois') ($r.Texte.Substring([Math]::Max(0, $r.Texte.Length - 400)))
$t8 = $r.Texte
$nTrace = @(Trace | Where-Object { $_ -match '^release \| (create|upload|edit)' }).Count
$r = Publier '8b-github-chemins' @('-GitHub', '-Gh', $ghFaux, '-GhConfig', $config, '-Depot', 'essai/hnh-essai', '-Racine', $racine, '-Travail', $travail, '-Rapports', $rapports, '-Build', $BuildAvecChemins, '-LaunchBanc', $LaunchBanc)
Verif '8b. -GitHub : le meme refus, avant tout envoi' ($r.Code -eq 1 -and $r.Texte -match $refus8) ($r.Texte.Substring([Math]::Max(0, $r.Texte.Length - 300)))
Verif '8b. rien de cree ni d''envoye sur GitHub' (@(Trace | Where-Object { $_ -match '^release \| (create|upload|edit)' }).Count -eq $nTrace)
Verif '8. le nom du compte Windows ne s''affiche pas' ($compte -and ($t8 + $r.Texte).IndexOf($compte, [StringComparison]::OrdinalIgnoreCase) -lt 0)
Verif 'les vrais dossiers (maj-hnh, rapports, publications) n''ont pas change' ((Etat-Reel) -eq $avantReel)

Ecrire ("essai-publier-build.ps1 : $($script:bons) bons, $($script:echecs) echecs")
exit $(if ($script:echecs -eq 0) { 0 } else { 1 })
