# lanceur-app.ps1 : le pont entre l'application "HNH Launcher" (HNH Launcher.exe) et
# lanceur.ps1. ASCII uniquement (PowerShell 5.1).
# pont-version: 3
#
# L'application ne sait rien du jeu ni de l'outil par elle-meme : elle le demande a
# lanceur.ps1, par ce script, qu'elle lance sans fenetre. Chaque operation ecrit sur la sortie
# standard des lignes pour l'application : "@@<type> <valeur JSON>", en ASCII seulement (les
# autres caracteres sont ecrits \uXXXX), pour ne dependre d'aucune page de codes.
#   @@etat {...}            l'etat du PC et des fichiers, sur une ligne
#   @@commande "..."        la commande que "Jouer" lancerait
#   @@texte "..."           une ligne de texte du lanceur, a montrer (l'application lui rend ses accents)
#   @@outil "..."           une ligne ecrite par l'outil lui-meme, a montrer telle quelle
#   @@avance [fait, total]  l'avancement de la preparation des shaders
#   @@ligne "..."           la derniere ligne ecrite par l'outil
#   @@jeu "demarre" | "fenetre <pid>" | "fini"
#   @@resume {...}          le resume de la partie (ce que rend Get-Resume)
#   @@essai "..."           la ligne ajoutee a journal\essais.txt
#   @@erreur "..."          l'operation n'a pas pu se faire, et pourquoi
#   @@fin <code>            toujours la derniere ligne ; 0 : fait
#
#   lanceur-app.ps1 -Operation etat          l'etat, sans rien changer aux reglages (la premiere fois
#                                            sur un PC, ce que l'outil dit du materiel est garde
#                                            dans les donnees de l'outil, materiel-hnh.json)
#   lanceur-app.ps1 -Operation commande      la commande de "Jouer", sans rien lancer
#   lanceur-app.ps1 -Operation resume [-JournalJeu <fichier>]
#                                            le resume du journal de jeu le plus recent, ou de celui-la
#   lanceur-app.ps1 -Operation appliquer     prend les choix que l'application vient d'ecrire dans
#                                            lanceur-reglages.json (Prereglage, PleinEcran, CompteurFps,
#                                            DiagCarte) et les enregistre comme le fait le lanceur
#                                            (Set-Prereglage, Save-Reglages)
#   lanceur-app.ps1 -Operation appliquer -Cles Dlss,FrameGen
#                                            (pont 3, page "Reglages du jeu") : ces cles-la aussi
#                                            sont prises telles que l'application vient de les
#                                            ecrire (Image, Dlss, FrameGen, Fps, Modele, Reflex,
#                                            Controles, Sensibilite, TraceurMemoire) ; le
#                                            prereglage est alors celui qu'elles valent
#   lanceur-app.ps1 -Operation preparation [-FichierArret <fichier>]
#                                            prepare les shaders (long) ; s'arrete si le fichier apparait
#   lanceur-app.ps1 -Operation jouer [-FichierArret <fichier>]
#                                            lance le jeu et attend sa fin
#   ... -DossierOutil <dossier>              le dossier outil\ de l'installation ; par defaut, le
#                                            dossier de ce script
param(
    [string]$Operation,
    [string]$DossierOutil,
    [string]$JournalJeu,
    [string]$FichierArret,
    [string]$Cles
)

# (Gardes sous d'autres noms avant de charger lanceur.ps1 : ses propres parametres et ses
# variables portent des noms courts, et il est charge dans la meme portee.)
$PontOperation = [string]$Operation
$PontDossier = if ($DossierOutil) { [string]$DossierOutil } else { $PSScriptRoot }
$PontJournalJeu = [string]$JournalJeu
$PontArret = [string]$FichierArret
$PontCles = @(([string]$Cles) -split '[,; ]+' | Where-Object { $_ } | ForEach-Object { [string]$_ })
$PontVersion = 3
# L'outil lance d'ici ne telecharge rien tout seul : l'installation ne vient que d'une source
# privee. (Le lanceur le dit lui-meme a partir de la .10 ; ici pour ceux d'avant.)
$env:VICTORY_NO_DOWNLOAD = '1'

