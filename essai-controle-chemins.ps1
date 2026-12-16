# Essai de controle-chemins.py (14 dec. 2026, ecrit par Claude pour HNH). ASCII uniquement.
#
# Le controle des chemins de ce PC dans ce qui part : sur de vrais programmes (un vodka.exe compile sans
# --remap-path-prefix, le launcher 1.7.1, rien n'est lance), et sur des fichiers de donnees faits ici (jamais un programme
# factice) : textes en ASCII, en UTF-16 et decales d'un octet, avec / et des majuscules ; archives .zip (un membre, une
# archive dans une archive, le launcher dans une archive, un membre chiffre), une archive gzip ; une publication nommee
# par empreintes ; le depot du launcher. Le nom du compte Windows ne s'ecrit pas ici : il est lu au lancement, comme le
# fait le controle, et il ne doit jamais sortir du controle.
# Code de sortie : 0 si tout est bon, 1 sinon.
param(
    [string]$Dossier = 'D:\HNH-publier-build\essai-chemins',
    [string]$VodkaAvecChemins = 'C:\GTA6-PC\builds-banc\point-etape-ea287c37\VODKA\vodka.exe',
    [string]$Lanceur = 'C:\GTA6-PC\journal\atelier\release-1.7.1\HNH-2026.12.14.2\0e28d9dce71a819bdc84780faed45de00081e923755749f21520733cdbdde6ff'
)
$ErrorActionPreference = 'Stop'
$ici = $PSScriptRoot
$controle = Join-Path $ici 'controle-chemins.py'
$script:bons = 0
$script:echecs = 0
function Ecrire([string]$t) { Write-Host $t }
function Verif([string]$nom, [bool]$ok, [string]$detail = '') {
    if ($ok) { $script:bons++; Ecrire ('  bon    : ' + $nom) } else { $script:echecs++; Ecrire ('  ECHEC  : ' + $nom + $(if ($detail) { ' : ' + $detail } else { '' })) }
}
$Dossier = [IO.Path]::GetFullPath($Dossier).TrimEnd('\')
if ($Dossier -notlike 'D:\HNH-publier-build\essai*') { Ecrire "ARRET : le dossier d'essai doit etre sous D:\HNH-publier-build\essai : $Dossier"; exit 1 }
foreach ($f in @($controle, $VodkaAvecChemins, $Lanceur)) { if (-not (Test-Path -LiteralPath $f)) { Ecrire "ARRET : manque $f"; exit 1 } }
if (Test-Path -LiteralPath $Dossier) { Remove-Item -LiteralPath $Dossier -Recurse -Force }
New-Item -ItemType Directory -Force $Dossier | Out-Null
Add-Type -AssemblyName System.IO.Compression

$compte = [string]$env:USERNAME
if (-not $compte) { $compte = Split-Path -Leaf $env:USERPROFILE }
# Les chemins de l'essai, faits au lancement (ce fichier part avec le code : il ne les porte pas en clair).
$cheminCompte = 'C' + ':\Users\' + $compte + '\Documents\essai.txt'
$cheminCompil = 'D' + ':\HNH-code\essai\src\lib.rs'
$cheminProjet = 'C' + ':\GTA6-PC\outil\essai.txt'
$ascii = New-Object System.Text.ASCIIEncoding
$utf16 = New-Object System.Text.UnicodeEncoding($false, $false)
$sorties = New-Object System.Collections.Generic.List[string]

function Controle([string]$nom, [string[]]$a) {
    $out = Join-Path $Dossier ('sortie-' + $nom + '.txt')
    $p = Start-Process -FilePath 'py.exe' -ArgumentList (@('-3', '-I', '-X', 'utf8', '-B', ('"' + $controle + '"')) + @($a | ForEach-Object { '"' + $_ + '"' })) -RedirectStandardOutput $out -RedirectStandardError ($out + '.err') -WindowStyle Hidden -PassThru
    $null = $p.Handle
    try { $p.PriorityClass = 'BelowNormal'; $p.ProcessorAffinity = [IntPtr][long]4294901760 } catch { }
    if (-not $p.WaitForExit(300 * 1000)) { Stop-Process -Id $p.Id -Force; return [pscustomobject]@{ Code = -1; Texte = 'delai depasse' } }
    $t = ''
    if (Test-Path -LiteralPath $out) { $t = [IO.File]::ReadAllText($out) }
    if (Test-Path -LiteralPath ($out + '.err')) { $t += [IO.File]::ReadAllText($out + '.err') }
    $sorties.Add($t)
    Ecrire ("  ($nom : code " + $p.ExitCode + ')')
    return [pscustomobject]@{ Code = $p.ExitCode; Texte = $t }
}
function Ignores([string]$t, [string]$ou) {
    if ($t -match ([regex]::Escape($ou) + ' \(GTA6-PC\) ignores : (\d+)')) { return [int]$Matches[1] }
    return -1
}
function Ecrire-Fichier([string]$nom, [byte[]]$b) { $p = Join-Path $Dossier $nom; [IO.File]::WriteAllBytes($p, $b); return $p }
# Une archive .zip : des membres (nom, octets) ; -Range : sans compression.
function Ecrire-Zip([string]$nom, [object[]]$membres, [switch]$Range) {
    $p = Join-Path $Dossier $nom
    $fs = [IO.File]::Open($p, 'CreateNew')
    $z = New-Object System.IO.Compression.ZipArchive($fs, [System.IO.Compression.ZipArchiveMode]::Create)
    foreach ($m in $membres) {
        $e = $z.CreateEntry([string]$m[0], $(if ($Range) { [System.IO.Compression.CompressionLevel]::NoCompression } else { [System.IO.Compression.CompressionLevel]::Optimal }))
        $s = $e.Open(); $b = [byte[]]$m[1]; $s.Write($b, 0, $b.Length); $s.Dispose()
    }
    $z.Dispose(); $fs.Dispose()
    return $p
}
function Sha([byte[]]$b) { return (-join @([Security.Cryptography.SHA256]::Create().ComputeHash($b) | ForEach-Object { $_.ToString('x2') })) }

Ecrire ('essai-controle-chemins.ps1, le ' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' : ' + $Dossier)
$octetsLanceur = [IO.File]::ReadAllBytes($Lanceur)

# A. De vrais programmes.
$r = Controle 'a1-vodka' @('--fichier', $VodkaAvecChemins)
$nCompte = $(if ($r.Texte -match 'Users\\<compte>, (\d+) fois') { [int]$Matches[1] } else { 0 })
$nCompil = $(if ($r.Texte -match '<lecteur>:\\HNH-code, (\d+) fois') { [int]$Matches[1] } else { 0 })
Verif 'A1. un vodka.exe compile sans --remap-path-prefix : refuse (Users\<compte> et <lecteur>:\HNH-code, en ASCII)' ($r.Code -eq 1 -and $nCompte -gt 0 -and $nCompil -gt 0 -and $r.Texte -match 'VERDICT : CHEMINS DE CE PC') ("code $($r.Code), $nCompte et $nCompil")
$r = Controle 'a2-lanceur' @('--launcher', $Lanceur)
Verif 'A2. le launcher 1.7.1 (--launcher) : ses chemins voulus (GTA6-PC) ne bloquent pas' ($r.Code -eq 0 -and (Ignores $r.Texte 'chemins voulus du launcher') -gt 0 -and $r.Texte -match 'VERDICT : PROPRE') ("code $($r.Code) ; " + $r.Texte.Substring([Math]::Max(0, $r.Texte.Length - 250)))
$r = Controle 'a3-lanceur-empreinte' @('--fichier', $Lanceur)
Verif 'A3. le meme en --fichier, nomme par son empreinte (le manifeste a cote dit HNH Launcher.exe) : reconnu, propre' ($r.Code -eq 0 -and (Ignores $r.Texte 'chemins voulus du launcher') -gt 0)
$autreNom = Ecrire-Fichier 'programme.bin' $octetsLanceur
$r = Controle 'a4-autre-nom' @('--fichier', $autreNom)
Verif 'A4. les memes octets sous un autre nom : ce ne sont plus les chemins voulus du launcher, refuse' ($r.Code -eq 1 -and $r.Texte -match '<lecteur>:\\GTA6-PC, \d+ fois' -and (Ignores $r.Texte 'chemins voulus du launcher') -eq 0)

# B. Des textes.
$f = Ecrire-Fichier 'texte-ascii.txt' ($ascii.GetBytes("rien`r`nsource : $cheminCompil`r`n"))
$r = Controle 'b1-ascii' @('--fichier', $f)
Verif 'B1. ASCII : <lecteur>:\HNH-code refuse' ($r.Code -eq 1 -and $r.Texte -match '<lecteur>:\\HNH-code, 1 fois \(ASCII/UTF-8\)')
$f = Ecrire-Fichier 'texte-utf16.txt' ([byte[]](@(0xFF, 0xFE) + $utf16.GetBytes("chemin : $cheminCompte")))
$r = Controle 'b2-utf16' @('--fichier', $f)
Verif 'B2. UTF-16 : Users\<compte> refuse, le nom du compte ne s''affiche pas' ($r.Code -eq 1 -and $r.Texte -match 'Users\\<compte>, 1 fois \(UTF-16\)' -and $r.Texte.IndexOf($compte, [StringComparison]::OrdinalIgnoreCase) -lt 0)
$f = Ecrire-Fichier 'texte-utf16-decale.bin' ([byte[]](@(0x41) + $utf16.GetBytes($cheminProjet)))
$r = Controle 'b3-utf16-decale' @('--fichier', $f)
Verif 'B3. UTF-16 decale d''un octet : <lecteur>:\GTA6-PC refuse (hors du launcher)' ($r.Code -eq 1 -and $r.Texte -match '<lecteur>:\\GTA6-PC, 1 fois \(UTF-16 decale\)')
$f = Ecrire-Fichier 'texte-barres.txt' ($ascii.GetBytes(('c' + ':/gta6-pc//outil') + "`n" + ('USERS/' + $compte.ToUpper() + '/x') + "`n"))
$r = Controle 'b4-barres' @('--fichier', $f)
Verif 'B4. avec / et en majuscules ou minuscules : les deux refuses' ($r.Code -eq 1 -and $r.Texte -match '<lecteur>:\\GTA6-PC, 1 fois' -and $r.Texte -match 'Users\\<compte>, 1 fois')
$f = Ecrire-Fichier 'propre.txt' ($ascii.GetBytes(('C' + ':\Program Files\VODKA') + "`r`n" + ('C' + ':\Users\Public\x') + "`r`nHNH-code, GTA6-PC (sans lecteur)`r`n"))
$r = Controle 'b5-propre' @('--fichier', $f)
Verif 'B5. un texte sans chemin de ce PC (Program Files, Users\Public, les noms seuls) : propre' ($r.Code -eq 0 -and $r.Texte -match 'VERDICT : PROPRE')

# C. Des archives.
$z = Ecrire-Zip 'archive.zip' @(, @('docs/notes.txt', $ascii.GetBytes("voir $cheminCompil`r`n")))
$r = Controle 'c1-zip' @('--fichier', $z)
Verif 'C1. un membre d''une archive .zip (compresse) : refuse, et nomme' ($r.Code -eq 1 -and $r.Texte -match 'archive\.zip!docs/notes\.txt : <lecteur>:\\HNH-code, 1 fois')
$interieur = Ecrire-Zip 'interieur.zip' @(, @('a.txt', $utf16.GetBytes($cheminCompte))) -Range
$z = Ecrire-Zip 'archive-dans-archive.zip' @(, @('interieur.zip', [IO.File]::ReadAllBytes($interieur)))
Remove-Item -LiteralPath $interieur -Force
$r = Controle 'c2-zip-dans-zip' @('--fichier', $z)
Verif 'C2. une archive dans une archive (UTF-16) : refuse' ($r.Code -eq 1 -and $r.Texte -match 'archive-dans-archive\.zip!interieur\.zip!a\.txt : Users\\<compte>, 1 fois \(UTF-16\)')
$z = Ecrire-Zip 'archive-lanceur.zip' @(, @('HNH-Setup/HNH Launcher.exe', $octetsLanceur))
$r = Controle 'c3-zip-lanceur' @('--fichier', $z)
Verif 'C3. le launcher dans une archive : ses chemins voulus ne bloquent pas' ($r.Code -eq 0 -and (Ignores $r.Texte 'chemins voulus du launcher') -gt 0)
$ms = New-Object IO.MemoryStream
$gz = New-Object System.IO.Compression.GZipStream($ms, [System.IO.Compression.CompressionMode]::Compress)
$b = $ascii.GetBytes("rien`r`n"); $gz.Write($b, 0, $b.Length); $gz.Dispose()
$f = Ecrire-Fichier 'archive.gz' $ms.ToArray()
$r = Controle 'c4-gzip' @('--fichier', $f)
Verif 'C4. une archive gzip (que le controle ne sait pas lire) : refuse' ($r.Code -eq 1 -and $r.Texte -match 'BLOQUE .*archive\.gz : archive gzip')
# Un membre marque chiffre (bit 0 des drapeaux, dans l'en-tete local et dans le repertoire central).
$z = Ecrire-Zip 'archive-chiffree.zip' @(, @('secret.txt', $ascii.GetBytes('rien'))) -Range
$b = [IO.File]::ReadAllBytes($z)
$b[6] = $b[6] -bor 1
for ($i = 0; $i -lt $b.Length - 4; $i++) { if ($b[$i] -eq 0x50 -and $b[$i + 1] -eq 0x4B -and $b[$i + 2] -eq 1 -and $b[$i + 3] -eq 2) { $b[$i + 8] = $b[$i + 8] -bor 1 } }
[IO.File]::WriteAllBytes($z, $b)
$r = Controle 'c5-chiffre' @('--fichier', $z)
Verif 'C5. un membre chiffre (pas lisible) : refuse' ($r.Code -eq 1 -and $r.Texte -match 'BLOQUE .*archive-chiffree\.zip!secret\.txt : membre chiffre')
$z = Ecrire-Zip 'propre.zip' @(, @('lisez-moi.txt', $ascii.GetBytes("rien`r`n")))
$r = Controle 'c6-zip-propre' @('--fichier', $z)
Verif 'C6. une archive propre : propre' ($r.Code -eq 0 -and $r.Texte -match 'et 1 membres d''archives')

# D. Une publication nommee par empreintes.
$pub = Join-Path $Dossier 'publication\HNH-2026.12.14.99'
New-Item -ItemType Directory -Force $pub | Out-Null
$notes = $ascii.GetBytes("notes`r`n$cheminCompil`r`n")
$sl = Sha $octetsLanceur; $sn = Sha $notes
[IO.File]::WriteAllBytes((Join-Path $pub $sl), $octetsLanceur)
[IO.File]::WriteAllBytes((Join-Path $pub $sn), $notes)
$man = '{"format": 1, "version": "HNH-2026.12.14.99", "fichiers": [{"chemin": "HNH Launcher.exe", "taille": ' + $octetsLanceur.Length + ', "sha256": "' + $sl + '"}, {"chemin": "outil/vodka/VODKA/notes.txt", "taille": ' + $notes.Length + ', "sha256": "' + $sn + '"}]}'
[IO.File]::WriteAllText((Join-Path $pub 'hnh-publication.json'), $man, $ascii)
$r = Controle 'd1-publication' @('--dossier', (Join-Path $Dossier 'publication'))
Verif 'D1. une publication : le contenu nomme par le manifeste est refuse sous son nom ; le launcher y garde ses chemins voulus' ($r.Code -eq 1 -and $r.Texte -match '\(outil/vodka/VODKA/notes\.txt\) : <lecteur>:\\HNH-code, 1 fois' -and (Ignores $r.Texte 'chemins voulus du launcher') -gt 0 -and $r.Texte -notmatch 'GTA6-PC, \d+ fois')

# E. Le depot du launcher, et l'usage.
$r = Controle 'e1-depot' @('--git', $ici, '--travail')
Verif 'E1. le depot du launcher (fichiers suivis) : propre, ses chemins voulus comptes a part' ($r.Code -eq 0 -and (Ignores $r.Texte 'dans le depot du launcher') -gt 0)
$r = Controle 'e2-usage' @()
Verif 'E2. sans rien a lire : erreur d''usage (code 2)' ($r.Code -eq 2)
$autre = 'autre-compte-' + [guid]::NewGuid().ToString('N').Substring(0, 8)
$f = Ecrire-Fichier 'texte-autre-compte.txt' ($ascii.GetBytes('C' + ':\Users\' + $autre + '\x'))
$r = Controle 'e3-compte-donne' @('--fichier', $f, '--compte-windows', $autre)
Verif 'E3. --compte-windows : un nom de compte de plus, cherche et masque' ($r.Code -eq 1 -and $r.Texte -match 'Users\\<compte>, 1 fois' -and $r.Texte.IndexOf($autre, [StringComparison]::OrdinalIgnoreCase) -lt 0)

# F. Le nom du compte ne sort jamais du controle.
$vus = @($sorties | Where-Object { $_.IndexOf($compte, [StringComparison]::OrdinalIgnoreCase) -ge 0 }).Count
Verif 'F. le nom du compte Windows n''est dans aucune sortie du controle' ($vus -eq 0) ([string]$vus + ' sortie(s)')

Ecrire ("essai-controle-chemins.ps1 : $($script:bons) bons, $($script:echecs) echecs")
exit $(if ($script:echecs -eq 0) { 0 } else { 1 })
