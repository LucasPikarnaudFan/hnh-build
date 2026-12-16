# HNH Launcher : un launcher 1.7.1 deja publie lit-il sans casser la publication preparee pour la 1.8.0, avec ou sans les
# fichiers du coop dans la release ? PowerShell 5.1, ASCII.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File essai-compat-171.ps1 -Launcher171 "<HNH Launcher.exe 1.7.1 publie>"
#       -Publication "<...>\preparation\HNH-Setup\paquet\HNH-AAAA.MM.JJ.N" [-Coop "<pack coop avec archives>"]
#       [-ShaLauncher <sha256 du nouveau launcher>]
#
# Le launcher 1.7.1 n'est PAS lance : son code est charge dans un PowerShell a part (reflexion), et seule sa propre
# fonction de comparaison est appelee (MajDepot.Verifier, qui "ne change rien"), avec sa propre source "dossier range
# comme une release" (DepotDossier), ses propres cles de confiance, une installation d'essai vide et des donnees d'essai
# (Chemins.DonneesForcees). Aucun reseau, aucune fenetre, rien n'est installe, rien n'est ecrit hors du dossier d'essai
# (<Travail>\hnh-launcher-essai-compat-<pid>, retire a la fin sauf -Garder).
#
# Deux lectures par le 1.7.1 :
#   A. la release "sans archive tierce" : la publication seule ;
#   B. la release "avec archives" (-Coop) : la meme, avec en plus hnh-coop-4joueurs.json, hnh-coop-4joueurs.sig,
#      COOP-SOURCES.txt et les archives du mod, nommees par leur SHA-256.
# Attendu : la signature est reconnue, le manifeste est lu, l'etat est "Disponible" (jamais Refusee ni Echec), le plan
# porte le nouveau launcher, et A et B donnent exactement le meme plan (le 1.7.1 ne demande que les noms qu'il connait).
# Codes de sortie : 0 bon ; 1 un controle en echec ; 2 erreur.
param(
    [Parameter(Mandatory = $true)][string]$Launcher171,
    [Parameter(Mandatory = $true)][string]$Publication,
    [string]$Coop = '',
    [string]$ShaLauncher = '',
    [string]$Travail = 'D:\HNH-essais\launcher-1.8.0',
    [switch]$Garder,
    [string]$Interne = ''
)
$ErrorActionPreference = 'Stop'
$sha171 = '0e28d9dce71a819bdc84780faed45de00081e923755749f21520733cdbdde6ff'   # la 1.7.1 publiee le 14 dec. 2026

# ---------- La partie chargee dans un PowerShell a part : le code du 1.7.1, par reflexion ----------
if ($Interne) {
    $j = [IO.File]::ReadAllText($Interne, [Text.Encoding]::UTF8) | ConvertFrom-Json
    $a = [Reflection.Assembly]::LoadFrom([string]$j.exe)
    $bf = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
    function Type171([string]$n) { $t = $a.GetType('Hnh.' + $n, $false); if ($null -eq $t) { throw "type introuvable dans le 1.7.1 : $n" }; return $t }
    function Champ($o, [string]$n) { if ($null -eq $o) { return $null }; return $o.GetType().GetField($n, $bf).GetValue($o) }
    (Type171 'Chemins').GetField('DonneesForcees', $bf).SetValue($null, [string]$j.donnees)
    $version = [string](Type171 'Appli').GetProperty('VersionTexte', $bf).GetValue($null, $null)
    $verifier = (Type171 'MajDepot').GetMethod('Verifier', $bf)
    $sortie = @{ version = $version; donnees = [string](Type171 'Chemins').GetProperty('DonneesAppli', $bf).GetValue($null, $null); lectures = @() }
    foreach ($s in @($j.sources)) {
        $source = [Activator]::CreateInstance((Type171 'DepotDossier'), $bf, $null, @([string]$s.dossier), $null)
        $r = $verifier.Invoke($null, @([string]$s.installation, $source, $false, [Threading.CancellationToken]::None, $null))
        $plan = Champ $r 'Plan'
        $lanceur = Champ $plan 'Launcher'
        $etapes = @()
        if ($plan) { foreach ($e in (Champ $plan 'Etapes')) { $n = Champ $e 'Nouveau'; $etapes += (([string](Champ $e 'Action')) + '|' + ([string](Champ $e 'Chemin')) + '|' + $(if ($n) { [string](Champ $n 'Sha256') } else { '' })) } }
        $tel = @()
        if ($plan) { foreach ($f in (Champ $plan 'ATelecharger')) { $tel += (([string](Champ $f 'Chemin')) + '|' + ([string](Champ $f 'Sha256')) + '|' + ([string](Champ $f 'Taille'))) } }
        $sortie.lectures += @{
            nom = [string]$s.nom; etat = [string](Champ $r 'Etat'); code = [string](Champ $r 'Code'); message = [string](Champ $r 'Message')
            publiee = [string](Champ $r 'VersionPubliee'); installee = [string](Champ $r 'VersionInstallee')
            etapes = $etapes; telecharger = $tel
            octets = $(if ($plan) { [long](Champ $plan 'OctetsATelecharger') } else { -1 })
            lanceur_dabord = $(if ($plan) { [bool](Champ $plan 'LauncherDAbord') } else { $false })
            lanceur_sha = $(if ($lanceur) { [string](Champ $lanceur 'Sha256') } else { '' })
            lanceur_taille = $(if ($lanceur) { [long](Champ $lanceur 'Taille') } else { 0 })
        }
    }
    [IO.File]::WriteAllText([string]$j.resultat, ($sortie | ConvertTo-Json -Depth 6), (New-Object System.Text.UTF8Encoding($false)))
    exit 0
}