function ConvertTo-PontTexte([string]$Texte) {
    $sb = New-Object System.Text.StringBuilder
    [void]$sb.Append('"')
    foreach ($c in ([string]$Texte).ToCharArray()) {
        $n = [int]$c
        if ($n -eq 34) { [void]$sb.Append('\"') }
        elseif ($n -eq 92) { [void]$sb.Append('\\') }
        elseif ($n -lt 32 -or $n -gt 126) { [void]$sb.Append(('\u{0:x4}' -f $n)) }
        else { [void]$sb.Append($c) }
    }
    [void]$sb.Append('"')
    return $sb.ToString()
}

function Write-PontBrut([string]$Type, [string]$Json) {
    [Console]::Out.WriteLine('@@' + $Type + ' ' + $Json)
    [Console]::Out.Flush()
}

function Write-PontTexte([string]$Type, [string]$Texte) {
    Write-PontBrut $Type (ConvertTo-PontTexte $Texte)
}

# Un objet simple (table ou objet de PowerShell) en JSON sur une ligne, en ASCII.
function Write-PontObjet([string]$Type, $Objet) {
    $json = ConvertTo-Json -InputObject $Objet -Compress -Depth 6
    $json = [regex]::Replace($json, '[^\x20-\x7E]', { param($m) '\u{0:x4}' -f [int][char]$m.Value })
    Write-PontBrut $Type $json
}

function Stop-Pont([int]$Code) {
    Write-PontBrut 'fin' ([string]$Code)
    exit $Code
}

$PontLanceur = Join-Path $PontDossier 'lanceur.ps1'
if (-not (Test-Path $PontLanceur)) {
    Write-PontTexte 'erreur' "Introuvable : $PontLanceur"
    Stop-Pont 3
}

try {
    . $PontLanceur -Bibliotheque
} catch {
    Write-PontTexte 'erreur' ("lanceur.ps1 n'a pas pu etre charge : " + $_.Exception.Message)
    Stop-Pont 3
}

# (1.7.2, incident du 14 dec. 2026) Pendant les essais du launcher (HNH_ESSAIS_EXE_INTERDITS=1, pose par essais.ps1),
# l'outil n'est jamais lance : la question "victory.exe hardware" reste sans reponse, comme avec un outil qui ne
# repond pas (Get-Materiel rend alors $null et n'ecrit rien). Hors des essais, rien ne change.
if ($env:HNH_ESSAIS_EXE_INTERDITS -eq '1') {
    function Read-Materiel { $script:MaterielErreur = $null; return $null }
}

# ---------- Ce que lanceur.ps1 ne donne pas tel quel ----------

# Get-Resume relit tout le journal de la partie a chaque appel (plusieurs secondes), et
# Show-Resume l'appelle : on garde le dernier resultat, pour donner a la fois le resume en
# donnees et le texte de Show-Resume avec une seule lecture.
$PontResumeOrigine = ${function:Get-Resume}
$script:PontResumes = @{}
function Get-Resume([string]$Chemin) {
    if (-not $Chemin) { $Chemin = Get-DernierJournal $null }
    if (-not $Chemin) { return $null }
    $cle = ([string]$Chemin).ToLower()
    if (-not $script:PontResumes.ContainsKey($cle)) { $script:PontResumes[$cle] = & $PontResumeOrigine $Chemin }
    return $script:PontResumes[$cle]
}

# $true quand lanceur.ps1 sait appliquer un prereglage de qualite (notre version a partir de la
# .10 : Set-Prereglage et Get-PrereglageDe). Avant elle, la cle "Prereglage" n'etait que gardee
# dans lanceur-reglages.json, sans effet sur le jeu.
function Test-PontPrereglageConnu {
    return [bool]((Get-Command Set-Prereglage -ErrorAction SilentlyContinue) -and (Get-Command Get-PrereglageDe -ErrorAction SilentlyContinue))
}

# La cle "Prereglage" de lanceur-reglages.json, telle qu'elle y est ecrite ('' si elle n'y est pas).
function Get-PontPrereglage {
    if (-not (Test-Path $FichierReglages)) { return '' }
    try {
        $j = Get-Content $FichierReglages -Raw | ConvertFrom-Json
        if ($null -ne $j.Prereglage) { return [string]$j.Prereglage }
    } catch { }
    return ''
}

