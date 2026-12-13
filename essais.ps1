# HNH Launcher : les essais, sans rien montrer a l'ecran. PowerShell 5.1 (ASCII uniquement).
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File essais.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File essais.ps1 -Etapes essai,maj -Garder
#
# Les etapes, dans l'ordre :
#   compiler    compile la version 1.1.0 dans .\sortie (compiler.ps1)
#   vidage      essai-vidage.exe ecrit un vrai fichier de vidage (minidump)
#   essai       "HNH Launcher.exe" --essai : source, installation, mise a jour, reprise, reparation...
#   diagnostic  le diagnostic du vrai PC (l'installation modele n'est que lue)
#   rapport     le rapport zip fait depuis les vrais fichiers (lus seulement), et son contenu
#   pont        etat, commande et resume par lanceur-app.ps1, sur une COPIE de l'outil
#   maj         la mise a jour du launcher par lui-meme : reussite, empreinte fausse, retour arriere
#   depot       "HNH Launcher.exe" --essai-depot : mises a jour par le depot, sans reseau (publication
#               signee, plan differentiel, reprise, coupure, refus, retour arriere, jeton DPAPI) ;
#               le dossier VODKA reel n'est que liste (noms et tailles)
#   installation "HNH Launcher.exe" --essai-installation : installation en un clic et pack HNH-Setup,
#               sans reseau (dossier, archive, disque, et le partage du launcher en boucle locale ;
#               coupure et reprise, empreintes, refus) ; le vrai jeu et notre build ne sont que lus
#               (noms, tailles, dates ; vodka.exe et ses fichiers copies dans le pack d'essai)
#   noms        les mots interdits (controle-noms.py, tache 95) dans les fichiers suivis, le README du depot,
#               le programme compile et les packs de l'essai d'installation ; puis des temoins que le
#               controle doit trouver (textes d'essai, et l'arbre du commit 3c814c1, la 1.5.1)
#   apercus     chaque page dessinee hors ecran en PNG dans .\apercus ; textes coupes cherches
#   vodka       le jeu sous VODKA (12 dec. 2026) : "HNH Launcher.exe" --essai-vodka (paquets, paquet commun,
#               settings.ini, bindings.ini, commandes de "Continuer ma partie" contre jouer.ps1 -Simuler,
#               copies protegees), puis ses pages en PNG dans .\apercus-vodka, sur une petite installation copiee ;
#               puis celles d'un autre PC dans .\apercus-autre-pc (revue 55 : sans banc ni secours, Series S,
#               carte de 8 Go ; ni texte coupe, ni mot de l'equipe hors de l'encadre "Technique")
#   controle    compare outil\ et victory-settings.txt avec controle-avant.txt
#
# Regles : rien n'est lance tant que le jeu tourne (code de sortie 3) ; aucune fenetre ; tout
# ce qui est ecrit l'est dans le dossier d'essai (par defaut .\essai-tmp\hnh-launcher-essai-<pid>,
# retire a la fin sauf avec -Garder), dans .\resultats et dans .\apercus. L'installation modele
# (C:\GTA6-PC) et le profil de l'utilisateur ne sont que lus.
# Code de sortie : 0 tout est bon ; 1 au moins un controle en echec ; 2 mauvais appel ; 3 le jeu tourne.
param(
    [string[]]$Etapes = @('compiler', 'vidage', 'essai', 'diagnostic', 'rapport', 'pont', 'maj', 'depot', 'installation', 'noms', 'apercus', 'vodka', 'controle'),
    [string]$Dossier = '',
    [string]$Modele = 'C:\GTA6-PC',
    [switch]$Garder
)

$ErrorActionPreference = 'Stop'
$ici = Split-Path -Parent $MyInvocation.MyCommand.Path
$connues = @('compiler', 'vidage', 'essai', 'diagnostic', 'rapport', 'pont', 'maj', 'depot', 'installation', 'noms', 'apercus', 'vodka', 'controle')
$Etapes = @($Etapes | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim().ToLower() } | Where-Object { $_ })
foreach ($e in $Etapes) { if ($connues -notcontains $e) { Write-Host "Etape inconnue : $e (connues : $($connues -join ', '))"; exit 2 } }
if (-not $Dossier) { $Dossier = Join-Path $ici "essai-tmp\hnh-launcher-essai-$PID" }
$racineEssai = [System.IO.Path]::GetFullPath($Dossier)
if ($racineEssai -notmatch 'hnh-launcher-essai') { Write-Host 'Le dossier d''essai doit avoir "hnh-launcher-essai" dans son nom.'; exit 2 }
$vraiLocal = [Environment]::GetEnvironmentVariable('LOCALAPPDATA', 'Process')
if (-not $vraiLocal -or $vraiLocal -match 'hnh-launcher-essai') { Write-Host 'LOCALAPPDATA est vide ou deja detourne : arret.'; exit 2 }

$sortie = Join-Path $ici 'sortie'
$exe = Join-Path $sortie 'HNH Launcher.exe'
$exeMaj = Join-Path $sortie 'obj\hnh-maj.exe'
$exeMateriel = Join-Path $sortie 'essai\essai-materiel.exe'
$exeVidage = Join-Path $sortie 'essai\essai-vidage.exe'
$resultats = Join-Path $ici 'resultats'
$apercus = Join-Path $ici 'apercus'
$temp = Join-Path $racineEssai 'temp'
foreach ($x in $racineEssai, $temp, $resultats) { if (-not (Test-Path -LiteralPath $x)) { New-Item -ItemType Directory -Path $x -Force | Out-Null } }
$utf8 = New-Object System.Text.UTF8Encoding($true)
$utf8SansMarque = New-Object System.Text.UTF8Encoding($false)
$journal = Join-Path $resultats 'essais-journal.txt'
$lancements = Join-Path $resultats 'lancements.txt'
$script:bons = 0
$script:echecs = 0
$script:dernierPid = 0

function Note([string]$texte) {
    Write-Host $texte
    [System.IO.File]::AppendAllText($journal, $texte + "`r`n", $utf8)
}
function Titre([string]$texte) { Note ''; Note ('=== {0}  [{1:HH:mm:ss}]' -f $texte, (Get-Date)) }
function Verif([string]$nom, [bool]$bon, [string]$detail = '') {
    if ($bon) { $script:bons++ } else { $script:echecs++ }
    $marque = 'bon'
    if (-not $bon) { $marque = 'ECHEC' }
    $suite = ''
    if ($detail) { $suite = " : $detail" }
    Note ('  [{0}] {1}{2}' -f $marque, $nom, $suite)
}
function Lire([string]$fichier) {
    if (-not (Test-Path -LiteralPath $fichier)) { return '' }
    return [System.IO.File]::ReadAllText($fichier, [System.Text.Encoding]::UTF8)
}
function Sha([string]$fichier) {
    if (-not (Test-Path -LiteralPath $fichier)) { return '' }
    return (Get-FileHash -LiteralPath $fichier -Algorithm SHA256).Hash.ToLowerInvariant()
}
function Get-VersionExe([string]$fichier) {
    try { $v = [System.Reflection.AssemblyName]::GetAssemblyName($fichier).Version; return ('{0}.{1}.{2}' -f $v.Major, $v.Minor, $v.Build) } catch { return '' }
}

# Les programmes des essais encore en marche (ceux de ce dossier-ci seulement).
function Get-Restes {
    return @(Get-CimInstance Win32_Process -Filter "Name='HNH Launcher.exe' OR Name='hnh-maj.exe' OR Name='essai-vidage.exe' OR Name='essai-materiel.exe'" -ErrorAction SilentlyContinue |
        Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($ici, [StringComparison]::OrdinalIgnoreCase) })
}
function Wait-FinProcessus([int]$secondes) {
    $fin = (Get-Date).AddSeconds($secondes)
    do {
        if (@(Get-Restes).Count -eq 0) { return $true }
        Start-Sleep -Milliseconds 300
    } while ((Get-Date) -lt $fin)
    return $false
}

function Finir([int]$code) {
    foreach ($p in @(Get-Restes)) {
        try { Stop-Process -Id $p.ProcessId -Force -ErrorAction Stop; Note "  (processus $($p.ProcessId) $($p.Name) arrete)" } catch { }
    }
    if (-not $Garder) {
        try {
            if (Test-Path -LiteralPath $racineEssai) { Remove-Item -LiteralPath $racineEssai -Recurse -Force }
            $parent = Split-Path -Parent $racineEssai
            if ((Split-Path -Leaf $parent) -eq 'essai-tmp' -and @(Get-ChildItem -LiteralPath $parent -Force).Count -eq 0) { Remove-Item -LiteralPath $parent -Force }
            Note "Dossier d'essai retire : $racineEssai"
        } catch { Note "Dossier d'essai non retire ($racineEssai) : $($_.Exception.Message)" }
    } else { Note "Dossier d'essai garde : $racineEssai" }
    Note ''
    Note ('BILAN : {0} controle(s) bon(s), {1} en echec ; code de sortie {2}.  [{3:HH:mm:ss}]' -f $script:bons, $script:echecs, $code, (Get-Date))
    exit $code
}

# Rien ne se lance tant que le jeu tourne. (Les noms exacts, revue 55 point 2.2 : vodka-launcher,
# VODKA-Setup et les essais cargo larp_<crate>-<empreinte> des equipes ne sont pas le jeu.)
function Test-Jeu { return (@(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -match '^(victory|game_scarlett_master|vodka|larp)$' }).Count -gt 0) }
function Assert-PasDeJeu([string]$quoi) {
    if (Test-Jeu) {
        Note "LE JEU TOURNE : $quoi n'est pas fait. Recommencer quand il est ferme."
        Finir 3
    }
}

# Lance un programme sans fenetre (et sans lui passer les canaux de ce script), attend sa fin,
# rend son code de sortie (-999 : pas fini dans le delai, il est arrete).
function Start-Cache([string]$programme, [string]$arguments, [int]$delaiSecondes = 600, [hashtable]$environnement = $null) {
    Assert-PasDeJeu ('le lancement de ' + (Split-Path -Leaf $programme))
    $variables = @{ 'HNH_LAUNCHER_SANS_FENETRE' = '1'; 'TEMP' = $temp; 'TMP' = $temp }
    if ($environnement) { foreach ($k in $environnement.Keys) { $variables[$k] = [string]$environnement[$k] } }
    $anciennes = @{}
    foreach ($k in @($variables.Keys)) {
        $anciennes[$k] = [Environment]::GetEnvironmentVariable($k, 'Process')
        [Environment]::SetEnvironmentVariable($k, $variables[$k], 'Process')
    }
    $debut = Get-Date
    $code = -998
    try {
        $p = Start-Process -FilePath $programme -ArgumentList $arguments -WorkingDirectory (Split-Path -Parent $programme) -WindowStyle Hidden -PassThru
        $null = $p.Handle
        $script:dernierPid = $p.Id
        if ($p.WaitForExit($delaiSecondes * 1000)) { $code = $p.ExitCode }
        else { try { $p.Kill() } catch { }; $code = -999 }
    } finally {
        foreach ($k in @($anciennes.Keys)) { [Environment]::SetEnvironmentVariable($k, $anciennes[$k], 'Process') }
    }
    [System.IO.File]::AppendAllText($lancements, ('{0:o}|{1:o}|{2}|{3}|{4}' -f $debut.ToUniversalTime(), (Get-Date).ToUniversalTime(), $code, $programme, $arguments) + "`r`n", $utf8)
    return $code
}

