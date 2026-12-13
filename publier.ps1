# Publie HNH Launcher. Ecrit par Claude pour HNH le 12 dec. 2026. ASCII uniquement.
#
# Deux sorties, separees (decisions D6, D7 et D8 du chef de projet, 12 dec. 2026) :
#  1. GitHub : seulement "HNH Launcher.exe" (icone neutre) dans une release, et le code du launcher dans
#     un commit "instantane" par version (D8) : l'arbre audite de la version, rien de l'historique local. Son
#     parent est le dernier commit de GitHub (le README, puis l'instantane precedent) : jamais de poussee forcee.
#     Le paquet de jeu (VODKA, runtimes) ne va jamais sur GitHub.
#  2. Les autres PC (-AutresPC) : la publication signee (cle HNH-Publication de Windows) du launcher et du paquet que
#     joue "GTA 6" sur le PC principal (D7 : references-copie\vodka-0.6.3, sans data, cache, logs ni reglages, avec les
#     licences des runtimes), rangee dans <Racine>\maj-hnh\publications : seul le partage du launcher de ce PC la donne
#     (PUBLICATION, CONTENU), a la maison ou par Radmin VPN, avec le code.
# L'audit (C:\GTA6-PC\tools\audit-depot.py) passe sur l'instantane et sur chaque fichier de la release : s'il
# renvoie autre chose que 0, rien n'est ecrit sur GitHub. Ses ATTENTION sont lues par la revue et le controle
# qualite avant la publication.
# Les mots interdits (1.5.2, tache 95 du 13 dec. 2026) : controle-noms.py, a cote de ce script, relit l'instantane
# (avec son historique quand son parent est le main de GitHub), l'exe, les notes et la publication pour les autres
# PC avant sa copie : un seul mot trouve, et rien n'est ecrit sur GitHub ni copie dans maj-hnh\publications.
#
# 1.5.1 (revue A du 12 dec. 2026 : B1, B2, m1) :
#  - B1 : git et gh sont lances par Lancer : leurs lignes sur stderr (git y ecrit "From ..." et "To ..." meme
#    quand il reussit) n'arretent plus le script sous Windows PowerShell 5.1 ; le resultat se lit dans le code de
#    sortie de chaque appel ;
#  - B2 : GH_CONFIG_DIR (outil\gh\config, la connexion GitHub de ce PC) et GIT_TERMINAL_PROMPT=0 sont poses avant le
#    premier appel vers GitHub ; git recoit les identifiants de gh par "-c credential.helper=" puis
#    "gh auth git-credential" (rien n'est ecrit dans la configuration de git, ni globale ni du depot) ; ils sont
#    verifies avant tout envoi (git credential fill, sans reseau ; la reponse reste en memoire, jamais affichee ni
#    ecrite) ; sans le dernier commit de GitHub (fetch rate), rien n'est fait : jamais d'instantane orphelin ;
#  - reprise : relancee apres un arret, la publication reprend ou elle en etait : main (jamais un second commit
#    pour la meme version), puis le tag, puis la release, puis refs/hnh/publie ; une version deja sur GitHub avec
#    un autre contenu, ou un tag qui designe autre chose, est refusee ; jamais de poussee forcee ;
#  - m1 : l'exe est compile hors de sortie\ (que essais.ps1 recompile en 1.1.0), copie dans le dossier du
#    rapport, et seule cette copie auditee sert ensuite ; son SHA-256 est reverifie juste avant chaque usage
#    (publication pour les autres PC, envoi de la release).
#
#   -Version 1.5.1     version du launcher (compiler.ps1 -Version)
#   -Simuler           dit seulement ce qu'il ferait : aucune ecriture ; avec -GitHub, une seule lecture sur le
#                      reseau, sans identifiants : git ls-remote de main (le parent qu'aurait l'instantane)
#   -AutresPC          fait aussi la publication pour les autres PC (dans -Racine, C:\GTA6-PC par defaut)
#   -GitHub            pousse l'instantane, le tag v<version> et cree la release (feu vert du chef de projet)
#   -Paquet, -Licences, -Racine, -Depot, -Rapports : voir param() ; -Depot vient par defaut de
#                      outil\gh\connexion-faite.txt (ligne "depot :")
#   -UrlEssai file:///<depot nu>   ESSAIS SEULEMENT (essai-publier.ps1) : un depot local a la place de GitHub,
#                      avec -Gh (un faux gh, jamais le vrai) et -GhConfig (un dossier d'essai) ; sans -AutresPC
# Sans -GitHub : compile, fait l'instantane (ref locale refs/hnh/instantane/v<version>) et les audits, rien ne sort.
# Pour reprendre une publication arretee : la meme commande (sans -AutresPC si la publication pour les autres PC est
# faite : publier.txt le dit).
# Refuse si un jeu ou le banc tourne. Codes de sortie : 0 fait (ou simule, ou deja publie), 1 erreur ou refus.
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [switch]$Simuler,
    [switch]$AutresPC,
    [switch]$GitHub,
    [string]$Paquet = 'C:\GTA6-PC\references-copie\vodka-0.6.3',
    [string]$Licences = 'C:\GTA6-PC\outil\hnh-vodka\VODKA',
    [string]$Racine = 'C:\GTA6-PC',
    [string]$Depot = '',
    [string]$Rapports = 'C:\GTA6-PC\journal\atelier\launcher\publications',
    [string]$UrlEssai = '',
    [string]$Gh = 'C:\GTA6-PC\outil\gh\bin\gh.exe',
    [string]$GhConfig = 'C:\GTA6-PC\outil\gh\config'
)
$ErrorActionPreference = 'Stop'
$ici = $PSScriptRoot
$audit = 'C:\GTA6-PC\tools\audit-depot.py'
$controleNoms = Join-Path $ici 'controle-noms.py'
$vraiGh = 'C:\GTA6-PC\outil\gh\bin\gh.exe'
$vraiGhConfig = 'C:\GTA6-PC\outil\gh\config'
$vraisRapports = 'C:\GTA6-PC\journal\atelier\launcher\publications'
$readmeDepot = 'C:\GTA6-PC\outil\gh\README-depot.md'
$coAuteur = 'Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>'
$script:journal = ''
$script:reprise = ''
$script:Sortie = @()
$script:Erreurs = @()