# Le prereglage que le jeu prendra : celui que valent le profil, l'image, le mode DLSS et la
# limite d'images, que le menu F1 du jeu peut avoir changes depuis le dernier choix fait dans
# l'application. Avec un lanceur d'avant la .10 : la cle du fichier, telle quelle.
function Get-PontPrereglageEffectif($r) {
    if (Test-PontPrereglageConnu) { return [string](Get-PrereglageDe $r) }
    return [string](Get-PontPrereglage)
}

# A partir de la .10, Save-Reglages ecrit lui-meme la cle "Prereglage" (ce que valent les
# autres cles). Avant elle, il reecrivait lanceur-reglages.json avec les seules cles de
# Get-Reglages : la cle "Prereglage" de l'application y aurait ete perdue, et on la remet apres
# lui, par le meme moyen d'ecriture que lui (ConvertTo-Json, Set-Content -Encoding ascii).
function Save-PontReglages($r) {
    if (Test-PontPrereglageConnu) { Save-Reglages $r; return }
    $pre = Get-PontPrereglage
    Save-Reglages $r
    if ($pre) {
        $j = Get-Content $FichierReglages -Raw | ConvertFrom-Json
        if ($null -eq $j.Prereglage) { $j | Add-Member -NotePropertyName 'Prereglage' -NotePropertyValue $pre }
        else { $j.Prereglage = $pre }
        ($j | ConvertTo-Json) | Set-Content -Path $FichierReglages -Encoding ascii
    }
}

# (Copie de Start-OutilCache, dans lanceur-fenetre.ps1 : victory.exe sans fenetre noire, ce
# qu'il ecrit va dans $Sortie. Par cmd.exe, qui sait ecrire dans un fichier ; pas de style de
# fenetre "cache", qui cacherait aussi le jeu.)
function Start-PontOutil([string[]]$Arguments, [string]$Sortie, [bool]$Discret, $Variables = $null) {
    $g = { param($s) '"' + $s + '"' }
    $ligne = (& $g $Outil) + ' ' + (($Arguments | ForEach-Object { & $g $_ }) -join ' ') + ' < NUL > ' + (& $g $Sortie) + ' 2>&1'
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $env:ComSpec
    $psi.Arguments = '/d /s /c "' + $ligne + '"'
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.WorkingDirectory = $Racine
    if ($Discret) { $psi.EnvironmentVariables['VICTORY_LOG'] = 'warn' }
    if ($Variables) { foreach ($nom in @($Variables.Keys)) { $psi.EnvironmentVariables[$nom] = [string]$Variables[$nom] } }
    return [System.Diagnostics.Process]::Start($psi)
}

# (Copie de Get-FinSortie, dans lanceur-fenetre.ps1 : les dernieres lignes de ce que l'outil a
# ecrit, sans ses codes de couleur.)
function Get-PontFinSortie([string]$Sortie, [int]$Lignes = 10) {
    if (-not $Sortie -or -not (Test-Path $Sortie)) { return @() }
    try {
        $flux = [System.IO.File]::Open($Sortie, 'Open', 'Read', 'ReadWrite')
        try {
            $taille = $flux.Length
            $debut = [math]::Max(0, $taille - 6000)
            [void]$flux.Seek($debut, 'Begin')
            $octets = New-Object byte[] ($taille - $debut)
            [void]$flux.Read($octets, 0, $octets.Length)
        } finally { $flux.Close() }
        $texte = [System.Text.Encoding]::UTF8.GetString($octets) -replace "$([char]27)\[[0-9;]*[A-Za-z]", ''
        $l = @($texte -split "[`r`n]+" | Where-Object { $_.Trim() })
        if ($l.Count -gt $Lignes) { $l = $l[($l.Count - $Lignes)..($l.Count - 1)] }
        return $l
    } catch { return @() }
}

# L'arret demande par l'application : elle pose un fichier, et le pont ferme l'outil de force,
# comme le bouton "Arreter" de la fenetre du lanceur.
function Test-PontArret {
    if (-not $PontArret) { return $false }
    return [bool](Test-Path $PontArret)
}

