# Publie HNH Launcher. Ecrit par Claude pour HNH le 12 dec. 2026. ASCII uniquement.
#
# Une seule sortie depuis la 1.6.0 (decisions D6 et D8 du 12 dec. 2026 ; H, H6 et I du 13 dec. 2026) : GitHub.
#  - Le code du launcher dans un commit "instantane" par version (D8) : l'arbre audite de la version, rien de
#    l'historique local. Son parent est le dernier commit de GitHub : jamais de poussee forcee.
#  - La release : la publication signee (cle HNH-Publication de Windows) du launcher et du paquet que joue "GTA 6"
#    (D7 : references-copie\vodka-0.6.3, sans data, cache, logs ni reglages, avec les licences des runtimes), dont
#    seuls les contenus "depot" partent, nommes par leur SHA-256 ; HNH.Launcher.exe (le lien
#    releases/latest/download/HNH.Launcher.exe deja donne aux autres PC continue de marcher) ; la signature et le
#    manifeste en dernier. Jamais le jeu, ni un fichier tire du jeu ou le runtime Visual C++ ("partage" : ils viennent
#    avec le jeu), ni un runtime de tiers ("officiel" : chaque PC le prend a sa source officielle).
#  - Decision I : ce PC ne donne plus rien a un autre PC. -AutresPC n'a plus d'effet ; la publication est rangee dans
#    <Racine>\maj-hnh\publications-github, que le partage d'un launcher 1.5.x ne sert pas (il ne lit que
#    maj-hnh\publications).
# L'audit (C:\GTA6-PC\tools\audit-depot.py) passe sur l'instantane et sur chaque fichier de la release : s'il
# renvoie autre chose que 0, rien n'est ecrit sur GitHub. Ses ATTENTION sont lues par la revue et le controle
# qualite avant la publication.
# Les mots interdits (1.5.2, tache 95 du 13 dec. 2026) : controle-noms.py, a cote de ce script, relit l'instantane
# (avec son historique quand son parent est le main de GitHub), l'exe, les notes et la publication avant sa copie et
# avant son envoi : un seul mot trouve, et rien n'est ecrit sur GitHub ni range dans maj-hnh\publications-github.
# (14 dec.) Les chemins de ce PC : controle-chemins.py, a cote de ce script, relit l'instantane (le depot du launcher),
# l'exe, les notes, puis chaque fichier de la publication et l'archive des sources (programmes compris, membres des
# .zip), en ASCII comme en UTF-16 : Users\<compte>, <lecteur>:\HNH-code, et <lecteur>:\GTA6-PC hors des chemins voulus
# du launcher (son exe, son depot). Un seul trouve, et rien n'est ecrit sur GitHub.
# 1.6.0 (T3) : la publication passe aussi par l'audit (--publication ; --sources pour le code source de vodka.exe).
# Refus (plan H2) : un fichier "partage" qui change ou s'ajoute par rapport a la publication precedente : "un fichier
# tire du jeu a change : il faut le correctif (plan H2)". vodka.exe (GPL-3.0) ne part qu'avec son code source
# (-Sources, plan D7). La release reste en brouillon tant qu'un fichier manque ; elle n'est publiee qu'ensuite.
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
#   -AutresPC          sans effet depuis la decision I (13 dec. 2026) : un message le dit
#   -GitHub            fait la publication du build (ou reprend celle deja faite pour cet exe), pousse l'instantane
#                      et le tag v<version>, puis la release (feu vert du chef de projet)
#   -Publication <dossier>  la publication que porte la release, a la place de celle que ferait -GitHub ; avec
#                      -UrlEssai, la seule facon d'essayer la release de la publication (sans elle, un essai fait la
#                      release du launcher seul, comme en 1.5.2)
#   -Sources <archive .zip>  le code source correspondant de vodka.exe (GPL-3.0), joint a la release
#   -Coop <dossier>    (1.8.0) la forme "avec archives" du coop a 4 joueurs, SEULEMENT si le joueur l'a dit : le pack
#                      ecrit par "HNH Launcher.exe" --preparer-coop (preparer-release.ps1 -AvecArchives). Ses archives
#                      d'origine (le mod et sa source correspondante, toujours ensemble : GPL) ne passent que par leur
#                      empreinte exacte, ecrite ici ; COOP-SOURCES.txt et la liste signee du coop partent avec elles.
#                      -CoopAvecLarpCity : le dossier porte aussi l'archive de LarpCity (question a part). Sans -Coop,
#                      la forme par defaut ("sans archive tierce") : rien du coop dans la release.
#   -Paquet, -Licences, -Racine, -Depot, -Rapports : voir param() ; -Depot vient par defaut de
#                      outil\gh\connexion-faite.txt (ligne "depot :")
#   -UrlEssai file:///<depot nu>   ESSAIS SEULEMENT (essai-publier.ps1) : un depot local a la place de GitHub,
#                      avec -Gh (un faux gh, jamais le vrai) et -GhConfig (un dossier d'essai) ; sans -AutresPC
#                      ni -Sources
#   (1.7.0, mission du 14 dec., paragraphe 7) La release ne porte que nos fichiers : les fichiers officiels de VODKA
#   viennent de la release de son auteur (entrees "vodka_url" du manifeste : jamais envoyees), le runtime Visual C++
#   n'est plus publie. -ReleaseVodka <vodka-win64.zip officiel> : l'audit reconnait ses fichiers (et bloque toute copie
#   dans la release, hors texte de la GPL et notices) ; -VodkaOfficiel <dossier> : la release officielle extraite, dont
#   se fait le build "VODKA" quand ce script prepare la publication ; -Regle33 : comme la 1.6.1 (retour arriere).
#   (1.7.0, 14 dec. 2026, regle des agents : aucune compilation pendant le banc) -Exe <HNH Launcher.exe deja compile>
#   -Commit <commit> : pas de compilation ; l'exe donne est celui compile depuis <commit> (compiler.ps1 -Version <version>,
#   deterministe), un ancetre de HEAD ; l'instantane est l'arbre de <commit>, la source exacte de cet exe. Le journal le dit.
# Sans -GitHub : compile, fait l'instantane (ref locale refs/hnh/instantane/v<version>) et les audits, rien ne sort.
# Pour reprendre une publication arretee : la meme commande (la publication deja faite pour cet exe est reprise).
# (1.7.1, revue de la 1.7.1, B1) L'ordre des publications. Avant tout envoi (5 ter) : la derniere release de GitHub
#   porte la precedente de la publication (ou la publication meme : reprise) ; aucune release ni aucun tag
#   build-<nom> (une mise a jour du build seul du meme nom, publier-build.ps1) ; maj-hnh\publications-github\<nom>
#   absent, ou avec le meme manifeste. Sinon rien n'est envoye. Apres l'envoi : la release est publiee avec --latest,
#   puis relue comme la derniere ; la publication est rangee dans <Racine>\maj-hnh\publications-github (la precedente
#   de la suivante ; jamais dans la vraie racine pendant un essai). -Simuler le dit, avec ce qui se lit sans
#   identifiants (les tags build-*, par le meme git ls-remote) ; s'il voit un refus, il rend 1.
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
    [string]$GhConfig = 'C:\GTA6-PC\outil\gh\config',
    [string]$Publication = '',
    [string]$Sources = '',
    [string]$ReleaseVodka = '',
    [string]$VodkaOfficiel = '',
    [switch]$Regle33,
    [string]$Exe = '',
    [string]$Commit = '',
    [string]$Coop = '',
    [switch]$CoopAvecLarpCity
)
$ErrorActionPreference = 'Stop'
$ici = $PSScriptRoot
$audit = 'C:\GTA6-PC\tools\audit-depot.py'
$controleNoms = Join-Path $ici 'controle-noms.py'
$controleChemins = Join-Path $ici 'controle-chemins.py'
$vraiGh = 'C:\GTA6-PC\outil\gh\bin\gh.exe'
$vraiGhConfig = 'C:\GTA6-PC\outil\gh\config'
$vraisRapports = 'C:\GTA6-PC\journal\atelier\launcher\publications'
$readmeDepot = 'C:\GTA6-PC\outil\gh\README-depot.md'
$coAuteur = 'Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>'
$script:journal = ''
$script:reprise = ''
$script:Sortie = @()
$script:Erreurs = @()

# Les variables d'environnement que ce script pose sont remises comme avant a chaque sortie, meme s'il est lance par
# & dans une session PowerShell (revue de la 1.5.2, S8).
$script:envAvant = @{}
foreach ($v in 'GIT_TERMINAL_PROMPT', 'GCM_INTERACTIVE', 'GIT_ASKPASS', 'SSH_ASKPASS', 'GH_CONFIG_DIR', 'GH_PROMPT_DISABLED', 'GH_NO_UPDATE_NOTIFIER', 'GIT_INDEX_FILE') {
    $script:envAvant[$v] = [Environment]::GetEnvironmentVariable($v, 'Process')
}
function Remettre-Environnement {
    foreach ($v in @($script:envAvant.Keys)) { [Environment]::SetEnvironmentVariable($v, $script:envAvant[$v], 'Process') }
}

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
    Remettre-Environnement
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
    # (M1, revue de la 1.5.2 : seul le nom exact du compte du depot est ignore, dans une adresse de ce depot.)
    # (Sans depot connu, controle-noms.py lit outil\gh\connexion-faite.txt, ou ne laisse rien.)
    $compteNoms = $(if ($Depot -match '^([A-Za-z0-9][A-Za-z0-9-]*)/') { @('--compte', $Matches[1]) } else { @() })
    $c = Lancer 'py' (@('-3', '-I', '-X', 'utf8', '-B', $controleNoms) + $quoi + $compteNoms) -Muet
    foreach ($l in @($script:Sortie)) { if ([string]$l -like 'TROUVE*' -or [string]$l -like 'ERREUR*') { Dire ('   ' + $l) } }
    $script:VerdictNoms = [string](@($script:Sortie | Where-Object { [string]$_ -like 'VERDICT*' }) | Select-Object -Last 1)
    if (-not $script:VerdictNoms) { $script:VerdictNoms = 'pas de verdict (code ' + $c + ')' + $(if (@($script:Erreurs).Count) { ' : ' + ((@($script:Erreurs) | Select-Object -First 2) -join ' | ') } else { '' }) }
    return $c
}

