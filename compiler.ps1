# HNH Launcher : compilation. PowerShell 5.1, sans rien telecharger ni installer.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File compiler.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File compiler.ps1 -Version 1.2.0 -Sortie D:\ailleurs
#
# Produit, dans le dossier de sortie (par defaut .\sortie) :
#   HNH Launcher.exe                    l'application (le programme de mise a jour est dedans)
#   outil\lanceur-app.ps1               le pont vers lanceur.ps1, a livrer dans outil\
#   outil\configuration-requise.json    les seuils du diagnostic, a livrer dans outil\
#   essai\essai-materiel.exe            (essais) repond comme le fera "victory.exe hardware"
#   essai\essai-vidage.exe              (essais) ecrit un vrai fichier de vidage (minidump)
#   obj\                                fichiers intermediaires (hnh-maj.exe, versions)
# Mises a jour par le depot GitHub : si ressources\cles-publication.txt existe (cles PUBLIQUES de
# publication, une par ligne), il est range dans l'application ; sans lui, le launcher n'accepte
# aucune publication (interrupteur ferme). Ce fichier ne contient jamais de cle privee.
# Code de sortie : 0 si tout est compile, 1 en cas d'erreur, 3 si le jeu tourne (rien n'est fait).
param(
    [string]$Version = '1.8.0',
    [string]$Sortie = '',
    [string[]]$Definitions = @(),
    [string]$DepotGitHub = '',
    [switch]$SansEssais,
    [switch]$Attendre
)

$ErrorActionPreference = 'Stop'
$ici = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Sortie) { $Sortie = Join-Path $ici 'sortie' }

function Stop-Compilation([string]$message) {
    Write-Host "ERREUR : $message"
    exit 1
}

if ($Version -notmatch '^\d+\.\d+\.\d+$') { Stop-Compilation "version attendue sous la forme 1.2.3 (recu : $Version)" }

# Le compilateur C# de Visual Studio (Roslyn) et les assemblages du .NET Framework 4.8 de Windows.
$csc = $null
foreach ($edition in 'Community', 'Professional', 'Enterprise', 'BuildTools') {
    $c = "C:\Program Files\Microsoft Visual Studio\2022\$edition\MSBuild\Current\Bin\Roslyn\csc.exe"
    if (Test-Path -LiteralPath $c) { $csc = $c; break }
}
if (-not $csc) { Stop-Compilation 'compilateur csc.exe de Visual Studio 2022 introuvable' }
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$references = @(
    'mscorlib.dll', 'System.dll', 'System.Core.dll', 'System.Xml.dll', 'System.Xaml.dll', 'System.Drawing.dll',
    'System.Management.dll', 'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll',
    'System.Security.dll', 'System.Numerics.dll',
    'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll'
) | ForEach-Object { Join-Path $fw $_ }
foreach ($r in $references) { if (-not (Test-Path -LiteralPath $r)) { Stop-Compilation "assemblage introuvable : $r" } }

# On ne compile jamais pendant que le jeu tourne. Par defaut le script s'arrete tout de suite
# (code 3) ; avec -Attendre il patiente, avec un nouveau controle toutes les 60 secondes.
# (Depuis le 12 dec. 2026 : aussi VODKA et les programmes de larp. Les noms exacts, revue 55 point 2.2 :
# vodka-launcher, VODKA-Setup et les essais cargo larp_<crate>-<empreinte> ne sont pas le jeu.)
# (13 dec. 2026, tache 110 : un victory.exe lance par un essai, par sa commande "hardware" ou par un programme d'essai,
# n'est pas une partie ; meme regle que Test-VictoryDEssai de essais.ps1. Avant, il arretait les compilations des essais.)
function Test-VictoryDEssai($p) {
    if ([string]$p.CommandLine -match '(?i)(^|[\s"])-{0,2}hardware([\s"]|$)') { return $true }
    $parent = $null
    try { $parent = Get-CimInstance Win32_Process -Filter ('ProcessId=' + [int]$p.ParentProcessId) -ErrorAction Stop } catch { }
    if (-not $parent) { return $false }
    $chemin = [string]$parent.ExecutablePath
    if (-not $chemin -or $chemin -ieq 'C:\GTA6-PC\HNH Launcher.exe') { return $false }
    return ($chemin -match '(?i)\\sortie\\|hnh-launcher-essai|\\journal\\atelier\\|\\HNH-essais' -or [string]$parent.Name -match '(?i)^(essai-160|essai-materiel)\.exe$')
}
function Test-JeuEnCours {
    foreach ($p in @(Get-CimInstance Win32_Process -Filter "Name='victory.exe' OR Name='game_scarlett_master.exe' OR Name='vodka.exe' OR Name='larp.exe' OR Name='larp-coop.exe'" -ErrorAction SilentlyContinue)) {
        if ($p.Name -ieq 'victory.exe' -and (Test-VictoryDEssai $p)) { continue }
        return $true
    }
    return $false
}
while (Test-JeuEnCours) {
    if (-not $Attendre) {
        Write-Host 'Le jeu tourne : rien n''est compile. Recommencer quand il est ferme (ou ajouter -Attendre).'
        exit 3
    }
    Write-Host ('{0:HH:mm:ss} le jeu tourne : la compilation attend (nouveau controle dans 60 s).' -f (Get-Date))
    Start-Sleep -Seconds 60
}