function Stop-PontOutil {
    Get-Process -Name 'victory', 'game_scarlett_master' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
}

# Ce qui doit etre vrai avant de lancer l'outil (les controles de Start-Lancement, dans
# lanceur-fenetre.ps1). Rend $null si tout est bon, sinon la raison.
function Get-PontEmpechement {
    if (-not (Test-Path $Outil)) { return "Introuvable : $Outil" }
    if (-not (Test-Path $Exe)) { return "Le jeu est introuvable : $Exe" }
    if (Test-EnCours) { return "Le jeu ou l'outil tourne deja. Le fermer d'abord." }
    return $null
}

# ---------- Les operations ----------

function Invoke-PontEtat {
    $faite = Get-PreparationFaite
    $raison = Get-RaisonPerimee $faite
    $r = Get-Reglages
    $version = Get-VersionOutil
    $e = [ordered]@{
        Pont = $PontVersion
        Racine = [string]$Racine
        Version = if ($version) { [string]$version } else { '' }
        OutilPresent = [bool](Test-Path $Outil)
        OutilMaison = [bool](Test-OutilMaison)
        JeuPresent = [bool](Test-Path $Exe)
        EnCours = [bool](Test-EnCours)
        RamLibreGo = [double](Get-RamLibreGo)
        RamMinGo = [int]$RamMinGo
        Pilote = [string](Get-Pilote)
        Carte = [string](Get-Carte)
        PreparationFaite = [bool]$faite
        PreparationDate = if ($faite) { [string]$faite.Date } else { '' }
        PreparationPilote = if ($faite) { [string]$faite.Pilote } else { '' }
        PreparationPerimee = if ($raison) { [string]$raison } else { '' }
        Profil = [string](Get-Profil)
        TexteReglages = [string](Get-TexteReglages)
        Reglages = (New-Object psobject -Property $r)
        Prereglage = [string](Get-PontPrereglageEffectif $r)
        PrereglageConnu = [bool](Test-PontPrereglageConnu)
        Commande = 'victory.exe ' + ((Get-ArgumentsJeu) -join ' ')
        # (Pont 3, page "Reglages du jeu") Ce que l'outil prendra vraiment : la carte sans DLSS,
        # le mode DLSS tire de "auto", l'image que cette version de l'outil sait sortir ; le
        # fichier des touches ; les images par seconde que l'ecran montre.
        SansDlss = [bool](Test-SansDlss)
        DlssEffectif = [string](Get-DlssEffectif $r)
        ImageEffective = [string](Get-ImageEffective $r)
        Touches = [string]$Touches
        Hertz = [int](Get-Hertz)
    }
    Write-PontObjet 'etat' $e
}

function Invoke-PontCommande {
    Write-PontTexte 'commande' ('victory.exe ' + ((Get-ArgumentsJeu) -join ' '))
    Write-PontTexte 'texte' ("profil (fichier de reglages de l'outil) : " + (Get-TexteProfil (Get-Profil)))
}

# Le resume d'un journal de jeu : les donnees de Get-Resume, puis le texte de Show-Resume.
function Invoke-PontResume([string]$Chemin) {
    $s = Get-Resume $Chemin
    if (-not $s) { Write-PontTexte 'texte' 'Aucun journal de jeu trouve.'; return }
    Write-PontObjet 'resume' $s
    # (Show-Resume ecrit avec Write-Host : son texte est pris sur le flux d'information.)
    $lignes = @(& { Show-Resume $s.Chemin } 6>&1 | ForEach-Object { "$_" })
    foreach ($l in $lignes) { Write-PontTexte 'texte' $l }
}