# (14 dec.) Les chemins de ce PC : controle-chemins.py. Rend son code (0 rien trouve, 1 un chemin trouve ou une archive
# illisible, 2 erreur) ; les lignes TROUVE, BLOQUE et ERREUR vont a l'ecran, et $script:VerdictChemins garde la ligne VERDICT.
function Controle-Chemins([string[]]$quoi) {
    $c = Lancer 'py' (@('-3', '-I', '-X', 'utf8', '-B', $controleChemins) + $quoi) -Muet
    foreach ($l in @($script:Sortie)) { if ([string]$l -like 'TROUVE*' -or [string]$l -like 'BLOQUE*' -or [string]$l -like 'ERREUR*') { Dire ('   ' + $l) } }
    $script:VerdictChemins = [string](@($script:Sortie | Where-Object { [string]$_ -like 'VERDICT*' }) | Select-Object -Last 1)
    if (-not $script:VerdictChemins) { $script:VerdictChemins = 'pas de verdict (code ' + $c + ')' + $(if (@($script:Erreurs).Count) { ' : ' + ((@($script:Erreurs) | Select-Object -First 2) -join ' | ') } else { '' }) }
    return $c
}

# (1.6.0) Les publications rangees : maj-hnh\publications (celles des launchers 1.5.x, que leur partage servait) et
# maj-hnh\publications-github (celles de GitHub, jamais servies : decision I). Les noms suivent un seul ordre.
function Dossiers-Publications { return @((Join-Path $Racine 'maj-hnh\publications'), (Join-Path $Racine 'maj-hnh\publications-github')) }
function Ordre-Publication([string]$n) { return [version](($n -replace '^HNH-', '') -replace '\.0+(\d)', '.$1') }
function Noms-Publications {
    $l = @()
    foreach ($d in Dossiers-Publications) {
        if (Test-Path -LiteralPath $d) { $l += @(Get-ChildItem -LiteralPath $d -Directory | Where-Object { $_.Name -match '^HNH-\d{4}\.\d{2}\.\d{2}\.\d+$' } | ForEach-Object { $_.Name }) }
    }
    return @($l | Sort-Object -Unique)
}

# (1.6.0) Le manifeste d'une publication : $null s'il manque ; arret s'il est illisible.
function Lire-Manifeste([string]$dossier) {
    $f = Join-Path $dossier 'hnh-publication.json'
    if (-not (Test-Path -LiteralPath $f)) { return $null }
    try { return ([IO.File]::ReadAllText($f, [Text.Encoding]::UTF8) | ConvertFrom-Json) } catch { Arreter ("manifeste illisible : $f : " + $_.Exception.Message) }
}
# (1.7.0) Une entree "vodka_url" (fichier officiel de VODKA, ecrit sans "source" pour les launchers 1.6.x) vient de la
# release de son auteur : "officiel", jamais envoyee.
function Source-De($f) {
    if ($f.PSObject.Properties['vodka_url'] -and $f.vodka_url) { return 'officiel' }
    if ($f.PSObject.Properties['source'] -and $f.source) { return [string]$f.source }
    return 'depot'
}
function Launcher-De($m) { return (@(@($m.fichiers) | Where-Object { [string]$_.chemin -eq 'HNH Launcher.exe' }) | Select-Object -First 1) }

# (1.6.0) La publication deja faite pour cet exe (son launcher a cette empreinte) : '' s'il n'y en a pas. Un passage
# arrete plus tot n'en refait pas une autre (la compilation est deterministe : meme commit, meme exe).
function Publication-Pour([string]$sha) {
    $d = Join-Path $Racine 'maj-hnh\publications-github'
    if (-not (Test-Path -LiteralPath $d)) { return '' }
    foreach ($p in @(Get-ChildItem -LiteralPath $d -Directory | Where-Object { $_.Name -match '^HNH-\d{4}\.\d{2}\.\d{2}\.\d+$' } | Sort-Object { Ordre-Publication $_.Name } -Descending)) {
        $m = Lire-Manifeste $p.FullName
        if ($null -eq $m) { continue }
        $l = Launcher-De $m
        if ($l -and [string]$l.sha256 -eq $sha) { return $p.FullName }
    }
    return ''
}

# (1.6.0) Le manifeste de la publication precedente d'une publication : $null si elle n'en nomme pas ; cherchee a cote
# d'elle, puis dans les publications rangees ; arret si elle en nomme une absente (le controle des fichiers "partage"
# ne peut pas se faire).
function Manifeste-Precedent($m, [string]$dossierPub, [string]$suite) {
    $prec = ''
    if ($m.PSObject.Properties['precedente']) { $prec = [string]$m.precedente }
    if (-not $prec) { return $null }
    foreach ($d in @((Split-Path -Parent $dossierPub)) + @(Dossiers-Publications)) {
        $mp = Lire-Manifeste (Join-Path $d $prec)
        if ($null -ne $mp) { return $mp }
    }
    Arreter ("la publication precedente $prec est introuvable : le controle des fichiers tires du jeu ne peut pas se faire ; $suite")
}

# (1.6.0, plan H2) Un fichier "partage" (tire du jeu, ou le runtime Visual C++ pose a cote de vodka.exe) ne vient
# jamais par une mise a jour : tant que le correctif n'existe pas, il ne change pas d'une publication a la suivante.
# Arret s'il a un autre contenu, ou s'il s'ajoute, par rapport a la precedente (sans precedente : rien a comparer).
# Rend leur nombre.
function Controle-Partage($mNouveau, $mPrecedent, [string]$suite) {
    $n = @(@($mNouveau.fichiers) | Where-Object { (Source-De $_) -eq 'partage' }).Count
    if ($null -eq $mPrecedent) { return $n }
    $avant = @{}
    foreach ($f in @($mPrecedent.fichiers)) { $avant[([string]$f.chemin).ToLowerInvariant()] = [string]$f.sha256 }
    $changes = New-Object System.Collections.Generic.List[string]
    foreach ($f in @($mNouveau.fichiers)) {
        if ((Source-De $f) -ne 'partage') { continue }
        $cle = ([string]$f.chemin).ToLowerInvariant()
        if (-not $avant.ContainsKey($cle)) { $changes.Add([string]$f.chemin + ' (ajoute)') }
        elseif ($avant[$cle] -ne [string]$f.sha256) { $changes.Add([string]$f.chemin + ' (autre contenu)') }
    }
    if ($changes.Count -gt 0) {
        $liste = ($changes.ToArray() | Select-Object -First 5) -join ', '
        if ($changes.Count -gt 5) { $liste += ' (et ' + ($changes.Count - 5) + ' autres)' }
        Arreter ('un fichier tire du jeu a change : il faut le correctif (plan H2) ; ' + $changes.Count + ' fichier(s) "partage" : ' + $liste + ' ; ' + $suite)
    }
    return $n
}