# Lance un petit programme en mode console, sans fenetre, et rend son code et ce qu'il a ecrit.
function Invoke-Console([string]$programme, [string]$arguments, [int]$delaiSecondes = 60) {
    Assert-PasDeJeu ('le lancement de ' + (Split-Path -Leaf $programme))
    $psi = New-Object System.Diagnostics.ProcessStartInfo($programme, $arguments)
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
    $psi.StandardErrorEncoding = [System.Text.Encoding]::UTF8
    $debut = Get-Date
    $p = [System.Diagnostics.Process]::Start($psi)
    $so = $p.StandardOutput.ReadToEndAsync()
    $se = $p.StandardError.ReadToEndAsync()
    $code = -999
    if ($p.WaitForExit($delaiSecondes * 1000)) { $p.WaitForExit(); $code = $p.ExitCode } else { try { $p.Kill() } catch { } }
    $script:dernierPid = $p.Id
    $texte = ''
    try { $texte = ([string]$so.Result + [string]$se.Result).Trim() } catch { }
    [System.IO.File]::AppendAllText($lancements, ('{0:o}|{1:o}|{2}|{3}|{4}' -f $debut.ToUniversalTime(), (Get-Date).ToUniversalTime(), $code, $programme, $arguments) + "`r`n", $utf8)
    return @{ Code = $code; Sortie = $texte }
}

# Ce qui ne doit pas bouger chez l'utilisateur pendant un lancement : seulement ce que le launcher
# peut toucher (revue 37, point 3.8 : les fichiers que d'autres sessions changent pendant les essais,
# CLAUDE.md, les arbres, le journal..., ne comptent pas). Dans l'installation : outil\ (une mise a
# jour peut y ecrire), et a la racine le launcher (HNH Launcher.exe et ses copies), Lanceur.cmd,
# LISEZ-MOI.md, les raccourcis .lnk et les dossiers qu'il fait (outil, jeu, journal,
# images-enregistrees, maj-hnh : l'etat des mises a jour et les publications rangees) ; dans journal\, ses dossiers (launcher, rapports, sauvegardes-vodka, logs) ;
# les journaux du jeu (journal\logs) ; les donnees de l'outil (%LOCALAPPDATA%\victory) ; les
# fichiers de vidage de nos programmes (CrashDumps) ; l'absence du dossier de donnees du launcher.
function Get-Instantane {
    $l = New-Object System.Collections.Generic.List[string]
    $nos = '^(HNH Launcher\.exe|hnh-maj\.exe|essai-vidage\.exe|essai-materiel\.exe)'
    $permis = @{
        (Join-Path $Modele 'outil') = '.'
        $Modele = '^(HNH Launcher\.exe.*|Lanceur\.cmd|LISEZ-MOI\.md|.*\.lnk|outil|jeu|journal|images-enregistrees|maj-hnh)$'
        (Join-Path $Modele 'maj-hnh') = '.'
        (Join-Path $Modele 'journal') = '^(launcher|rapports|sauvegardes-vodka|logs)$'
        (Join-Path $Modele 'journal\logs') = '.'
        (Join-Path $vraiLocal 'victory') = '.'
        (Join-Path $vraiLocal 'CrashDumps') = $nos
    }
    foreach ($d in @($permis.Keys | Sort-Object)) {
        if (-not (Test-Path -LiteralPath $d)) { $l.Add("$d|absent"); continue }
        foreach ($i in (Get-ChildItem -LiteralPath $d -Force | Where-Object { $_.Name -match $permis[$d] } | Sort-Object Name)) {
            if ($i.PSIsContainer) { $l.Add(('{0}\{1}|<DIR>' -f $d, $i.Name)) }
            else { $l.Add(('{0}\{1}|{2}|{3}' -f $d, $i.Name, $i.Length, $i.LastWriteTimeUtc.ToString('o'))) }
        }
    }
    $l.Add('dossier de donnees du launcher present : ' + (Test-Path -LiteralPath (Join-Path $vraiLocal 'HNH-Launcher')))
    return , $l.ToArray()
}
function Compare-Instantane([string[]]$avant, [string[]]$apres) {
    $a = @{}; foreach ($x in $avant) { $a[$x] = 1 }
    $b = @{}; foreach ($x in $apres) { $b[$x] = 1 }
    $d = New-Object System.Collections.Generic.List[string]
    foreach ($x in $avant) { if (-not $b.ContainsKey($x)) { $d.Add("avant : $x") } }
    foreach ($x in $apres) { if (-not $a.ContainsKey($x)) { $d.Add("apres : $x") } }
    return , $d.ToArray()
}
function Verif-RienChange([string]$nom, [string[]]$avant, [string[]]$apres) {
    $d = Compare-Instantane $avant $apres
    Verif $nom ($d.Count -eq 0) ("{0} entrees comparees" -f $avant.Count)
    foreach ($x in $d) { Note "      $x" }
}

function Invoke-Compilation([string]$version, [string]$vers, [string]$definitions, [switch]$sansEssais, [string]$trace) {
    Assert-PasDeJeu "la compilation de la version $version"
    $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $ici 'compiler.ps1'), '-Version', $version)
    if ($vers) { $a += @('-Sortie', $vers) }
    if ($definitions) { $a += @('-Definitions', $definitions) }
    if ($sansEssais) { $a += '-SansEssais' }
    $s = @(& powershell.exe @a | ForEach-Object { [string]$_ })
    $code = $LASTEXITCODE
    if ($trace) { [System.IO.File]::WriteAllLines((Join-Path $resultats $trace), [string[]]$s, $utf8) }
    foreach ($l in $s) { if ($l -match 'octets  sha256|ERREUR|ECHEC|error|warning|Le jeu tourne') { Note "    $l" } }
    if ($code -eq 3) { Note 'LE JEU TOURNE : la compilation ne s''est pas faite.'; Finir 3 }
    return $code
}

# ---------------------------------------------------------------------------------------------

function Etape-Compiler {
    Titre 'Compilation de la version 1.1.0'
    $code = Invoke-Compilation '1.1.0' '' '' -trace 'compilation.txt'
    Verif 'compilation' ($code -eq 0 -and (Test-Path -LiteralPath $exe)) "code $code"
    if ($code -ne 0) { Finir 1 }
}

function Etape-Vidage {
    Titre 'Fichier de vidage ecrit par essai-vidage.exe'
    $dmp = Join-Path $racineEssai 'essai.dmp'
    if (Test-Path -LiteralPath $dmp) { Remove-Item -LiteralPath $dmp -Force }
    $avant = Get-Instantane
    $r = Invoke-Console $exeVidage ('"' + $dmp + '"')
    $apres = Get-Instantane
    $signature = ''
    if (Test-Path -LiteralPath $dmp) {
        $f = [System.IO.File]::OpenRead($dmp)
        try { $o = New-Object byte[] 4; $null = $f.Read($o, 0, 4); $signature = [System.Text.Encoding]::ASCII.GetString($o) } finally { $f.Dispose() }
    }
    Verif 'le programme attrape sa faute et ecrit le fichier de vidage' ($r.Code -eq 0 -and $signature -eq 'MDMP') ("code {0} ; signature {1} ; {2}" -f $r.Code, $signature, $r.Sortie)
    Verif-RienChange 'rien de neuf chez l''utilisateur (pas de vidage dans CrashDumps)' $avant $apres
}

function Etape-Essai {
    Titre 'Essai complet : "HNH Launcher.exe" --essai'
    $d = Join-Path $racineEssai 'essai'
    if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force }
    $dmp = Join-Path $racineEssai 'essai.dmp'
    $arguments = '--essai "{0}" --modele "{1}" --exe-materiel "{2}"' -f $d, $Modele, $exeMateriel
    if (Test-Path -LiteralPath $dmp) { $arguments += ' --minidump "' + $dmp + '"' }
    # (Le vrai fichier de reglages de l'outil, lu seulement : l'essai en fait une copie pour "appliquer".)
    $vs = Join-Path $vraiLocal 'victory\victory-settings.txt'
    if (Test-Path -LiteralPath $vs) { $arguments += ' --reglages-outil "' + $vs + '"' }
    $avant = Get-Instantane
    $code = Start-Cache $exe $arguments 900
    $apres = Get-Instantane
    $f = Join-Path $d 'essai-resultat.txt'
    $derniere = '(pas de fichier de resultat)'
    if (Test-Path -LiteralPath $f) {
        Copy-Item -LiteralPath $f -Destination (Join-Path $resultats 'essai-resultat.txt') -Force
        $lignes = [System.IO.File]::ReadAllLines($f, [System.Text.Encoding]::UTF8)
        foreach ($l in $lignes) { if ($l -match 'ECHEC') { Note "    $l" } }
        $derniere = @($lignes | Where-Object { $_.Trim() })[-1]
    }
    Verif 'l''essai complet passe' ($code -eq 0) "code $code ; $derniere"
    Verif-RienChange 'rien de change chez l''utilisateur pendant l''essai' $avant $apres
}

function Etape-Diagnostic {
    Titre 'Diagnostic du vrai PC (installation modele lue seulement)'
    $d = Join-Path $racineEssai 'diag'
    $donnees = Join-Path $d 'donnees'
    $f1 = Join-Path $d 'diagnostic.txt'
    $avant = Get-Instantane
    $code = Start-Cache $exe ('--diagnostic "{0}" --installation "{1}" --donnees "{2}"' -f $f1, $Modele, $donnees) 300
    $apres = Get-Instantane
    Verif 'diagnostic ecrit (texte et JSON)' ($code -eq 0 -and (Test-Path -LiteralPath $f1) -and (Test-Path -LiteralPath ($f1 + '.json'))) "code $code"
    Verif-RienChange 'rien de change chez l''utilisateur pendant le diagnostic' $avant $apres
    if (Test-Path -LiteralPath $f1) {
        Copy-Item -LiteralPath $f1 -Destination (Join-Path $resultats 'diagnostic-reel.txt') -Force
        Copy-Item -LiteralPath ($f1 + '.json') -Destination (Join-Path $resultats 'diagnostic-reel.json') -Force
        $t = Lire $f1
        Verif 'sans la commande "hardware" : DirectX 12 dit non verifie, sans echec' ($t -match 'non v.rifi. avec cette version de l.outil' -or $t -match 'niveau 12') (@($t -split "`r?`n" | Where-Object { $_ -match 'DirectX 12' })[0])
    }
    # La meme chose avec un programme qui repond comme le fera "victory.exe hardware", et le fichier de vidage de l'essai.
    $f2 = Join-Path $d 'diagnostic-reponse.txt'
    $arguments = '--diagnostic "{0}" --installation "{1}" --donnees "{2}" --exe-materiel "{3}"' -f $f2, $Modele, $donnees, $exeMateriel
    $dmp = Join-Path $racineEssai 'essai.dmp'
    if (Test-Path -LiteralPath $dmp) { $arguments += ' --minidump "' + $dmp + '"' }
    $code = Start-Cache $exe $arguments 300
    Verif 'diagnostic avec la reponse JSON de "hardware"' ($code -eq 0 -and (Lire $f2) -match 'niveau 12') "code $code"
    if (Test-Path -LiteralPath $f2) { Copy-Item -LiteralPath $f2 -Destination (Join-Path $resultats 'diagnostic-avec-reponse-hardware.txt') -Force }
}