# Un jeton ne s'ecrit jamais, ni a l'ecran ni dans le journal : les formes des jetons de GitHub et "password=".
function Masquer([string]$t) {
    if (-not $t) { return '' }
    $t = $t -replace '(gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,})', '<jeton masque>'
    return ($t -replace '(?i)(password=).+$', '$1<masque>')
}
function Dire([string]$t) { Write-Host (Masquer $t) }
function Noter([string]$t) {
    $t = Masquer $t
    Write-Host $t
    if ($script:journal) { Add-Content -LiteralPath $script:journal -Value $t -Encoding UTF8 }
}
function Arreter([string]$t) {
    Noter ('ARRET : ' + $t)
    if ($script:reprise) { Noter ('Pour reprendre : ' + $script:reprise) }
    exit 1
}

# Lance un programme et rend son code de sortie (B1). Sous Windows PowerShell 5.1, avec ErrorActionPreference
# = 'Stop', la premiere ligne qu'un programme ecrit sur stderr devient une erreur qui arrete le script, meme
# quand il reussit. Ici, le temps de l'appel : 'Continue', et le resultat se lit dans le code de sortie. Ses
# lignes vont a l'ecran (sauf -Muet), masquees ; $script:Sortie garde stdout, $script:Erreurs garde stderr.
function Lancer {
    param([Parameter(Mandatory = $true)][string]$Programme, [string[]]$Arguments = @(), [switch]$Muet)
    $ErrorActionPreference = 'Continue'
    $out = New-Object System.Collections.Generic.List[string]
    $err = New-Object System.Collections.Generic.List[string]
    $global:LASTEXITCODE = 9999      # (un programme qui ne s'est pas lance ne passe jamais pour reussi)
    & $Programme @Arguments 2>&1 | ForEach-Object {
        if ($_ -is [System.Management.Automation.ErrorRecord]) { $t = [string]$_.Exception.Message; $err.Add($t) } else { $t = [string]$_; $out.Add($t) }
        if (-not $Muet) { Write-Host ('   ' + (Masquer $t)) }
    }
    $code = $LASTEXITCODE
    $script:Sortie = $out.ToArray()
    $script:Erreurs = $err.ToArray()
    return $code
}

# git en local (sans reseau) : sa sortie, ou une erreur qui arrete tout.
function Git-Sortie {
    $c = Lancer 'git' (@('-C', $ici) + $args) -Muet
    if ($c -ne 0) {
        $e = @($script:Erreurs | ForEach-Object { Masquer $_ })
        throw ('git ' + ($args -join ' ') + ' : code ' + $c + $(if ($e.Count) { ' : ' + ($e -join ' | ') } else { '' }))
    }
    return $script:Sortie
}

# git vers GitHub (ou le depot d'essai) : avec les identifiants de gh, sans question dans la console (B2).
function Git-Reseau { return (Lancer 'git' (@('-C', $ici) + $script:aideGit + $args)) }

# Les identifiants de gh arrivent-ils a git ? (B2) "git credential fill" passe par la meme aide que fetch et
# push, sans reseau. La reponse (le jeton) reste dans cette fonction : ni affichee, ni ecrite ; seul le nom du
# compte en sort. Rend ce nom, ou '' sans identifiants ; $script:ErreursCompte garde ce que git a dit sur
# stderr, masque (jamais le jeton : il n'arrive que sur stdout).
# (P1, revue 68 : dans une console en page 65001, PowerShell 5.1 ecrit l'entree de git en UTF-8 AVEC la marque
# EF BB BF ; git lit alors "<U+FEFF>protocol" et refuse : "missing protocol field". Le temps de l'appel, l'entree
# est en UTF-8 sans marque ; l'ancienne est remise apres, quoi qu'il arrive.)
function Lire-Compte {
    $ErrorActionPreference = 'Continue'
    $aide = $script:aideGit
    $script:ErreursCompte = @()
    $r = New-Object System.Collections.Generic.List[string]
    $err = New-Object System.Collections.Generic.List[string]
    $global:LASTEXITCODE = 9999
    $code = 9999
    $avantEnc = [Console]::InputEncoding
    try { [Console]::InputEncoding = New-Object System.Text.UTF8Encoding($false) } catch { }
    try {
        "protocol=https`nhost=github.com`n" | & git -C $ici @aide credential fill 2>&1 | ForEach-Object {
            if ($_ -is [System.Management.Automation.ErrorRecord]) { $err.Add([string]$_.Exception.Message) } else { $r.Add([string]$_) }
        }
        $code = $LASTEXITCODE
    } finally { try { [Console]::InputEncoding = $avantEnc } catch { } }
    $script:ErreursCompte = @($err | Where-Object { $_ -and $_.Trim() } | ForEach-Object { Masquer $_.Trim() })
    $compte = ''
    $jeton = $false
    foreach ($l in $r) {
        $s = [string]$l
        if ($s -match '^password=.') { $jeton = $true }
        elseif ($s -match '^username=(.+)$') { $compte = $Matches[1].Trim() }
    }
    $r = $null
    if ($code -ne 0 -or -not $jeton) { return '' }
    if (-not $compte) { $compte = '(sans nom)' }
    return $compte
}