# Les choix de l'application, lus tels qu'elle vient de les ecrire dans lanceur-reglages.json,
# puis enregistres comme le lanceur le fait. Sans cela, le fichier de reglages de l'outil
# (victory-settings.txt), que Get-Reglages lit en premier, masquerait "PleinEcran",
# "CompteurFps" et le prereglage.
function Get-PontReglages {
    $brut = $null
    if (Test-Path $FichierReglages) { try { $brut = Get-Content $FichierReglages -Raw | ConvertFrom-Json } catch { $brut = $null } }
    $r = Get-Reglages
    if ($brut) {
        foreach ($b in 'PleinEcran', 'CompteurFps', 'DiagCarte') {
            if ($null -ne $brut.$b) { $r[$b] = [bool]$brut.$b }
        }
        # (Pont 3) Les choix de la page "Reglages du jeu" que l'application nomme (-Cles) : pris
        # tels qu'elle vient de les ecrire, avec les controles de Get-Reglages. Le fichier de
        # l'outil, que Get-Reglages lit en premier, dit encore l'ancien choix.
        $valeursChoisies = $false
        foreach ($c in $PontCles) {
            switch ($c) {
                'Image' { if ($ImagesPermises -contains [string]$brut.Image) { $r.Image = [string]$brut.Image; $valeursChoisies = $true } }
                'Dlss' { if ($DlssPermis -contains [string]$brut.Dlss) { $r.Dlss = [string]$brut.Dlss; $valeursChoisies = $true } }
                'Fps' { if ($null -ne $brut.Fps -and $FpsPermis -contains [int]$brut.Fps) { $r.Fps = [int]$brut.Fps; $valeursChoisies = $true } }
                'FrameGen' { if ($null -ne $brut.FrameGen -and $GenerationsPermises -contains [int]$brut.FrameGen) { $r.FrameGen = [int]$brut.FrameGen } }
                'Modele' { if ($ModelesPermis -contains [string]$brut.Modele) { $r.Modele = [string]$brut.Modele } }
                'Reflex' { if ($ReflexPermis -contains [string]$brut.Reflex) { $r.Reflex = [string]$brut.Reflex } }
                'Controles' { if (@('souris', 'manette') -contains [string]$brut.Controles) { $r.Controles = [string]$brut.Controles } }
                'Sensibilite' { if ($null -ne $brut.Sensibilite) { $s = ConvertTo-Sensibilite ([string]$brut.Sensibilite); if ($null -ne $s) { $r.Sensibilite = $s } } }
                'TraceurMemoire' { if ($null -ne $brut.TraceurMemoire) { $r.TraceurMemoire = [bool]$brut.TraceurMemoire } }
            }
        }
        # Le prereglage : l'application vient d'en choisir un quand la cle du fichier ne dit plus
        # ce que valent les autres cles du meme fichier (Save-Reglages les ecrit toujours
        # accordees). Sinon c'est le fichier de reglages de l'outil qui dit vrai, menu F1 du jeu
        # compris, et rien n'est change. (Image, mode DLSS ou limite choisis a l'instant : le
        # prereglage est celui qu'ils valent, Save-Reglages l'ecrit.)
        if ((-not $valeursChoisies) -and (Test-PontPrereglageConnu) -and $PrereglagesPermis -contains [string]$brut.Prereglage) {
            $duFichier = @{ Profil = 'x'; Image = '1440'; Dlss = 'auto'; Fps = 1000 }
            if (@('x', 's') -contains [string]$brut.Profil) { $duFichier.Profil = [string]$brut.Profil }
            if ($ImagesPermises -contains [string]$brut.Image) { $duFichier.Image = [string]$brut.Image }
            if ($DlssPermis -contains [string]$brut.Dlss) { $duFichier.Dlss = [string]$brut.Dlss }
            if ($null -ne $brut.Fps -and $FpsPermis -contains [int]$brut.Fps) { $duFichier.Fps = [int]$brut.Fps }
            if ((Get-PrereglageDe $duFichier) -ne [string]$brut.Prereglage) { Set-Prereglage $r ([string]$brut.Prereglage) }
        }
    }
    return $r
}

function Invoke-PontAppliquer {
    $r = Get-PontReglages
    $null = Save-PontReglages $r
    Write-PontTexte 'texte' (Get-TexteReglages)
}