function Etape-Rapport {
    Titre 'Rapport zip depuis les vrais fichiers (lus seulement)'
    $d = Join-Path $racineEssai 'rapport'
    if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force }
    $avant = Get-Instantane
    $code = Start-Cache $exe ('--rapport "{0}" --installation "{1}" --donnees "{2}" --resultat "{3}"' -f $d, $Modele, (Join-Path $racineEssai 'diag\donnees'), (Join-Path $d 'resultat.txt')) 300
    $apres = Get-Instantane
    $zip = $null
    if (Test-Path -LiteralPath $d) { $zip = @(Get-ChildItem -LiteralPath $d -Filter 'rapport-hnh-*.zip' | Sort-Object LastWriteTime)[-1] }
    Verif 'rapport cree' ($code -eq 0 -and $null -ne $zip) "code $code"
    Verif-RienChange 'rien de change chez l''utilisateur pendant la creation du rapport' $avant $apres
    if ($null -eq $zip) { return }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $entrees = @()
    $z = [System.IO.Compression.ZipFile]::OpenRead($zip.FullName)
    try { $entrees = @($z.Entries | ForEach-Object { New-Object psobject -Property @{ Nom = $_.FullName; Taille = $_.Length; Compresse = $_.CompressedLength } }) } finally { $z.Dispose() }
    # Les noms des fichiers du jeu (liste lue, rien d'autre) : aucun ne doit etre dans le zip.
    $nomsJeu = @{}
    $dossierJeu = Join-Path $Modele 'jeu'
    if (Test-Path -LiteralPath $dossierJeu) { foreach ($i in (Get-ChildItem -LiteralPath $dossierJeu -Recurse -File -Force)) { $nomsJeu[$i.Name.ToLower()] = 1 } }
    $permis = '^(diagnostic\.txt|diagnostic\.json|dernier-plantage\.txt|derniere-verification\.txt|LISEZ-MOI\.txt|launcher/launcher-\d{8}\.log|journaux-du-jeu/victory-nvidia-play-[\d-]+\.log|journaux-du-jeu/crashes\.log|reglages/(lanceur-reglages\.json|version-hnh\.txt|victory-settings\.txt)|plantage/[^/]+\.dmp)$'
    $liste = New-Object System.Collections.Generic.List[string]
    $liste.Add(('{0} ({1} octets)' -f $zip.Name, $zip.Length))
    $total = 0
    $fautifs = @()
    foreach ($e in $entrees) {
        $liste.Add(('{0,12} octets ({1,10} dans le zip)  {2}' -f $e.Taille, $e.Compresse, $e.Nom))
        $total += $e.Taille
        if ($e.Nom -notmatch $permis -or $nomsJeu.ContainsKey((Split-Path -Leaf $e.Nom).ToLower())) { $fautifs += $e.Nom }
    }
    $liste.Add(('{0} fichiers, {1} octets une fois sortis du zip ; fichiers du jeu connus (noms) : {2}' -f $entrees.Count, $total, $nomsJeu.Count))
    [System.IO.File]::WriteAllLines((Join-Path $resultats 'rapport-contenu.txt'), [string[]]$liste.ToArray(), $utf8)
    foreach ($l in $liste) { Note "    $l" }
    Verif 'le zip ne contient aucun fichier du jeu, aucune sauvegarde, aucun cache' ($fautifs.Count -eq 0 -and $entrees.Count -ge 5) ("{0} fichiers ; hors liste : {1}" -f $entrees.Count, ($fautifs -join ', '))
    $lisez = ''
    $z = [System.IO.Compression.ZipFile]::OpenRead($zip.FullName)
    try {
        $e = $z.GetEntry('LISEZ-MOI.txt')
        if ($e) { $r = New-Object System.IO.StreamReader($e.Open(), [System.Text.Encoding]::UTF8); try { $lisez = $r.ReadToEnd() } finally { $r.Dispose() } }
    } finally { $z.Dispose() }
    Verif 'LISEZ-MOI.txt previent pour le nom du PC, le nom d''utilisateur et le materiel' ($lisez -match 'nom de ce PC' -and $lisez -match 'nom d.utilisateur' -and $lisez -match 'mat.riel')
}

# Une copie de l'outil (jamais l'original) ou le lanceur peut etre charge sans risque.
function New-Copie {
    $c = Join-Path $racineEssai 'copie'
    $la = Join-Path $racineEssai 'copie-localappdata'
    if (Test-Path -LiteralPath (Join-Path $c 'outil\lanceur.ps1')) { return $c }
    foreach ($x in (Join-Path $c 'outil'), (Join-Path $c 'jeu'), (Join-Path $c 'journal\logs'), (Join-Path $la 'victory')) { New-Item -ItemType Directory -Path $x -Force | Out-Null }
    foreach ($f in 'victory.exe', 'lanceur.ps1', 'lanceur-fenetre.ps1', 'version-hnh.txt', 'hnh.ico', 'lanceur-reglages.json', 'touches.ini') {
        $s = Join-Path $Modele "outil\$f"
        if (Test-Path -LiteralPath $s) { Copy-Item -LiteralPath $s -Destination (Join-Path $c "outil\$f") }
    }
    foreach ($f in 'Lanceur.cmd', 'LISEZ-MOI.md') {
        $s = Join-Path $Modele $f
        if (Test-Path -LiteralPath $s) { Copy-Item -LiteralPath $s -Destination (Join-Path $c $f) }
    }
    # (Un vrai programme, le mien, sous le nom de celui du jeu : il n'est jamais lance.)
    Copy-Item -LiteralPath $exe -Destination (Join-Path $c 'jeu\game_scarlett_master.exe')
    $o = New-Object byte[] (3MB)
    (New-Object System.Random 5).NextBytes($o)
    [System.IO.File]::WriteAllBytes((Join-Path $c 'jeu\donnees-1.rpf'), $o)
    (New-Object System.Random 6).NextBytes($o)
    [System.IO.File]::WriteAllBytes((Join-Path $c 'jeu\donnees-2.rpf'), $o)
    $logs = Join-Path $Modele 'journal\logs'
    if (Test-Path -LiteralPath $logs) {
        foreach ($i in @(Get-ChildItem -LiteralPath $logs -Filter 'victory-nvidia-play-*.log' | Sort-Object LastWriteTime -Descending | Select-Object -First 3)) { Copy-Item -LiteralPath $i.FullName -Destination (Join-Path $c "journal\logs\$($i.Name)") }
        $s = Join-Path $logs 'crashes.log'
        if (Test-Path -LiteralPath $s) { Copy-Item -LiteralPath $s -Destination (Join-Path $c 'journal\logs\crashes.log') }
    }
    $s = Join-Path $Modele 'journal\essais.txt'
    if (Test-Path -LiteralPath $s) { Copy-Item -LiteralPath $s -Destination (Join-Path $c 'journal\essais.txt') }
    $s = Join-Path $vraiLocal 'victory\victory-settings.txt'
    if (Test-Path -LiteralPath $s) { Copy-Item -LiteralPath $s -Destination (Join-Path $la 'victory\victory-settings.txt') }
    return $c
}

function Get-Arbre([string[]]$dossiers) {
    $l = New-Object System.Collections.Generic.List[string]
    foreach ($d in $dossiers) {
        if (-not (Test-Path -LiteralPath $d)) { continue }
        foreach ($i in (Get-ChildItem -LiteralPath $d -Recurse -File -Force | Sort-Object FullName)) {
            $l.Add(('{0}|{1}|{2}|{3}' -f $i.FullName, $i.Length, $i.LastWriteTimeUtc.ToString('o'), (Sha $i.FullName)))
        }
    }
    return , $l.ToArray()
}

function Etape-Pont {
    Titre 'Pont vers lanceur.ps1 : etat, commande, resume, sur une copie de l''outil'
    $c = New-Copie
    $la = Join-Path $racineEssai 'copie-localappdata'
    $donnees = Join-Path $racineEssai 'copie-donnees-pont'
    $env2 = @{ 'LOCALAPPDATA' = $la }
    $journalJeu = @(Get-ChildItem -LiteralPath (Join-Path $c 'journal\logs') -Filter 'victory-nvidia-play-*.log' -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending)[0]
    # (La copie et les donnees de l'outil ; le reste du faux LOCALAPPDATA est a PowerShell et a Windows.)
    $surveilles = @($c, (Join-Path $la 'victory'))
    # (materiel-hnh.json : ce que l'outil dit du materiel du PC, que le lanceur garde a sa
    # premiere lecture. Lire l'etat peut donc l'ecrire ; rien d'autre ne doit l'etre.)
    $avantCopie = @((Get-Arbre $surveilles) | Where-Object { $_ -notmatch 'materiel-hnh\.json\|' })
    $avant = Get-Instantane
    foreach ($op in 'etat', 'commande', 'resume') {
        $f = Join-Path $racineEssai "pont-$op.txt"
        $arguments = '--pont {0} --installation "{1}" --donnees "{2}" --resultat "{3}"' -f $op, $c, $donnees, $f
        if ($op -eq 'resume' -and $journalJeu) { $arguments += ' --journal-jeu "' + $journalJeu.FullName + '"' }
        $code = Start-Cache $exe $arguments 300 $env2
        $t = Lire $f
        $premiere = @($t -split "`r?`n")[0]
        $attendu = '@@' + $op + ' '
        if ($op -eq 'resume') { $attendu = '@@resume ' }
        Verif "pont : $op" ($code -eq 0 -and $premiere -match '^REUSSI' -and $t.Contains($attendu) -and $t -match '@@fin 0') "code $code ; $premiere"
        if ($t) { [System.IO.File]::WriteAllText((Join-Path $resultats "pont-$op.txt"), $t, $utf8) }
    }
    $apres = Get-Instantane
    $apresCopie = @((Get-Arbre $surveilles) | Where-Object { $_ -notmatch 'materiel-hnh\.json\|' })
    $d = Compare-Instantane $avantCopie $apresCopie
    Verif 'ces trois operations n''ont rien ecrit dans la copie ni dans les donnees de l''outil' ($d.Count -eq 0) ("{0} fichiers compares (taille, date, empreinte) ; materiel-hnh.json n'est pas compte" -f $avantCopie.Count)
    foreach ($x in $d) { Note "      $x" }
    Verif-RienChange 'rien de change chez l''utilisateur pendant les operations du pont' $avant $apres
    $code = Start-Cache $exe ('--pont jouer --installation "{0}" --donnees "{1}"' -f $c, $donnees) 60 $env2
    Verif 'les operations qui lancent quelque chose sont refusees en ligne de commande' ($code -eq 92) "--pont jouer : code $code"
}