# ---------- L'essai ----------
$script:bons = 0
$script:echecs = 0
function Verif([string]$quoi, [bool]$ok, [string]$detail = '') {
    if ($ok) { $script:bons++; Write-Host ("  [bon] $quoi" + $(if ($detail) { " : $detail" } else { '' })) }
    else { $script:echecs++; Write-Host ("  [ECHEC] $quoi" + $(if ($detail) { " : $detail" } else { '' })) }
}
function Sha([string]$f) { return (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash.ToLowerInvariant() }

# Regle 29 : pendant une partie, priorite basse et coeurs econes (le PowerShell lance plus bas en herite).
if (@(Get-Process -Name vodka, victory, larp, larp-coop, larpcity, game_scarlett_master -ErrorAction SilentlyContinue).Count -gt 0) {
    try { $moi = Get-Process -Id $PID; $moi.PriorityClass = 'Idle'; $moi.ProcessorAffinity = [IntPtr][long]4294901760 } catch { }
    Write-Host '(une partie est en cours : priorite basse, coeurs econes)'
}
$exe = [IO.Path]::GetFullPath($Launcher171)
$pub = [IO.Path]::GetFullPath($Publication).TrimEnd('\')
if (-not (Test-Path -LiteralPath $exe)) { Write-Host "ARRET : -Launcher171 introuvable : $exe"; exit 2 }
if ($exe -match '(?i)^C:\\GTA6-PC\\(outil\\)?HNH[ .]Launcher\.exe$') { Write-Host "ARRET : jamais le launcher installe ($exe)"; exit 2 }
if (-not (Test-Path -LiteralPath (Join-Path $pub 'hnh-publication.json'))) { Write-Host "ARRET : -Publication sans hnh-publication.json : $pub"; exit 2 }
$nom = Split-Path -Leaf $pub
Write-Host ("##### Compatibilite : le launcher 1.7.1 publie devant la publication $nom" + $(if ($Coop) { ', sans puis avec les fichiers du coop' } else { '' }) + ', le ' + (Get-Date -Format 'yyyy-MM-dd') + ' a ' + (Get-Date -Format 'HH:mm:ss'))
Verif 'le launcher donne est bien la 1.7.1 publiee (SHA-256 de la release v1.7.1)' ((Sha $exe) -eq $sha171) ((Sha $exe) + ', version ' + (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion)

$d = Join-Path $Travail ('hnh-launcher-essai-compat-' + $PID)
if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force }
New-Item -ItemType Directory -Force $d | Out-Null
$code = 2
try {
    $sources = @()
    # A. la publication seule, copiee (la preparation n'est que lue).
    $dA = Join-Path $d 'release-sans-coop'
    New-Item -ItemType Directory -Force (Join-Path $dA $nom) | Out-Null
    Copy-Item -Path (Join-Path $pub '*') -Destination (Join-Path $dA $nom) -Force
    $sources += @{ nom = 'sans les fichiers du coop'; dossier = $dA; installation = (Join-Path $d 'installation-a') }
    # B. la meme, avec les fichiers du coop a cote des autres (une release est une liste a plat).
    $fichiersCoop = @()
    if ($Coop) {
        $coopPlein = [IO.Path]::GetFullPath($Coop).TrimEnd('\')
        $dB = Join-Path $d 'release-avec-coop'
        New-Item -ItemType Directory -Force (Join-Path $dB $nom) | Out-Null
        Copy-Item -Path (Join-Path $pub '*') -Destination (Join-Path $dB $nom) -Force
        $fichiersCoop = @(Get-ChildItem -LiteralPath $coopPlein -File)
        foreach ($f in $fichiersCoop) { Copy-Item -LiteralPath $f.FullName -Destination (Join-Path (Join-Path $dB $nom) $f.Name) -Force }
        $sources += @{ nom = 'avec les fichiers du coop'; dossier = $dB; installation = (Join-Path $d 'installation-b') }
        Verif 'la release "avec archives" a bien des fichiers que le 1.7.1 ne connait pas' ($fichiersCoop.Count -ge 5 -and @($fichiersCoop | Where-Object { $_.Name -eq 'hnh-coop-4joueurs.json' }).Count -eq 1) (($fichiersCoop | ForEach-Object { $_.Name.Substring(0, [Math]::Min(24, $_.Name.Length)) }) -join ', ')
    }
    foreach ($s in $sources) { New-Item -ItemType Directory -Force $s.installation | Out-Null }
    $entree = Join-Path $d 'entree.json'
    $resultat = Join-Path $d 'resultat.json'
    $donnees = Join-Path $d 'donnees'
    New-Item -ItemType Directory -Force $donnees | Out-Null
    [IO.File]::WriteAllText($entree, (@{ exe = $exe; donnees = $donnees; resultat = $resultat; sources = $sources } | ConvertTo-Json -Depth 5), (New-Object System.Text.UTF8Encoding($false)))
    $p = Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + $PSCommandPath + '"'), '-Launcher171', ('"' + $exe + '"'), '-Publication', ('"' + $pub + '"'), '-Interne', ('"' + $entree + '"')) -WindowStyle Hidden -PassThru -RedirectStandardError (Join-Path $d 'erreurs.txt') -RedirectStandardOutput (Join-Path $d 'sortie.txt')
    $null = $p.Handle
    try { $p.PriorityClass = 'Idle'; $p.ProcessorAffinity = [IntPtr][long]4294901760 } catch { }
    if (-not $p.WaitForExit(300000)) { Stop-Process -Id $p.Id -Force; Verif 'la lecture par le 1.7.1 finit en moins de 5 minutes' $false }
    $err = $(if (Test-Path -LiteralPath (Join-Path $d 'erreurs.txt')) { (Get-Content -LiteralPath (Join-Path $d 'erreurs.txt') | Select-Object -First 4) -join ' | ' } else { '' })
    Verif 'le code du 1.7.1 se charge et rend ses lectures (aucune exception)' ($p.ExitCode -eq 0 -and (Test-Path -LiteralPath $resultat)) ("code " + $p.ExitCode + $(if ($err) { " ; $err" } else { '' }))
    if (Test-Path -LiteralPath $resultat) {
        $r = [IO.File]::ReadAllText($resultat, [Text.Encoding]::UTF8) | ConvertFrom-Json
        Verif 'le code charge est celui de la version 1.7.1, avec des donnees d''essai (jamais celles du launcher installe)' ([string]$r.version -eq '1.7.1' -and ([string]$r.donnees).StartsWith($d, [StringComparison]::OrdinalIgnoreCase)) ([string]$r.version + ' ; ' + [string]$r.donnees)
        $lectures = @($r.lectures)
        foreach ($l in $lectures) {
            Write-Host ("=== Le launcher 1.7.1 lit la release " + $l.nom)
            Write-Host ('    ' + ([string]$l.message).Substring(0, [Math]::Min(300, ([string]$l.message).Length)))
            Verif 'signature reconnue, manifeste lu, mise a jour proposee (etat Disponible, jamais Refusee ni Echec)' ([string]$l.etat -eq 'Disponible' -and [string]$l.publiee -eq $nom) ("etat " + $l.etat + $(if ($l.code) { ', code ' + $l.code } else { '' }) + ', publication lue : ' + $l.publiee)
            Verif 'le plan porte le nouveau launcher, pris par la mise a jour ordinaire (pas de "launcher d''abord" refuse)' ([string]$l.lanceur_sha -match '^[0-9a-f]{64}$' -and ($ShaLauncher -eq '' -or [string]$l.lanceur_sha -eq $ShaLauncher)) ('launcher ' + $l.lanceur_sha + ', ' + $l.lanceur_taille + ' octets ; ' + @($l.etapes).Count + ' etapes, ' + @($l.telecharger).Count + ' contenus a telecharger, ' + $l.octets + ' octets')
            $inconnus = @(@($l.etapes) + @($l.telecharger) | Where-Object { $_ -match 'coop|COOP' })
            Verif 'rien du coop dans le plan du 1.7.1 (il ne demande que les noms qu''il connait)' ($inconnus.Count -eq 0) ($inconnus -join ' ; ')
        }
        if ($lectures.Count -eq 2) {
            $memes = (([string]$lectures[0].etat) -eq ([string]$lectures[1].etat)) -and ((@($lectures[0].etapes) -join "`n") -eq (@($lectures[1].etapes) -join "`n")) -and ((@($lectures[0].telecharger) -join "`n") -eq (@($lectures[1].telecharger) -join "`n")) -and ([long]$lectures[0].octets -eq [long]$lectures[1].octets) -and ([string]$lectures[0].lanceur_sha -eq [string]$lectures[1].lanceur_sha)
            Write-Host '=== Avec ou sans les fichiers du coop'
            Verif 'le 1.7.1 fait exactement le meme plan (memes etapes, memes contenus, memes octets, meme launcher)' $memes (@($lectures[0].etapes).Count.ToString() + ' etapes et ' + $lectures[0].octets + ' octets des deux cotes')
        }
    }
    $code = $(if ($script:echecs -eq 0) { 0 } else { 1 })
} catch {
    Write-Host ('ERREUR : ' + $_.Exception.Message)
    $code = 2
} finally {
    if (-not $Garder -and (Test-Path -LiteralPath $d)) { Remove-Item -LiteralPath $d -Recurse -Force -ErrorAction SilentlyContinue }
}
Write-Host ("BILAN : " + $script:bons + " controle(s) bon(s), " + $script:echecs + " en echec ; code de sortie $code.")
exit $code