# (1.7.1, B1) Le manifeste de la precedente d'une publication : '' si elle n'en nomme pas ; $null si elle en nomme une
# introuvable sur ce PC (cherchee comme Manifeste-Precedent : a cote d'elle, puis dans les publications rangees).
function Chercher-Precedent($m, [string]$dossierPub) {
    $prec = ''
    if ($m.PSObject.Properties['precedente']) { $prec = [string]$m.precedente }
    if (-not $prec) { return '' }
    foreach ($d in @((Split-Path -Parent $dossierPub)) + @(Dossiers-Publications)) {
        $f = Join-Path (Join-Path $d $prec) 'hnh-publication.json'
        if (Test-Path -LiteralPath $f) { return $f }
    }
    return $null
}
function Sha-Fichier([string]$f) { return (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash.ToLowerInvariant() }
# (1.7.1, B1) Une autre publication de ce nom deja rangee (dossier sans manifeste, ou autre manifeste) : son dossier ; sinon ''.
function Rangee-Autre([string]$nom, [string]$dossierPub, [string]$sha) {
    foreach ($dp in Dossiers-Publications) {
        $d = Join-Path $dp $nom
        if (-not (Test-Path -LiteralPath $d)) { continue }
        if ([IO.Path]::GetFullPath($d).TrimEnd('\') -ieq [IO.Path]::GetFullPath($dossierPub).TrimEnd('\')) { continue }
        $f = Join-Path $d 'hnh-publication.json'
        if (-not (Test-Path -LiteralPath $f) -or (Sha-Fichier $f) -ne $sha) { return $d }
    }
    return ''
}
# (1.7.1, B1) Les releases de GitHub, brouillons compris (tagName, isDraft, isLatest) ; arret si gh ne repond pas.
function Releases-GitHub {
    $c = Lancer $Gh @('release', 'list', '--repo', $Depot, '--limit', '100', '--json', 'tagName,isDraft,isLatest,isPrerelease') -Muet
    if ($c -ne 0) { Arreter ("gh release list a echoue (code $c) : " + (Masquer ((@($script:Erreurs) + @($script:Sortie)) -join ' ')) + " ; rien n'est envoye") }
    $l = @()
    try { $l = @((@($script:Sortie) -join "`n") | ConvertFrom-Json | ForEach-Object { $_ }) } catch { Arreter ('reponse de gh release list illisible : ' + $_.Exception.Message + " ; rien n'est envoye") }
    return $l
}
# (1.7.1, B1) Le manifeste d'une release de GitHub : son SHA-256 et sa version (Sha '' si elle n'en a pas) ; arret si
# gh ne repond pas.
function Manifeste-De-Release([string]$tagR) {
    $dl = Join-Path $env:TEMP ('hnh-publier-derniere-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force $dl | Out-Null
    $c = Lancer $Gh @('release', 'download', $tagR, '--repo', $Depot, '--pattern', 'hnh-publication.json', '--dir', $dl) -Muet
    $fm = Join-Path $dl 'hnh-publication.json'
    $res = $null
    if ($c -eq 0 -and (Test-Path -LiteralPath $fm)) {
        $v = '?'
        try { $v = [string]([IO.File]::ReadAllText($fm, [Text.Encoding]::UTF8) | ConvertFrom-Json).version } catch { }
        $res = [pscustomobject]@{ Sha = (Sha-Fichier $fm); Version = $v }
    }
    $msg = Masquer ((@($script:Erreurs) + @($script:Sortie)) -join ' ')
    Remove-Item -LiteralPath $dl -Recurse -Force -ErrorAction SilentlyContinue
    if ($res) { return $res }
    if ($msg -match '(?i)no assets? match') { return [pscustomobject]@{ Sha = ''; Version = '' } }
    Arreter ("le manifeste de la derniere release ($tagR) ne se lit pas (gh release download, code $c) : $msg ; rien n'est envoye")
}
# (1.7.1, B1) -Simuler : ce que 5 ter verifiera, avec ce qui se lit sur ce PC et les tags build-* lus sans identifiants.
# Un refus prevu met $script:refuserait (la simulation rend alors 1).
function Simuler-Ordre([string]$pub, [bool]$lu, [string[]]$tagsBuild) {
    $m = Lire-Manifeste $pub
    if ($null -eq $m) { Dire "   ATTENTION : pas de hnh-publication.json dans $pub : la vraie publication refuserait"; $script:refuserait = $true; return }
    $nom = [string]$m.version
    $sha = Sha-Fichier (Join-Path $pub 'hnh-publication.json')
    $autre = Rangee-Autre $nom $pub $sha
    $fp = Chercher-Precedent $m $pub
    $prec = $(if ($m.PSObject.Properties['precedente']) { [string]$m.precedente } else { '' })
    $t = "5 ter. Avant tout envoi, l'ordre (gh release list et download) : la derniere release de GitHub doit porter "
    if ($null -eq $fp) { $t += "la precedente $prec (INTROUVABLE sur ce PC)" } elseif ($fp) { $t += "la precedente $prec (manifeste " + (Sha-Fichier $fp).Substring(0, 16) + "..., $fp)" } else { $t += '(aucune precedente)' }
    $t += " ou cette publication $nom (reprise) ; ni release ni tag build-$nom ; maj-hnh\publications-github\$nom absent ou identique : " + $(if ($autre) { 'AUTRE CONTENU dans ' + $autre } else { 'bon' })
    Dire $t
    if ($null -eq $fp) { Dire "   ATTENTION : la vraie publication refuserait (precedente $prec introuvable sur ce PC)"; $script:refuserait = $true }
    if ($autre) { Dire "   ATTENTION : la vraie publication refuserait (une autre publication $nom est rangee dans $autre)"; $script:refuserait = $true }
    if (-not $lu) { Dire "   (tags build-* non lus : GitHub n'a pas repondu sans identifiants)"; return }
    $apres = @($tagsBuild | Where-Object { $_ -ne $nom -and (-not $prec -or (Ordre-Publication $_) -gt (Ordre-Publication $prec)) } | Sort-Object { Ordre-Publication $_ })
    if ($tagsBuild -contains $nom) { Dire "   ATTENTION : la vraie publication refuserait : le tag build-$nom (une mise a jour du build seul du meme nom) est sur GitHub"; $script:refuserait = $true }
    elseif ($apres.Count) { Dire ("   ATTENTION : la vraie publication refuserait : une mise a jour du build seul est sur GitHub apres $prec (build-" + ($apres -join ', build-') + ')'); $script:refuserait = $true }
    else { Dire ('   lu sans identifiants (git ls-remote) : ' + $(if (@($tagsBuild).Count) { 'tags build-* : ' + (@($tagsBuild) -join ', ') + ", aucun apres $prec" } else { 'aucun tag build-*' })) }
}

# La publication du build (etape 5) : son nom, la precedente et la commande du launcher. Le meme calcul pour la
# simulation et pour la vraie (controle qualite du 12 dec. 2026, point 6 : le plan montre --exe-launcher et --jeu
# comme la vraie commande). Lit seulement : les publications rangees et -Racine\jeu\MicrosoftGame.Config.
function Plan-Publication([string]$exeArg, [string]$tempArg, [string]$resultatArg) {
    $pubs = Join-Path $Racine 'maj-hnh\publications-github'
    $jour = Get-Date -Format 'yyyy.MM.dd'
    $existants = Noms-Publications
    $n = 1 + (@($existants | Where-Object { $_ -like "HNH-$jour.*" } | ForEach-Object { [int]($_.Split('.')[-1]) }) + 0 | Measure-Object -Maximum).Maximum
    $nom = "HNH-$jour.$n"
    $precedente = @($existants | Sort-Object { Ordre-Publication $_ }) | Select-Object -Last 1
    $a = @('--preparer-setup', $tempArg, '--vodka', $Paquet, '--version', $nom, '--cle-windows', '--sans-zip', '--exe-launcher', $exeArg, '--licences', $Licences, '--resultat', $resultatArg)
    if ($precedente) { $a += @('--precedente', $precedente) }
    if ($VodkaOfficiel) { $a += @('--vodka-officiel', $VodkaOfficiel) }
    if ($Regle33) { $a += @('--regle-33') }
    $jeu = Join-Path $Racine 'jeu'
    if (Test-Path -LiteralPath (Join-Path $jeu 'MicrosoftGame.Config')) { $a += @('--jeu', $jeu) }
    return [pscustomobject]@{ Arguments = $a; Nom = $nom; Precedente = $precedente; Publications = $pubs }
}

# Une erreur imprevue (git local, fichier) s'arrete comme les autres : dans le journal, avec la facon de reprendre.
trap { Arreter ('erreur : ' + $_.Exception.Message) }

if ($Version -notmatch '^\d+\.\d+\.\d+$') { Arreter "version illisible : $Version (attendu : 1.5.1)" }
# (1.8.0) Le pack du coop a 4 joueurs, forme "avec archives" (-Coop) : ce que la release porterait de plus. Les archives
# d'origine ne sont admises que par leur empreinte exacte (revue de securite du mod, 15 dec. 2026, C1 : une seule
# version, la 1.1.0) : audit-depot.py refuse toute archive dans une release (D6) et ne les voit donc pas ; c'est une
# derogation, a la decision du joueur. Le mod part toujours avec sa source correspondante (GPL-3.0, C4). Rend la liste
# (Nom, Fichier, Taille, Quoi, Sha), ou arrete.
$script:coopArchives = @(
    @{ Sha = 'd0de64e46e6bf94604fb63b93d0cbfb317afed0f3459c5cfbc023a9eb6982220'; Taille = 8591389; Role = 'mod'; Quoi = '4PlayersCoop-v1.1.0-Windows-x64.zip (archive d''origine du mod)' },
    @{ Sha = 'ec066c88432460f7bdad643d4012c275e16d980a36bfcebdeb80ce75ab67ff91'; Taille = 47670757; Role = 'source'; Quoi = '4PlayersCoop-v1.1.0-Corresponding-Source.zip (source correspondante du mod)' },
    @{ Sha = 'fedad17e1312dbd43ced5534c3f766c4b52fd7abc42a477ed6ff1cb60e022f67'; Taille = 133985603; Role = 'base'; Quoi = 'larp-v1.2.4-windows-FULL.zip (archive d''origine de LarpCity)' }
)
function Lire-Coop([string]$dossier, [string]$suite) {
    if (-not (Test-Path -LiteralPath $dossier -PathType Container)) { Arreter "-Coop : dossier introuvable : $dossier ; $suite" }
    $l = New-Object System.Collections.Generic.List[object]
    $admis = @{}
    foreach ($a in $script:coopArchives) {
        if ($a.Role -eq 'base' -and -not $CoopAvecLarpCity) { continue }
        $f = Join-Path $dossier $a.Sha
        if (-not (Test-Path -LiteralPath $f -PathType Leaf)) { Arreter ('-Coop : manque ' + $a.Quoi + " ; $suite") }
        if ((Get-Item -LiteralPath $f).Length -ne [long]$a.Taille -or (Sha-Fichier $f) -ne $a.Sha) { Arreter ('-Coop : ' + $a.Quoi + " n'a pas la taille ou l'empreinte attendue ; $suite") }
        $l.Add([pscustomobject]@{ Nom = $a.Sha; Fichier = $f; Taille = [long]$a.Taille; Quoi = $a.Quoi; Sha = $a.Sha })
        $admis[$a.Sha] = $true
    }
    foreach ($n in @('COOP-SOURCES.txt', 'hnh-coop-4joueurs.sig', 'hnh-coop-4joueurs.json')) {
        $f = Join-Path $dossier $n
        if (-not (Test-Path -LiteralPath $f -PathType Leaf)) { Arreter "-Coop : manque $n ; $suite" }
        if ((Get-Item -LiteralPath $f).Length -gt 65536) { Arreter "-Coop : $n est trop gros ; $suite" }
        $quoi = $(if ($n -like '*.sig') { 'signature de la liste du coop' } elseif ($n -like '*.json') { 'liste du coop' } else { 'origines, licences et code source du coop' })
        $l.Add([pscustomobject]@{ Nom = $n; Fichier = $f; Taille = (Get-Item -LiteralPath $f).Length; Quoi = $quoi; Sha = (Sha-Fichier $f) })
        $admis[$n] = $true
    }
    $trop = @(Get-ChildItem -LiteralPath $dossier -Force | Where-Object { -not $admis.ContainsKey($_.Name) })
    if ($trop.Count -gt 0) { Arreter ('-Coop : ' + $trop.Count + ' fichier(s) de trop dans le dossier (' + (($trop | Select-Object -First 3 | ForEach-Object { $_.Name }) -join ', ') + ") ; $suite") }
    # La liste du coop annonce exactement les archives du dossier, ni plus ni moins.
    $j = $null
    try { $j = [IO.File]::ReadAllText((Join-Path $dossier 'hnh-coop-4joueurs.json'), [Text.Encoding]::UTF8) | ConvertFrom-Json } catch { Arreter "-Coop : liste du coop illisible ; $suite" }
    $dit = @(@($j.archives) | Where-Object { $_.release } | ForEach-Object { [string]$_.sha256 } | Sort-Object)
    $la = @($l | Where-Object { $_.Nom -cmatch '^[0-9a-f]{64}$' } | ForEach-Object { $_.Nom } | Sort-Object)
    if (($dit -join ',') -ne ($la -join ',')) { Arreter "-Coop : la liste du coop n'annonce pas exactement les archives du dossier ; $suite" }
    return $l.ToArray()
}

$essai = $UrlEssai -ne ''
if ($Coop -and -not ($GitHub -and $Publication)) { Arreter '-Coop va avec -GitHub et -Publication (la release qui porte la publication)' }
if ($Coop -and $essai) { Arreter '-Coop ne sert pas aux essais (-UrlEssai)' }
if ($CoopAvecLarpCity -and -not $Coop) { Arreter '-CoopAvecLarpCity va avec -Coop' }
if (($Publication -or $Sources) -and -not $GitHub) { Arreter '-Publication et -Sources ne servent qu avec -GitHub (la release)' }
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
    if ($Sources) { Arreter "-UrlEssai n'envoie pas de code source : sans -Sources" }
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
$sale = Git-Sortie --no-optional-locks status --porcelain --untracked-files=no
if ($sale) { if ($Simuler) { Dire ('ATTENTION : des fichiers suivis ont des changements hors commit (' + (@($sale).Count) + ') : la vraie publication refusera') } else { Arreter 'des fichiers suivis ont des changements hors commit : committer d abord' } }
$head = (Git-Sortie rev-parse HEAD).Trim()
$branche = (Git-Sortie rev-parse --abbrev-ref HEAD).Trim()
# (1.7.0) -Exe et -Commit vont ensemble : l'exe deja compile depuis ce commit, un ancetre de HEAD ; l'instantane est son arbre.
if (($Exe -ne '') -ne ($Commit -ne '')) { Arreter '-Exe et -Commit vont ensemble (l exe deja compile, et le commit d ou il est compile)' }
$exeDonne = ''
if ($Exe) {
    if ($essai) { Arreter '-Exe ne sert pas aux essais (-UrlEssai)' }
    $exeDonne = [IO.Path]::GetFullPath($Exe)
    if (-not (Test-Path -LiteralPath $exeDonne)) { Arreter "-Exe : introuvable : $exeDonne" }
    $c = Lancer 'git' @('-C', $ici, 'rev-parse', '--verify', '--quiet', ($Commit + '^{commit}')) -Muet
    if ($c -ne 0 -or -not $script:Sortie) { Arreter "-Commit : commit inconnu dans ce depot : $Commit" }
    $commitDonne = ([string]$script:Sortie[0]).Trim()
    $c = Lancer 'git' @('-C', $ici, 'merge-base', '--is-ancestor', $commitDonne, $head) -Muet
    if ($c -ne 0) { Arreter "-Commit $commitDonne n'est pas un ancetre de HEAD ($head) : rien n'est fait" }
    Dire ("(-Exe) pas de compilation : $exeDonne, compile depuis $commitDonne (HEAD : $($head.Substring(0, 12))) ; l'instantane est l'arbre de ce commit")
    $head = $commitDonne
}
Dire ("HNH Launcher $Version, depuis $branche ($($head.Substring(0, 12)))" + $(if ($Simuler) { ' : SIMULATION' } elseif ($essai) { ' : ESSAI vers ' + $url } else { '' }))

$fichiersArbre = @(Git-Sortie ls-tree -r --name-only $head)
$ajouteReadme = -not ($fichiersArbre -contains 'README.md') -and (Test-Path -LiteralPath $readmeDepot)
foreach ($pre in @(@($audit, 'audit du depot (tools\audit-depot.py)'), @($controleNoms, 'controle des mots interdits (controle-noms.py)'), @($controleChemins, 'controle des chemins de ce PC (controle-chemins.py)'), @((Join-Path $ici 'compiler.ps1'), 'compiler.ps1'), @((Join-Path $ici 'ressources\notes-release.md'), 'notes de la release'))) {
    if (-not (Test-Path -LiteralPath $pre[0])) { Arreter ('manque ' + $pre[1] + ' : ' + $pre[0]) }
}
if ($GitHub -and -not (Test-Path -LiteralPath $Gh)) { Arreter "manque gh : $Gh" }

if ($Simuler) {
    $parent = ''
    $simLu = $false
    $simTagsBuild = @()
    $script:refuserait = $false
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
        # (1.7.1, B1 : la meme lecture donne aussi les tags build-* des mises a jour du build seul.)
        $c = Lancer 'git' @('-C', $ici, '-c', 'credential.helper=', '-c', 'core.askPass=', 'ls-remote', '--heads', '--tags', $url) -Muet
        $main = [string](@($script:Sortie | Where-Object { [string]$_ -match '^[0-9a-f]{40}\s+refs/heads/main$' }) | Select-Object -First 1)
        $simLu = ($c -eq 0)
        foreach ($l in @($script:Sortie)) { if ([string]$l -match '^[0-9a-f]{40}\s+refs/tags/build-(HNH-\d{4}\.\d{2}\.\d{2}\.\d+)$') { $simTagsBuild += $Matches[1] } }
        if ($c -eq 0 -and $main) { $parent = $main.Substring(0, 40); $parentTexte = $parent.Substring(0, 12) + ' (main de GitHub, lu sans identifiants par git ls-remote)' }
        elseif ($c -eq 0) { $parentTexte = "aucun : main n'existe pas sur GitHub (la vraie publication s'arreterait)" }
        else { $parentTexte += " ; GitHub n'a pas repondu sans identifiants (git ls-remote, code $c)" }
        Dire "0. GitHub ($Depot) : GH_CONFIG_DIR=$GhConfig, GIT_TERMINAL_PROMPT=0 ; identifiants de gh verifies (git credential fill, sans reseau) ; git ls-remote ; git fetch de main (arret s'il echoue) ; reprise si main a deja l'instantane de v$Version"
    }
    if ($exeDonne) { Dire ("1. Pas de compilation (-Exe) : copie de $exeDonne (version " + (Get-Item -LiteralPath $exeDonne).VersionInfo.ProductVersion + ', sha256 ' + (Get-FileHash -LiteralPath $exeDonne -Algorithm SHA256).Hash.ToLowerInvariant() + ') dans le dossier du rapport (seule cette copie sert ensuite)') }
    else { Dire ("1. Compiler : compiler.ps1 -Version $Version -Sortie <temp> -SansEssais" + $(if ($Depot) { ' -DepotGitHub <depot>' } else { '' }) + ", puis copie dans le dossier du rapport (seule cette copie sert ensuite)") }
    Dire ("2. Instantane (D8) : l'arbre du commit $($head.Substring(0, 12)), " + $fichiersArbre.Count + ' fichiers' + $(if ($ajouteReadme) { ' + README.md (outil\gh\README-depot.md)' } else { '' }) + ", message ""HNH Launcher $Version"" ; parent : $parentTexte")
    Dire "3. Audit de l'instantane : py -3 -I -X utf8 $audit --git <depot> --ref refs/hnh/instantane/v$Version --historique --json <rapport>"
    Dire "4. Audit de la release : --actif <rapport>\HNH Launcher.exe et --actif <notes de la release>"
    $argsNoms = @('--git', $ici, '--ref', $head)
    if ($ajouteReadme) { $argsNoms += @('--readme', $readmeDepot) }
    $cn = Controle-Noms $argsNoms
    Dire ("4 bis. Mots interdits (controle-noms.py) : l'instantane" + $(if ($GitHub) { ' avec son historique' } else { '' }) + ", l'exe et les notes ; ici, l'arbre de HEAD" + $(if ($ajouteReadme) { ' et README.md' } else { '' }) + ' : ' + $script:VerdictNoms + $(if ($cn -ne 0) { ' : ATTENTION, la vraie publication refusera' } else { '' }))
    $argsChemins = @('--git', $ici, '--ref', $head, '--fichier', (Join-Path $ici 'ressources\notes-release.md'))
    if ($ajouteReadme) { $argsChemins += @('--fichier', $readmeDepot) }
    if ($exeDonne) { $argsChemins += @('--launcher', $exeDonne) }
    $cc = Controle-Chemins $argsChemins
    if ($cc -ne 0) { $script:refuserait = $true }
    Dire ("4 ter. Chemins de ce PC (controle-chemins.py) : l'instantane, l'exe et les notes ; ici, l'arbre de HEAD, le modele des notes" + $(if ($ajouteReadme) { ', README.md' } else { '' }) + $(if ($exeDonne) { ' et -Exe' } else { '' }) + ' : ' + $script:VerdictChemins + $(if ($cc -ne 0) { ' : ATTENTION, la vraie publication refusera' } else { '' }))
    if ($AutresPC) { Dire "ATTENTION : -AutresPC n'a plus d'effet (decision I du 13 dec. 2026 : ce PC ne donne plus rien a un autre PC) ; la publication du build se fait avec -GitHub et ne part que sur GitHub" }
    if ($Publication) {
        Dire "5. Publication du build : $Publication (-Publication)"
        if ($GitHub) { Simuler-Ordre ([IO.Path]::GetFullPath($Publication).TrimEnd('\')) $simLu $simTagsBuild }
    }
    elseif ($AutresPC -or ($GitHub -and -not $essai)) {
        $lb = Join-Path $Paquet 'VODKA\launch-banc.ps1'
        $pf = Plan-Publication '<rapport>\HNH Launcher.exe' '<temp>' '<rapport>\publication.txt'
        $ligneArgs = (@($pf.Arguments) | ForEach-Object { if ($_ -match '[\s"]') { '"' + $_ + '"' } else { $_ } }) -join ' '
        Dire ('5. Publication du build' + $(if ($GitHub) { '' } else { ' (seulement avec -GitHub : ici, rien)' }) + ' ; celle deja faite pour cet exe est reprise, sinon : "<rapport>\HNH Launcher.exe" ' + $ligneArgs + ', puis copie dans ' + (Join-Path $pf.Publications $pf.Nom) + ' (jamais servie a un autre PC ; precedente : ' + $(if ($pf.Precedente) { $pf.Precedente } else { 'aucune' }) + ') ; fichiers "partage" compares a la precedente (refus s''ils changent, plan H2) ; mots interdits relus avant la copie (controle-noms.py --paquet)')
        if ((Test-Path -LiteralPath $lb) -and -not (Select-String -LiteralPath $lb -SimpleMatch 'hnh-pc.ini' -Quiet)) { Dire '   ATTENTION : launch-banc.ps1 du paquet ne lit pas encore hnh-pc.ini : les autres PC joueraient en Series X (leurs fils de rendu, eux, passent par le launcher)' }
    }
    if ($GitHub) {
        if ($Publication -or -not $essai) {
            Dire ('5 bis. Avant tout envoi : le launcher de la publication est l''exe de ce passage ; contenus "depot" relus (taille, SHA-256) ; fichiers "partage" compares a la precedente ; audit --publication' + $(if ($Sources) { " et --sources $Sources" } else { ' (sans -Sources, une publication qui porte vodka.exe ne part pas, plan D7)' }) + ' ; mots interdits (controle-noms.py --paquet)')
            Dire "6. GitHub ($Depot), chaque etape sautee si elle est deja faite : git push <instantane>:refs/heads/main (sans forcer), git push <instantane>:refs/tags/v$Version, gh release create v$Version --draft --verify-tag, puis gh release upload un par un : les contenus depot (nommes par leur SHA-256), le code source, HNH.Launcher.exe (empreinte reverifiee juste avant), hnh-publication.sig, hnh-publication.json ; tout est relu sur GitHub, puis gh release edit --draft=false --latest ; la derniere release relue (elle doit etre v$Version) ; refs/hnh/publie ; la publication rangee dans maj-hnh\publications-github (6e)"
        } else {
            Dire "6. GitHub ($Depot), chaque etape sautee si elle est deja faite : git push <instantane>:refs/heads/main (sans forcer), git push <instantane>:refs/tags/v$Version, gh release create v$Version <rapport>\HNH Launcher.exe --verify-tag (empreinte reverifiee juste avant), refs/hnh/publie (essai sans -Publication : le launcher seul)"
        }
    } else { Dire '6. GitHub : rien (sans -GitHub)' }
    if ($Coop) {
        $fc = @(Lire-Coop ([IO.Path]::GetFullPath($Coop).TrimEnd('\')) 'la vraie publication refuserait')
        Dire ('6 bis. Coop a 4 joueurs, forme "avec archives" (-Coop) : ' + $fc.Count + ' fichiers de plus dans la release, ' + (($fc | Measure-Object -Property Taille -Sum).Sum) + ' octets ; les archives avant le launcher, la liste du coop juste avant les manifestes :')
        foreach ($x in $fc) { Dire ('   ' + $x.Nom + ' | ' + $x.Taille + ' | ' + $x.Sha + ' | ' + $x.Quoi) }
        Dire '   ATTENTION : archives tierces admises par leur empreinte exacte seulement (audit-depot.py refuse toute archive, D6) : seulement si le joueur l''a dit, apres le controle du contenu'
    } else { Dire '6 bis. Coop a 4 joueurs : forme "sans archive tierce" (pas de -Coop) : rien du coop dans la release' }
    if ($script:refuserait) { Dire 'SIMULATION : la vraie publication refuserait (ATTENTION ci-dessus) : code 1'; Remettre-Environnement; exit 1 }
    Remettre-Environnement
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
# (1.7.0) Avec -Exe : pas de compilation (le banc tourne) ; l'exe donne, compile depuis -Commit, est copie de meme.
$exe = Join-Path $dossierRapport 'HNH Launcher.exe'
if ($exeDonne) {
    Copy-Item -LiteralPath $exeDonne -Destination $exe -Force
    Noter ("1. pas de compilation (-Exe) : $exeDonne, compile depuis le commit $head")
} else {
$compilation = Join-Path $env:TEMP ('hnh-publier-compilation-' + $PID)
if (Test-Path -LiteralPath $compilation) { Remove-Item -LiteralPath $compilation -Recurse -Force }
# (1.6.0 : le launcher compile lit le depot ou il est publie, -DepotGitHub.)
$argsCompil = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $ici 'compiler.ps1'), '-Version', $Version, '-Sortie', $compilation, '-SansEssais')
if ($Depot) { $argsCompil += @('-DepotGitHub', $Depot) }
$c = Lancer 'powershell' $argsCompil
$compile = Join-Path $compilation 'HNH Launcher.exe'
if ($c -ne 0 -or -not (Test-Path -LiteralPath $compile)) { Arreter "compilation ratee (code $c)" }
Copy-Item -LiteralPath $compile -Destination $exe -Force
Remove-Item -LiteralPath $compilation -Recurse -Force
}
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
# 4 ter. (14 dec.) Les chemins de ce PC : l'instantane (le depot du launcher), l'exe (le launcher) et les notes.
$codeC = Controle-Chemins @('--git', $ici, '--ref', $instantane, '--launcher', $exe, '--fichier', $notes)
Noter ("4 ter. chemins de ce PC (controle-chemins.py) : code $codeC ; " + $script:VerdictChemins)
if ($codeC -ne 0) { Arreter 'un chemin de ce PC dans ce qui part, ou controle illisible : rien n est ecrit sur GitHub' }

# 5. La publication du build (1.6.0, decision I : elle ne part que sur GitHub ; aucun PC ne la sert) : celle de
# -Publication, sinon celle deja faite pour cet exe (reprise), sinon une nouvelle, rangee dans
# maj-hnh\publications-github apres le controle des fichiers "partage" et des mots interdits.
if ($AutresPC) { Noter "5. -AutresPC n'a plus d'effet (decision I : ce PC ne donne plus rien a un autre PC) : la publication du build se fait avec -GitHub et ne part que sur GitHub" }
$pubGitHub = ''
if ($GitHub -and $Publication) {
    $pubGitHub = [IO.Path]::GetFullPath($Publication).TrimEnd('\')
    Noter "5. publication du build : $pubGitHub (-Publication)"
} elseif ($GitHub -and -not $essai) {
    $pubGitHub = Publication-Pour $shaExe
    if ($pubGitHub) { Noter ("5. publication du build : " + (Split-Path -Leaf $pubGitHub) + ", deja faite pour cet exe (reprise) : $pubGitHub") }
    else {
        $lb = Join-Path $Paquet 'VODKA\launch-banc.ps1'
        if ((Test-Path -LiteralPath $lb) -and -not (Select-String -LiteralPath $lb -SimpleMatch 'hnh-pc.ini' -Quiet)) { Noter '   ATTENTION : launch-banc.ps1 du paquet ne lit pas encore hnh-pc.ini : les autres PC joueront en Series X (leurs fils de rendu, eux, passent par le launcher)' }
        $temp = Join-Path $env:TEMP ("hnh-publier-" + $PID)
        if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
        $resultat = Join-Path $dossierRapport 'publication.txt'
        $pf = Plan-Publication $exe $temp $resultat
        $pubs = $pf.Publications
        $nom = $pf.Nom
        $precedente = $pf.Precedente
        $a = @($pf.Arguments)
        Verifier-Exe 'avant la publication du build'
        $pr = Start-Process -FilePath $exe -ArgumentList ($a | ForEach-Object { '"' + $_ + '"' }) -Wait -PassThru -WindowStyle Hidden
        $texte = if (Test-Path -LiteralPath $resultat) { (Get-Content -LiteralPath $resultat -Raw) } else { '' }
        if ($pr.ExitCode -ne 0) { Arreter ("publication du build ratee (code " + $pr.ExitCode + ') : ' + $texte) }
        $faite = Join-Path $temp ('HNH-Setup\paquet\' + $nom)
        if (-not (Test-Path -LiteralPath (Join-Path $faite 'hnh-publication.json'))) { Arreter "publication introuvable dans $faite" }
        $mFaite = Lire-Manifeste $faite
        $nPartage = Controle-Partage $mFaite (Manifeste-Precedent $mFaite $faite "rien n'est range dans $pubs") "rien n'est range dans $pubs"
        Noter ('5. fichiers "partage" (tires du jeu, runtime Visual C++) : ' + $nPartage + $(if ($precedente) { ", inchanges depuis $precedente" } else { ' (premiere publication)' }))
        $codeN = Controle-Noms @('--paquet', $faite)
        Noter ("5. avant la copie : mots interdits dans la publication (controle-noms.py) : code $codeN ; " + $script:VerdictNoms)
        if ($codeN -ne 0) { Arreter "mots interdits dans la publication, ou controle illisible : rien n'est range dans $pubs" }
        New-Item -ItemType Directory -Force $pubs | Out-Null
        $c = Lancer 'robocopy' @($faite, (Join-Path $pubs $nom), '/E', '/NFL', '/NDL', '/NJH', '/NJS', '/NP') -Muet
        if ($c -ge 8) { Arreter "copie de la publication : robocopy code $c" }
        Remove-Item -LiteralPath $temp -Recurse -Force
        $pubGitHub = Join-Path $pubs $nom
        Noter ("5. publication du build : $nom (precedente : " + $(if ($precedente) { $precedente } else { 'aucune' }) + ") dans $pubs ; " + $texte.Trim())
    }
}

# 5 bis (1.6.0). Avant tout envoi : la publication que porte la release. Son launcher est l'exe audite de ce passage ;
# ses fichiers "partage" n'ont pas change ; ses contenus "depot" (les seuls qui partent, nommes par leur SHA-256) sont
# relus un a un ; l'audit et les mots interdits passent dessus.
$actifs = @()
if ($pubGitHub) {
    $mGh = Lire-Manifeste $pubGitHub
    if ($null -eq $mGh) { Arreter "pas de publication (hnh-publication.json) dans $pubGitHub : rien n'est envoye" }
    $manifesteGh = Join-Path $pubGitHub 'hnh-publication.json'
    $sigGh = Join-Path $pubGitHub 'hnh-publication.sig'
    if (-not (Test-Path -LiteralPath $sigGh)) { Arreter "publication sans signature (hnh-publication.sig) : $pubGitHub ; rien n'est envoye" }
    $lGh = Launcher-De $mGh
    if (-not $lGh -or [string]$lGh.sha256 -ne $shaExe -or (Source-De $lGh) -ne 'depot') { Arreter ("le launcher de la publication " + [string]$mGh.version + " n'est pas l'exe audite de ce passage (sha256 $shaExe) : rien n'est envoye") }
    $nPartageGh = Controle-Partage $mGh (Manifeste-Precedent $mGh $pubGitHub "rien n'est envoye") "rien n'est envoye"
    $vus = @{}
    $liste = New-Object System.Collections.Generic.List[object]
    foreach ($f in @($mGh.fichiers)) {
        if ((Source-De $f) -ne 'depot') { continue }
        $sha = [string]$f.sha256
        if ($sha -cnotmatch '^[0-9a-f]{64}$') { Arreter ('empreinte illisible dans le manifeste : ' + $f.chemin + " ; rien n'est envoye") }
        if ($vus.ContainsKey($sha)) { continue }
        $vus[$sha] = $true
        $cf = Join-Path $pubGitHub $sha
        if (-not (Test-Path -LiteralPath $cf)) { Arreter ('contenu absent de la publication : ' + $f.chemin + " ($sha) ; rien n'est envoye") }
        $t = (Get-Item -LiteralPath $cf).Length
        $h = (Get-FileHash -LiteralPath $cf -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($t -ne [long]$f.taille -or $h -ne $sha) { Arreter ('contenu abime dans la publication : ' + $f.chemin + " ; rien n'est envoye") }
        $liste.Add([pscustomobject]@{ Nom = $sha; Fichier = $cf; Taille = [long]$t; Quoi = [string]$f.chemin })
    }
    # (1.6.1) Les autres builds de la meme publication (hnh-publication-<build>.json et .sig : "VODKA", plus tard "Build
    # d'avant") : meme version, signature presente ; leurs contenus "depot" sont relus et s'ajoutent, une fois par empreinte
    # (ceux de "VODKA" sont deja ceux de HNH build) ; leurs manifestes partent avant celui de HNH build, qui reste le dernier.
    $autres = New-Object System.Collections.Generic.List[object]
    foreach ($fa in @(Get-ChildItem -LiteralPath $pubGitHub -Filter 'hnh-publication-*.json' -File | Sort-Object Name)) {
        $sa = [IO.Path]::ChangeExtension($fa.FullName, '.sig')
        if (-not (Test-Path -LiteralPath $sa)) { Arreter ('publication sans signature : ' + $fa.Name + " ; rien n'est envoye") }
        $ma = $null
        try { $ma = [IO.File]::ReadAllText($fa.FullName, [Text.Encoding]::UTF8) | ConvertFrom-Json } catch { Arreter ('manifeste illisible : ' + $fa.Name + " ; rien n'est envoye") }
        if ([string]$ma.version -ne [string]$mGh.version) { Arreter ($fa.Name + ' : version ' + [string]$ma.version + ' au lieu de ' + [string]$mGh.version + " ; rien n'est envoye") }
        $null = Controle-Partage $ma $null "rien n'est envoye"
        foreach ($f in @($ma.fichiers)) {
            if ((Source-De $f) -ne 'depot') { continue }
            $sha = [string]$f.sha256
            if ($sha -cnotmatch '^[0-9a-f]{64}$') { Arreter ('empreinte illisible dans ' + $fa.Name + ' : ' + $f.chemin + " ; rien n'est envoye") }
            if ($vus.ContainsKey($sha)) { continue }
            $vus[$sha] = $true
            $cf = Join-Path $pubGitHub $sha
            if (-not (Test-Path -LiteralPath $cf)) { Arreter ('contenu absent de la publication : ' + $f.chemin + " ($sha, " + $fa.Name + ") ; rien n'est envoye") }
            $t = (Get-Item -LiteralPath $cf).Length
            $h = (Get-FileHash -LiteralPath $cf -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($t -ne [long]$f.taille -or $h -ne $sha) { Arreter ('contenu abime dans la publication : ' + $f.chemin + ' (' + $fa.Name + ") ; rien n'est envoye") }
            $liste.Add([pscustomobject]@{ Nom = $sha; Fichier = $cf; Taille = [long]$t; Quoi = [string]$f.chemin })
        }
        $autres.Add([pscustomobject]@{ Nom = $fa.Name; Json = $fa.FullName; NomSig = [IO.Path]::GetFileName($sa); Sig = $sa })
        Noter ('5 bis. autre build dans la publication : ' + $fa.Name + ' (' + @($ma.fichiers).Count + ' fichiers)')
    }
    $actifs = $liste.ToArray()      # (@($liste) echoue sous PowerShell 5.1 : "Les types des arguments ne correspondent pas")
    $gpl = @(@($mGh.fichiers) | Where-Object { (Source-De $_) -eq 'depot' -and [string]$_.chemin -match '(?i)(^|/)vodka\.exe$' })
    if ($gpl.Count -gt 0 -and -not $Sources) { Arreter "vodka.exe (GPL-3.0) part dans la release : son code source correspondant doit partir avec lui (plan D7), -Sources <archive .zip> ; rien n'est envoye" }
    $argsAudit = @('-3', '-I', '-X', 'utf8', $audit, '--publication', $pubGitHub, '--json', (Join-Path $dossierRapport 'audit-publication.json'))
    # (1.7.0) La release officielle de VODKA pour reconnaitre ses fichiers ; le paragraphe 7 sauf -Regle33.
    if ($ReleaseVodka) {
        if (-not (Test-Path -LiteralPath $ReleaseVodka)) { Arreter "-ReleaseVodka : archive introuvable : $ReleaseVodka" }
        $argsAudit += @('--release-vodka', $ReleaseVodka)
    }
    if (-not $Regle33) { $argsAudit += @('--paragraphe7') }
    if ($Sources) {
        if (-not (Test-Path -LiteralPath $Sources) -or [IO.Path]::GetExtension($Sources) -ine '.zip') { Arreter "-Sources : une archive .zip qui existe : $Sources" }
        $argsAudit += @('--sources', $Sources)
    }
    # (1.6.1, controle qualite de la 1.6.0, O3) Le SHA-256 de l'archive des sources, lu avant et apres son audit : il est
    # relu juste avant son envoi (gh release upload), comme celui de chaque contenu.
    $script:shaSources = if ($Sources) { (Get-FileHash -LiteralPath $Sources -Algorithm SHA256).Hash.ToLowerInvariant() } else { '' }
    $codeP = Lancer 'py' $argsAudit
    if ($Sources -and (Get-FileHash -LiteralPath $Sources -Algorithm SHA256).Hash.ToLowerInvariant() -ne $script:shaSources) { Arreter "l'archive des sources a change pendant son audit : rien n'est ecrit sur GitHub" }
    Noter ("5 bis. audit de la publication " + [string]$mGh.version + $(if ($Sources) { ' et du code source' } else { '' }) + " : code $codeP (rapport audit-publication.json)")
    if ($codeP -ne 0) { Arreter 'l audit bloque un contenu de la publication : rien n est ecrit sur GitHub' }
    $codeN = Controle-Noms @('--paquet', $pubGitHub)
    Noter ("5 bis. mots interdits dans la publication (controle-noms.py) : code $codeN ; " + $script:VerdictNoms)
    if ($codeN -ne 0) { Arreter 'mots interdits dans la publication, ou controle illisible : rien n est ecrit sur GitHub' }
    # (14 dec.) Les chemins de ce PC : chaque contenu "depot" qui part, les manifestes et leurs signatures, l'archive des
    # sources (et ses membres).
    $argsChemins = @()
    foreach ($x in $actifs) { $argsChemins += @('--fichier', $x.Fichier) }
    $argsChemins += @('--fichier', (Join-Path $pubGitHub 'hnh-publication.json'), '--fichier', $sigGh)
    foreach ($x in $autres) { $argsChemins += @('--fichier', $x.Json, '--fichier', $x.Sig) }
    if ($Sources) { $argsChemins += @('--fichier', $Sources) }
    $codeC = Controle-Chemins $argsChemins
    Noter ("5 bis. chemins de ce PC dans la publication (controle-chemins.py) : code $codeC ; " + $script:VerdictChemins)
    if ($codeC -ne 0) { Arreter 'un chemin de ce PC dans la publication, ou controle illisible : rien n est ecrit sur GitHub' }
    Noter ("5 bis. publication " + [string]$mGh.version + " : " + $actifs.Count + ' contenu(s) "depot" pour la release, ' + (($actifs | Measure-Object -Property Taille -Sum).Sum) + ' octets ; fichiers "partage" : ' + $nPartageGh + ' (jamais sur GitHub)')
}

# 5 bis b (1.8.0). Le coop a 4 joueurs, forme "avec archives" (-Coop) : le pack relu (liste exacte), nos textes audites.
$fichiersCoop = @()
if ($Coop) {
    if (-not $pubGitHub) { Arreter "-Coop : pas de publication pour la release ; rien n'est envoye" }
    $coopPlein = [IO.Path]::GetFullPath($Coop).TrimEnd('\')
    $fichiersCoop = @(Lire-Coop $coopPlein "rien n'est envoye")
    $nos = @($fichiersCoop | Where-Object { $_.Nom -cnotmatch '^[0-9a-f]{64}$' })
    $argsAuditC = @('-3', '-I', '-X', 'utf8', $audit)
    foreach ($x in $nos) { $argsAuditC += @('--actif', $x.Fichier) }
    $argsAuditC += @('--json', (Join-Path $dossierRapport 'audit-coop.json'))
    $codeA = Lancer 'py' $argsAuditC
    Noter ("5 bis b. audit des textes du coop (COOP-SOURCES.txt, liste et signature) : code $codeA (rapport audit-coop.json)")
    if ($codeA -ne 0) { Arreter 'l audit bloque un texte du coop : rien n est ecrit sur GitHub' }
    $codeN = Controle-Noms @('--texte', (Join-Path $coopPlein 'COOP-SOURCES.txt'), '--texte', (Join-Path $coopPlein 'hnh-coop-4joueurs.json'))
    Noter ("5 bis b. mots interdits dans les textes du coop : code $codeN ; " + $script:VerdictNoms)
    if ($codeN -ne 0) { Arreter 'mots interdits dans les textes du coop, ou controle illisible : rien n est ecrit sur GitHub' }
    $argsCheminsC = @()
    foreach ($x in $nos) { $argsCheminsC += @('--fichier', $x.Fichier) }
    $codeC = Controle-Chemins $argsCheminsC
    Noter ("5 bis b. chemins de ce PC dans les textes du coop : code $codeC ; " + $script:VerdictChemins)
    if ($codeC -ne 0) { Arreter 'un chemin de ce PC dans les textes du coop, ou controle illisible : rien n est ecrit sur GitHub' }
    Noter ('5 bis b. coop "avec archives" : ' + $fichiersCoop.Count + ' fichiers de plus dans la release, ' + (($fichiersCoop | Measure-Object -Property Taille -Sum).Sum) + ' octets ; ATTENTION : ' + ($fichiersCoop.Count - $nos.Count) + ' archive(s) tierce(s) admise(s) par leur empreinte exacte seulement (audit-depot.py refuse toute archive, D6)')
    foreach ($x in $fichiersCoop) { Noter ('   ' + $x.Nom + ' | ' + $x.Taille + ' | ' + $x.Sha + ' | ' + $x.Quoi) }
}

# 5 ter (1.7.1, revue de la 1.7.1, B1) L'ordre des publications, avant tout envoi. Une mise a jour du build seul
# (publier-build.ps1, release build-<nom>) et cette publication ne doivent jamais porter le meme nom avec deux contenus :
# un PC qui a l'une prendrait l'autre pour une reparation. La derniere release de GitHub doit porter la precedente de
# cette publication (ou cette publication meme : reprise) ; aucune release ni aucun tag build-<nom> ; aucune autre
# publication de ce nom rangee sur ce PC. Sinon, rien n'est envoye : celle-ci est a refaire sur la derniere.
$script:shaPubGh = ''
if ($GitHub -and $pubGitHub) {
    $nomPub = [string]$mGh.version
    $precPub = $(if ($mGh.PSObject.Properties['precedente']) { [string]$mGh.precedente } else { '' })
    $script:shaPubGh = Sha-Fichier $manifesteGh
    $autre = Rangee-Autre $nomPub $pubGitHub $script:shaPubGh
    if ($autre) { Arreter ("une autre publication $nomPub est deja rangee dans $autre (autre manifeste) : deux publications auraient le meme nom ; rien n'est envoye (celle-ci est a refaire sous un autre nom)") }
    $fPrec = Chercher-Precedent $mGh $pubGitHub
    if ($null -eq $fPrec) { Arreter ("la publication precedente $precPub est introuvable sur ce PC : l'ordre des publications ne peut pas etre verifie ; rien n'est envoye") }
    $shaPrec = $(if ($fPrec) { Sha-Fichier $fPrec } else { '' })
    $lusGh = @(Releases-GitHub)
    $tagBuild = 'build-' + $nomPub
    $memeNom = @($lusGh | Where-Object { [string]$_.tagName -eq $tagBuild }) | Select-Object -First 1
    if ($memeNom) {
        Arreter ("la release $tagBuild" + $(if ($memeNom.isDraft) { ' (en brouillon)' } else { '' }) + " existe deja sur GitHub : une mise a jour du build seul porte deja le nom $nomPub ; deux publications de ce nom auraient deux contenus, et un PC qui a l'une prendrait l'autre pour une reparation ; rien n'est envoye. Celle-ci est a refaire sur la derniere publication" + $(if ($memeNom.isDraft) { ", ou ce brouillon abandonne est a supprimer sur GitHub" } else { '' }))
    }
    $c = Git-Reseau ls-remote --tags $url ('refs/tags/' + $tagBuild)
    if ($c -ne 0) { Arreter "GitHub ne repond pas (git ls-remote du tag $tagBuild, code $c) : rien n'est envoye" }
    if (@($script:Sortie | Where-Object { [string]$_ -match ('\srefs/tags/' + [regex]::Escape($tagBuild) + '(\^\{\})?$') }).Count -gt 0) {
        Arreter ("le tag $tagBuild existe deja sur GitHub : une mise a jour du build seul porte deja le nom $nomPub ; rien n'est envoye. Celle-ci est a refaire sur la derniere publication")
    }
    $derniere = @($lusGh | Where-Object { $_.isLatest }) | Select-Object -First 1
    if ($null -eq $derniere) {
        if ($shaPrec) { Arreter ("GitHub n'a pas de derniere release (latest), alors que la publication $nomPub suit $precPub : rien n'est envoye") }
        Noter "5 ter. ordre : GitHub n'a pas de derniere release, et la publication $nomPub n'a pas de precedente"
    } else {
        $tagD = [string]$derniere.tagName
        $md = Manifeste-De-Release $tagD
        if ($md.Sha -and $md.Sha -eq $script:shaPubGh) { Noter "5 ter. ordre : la derniere release de GitHub ($tagD) porte deja la publication $nomPub (reprise) ; ni release ni tag $tagBuild" }
        elseif ($shaPrec -and $md.Sha -eq $shaPrec) { Noter ("5 ter. ordre : la derniere release de GitHub ($tagD) porte la precedente $precPub (meme manifeste que $fPrec) ; ni release ni tag $tagBuild ; " + @($lusGh).Count + ' release(s) lue(s)') }
        elseif (-not $shaPrec -and -not $md.Sha) { Noter "5 ter. ordre : la publication $nomPub n'a pas de precedente, et la derniere release de GitHub ($tagD) n'a pas de manifeste" }
        else {
            Arreter ("la derniere release de GitHub ($tagD" + $(if ($md.Sha) { ', publication ' + $md.Version } else { ', sans manifeste' }) + ") n'est pas la precedente " + $(if ($precPub) { $precPub } else { '(aucune)' }) + " de la publication $nomPub : une autre publication est passee avant (par exemple une mise a jour du build seul) ; rien n'est envoye. Celle-ci est a refaire sur la derniere publication")
        }
    }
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
    $script:reprise = "la meme commande : elle reprend ou elle en etait (la publication deja faite pour cet exe, main, puis le tag $tag, puis la release, puis refs/hnh/publie), sans second commit sur main"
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
    if ($pubGitHub) {
        # (1.6.0) La release porte la publication : creee en brouillon, ses fichiers un a un (le manifeste en dernier),
        # tout relu sur GitHub, puis publiee. Un fichier deja la avec la bonne taille (passage arrete plus tot) reste.
        $attendus = New-Object System.Collections.Generic.List[object]
        foreach ($x in $actifs) { $attendus.Add($x) }
        if ($Sources) { $attendus.Add([pscustomobject]@{ Nom = [IO.Path]::GetFileName($Sources).Replace(' ', '.'); Fichier = $Sources; Taille = (Get-Item -LiteralPath $Sources).Length; Quoi = 'code source de vodka.exe'; Sha = $script:shaSources }) }
        # (1.8.0) Le coop "avec archives" : les archives et COOP-SOURCES.txt avant le launcher ; la liste du coop apres lui
        # (signature d'abord), avant les manifestes : la release n'est publiee qu'avec tous ses fichiers.
        foreach ($x in $fichiersCoop) { if ($x.Nom -notlike 'hnh-coop-4joueurs.*') { $attendus.Add($x) } }
        $attendus.Add([pscustomobject]@{ Nom = 'HNH.Launcher.exe'; Fichier = $exe; Taille = [long]$tailleExe; Quoi = 'HNH Launcher.exe' })
        foreach ($x in $fichiersCoop) { if ($x.Nom -eq 'hnh-coop-4joueurs.sig') { $attendus.Add($x) } }
        foreach ($x in $fichiersCoop) { if ($x.Nom -eq 'hnh-coop-4joueurs.json') { $attendus.Add($x) } }
        foreach ($x in $autres) {
            $attendus.Add([pscustomobject]@{ Nom = $x.NomSig; Fichier = $x.Sig; Taille = (Get-Item -LiteralPath $x.Sig).Length; Quoi = 'signature' })
            $attendus.Add([pscustomobject]@{ Nom = $x.Nom; Fichier = $x.Json; Taille = (Get-Item -LiteralPath $x.Json).Length; Quoi = 'manifeste' })
        }
        $attendus.Add([pscustomobject]@{ Nom = 'hnh-publication.sig'; Fichier = $sigGh; Taille = (Get-Item -LiteralPath $sigGh).Length; Quoi = 'signature' })
        $attendus.Add([pscustomobject]@{ Nom = 'hnh-publication.json'; Fichier = $manifesteGh; Taille = (Get-Item -LiteralPath $manifesteGh).Length; Quoi = 'manifeste' })
        if ($null -eq $rel) {
            $c = Lancer $Gh @('release', 'create', $tag, '--repo', $Depot, '--title', ('HNH Launcher ' + $Version), '--notes-file', $notes, '--verify-tag', '--draft')
            if ($c -ne 0) { Arreter "gh release create a echoue (code $c) : main et le tag $tag sont sur GitHub" }
            Noter "6c. release $tag creee en brouillon : elle n'est publiee qu'avec tous ses fichiers"
            $rel = Lire-Release $tag
            if ($null -eq $rel) { Arreter "la release $tag est introuvable juste apres sa creation" }
        }
        $publiee = -not $rel.isDraft
        $deja = @{}
        foreach ($as in @($rel.assets)) { if ($as -and ($null -eq $as.state -or $as.state -eq 'uploaded')) { $deja[[string]$as.name] = [long]$as.size } }
        $envoyes = 0
        foreach ($x in $attendus) {
            if ($deja.ContainsKey($x.Nom) -and $deja[$x.Nom] -eq [long]$x.Taille) { continue }
            if ($publiee) { Arreter ("la release $tag est deja publiee sans " + $x.Nom + " (" + $x.Quoi + ") ou avec une autre taille : rien n'est remplace sur une release publiee") }
            if ($x.Nom -eq 'HNH.Launcher.exe') { Verifier-Exe 'juste avant gh release upload' }
            # (1.6.1, O3) Un contenu (nomme par son SHA-256) ou l'archive des sources : relu par son SHA-256 juste avant l'envoi.
            $shaAttendu = if ($x.PSObject.Properties['Sha'] -and $x.Sha) { [string]$x.Sha } elseif ([string]$x.Nom -match '^[0-9a-f]{64}$') { [string]$x.Nom } else { '' }
            if ($shaAttendu) {
                $shaVu = if (Test-Path -LiteralPath $x.Fichier) { (Get-FileHash -LiteralPath $x.Fichier -Algorithm SHA256).Hash.ToLowerInvariant() } else { 'absent' }
                if ($shaVu -ne $shaAttendu) { Arreter ($x.Quoi + ' (' + $x.Nom + ") a change depuis l'audit : sha256 $shaVu au lieu de $shaAttendu ; la release $tag reste en brouillon, rien d'autre n'est envoye") }
            }
            $spec = $x.Fichier + $(if ($x.Nom -eq 'HNH.Launcher.exe') { '#HNH Launcher.exe' } else { '' })
            $c = Lancer $Gh @('release', 'upload', $tag, $spec, '--repo', $Depot, '--clobber') -Muet
            if ($c -ne 0) { Arreter ("gh release upload a echoue (code $c) pour " + $x.Nom + ' (' + $x.Quoi + ') : ' + (Masquer ((@($script:Erreurs) + @($script:Sortie)) -join ' ')) + " ; la release $tag reste en brouillon") }
            $envoyes++
        }
        $rel = Lire-Release $tag
        if ($null -eq $rel) { Arreter "la release $tag a disparu pendant l'envoi" }
        $vusGh = @{}
        foreach ($as in @($rel.assets)) { if ($as -and ($null -eq $as.state -or $as.state -eq 'uploaded')) { $vusGh[[string]$as.name] = [long]$as.size } }
        $manquent = @($attendus | Where-Object { -not ($vusGh.ContainsKey($_.Nom) -and $vusGh[$_.Nom] -eq [long]$_.Taille) })
        if ($manquent.Count -gt 0) { Arreter ("la release $tag n'a pas tous ses fichiers sur GitHub (" + (($manquent | Select-Object -First 3 | ForEach-Object { $_.Nom }) -join ', ') + ") : elle reste en brouillon") }
        Noter ("6c. release ${tag} : " + $attendus.Count + ' fichiers sur GitHub (' + $envoyes + ' envoye(s) par ce passage) : ' + $actifs.Count + ' contenus de la publication ' + [string]$mGh.version + ', HNH.Launcher.exe (sha256 ' + $shaExe + '), signature, manifeste' + $(if ($Sources) { ', code source' } else { '' }))
        if ($rel.isDraft) {
            $c = Lancer $Gh @('release', 'edit', $tag, '--repo', $Depot, '--draft=false', '--latest')
            if ($c -ne 0) { Arreter "gh release edit --draft=false --latest a echoue (code $c) : la release $tag reste en brouillon, avec tous ses fichiers" }
            Noter "6c. release $tag publiee et marquee latest"
        }
        # (1.7.1, B1) Les launchers lisent releases/latest : la derniere release de GitHub doit etre celle-ci (5 ter a vu que
        # la derniere portait la precedente, ou celle-ci).
        $dern = @(Releases-GitHub | Where-Object { $_.isLatest }) | Select-Object -First 1
        if ($null -eq $dern -or [string]$dern.tagName -ne $tag) {
            $c = Lancer $Gh @('release', 'edit', $tag, '--repo', $Depot, '--latest')
            if ($c -ne 0) { Arreter "gh release edit --latest a echoue (code $c) : la release $tag est publiee, mais pas la derniere ; relancer la meme commande" }
            $dern = @(Releases-GitHub | Where-Object { $_.isLatest }) | Select-Object -First 1
        }
        if ($null -eq $dern -or [string]$dern.tagName -ne $tag) { Arreter ("la derniere release de GitHub n'est pas $tag (" + $(if ($dern) { [string]$dern.tagName } else { 'aucune' }) + ") : les launchers ne la verraient pas ; relancer la meme commande") }
        Noter "6d. la derniere release de GitHub est $tag : les launchers la trouvent"
        # (1.7.1, B1) La publication rangee dans maj-hnh\publications-github : la precedente de la suivante (publier-build.ps1
        # et publier.ps1 la cherchent la). Jamais dans la vraie racine pendant un essai.
        $nomPub = [string]$mGh.version
        $dpg = Join-Path $Racine 'maj-hnh\publications-github'
        $range = Join-Path $dpg $nomPub
        if ($essai -and [IO.Path]::GetFullPath($Racine).TrimEnd('\') -ieq 'C:\GTA6-PC') { Noter "6e. essai : rien n'est range dans la vraie racine" }
        elseif ([IO.Path]::GetFullPath($range).TrimEnd('\') -ieq $pubGitHub) { Noter "6e. publication deja rangee : $range" }
        elseif (Test-Path -LiteralPath $range) {
            $fr = Join-Path $range 'hnh-publication.json'
            if ((Test-Path -LiteralPath $fr) -and (Sha-Fichier $fr) -eq $script:shaPubGh) { Noter "6e. publication deja rangee : $range" }
            else { Noter "ATTENTION : $range existe avec un autre contenu : la publication n'y est pas rangee (a regarder)" }
        } else {
            New-Item -ItemType Directory -Force $dpg | Out-Null
            $tmp = $range + '.copie'
            if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force }
            Copy-Item -LiteralPath $pubGitHub -Destination $tmp -Recurse
            Rename-Item -LiteralPath $tmp -NewName $nomPub
            Noter "6e. publication rangee dans $range (la precedente de la suivante)"
        }
    } elseif ($null -eq $rel) {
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
Remettre-Environnement
exit 0