function New-PetiteInstallation([string]$d) {
    foreach ($x in (Join-Path $d 'outil'), (Join-Path $d 'jeu')) { New-Item -ItemType Directory -Path $x -Force | Out-Null }
    foreach ($f in 'victory.exe', 'lanceur.ps1', 'version-hnh.txt', 'hnh.ico') {
        $s = Join-Path $Modele "outil\$f"
        if (Test-Path -LiteralPath $s) { Copy-Item -LiteralPath $s -Destination (Join-Path $d "outil\$f") }
    }
    Copy-Item -LiteralPath $exeMateriel -Destination (Join-Path $d 'jeu\game_scarlett_master.exe')
    $o = New-Object byte[] (1MB)
    (New-Object System.Random 3).NextBytes($o)
    [System.IO.File]::WriteAllBytes((Join-Path $d 'jeu\donnees.rpf'), $o)
}

function Get-Resultats {
    return @(Get-ChildItem -LiteralPath $temp -Directory -Filter 'HNH-Launcher-maj-*' -ErrorAction SilentlyContinue |
        ForEach-Object { Get-ChildItem -LiteralPath $_.FullName -Filter '*.resultat' -ErrorAction SilentlyContinue } | ForEach-Object { $_.FullName })
}
function Wait-Resultat([string[]]$dejaVus, [int]$secondes) {
    $fin = (Get-Date).AddSeconds($secondes)
    while ((Get-Date) -lt $fin) {
        $neufs = @(Get-Resultats | Where-Object { $dejaVus -notcontains $_ })
        if ($neufs.Count -gt 0) { Start-Sleep -Milliseconds 400; return $neufs[0] }
        Start-Sleep -Milliseconds 500
    }
    return $null
}
function Get-DossiersMaj { return @(Get-ChildItem -LiteralPath $temp -Directory -Filter 'HNH-Launcher-maj-*' -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName }) }

function Etape-Maj {
    Titre 'Mise a jour du launcher par lui-meme'
    $m = Join-Path $racineEssai 'maj'
    if (Test-Path -LiteralPath $m) { Remove-Item -LiteralPath $m -Recurse -Force }
    New-Item -ItemType Directory -Path $m -Force | Out-Null
    $la = Join-Path $m 'localappdata'
    New-Item -ItemType Directory -Path $la -Force | Out-Null
    $env2 = @{ 'LOCALAPPDATA' = $la }
    $avantMaj = Get-Instantane
    $code = Invoke-Compilation '1.2.0' (Join-Path $racineEssai 'v120') '' -sansEssais -trace 'compilation-1.2.0.txt'
    Verif 'version 1.2.0 compilee' ($code -eq 0) "code $code"
    $code2 = Invoke-Compilation '1.3.0' (Join-Path $racineEssai 'v130') 'ESSAI_DEFECTUEUX' -sansEssais -trace 'compilation-1.3.0-defectueuse.txt'
    Verif 'version 1.3.0 compilee, faite expres pour ne jamais confirmer' ($code2 -eq 0) "code $code2"
    if ($code -ne 0 -or $code2 -ne 0) { return }
    $v120 = Join-Path $racineEssai 'v120\HNH Launcher.exe'
    $v130 = Join-Path $racineEssai 'v130\HNH Launcher.exe'
    $sha110 = Sha $exe
    $sha120 = Sha $v120
    $sha130 = Sha $v130
    Note "    1.1.0 : $sha110"
    Note "    1.2.0 : $sha120"
    Note "    1.3.0 : $sha130 (defectueuse)"
    $modeleInst = Join-Path $m 'modele'
    New-PetiteInstallation $modeleInst

    # --- A : la mise a jour reussit ---
    Note '  -- A : de la 1.1.0 a la 1.2.0'
    $srcA = Join-Path $m 'source-a'
    $code = Start-Cache $v120 ('--preparer-source "{0}" --installation "{1}" --donnees "{2}" --resultat "{3}"' -f $srcA, $modeleInst, (Join-Path $m 'donnees-prep-a'), (Join-Path $m 'prep-a.txt')) 300 $env2
    Verif 'A : source preparee par la version 1.2.0' ($code -eq 0 -and (Sha (Join-Path $srcA 'HNH Launcher.exe')) -eq $sha120) ("code $code ; " + @((Lire (Join-Path $m 'prep-a.txt')) -split "`r?`n")[0])
    $inst = Join-Path $m 'inst'
    Copy-Item -LiteralPath $modeleInst -Destination $inst -Recurse
    $instExe = Join-Path $inst 'HNH Launcher.exe'
    Copy-Item -LiteralPath $exe -Destination $instExe
    $donnees = Join-Path $m 'donnees'
    $ligne = '--sans-fenetre --installation "{0}" --source "{1}" --donnees "{2}"' -f $inst, $srcA, $donnees
    $vus = Get-Resultats
    $code = Start-Cache $instExe $ligne 120 $env2
    Verif 'A : la 1.1.0 trouve la 1.2.0 dans la source et lance sa mise a jour' ($code -eq 10) "code $code"
    $res = Wait-Resultat $vus 90
    $texte = '(pas de resultat)'
    if ($res) { $texte = Lire $res }
    Verif 'A : le programme de mise a jour annonce la reussite' ($texte -eq 'reussi') $texte
    $fini = Wait-FinProcessus 40
    Verif 'A : la version en place est la 1.2.0 (meme empreinte que celle compilee)' ((Get-VersionExe $instExe) -eq '1.2.0' -and (Sha $instExe) -eq $sha120) ("version " + (Get-VersionExe $instExe))
    Verif 'A : l''ancienne version est gardee a cote' ((Sha ($instExe + '.ancien')) -eq $sha110 -and -not (Test-Path -LiteralPath ($instExe + '.nouveau'))) ("HNH Launcher.exe.ancien : version " + (Get-VersionExe ($instExe + '.ancien')))
    $sf = Lire (Join-Path $donnees 'sans-fenetre.txt')
    Verif 'A : la nouvelle version a demarre, confirme et le dit' ($fini -and $sf -match 'version=1\.2\.0' -and $sf -match 'message=Le launcher a .t. mis . jour : version 1\.2\.0' -and $sf -match 'code=0') (($sf -split "`r?`n" | Where-Object { $_ -match '^(version|message|code)=' }) -join ' ; ')

    # --- B1 : la source annonce une empreinte qui n'est pas celle du fichier ---
    Note '  -- B1 : empreinte SHA-256 annoncee par la source differente de celle du fichier'
    $srcB = Join-Path $m 'source-b1'
    Copy-Item -LiteralPath $srcA -Destination $srcB -Recurse
    $fm = Join-Path $srcB 'hnh-source.json'
    $octets = [System.IO.File]::ReadAllBytes($fm)
    $avecMarque = ($octets.Length -ge 3 -and $octets[0] -eq 0xEF -and $octets[1] -eq 0xBB -and $octets[2] -eq 0xBF)
    $t = [System.IO.File]::ReadAllText($fm, [System.Text.Encoding]::UTF8)
    $present = $t.Contains($sha120)
    $t = $t.Replace($sha120, $sha110)
    if ($avecMarque) { [System.IO.File]::WriteAllText($fm, $t, $utf8) } else { [System.IO.File]::WriteAllText($fm, $t, $utf8SansMarque) }
    $instB = Join-Path $m 'inst-b1'
    Copy-Item -LiteralPath $modeleInst -Destination $instB -Recurse
    $instBExe = Join-Path $instB 'HNH Launcher.exe'
    Copy-Item -LiteralPath $exe -Destination $instBExe
    $donneesB = Join-Path $m 'donnees-b1'
    $dossiersAvant = Get-DossiersMaj
    $code = Start-Cache $instBExe ('--sans-fenetre --installation "{0}" --source "{1}" --donnees "{2}"' -f $instB, $srcB, $donneesB) 120 $env2
    $null = Wait-FinProcessus 20
    $sf = Lire (Join-Path $donneesB 'sans-fenetre.txt')
    $refus = @($sf -split "`r?`n" | Where-Object { $_ -match '^refus=' })[0]
    Verif 'B1 : mise a jour refusee (code 11), avec la raison' ($present -and $code -eq 11 -and $refus -match '^refus=.{10,}') "code $code ; $refus"
    Verif 'B1 : rien n''a ete remplace, rien n''a ete laisse' ((Sha $instBExe) -eq $sha110 -and -not (Test-Path -LiteralPath ($instBExe + '.nouveau')) -and -not (Test-Path -LiteralPath ($instBExe + '.nouveau.partiel')) -and -not (Test-Path -LiteralPath ($instBExe + '.ancien')) -and (Get-DossiersMaj).Count -eq $dossiersAvant.Count) ("version en place : " + (Get-VersionExe $instBExe) + " ; le programme de mise a jour n'a pas ete lance")

    # --- B2 : le programme de mise a jour recoit un fichier qui n'a pas l'empreinte attendue ---
    Note '  -- B2 : le programme de mise a jour lui-meme recontrole l''empreinte avant l''echange'
    $instC = Join-Path $m 'inst-b2'
    Copy-Item -LiteralPath $modeleInst -Destination $instC -Recurse
    $instCExe = Join-Path $instC 'HNH Launcher.exe'
    Copy-Item -LiteralPath $exe -Destination $instCExe
    Copy-Item -LiteralPath $v120 -Destination ($instCExe + '.nouveau')
    $donneesC = Join-Path $m 'donnees-b2'
    $jeton = [guid]::NewGuid().ToString('N')
    $dm = Join-Path $temp ('HNH-Launcher-maj-' + $jeton)
    New-Item -ItemType Directory -Path $dm -Force | Out-Null
    Copy-Item -LiteralPath $exeMaj -Destination (Join-Path $dm 'hnh-maj.exe')
    $pidMort = 99000
    while (Get-Process -Id $pidMort -ErrorAction SilentlyContinue) { $pidMort += 4 }
    $relance = '--donnees "{0}" --installation "{1}" --sans-fenetre' -f $donneesC, $instC
    $ligne2 = '--pid {0} --exe "{1}" --nouveau "{2}" --sha256 {3} --jeton {4} --dossier "{5}" --journal "{6}" --relance {7}' -f $pidMort, $instCExe, ($instCExe + '.nouveau'), $sha110, $jeton, $dm, (Join-Path $donneesC 'journal'), [Convert]::ToBase64String([System.Text.Encoding]::UTF8.GetBytes($relance))
    $code = Start-Cache (Join-Path $dm 'hnh-maj.exe') $ligne2 120 $env2
    $null = Wait-FinProcessus 30
    $texte = Lire (Join-Path $dm ($jeton + '.resultat'))
    Verif 'B2 : refus avant l''echange (code 4)' ($code -eq 4 -and $texte -match '^refus : ') "code $code ; $texte"
    Verif 'B2 : l''ancien fichier est intact, le fichier refuse est retire' ((Sha $instCExe) -eq $sha110 -and -not (Test-Path -LiteralPath ($instCExe + '.nouveau')) -and -not (Test-Path -LiteralPath ($instCExe + '.ancien')))
    $sf = Lire (Join-Path $donneesC 'sans-fenetre.txt')
    Verif 'B2 : l''ancienne version, relancee, dit que la mise a jour a echoue' ($sf -match 'version=1\.1\.0' -and $sf -match 'message=La mise . jour du launcher.* a .chou.') (@($sf -split "`r?`n" | Where-Object { $_ -match '^message=' })[0])

    # --- C : la nouvelle version ne confirme pas : retour a l'ancienne ---
    Note '  -- C : la 1.3.0 defectueuse ne confirme pas ; retour a la 1.2.0 (30 secondes d''attente)'
    $srcC = Join-Path $m 'source-c'
    $code = Start-Cache $v130 ('--preparer-source "{0}" --installation "{1}" --donnees "{2}" --resultat "{3}"' -f $srcC, $modeleInst, (Join-Path $m 'donnees-prep-c'), (Join-Path $m 'prep-c.txt')) 300 $env2
    Verif 'C : source preparee par la version 1.3.0' ($code -eq 0 -and (Sha (Join-Path $srcC 'HNH Launcher.exe')) -eq $sha130) "code $code"
    $ligne = '--sans-fenetre --installation "{0}" --source "{1}" --donnees "{2}"' -f $inst, $srcC, $donnees
    $vus = Get-Resultats
    $chrono = [System.Diagnostics.Stopwatch]::StartNew()
    $code = Start-Cache $instExe $ligne 120 $env2
    Verif 'C : la 1.2.0 trouve la 1.3.0 et lance sa mise a jour' ($code -eq 10) "code $code"
    $res = Wait-Resultat $vus 150
    $duree = $chrono.Elapsed.TotalSeconds
    $texte = '(pas de resultat)'
    if ($res) { $texte = Lire $res }
    Verif 'C : sans confirmation, le programme de mise a jour revient en arriere' ($texte -match '^retour : ') ("{0} (apres {1:0} s)" -f $texte, $duree)
    $fini = Wait-FinProcessus 40
    Verif 'C : la 1.2.0 est de nouveau en place, a l''octet pres' ((Sha $instExe) -eq $sha120 -and (Get-VersionExe $instExe) -eq '1.2.0') ("version " + (Get-VersionExe $instExe))
    Verif 'C : la version refusee est mise de cote' ((Sha ($instExe + '.refuse')) -eq $sha130 -and -not (Test-Path -LiteralPath ($instExe + '.ancien'))) ("HNH Launcher.exe.refuse : version " + (Get-VersionExe ($instExe + '.refuse')))
    $sf = Lire (Join-Path $donnees 'sans-fenetre.txt')
    Verif 'C : l''ancienne version, relancee, explique l''echec' ($fini -and $sf -match 'version=1\.2\.0' -and $sf -match 'message=La mise . jour du launcher vers la version 1\.3\.0 a .chou.') (@($sf -split "`r?`n" | Where-Object { $_ -match '^message=' })[0])
    $vus = Get-Resultats
    $dossiersAvant = Get-DossiersMaj
    $code = Start-Cache $instExe $ligne 120 $env2
    $null = Wait-FinProcessus 20
    $sf = Lire (Join-Path $donnees 'sans-fenetre.txt')
    Verif 'C : au demarrage suivant, la version refusee n''est pas retentee toute seule' ($code -eq 0 -and (Get-DossiersMaj).Count -eq $dossiersAvant.Count -and $sf -match 'maj=.*ne sera pas retent' -and (Sha $instExe) -eq $sha120) ("code $code ; " + @($sf -split "`r?`n" | Where-Object { $_ -match '^maj=' })[0])

    # Les journaux (celui du launcher recoit aussi les lignes du programme de mise a jour).
    foreach ($x in @(@('donnees', 'maj-journal-A-et-C.txt'), @('donnees-b1', 'maj-journal-B1.txt'), @('donnees-b2', 'maj-journal-B2.txt'))) {
        $j = @(Get-ChildItem -LiteralPath (Join-Path $m ($x[0] + '\journal')) -Filter 'launcher-*.log' -ErrorAction SilentlyContinue)[0]
        if ($j) { Copy-Item -LiteralPath $j.FullName -Destination (Join-Path $resultats $x[1]) -Force }
    }
    Verif 'aucun programme des essais ne reste en marche' (@(Get-Restes).Count -eq 0)
    Verif-RienChange 'rien de change chez l''utilisateur pendant les mises a jour' $avantMaj (Get-Instantane)
}

