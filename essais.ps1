# HNH Launcher : les essais, sans rien montrer a l'ecran. PowerShell 5.1 (ASCII uniquement).
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File essais.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File essais.ps1 -Etapes essai,maj -Garder
#   powershell -NoProfile -ExecutionPolicy Bypass -File essais.ps1 -Lister     (dit les etapes, ne fait rien d'autre)
#
# (1.7.2, 14 dec. 2026) Sans -Etapes, seulement les etapes sans effet hors des dossiers d'essai (.\essai-tmp, .\sortie,
# .\resultats, .\apercus) : compiler, vidage, essai, diagnostic, rapport, pont, maj, depot, installation, coop, noms, apercus,
# textes, controle. Elles ne font que lire le reste (le jeu, notre build, les reglages), et ne lancent que nos programmes
# et la doublure. Les etapes vodka (elle lance le vrai jouer.ps1 du banc, avec -Simuler), github (elle garde des
# programmes compiles dans D:\HNH-essais), copie (des Go de donnees dans D:\HNH-essais-copie) et reel (le vrai GitHub)
# ne tournent que nommees dans -Etapes ($etapesExplicites). Essai-EtapesParDefaut le verifie a chaque passage.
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
#   coop        (1.8.0) "HNH Launcher.exe" --essai-coop : le coop a 4 joueurs sur le meme ecran (la liste du launcher,
#               les trois sortes de source, fichier local bon, faux ou absent, archive piegee, fichiers jamais sortis,
#               dossier deja la, empreintes relues avant chaque partie, lancement simule), le code de sortie d'une
#               carte graphique perdue et "Rassembler les journaux". Rien n'est lance (ni le jeu, ni larp, ni VODKA,
#               ni le mod). Avec -ArchivesCoop <dossier des vraies archives> (lues seulement) : une installation complete et
#               la publication "avec archives" preparee, dans D:\HNH-essais\hnh-launcher-essai-coop-<pid>
#   noms        les mots interdits (controle-noms.py, tache 95) dans les fichiers suivis, le README du depot,
#               le programme compile et les packs de l'essai d'installation ; puis des temoins que le
#               controle doit trouver (textes d'essai, et l'arbre du commit 3c814c1, la 1.5.1)
#   apercus     chaque page dessinee hors ecran en PNG dans .\apercus ; textes coupes cherches
#   vodka       le jeu sous VODKA (12 dec. 2026) : "HNH Launcher.exe" --essai-vodka (paquets, paquet commun,
#               settings.ini, bindings.ini, commandes de "Continuer ma partie" contre jouer.ps1 -Simuler,
#               copies protegees), puis ses pages en PNG dans .\apercus-vodka, sur une petite installation copiee ;
#               puis celles d'un autre PC dans .\apercus-autre-pc (revue 55 : sans banc ni secours, Series S,
#               carte de 8 Go ; ni texte coupe, ni mot de l'equipe hors de l'encadre "Technique")
#   github      essai-160.exe --essai-github : le bouton "Telecharger le build" (exigence 6.8) contre un faux GitHub
#               sur 127.0.0.1 seulement (site, API et stockage sur trois ports ; aucun autre reseau, aucune regle de
#               pare-feu) : depot public, depot prive, Range et reprise, fichier abime, signature fausse, jeton jamais
#               porte par une redirection, limites 403 et 429, GitHub injoignable (5 s au plus), connexion par code,
#               jeton DPAPI ; les 3 cas de 6.8, le retour arriere, et la decision H (le build par GitHub seulement :
#               un faux PC qui partage ne doit recevoir aucune connexion) quand src\TelechargementBuild.cs est la
#   copie       essai-160.exe --essai-copie-reseau : la copie du jeu par le reseau, en boucle locale avec un relais,
#               sur des donnees au hasard fabriquees dans D:\HNH-essais-copie (jamais le jeu, jamais sur C:) :
#               reference, arret et reprise, coupure, octet abime en route, freins par connexion et total, et un
#               vrai pair 1.5.2 (compile depuis 0a2684d) dans les deux sens
#   textes      tools\textes-launcher.py sur le programme compile : aucun mot interdit (motif des noms), et aucun
#               "depot prive" affiche comme un fait
#   controle    compare outil\ et victory-settings.txt avec controle-avant.txt
#
# essai-160.exe : le programme d'essai de la 1.6.0 (src\EssaisGitHub.cs et src\EssaisCopie.cs, tout sous
# HNH_ESSAIS_160), compile a part depuis la reponse de compilation de l'application : le launcher publie n'en
# contient rien. Ses parties propres au code des autres lots se compilent quand ce code est dans l'arbre
# (src\DepotGitHub.cs, src\TelechargementBuild.cs, MORCEAU dans src\Partage.cs).
#
# Sur un autre arbre : -Branche <ref> (le commit, sorti par git archive) ou -AvecTravail <worktree> (son etat de
# travail, fichiers suivis et nouveaux, seulement lus), pose dans D:\HNH-essais\launcher-1.6.0-essais\arbres avec
# ces trois fichiers-ci par-dessus ; les etapes demandees y tournent.
#
# Regle 29 (13 dec. 2026) : une partie en cours (vodka, victory, game_scarlett_master, larp ; un victory.exe lance par
# un essai, par sa commande "hardware" ou par son parent, n'en est pas une) n'arrete plus les essais : ils continuent
# en priorite Idle, sur les coeurs econes (processeurs logiques 16 a 31, masque 0xFFFF0000), et les programmes qu'ils
# lancent heritent des deux ; le dossier d'essai va sur D: ; D:\HNH-essais\en-cours\launcher-essais-<pid>.txt dit au
# banc qu'ils tournent. Seul publier.ps1 garde son propre arret. (compiler.ps1 garde le sien tant qu'il n'est pas
# change : pendant une partie, il ne compile pas, et les essais prennent le programme deja compile.)
#
# Regles : aucune fenetre ; tout
# ce qui est ecrit l'est dans le dossier d'essai (par defaut .\essai-tmp\hnh-launcher-essai-<pid>,
# retire a la fin sauf avec -Garder), dans .\resultats et dans .\apercus. L'installation modele
# (C:\GTA6-PC) et le profil de l'utilisateur ne sont que lus.
# Code de sortie : 0 tout est bon ; 1 au moins un controle en echec ; 2 mauvais appel ; 3 rien a essayer (aucun
# programme compile, et compiler.ps1 refuse de compiler pendant une partie).
param(
    [string[]]$Etapes = @('compiler', 'vidage', 'essai', 'diagnostic', 'rapport', 'pont', 'maj', 'depot', 'installation', 'coop', 'noms', 'apercus', 'textes', 'controle'),
    [switch]$Lister,
    [string]$Dossier = '',
    [string]$Modele = 'C:\GTA6-PC',
    [switch]$Garder,
    [string]$Branche = '',
    [string]$AvecTravail = '',
    [string]$DonneesCopie = 'D:\HNH-essais-copie',
    [switch]$CopieRapide,
    # (1.7.0) Notre build sur VODKA 0.7.1 (le paquet prepare pour la release), le paquet de VODKA 0.7.1 tel que publie
    # (comme outil\vodka071-tel-quel) et la release officielle de VODKA 0.7.1 extraite : lus seulement, jamais lances.
    [string]$PaquetVodka = 'D:\HNH-essais\launcher-1.8.0\paquet-hnh-076',
    [string]$ReferenceVodka = 'D:\HNH-essais\launcher-1.8.0\reference-076',
    [string]$VodkaOfficiel = 'D:\HNH-publier-build\vodka-officiel\0.7.6\extrait',
    # (1.8.0) Les archives d'origine du coop (le mod et LarpCity 1.2.4), lues seulement, jamais lancees : seulement quand
    # ce dossier est donne (sur ce PC : D:\HNH-telechargements\4playerscoop-1.1.0\archives). L'etape coop fait alors en plus
    # une installation complete et la publication "avec archives", environ 1 Go ecrit puis retire sur D:. Sans lui, elle
    # n'ecrit que dans le dossier d'essai.
    [string]$ArchivesCoop = ''
)

$ErrorActionPreference = 'Stop'
$ici = Split-Path -Parent $MyInvocation.MyCommand.Path
$connues = @('compiler', 'vidage', 'essai', 'diagnostic', 'rapport', 'pont', 'maj', 'depot', 'installation', 'coop', 'noms', 'apercus', 'vodka', 'github', 'copie', 'textes', 'controle', 'reel')
$Etapes = @($Etapes | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim().ToLower() } | Where-Object { $_ })
foreach ($e in $Etapes) { if ($connues -notcontains $e) { Write-Host "Etape inconnue : $e (connues : $($connues -join ', '))"; exit 2 } }
# (1.7.2) Les etapes qui ont un effet hors des dossiers d'essai (voir l'en-tete) ne tournent que nommees dans -Etapes.
$etapesExplicites = @('vodka', 'github', 'copie', 'reel')
$etapesNommees = $PSBoundParameters.ContainsKey('Etapes')
if (-not $etapesNommees) { $Etapes = @($Etapes | Where-Object { $etapesExplicites -notcontains $_ }) }
if ($Lister) { [Console]::Out.WriteLine('ETAPES : ' + ($Etapes -join ',') + ' ; nommees : ' + $etapesNommees); exit 0 }