# (1.6.0) Le depot GitHub du build (<compte>/hnh-build), range dans l'application (AssemblyMetadata "hnh-depot-github") :
# -DepotGitHub, sinon la ligne "depot :" de outil\gh\connexion-faite.txt. Jamais ecrit dans un fichier suivi.
if (-not $DepotGitHub) {
    $cf = 'C:\GTA6-PC\outil\gh\connexion-faite.txt'
    if (Test-Path -LiteralPath $cf) {
        $l = Get-Content -LiteralPath $cf | Where-Object { $_ -match '^depot\s*:\s*([A-Za-z0-9-]+/[A-Za-z0-9._-]+)' } | Select-Object -First 1
        if ($l -and $l -match '^depot\s*:\s*([A-Za-z0-9-]+/[A-Za-z0-9._-]+)') { $DepotGitHub = $Matches[1] }
    }
}
if ($DepotGitHub -and $DepotGitHub -notmatch '^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9._-]{1,100}$') { Stop-Compilation "depot GitHub illisible : $DepotGitHub (attendu : proprietaire/nom)" }
$ligneDepot = $(if ($DepotGitHub) { '[assembly: AssemblyMetadata("hnh-depot-github", "' + $DepotGitHub + '")]' } else { '' })

$obj = Join-Path $Sortie 'obj'
foreach ($d in $Sortie, $obj, (Join-Path $Sortie 'outil'), (Join-Path $Sortie 'essai')) {
    if (-not (Test-Path -LiteralPath $d)) { New-Item -ItemType Directory -Path $d -Force | Out-Null }
}

$utf8AvecMarque = New-Object System.Text.UTF8Encoding($true)
$a = [char]0xE0     # a accent grave
function Write-VersionCs([string]$fichier, [string]$titre, [string]$description) {
    $texte = @"
// Fichier ecrit par compiler.ps1 : ne pas le modifier a la main.
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

[assembly: AssemblyTitle("$titre")]
[assembly: AssemblyDescription("$description")]
[assembly: AssemblyProduct("HNH Launcher")]
[assembly: AssemblyCompany("HNH build")]
[assembly: AssemblyCopyright("GPL-3.0")]
[assembly: AssemblyVersion("$Version.0")]
[assembly: AssemblyFileVersion("$Version.0")]
[assembly: AssemblyInformationalVersion("$Version")]
[assembly: ComVisible(false)]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
$ligneDepot
"@
    [System.IO.File]::WriteAllText($fichier, $texte, $utf8AvecMarque)
}

$script:echecs = 0
function Invoke-Csc([string]$nom, [string[]]$arguments) {
    Write-Host "--- $nom"
    $commun = @('/nologo', '/nostdlib+', '/langversion:7.3', '/platform:x64', '/optimize+', '/debug-',
        '/codepage:65001', '/utf8output', '/warn:4', '/nowarn:1591', '/filealign:512', '/deterministic+', '/highentropyva+')
    $refs = $references | ForEach-Object { "/reference:$_" }
    $tout = $commun + $refs + $arguments
    # (Un fichier de reponse : les chemins avec des espaces passent sans surprise.)
    $rsp = Join-Path $obj ($nom + '.rsp')
    $lignes = $tout | ForEach-Object { if ($_ -match '\s') { '"' + ($_ -replace '"', '\"') + '"' } else { $_ } }
    [System.IO.File]::WriteAllLines($rsp, $lignes, $utf8AvecMarque)
    $avant = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    $sortieCsc = & $csc /noconfig "@$rsp" 2>&1
    $code = $LASTEXITCODE
    $ErrorActionPreference = $avant
    foreach ($l in $sortieCsc) { Write-Host ([string]$l) }
    if ($code -ne 0) { $script:echecs++; Write-Host "ECHEC : $nom (code $code)"; return $false }
    return $true
}

# (Un autre nom que le parametre -Definitions : PowerShell ne distingue pas les majuscules.)
$optionDefine = @()
if ($Definitions.Count -gt 0) { $optionDefine = @('/define:' + ((@($Definitions | ForEach-Object { $_ -split '[,;]' } | Where-Object { $_ })) -join ';')) }
$manifeste = Join-Path $ici 'ressources\app.manifest'
$icone = Join-Path $ici 'ressources\hnh-launcher-neutre.ico'   # (la notre, sans rien du jeu : decision du 12 dec. vers 19h40)