# (Une cle de signature enregistree dans Windows sous ce nom : les essais n'en creent jamais.)
function Test-CleWindows {
    try { return [System.Security.Cryptography.CngKey]::Exists('HNH-Publication') } catch { return $false }
}

function Etape-Depot {
    Titre 'Mises a jour par le depot, sans reseau : "HNH Launcher.exe" --essai-depot'
    $d = Join-Path $racineEssai 'depot'
    if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force }
    $arguments = '--essai-depot "{0}"' -f $d
    # (Le dossier de jeu de notre VODKA : seuls les noms et les tailles de ses fichiers sont lus.)
    $vodka = Join-Path $Modele 'outil\hnh-vodka\VODKA'
    if (Test-Path -LiteralPath $vodka) { $arguments += ' --modele-vodka "' + $vodka + '"' }
    # (Les cles PUBLIQUES rangees dans le launcher a la compilation : leurs identifiants, que l'essai compare.)
    $fichierCles = Join-Path $ici 'ressources\cles-publication.txt'
    if (Test-Path -LiteralPath $fichierCles) {
        $shaCles = [System.Security.Cryptography.SHA256]::Create()
        $idsCles = @()
        foreach ($ligneCle in [System.IO.File]::ReadAllLines($fichierCles)) {
            $tCle = $ligneCle.Trim()
            if (-not $tCle -or $tCle.StartsWith('#')) { continue }
            $bCle = [Convert]::FromBase64String(($tCle -split '\s+')[-1])
            $idsCles += (-join ($shaCles.ComputeHash($bCle) | ForEach-Object { $_.ToString('x2') })).Substring(0, 16)
        }
        if ($idsCles.Count -gt 0) { $arguments += ' --cles-attendues "' + ($idsCles -join ',') + '"' }
    }
    $cleAvant = Test-CleWindows
    $avant = Get-Instantane
    $code = Start-Cache $exe $arguments 900
    $apres = Get-Instantane
    $f = Join-Path $d 'essai-depot-resultat.txt'
    $derniere = '(pas de fichier de resultat)'
    if (Test-Path -LiteralPath $f) {
        Copy-Item -LiteralPath $f -Destination (Join-Path $resultats 'essai-depot-resultat.txt') -Force
        $lignes = [System.IO.File]::ReadAllLines($f, [System.Text.Encoding]::UTF8)
        foreach ($l in $lignes) { if ($l -match 'ECHEC') { Note "    $l" } }
        $derniere = @($lignes | Where-Object { $_.Trim() })[-1]
    }
    $classement = Join-Path $d 'classement-vodka.txt'
    if (Test-Path -LiteralPath $classement) { Copy-Item -LiteralPath $classement -Destination (Join-Path $resultats 'classement-vodka.txt') -Force }
    Verif 'les essais du depot passent' ($code -eq 0) "code $code ; $derniere"
    Verif 'aucune cle de signature enregistree dans Windows par les essais' ((Test-CleWindows) -eq $cleAvant) ("cle HNH-Publication presente avant : {0}, apres : {1}" -f $cleAvant, (Test-CleWindows))
    Verif-RienChange 'rien de change chez l''utilisateur pendant les essais du depot' $avant $apres
}

function Etape-Installation {
    Titre 'Installation en un clic et pack HNH-Setup, sans reseau : "HNH Launcher.exe" --essai-installation'
    $d = Join-Path $racineEssai 'installation'
    if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force }
    $arguments = '--essai-installation "{0}"' -f $d
    # (Le vrai jeu : sa liste et son fichier de configuration sont lus, rien d'autre ; notre build : copie dans le pack d'essai.)
    $jeuReel = Join-Path $Modele 'jeu'
    if (Test-Path -LiteralPath (Join-Path $jeuReel 'MicrosoftGame.Config')) { $arguments += ' --jeu-reel "' + $jeuReel + '"' }
    $vodkaReel = Join-Path $Modele 'outil\hnh-vodka'
    if (Test-Path -LiteralPath (Join-Path $vodkaReel 'VODKA\vodka.exe')) { $arguments += ' --vodka-reel "' + $vodkaReel + '"' }
    # (Le paquet de VODKA tel que publie, que joue "GTA 6" : lu seulement, pour la publication des autres PC, D7.)
    $vodkaReference = Join-Path $Modele 'references-copie\vodka-0.6.3'
    if (Test-Path -LiteralPath (Join-Path $vodkaReference 'VODKA\vodka.exe')) { $arguments += ' --vodka-reference "' + $vodkaReference + '"' }
    $cleAvant = Test-CleWindows
    $avant = Get-Instantane
    $code = Start-Cache $exe $arguments 1800
    $apres = Get-Instantane
    $f = Join-Path $d 'essai-installation-resultat.txt'
    $derniere = '(pas de fichier de resultat)'
    if (Test-Path -LiteralPath $f) {
        Copy-Item -LiteralPath $f -Destination (Join-Path $resultats 'essai-installation-resultat.txt') -Force
        $lignes = [System.IO.File]::ReadAllLines($f, [System.Text.Encoding]::UTF8)
        foreach ($l in $lignes) { if ($l -match 'ECHEC') { Note "    $l" } }
        $derniere = @($lignes | Where-Object { $_.Trim() })[-1]
    }
    Verif 'les essais de l''installation passent' ($code -eq 0) "code $code ; $derniere"
    Verif 'aucune cle de signature enregistree dans Windows par les essais' ((Test-CleWindows) -eq $cleAvant) ("cle HNH-Publication presente avant : {0}, apres : {1}" -f $cleAvant, (Test-CleWindows))
    Verif-RienChange 'rien de change chez l''utilisateur pendant les essais de l''installation' $avant $apres
}