# Lance l'outil cache et attend sa fin, en disant ou il en est. Rend son code de sortie.
function Wait-PontOutil($Processus, [string]$Sortie, [bool]$Preparation) {
    $derniere = ''
    $avanceDite = ''
    $fenetreVue = $false
    $arrete = $false
    while ($true) {
        Start-Sleep -Milliseconds 500
        $fini = $Processus.HasExited -and -not (Test-EnCours)
        if (-not $arrete -and (Test-PontArret)) {
            $arrete = $true
            Write-PontTexte 'texte' 'Arret demande : fermeture de l''outil.'
            Stop-PontOutil
        }
        if ($Preparation) {
            # (Comme le minuteur de la fenetre du lanceur : la derniere ligne "N of M".)
            $lignes = @(Get-PontFinSortie $Sortie 8)
            $avance = $null
            foreach ($x in $lignes) { if ($x -match '(\d+) of (\d+)') { $avance = @([double]$Matches[1], [double]$Matches[2]) } }
            if ($avance -and $avance[1] -gt 0) {
                $dit = '[{0},{1}]' -f [long]$avance[0], [long]$avance[1]
                if ($dit -ne $avanceDite) { $avanceDite = $dit; Write-PontBrut 'avance' $dit }
            }
            if ($lignes.Count -gt 0 -and $lignes[$lignes.Count - 1] -ne $derniere) {
                $derniere = $lignes[$lignes.Count - 1]
                Write-PontTexte 'ligne' $derniere
            }
        } elseif (-not $fenetreVue) {
            $ouverte = @(Get-Process -Name 'victory' -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero }) | Select-Object -First 1
            if ($ouverte) {
                $fenetreVue = $true
                Write-PontTexte 'jeu' ("fenetre " + $ouverte.Id)
            } else {
                # Pas encore de fenetre du jeu : ce que l'outil dit (ses lignes d'avancement,
                # pas ses lignes de detail, qui commencent par une date).
                $dit = @(Get-PontFinSortie $Sortie 60 | Where-Object { $_ -notmatch '^\d{4}-\d\d-\d\dT' } | Select-Object -Last 1)
                if ($dit.Count -gt 0 -and $dit[0] -ne $derniere) { $derniere = $dit[0]; Write-PontTexte 'ligne' $derniere }
            }
        }
        if ($fini) { break }
    }
    $code = 0
    try { $code = [int]$Processus.ExitCode } catch { }
    # (Le code est rendu par une variable : rien de ce qu'une fonction appelee laisserait
    # echapper sur la sortie ne peut alors se melanger a lui.)
    $script:PontCodeOutil = $code
}

# La preparation des shaders. (Copie de Start-Lancement, mode "preparation", et de
# Complete-Lancement, dans lanceur-fenetre.ps1 ; Start-Preparation, dans lanceur.ps1, fait la
# meme chose dans une fenetre noire et n'est pas charge avec -Bibliotheque.)
function Invoke-PontPreparation {
    $script:PontCodeOutil = 2
    $pourquoi = Get-PontEmpechement
    if ($pourquoi) { Write-PontTexte 'erreur' $pourquoi; return }
    # (Le fichier de reglages de l'outil dit a la preparation pour quel profil travailler.)
    $null = Save-PontReglages (Get-PontReglages)
    New-Item -ItemType Directory -Force -Path $Journal | Out-Null
    $ramDepart = Get-RamLibreGo
    $debut = Get-Date
    # --all : tous les pipelines connus, pas seulement ceux deja vus en jeu.
    $arguments = @('preload', $Jeu, '--all')
    $sortie = Join-Path $Journal 'sortie-preparation.txt'
    # La preparation seule ne connait pas les reglages "--set" du jeu, et certains entrent dans
    # la cle du cache des shaders : on les lui donne par l'environnement.
    $variables = @{}
    $duJeu = Get-ArgumentsJeu
    for ($i = 0; $i -lt $duJeu.Count - 1; $i++) {
        if ($duJeu[$i] -eq '--set' -and $duJeu[$i + 1] -match '^(VICTORY_[A-Z0-9_]+)=(.*)$') { $variables[$Matches[1]] = $Matches[2] }
    }
    Write-PontTexte 'commande' ('victory.exe ' + ($arguments -join ' '))
    $p = Start-PontOutil $arguments $sortie $true $variables
    $null = Wait-PontOutil $p $sortie $true
    $code = [int]$script:PontCodeOutil
    $ligne = ''
    try { $ligne = [string](@(Add-Essai 'preparation des shaders' $debut $code $ramDepart) | Select-Object -Last 1) } catch { }
    try { $null = Copy-Journaux -Silence } catch { }
    if ($ligne) { Write-PontTexte 'essai' $ligne }
    foreach ($l in @(Get-PontFinSortie $sortie 4)) { Write-PontTexte 'outil' $l }
    $script:PontCodeOutil = $code
}