# Les mots interdits (tache 95) : controle-noms.py. Rend son code (0 rien trouve, 1 un mot trouve, 2 erreur) ; les
# lignes TROUVE et ERREUR vont a l'ecran, et $script:VerdictNoms garde la ligne VERDICT.
function Controle-Noms([string[]]$quoi) {
    $c = Lancer 'py' (@('-3', '-I', '-X', 'utf8', '-B', $controleNoms) + $quoi) -Muet
    foreach ($l in @($script:Sortie)) { if ([string]$l -like 'TROUVE*' -or [string]$l -like 'ERREUR*') { Dire ('   ' + $l) } }
    $script:VerdictNoms = [string](@($script:Sortie | Where-Object { [string]$_ -like 'VERDICT*' }) | Select-Object -Last 1)
    if (-not $script:VerdictNoms) { $script:VerdictNoms = 'pas de verdict (code ' + $c + ')' + $(if (@($script:Erreurs).Count) { ' : ' + ((@($script:Erreurs) | Select-Object -First 2) -join ' | ') } else { '' }) }
    return $c
}

# La publication pour les autres PC (etape 5) : son nom, la precedente et la commande du launcher. Le meme calcul pour
# la simulation et pour la vraie (controle qualite du 12 dec. 2026, point 6 : le plan montre --exe-launcher et --jeu
# comme la vraie commande). Lit seulement : -Racine\maj-hnh\publications et -Racine\jeu\MicrosoftGame.Config.
function Plan-AutresPC([string]$exeArg, [string]$tempArg, [string]$resultatArg) {
    $pubs = Join-Path $Racine 'maj-hnh\publications'
    $jour = Get-Date -Format 'yyyy.MM.dd'
    $existants = @()
    if (Test-Path -LiteralPath $pubs) { $existants = @(Get-ChildItem -LiteralPath $pubs -Directory | Where-Object { $_.Name -match '^HNH-\d{4}\.\d{2}\.\d{2}\.\d+$' } | ForEach-Object { $_.Name }) }
    $n = 1 + (@($existants | Where-Object { $_ -like "HNH-$jour.*" } | ForEach-Object { [int]($_.Split('.')[-1]) }) + 0 | Measure-Object -Maximum).Maximum
    $nom = "HNH-$jour.$n"
    $precedente = @($existants | Sort-Object { [version](($_ -replace '^HNH-', '') -replace '\.0+(\d)', '.$1') }) | Select-Object -Last 1
    $a = @('--preparer-setup', $tempArg, '--vodka', $Paquet, '--version', $nom, '--cle-windows', '--sans-zip', '--exe-launcher', $exeArg, '--licences', $Licences, '--resultat', $resultatArg)
    if ($precedente) { $a += @('--precedente', $precedente) }
    $jeu = Join-Path $Racine 'jeu'
    if (Test-Path -LiteralPath (Join-Path $jeu 'MicrosoftGame.Config')) { $a += @('--jeu', $jeu) }
    return [pscustomobject]@{ Arguments = $a; Nom = $nom; Precedente = $precedente; Publications = $pubs }
}

# Une erreur imprevue (git local, fichier) s'arrete comme les autres : dans le journal, avec la facon de reprendre.
trap { Arreter ('erreur : ' + $_.Exception.Message) }