# Les mots interdits (tache 95, 13 dec. 2026) : rien de ce qui part (GitHub, autres PC) ne les contient. Les
# temoins prouvent que le controle les trouve ; leurs mots sont faits de codes de caracteres (ce script part avec
# le code).
function Etape-Noms {
    Titre 'Mots interdits (controle-noms.py) : fichiers suivis, README du depot, programme compile, packs de l''essai d''installation'
    $base = '-3 -I -X utf8 -B "' + (Join-Path $ici 'controle-noms.py') + '"'
    $readme = Join-Path $Modele 'outil\gh\README-depot.md'
    $arg = $base + ' --git "' + $ici + '" --travail'
    if (Test-Path -LiteralPath $readme) { $arg += ' --readme "' + $readme + '"' }
    $arg += ' --exe "' + $exe + '"'
    $packs = @(@('pack', 'pack-reference') | ForEach-Object { Join-Path $racineEssai ('installation\' + $_ + '\HNH-Setup') } | Where-Object { Test-Path -LiteralPath $_ })
    foreach ($p in $packs) { $arg += ' --paquet "' + $p + '"' }
    $r = Invoke-Console 'py' $arg 300
    $lignes = @($r.Sortie -split "`r?`n")
    foreach ($l in $lignes) { if ($l -like 'TROUVE*' -or $l -like 'ERREUR*') { Note ('    ' + $l) } }
    $lu = [string](@($lignes | Where-Object { $_ -like 'lu :*' }) | Select-Object -First 1)
    Verif 'aucun mot interdit dans ce qui part (fichiers suivis, README du depot, programme, packs)' ($r.Code -eq 0) ('code ' + $r.Code + ' ; ' + $lu)
    Verif 'les deux packs de l''essai d''installation sont relus' ($packs.Count -eq 2) ([string]$packs.Count + ' pack(s)' + $(if ($packs.Count -lt 2) { ' : lancer aussi l''etape installation' } else { '' }))
    $d = Join-Path $racineEssai 'noms'
    New-Item -ItemType Directory -Force $d | Out-Null
    $m1 = 'L' + [char]0x75 + 'cas'
    $m2 = 'fr' + [char]0x00E8 + 'res'
    $m3 = 'Famill' + [char]0x65
    $u16 = New-Object System.Text.UnicodeEncoding($false, $true)
    $temoins = @(
        @('utf8.txt', ('Le PC de ' + $m1 + '.'), $utf8SansMarque, 1, 'trouve (UTF-8)'),
        @('utf16.txt', ('Les ' + $m2 + '.'), $u16, 1, 'trouve (UTF-16)'),
        @('adresse.txt', ('https://github.com/' + $m1 + 'Compte/hnh-build et ' + $m1 + 'Compte/hnh-build'), $utf8SansMarque, 0, 'rien : le nom du compte dans une adresse GitHub est permis'),
        @('adresse-suite.txt', ('https://github.com/compte/' + $m1), $utf8SansMarque, 1, 'trouve : apres le nom du compte, l''adresse est lue'),
        @('edition.txt', ('Windows 11 ' + $m3), $utf8SansMarque, 1, 'trouve : l''exception de l''edition de Windows ne vaut que pour Diagnostic.cs')
    )
    foreach ($t in $temoins) {
        $f = Join-Path $d $t[0]
        [System.IO.File]::WriteAllText($f, ($t[1] + "`r`n"), $t[2])
        $r = Invoke-Console 'py' ($base + ' --texte "' + $f + '"') 60
        Verif ('temoin ' + $t[0] + ' : ' + $t[4]) ($r.Code -eq $t[3]) ('code ' + $r.Code)
    }
    # (La 1.5.1 : l'arbre du commit 3c814c1, publie avant la tache 95, doit etre refuse.)
    $vieux = '3c814c1'
    $r = Invoke-Console 'git' ('-C "' + $ici + '" cat-file -e ' + $vieux + '^{commit}') 30
    if ($r.Code -ne 0) { Note ('    commit ' + $vieux + ' absent de ce depot : temoin de la 1.5.1 non essaye'); return }
    $a = $base + ' --git "' + $ici + '" --ref ' + $vieux
    if (Test-Path -LiteralPath $readme) { $a += ' --readme "' + $readme + '"' }
    $r = Invoke-Console 'py' $a 120
    $v = [string](@($r.Sortie -split "`r?`n" | Where-Object { $_ -like 'VERDICT*' }) | Select-Object -First 1)
    Verif ('temoin : l''arbre de la 1.5.1 (' + $vieux + ') est refuse') ($r.Code -eq 1) ('code ' + $r.Code + ' ; ' + $v)
}

function Etape-Apercus {
    Titre 'Apercus : chaque page dessinee hors ecran, en PNG'
    $c = New-Copie
    $la = Join-Path $racineEssai 'copie-localappdata'
    $src = Join-Path $racineEssai 'copie-source'
    $donnees = Join-Path $racineEssai 'copie-donnees'
    $env2 = @{ 'LOCALAPPDATA' = $la }
    if (-not (Test-Path -LiteralPath (Join-Path $src 'hnh-source.json'))) {
        $code = Start-Cache $exe ('--preparer-source "{0}" --installation "{1}" --donnees "{2}" --resultat "{3}"' -f $src, $c, $donnees, (Join-Path $racineEssai 'copie-preparation.txt')) 600 $env2
        Verif 'une source est preparee depuis la copie' ($code -eq 0) ("code $code ; " + @((Lire (Join-Path $racineEssai 'copie-preparation.txt')) -split "`r?`n")[0])
        # Deux differences, pour que les pages aient quelque chose a montrer : un fichier change, un fichier absent.
        [System.IO.File]::AppendAllText((Join-Path $c 'LISEZ-MOI.md'), "`r`nligne ajoutee pour l'essai`r`n")
        Remove-Item -LiteralPath (Join-Path $c 'jeu\donnees-2.rpf') -Force
    }
    if (-not (Test-Path -LiteralPath $apercus)) { New-Item -ItemType Directory -Path $apercus -Force | Out-Null }
    Get-ChildItem -LiteralPath $apercus -File | Where-Object { $_.Extension -eq '.png' -or $_.Name -eq 'controle-textes.txt' } | Remove-Item -Force
    $avant = Get-Instantane
    $code = Start-Cache $exe ('--apercus "{0}" --installation "{1}" --source "{2}" --donnees "{3}" --exe-materiel "{4}"' -f $apercus, $c, $src, $donnees, $exeMateriel) 600 $env2
    $apres = Get-Instantane
    $png = @(Get-ChildItem -LiteralPath $apercus -Filter '*.png' -ErrorAction SilentlyContinue)
    $controle = Lire (Join-Path $apercus 'controle-textes.txt')
    $total = @($controle -split "`r?`n" | Where-Object { $_ -match '^Total' })[0]
    $vues = @($png | Where-Object { $_.Name -match '^\d' })
    $anim = @($png | Where-Object { $_.Name -match '^anim-ambiance-[ab]-96\.png$' })
    # (19 vues depuis la 1.2.0 : les trois de la page "Reglages du jeu", 06c, 06d et 06e ; 20 depuis la 1.5.0 : "Telechargement", 13.)
    Verif 'toutes les vues sont dessinees (21 vues x 3 formats)' ($vues.Count -eq 63) ("{0} images, {1:0.0} Mo" -f $png.Count, (($png | Measure-Object Length -Sum).Sum / 1MB))
    Verif 'aucun texte coupe' ($code -eq 0) "code $code ; $total"
    # (L'ambiance arretee sur deux instants : deux images de plus, et la part de l'image qui change.)
    $ambiance = [string]@($controle -split "`r?`n" | Where-Object { $_ -match '^Ambiance' })[0]
    Verif 'l''ambiance est dessinee a deux instants' ($anim.Count -eq 2 -and $ambiance -match 'en marche' -and $ambiance -notmatch 'NON DESSIN') $ambiance
    foreach ($l in @($controle -split "`r?`n" | Where-Object { $_ -match 'coup|d.passe|IMPOSSIBLE|NON DESSIN' -and $_ -notmatch 'aucun texte coup' })) { Note "    $l" }
    if ($controle) { [System.IO.File]::WriteAllText((Join-Path $resultats 'apercus-controle-textes.txt'), $controle, $utf8) }
    Verif-RienChange 'rien de change chez l''utilisateur pendant les apercus' $avant $apres
}

# Une petite installation comme celle du PC principal, faite de copies de vrais fichiers (lus
# seulement chez l'utilisateur) : la copie de reference (references-copie\vodka-0.6.3, celle que
# joue "GTA 6", avec la partie commune) et notre build (outil\hnh-vodka, sans partie). Les vodka.exe y
# sont copies tels quels pour que les paquets soient complets : ils ne sont jamais lances (les
# apercus ne font que dessiner les pages). game-dir.txt mene au vrai jeu, qui n'est que regarde. La
# partie est un fichier d'essai ; le secours est une copie de victory.exe ; le banc, une copie de
# jouer.ps1 (jamais lancee).
function New-CopieVodka {
    $c = Join-Path $racineEssai 'copie-vodka'
    if (Test-Path -LiteralPath $c) { return $c }
    $paquets = @(
        @{ Depuis = (Join-Path $Modele 'references-copie\vodka-0.6.3'); Vers = (Join-Path $c 'references-copie\vodka-0.6.3'); Partie = $true },
        @{ Depuis = (Join-Path $Modele 'outil\hnh-vodka'); Vers = (Join-Path $c 'outil\hnh-vodka'); Partie = $false }
    )
    foreach ($p in $paquets) {
        if (-not (Test-Path -LiteralPath (Join-Path $p.Depuis 'VODKA\vodka.exe'))) { continue }
        foreach ($x in 'VODKA\D3D12', 'VODKA\shader-replace', 'cache\pipelines\blobs', 'logs') { New-Item -ItemType Directory -Path (Join-Path $p.Vers $x) -Force | Out-Null }
        foreach ($f in 'VODKA\vodka.exe', 'VODKA\launch-banc.ps1', 'VODKA\bindings.ini', 'VODKA\D3D12\D3D12Core.dll', 'BUILD.txt', 'game-dir.txt', 'logs\play.log') {
            if (Test-Path -LiteralPath (Join-Path $p.Depuis $f)) { Copy-Item -LiteralPath (Join-Path $p.Depuis $f) -Destination (Join-Path $p.Vers $f) }
        }
        if ($p.Partie) {
            New-Item -ItemType Directory -Path (Join-Path $p.Vers 'data\7952987A\saves') -Force | Out-Null
            $s = Join-Path $p.Depuis 'data\7952987A\settings.ini'
            if (Test-Path -LiteralPath $s) { Copy-Item -LiteralPath $s -Destination (Join-Path $p.Vers 'data\7952987A\settings.ini') }
            $octets = New-Object byte[] 65536
            (New-Object System.Random 7).NextBytes($octets)
            [System.IO.File]::WriteAllBytes((Join-Path $p.Vers 'data\7952987A\saves\partie-essai.sav'), $octets)
        }
    }
    # (Le banc, pour que la page dise "partie mesuree" : jouer.ps1 n'est pas lance.)
    $jouer = Join-Path $Modele 'references-copie\banc-larp131\jouer.ps1'
    if (Test-Path -LiteralPath $jouer) {
        New-Item -ItemType Directory -Path (Join-Path $c 'references-copie\banc-larp131') -Force | Out-Null
        Copy-Item -LiteralPath $jouer -Destination (Join-Path $c 'references-copie\banc-larp131\jouer.ps1')
    }
    New-Item -ItemType Directory -Path (Join-Path $c 'outil') -Force | Out-Null
    foreach ($f in 'victory.exe', 'version-hnh.txt') {
        if (Test-Path -LiteralPath (Join-Path $Modele "outil\$f")) { Copy-Item -LiteralPath (Join-Path $Modele "outil\$f") -Destination (Join-Path $c "outil\$f") }
    }
    return $c
}

# Un autre PC (revue 55, point 2.7) : outil\vodka seul, comme l'installe le launcher (VODKA 0.6.3 tel
# qu'il est livre : sans BUILD.txt, sans bindings.ini), sans banc (pas de references-copie) ni secours (pas
# d'outil\victory.exe), et hnh-pc.ini en Series S. Le materiel (carte de 8 Go, 16 Go de RAM) est celui que
# l'apercu --autre-pc donne au diagnostic. vodka.exe est copie tel quel (lu seulement dans
# references-copie\vodka-0.6.3) pour que le paquet soit complet : il n'est jamais lance. settings.ini est
# celui de depart (le meme, a l'octet pres, que le launcher ecrit au premier choix d'image) ; la partie et
# les options du jeu (storage) sont des fichiers d'essai.
function New-CopieAutrePc {
    $c = Join-Path $racineEssai 'copie-autre-pc'
    if (Test-Path -LiteralPath $c) { return $c }
    $depuis = Join-Path $Modele 'references-copie\vodka-0.6.3'
    $vers = Join-Path $c 'outil\vodka'
    foreach ($x in 'VODKA\D3D12', 'VODKA\shader-replace', 'cache\pipelines\blobs', 'logs', 'data\7952987A\saves', 'data\7952987A\storage\settings') { New-Item -ItemType Directory -Path (Join-Path $vers $x) -Force | Out-Null }
    foreach ($f in 'VODKA\vodka.exe', 'VODKA\launch-banc.ps1', 'VODKA\D3D12\D3D12Core.dll', 'game-dir.txt') {
        if (Test-Path -LiteralPath (Join-Path $depuis $f)) { Copy-Item -LiteralPath (Join-Path $depuis $f) -Destination (Join-Path $vers $f) }
    }
    $s = Join-Path $Modele 'references-copie\banc-larp131\depart\settings-vodka.ini'
    if (Test-Path -LiteralPath $s) { Copy-Item -LiteralPath $s -Destination (Join-Path $vers 'data\7952987A\settings.ini') }
    $profil = "# Essai : un autre PC (carte de 8 Go).`r`nconsole=series-s`r`nsubrender_workers=6`r`n"
    [System.IO.File]::WriteAllText((Join-Path $vers 'hnh-pc.ini'), $profil, [System.Text.Encoding]::ASCII)
    $octets = New-Object byte[] 65536
    (New-Object System.Random 11).NextBytes($octets)
    [System.IO.File]::WriteAllBytes((Join-Path $vers 'data\7952987A\saves\partie-essai.sav'), $octets)
    [System.IO.File]::WriteAllText((Join-Path $vers 'data\7952987A\storage\settings\settings.xml'), "<settings><audio volume=`"7`"/></settings>`n", $utf8SansMarque)
    return $c
}

function Etape-Vodka {
    Titre 'Le jeu sous VODKA : "HNH Launcher.exe" --essai-vodka (les vrais fichiers ne sont que lus)'
    $d = Join-Path $racineEssai 'vodka'
    if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force }
    $avant = Get-Instantane
    $code = Start-Cache $exe ('--essai-vodka "{0}" --modele "{1}"' -f $d, $Modele) 600
    $apres = Get-Instantane
    $f = Join-Path $d 'essai-vodka-resultat.txt'
    $derniere = '(pas de fichier de resultat)'
    if (Test-Path -LiteralPath $f) {
        Copy-Item -LiteralPath $f -Destination (Join-Path $resultats 'essai-vodka-resultat.txt') -Force
        $lignes = [System.IO.File]::ReadAllLines($f, [System.Text.Encoding]::UTF8)
        foreach ($l in $lignes) { if ($l -match 'ECHEC') { Note "    $l" } }
        $derniere = @($lignes | Where-Object { $_.Trim() })[-1]
    }
    Verif 'l''essai VODKA passe' ($code -eq 0) "code $code ; $derniere"
    Verif-RienChange 'rien de change chez l''utilisateur pendant l''essai VODKA' $avant $apres

    Titre 'Apercus des pages sous VODKA (petite installation copiee)'
    $c = New-CopieVodka
    $av = Join-Path $ici 'apercus-vodka'
    if (-not (Test-Path -LiteralPath $av)) { New-Item -ItemType Directory -Path $av -Force | Out-Null }
    Get-ChildItem -LiteralPath $av -File | Where-Object { $_.Extension -eq '.png' -or $_.Name -eq 'controle-textes.txt' } | Remove-Item -Force
    $env2 = @{ 'LOCALAPPDATA' = (Join-Path $racineEssai 'copie-vodka-localappdata') }
    $avant = Get-Instantane
    $code = Start-Cache $exe ('--apercus "{0}" --vodka --installation "{1}" --donnees "{2}" --exe-materiel "{3}"' -f $av, $c, (Join-Path $racineEssai 'copie-vodka-donnees'), $exeMateriel) 600 $env2
    $apres = Get-Instantane
    $png = @(Get-ChildItem -LiteralPath $av -Filter '*.png' -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^v\d' })
    $controle = Lire (Join-Path $av 'controle-textes.txt')
    $total = @($controle -split "`r?`n" | Where-Object { $_ -match '^Total' })[0]
    Verif 'toutes les vues VODKA sont dessinees (12 vues x 3 formats)' ($png.Count -eq 36) ("{0} images, {1:0.0} Mo" -f $png.Count, (($png | Measure-Object Length -Sum).Sum / 1MB))
    Verif 'aucun texte coupe dans les pages VODKA' ($code -eq 0) "code $code ; $total"
    # (P4, revue 68 : sur le PC principal, celui du banc, la carte "Version du launcher" et pas la marche "Nouvelle version".)
    $cartes = @($controle -split "`r?`n" | Where-Object { $_ -match '^Cartes de version' })[0]
    Verif 'P4 : sur le PC principal (PC du banc), la carte Version du launcher, pas la marche Nouvelle version' ($cartes -match 'marche-a-la-main=non ; carte-equipe=oui') "$cartes"
    foreach ($l in @($controle -split "`r?`n" | Where-Object { $_ -match 'coup|d.passe|IMPOSSIBLE|NON DESSIN' -and $_ -notmatch 'aucun texte coup' })) { Note "    $l" }
    if ($controle) { [System.IO.File]::WriteAllText((Join-Path $resultats 'apercus-vodka-controle-textes.txt'), $controle, $utf8) }
    Verif-RienChange 'rien de change chez l''utilisateur pendant les apercus VODKA' $avant $apres

    # (Revue 55, point 2.7 : ce que voit un autre PC. Sans --exe-materiel : il n'y a pas d'outil\victory.exe dans
    # la copie, et rien n'est lance ; le materiel de l'autre PC est donne par --autre-pc.)
    Titre 'Apercus d''un autre PC (sans banc ni secours, Series S, carte de 8 Go ; petite installation copiee)'
    $cf = New-CopieAutrePc
    Verif 'la copie de l''autre PC : outil\vodka seul, ni banc, ni secours, ni BUILD.txt, ni bindings.ini ; hnh-pc.ini en Series S' ((Test-Path -LiteralPath (Join-Path $cf 'outil\vodka\VODKA\vodka.exe')) -and -not (Test-Path -LiteralPath (Join-Path $cf 'references-copie')) -and -not (Test-Path -LiteralPath (Join-Path $cf 'outil\victory.exe')) -and -not (Test-Path -LiteralPath (Join-Path $cf 'outil\hnh-vodka')) -and -not (Test-Path -LiteralPath (Join-Path $cf 'outil\vodka\BUILD.txt')) -and -not (Test-Path -LiteralPath (Join-Path $cf 'outil\vodka\VODKA\bindings.ini')) -and ((Lire (Join-Path $cf 'outil\vodka\hnh-pc.ini')) -match 'console=series-s')) $cf
    $af = Join-Path $ici 'apercus-autre-pc'
    if (-not (Test-Path -LiteralPath $af)) { New-Item -ItemType Directory -Path $af -Force | Out-Null }
    Get-ChildItem -LiteralPath $af -File | Where-Object { $_.Extension -eq '.png' -or $_.Name -eq 'controle-textes.txt' } | Remove-Item -Force
    $env3 = @{ 'LOCALAPPDATA' = (Join-Path $racineEssai 'copie-autre-pc-localappdata') }
    $avant = Get-Instantane
    $code = Start-Cache $exe ('--apercus "{0}" --vodka --autre-pc --installation "{1}" --donnees "{2}"' -f $af, $cf, (Join-Path $racineEssai 'copie-autre-pc-donnees')) 600 $env3
    $apres = Get-Instantane
    $png = @(Get-ChildItem -LiteralPath $af -Filter '*.png' -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^f\d' })
    $controle = Lire (Join-Path $af 'controle-textes.txt')
    $total = @($controle -split "`r?`n" | Where-Object { $_ -match '^Total' })[0]
    Verif 'toutes les vues de l''autre PC sont dessinees (11 vues x 3 formats)' ($png.Count -eq 33) ("{0} images, {1:0.0} Mo" -f $png.Count, (($png | Measure-Object Length -Sum).Sum / 1MB))
    Verif 'sur l''autre PC : aucun texte coupe, aucun mot de l''equipe hors de l''encadre Technique' ($code -eq 0) "code $code ; $total"
    # (P4, revue 68 : sur un autre PC, la marche "Nouvelle version" et ses gestes numerotes, pas la carte de l'equipe.)
    $cartes = @($controle -split "`r?`n" | Where-Object { $_ -match '^Cartes de version' })[0]
    Verif 'P4 : sur un autre PC, la marche Nouvelle version (tous ses gestes), pas la carte de l''equipe' ($cartes -match 'marche-a-la-main=oui ; carte-equipe=non') "$cartes"
    foreach ($l in @($controle -split "`r?`n" | Where-Object { $_ -match 'coup|d.passe|IMPOSSIBLE|NON DESSIN|mot technique|--autre-pc' -and $_ -notmatch 'aucun texte coup' })) { Note "    $l" }
    if ($controle) { [System.IO.File]::WriteAllText((Join-Path $resultats 'apercus-autre-pc-controle-textes.txt'), $controle, $utf8) }
    # (La scene f06 fait une vraie copie protegee dans la copie de l'autre PC : storage y est, relu.)
    $copies = @(Get-ChildItem -LiteralPath (Join-Path $cf 'journal\sauvegardes-vodka\vodka-publie') -Directory -ErrorAction SilentlyContinue)
    $emp = ''
    if ($copies.Count -gt 0) { $emp = Lire (Join-Path $copies[0].FullName 'empreintes.txt') }
    Verif 'sur l''autre PC, la copie protegee garde la partie, storage et settings.ini' (($copies.Count -eq 1) -and ($emp -match 'saves\\partie-essai\.sav \|') -and ($emp -match 'storage\\settings\\settings\.xml \|') -and ($emp -match '(?m)^settings\.ini \|')) ("{0} copie(s)" -f $copies.Count)
    Verif-RienChange 'rien de change chez l''utilisateur pendant les apercus de l''autre PC' $avant $apres

    # Le temoin : le meme controle sur la copie du PC principal (banc, secours, notre build) doit trouver des mots
    # de l'equipe hors de l'encadre (le banc y est dit en clair) ; sinon le controle ne verrait rien. Cette copie
    # a une copie de outil\victory.exe : --exe-materiel donne la doublure essai-materiel.exe au diagnostic, comme
    # aux autres lancements, et rien d'autre n'est lance (revue 64, point 2.2).
    $at = Join-Path $racineEssai 'apercus-temoin'
    $code = Start-Cache $exe ('--apercus "{0}" --vodka --autre-pc --installation "{1}" --donnees "{2}" --exe-materiel "{3}"' -f $at, $c, (Join-Path $racineEssai 'copie-vodka-donnees-temoin'), $exeMateriel) 600 $env2
    $controle = Lire (Join-Path $at 'controle-textes.txt')
    $mots = @($controle -split "`r?`n" | Where-Object { $_ -match 'mot technique' })
    $exemple = ''
    if ($mots.Count -gt 0) { $exemple = $mots[0] }
    Verif 'temoin : sur la copie du PC principal, le meme controle trouve des mots de l''equipe' (($code -ne 0) -and ($mots.Count -gt 0)) ("code {0} ; {1} ligne(s) ; {2}" -f $code, $mots.Count, $exemple)

    # Le garde-fou de --autre-pc (revue 64, remarque R5) : un chemin qui ne contient "hnh-launcher-essai" que par
    # un "..\" est refuse (chemin normalise), sans rien dessiner ni creer.
    $ar = Join-Path $racineEssai 'apercus-refus'
    $hors = Join-Path (Split-Path -Parent $racineEssai) 'hors-essai-autre-pc'
    $code = Start-Cache $exe ('--apercus "{0}" --vodka --autre-pc --installation "{1}" --donnees "{2}" --exe-materiel "{3}"' -f $ar, (Join-Path $racineEssai '..\hors-essai-autre-pc'), (Join-Path $racineEssai 'copie-vodka-donnees-refus'), $exeMateriel) 120 $env2
    $controle = Lire (Join-Path $ar 'controle-textes.txt')
    $png = @(Get-ChildItem -LiteralPath $ar -Filter '*.png' -ErrorAction SilentlyContinue)
    Verif 'garde-fou de --autre-pc : un chemin hors essai par "..\" est refuse, rien n''est dessine ni cree' (($code -eq 1) -and ($controle -match '--autre-pc : seulement') -and ($png.Count -eq 0) -and -not (Test-Path -LiteralPath $hors)) ("code {0} ; {1} image(s)" -f $code, $png.Count)
}

function Etape-Controle {
    Titre 'Comparaison avec controle-avant.txt : outil\ (premier niveau) et victory-settings.txt'
    $f = Join-Path $ici 'controle-avant.txt'
    $avant = @{}
    foreach ($l in [System.IO.File]::ReadAllLines($f)) { if ($l.Trim()) { $avant[($l -split '\|')[0]] = $l } }
    $apres = @{}
    # Le moment ou un fichier est arrive : le plus tard de sa creation et de sa derniere ecriture.
    # (Une copie garde la date d'ecriture de l'original : outil\HNH Launcher.exe.precedent, pose
    # le 4 dec. a 19 h 42, porte la date de compilation de la 1.0.0, 17 h 55, prise pendant un essai.)
    $arrive = @{}
    foreach ($i in (Get-ChildItem -LiteralPath (Join-Path $Modele 'outil') -Force | Sort-Object Name)) {
        $taille = '<DIR>'
        if (-not $i.PSIsContainer) { $taille = [string]$i.Length }
        $apres[$i.Name] = ('{0}|{1}|{2}|{3}' -f $i.Name, $taille, $i.LastWriteTimeUtc.ToString('o'), $i.Attributes)
        $arrive[$i.Name] = @($i.LastWriteTimeUtc, $i.CreationTimeUtc | Sort-Object)[-1]
    }
    $nomVs = '%LOCALAPPDATA%\victory\victory-settings.txt'
    $vs = Join-Path $vraiLocal 'victory\victory-settings.txt'
    if (Test-Path -LiteralPath $vs) { $i = Get-Item -LiteralPath $vs; $apres[$nomVs] = ('{0}|{1}|{2}|{3}' -f $nomVs, $i.Length, $i.LastWriteTimeUtc.ToString('o'), $i.Attributes); $arrive[$nomVs] = @($i.LastWriteTimeUtc, $i.CreationTimeUtc | Sort-Object)[-1] }
    # Les moments ou un programme des essais tournait (resultats\lancements.txt).
    $fenetres = @()
    if (Test-Path -LiteralPath $lancements) {
        foreach ($l in [System.IO.File]::ReadAllLines($lancements)) {
            $p = $l -split '\|'
            if ($p.Count -ge 2) { try { $fenetres += , @([datetime]::Parse($p[0], $null, 'RoundtripKind'), [datetime]::Parse($p[1], $null, 'RoundtripKind')) } catch { } }
        }
    }
    # (Le programme de mise a jour et les relances tournent entre deux lancements : les moments
    # separes de moins d'une minute sont pris d'un seul tenant.)
    $nombreLancements = $fenetres.Count
    $fusion = @()
    foreach ($w in @($fenetres | Sort-Object { $_[0] })) {
        if ($fusion.Count -gt 0 -and $w[0] -le $fusion[-1][1].AddSeconds(60)) { if ($w[1] -gt $fusion[-1][1]) { $fusion[-1][1] = $w[1] } }
        else { $fusion += , @($w[0], $w[1]) }
    }
    $fenetres = $fusion
    $liste = New-Object System.Collections.Generic.List[string]
    $pendant = 0
    $changes = 0
    foreach ($nom in @(@($avant.Keys) + @($apres.Keys) | Sort-Object -Unique)) {
        if ($avant.ContainsKey($nom) -and $apres.ContainsKey($nom) -and $avant[$nom] -eq $apres[$nom]) { continue }
        $changes++
        $quand = $null
        if ($arrive.ContainsKey($nom)) { $quand = $arrive[$nom] }
        $marque = ''
        $estDossier = ($apres.ContainsKey($nom) -and $apres[$nom] -match '\|<DIR>\|')
        if ($quand -and -not $estDossier) {
            foreach ($w in $fenetres) { if ($quand -ge $w[0].AddSeconds(-2) -and $quand -le $w[1].AddSeconds(2)) { $marque = '   <-- modifie PENDANT un lancement des essais'; $pendant++; break } }
        }
        if (-not $avant.ContainsKey($nom)) { $liste.Add("nouveau  : $($apres[$nom])$marque") }
        elseif (-not $apres.ContainsKey($nom)) { $liste.Add("disparu  : $($avant[$nom])") }
        else { $liste.Add("avant    : $($avant[$nom])"); $liste.Add("apres    : $($apres[$nom])$marque") }
    }
    $liste.Insert(0, ('{0} entree(s) au depart, {1} maintenant, {2} differente(s) ; {3} lancement(s) des essais connus, en {4} periode(s)' -f $avant.Count, $apres.Count, $changes, $nombreLancements, $fenetres.Count))
    foreach ($w in $fenetres) { $liste.Add(('periode des essais : de {0:HH:mm:ss} a {1:HH:mm:ss} (heure de ce PC)' -f $w[0].ToLocalTime(), $w[1].ToLocalTime())) }
    [System.IO.File]::WriteAllLines((Join-Path $resultats 'controle-apres.txt'), [string[]]$liste.ToArray(), $utf8)
    foreach ($l in $liste) { Note "    $l" }
    Verif 'aucun fichier de outil\ ni victory-settings.txt n''a ete modifie pendant un lancement des essais' ($pendant -eq 0) ("{0} difference(s) avec l'etat du depart, toutes datees hors des lancements" -f $changes)
    # (Une fois le launcher livre dans l'installation, ses propres dossiers peuvent s'y trouver :
    # ce controle ne vaut qu'avant. Chaque etape compare deja l'installation avant et apres.)
    if (Test-Path -LiteralPath (Join-Path $Modele 'HNH Launcher.exe')) { Note '    launcher deja livre dans l''installation : le controle "jamais ecrit" ne s''applique plus'; return }
    Verif 'le launcher n''a jamais ecrit dans le vrai profil ni dans la vraie installation' (-not (Test-Path -LiteralPath (Join-Path $vraiLocal 'HNH-Launcher')) -and -not (Test-Path -LiteralPath (Join-Path $Modele 'journal\launcher')) -and -not (Test-Path -LiteralPath (Join-Path $Modele 'journal\rapports')) -and -not (Test-Path -LiteralPath (Join-Path $Modele 'HNH Launcher.exe'))) 'ni %LOCALAPPDATA%\HNH-Launcher, ni journal\launcher, ni journal\rapports, ni HNH Launcher.exe dans l''installation'
}

# ---------------------------------------------------------------------------------------------

Note ''
Note ('##### Essais de HNH Launcher, le {0:yyyy-MM-dd} a {0:HH:mm:ss} ; etapes : {1} ; dossier : {2}' -f (Get-Date), ($Etapes -join ', '), $racineEssai)
Assert-PasDeJeu 'le debut des essais'
foreach ($e in $connues) {
    if ($Etapes -notcontains $e) { continue }
    if ($e -ne 'compiler' -and $e -ne 'controle' -and -not (Test-Path -LiteralPath $exe)) { Note "Pas de programme compile ($exe) : commencer par l'etape compiler."; Finir 1 }
    try {
        switch ($e) {
            'compiler' { Etape-Compiler }
            'vidage' { Etape-Vidage }
            'essai' { Etape-Essai }
            'diagnostic' { Etape-Diagnostic }
            'rapport' { Etape-Rapport }
            'pont' { Etape-Pont }
            'maj' { Etape-Maj }
            'depot' { Etape-Depot }
            'installation' { Etape-Installation }
            'noms' { Etape-Noms }
            'apercus' { Etape-Apercus }
            'vodka' { Etape-Vodka }
            'controle' { Etape-Controle }
        }
    } catch {
        Verif "etape $e" $false ("erreur du script : " + $_.Exception.Message + ' (' + $_.InvocationInfo.ScriptLineNumber + ')')
    }
}
$code = 0
if ($script:echecs -gt 0) { $code = 1 }
Finir $code