# Une partie. (Copie de Start-Lancement, mode "jeu", et de Complete-Lancement, dans
# lanceur-fenetre.ps1. La question sur la preparation des shaders et celle sur la memoire
# libre sont posees par l'application avant d'appeler le pont.)
function Invoke-PontJouer {
    $script:PontCodeOutil = 2
    $pourquoi = Get-PontEmpechement
    if ($pourquoi) { Write-PontTexte 'erreur' $pourquoi; return }
    $null = Save-PontReglages (Get-PontReglages)
    New-Item -ItemType Directory -Force -Path $Journal | Out-Null
    $ramDepart = Get-RamLibreGo
    $debut = Get-Date
    $arguments = Get-ArgumentsJeu
    $action = Get-TexteAction
    $sortie = Join-Path $Journal 'sortie-jeu.txt'
    Write-PontTexte 'commande' ('victory.exe ' + ($arguments -join ' '))
    $p = Start-PontOutil $arguments $sortie $false $null
    Write-PontTexte 'jeu' 'demarre'
    $null = Wait-PontOutil $p $sortie $false
    $code = [int]$script:PontCodeOutil
    Write-PontTexte 'jeu' 'fini'
    $ligne = ''
    try { $ligne = [string](@(Add-Essai $action $debut $code $ramDepart) | Select-Object -Last 1) } catch { }
    try { $null = Copy-Journaux -Silence } catch { }
    if ($ligne) { Write-PontTexte 'essai' $ligne }
    $f = Get-DernierJournal $debut
    if ($f) {
        $s = Get-Resume $f
        # (Copie de Save-DernieresIps, dans lanceur-fenetre.ps1.)
        try {
            if ($s -and $s.Images -and $s.IpsMonde) {
                $r = Get-Reglages
                $r.DernieresIps = [double]$s.IpsMonde
                $null = Save-PontReglages $r
            }
        } catch { }
        $null = Invoke-PontResume $f
        # Ce que l'outil a dit de lui-meme au depart (un mode change, la generation refusee...).
        $dits = @(Get-Content $sortie -TotalCount 400 -ErrorAction SilentlyContinue | Where-Object { $_ -match '^(upscaling|frame gen|display|audio)\s' } | Select-Object -First 4)
        if ($dits.Count -gt 0) {
            Write-PontTexte 'texte' "L'outil a signale au depart :"
            foreach ($l in $dits) { Write-PontTexte 'outil' ('  ' + ("$l" -replace '\s+', ' ').Trim()) }
        }
    } else {
        Write-PontTexte 'texte' "Le jeu n'a pas demarre. Ce que l'outil a repondu :"
        foreach ($l in @(Get-PontFinSortie $sortie 12)) { Write-PontTexte 'outil' $l }
    }
    $script:PontCodeOutil = $code
}

$PontCode = 0
$script:PontCodeOutil = 0
try {
    switch ($PontOperation) {
        'etat' { $null = Invoke-PontEtat }
        'commande' { $null = Invoke-PontCommande }
        'resume' { $null = Invoke-PontResume $PontJournalJeu }
        'appliquer' { $null = Invoke-PontAppliquer }
        'preparation' { $null = Invoke-PontPreparation; $PontCode = [int]$script:PontCodeOutil }
        'jouer' { $null = Invoke-PontJouer; $PontCode = [int]$script:PontCodeOutil }
        default { Write-PontTexte 'erreur' "Operation inconnue : $PontOperation"; $PontCode = 3 }
    }
} catch {
    Write-PontTexte 'erreur' ($_.Exception.Message + ' | ' + ($_.ScriptStackTrace -replace '\s+', ' '))
    $PontCode = 1
}
Write-PontBrut 'code' ([string]$PontCode)
Stop-Pont $(if ($PontCode -eq 0) { 0 } else { 1 })