# (1.7.2, incident du 14 dec. 2026 : le diagnostic et le rapport des essais lancaient "victory.exe hardware", et l'essai
# complet sa copie.) Le garde-fou : les essais ne lancent jamais un programme du jeu, de larp ou de VODKA (victory.exe, vodka.exe,
# vodka-launcher.exe, VODKA-Setup.exe, larp*.exe, LarpCity*.exe, game_scarlett_master.exe, ni un .exe d'un dossier VODKA,
# larp ou du jeu), ni launch-banc.ps1 (il lance vodka.exe), ni le banc (jouer) sans -Simuler ; ni le launcher en
# diagnostic, rapport ou apercus sans la doublure (--exe-materiel) sur une installation qui a outil\victory.exe. Un tel
# lancement est refuse et l'essai echoue (Refuser-Lancement). Le launcher fait de meme pour ce qu'il lance lui-meme pendant
# les essais (HNH_ESSAIS_EXE_INTERDITS=1 ; src\Base.cs, GardeEssais) : ses refus, notes dans $refusGarde, font un echec.
#
# (1.7.2, revue de 5262bd9, deux mineurs) 1. Un chemin entre apostrophes ('C:\...\victory.exe') et un nom sans .exe
# (CreateProcess ajoute .exe ; cmd et PowerShell cherchent dans PATHEXT) passaient a cote des motifs. 2. La liste etait plus
# courte que les regles. Maintenant, les memes regles que src\Base.cs (GardeEssais), avec les memes motifs :
#  - un programme (.exe, .com, .bat, .cmd) dont le nom contient victory, vodka, larp ou game_scarlett : victory, VODKA, larp et le jeu sous
#    tous leurs noms (victory.exe, vodka.exe, vodka-launcher.exe, VODKA-Setup.exe, VODKA.exe, larp.exe, larp-launcher.exe,
#    LarpCity*.exe, larp-amd*.exe, game_scarlett_master.exe...), entre guillemets, apostrophes ou sans rien ;
#  - un programme d'un dossier VODKA, vodka-*, larp*, LarpCity*, hnh-vodka, hnh-larp, code-larp, code-vodka ou jeu, a toute
#    profondeur ;
#  - un de ces noms sans extension (victory, vodka, vodka-launcher, vodka-setup, larp, larp-launcher, LarpCity*,
#    larp-amd*, game_scarlett_master) : comme programme, ou comme mot d'une commande (apres /c, start, &, Start-Process...),
#    sauf comme valeur d'une option (-Paquet vodka, --installation "D:\x\VODKA") ; dans un mot entre guillemets qui est
#    lui-meme une commande ("/c victory hardware"), en position de programme ;
#  - les scripts jamais lances : launch-banc.ps1 (il lance vodka.exe) ; de larp et de VODKA, launch.ps1, launcher.ps1/.cmd,
#    configure.ps1/.cmd, update-from-old-folder.ps1/.cmd, get-runtimes.ps1 ; nos Get-*.cmd ; series-*.cmd ; "GTA 6.cmd" (le
#    raccourci de jouer.cmd) ; 2b-Optional-Defender-Exclusion-RunAsAdmin.bat et tout script "defender" ou "exclusion" ;
#  - le banc : jouer.ps1/.cmd et lancer-suivant.ps1/.cmd sans le mot -Simuler dans la meme commande (jouer.cmd passe ses
#    mots a jouer.ps1 : /simuler n'y est pas -Simuler) ; lancer-tout.cmd, LANCER-LE-BANC.cmd et LANCER-SERIE-*.cmd sans
#    le mot /simuler (leur seul argument permis) ;
#  - le launcher installe (C:\GTA6-PC\HNH Launcher.exe, et sa copie de outil\).
$gardeAvant = '(?<=^|[\\/"''\s&|;,()<>=])'
$gardeApres = '(?=$|["''\s&|;,()<>])'
$gardeCar = '[^\\/"''\s&|;,()<>=]'
$motifGardeExe = '(?i)' + $gardeAvant + '(?<n>' + $gardeCar + '*(?:victory|vodka|larp|game_scarlett)' + $gardeCar + '*\.(?:exe|com|bat|cmd))' + $gardeApres
$motifGardeExeGuillemets = '(?i)["''](?:[^"'']*[\\/])?(?<n>[^"''\\/]*(?:victory|vodka|larp|game_scarlett)[^"''\\/]*\.(?:exe|com|bat|cmd))["'']'
$motifGardeDossier = '(?i)(?:[\\/]|(?<=^|["''\s=]))(?<d>VODKA|coop-4joueurs[^\\/"''\s]*|vodka-[^\\/"''\s]*|larp[^\\/"''\s]*|hnh-vodka|hnh-larp|code-larp|code-vodka|jeu)[\\/](?:[^\\/"''\s&|;<>]+[\\/])*[^\\/"''\s&|;<>]*\.(?:exe|com|bat|cmd)' + $gardeApres
$motifGardeDossierGuillemets = '(?i)["''](?:[^"'']*[\\/])?(?<d>VODKA|coop-4joueurs[^\\/"'']*|vodka-[^\\/"'']*|larp[^\\/"'']*|hnh-vodka|hnh-larp|code-larp|code-vodka|jeu)[\\/][^"'']*\.(?:exe|com|bat|cmd)["'']'
$motifGardeScript = '(?i)' + $gardeAvant + '(?<n>launch-banc\.ps1|launch-coop\.ps1|play-coop\.cmd|launch\.ps1|launcher\.(?:ps1|cmd)|configure\.(?:ps1|cmd)|update-from-old-folder\.(?:ps1|cmd)|get-runtimes\.ps1|get-' + $gardeCar + '*\.cmd|series-' + $gardeCar + '*\.cmd|' + $gardeCar + '*(?:defender|exclusion)' + $gardeCar + '*\.(?:bat|cmd|ps1)|gta 6\.cmd)' + $gardeApres
$motifGardeSimulerTiret = '(?i)' + $gardeAvant + '(?<n>(?:jouer|lancer-suivant)\.(?:ps1|cmd))' + $gardeApres
$motifGardeSimulerBarre = '(?i)' + $gardeAvant + '(?<n>(?:lancer-tout|lancer-le-banc|lancer-serie' + $gardeCar + '*)\.cmd)' + $gardeApres
$motifGardeLauncherInstalle = '(?i)(?<=^|["''\s=])C:[\\/]+GTA6-PC[\\/]+(?:outil[\\/]+)?HNH[ .]Launcher\.exe' + $gardeApres
$motifGardeNomNu = '(?i)^(?:victory|victory-launcher|vodka|vodka-launcher|vodka-setup|larp|larp-launcher|larp-coop|larpcity[-_.0-9a-z]*|larp-amd[-_.0-9a-z]*|game_scarlett_master)$'
$gardeMotsLancement = @('/c', '/k', '/r', 'call', 'start', 'start-process', 'saps', '-filepath', '-file', '-command', '-c', 'iex', 'invoke-expression', 'ii', 'invoke-item', 'cmd', 'cmd.exe', 'powershell', 'powershell.exe', 'pwsh', 'pwsh.exe', '.')
# Apres ces options, le mot suivant n'est pas leur valeur : -FilePath victory lance victory ; powershell -NoProfile victory aussi.
$gardeOptionsLancement = @('-filepath', '-file', '-command', '-c', '-encodedcommand', '-ec', '-noprofile', '-noninteractive', '-nologo', '-noexit', '-sta', '-mta', '-wait', '-nonewwindow', '-passthru')
# Les mots d'une ligne de commande : entre guillemets (" ou ') un seul mot, sans eux ; & | ; ( ) < > a part (operateurs).
function Get-MotsCommande([string]$texte) {
    $mots = New-Object System.Collections.Generic.List[object]
    $n = $texte.Length
    $i = 0
    while ($i -lt $n) {
        $c = $texte[$i]
        if ([char]::IsWhiteSpace($c) -or $c -eq ',') { $i++; continue }
        if ('&|;()<>'.IndexOf($c) -ge 0) {
            $j = $i + 1
            while ($j -lt $n -and $texte[$j] -eq $c -and '&|<>'.IndexOf($c) -ge 0) { $j++ }
            $mots.Add(@{ V = $texte.Substring($i, $j - $i); Op = $true; Q = $false })
            $i = $j
            continue
        }
        if ($c -eq '"' -or $c -eq "'") {
            $j = $texte.IndexOf($c, $i + 1)
            if ($j -lt 0) { $j = $n }
            $mots.Add(@{ V = $texte.Substring($i + 1, $j - $i - 1); Op = $false; Q = $true })
            $i = $j + 1
            continue
        }
        $j = $i
        while ($j -lt $n -and -not [char]::IsWhiteSpace($texte[$j]) -and $texte[$j] -ne ',' -and '&|;()<>"'''.IndexOf($texte[$j]) -lt 0) { $j++ }
        $mots.Add(@{ V = $texte.Substring($i, $j - $i); Op = $false; Q = $false })
        $i = $j
    }
    return ,($mots.ToArray())
}
function Get-FeuilleGarde([string]$v) {
    $p = $v.Trim()
    $k = $p.LastIndexOfAny([char[]]@('\', '/', '='))
    if ($k -ge 0) { $p = $p.Substring($k + 1) }
    # (1.8.0, revue de e20692b) "@vodka", "^vodka", "vodka." et "vodka'" lancent vodka : ces signes autour du nom ne comptent pas.
    return $p.Trim([char[]]@(' ', "`t", '@', '^', '"', "'", '.'))
}
# Un de ces noms sans extension parmi les mots ; au premier niveau, refuse sauf comme valeur d'une option ; dans un mot
# entre guillemets qui est une commande, refuse en position de programme. Rend le nom, ou $null.
function Get-NomNuInterdit($mots, [bool]$premierNiveau, [int]$profondeur) {
    for ($k = 0; $k -lt $mots.Count; $k++) {
        $w = $mots[$k]
        if ($w.Op) { continue }
        $v = [string]$w.V
        if ($w.Q -and $profondeur -lt 3) {
            $ks = $v.LastIndexOfAny([char[]]@('\', '/'))
            if ($v -match '\s' -and ($ks -lt 0 -or $v.Substring($ks + 1) -match '\s')) {
                $r = Get-NomNuInterdit (Get-MotsCommande $v) $false ($profondeur + 1)
                if ($r) { return $r }
            }
        }
        $f = Get-FeuilleGarde $v
        if ($f -notmatch $motifGardeNomNu) { continue }
        if (-not $w.Q -and $v.StartsWith('-') -and $v.Contains('=')) { continue }
        $j = $k - 1
        if ($premierNiveau) {
            if ($j -ge 0 -and -not $mots[$j].Op) {
                $av = ([string]$mots[$j].V).ToLowerInvariant()
                if (-not $mots[$j].Q -and $av.StartsWith('-') -and $gardeOptionsLancement -notcontains $av) { continue }
            }
            return $f
        }
        while ($j -ge 0 -and -not $mots[$j].Op) {
            $av = ([string]$mots[$j].V).ToLowerInvariant()
            if ($av -eq '' -or ($av.StartsWith('/') -and @('/c', '/k', '/r') -notcontains $av)) { $j--; continue }
            break
        }
        if ($j -lt 0 -or $mots[$j].Op -or $gardeMotsLancement -contains ([string]$mots[$j].V).ToLowerInvariant()) { return $f }
    }
    return $null
}
# Le reste de la meme commande (jusqu'au prochain &, | ou ;) contient le mot $mot (precede d'un blanc).
function Test-MotApres([string]$tout, [int]$depuis, [string]$mot) {
    $reste = $tout.Substring($depuis)
    $k = $reste.IndexOfAny([char[]]@('&', '|', ';', "`r", "`n"))
    if ($k -ge 0) { $reste = $reste.Substring(0, $k) }
    return [regex]::IsMatch($reste, ('(?i)(?<=\s)' + [regex]::Escape($mot) + '(?=$|["''\s])'))
}
function Get-LancementInterdit([string]$programme, [string]$arguments) {
    # Le programme entre guillemets s'il n'y est pas : un nom avec un blanc (D:\x\Larp City.exe) reste un seul nom.
    $prog = ([string]$programme).Trim()
    if ($prog -and $prog[0] -ne '"' -and $prog[0] -ne "'") { $prog = '"' + $prog + '"' }
    $tout = $prog + ' ' + [string]$arguments
    foreach ($motif in @($motifGardeExe, $motifGardeExeGuillemets)) {
        $m = [regex]::Match($tout, $motif)
        if ($m.Success) { return ('un programme interdit aux essais (' + $m.Groups['n'].Value + ')') }
    }
    foreach ($motif in @($motifGardeDossier, $motifGardeDossierGuillemets)) {
        $m = [regex]::Match($tout, $motif)
        if ($m.Success) { return ('un programme d''un dossier du jeu, de larp ou de VODKA (' + $m.Groups['d'].Value + ')') }
    }
    $m = [regex]::Match($tout, $motifGardeScript)
    if ($m.Success) {
        if ($m.Groups['n'].Value -ieq 'launch-banc.ps1') { return 'launch-banc.ps1, qui lance vodka.exe' }
        return ('un script que les regles interdisent de lancer (' + $m.Groups['n'].Value + ')')
    }
    foreach ($m in [regex]::Matches($tout, $motifGardeSimulerTiret)) {
        if (-not (Test-MotApres $tout ($m.Index + $m.Length) '-Simuler')) { return ('le banc (' + $m.Groups['n'].Value + ') sans -Simuler, qui lance le jeu') }
    }
    foreach ($m in [regex]::Matches($tout, $motifGardeSimulerBarre)) {
        if (-not (Test-MotApres $tout ($m.Index + $m.Length) '/simuler')) { return ('le banc (' + $m.Groups['n'].Value + ') sans /simuler, qui lance le jeu') }
    }
    if ([regex]::IsMatch($tout, $motifGardeLauncherInstalle)) { return 'le launcher installe (C:\GTA6-PC), jamais lance par les essais' }
    $p = ([string]$programme).Trim().Trim('"', "'").Trim()
    if ($p) {
        $f = Get-FeuilleGarde $p
        if ($f -match $motifGardeNomNu) { return ('un programme interdit aux essais, nomme sans .exe (' + $f + ')') }
    }
    $f = Get-NomNuInterdit (Get-MotsCommande ([string]$arguments)) $true 0
    if ($f) { return ('un programme interdit aux essais, nomme sans .exe (' + $f + ')') }
    # Le launcher lui-meme : en diagnostic, rapport ou apercus sans doublure, il lancerait outil\victory.exe hardware.
    if ([string]$arguments -match '(?i)(^|\s)--(diagnostic|rapport|apercus)(\s|$)' -and [string]$arguments -notmatch '(?i)(^|\s)--exe-materiel\s') {
        $mi = [regex]::Match([string]$arguments, '(?i)--installation\s+(?:"([^"]+)"|''([^'']+)''|([^\s"'']+))')
        $inst = $(if ($mi.Success) { ($mi.Groups[1].Value + $mi.Groups[2].Value + $mi.Groups[3].Value) } else { '' })
        if ($inst -and (Test-Path -LiteralPath (Join-Path $inst 'outil\victory.exe'))) { return ('le launcher sans doublure (--exe-materiel) lancerait outil\victory.exe hardware de ' + $inst) }
    }
    return $null
}

# Un petit programme sans fenetre (git, tar) : son code et ce qu'il a ecrit.
function Invoke-Natif([string]$programme, [string]$arguments, [int]$delaiSecondes = 600) {
    $interdit = Get-LancementInterdit $programme ''
    if ($interdit) { Write-Host ('  [ECHEC] garde-fou : ' + $programme + ' n''est pas lance : ' + $interdit); return @{ Code = -997; Sortie = ''; Erreurs = $interdit } }
    $psi = New-Object System.Diagnostics.ProcessStartInfo($programme, $arguments)
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
    $psi.StandardErrorEncoding = [System.Text.Encoding]::UTF8
    $p = [System.Diagnostics.Process]::Start($psi)
    $so = $p.StandardOutput.ReadToEndAsync()
    $se = $p.StandardError.ReadToEndAsync()
    $code = -999
    if ($p.WaitForExit($delaiSecondes * 1000)) { $p.WaitForExit(); $code = $p.ExitCode } else { try { $p.Kill() } catch { } }
    $t = ''
    $e = ''
    try { $t = ([string]$so.Result).Trim() } catch { }
    try { $e = ([string]$se.Result).Trim() } catch { }
    return @{ Code = $code; Sortie = $t; Erreurs = $e }
}

# Sur un autre arbre (-Branche <ref>, ou -AvecTravail <worktree> : son etat de travail, seulement lu) : l'arbre est
# pose dans D:\HNH-essais\launcher-1.6.0-essais\arbres (sans D: : .\essai-tmp\arbres), ces trois fichiers-ci par-dessus,
# puis ses essais tournent avec les memes etapes. Le code de sortie est le leur.
if ($Branche -or $AvecTravail) {
    $baseArbres = 'D:\HNH-essais\launcher-1.6.0-essais\arbres'
    if (-not (Test-Path -LiteralPath 'D:\')) { $baseArbres = Join-Path $ici 'essai-tmp\arbres' }
    if (-not (Test-Path -LiteralPath $baseArbres)) { New-Item -ItemType Directory -Path $baseArbres -Force | Out-Null }
    $quoi = ''
    $sha = ''
    if ($Branche) {
        $r = Invoke-Natif 'git' ('-C "' + $ici + '" rev-parse --short=7 "' + $Branche + '^{commit}"') 60
        if ($r.Code -ne 0 -or -not $r.Sortie) { Write-Host "Branche ou commit inconnu : $Branche"; exit 2 }
        $sha = $r.Sortie.Trim()
        $nom = ($Branche -replace '[^A-Za-z0-9._-]', '_') + '-' + $sha
        $quoi = "le commit $sha ($Branche)"
    } else {
        $AvecTravail = [System.IO.Path]::GetFullPath($AvecTravail)
        if (-not (Test-Path -LiteralPath (Join-Path $AvecTravail '.git'))) { Write-Host "Pas un arbre de travail Git : $AvecTravail"; exit 2 }
        $nom = 'travail-' + (Split-Path -Leaf $AvecTravail) + '-' + (Get-Date -Format 'MMdd-HHmmss')
        $tete = Invoke-Natif 'git' ('-C "' + $AvecTravail + '" rev-parse --short=7 HEAD') 60
        $quoi = "l'etat de travail de $AvecTravail (sur " + $tete.Sortie.Trim() + ', fichiers non commites compris) a ' + (Get-Date -Format 'HH:mm')
    }
    $arbre = Join-Path $baseArbres $nom
    if (Test-Path -LiteralPath $arbre) { Remove-Item -LiteralPath $arbre -Recurse -Force }
    New-Item -ItemType Directory -Path $arbre -Force | Out-Null
    if ($Branche) {
        $tar = $arbre + '.tar'
        $r = Invoke-Natif 'git' ('-C "' + $ici + '" archive -o "' + $tar + '" ' + $sha) 300
        if ($r.Code -ne 0) { Write-Host ('git archive a echoue : ' + $r.Erreurs); exit 2 }
        $r = Invoke-Natif 'tar.exe' ('-xf "' + $tar + '" -C "' + $arbre + '"') 300
        Remove-Item -LiteralPath $tar -Force
        if ($r.Code -ne 0) { Write-Host ('tar a echoue : ' + $r.Erreurs); exit 2 }
    } else {
        $r = Invoke-Natif 'git' ('-C "' + $AvecTravail + '" ls-files -co --exclude-standard') 120
        if ($r.Code -ne 0) { Write-Host ('git ls-files a echoue : ' + $r.Erreurs); exit 2 }
        foreach ($rel in @($r.Sortie -split "`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ })) {
            $de = Join-Path $AvecTravail $rel
            if (-not (Test-Path -LiteralPath $de -PathType Leaf)) { continue }
            $vers = Join-Path $arbre $rel
            $dv = Split-Path -Parent $vers
            if (-not (Test-Path -LiteralPath $dv)) { New-Item -ItemType Directory -Path $dv -Force | Out-Null }
            Copy-Item -LiteralPath $de -Destination $vers -Force
        }
    }
    foreach ($f in 'src\EssaisGitHub.cs', 'src\EssaisCopie.cs', 'essais.ps1') { Copy-Item -LiteralPath (Join-Path $ici $f) -Destination (Join-Path $arbre $f) -Force }
    Write-Host "Essais sur $quoi, dans $arbre"
    [System.IO.File]::WriteAllText((Join-Path $arbre 'arbre-essai.txt'), "Essais sur $quoi`r`n", (New-Object System.Text.UTF8Encoding($false)))
    $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $arbre 'essais.ps1'), '-Etapes', ($Etapes -join ','), '-Modele', $Modele, '-DonneesCopie', $DonneesCopie)
    if ($Garder) { $a += '-Garder' }
    if ($CopieRapide) { $a += '-CopieRapide' }
    # (Le depot Git reste celui-ci : l'arbre d'essai n'en a pas ; le pair 1.5.2 en sort par git archive.)
    $env:HNH_ESSAIS_DEPOT = $ici
    & powershell.exe @a
    exit $LASTEXITCODE
}

# Regle 29 (13 dec. 2026) : les parties en cours. Un victory.exe lance par un essai (la commande "hardware" du
# diagnostic, ou un enfant d'un programme d'essai) n'est pas une partie ; une ligne de commande illisible compte.
function Test-VictoryDEssai($p) {
    $ligne = [string]$p.CommandLine
    if ($ligne -match '(?i)(^|[\s"])-{0,2}hardware([\s"]|$)') { return $true }
    $parent = $null
    try { $parent = Get-CimInstance Win32_Process -Filter ('ProcessId=' + [int]$p.ParentProcessId) -ErrorAction Stop } catch { }
    if (-not $parent) { return $false }
    $chemin = [string]$parent.ExecutablePath
    if (-not $chemin -or $chemin -ieq 'C:\GTA6-PC\HNH Launcher.exe') { return $false }
    return ($chemin -match '(?i)\\sortie\\|hnh-launcher-essai|\\journal\\atelier\\|\\HNH-essais' -or [string]$parent.Name -match '(?i)^(essai-160|essai-materiel)\.exe$')
}
function Get-Parties {
    $l = @()
    foreach ($p in @(Get-CimInstance Win32_Process -Filter "Name='victory.exe' OR Name='game_scarlett_master.exe' OR Name='vodka.exe' OR Name='larp.exe' OR Name='larp-coop.exe'" -ErrorAction SilentlyContinue)) {
        if ($p.Name -ieq 'victory.exe' -and (Test-VictoryDEssai $p)) { continue }
        $l += $p
    }
    return $l
}
$script:modePartie = $false
$script:marquePartie = ''
# Une fois par lancement de ce script : priorite Idle et coeurs econes (les programmes lances en heritent).
function Enter-ModePartie([string]$quoi, $parties) {
    if ($script:modePartie) { return }
    $script:modePartie = $true
    $noms = (@($parties | ForEach-Object { '{0} ({1})' -f $_.Name, $_.ProcessId }) -join ', ')
    $moi = [System.Diagnostics.Process]::GetCurrentProcess()
    $prio = ''
    try { $moi.PriorityClass = [System.Diagnostics.ProcessPriorityClass]::Idle; $prio = 'Idle' } catch { $prio = 'non posee (' + $_.Exception.Message + ')' }
    $coeurs = ''
    if ([Environment]::ProcessorCount -eq 32) {
        try { $moi.ProcessorAffinity = [IntPtr][Int64]4294901760; $coeurs = '16 a 31 (masque 0xFFFF0000)' } catch { $coeurs = 'non poses (' + $_.Exception.Message + ')' }
    } else { $coeurs = 'laisses (' + [Environment]::ProcessorCount + ' processeurs logiques ; le masque 0xFFFF0000 est celui du PC a 32)' }
    Note ('REGLE 29 : une partie tourne ({0}) au moment de {1} : les essais continuent ; priorite {2} ; coeurs {3} ; les programmes lances en heritent. Dossier d''essai : {4}' -f $noms, $quoi, $prio, $coeurs, $racineEssai)
    if ($racineEssai -notmatch '^[Dd]:') { Note '  ATTENTION : le dossier d''essai n''est pas sur D: (donne par -Dossier) ; les gros fichiers des etapes github et copie vont sur D: de toute facon.' }
    if (Test-Path -LiteralPath 'D:\') {
        try {
            $dm = 'D:\HNH-essais\en-cours'
            if (-not (Test-Path -LiteralPath $dm)) { New-Item -ItemType Directory -Path $dm -Force | Out-Null }
            $script:marquePartie = Join-Path $dm ('launcher-essais-' + $PID + '.txt')
            [System.IO.File]::WriteAllText($script:marquePartie, ('essais du launcher (essais.ps1, processus {0}) depuis {1:yyyy-MM-dd HH:mm:ss} ; etapes : {2} ; priorite Idle, coeurs 16 a 31 ; arbre : {3}' -f $PID, (Get-Date), ($Etapes -join ', '), $ici) + "`r`n", (New-Object System.Text.UTF8Encoding($false)))
        } catch { }
    }
}

$partieAuDepart = (@(Get-Parties).Count -gt 0)
if (-not $Dossier) {
    if ($partieAuDepart -and (Test-Path -LiteralPath 'D:\')) { $Dossier = "D:\HNH-essais\launcher-1.6.0-essais\hnh-launcher-essai-$PID" }
    else { $Dossier = Join-Path $ici "essai-tmp\hnh-launcher-essai-$PID" }
}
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

# (1.7.2) Le garde-fou (voir Get-LancementInterdit) : le lancement refuse fait un echec, et se note dans lancements.txt.
$refusGarde = Join-Path $racineEssai 'refus-garde.txt'
$script:refusVus = 0
# (Tout ce que lancent les essais, et ce que ces programmes lancent a leur tour, a le garde-fou du launcher.)
[Environment]::SetEnvironmentVariable('HNH_ESSAIS_EXE_INTERDITS', '1', 'Process')
[Environment]::SetEnvironmentVariable('HNH_ESSAIS_REFUS', $refusGarde, 'Process')
function Refuser-Lancement([string]$programme, [string]$arguments, [string]$raison) {
    Verif ('garde-fou : ' + (Split-Path -Leaf $programme) + ' n''est pas lance') $false $raison
    [System.IO.File]::AppendAllText($lancements, ('{0:o}|refuse|{1}|{2}|{3}' -f (Get-Date).ToUniversalTime(), $raison, $programme, $arguments) + "`r`n", $utf8)
}
function Get-TailleRefus { if (Test-Path -LiteralPath $refusGarde) { return (Get-Item -LiteralPath $refusGarde).Length }; return 0 }
# Ce que le launcher (ou son pont) a refuse de lancer depuis le dernier releve (HNH_ESSAIS_REFUS) : un echec par refus.
function Test-RefusLauncher {
    if ((Get-TailleRefus) -le $script:refusVus) { return }
    $octets = [System.IO.File]::ReadAllBytes($refusGarde)
    $neuf = [System.Text.Encoding]::UTF8.GetString($octets, [int]$script:refusVus, $octets.Length - [int]$script:refusVus)
    $script:refusVus = $octets.Length
    foreach ($l in @($neuf -split "`r?`n" | Where-Object { $_.Trim() })) { Verif 'garde-fou du launcher : un programme du jeu, de larp ou de VODKA n''a pas ete lance' $false $l }
}

# (1.7.2) La doublure de "victory.exe hardware" : un vrai programme, compile depuis src-essai\Materiel.cs par compiler.ps1
# (jamais un exe vide ou factice : Windows afficherait une boite bloquante).
function Test-Doublure {
    $raison = $null
    if (-not (Test-Path -LiteralPath (Join-Path $ici 'src-essai\Materiel.cs'))) { $raison = 'src-essai\Materiel.cs absent' }
    elseif (-not (Test-Path -LiteralPath $exeMateriel)) { $raison = 'pas compilee (etape compiler) : ' + $exeMateriel }
    else {
        $o = [System.IO.File]::ReadAllBytes($exeMateriel)
        if ($o.Length -lt 2048 -or $o.Length -gt 1048576) { $raison = 'taille anormale : ' + $o.Length + ' octets' }
        elseif ($o[0] -ne 0x4D -or $o[1] -ne 0x5A) { $raison = 'pas un programme Windows (pas d''en-tete MZ)' }
        else {
            $pe = [BitConverter]::ToInt32($o, 0x3C)
            if ($pe -lt 64 -or $pe + 4 -gt $o.Length -or $o[$pe] -ne 0x50 -or $o[$pe + 1] -ne 0x45 -or $o[$pe + 2] -ne 0 -or $o[$pe + 3] -ne 0) { $raison = 'pas un programme Windows (pas d''en-tete PE)' }
        }
    }
    Verif 'la doublure de "victory.exe hardware" est un vrai programme compile depuis src-essai\Materiel.cs' (-not $raison) $(if ($raison) { $raison } else { ('{0} octets, MZ et PE ; {1}' -f (Get-Item -LiteralPath $exeMateriel).Length, (Sha $exeMateriel).Substring(0, 16)) })
    return (-not $raison)
}

# (1.7.2) Sans argument, les etapes ne comprennent ni copie ni reel, ni aucune etape de $etapesExplicites : la valeur
# par defaut du parametre -Etapes lue dans ce script, puis ce script lance sans -Etapes avec -Lister (il dit ses etapes
# et s'arrete avant tout dossier ou lancement : aucun dossier d'essai n'apparait).
function Essai-EtapesParDefaut {
    Titre 'Etapes par defaut : seulement celles sans effet hors des dossiers d''essai (ni copie ni reel)'
    $tok = $null; $err = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, [ref]$tok, [ref]$err)
    $pe = @($ast.ParamBlock.Parameters | Where-Object { $_.Name.VariablePath.UserPath -eq 'Etapes' })
    $defaut = @()
    if ($pe.Count -eq 1 -and $pe[0].DefaultValue) { $defaut = @($pe[0].DefaultValue.SafeGetValue() | ForEach-Object { [string]$_ }) }
    $dansDefaut = @($defaut | Where-Object { $etapesExplicites -contains $_ })
    Verif ('la valeur par defaut de -Etapes (' + $defaut.Count + ' etapes) ne contient ni copie ni reel, ni vodka ni github') ($defaut.Count -gt 0 -and $dansDefaut.Count -eq 0 -and $defaut -notcontains 'copie' -and $defaut -notcontains 'reel') (($defaut -join ',') + $(if ($dansDefaut.Count) { ' ; EN TROP : ' + ($dansDefaut -join ',') } else { '' }))
    $tmp = Join-Path $ici 'essai-tmp'
    $avant = @(if (Test-Path -LiteralPath $tmp) { Get-ChildItem -LiteralPath $tmp -Directory | ForEach-Object { $_.Name } })
    $ps = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $r = Invoke-Natif $ps ('-NoProfile -ExecutionPolicy Bypass -File "' + $PSCommandPath + '" -Lister') 120
    $apres = @(if (Test-Path -LiteralPath $tmp) { Get-ChildItem -LiteralPath $tmp -Directory | ForEach-Object { $_.Name } })
    $neufs = @($apres | Where-Object { $avant -notcontains $_ })
    $m = [regex]::Match([string]$r.Sortie, 'ETAPES : ([a-z,]*) ; nommees : (\w+)')
    $liste = @(if ($m.Success) { $m.Groups[1].Value -split ',' | Where-Object { $_ } })
    $trop = @($liste | Where-Object { $etapesExplicites -contains $_ })
    Verif 'ce script lance sans -Etapes : ni copie ni reel, ni vodka ni github ; rien d''autre ne tourne (aucun dossier d''essai cree)' ($r.Code -eq 0 -and $m.Success -and $m.Groups[2].Value -eq 'False' -and $liste.Count -eq $defaut.Count -and $trop.Count -eq 0 -and $neufs.Count -eq 0) ('code {0} ; {1} ; dossiers neufs : {2}' -f $r.Code, $(if ($m.Success) { $m.Value } else { [string]$r.Sortie + ' ' + [string]$r.Erreurs }), $neufs.Count)
}

# (1.7.2) La preuve du garde-fou, a chaque passage : les refus attendus, sans rien lancer. Le seul vrai appel vise un
# programme qui n'existe pas (aucun fichier n'est cree) : meme un garde-fou casse ne pourrait rien lancer.
function Essai-Garde {
    Titre 'Garde-fou : aucun programme du jeu, de larp ou de VODKA n''est lance par les essais'
    $ps = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $refuses = @(
        @('C:\GTA6-PC\outil\victory.exe', 'hardware'),
        @('C:\GTA6-PC\outil\hnh-vodka\VODKA\vodka.exe', ''),
        @('D:\x\vodka-launcher.exe', ''), @('D:\x\VODKA-Setup.exe', ''), @('D:\x\larp.exe', ''), @('D:\x\LarpCity-1.3.1.exe', ''),
        @('D:\x\game_scarlett_master.exe', ''), @('D:\x\VODKA\autre.exe', ''), @('D:\x\larp-amd-main\outil.exe', ''),
        @($ps, '-NoProfile -File "C:\GTA6-PC\outil\hnh-vodka\VODKA\launch-banc.ps1"'),
        @($ps, '-NoProfile -File "C:\GTA6-PC\references-copie\banc-larp131\jouer.ps1" -Paquet vodka -Image 1440'),
        @($exe, '--essai "x" --exe-materiel "C:\GTA6-PC\outil\victory.exe"')
    )
    # (1.7.2, revue de 5262bd9) Apostrophes, noms sans .exe, tous les noms de victory, VODKA, larp et du jeu, toute la liste des regles.
    $cmdG = Join-Path $env:SystemRoot 'System32\cmd.exe'
    $banc = 'C:\GTA6-PC\references-copie\banc-larp131'
    $refuses += @(
        @('C:\GTA6-PC\outil\victory', 'hardware'), @('"C:\GTA6-PC\outil\victory"', 'hardware'), @('', '"C:\GTA6-PC\outil\victory" hardware'), @('', 'victory hardware'),
        @($ps, "-NoProfile -Command & 'C:\GTA6-PC\outil\victory.exe' hardware"),
        @($ps, "-NoProfile -Command Start-Process 'D:\x\VODKA\vodka' -ArgumentList run"),
        @($cmdG, '/d /c victory hardware'), @($cmdG, '/d /s /c "start /b LarpCity-1.3.1"'), @($ps, '-NoProfile vodka'),
        @($ps, "-NoProfile -Command Start-Process -FilePath larp-launcher"), @($cmdG, '/c "call game_scarlett_master"'),
        @('D:\x\larp-launcher.exe', ''), @('D:\x\VODKA.exe', ''), @('D:\x\VIctory.exe', ''), @('D:\x\larp-amd-4.5.1.exe', ''),
        @('D:\x\Larp City 1.3.1.exe', ''), @('D:\x\VODKA\Uninstall.exe', ''), @('D:\x\LarpCity-1.3.1-amd\Larp\bin\outil.exe', ''),
        @($cmdG, "/c 'D:\x\larp\bin\larp.exe' nvprofile"),
        @($cmdG, ('/c "' + $banc + '\lancer-tout.cmd"')), @($cmdG, ('/c "' + $banc + '\LANCER-LE-BANC.cmd"')),
        @($cmdG, ('/c ' + $banc + '\LANCER-SERIE-C1.cmd')), @($cmdG, ('/c "' + $banc + '\lancer-tout.cmd" -Simuler')),
        @($cmdG, '/c "C:\GTA6-PC\references-copie\series-x.cmd"'), @($cmdG, '/c D:\x\Larp\series-s.cmd'),
        @($cmdG, '/c "D:\x\2b-Optional-Defender-Exclusion-RunAsAdmin.bat"'), @($cmdG, ('/c "' + $banc + '\GTA 6.cmd"')),
        @($ps, '-NoProfile -File "D:\x\Larp\bin\launch.ps1"'), @($ps, "-File 'D:\x\Larp\bin\configure.ps1'"), @($cmdG, '/c D:\x\Larp\configure.cmd'),
        @($cmdG, '/c D:\x\Larp\update-from-old-folder.cmd'), @($ps, '-File D:\x\VODKA\scripts\get-runtimes.ps1'), @($cmdG, '/c C:\GTA6-PC\tools\Get-Trace.cmd'),
        @($ps, ('-NoProfile -File "' + $banc + '\lancer-suivant.ps1"')), @($cmdG, ('/c "' + $banc + '\jouer.cmd" vodka /simuler')),
        @($cmdG, ('/c "' + $banc + '\jouer.cmd" -Simuler & "' + $banc + '\jouer.cmd" vodka')),
        @('C:\GTA6-PC\HNH Launcher.exe', '--essai "x"')
    )
    # (1.8.0, revue de e20692b : quatre lignes passaient.) Et les noms du coop : son programme, son script, Play-Coop.cmd, son dossier.
    $refuses += @(
        @($cmdG, '/c @vodka'), @($cmdG, '/c ^vodka'), @($cmdG, '/c vodka.'), @($ps, "-Command ""& 'C:\x\VODKA\vodka'"""),
        @('D:\x\coop-4joueurs\bin\larp-coop.exe', 'run'), @($cmdG, '/c larp-coop run'), @($cmdG, '/c @larp-coop'),
        @($ps, '-NoProfile -ExecutionPolicy Bypass -File "D:\x\coop-4joueurs\scripts\launch-coop.ps1" -SeriesS'),
        @($cmdG, '/c "D:\x\coop-4joueurs\Play-Coop.cmd"'), @('D:\x\coop-4joueurs\bin\outil.exe', '')
    )
    if (Test-Path -LiteralPath (Join-Path $Modele 'outil\victory.exe')) {
        $refuses += , @($exe, ('--diagnostic "x.txt" --installation "{0}" --donnees "y"' -f $Modele))
        $refuses += , @($exe, ('--rapport "x" --installation "{0}" --donnees "y"' -f $Modele))
        $refuses += , @($exe, ("--diagnostic 'x.txt' --installation '{0}' --donnees 'y'" -f $Modele))
    }
    $permis = @(
        @($exe, ('--diagnostic "x.txt" --installation "{0}" --donnees "y" --exe-materiel "{1}"' -f $Modele, $exeMateriel)),
        @($exe, ('--essai-vodka "x" --modele "{0}"' -f $Modele)),
        @($ps, '-NoProfile -File "C:\GTA6-PC\references-copie\banc-larp131\jouer.ps1" -Paquet vodka -Image 1440 -Simuler'),
        @($exeMateriel, 'hardware'), @('py', '-3 -I x.py'), @('git', 'status'), @((Join-Path $sortie 'essai\essai-160.exe'), '--essai-github "x"'),
        @($ps, ("-NoProfile -File '" + $banc + "\jouer.ps1' -Paquet vodka -Image 1440 -Simuler")),
        @($ps, ('-NoProfile -File "' + $banc + '\lancer-suivant.ps1" -Simuler')),
        @($cmdG, ('/c "' + $banc + '\lancer-tout.cmd" /simuler')), @($cmdG, ('/c "' + $banc + '\LANCER-LE-BANC.cmd" /simuler')),
        @($cmdG, ('/c ' + $banc + '\LANCER-SERIE-C1.cmd /simuler')),
        @($exe, ('--apercus "x" --vodka --installation "D:\x\VODKA" --donnees "y" --exe-materiel "{0}"' -f $exeMateriel)),
        @('git', '--work-tree "D:\x\vodka" status'), @($ps, "-NoProfile -Command ""Write-Output 'le build vodka'"""),
        @($ps, '-NoProfile -ExecutionPolicy Bypass -File "D:\x\fin-longue\launch-banc-42.ps1"'),
        @($exe, '--installation=D:\x\larp --donnees "y"'),
        @($exe, '--essai-coop "x" --archives-coop "D:\x\coop-4joueurs-archives" --travail-lourd "D:\x\hnh-launcher-essai-coop-1"'),
        @((Join-Path $env:SystemRoot 'System32\notepad.exe'), '"D:\x\coop-4joueurs\CONTROLS.md"')
    )
    $faux = @()
    foreach ($c in $refuses) { if (-not (Get-LancementInterdit $c[0] $c[1])) { $faux += ('laisse passer : ' + $c[0] + ' ' + $c[1]) } }
    foreach ($c in $permis) { $r = Get-LancementInterdit $c[0] $c[1]; if ($r) { $faux += ('refuse a tort : ' + $c[0] + ' ' + $c[1] + ' (' + $r + ')') } }
    Verif ('les ' + $refuses.Count + ' lancements interdits sont reconnus (victory, VODKA, larp et le jeu sous tous leurs noms, avec ou sans .exe, entre guillemets ou apostrophes ; leurs dossiers ; launch-banc.ps1, launch.ps1, configure, get-runtimes, Get-*.cmd, series-*.cmd, GTA 6.cmd, le .bat de Defender ; le banc sans -Simuler ou /simuler ; le launcher installe ; le launcher sans doublure) ; les ' + $permis.Count + ' lancements des essais passent') ($faux.Count -eq 0) ($faux -join ' | ')
    # Un vrai appel de Start-Cache sur un victory.exe qui n'existe pas : refuse avant tout lancement, et l'essai echoue.
    $absent = Join-Path $racineEssai 'garde\victory.exe'
    $echecsAvant = $script:echecs
    $lignesAvant = $(if (Test-Path -LiteralPath $lancements) { @([System.IO.File]::ReadAllLines($lancements)).Count } else { 0 })
    Note '    (la ligne ECHEC qui suit est attendue : c''est le refus que cet essai provoque)'
    $code = Start-Cache $absent 'hardware' 10
    $echoue = ($script:echecs -eq $echecsAvant + 1)
    $script:echecs = $echecsAvant
    $trace = @([System.IO.File]::ReadAllLines($lancements) | Select-Object -Skip $lignesAvant)
    Verif 'Start-Cache refuse victory.exe avant de le lancer : code -997, l''essai echoue, lancements.txt dit "refuse", et rien n''est cree' ($code -eq -997 -and $echoue -and $trace.Count -eq 1 -and $trace[0] -match '\|refuse\|' -and -not (Test-Path -LiteralPath (Split-Path -Parent $absent))) ("code $code ; " + ($trace -join ' / '))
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
    return @(Get-CimInstance Win32_Process -Filter "Name='HNH Launcher.exe' OR Name='hnh-maj.exe' OR Name='essai-vidage.exe' OR Name='essai-materiel.exe' OR Name='essai-160.exe'" -ErrorAction SilentlyContinue |
        Where-Object { $_.ExecutablePath -and ($_.ExecutablePath.StartsWith($ici + '\', [StringComparison]::OrdinalIgnoreCase) -or $_.ExecutablePath.StartsWith($racineEssai + '\', [StringComparison]::OrdinalIgnoreCase)) })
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
    if ($script:marquePartie) { try { Remove-Item -LiteralPath $script:marquePartie -Force -ErrorAction Stop } catch { } }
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

# Regle 29 : une partie n'arrete plus les essais ; ils passent en priorite Idle sur les coeurs econes (Enter-ModePartie).
# (Les noms exacts, revue 55 point 2.2 : vodka-launcher, VODKA-Setup et les essais cargo larp_<crate>-<empreinte> des
# equipes ne sont pas le jeu ; un victory.exe des essais non plus : Get-Parties.)
function Test-Jeu { return (@(Get-Parties).Count -gt 0) }
function Assert-PasDeJeu([string]$quoi) {
    $parties = @(Get-Parties)
    if ($parties.Count -gt 0) { Enter-ModePartie $quoi $parties }
}

# Lance un programme sans fenetre (et sans lui passer les canaux de ce script), attend sa fin,
# rend son code de sortie (-999 : pas fini dans le delai, il est arrete).
function Start-Cache([string]$programme, [string]$arguments, [int]$delaiSecondes = 600, [hashtable]$environnement = $null) {
    Assert-PasDeJeu ('le lancement de ' + (Split-Path -Leaf $programme))
    $interdit = Get-LancementInterdit $programme $arguments
    if ($interdit) { Refuser-Lancement $programme $arguments $interdit; return -997 }
    $variables = @{ 'HNH_LAUNCHER_SANS_FENETRE' = '1'; 'TEMP' = $temp; 'TMP' = $temp; 'HNH_ESSAIS_EXE_INTERDITS' = '1'; 'HNH_ESSAIS_REFUS' = $refusGarde }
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
    Test-RefusLauncher
    return $code
}

# Lance un petit programme en mode console, sans fenetre, et rend son code et ce qu'il a ecrit.
function Invoke-Console([string]$programme, [string]$arguments, [int]$delaiSecondes = 60) {
    Assert-PasDeJeu ('le lancement de ' + (Split-Path -Leaf $programme))
    $interdit = Get-LancementInterdit $programme ''
    if ($interdit) { Refuser-Lancement $programme $arguments $interdit; return @{ Code = -997; Sortie = $interdit } }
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
    $nos = '^(HNH Launcher\.exe|hnh-maj\.exe|essai-vidage\.exe|essai-materiel\.exe|essai-160\.exe)'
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
    if ($code -eq 3) { Note '  compiler.ps1 refuse de compiler pendant une partie (son propre garde-fou, hors de ce script) : rien n''est compile.' }
    return $code
}

# ---------------------------------------------------------------------------------------------

function Etape-Compiler {
    Titre 'Compilation de la version 1.1.0'
    $code = Invoke-Compilation '1.1.0' '' '' -trace 'compilation.txt'
    if ($code -eq 3) {
        if (Test-Path -LiteralPath $exe) { Note ('  ATTENTION : les essais prennent le programme deja compile ({0:yyyy-MM-dd HH:mm}) ; a refaire apres la partie si le code a change depuis.' -f (Get-Item -LiteralPath $exe).LastWriteTime); return }
        Note 'Rien a essayer : aucun programme compile, et compiler.ps1 refuse de compiler pendant une partie.'
        Finir 3
    }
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
    # (1.7.2, incident du 14 dec.) Jamais outil\victory.exe : le repli avec un outil absent (rien n'est cree), puis la doublure.
    if (-not (Test-Doublure)) { return }
    $absent = Join-Path $d 'outil-absent\outil-absent.exe'
    $code = Start-Cache $exe ('--diagnostic "{0}" --installation "{1}" --donnees "{2}" --exe-materiel "{3}"' -f $f1, $Modele, $donnees, $absent) 300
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
    # (1.7.2, incident du 14 dec.) Le diagnostic du rapport passe par la doublure, jamais par outil\victory.exe.
    if (-not (Test-Doublure)) { return }
    $code = Start-Cache $exe ('--rapport "{0}" --installation "{1}" --donnees "{2}" --resultat "{3}" --exe-materiel "{4}"' -f $d, $Modele, (Join-Path $racineEssai 'diag\donnees'), (Join-Path $d 'resultat.txt'), $exeMateriel) 300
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
    if ($code -eq 3) { Note '  etape maj non faite : compiler.ps1 refuse de compiler pendant une partie'; return }
    Verif 'version 1.2.0 compilee' ($code -eq 0) "code $code"
    $code2 = Invoke-Compilation '1.3.0' (Join-Path $racineEssai 'v130') 'ESSAI_DEFECTUEUX' -sansEssais -trace 'compilation-1.3.0-defectueuse.txt'
    if ($code2 -eq 3) { Note '  etape maj non faite : compiler.ps1 refuse de compiler pendant une partie'; return }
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
    # (1.8.0 : les paquets de la 0.7.6 ; la liste des fichiers officiels de VODKA du launcher est celle de la 0.7.6, un paquet
    # d'une version d'avant n'est plus publiable. Sans eux, ceux d'avant, et les controles le disent.)
    $vodkaReel = $PaquetVodka
    if (-not (Test-Path -LiteralPath (Join-Path $vodkaReel 'VODKA\vodka.exe'))) { $vodkaReel = Join-Path $Modele 'outil\hnh-vodka' }
    if (Test-Path -LiteralPath (Join-Path $vodkaReel 'VODKA\vodka.exe')) { $arguments += ' --vodka-reel "' + $vodkaReel + '"' }
    # (Le paquet de VODKA tel que publie, que joue "GTA 6" : lu seulement, pour la publication des autres PC, D7.)
    $vodkaReference = $ReferenceVodka
    if (-not (Test-Path -LiteralPath (Join-Path $vodkaReference 'VODKA\vodka.exe'))) { $vodkaReference = Join-Path $Modele 'references-copie\vodka-0.6.3' }
    if (Test-Path -LiteralPath (Join-Path $vodkaReference 'VODKA\vodka.exe')) { $arguments += ' --vodka-reference "' + $vodkaReference + '"' }
    # (1.7.0, paragraphe 7 : "VODKA" fait depuis la release officielle extraite.)
    if (Test-Path -LiteralPath (Join-Path $VodkaOfficiel 'vodka.exe')) { $arguments += ' --vodka-officiel "' + $VodkaOfficiel + '"' }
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
function Etape-Coop {
    Titre 'Le coop a 4 joueurs, la carte graphique perdue, les journaux rassembles : "HNH Launcher.exe" --essai-coop (rien n''est lance)'
    $d = Join-Path $racineEssai 'coop'
    if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force }
    $arguments = '--essai-coop "{0}" --modele "{1}"' -f $d, $Modele
    # Les vraies archives (lues seulement) : une installation complete et la publication "avec archives", sur D:.
    $lourd = ''
    $reelles = ($ArchivesCoop -and (Test-Path -LiteralPath (Join-Path $ArchivesCoop 'larp-v1.2.4-windows-FULL.zip')) -and (Test-Path -LiteralPath (Join-Path $ArchivesCoop '4PlayersCoop-v1.1.0-Windows-x64.zip')) -and (Test-Path -LiteralPath (Join-Path $ArchivesCoop '4PlayersCoop-v1.1.0-Corresponding-Source.zip')))
    if ($reelles) {
        $lourd = Join-Path 'D:\HNH-essais' ('hnh-launcher-essai-coop-' + $PID)
        $arguments += ' --archives-coop "{0}" --travail-lourd "{1}"' -f $ArchivesCoop, $lourd
        if ($Garder) { $arguments += ' --garder' }
    } elseif ($ArchivesCoop) { Verif 'les archives du coop sont dans le dossier donne' $false $ArchivesCoop }
    else { Note '    (sans -ArchivesCoop : l''installation complete depuis les vraies archives et la publication "avec archives" ne sont pas essayees)' }
    $avant = Get-Instantane
    $code = Start-Cache $exe $arguments 1200
    $apres = Get-Instantane
    $f = Join-Path $d 'essai-coop-resultat.txt'
    $derniere = '(pas de fichier de resultat)'
    $complet = $false
    if (Test-Path -LiteralPath $f) {
        Copy-Item -LiteralPath $f -Destination (Join-Path $resultats 'essai-coop-resultat.txt') -Force
        $lignes = [System.IO.File]::ReadAllLines($f, [System.Text.Encoding]::UTF8)
        foreach ($l in $lignes) { if ($l -match 'ECHEC') { Note "    $l" } }
        $derniere = @($lignes | Where-Object { $_.Trim() })[-1]
        $complet = (@($lignes | Where-Object { $_ -match '^OK    install.* depuis les vraies archives' }).Count -eq 1)
    }
    Verif 'l''essai du coop passe' ($code -eq 0 -and $derniere -match '^BILAN : \d+ contr.le\(s\) bon\(s\), 0 en ') "code $code ; $derniere"
    if ($reelles) { Verif 'l''installation complete depuis les vraies archives a ete essayee' $complet $derniere }
    Verif-RienChange 'rien de change chez l''utilisateur pendant l''essai du coop' $avant $apres
    if ($lourd -and -not $Garder) { Verif 'le dossier de travail lourd (D:) est retire' (-not (Test-Path -LiteralPath $lourd)) $lourd }
}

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
        @('adresse-autre.txt', ('https://github.com/fr' + 'eres/hnh-build'), $utf8SansMarque, 1, 'trouve : un mot interdit a la place du compte (M1, revue de la 1.5.2)'),
        @('edition.txt', ('Windows 11 ' + $m3), $utf8SansMarque, 1, 'trouve : l''exception de l''edition de Windows ne vaut que pour Diagnostic.cs')
    )
    foreach ($t in $temoins) {
        $f = Join-Path $d $t[0]
        [System.IO.File]::WriteAllText($f, ($t[1] + "`r`n"), $t[2])
        # (M1 : seul le nom exact du compte est ignore ; celui des temoins.)
        $r = Invoke-Console 'py' ($base + ' --compte ' + $m1 + 'Compte --texte "' + $f + '"') 60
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
    # (1.5.3, decision I : "partage_auto": true dans les reglages de l'essai ; le launcher doit l'ignorer.)
    if (-not (Test-Path -LiteralPath $donnees)) { New-Item -ItemType Directory -Path $donnees -Force | Out-Null }
    $fr = Join-Path $donnees 'reglages.json'
    $jr = if (Test-Path -LiteralPath $fr) { [System.IO.File]::ReadAllText($fr) } else { '{}' }
    if ($jr -match '"partage_auto"\s*:\s*(true|false)') { $jr = $jr -replace '"partage_auto"\s*:\s*(true|false)', '"partage_auto": true' }
    elseif ($jr -match '^\s*\{\s*\}\s*$') { $jr = '{ "partage_auto": true }' }
    else { $jr = $jr -replace '^\s*\{', '{ "partage_auto": true,' }
    [System.IO.File]::WriteAllText($fr, $jr, (New-Object System.Text.UTF8Encoding($false)))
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
    # (1.5.3, decision I : partage_auto a true, aucun port en ecoute, aucune carte ni texte du partage.)
    $partage = [string]@($controle -split "`r?`n" | Where-Object { $_ -match '^Partage-1\.5\.3' })[0]
    Verif 'partage_auto a true dans les reglages : aucun partage lance, aucun port en ecoute, aucune carte ni texte du partage' ($partage -match '^Partage-1\.5\.3 : partage_auto=oui ; lance=non ; ports-ecoute=0 \(tcp 0, udp 0\) ; textes-partage=aucun$') $partage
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
        # (1.7.0) Si le banc lance "vodka" depuis un dossier hors de references-copie (installer-vodka071.ps1 : un chemin
        # entier), la copie le remet sur la copie de references-copie\vodka-0.6.3 : l'essai ne lit rien hors de son dossier.
        $copieJouer = Join-Path $c 'references-copie\banc-larp131\jouer.ps1'
        $texteJouer = [System.IO.File]::ReadAllText($copieJouer)
        $hermetique = [regex]::Replace($texteJouer, "(?m)^(\s*'vodka'\s*\{\s*\`$racine\s*=\s*)'[^']+'", '${1}Join-Path $copie ''vodka-0.6.3''')
        if ($hermetique -ne $texteJouer) { [System.IO.File]::WriteAllText($copieJouer, $hermetique, (New-Object System.Text.UTF8Encoding($false))) }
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
    Verif 'aucun fichier de outil\ ni victory-settings.txt n''a ete modifie pendant un lancement des essais' ($pendant -eq 0) $(if ($pendant -eq 0) { "{0} difference(s) avec l'etat du depart, toutes datees hors des lancements" -f $changes } else { "{0} difference(s) avec l'etat du depart, dont {1} datee(s) pendant un lancement des essais" -f $changes, $pendant })
    # (Une fois le launcher livre dans l'installation, ses propres dossiers peuvent s'y trouver :
    # ce controle ne vaut qu'avant. Chaque etape compare deja l'installation avant et apres.)
    if (Test-Path -LiteralPath (Join-Path $Modele 'HNH Launcher.exe')) { Note '    launcher deja livre dans l''installation : le controle "jamais ecrit" ne s''applique plus'; return }
    Verif 'le launcher n''a jamais ecrit dans le vrai profil ni dans la vraie installation' (-not (Test-Path -LiteralPath (Join-Path $vraiLocal 'HNH-Launcher')) -and -not (Test-Path -LiteralPath (Join-Path $Modele 'journal\launcher')) -and -not (Test-Path -LiteralPath (Join-Path $Modele 'journal\rapports')) -and -not (Test-Path -LiteralPath (Join-Path $Modele 'HNH Launcher.exe'))) 'ni %LOCALAPPDATA%\HNH-Launcher, ni journal\launcher, ni journal\rapports, ni HNH Launcher.exe dans l''installation'
}

# ---------------------------------------------------------------------------------------------
# La 1.6.0 (tache 107, T6) : le programme d'essai essai-160.exe, le pair 1.5.2, et les etapes github, copie, textes.

function Find-Csc {
    foreach ($edition in 'Community', 'Professional', 'Enterprise', 'BuildTools') {
        $c = "C:\Program Files\Microsoft Visual Studio\2022\$edition\MSBuild\Current\Bin\Roslyn\csc.exe"
        if (Test-Path -LiteralPath $c) { return $c }
    }
    return $null
}

# essai-160.exe d'un arbre : la reponse de compilation de son application (sortie\obj\HNH Launcher.rsp, ecrite par son
# compiler.ps1), avec ses src\*.cs, HNH_ESSAIS_160 et le point d'entree Hnh.Essais160.
function Build-Essai160([string]$arbre, [string]$sortieArbre) {
    $rspApp = Join-Path $sortieArbre 'obj\HNH Launcher.rsp'
    if (-not (Test-Path -LiteralPath $rspApp)) { Note "  pas de reponse de compilation ($rspApp) : commencer par l'etape compiler"; return $null }
    $csc = Find-Csc
    if (-not $csc) { Note '  compilateur csc.exe de Visual Studio 2022 introuvable'; return $null }
    $src = Join-Path $arbre 'src'
    $defs = New-Object System.Collections.Generic.List[string]
    $defs.Add('HNH_ESSAIS_160')
    if (Test-Path -LiteralPath (Join-Path $src 'DepotGitHub.cs')) { $defs.Add('HNH_AVEC_DEPOT_GITHUB') }
    if (Test-Path -LiteralPath (Join-Path $src 'TelechargementBuild.cs')) { $defs.Add('HNH_AVEC_TELECHARGEMENT_BUILD') }
    $partage = Lire (Join-Path $src 'Partage.cs')
    if ($partage -match 'class ServeurPartage') { $defs.Add('HNH_AVEC_PARTAGE') }
    if ($partage -match '"MORCEAU"') { $defs.Add('HNH_AVEC_MORCEAU') }
    $lignes = New-Object System.Collections.Generic.List[string]
    foreach ($l in [System.IO.File]::ReadAllLines($rspApp)) {
        $t = $l.Trim().Trim('"')
        if ($t -match '^/out:') { continue }
        if ($t -match '^/define:') { foreach ($x in ($t.Substring(8) -split '[;,]')) { if ($x) { $defs.Add($x) } }; continue }
        if ($t -match '(?i)\.cs$' -and $t -notmatch '(?i)\\obj\\') { continue }
        $lignes.Add($l)
    }
    $exeE = Join-Path $sortieArbre 'essai\essai-160.exe'
    $dossierE = Split-Path -Parent $exeE
    if (-not (Test-Path -LiteralPath $dossierE)) { New-Item -ItemType Directory -Path $dossierE -Force | Out-Null }
    $uniques = @($defs | Select-Object -Unique)
    $lignes.Add('"/out:' + $exeE + '"')
    $lignes.Add('/define:' + ($uniques -join ';'))
    $lignes.Add('/main:Hnh.Essais160')
    foreach ($f in @(Get-ChildItem -LiteralPath $src -Filter *.cs | Sort-Object Name)) { $lignes.Add('"' + $f.FullName + '"') }
    $rsp = Join-Path $sortieArbre 'obj\essai-160.rsp'
    [System.IO.File]::WriteAllLines($rsp, [string[]]$lignes.ToArray(), $utf8)
    $r = Invoke-Console $csc ('/noconfig "@' + $rsp + '"') 900
    foreach ($x in @(($r.Sortie -split "`r?`n") | Where-Object { $_ -match 'error CS' } | Select-Object -First 25)) { Note "    $x" }
    Note ('  essai-160.exe : {0} (code {1} ; {2})' -f $exeE, $r.Code, ($uniques -join ', '))
    if ($r.Code -ne 0 -or -not (Test-Path -LiteralPath $exeE)) { return $null }
    return $exeE
}

# Le pair 1.5.2 des essais de copie : essai-160.exe compile depuis le commit 0a2684d (la 1.5.2) avec les deux fichiers
# d'essai de cet arbre par-dessus ; garde dans D:\HNH-essais\launcher-1.6.0-essais (refait quand ces fichiers changent).
$commitPair = '0a2684d'
function Build-Pair152 {
    if (-not (Test-Path -LiteralPath 'D:\')) { return $null }
    $empreinte = (Sha (Join-Path $ici 'src\EssaisCopie.cs')).Substring(0, 8) + (Sha (Join-Path $ici 'src\EssaisGitHub.cs')).Substring(0, 8)
    $arbre = Join-Path 'D:\HNH-essais\launcher-1.6.0-essais' ('pair-152-' + $commitPair + '-' + $empreinte)
    $exePair = Join-Path $arbre 'sortie\essai\essai-160.exe'
    if (Test-Path -LiteralPath $exePair) { Note "  pair 1.5.2 deja compile : $exePair"; return $exePair }
    if (Test-Path -LiteralPath $arbre) { Remove-Item -LiteralPath $arbre -Recurse -Force }
    New-Item -ItemType Directory -Path $arbre -Force | Out-Null
    $tar = $arbre + '.tar'
    $depotGit = $ici
    if ($env:HNH_ESSAIS_DEPOT -and (Test-Path -LiteralPath $env:HNH_ESSAIS_DEPOT)) { $depotGit = $env:HNH_ESSAIS_DEPOT }
    $r = Invoke-Console 'git' ('-C "' + $depotGit + '" archive -o "' + $tar + '" ' + $commitPair) 300
    if ($r.Code -ne 0) { Note ('  pair 1.5.2 : git archive a echoue (' + $r.Sortie + ')'); return $null }
    $r = Invoke-Console 'tar.exe' ('-xf "' + $tar + '" -C "' + $arbre + '"') 300
    Remove-Item -LiteralPath $tar -Force
    if ($r.Code -ne 0) { Note ('  pair 1.5.2 : tar a echoue (' + $r.Sortie + ')'); return $null }
    foreach ($f in 'src\EssaisGitHub.cs', 'src\EssaisCopie.cs') { Copy-Item -LiteralPath (Join-Path $ici $f) -Destination (Join-Path $arbre $f) -Force }
    $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $arbre 'compiler.ps1'), '-Version', '1.5.2', '-SansEssais')
    $s = @(& powershell.exe @a | ForEach-Object { [string]$_ })
    $code = $LASTEXITCODE
    [System.IO.File]::WriteAllLines((Join-Path $resultats 'compilation-pair-152.txt'), [string[]]$s, $utf8)
    if ($code -ne 0) { Note "  pair 1.5.2 non compile (compiler.ps1 de $commitPair : code $code)"; return $null }
    return (Build-Essai160 $arbre (Join-Path $arbre 'sortie'))
}

# Le fichier de resultat d'essai-160.exe : copie dans .\resultats, ses titres, echecs et bilan dans le journal.
function Show-Resultat([string]$fichier, [string]$copie) {
    if (-not (Test-Path -LiteralPath $fichier)) { Note "  (pas de resultat : $fichier)"; return }
    Copy-Item -LiteralPath $fichier -Destination $copie -Force
    foreach ($l in [System.IO.File]::ReadAllLines($fichier)) { if ($l -match '^(ECHEC|== |BILAN|Moteur|Protocole)') { Note "    $l" } }
    Note "  resultat complet : $copie"
}

# Decision H (13 dec., 02h40) : le build se met a jour par GitHub seulement, jamais par le PC qui partage. Ce qui se
# voit dans le code de l'arbre essaye (les essais qui tournent sont dans essai-160.exe, partie H).
function Test-DecisionH {
    $src = Join-Path $ici 'src'
    $carte = @(); $partage = @(); $lanceur = @()
    foreach ($f in @(Get-ChildItem -LiteralPath $src -Filter '*.cs' | Where-Object { $_.Name -notmatch '^Essais' -and $_.Name -ne 'FauxGitHub.cs' })) {
        $n = 0
        foreach ($l in [System.IO.File]::ReadAllLines($f.FullName)) {
            $n++
            if ($l -match 'launcher "\s*\+\s*[\w\.]*LauncherVersion\s*\+\s*"\."') { $carte += ('{0}:{1}' -f $f.Name, $n) }
            if ($l -match 'new DepotPartage\(' -and $f.Name -ne 'InstallUnClic.cs' -and $f.Name -ne 'MajDepot.cs') { $partage += ('{0}:{1}' -f $f.Name, $n) }
            if ($l -match 'MajLanceur\.Lancer\(') { $lanceur += ('{0}:{1}' -f $f.Name, $n) }
        }
    }
    $t = 'aucune'
    if ($carte.Count) { $t = 'sans garde : ' + ($carte -join ', ') }
    Verif 'H : la carte du partage ne peut pas ecrire "launcher ." quand la version est vide' ($carte.Count -eq 0) $t
    $t = 'seulement InstallUnClic.cs (premiere installation, ecart temporaire a H2 jusqu''a la 1.6.1)'
    if ($partage.Count) { $t = $partage -join ', ' }
    Verif 'H : aucune mise a jour du build par le PC qui partage (new DepotPartage hors de la premiere installation)' ($partage.Count -eq 0) $t
    if ($lanceur.Count) { Note ('  H (a voir) : MajLanceur.Lancer, la mise a jour du launcher depuis la source enregistree (le PC qui partage compris), est encore appele : ' + ($lanceur -join ', ')) }
    # Decision I (13 dec., 02h55) : ce PC ne donne plus rien a un autre PC ; tout passe par GitHub ou par Internet.
    # (Integration 1.6.0 : la 1.5.3 garde le code du partage dans le launcher, endormi derriere l'interrupteur EntrePc :
    # PermisNormal = false, et PermisEssai n'est mis a vrai que dans les modes d'essai de Programme.cs. Un endroit qui
    # ouvrirait un port ou irait vers un autre PC n'est donc admis que si sa propre methode le garde, avant lui, par
    # "!EntrePc.Permis ... return/throw". Le retrait de ce code endormi est pour la 1.6.1.)
    $garde = '!EntrePc\.Permis\b[^;]*\)\s*(\{[^}]*)?\b(return|throw)\b'
    $membre = '^ {8}[^\s/\[\{\}#]'
    $ecoute = @(); $versPc = @(); $endormis = @(); $ouvre = @()
    foreach ($f in @(Get-ChildItem -LiteralPath $src -Filter '*.cs' | Where-Object { $_.Name -notmatch '^Essais' -and $_.Name -ne 'FauxGitHub.cs' })) {
        $lignes = [System.IO.File]::ReadAllLines($f.FullName)
        for ($i = 0; $i -lt $lignes.Count; $i++) {
            $l = $lignes[$i]
            if ($l -match '^\s*//') { continue }
            if ($l -match 'PermisEssai\s*=\s*true') { $ouvre += ('{0}:{1}' -f $f.Name, ($i + 1)) }
            $port = $l -match 'new TcpListener\(|new UdpClient\(|new HttpListener\(|\.Bind\(|\.Listen\('
            $pc = $l -match 'new SourceReseau\(|new DepotPartage\(|new ServeurPartage\('
            if (-not ($port -or $pc)) { continue }
            $ou = '{0}:{1}' -f $f.Name, ($i + 1)
            $garde_ok = $false
            for ($j = $i - 1; $j -ge 0; $j--) {
                if ($lignes[$j] -match '^\s*//') { continue }
                if ($lignes[$j] -match $garde) { $garde_ok = $true; break }
                if ($lignes[$j] -match $membre) { break }
            }
            if ($garde_ok) { $endormis += $ou; continue }
            if ($port) { $ecoute += $ou }
            if ($pc) { $versPc += $ou }
        }
    }
    $ep = Join-Path $src 'EntrePc.cs'
    $texteEp = ''
    if (Test-Path -LiteralPath $ep) { $texteEp = [System.IO.File]::ReadAllText($ep) }
    $ferme = ($texteEp -match 'const bool PermisNormal = false;' -and $texteEp -match 'Permis\s*\{\s*get\s*\{\s*return PermisNormal \|\| PermisEssai;')
    $ouvreAdmis = ($ouvre.Count -eq 0 -or ($ouvre.Count -eq 1 -and $ouvre[0] -match '^Programme\.cs:'))
    $t = 'EntrePc.cs absent'
    if ($texteEp) { $t = ('PermisNormal = false : {0} ; PermisEssai mis a vrai : {1}' -f $(if ($ferme) { 'oui' } else { 'NON' }), $(if ($ouvre.Count) { $ouvre -join ', ' } else { 'nulle part' })) }
    Verif 'I : l''interrupteur EntrePc est ferme dans le launcher (PermisNormal = false ; PermisEssai seulement dans les modes d''essai de Programme.cs)' ($ferme -and $ouvreAdmis) $t
    $t = 'aucun'
    if ($ecoute.Count) { $t = 'sans garde : ' + ($ecoute -join ', ') }
    Verif 'I : aucun port en ecoute atteignable dans le launcher (TcpListener, UdpClient, HttpListener, Bind, Listen hors du code endormi derriere EntrePc.Permis)' ($ecoute.Count -eq 0) $t
    $t = 'aucune'
    if ($versPc.Count) { $t = 'sans garde : ' + ($versPc -join ', ') }
    Verif 'I : aucune connexion atteignable vers un autre PC dans le launcher (SourceReseau, DepotPartage, ServeurPartage hors du code endormi derriere EntrePc.Permis)' ($versPc.Count -eq 0) $t
    if ($endormis.Count) { Note ('  I : code du partage endormi, garde par EntrePc.Permis dans sa methode (a retirer en 1.6.1) : ' + ($endormis -join ', ')) }
}

function Etape-GitHub {
    Titre 'Le build depuis GitHub (exigence 6.8), contre un faux GitHub sur 127.0.0.1 (essai-160.exe --essai-github)'
    Test-DecisionH
    $e160 = Build-Essai160 $ici $sortie
    if (-not $e160) { Verif 'programme d''essai essai-160.exe compile' $false; return }
    $d = Join-Path $racineEssai 'github'
    $a = '--essai-github "' + $d + '" --exe-launcher "' + $exe + '"'
    $pair = Build-Pair152
    if ($pair) { $a += ' --pair-152 "' + $pair + '"' }
    $code = Start-Cache $e160 $a 1800
    Show-Resultat (Join-Path $d 'essai-github-resultat.txt') (Join-Path $resultats 'essai-github-resultat.txt')
    $demandes = Join-Path $d 'faux-github-demandes.txt'
    if (Test-Path -LiteralPath $demandes) { Copy-Item -LiteralPath $demandes -Destination (Join-Path $resultats 'faux-github-demandes.txt') -Force }
    Verif 'essais du build depuis GitHub (faux GitHub, boucle locale)' ($code -eq 0) ('code {0} (le nombre de controles en echec ; -999 : delai depasse)' -f $code)
}

# Tache 119 : le vrai GitHub (depot public, lecture seule, sans compte ni jeton), avec la publication en ligne. Jamais dans
# la liste par defaut : seulement -Etapes reel. Le moteur : cet arbre compile en 1.6.0 ; l'ancienne publication : celle du
# PC qui publie (lue seulement, copiee sur D:) ; le PC d'essai sur D:, sans outil\gh.
function Etape-Reel {
    Titre 'Le vrai GitHub : mise a jour d''un PC en 1.5.x par le lien, puis par le moteur de la 1.6.0 (essai-160.exe --essai-github-reel)'
    if (-not (Test-Path -LiteralPath 'D:\')) { Note '  pas de disque D: : etape non faite'; return }
    $v160 = Join-Path $racineEssai 'v160'
    $code = Invoke-Compilation '1.6.0' $v160 '' -sansEssais -trace 'compilation-1.6.0.txt'
    if ($code -ne 0) { Verif 'cet arbre compile en 1.6.0' $false "code $code"; return }
    Note ('  cet arbre compile en 1.6.0 : ' + (Sha (Join-Path $v160 'HNH Launcher.exe')))
    $e160 = Build-Essai160 $ici $v160
    if (-not $e160) { Verif 'programme d''essai essai-160.exe compile' $false; return }
    $pair = Build-Pair152
    $d = 'D:\HNH-essais\github-reel-1.6.0\hnh-launcher-essai-reel'
    if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force }
    New-Item -ItemType Directory -Path $d -Force | Out-Null
    $a = '--essai-github-reel --dossier "' + $d + '" --anciennes "C:\GTA6-PC\maj-hnh\publications" --exe-160 "' + (Join-Path $v160 'HNH Launcher.exe') + '"'
    if ($pair) {
        $a += ' --pair-152 "' + $pair + '"'
        $exe152 = Join-Path (Split-Path (Split-Path (Split-Path $pair))) 'sortie\HNH Launcher.exe'
        if (Test-Path -LiteralPath $exe152) { $a += ' --exe-152 "' + $exe152 + '"' }
    }
    $code = Start-Cache $e160 $a 3600
    Show-Resultat (Join-Path $d 'essai-github-reel-resultat.txt') (Join-Path $resultats 'essai-github-reel-resultat.txt')
    Verif 'essai sur le vrai GitHub' ($code -eq 0) ('code {0} (le nombre de controles en echec ; -999 : delai depasse)' -f $code)
}

function Etape-Copie {
    Titre 'La copie du jeu par le reseau, en boucle locale (essai-160.exe --essai-copie-reseau)'
    if ((Lire (Join-Path $ici 'src\Partage.cs')) -notmatch 'class ServeurPartage') { Note '  decision I : plus de partage dans cet arbre (src\Partage.cs sans ServeurPartage) : etape sans objet'; return }
    # (1.7.0) Depuis la 1.5.3 le partage est coupe (EntrePc.Permis faux, Partage.cs : "le partage n'existe plus dans ce
    # launcher") : l'essai s'arreterait apres avoir fabrique 9,6 Go de donnees sur D:. Sans objet, comme apres la decision I.
    if ((Lire (Join-Path $ici 'src\Partage.cs')) -match 'le partage n.existe plus dans ce launcher') { Note '  1.5.3 : le partage est coupe dans ce launcher : etape sans objet (rien n''est fabrique sur D:)'; return }
    if (-not (Test-Path -LiteralPath 'D:\')) { Note '  pas de disque D: : etape non faite (regle 29 : jamais les gros fichiers d''essai sur C:)'; return }
    $e160 = Build-Essai160 $ici $sortie
    if (-not $e160) { Verif 'programme d''essai essai-160.exe compile' $false; return }
    $pair = Build-Pair152
    $d = Join-Path $racineEssai 'copie'
    $a = '--essai-copie-reseau "' + $d + '" --donnees-copie "' + $DonneesCopie + '"'
    if ($pair) { $a += ' --pair-152 "' + $pair + '"' }
    if ($CopieRapide) { $a += ' --rapide' }
    $code = Start-Cache $e160 $a 7200
    Show-Resultat (Join-Path $d 'essai-copie-resultat.txt') (Join-Path $resultats 'essai-copie-resultat.txt')
    Verif 'essais de la copie par le reseau (boucle locale, donnees au hasard sur D:)' ($code -eq 0) ('code {0} (le nombre de controles en echec ; -999 : delai depasse)' -f $code)
}

# Les touches d'un --json de textes-launcher.py.
function Read-Touches([string]$json) {
    $o = @{ Texte = 0; HorsZone = 0; Incoherence = 0; Exception = 0; Textes = @() }
    if (-not (Test-Path -LiteralPath $json)) { $o.Texte = -1; return $o }
    $j = (Lire $json) | ConvertFrom-Json
    foreach ($res in @($j.resultats)) {
        $o.HorsZone += @($res.hors_zone).Count
        $o.Incoherence += @($res.incoherences).Count
        foreach ($t in @($res.touches)) {
            if ([string]$t.classe -eq 'TEXTE') { $o.Texte++; $o.Textes += [string]$t.texte }
            elseif ([string]$t.classe -eq 'EXCEPTION') { $o.Exception++ }
        }
    }
    return $o
}

function Etape-Textes {
    Titre 'Les textes du programme compile (tools\textes-launcher.py) : aucun mot interdit ; aucun "depot prive" dit comme un fait'
    $outil = Join-Path $Modele 'tools\textes-launcher.py'
    if (-not (Test-Path -LiteralPath $outil)) { Verif 'tools\textes-launcher.py present' $false $outil; return }
    # (Le motif des noms, ecrit de facon a ne pas se trouver lui-meme ; \u00e8 et \u00e9 : ce script reste en ASCII.)
    $motifNoms = '(?i)l[u]cas|fr[e\u00e8\u00e9]res?\b|famill[e]'
    $j1 = Join-Path $resultats 'textes-noms.json'
    $t1 = Join-Path $resultats 'textes-noms.txt'
    $r1 = Invoke-Console 'py' ('-3 -I -B -X utf8 "' + $outil + '" "' + $exe + '" --motif "' + $motifNoms + '" --json "' + $j1 + '" --sortie "' + $t1 + '"') 900
    $c1 = Read-Touches $j1
    Verif 'aucun mot interdit (le motif des noms de tools\textes-launcher.py) dans les textes du programme' ($r1.Code -eq 0 -and $c1.Texte -eq 0 -and $c1.HorsZone -eq 0 -and $c1.Incoherence -eq 0) ('code {0} ; {1} texte(s), {2} hors zone, {3} incoherence(s) ; {4} exception(s) admise(s) (le compte dans l''adresse GitHub, l''edition de Windows) ; rapport : {5}' -f $r1.Code, $c1.Texte, $c1.HorsZone, $c1.Incoherence, $c1.Exception, $t1)
    foreach ($x in $c1.Textes) { Note "      a lire : $x" }
    # "prive" : le motif par defaut de l'outil (il le contient), puis le tri : un depot prive dit comme un fait, ou
    # au conditionnel (si, quand, redevient...), ou un autre emploi du mot.
    $j2 = Join-Path $resultats 'textes-prive.json'
    $t2 = Join-Path $resultats 'textes-prive.txt'
    $r2 = Invoke-Console 'py' ('-3 -I -B -X utf8 "' + $outil + '" "' + $exe + '" --json "' + $j2 + '" --sortie "' + $t2 + '"') 900
    $c2 = Read-Touches $j2
    $faits = @()
    $conditions = @()
    $autres = @()
    foreach ($x in $c2.Textes) {
        if ($x -notmatch '(?i)priv') { continue }
        $depot = ($x -match '(?i)d[e\u00e9]p[o\u00f4]t[^.\u00bb]{0,40}priv|priv[e\u00e9]e?s?[^.]{0,12}(hnh-build|d[e\u00e9]p[o\u00f4]t)')
        $condition = ($x -match '(?i)(^|\W)(si|s''il|s\u2019il|quand|lorsque|redevient|devient)\W|public ou priv|\(essai\)')
        if (-not $depot) { $autres += $x } elseif ($condition) { $conditions += $x } else { $faits += $x }
    }
    Verif 'aucun "depot prive" affiche comme un fait' ($c2.Texte -ge 0 -and $faits.Count -eq 0) ('{0} fait(s) ; {1} au conditionnel ; {2} autre(s) emploi(s) de "prive" ; code {3} ; rapport : {4}' -f $faits.Count, $conditions.Count, $autres.Count, $r2.Code, $t2)
    foreach ($x in $faits) { Note "      FAIT : $x" }
    foreach ($x in $conditions) { Note "      condition : $x" }
    foreach ($x in $autres) { Note "      autre : $x" }
}

# ---------------------------------------------------------------------------------------------

Note ''
Note ('##### Essais de HNH Launcher, le {0:yyyy-MM-dd} a {0:HH:mm:ss} ; etapes : {1} ; dossier : {2}' -f (Get-Date), ($Etapes -join ', '), $racineEssai)
Assert-PasDeJeu 'le debut des essais'
Essai-Garde
Essai-EtapesParDefaut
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
            'coop' { Etape-Coop }
            'noms' { Etape-Noms }
            'apercus' { Etape-Apercus }
            'vodka' { Etape-Vodka }
            'github' { Etape-GitHub }
            'copie' { Etape-Copie }
            'textes' { Etape-Textes }
            'controle' { Etape-Controle }
            'reel' { Etape-Reel }
        }
    } catch {
        Verif "etape $e" $false ("erreur du script : " + $_.Exception.Message + ' (' + $_.InvocationInfo.ScriptLineNumber + ')')
    }
}
Test-RefusLauncher
$code = 0
if ($script:echecs -gt 0) { $code = 1 }
Finir $code