if ($Version -notmatch '^\d+\.\d+\.\d+$') { Arreter "version illisible : $Version (attendu : 1.5.1)" }
$essai = $UrlEssai -ne ''
if ($Depot -eq '' -and -not $essai) {
    $cf = 'C:\GTA6-PC\outil\gh\connexion-faite.txt'
    if (Test-Path -LiteralPath $cf) {
        $l = Get-Content -LiteralPath $cf | Where-Object { $_ -match '^depot\s*:\s*([A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+)' } | Select-Object -First 1
        if ($l -and $l -match '^depot\s*:\s*([A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+)') { $Depot = $Matches[1] }
    }
}
if ($GitHub -and $Depot -eq '') { Arreter 'le depot GitHub est inconnu (-Depot proprietaire/nom)' }
$ghPlein = [IO.Path]::GetFullPath($Gh)
$ghConfigPlein = [IO.Path]::GetFullPath($GhConfig).TrimEnd('\')
if ($essai) {
    # (Essais seulement : jamais le vrai gh, jamais la vraie connexion, jamais la publication pour les autres PC.)
    if ($UrlEssai -notmatch '^file:///') { Arreter "-UrlEssai n'accepte qu'un depot local (file:///...) : $UrlEssai" }
    if (-not $GitHub) { Arreter '-UrlEssai va avec -GitHub' }
    if ($ghPlein -ieq $vraiGh -or (Split-Path -Leaf $ghPlein) -ieq 'gh.exe') { Arreter "avec -UrlEssai, -Gh doit etre un faux gh d'essai, jamais le vrai : $Gh" }
    if ($ghConfigPlein -ieq $vraiGhConfig) { Arreter "avec -UrlEssai, -GhConfig doit etre un dossier d'essai : $GhConfig" }
    if ($AutresPC) { Arreter "-UrlEssai ne fait pas la publication pour les autres PC : sans -AutresPC" }
    if ([IO.Path]::GetFullPath($Rapports).TrimEnd('\') -ieq $vraisRapports) { Arreter "avec -UrlEssai, -Rapports doit etre un dossier d'essai" }
    $url = $UrlEssai
} else {
    if ($ghPlein -ine $vraiGh -or $ghConfigPlein -ine $vraiGhConfig) { Arreter '-Gh et -GhConfig ne servent qu''aux essais (avec -UrlEssai)' }
    $url = 'https://github.com/' + $Depot + '.git'
}

# 0. Ni jeu ni banc : les programmes du jeu par leur nom exact, le banc par la ligne de commande d'un
# PowerShell ou d'un cmd (une simulation, -Simuler ou /simuler, ne lance rien : elle ne compte pas ; revue B, 2.2).
$p = @(Get-CimInstance Win32_Process | Where-Object {
        $_.Name -match '^(vodka|victory|larp|larpcity|game_scarlett_master)\.exe$' -or
        ($_.Name -match '^(powershell|pwsh|cmd)\.exe$' -and $_.CommandLine -match 'lancer-suivant|lancer-tout|LANCER-LE-BANC|jouer\.ps1' -and $_.CommandLine -notmatch '[-/]simuler')
    })
if ($p.Count -gt 0) {
    $qui = ($p | ForEach-Object { $_.Name }) -join ', '
    if ($Simuler) { Dire ('ATTENTION : un jeu ou le banc tourne (' + $qui + ') : la vraie publication attendrait') } else { Arreter ('un jeu ou le banc tourne (' + $qui + ') : rien n est fait pendant une partie') }
}

# Le code publie est celui du dernier commit : aucun changement en cours dans les fichiers suivis.
$sale = Git-Sortie status --porcelain --untracked-files=no
if ($sale) { if ($Simuler) { Dire ('ATTENTION : des fichiers suivis ont des changements hors commit (' + (@($sale).Count) + ') : la vraie publication refusera') } else { Arreter 'des fichiers suivis ont des changements hors commit : committer d abord' } }
$head = (Git-Sortie rev-parse HEAD).Trim()
$branche = (Git-Sortie rev-parse --abbrev-ref HEAD).Trim()
Dire ("HNH Launcher $Version, depuis $branche ($($head.Substring(0, 12)))" + $(if ($Simuler) { ' : SIMULATION' } elseif ($essai) { ' : ESSAI vers ' + $url } else { '' }))

$fichiersArbre = @(Git-Sortie ls-tree -r --name-only HEAD)
$ajouteReadme = -not ($fichiersArbre -contains 'README.md') -and (Test-Path -LiteralPath $readmeDepot)
foreach ($pre in @(@($audit, 'audit du depot (tools\audit-depot.py)'), @($controleNoms, 'controle des mots interdits (controle-noms.py)'), @((Join-Path $ici 'compiler.ps1'), 'compiler.ps1'), @((Join-Path $ici 'ressources\notes-release.md'), 'notes de la release'))) {
    if (-not (Test-Path -LiteralPath $pre[0])) { Arreter ('manque ' + $pre[1] + ' : ' + $pre[0]) }
}
if ($GitHub -and -not (Test-Path -LiteralPath $Gh)) { Arreter "manque gh : $Gh" }

if ($Simuler) {
    $parent = ''
    foreach ($r in @('refs/hnh/publie', 'refs/hnh/github-main')) {
        if ((Lancer 'git' @('-C', $ici, 'rev-parse', '--verify', '--quiet', $r) -Muet) -eq 0 -and $script:Sortie) { $parent = ([string]$script:Sortie[0]).Trim(); break }
    }
    $parentTexte = $(if ($parent) { $parent.Substring(0, 12) } else { 'aucun (commit orphelin)' }) + ' (provisoire : avec -GitHub, le dernier commit de GitHub)'
    if ($GitHub) {
        # (1.5.2 : une seule lecture sur le reseau, sans identifiants ni question : le commit de main sur GitHub, le
        # parent qu'aurait l'instantane. Rien n'est ecrit, pas meme refs/hnh/github-main ; sans reponse, le parent
        # reste celui des refs locales et la simulation le dit.)
        $env:GIT_TERMINAL_PROMPT = '0'
        $env:GCM_INTERACTIVE = 'never'
        foreach ($v in 'GIT_ASKPASS', 'SSH_ASKPASS') { Remove-Item -LiteralPath ('Env:' + $v) -ErrorAction SilentlyContinue }
        $c = Lancer 'git' @('-C', $ici, '-c', 'credential.helper=', '-c', 'core.askPass=', 'ls-remote', '--heads', $url, 'main') -Muet
        $main = [string](@($script:Sortie | Where-Object { [string]$_ -match '^[0-9a-f]{40}\s+refs/heads/main$' }) | Select-Object -First 1)
        if ($c -eq 0 -and $main) { $parent = $main.Substring(0, 40); $parentTexte = $parent.Substring(0, 12) + ' (main de GitHub, lu sans identifiants par git ls-remote)' }
        elseif ($c -eq 0) { $parentTexte = "aucun : main n'existe pas sur GitHub (la vraie publication s'arreterait)" }
        else { $parentTexte += " ; GitHub n'a pas repondu sans identifiants (git ls-remote, code $c)" }
        Dire "0. GitHub ($Depot) : GH_CONFIG_DIR=$GhConfig, GIT_TERMINAL_PROMPT=0 ; identifiants de gh verifies (git credential fill, sans reseau) ; git ls-remote ; git fetch de main (arret s'il echoue) ; reprise si main a deja l'instantane de v$Version"
    }
    Dire "1. Compiler : compiler.ps1 -Version $Version -Sortie <temp> -SansEssais, puis copie dans le dossier du rapport (seule cette copie sert ensuite)"
    Dire ("2. Instantane (D8) : l'arbre du commit $($head.Substring(0, 12)), " + $fichiersArbre.Count + ' fichiers' + $(if ($ajouteReadme) { ' + README.md (outil\gh\README-depot.md)' } else { '' }) + ", message ""HNH Launcher $Version"" ; parent : $parentTexte")
    Dire "3. Audit de l'instantane : py -3 -I -X utf8 $audit --git <depot> --ref refs/hnh/instantane/v$Version --historique --json <rapport>"
    Dire "4. Audit de la release : --actif <rapport>\HNH Launcher.exe et --actif <notes de la release>"
    $argsNoms = @('--git', $ici, '--ref', 'HEAD')
    if ($ajouteReadme) { $argsNoms += @('--readme', $readmeDepot) }
    $cn = Controle-Noms $argsNoms
    Dire ("4 bis. Mots interdits (controle-noms.py) : l'instantane" + $(if ($GitHub) { ' avec son historique' } else { '' }) + ", l'exe et les notes ; ici, l'arbre de HEAD" + $(if ($ajouteReadme) { ' et README.md' } else { '' }) + ' : ' + $script:VerdictNoms + $(if ($cn -ne 0) { ' : ATTENTION, la vraie publication refusera' } else { '' }))
    if ($AutresPC) {
        $lb = Join-Path $Paquet 'VODKA\launch-banc.ps1'
        $pf = Plan-AutresPC '<rapport>\HNH Launcher.exe' '<temp>' '<rapport>\publication-autres-pc.txt'
        $ligneArgs = (@($pf.Arguments) | ForEach-Object { if ($_ -match '[\s"]') { '"' + $_ + '"' } else { $_ } }) -join ' '
        Dire ('5. Publication pour les autres PC : "<rapport>\HNH Launcher.exe" ' + $ligneArgs + ', puis copie dans ' + (Join-Path $pf.Publications $pf.Nom) + ' (precedente : ' + $(if ($pf.Precedente) { $pf.Precedente } else { 'aucune' }) + ') ; mots interdits relus avant la copie (controle-noms.py --paquet)')
        if ((Test-Path -LiteralPath $lb) -and -not (Select-String -LiteralPath $lb -SimpleMatch 'hnh-pc.ini' -Quiet)) { Dire '   ATTENTION : launch-banc.ps1 du paquet ne lit pas encore hnh-pc.ini : les autres PC joueraient en Series X (leurs fils de rendu, eux, passent par le launcher)' }
    }
    if ($GitHub) {
        Dire "6. GitHub ($Depot), chaque etape sautee si elle est deja faite : git push <instantane>:refs/heads/main (sans forcer), git push <instantane>:refs/tags/v$Version, gh release create v$Version <rapport>\HNH Launcher.exe --verify-tag (empreinte reverifiee juste avant), refs/hnh/publie"
    } else { Dire '6. GitHub : rien (sans -GitHub)' }
    exit 0
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$dossierRapport = Join-Path $Rapports ("v$Version-$stamp")
New-Item -ItemType Directory -Force $dossierRapport | Out-Null
$script:journal = Join-Path $dossierRapport 'publier.txt'
Noter ("publier.ps1 -Version $Version" + $(if ($AutresPC) { ' -AutresPC' } else { '' }) + $(if ($GitHub) { ' -GitHub' } else { '' }) + $(if ($essai) { ' -UrlEssai ' + $url } else { '' }) + ', le ' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ", commit $head ($branche)")

# 0 bis. GitHub, avant tout le reste (B2) : l'environnement, les identifiants, main et le tag.
$parent = ''
$tagDistant = ''
if ($GitHub) {
    $env:GH_CONFIG_DIR = $ghConfigPlein
    $env:GIT_TERMINAL_PROMPT = '0'
    $env:GH_PROMPT_DISABLED = '1'
    $env:GH_NO_UPDATE_NOTIFIER = '1'
    $env:GCM_INTERACTIVE = 'never'
    foreach ($v in 'GIT_ASKPASS', 'SSH_ASKPASS') { Remove-Item -LiteralPath ('Env:' + $v) -ErrorAction SilentlyContinue }
    $ghSlash = $ghPlein.Replace('\', '/')
    if ($ghSlash.Contains("'")) { Arreter "le chemin de gh ne doit pas contenir d'apostrophe : $Gh" }
    # (Vide d'abord la liste des aides de git, celle de Windows comprise ; puis gh seul. Rien n'est ecrit.)
    $script:aideGit = @('-c', 'credential.helper=', '-c', ("credential.helper=!'" + $ghSlash + "' auth git-credential"), '-c', 'core.askPass=')
    $compte = Lire-Compte
    if (-not $compte) {
        # (P1, revue 68 : ce que git a dit, masque, pour ne pas faire refaire pour rien la connexion GitHub.)
        $dit = @($script:ErreursCompte)
        Arreter ("git ne recoit pas d'identifiants de gh pour github.com (GH_CONFIG_DIR=$ghConfigPlein)" + $(if ($dit.Count) { ' ; git : ' + ($dit -join ' | ') } else { ' ; git ne dit rien' }) + " ; rien n'est envoye. Si git dit seulement qu'il ne peut pas lire de nom (could not read Username), gh n'a pas de compte : la connexion GitHub de ce PC est a refaire (outil\gh) ; sinon, corriger d'abord ce que git dit")
    }
    Noter "0. identifiants : gh les donne a git (compte $compte), sans rien ecrire dans la configuration de git"
    $c = Git-Reseau ls-remote --heads $url main
    if ($c -ne 0) { Arreter "GitHub ne repond pas ou refuse l'acces (git ls-remote, code $c) : rien n'est envoye" }
    if (-not (@($script:Sortie) | Where-Object { $_ -match '^[0-9a-f]{40}\s+refs/heads/main$' })) { Arreter "la branche main n'existe pas sur GitHub ($Depot) : elle doit porter au moins le commit du README ; rien n'est envoye" }
    $c = Git-Reseau fetch --no-tags $url '+refs/heads/main:refs/hnh/github-main'
    if ($c -ne 0) { Arreter "git fetch de main a echoue (code $c) : sans le dernier commit de GitHub, l'instantane serait orphelin ; rien n'est envoye" }
    $parent = ([string](Git-Sortie rev-parse refs/hnh/github-main)).Trim()
    $c = Git-Reseau ls-remote --tags $url ('refs/tags/v' + $Version)
    if ($c -ne 0) { Arreter "GitHub ne repond pas (git ls-remote du tag, code $c) : rien n'est envoye" }
    foreach ($l in @($script:Sortie)) {
        if ($l -match '^([0-9a-f]{40})\s+refs/tags/v' + [regex]::Escape($Version) + '\^\{\}$') { $tagDistant = $Matches[1] }
        elseif (-not $tagDistant -and $l -match '^([0-9a-f]{40})\s+refs/tags/v' + [regex]::Escape($Version) + '$') { $tagDistant = $Matches[1] }
    }
    Noter ("0. GitHub : main " + $parent.Substring(0, 12) + ' ; tag v' + $Version + ' ' + $(if ($tagDistant) { $tagDistant.Substring(0, 12) } else { 'absent' }))
} else {
    foreach ($r in @('refs/hnh/publie', 'refs/hnh/github-main')) {
        if ((Lancer 'git' @('-C', $ici, 'rev-parse', '--verify', '--quiet', $r) -Muet) -eq 0 -and $script:Sortie) { $parent = ([string]$script:Sortie[0]).Trim(); break }
    }
}
$parentTexte = if ($parent) { $parent.Substring(0, 12) } else { 'aucun (commit orphelin)' }
if (-not $GitHub) { $parentTexte += ' (provisoire : refait sur le dernier commit de GitHub au moment de publier)' }

# 1. Compiler, hors de sortie\ (m1), puis la copie du rapport : la seule qui sert ensuite.
$compilation = Join-Path $env:TEMP ('hnh-publier-compilation-' + $PID)
if (Test-Path -LiteralPath $compilation) { Remove-Item -LiteralPath $compilation -Recurse -Force }
$c = Lancer 'powershell' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $ici 'compiler.ps1'), '-Version', $Version, '-Sortie', $compilation, '-SansEssais')
$compile = Join-Path $compilation 'HNH Launcher.exe'
if ($c -ne 0 -or -not (Test-Path -LiteralPath $compile)) { Arreter "compilation ratee (code $c)" }
$exe = Join-Path $dossierRapport 'HNH Launcher.exe'
Copy-Item -LiteralPath $compile -Destination $exe -Force
Remove-Item -LiteralPath $compilation -Recurse -Force
$vExe = (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
if ($vExe -notlike "$Version*") { Arreter "le programme compile dit la version $vExe, pas $Version" }
$shaExe = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLowerInvariant()
$tailleExe = (Get-Item -LiteralPath $exe).Length
Noter ("1. compile : HNH Launcher.exe " + $tailleExe + " octets, sha256 $shaExe (copie du rapport : $exe)")

# L'exe audite n'a pas change ? (m1 : avant chaque usage)
function Verifier-Exe([string]$quand) {
    $s = if (Test-Path -LiteralPath $exe) { (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLowerInvariant() } else { 'absent' }
    if ($s -ne $shaExe) { Arreter "l'exe audite a change ($quand) : sha256 $s au lieu de $shaExe ; rien n'est envoye" }
}

# 2. L'instantane (D8) : un index a part, rien dans l'index ni l'historique de travail.
$index = Join-Path $dossierRapport 'index-instantane'
$env:GIT_INDEX_FILE = $index
try {
    Git-Sortie read-tree $head | Out-Null
    if ($ajouteReadme) {
        $blob = ([string](Git-Sortie hash-object -w $readmeDepot)).Trim()
        Git-Sortie update-index --add --cacheinfo "100644,$blob,README.md" | Out-Null
    }
    $arbre = ([string](Git-Sortie write-tree)).Trim()
} finally { Remove-Item Env:GIT_INDEX_FILE -ErrorAction SilentlyContinue; Remove-Item -LiteralPath $index -Force -ErrorAction SilentlyContinue }

# Reprise : main de GitHub porte-t-il deja l'instantane de cette version ? (Premier parent, par le message.)
$mainDejaLa = $false
$instantane = ''
if ($GitHub) {
    $sujet = "HNH Launcher $Version"
    $rang = 0
    foreach ($l in @(Git-Sortie log --first-parent --format=%H/%T/%s refs/hnh/github-main)) {
        if ($l -match '^([0-9a-f]{40})/([0-9a-f]{40})/(.*)$' -and $Matches[3] -eq $sujet) {
            $deja = $Matches[1]
            $arbreDeja = $Matches[2]
            if ($rang -gt 0) { Arreter ("main sur GitHub a deja ""$sujet"" (" + $deja.Substring(0, 12) + "), avec des commits apres lui : cette version est deja publiee ; rien n'est refait (changer de version)") }
            if ($arbreDeja -ne $arbre) { Arreter ("main sur GitHub porte deja ""$sujet"" (" + $deja.Substring(0, 12) + ") avec un autre contenu (arbre " + $arbreDeja.Substring(0, 12) + ', ici ' + $arbre.Substring(0, 12) + ") : rien n'est remplace ; changer de version (-Version et compiler.ps1)") }
            $instantane = $deja
            $mainDejaLa = $true
            break
        }
        $rang++
    }
    if ($tagDistant -and -not ($mainDejaLa -and $tagDistant -eq $instantane)) { Arreter ("le tag v$Version existe deja sur GitHub (" + $tagDistant.Substring(0, 12) + ") et ne designe pas l'instantane de cette version : rien n'est remplace") }
}
if ($mainDejaLa) {
    Git-Sortie update-ref "refs/hnh/instantane/v$Version" $instantane | Out-Null
    Noter ("2. instantane : celui que main de GitHub porte deja (reprise) : commit $instantane, arbre $arbre")
} else {
    $message = Join-Path $dossierRapport 'message-instantane.txt'
    [IO.File]::WriteAllText($message, "HNH Launcher $Version`n`n$coAuteur`n", (New-Object System.Text.UTF8Encoding($false)))
    $argsCommit = @('commit-tree', $arbre, '-F', $message)
    if ($parent) { $argsCommit = @('commit-tree', $arbre, '-p', $parent, '-F', $message) }
    $instantane = ([string](Git-Sortie @argsCommit)).Trim()
    Git-Sortie update-ref "refs/hnh/instantane/v$Version" $instantane | Out-Null
    Noter ("2. instantane : commit $instantane, arbre $arbre, parent $parentTexte" + $(if ($ajouteReadme) { ', README.md ajoute' } else { '' }))
}

# 3 et 4. Les audits : 0 propre ou a regarder (ATTENTION), 1 au moins un BLOQUE.
$notes = Join-Path $dossierRapport 'notes-release.md'
$texteNotes = [IO.File]::ReadAllText((Join-Path $ici 'ressources\notes-release.md'), [Text.Encoding]::UTF8).Replace('{version}', $Version)
[IO.File]::WriteAllText($notes, $texteNotes, (New-Object System.Text.UTF8Encoding($false)))
$codeA = Lancer 'py' @('-3', '-I', '-X', 'utf8', $audit, '--git', $ici, '--ref', $instantane, '--historique', '--json', (Join-Path $dossierRapport 'audit-instantane.json'))
Noter "3. audit de l'instantane : code $codeA (rapport audit-instantane.json)"
if ($codeA -ne 0) { Arreter 'l audit bloque l instantane : rien n est ecrit sur GitHub' }
$codeB = Lancer 'py' @('-3', '-I', '-X', 'utf8', $audit, '--actif', $exe, '--actif', $notes, '--json', (Join-Path $dossierRapport 'audit-release.json'))
Noter "4. audit de la release (HNH Launcher.exe, notes) : code $codeB (rapport audit-release.json)"
if ($codeB -ne 0) { Arreter 'l audit bloque un fichier de la release : rien n est ecrit sur GitHub' }
# 4 bis. Les mots interdits (tache 95) : l'instantane (avec son historique quand son parent est le main de GitHub ;
# sans -GitHub, le parent provisoire est la derniere publication locale), l'exe et les notes.
$argsNoms = @('--git', $ici, '--ref', $instantane)
if ($GitHub) { $argsNoms += '--historique' }
$argsNoms += @('--exe', $exe, '--texte', $notes)
$codeN = Controle-Noms $argsNoms
Noter ("4 bis. mots interdits (controle-noms.py) : code $codeN ; " + $script:VerdictNoms)
if ($codeN -ne 0) { Arreter 'mots interdits dans ce qui part, ou controle illisible : rien n est ecrit sur GitHub' }

# 5. La publication pour les autres PC (D7) : jamais sur GitHub.
if ($AutresPC) {
    $lb = Join-Path $Paquet 'VODKA\launch-banc.ps1'
    if ((Test-Path -LiteralPath $lb) -and -not (Select-String -LiteralPath $lb -SimpleMatch 'hnh-pc.ini' -Quiet)) { Noter '   ATTENTION : launch-banc.ps1 du paquet ne lit pas encore hnh-pc.ini : les autres PC joueront en Series X (leurs fils de rendu, eux, passent par le launcher)' }
    $temp = Join-Path $env:TEMP ("hnh-publier-" + $PID)
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
    $resultat = Join-Path $dossierRapport 'publication-autres-pc.txt'
    $pf = Plan-AutresPC $exe $temp $resultat
    $pubs = $pf.Publications
    $nom = $pf.Nom
    $precedente = $pf.Precedente
    $a = @($pf.Arguments)
    Verifier-Exe 'avant la publication pour les autres PC'
    $pr = Start-Process -FilePath $exe -ArgumentList ($a | ForEach-Object { '"' + $_ + '"' }) -Wait -PassThru -WindowStyle Hidden
    $texte = if (Test-Path -LiteralPath $resultat) { (Get-Content -LiteralPath $resultat -Raw) } else { '' }
    if ($pr.ExitCode -ne 0) { Arreter ("publication pour les autres PC ratee (code " + $pr.ExitCode + ') : ' + $texte) }
    $faite = Join-Path $temp ('HNH-Setup\paquet\' + $nom)
    if (-not (Test-Path -LiteralPath (Join-Path $faite 'hnh-publication.json'))) { Arreter "publication introuvable dans $faite" }
    $codeN = Controle-Noms @('--paquet', $faite)
    Noter ("5. avant la copie : mots interdits dans la publication (controle-noms.py) : code $codeN ; " + $script:VerdictNoms)
    if ($codeN -ne 0) { Arreter "mots interdits dans la publication pour les autres PC, ou controle illisible : rien n'est copie dans $pubs" }
    New-Item -ItemType Directory -Force $pubs | Out-Null
    $c = Lancer 'robocopy' @($faite, (Join-Path $pubs $nom), '/E', '/NFL', '/NDL', '/NJH', '/NJS', '/NP') -Muet
    if ($c -ge 8) { Arreter "copie de la publication : robocopy code $c" }
    Remove-Item -LiteralPath $temp -Recurse -Force
    Noter ("5. publication pour les autres PC : $nom (precedente : " + $(if ($precedente) { $precedente } else { 'aucune' }) + ") dans $pubs ; " + $texte.Trim())
}

# La release telle que GitHub la voit : $null si elle n'existe pas ; arret si gh ne repond pas.
function Lire-Release([string]$tag) {
    $c = Lancer $Gh @('release', 'view', $tag, '--repo', $Depot, '--json', 'tagName,isDraft,assets,url') -Muet
    if ($c -eq 0) {
        try { return ((@($script:Sortie) -join "`n") | ConvertFrom-Json) } catch { Arreter ('reponse de gh release view illisible : ' + $_.Exception.Message) }
    }
    $msg = Masquer ((@($script:Erreurs) + @($script:Sortie)) -join ' ')
    if ($msg -match '(?i)not found') { return $null }
    Arreter "gh release view $tag a echoue (code $c) : $msg"
}

# 6. GitHub (feu vert du chef de projet) : jamais de poussee forcee ; rien si un audit a bloque. Chaque etape
# deja faite (un passage arrete plus tot) est sautee : main, puis le tag, puis la release, puis refs/hnh/publie.
if ($GitHub) {
    $tag = 'v' + $Version
    $script:reprise = 'la meme commande' + $(if ($AutresPC) { ' sans -AutresPC (la publication pour les autres PC est faite)' } else { '' }) + " : elle reprend ou elle en etait (main, puis le tag $tag, puis la release, puis refs/hnh/publie), sans second commit sur main"
    if ($mainDejaLa) { Noter "6a. main : l'instantane de v$Version y est deja : rien a pousser" }
    else {
        $c = Git-Reseau push $url ($instantane + ':refs/heads/main')
        if ($c -ne 0) { Arreter "git push de l'instantane sur main refuse (code $c ; jamais de poussee forcee) : rien d'autre n'est fait" }
        Noter "6a. main : instantane $instantane pousse"
    }
    if ($tagDistant -eq $instantane) { Noter "6b. tag ${tag} : deja sur GitHub" }
    else {
        $c = Git-Reseau push $url ($instantane + ':refs/tags/' + $tag)
        if ($c -ne 0) { Arreter "git push du tag $tag refuse (code $c)" }
        Noter "6b. tag $tag pousse"
    }
    $rel = Lire-Release $tag
    if ($null -eq $rel) {
        Verifier-Exe 'juste avant gh release create'
        $c = Lancer $Gh @('release', 'create', $tag, ($exe + '#HNH Launcher.exe'), '--repo', $Depot, '--title', ('HNH Launcher ' + $Version), '--notes-file', $notes, '--verify-tag')
        if ($c -ne 0) { Arreter "gh release create a echoue (code $c) : main et le tag $tag sont sur GitHub" }
        Noter "6c. release $tag creee : HNH Launcher.exe, la copie auditee (sha256 $shaExe)"
    } else {
        $fichier = @($rel.assets | Where-Object { ($_.name -eq 'HNH.Launcher.exe' -or $_.name -eq 'HNH Launcher.exe' -or $_.label -eq 'HNH Launcher.exe') -and [long]$_.size -gt 0 -and ($null -eq $_.state -or $_.state -eq 'uploaded') }) | Select-Object -First 1
        if ($fichier) { Noter ("6c. release $tag : deja sur GitHub, avec " + $fichier.name + ' (' + $fichier.size + ' octets ; la copie auditee de ce passage : ' + $tailleExe + ')') }
        else {
            Verifier-Exe 'juste avant gh release upload'
            $c = Lancer $Gh @('release', 'upload', $tag, ($exe + '#HNH Launcher.exe'), '--repo', $Depot)
            if ($c -ne 0) { Arreter "gh release upload a echoue (code $c) : la release $tag existe sans le launcher" }
            Noter "6c. release ${tag} : deja la, sans le launcher : HNH Launcher.exe ajoute (sha256 $shaExe)"
        }
        if ($rel.isDraft) {
            $c = Lancer $Gh @('release', 'edit', $tag, '--repo', $Depot, '--draft=false')
            if ($c -ne 0) { Arreter "gh release edit --draft=false a echoue (code $c)" }
            Noter "6c. release $tag publiee (elle etait en brouillon)"
        }
    }
    $rel = Lire-Release $tag
    if ($null -eq $rel -or $rel.isDraft) { Arreter "la release $tag n'est pas publiee sur GitHub apres cette etape" }
    Git-Sortie update-ref refs/hnh/publie $instantane | Out-Null
    $script:reprise = ''
    Noter "6. GitHub : instantane $instantane sur main, tag $tag, release : $($rel.url) ; refs/hnh/publie a jour"
} else { Noter '6. GitHub : rien (sans -GitHub)' }
Noter "Fait. Rapport : $dossierRapport"
exit 0