# 1. Le programme de mise a jour (il est range dans l'application, qui le sort quand il faut).
$versionMaj = Join-Path $obj 'Version-maj.cs'
Write-VersionCs $versionMaj "HNH Launcher - mise $a jour" "Met en place la nouvelle version du HNH Launcher et revient $a l'ancienne si elle ne fonctionne pas."
$maj = Join-Path $obj 'hnh-maj.exe'
$ok = Invoke-Csc 'hnh-maj' (@('/target:winexe', "/out:$maj", "/win32icon:$icone", "/win32manifest:$manifeste") + $optionDefine + @($versionMaj) + @(Get-ChildItem -LiteralPath (Join-Path $ici 'src-maj') -Filter *.cs | ForEach-Object { $_.FullName }))

# 2. L'application.
$exe = Join-Path $Sortie 'HNH Launcher.exe'
if ($ok) {
    $versionApp = Join-Path $obj 'Version.cs'
    Write-VersionCs $versionApp 'HNH Launcher' "Installation, mise $a jour, diagnostic et lancement du build HNH."
    $ressources = @(
        "/resource:$maj,hnh-maj.exe",
        ('/resource:' + (Join-Path $ici 'ressources\lanceur-app.ps1') + ',lanceur-app.ps1'),
        ('/resource:' + (Join-Path $ici 'ressources\configuration-requise.json') + ',configuration-requise.json'),
        # (Le guide du pack HNH-Setup, ecrit a cote de HNH-Setup.exe par --preparer-setup.)
        ('/resource:' + (Join-Path $ici 'ressources\LISEZMOI.html') + ',LISEZMOI.html')
    )
    $cles = Join-Path $ici 'ressources\cles-publication.txt'
    if (Test-Path -LiteralPath $cles) {
        # (Chaque ligne doit etre une cle PUBLIQUE P-256 : 72 octets commencant par ECS1. Une cle
        # privee ne doit jamais se retrouver dans l'application, qui sera publiee.)
        foreach ($ligne in [System.IO.File]::ReadAllLines($cles)) {
            $t = $ligne.Trim()
            if (-not $t -or $t.StartsWith('#')) { continue }
            $octets = $null
            try { $octets = [Convert]::FromBase64String(($t -split '\s+')[-1]) } catch { }
            if (-not $octets -or $octets.Length -ne 72 -or [System.Text.Encoding]::ASCII.GetString($octets, 0, 4) -ne 'ECS1') {
                Stop-Compilation 'ressources\cles-publication.txt : chaque ligne doit etre une cle PUBLIQUE P-256 (ECS1, 72 octets) ; rien n''est compile'
            }
        }
        $ressources += ('/resource:' + $cles + ',cles-publication.txt')
        Write-Host 'Cles de publication rangees dans l''application (mises a jour par le depot possibles).'
    }
    $ok = Invoke-Csc 'HNH Launcher' (@('/target:winexe', "/out:$exe", "/win32icon:$icone", "/win32manifest:$manifeste") + $optionDefine + $ressources + @($versionApp) + @(Get-ChildItem -LiteralPath (Join-Path $ici 'src') -Filter *.cs | Sort-Object Name | ForEach-Object { $_.FullName }))
}

# 3. Ce qui se livre dans outil\ a cote de lanceur.ps1.
if ($ok) {
    Copy-Item -LiteralPath (Join-Path $ici 'ressources\lanceur-app.ps1') -Destination (Join-Path $Sortie 'outil\lanceur-app.ps1') -Force
    Copy-Item -LiteralPath (Join-Path $ici 'ressources\configuration-requise.json') -Destination (Join-Path $Sortie 'outil\configuration-requise.json') -Force
}

# 4. Les deux petits programmes des essais.
if ($ok -and -not $SansEssais) {
    $null = Invoke-Csc 'essai-materiel' @('/target:exe', "/win32manifest:$manifeste", ('/out:' + (Join-Path $Sortie 'essai\essai-materiel.exe')), (Join-Path $ici 'src-essai\Materiel.cs'))
    $null = Invoke-Csc 'essai-vidage' @('/target:exe', "/win32manifest:$manifeste", ('/out:' + (Join-Path $Sortie 'essai\essai-vidage.exe')), (Join-Path $ici 'src-essai\Vidage.cs'))
}

if ($script:echecs -gt 0) { Stop-Compilation "$($script:echecs) programme(s) non compile(s)" }

Write-Host ''
Write-Host "Compile : version $Version, dans $Sortie"
$faits = @($exe, $maj, (Join-Path $Sortie 'outil\lanceur-app.ps1'), (Join-Path $Sortie 'outil\configuration-requise.json'))
if (-not $SansEssais) { $faits += @((Join-Path $Sortie 'essai\essai-materiel.exe'), (Join-Path $Sortie 'essai\essai-vidage.exe')) }
foreach ($f in $faits) {
    $i = Get-Item -LiteralPath $f
    $h = (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash.ToLowerInvariant()
    Write-Host ('{0,10} octets  sha256 {1}  {2}' -f $i.Length, $h, $f.Substring($Sortie.Length + 1))
}
exit 0
