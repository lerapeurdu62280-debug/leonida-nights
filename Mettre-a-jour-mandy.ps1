# Notre lanceur : met mandy à jour avec nos correctifs par-dessus, recompile leonida.exe et le met en place.
#   Mettre-a-jour-mandy.ps1               récupère main de ProjectLeonida/mandy + nos correctifs, compile, installe
#   Mettre-a-jour-mandy.ps1 -SansInstaller compile seulement (l'exe en place ne change pas)
# Un correctif qui ne s'applique plus (conflit) arrête tout : l'exe en place reste celui d'avant.
param([switch]$SansInstaller)
$ErrorActionPreference = 'Stop'

$repo = Join-Path $env:LOCALAPPDATA 'AmericasLauncher\sources\mandy'   # le clone que le jeu utilise (play-d3d12.ps1)
$wt   = 'G:\Depots\mandy-notre'                                        # notre copie de travail, compilée ici (SSD G:)
if (-not (Test-Path $wt)) { $wt = Join-Path (Split-Path $repo) 'mandy-notre' }   # ailleurs : à côté du clone de mandy
$dest = Join-Path $repo 'd3d12\target\diag\leonida.exe'
$journal = Join-Path $PSScriptRoot 'maj-mandy.log'

# Nos correctifs, dans l'ordre. merge = branche suivie à jour à chaque fois ; pick = commit figé.
$correctifs = @(
    # #2670 remis sur main le 02/12 (conflit host.rs résolu : reaper de main + recycle_landed et préludes en réserve de #2670) : branche notre/2670 du fork (la modifier = la repousser sur le fork).
    @{ Nom = '#2670 segment aperture RDNA2 (device lost)'; Type = 'merge'; Ref = 'refs/remotes/fork/notre/2670' }
    @{ Nom = 'unjitter (image qui tremble)';             Type = 'merge'; Ref = 'refs/remotes/fork/d3d12/stretch-unjitter' }
    @{ Nom = '#2774 dossier pipelines au 1er lancement';  Type = 'merge'; Ref = 'refs/remotes/fork/fix/warm-first-run-pipelines-dir' }
    # Les 3 commits FSR, remis sur main le 01/12 (conflit resource.rs résolu) : branche notre/fsr du fork.
    @{ Nom = 'FSR 3.1 (redirection FidelityFX + LEONIDA_FSR_VERSION)'; Type = 'merge'; Ref = 'refs/remotes/fork/notre/fsr' }
)

function Dire($t) { $l = "{0:yyyy-MM-dd HH:mm:ss}  {1}" -f (Get-Date), $t; Write-Host $l; Add-Content -Path $journal -Value $l -Encoding utf8 }
# (PowerShell 5.1 fait d'une ligne de git sur stderr une erreur fatale sous Stop : Continue le temps de l'appel.)
function G { $ErrorActionPreference = 'Continue'; & git -C $wt -c user.name='Notre lanceur' -c user.email='notre-lanceur@localhost' @args 2>&1 | ForEach-Object { "$_" } | Add-Content -Path $journal -Encoding utf8; if ($LASTEXITCODE -ne 0) { throw "git $args : code $LASTEXITCODE" } }
function Essai { $ErrorActionPreference = 'Continue'; & git -C $wt -c user.name='Notre lanceur' -c user.email='notre-lanceur@localhost' @args 2>&1 | ForEach-Object { "$_" } | Add-Content -Path $journal -Encoding utf8; return $LASTEXITCODE -eq 0 }
function Recuperer { $ErrorActionPreference = 'Continue'; & git -C $repo fetch -q @args 2>&1 | ForEach-Object { "$_" } | Add-Content -Path $journal -Encoding utf8; if ($LASTEXITCODE -ne 0) { throw "fetch $args impossible (internet ?)" } }

Dire '--- mise à jour de mandy'
if (-not (Test-Path (Join-Path $repo '.git'))) { Dire "mandy n'est pas un clone git ($repo) : réinstalle-le depuis Leonida Nights avec git installé."; exit 1 }
# Rust tout juste installé par le lanceur : cargo n'est pas encore dans le PATH de cette fenêtre.
$cargo = if ($env:CARGO_HOME) { Join-Path $env:CARGO_HOME 'bin' } else { Join-Path $env:USERPROFILE '.cargo\bin' }
if ((Test-Path $cargo) -and ($env:PATH -notlike "*$cargo*")) { $env:PATH = "$cargo;$env:PATH" }
if (-not (Get-Command cargo -ErrorAction SilentlyContinue)) { Dire "Rust (cargo) est introuvable : installe mandy depuis Leonida Nights, il installe Rust."; exit 1 }
Recuperer origin main
# Un clone fait par le lanceur (installer-mandy.ps1) n'a que ProjectLeonida : nos branches viennent de notre fork.
if (-not (& git -C $repo remote | Where-Object { $_ -eq 'fork' })) { & git -C $repo remote add fork https://github.com/lerapeurdu62280-debug/mandy.git }
Recuperer fork

if (-not (Test-Path $wt)) { $ErrorActionPreference = 'Continue'; & git -C $repo worktree prune 2>&1 | Out-Null; & git -C $repo worktree add -q --detach $wt origin/main 2>&1 | Out-Null; $ErrorActionPreference = 'Stop'; if (-not (Test-Path $wt)) { throw 'worktree impossible' } }
# La copie de travail repart de zéro sur main à chaque fois (rien d'autre ne doit y vivre).
if (Essai rev-parse -q --verify MERGE_HEAD) { Essai merge --abort | Out-Null }
if (Essai rev-parse -q --verify CHERRY_PICK_HEAD) { Essai cherry-pick --abort | Out-Null }
G reset -q --hard
G clean -qfd -e target
G checkout -q --detach origin/main   # sans branche : deux copies de travail ne se gênent pas
Dire ("main = {0}" -f (& git -C $wt log -1 --format='%h %cd' --date=format:'%d/%m %H:%M'))

# Un conflit seulement dans des .md (la doc, pas compilée) : on garde notre version et on continue.
function DocSeulement($suite) {
    $ErrorActionPreference = 'Continue'
    $fichiers = @(& git -C $wt diff --name-only --diff-filter=U)
    if ($fichiers.Count -eq 0 -or @($fichiers | Where-Object { $_ -notlike '*.md' }).Count -gt 0) { return $false }
    if (-not (Essai checkout --ours -- @fichiers)) { return $false }
    if (-not (Essai add -- @fichiers)) { return $false }
    Dire ("    conflit de doc seulement ({0}) : version d'avant gardée" -f ($fichiers -join ', '))
    return (Essai -c core.editor=true @suite)
}

foreach ($c in $correctifs) {
    if (Essai merge-base --is-ancestor $c.Ref origin/main) { Dire ("  déjà dans main : {0}" -f $c.Nom); continue }
    if ($c.Type -eq 'merge') {
        if (-not (Essai merge -q --no-edit $c.Ref) -and -not (DocSeulement @('commit', '--no-edit'))) { Essai merge --abort | Out-Null; Dire ("  CONFLIT : {0} ({1}). Rien n'est installé." -f $c.Nom, $c.Ref); exit 2 }
    } else {
        # --empty=drop : un correctif déjà repris dans main (sous un autre commit) est sauté.
        if (-not (Essai cherry-pick --empty=drop $c.Ref) -and -not (DocSeulement @('cherry-pick', '--continue'))) { Essai cherry-pick --abort | Out-Null; Dire ("  CONFLIT : {0} ({1}). Rien n'est installé." -f $c.Nom, $c.Ref); exit 2 }
    }
    Dire ("  appliqué : {0}" -f $c.Nom)
}

Dire 'compilation (plusieurs minutes)...'
$ErrorActionPreference = 'Continue'
# Les fichiers DLSS sont dans le clone (Get-NVIDIA-DLSS.cmd) : sans eux ici, play-nvidia.ps1 recompilerait le clone sans nos correctifs.
& (Join-Path $wt 'd3d12\scripts\build-nvidia.ps1') -DlssSdk (Join-Path $repo 'd3d12\nvidia-sdk\DLSS') *>&1 | ForEach-Object { "$_" } | Add-Content -Path $journal -Encoding utf8
$ErrorActionPreference = 'Stop'
$neuf = Join-Path $wt 'd3d12\target\diag\leonida.exe'
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $neuf)) { Dire "ÉCHEC de la compilation (voir $journal). Rien n'est installé."; exit 3 }
Dire "compilé : $neuf"

if ($SansInstaller) { Dire 'installation sautée (-SansInstaller).'; exit 0 }
if (Get-Process leonida -ErrorAction SilentlyContinue) { Dire 'Le jeu tourne : ferme-le puis relance ce script.'; exit 4 }
$copie = "$dest.avant-maj-{0:yyyyMMdd-HHmm}" -f (Get-Date)
if (Test-Path $dest) { Copy-Item $dest $copie }
Copy-Item $neuf $dest -Force
# Les 2 dernières copies faites ici suffisent (20 Mo chacune) ; les autres sauvegardes de l'exe ne sont pas touchées.
Get-ChildItem "$dest.avant-maj-*" | Sort-Object LastWriteTime -Descending | Select-Object -Skip 2 | Remove-Item -Force
# built-with.txt dit à play-nvidia.ps1 si l'exe a DLSS : le sien périmé le ferait recompiler.
Copy-Item (Join-Path $wt 'd3d12\target\diag\built-with.txt') (Join-Path $repo 'd3d12\target\diag\built-with.txt') -Force
# Les scripts de mandy (play-d3d12.ps1, ses options) vont avec l'exe : le clone passe sur la version compilée.
# Ce que le clone avait de modifié à la main est d'abord gardé dans un .patch à côté du journal.
$ErrorActionPreference = 'Continue'
$local = & git -C $repo diff HEAD 2>$null
if ($local) { $patch = Join-Path $PSScriptRoot ("mandy-modifs-locales-{0:yyyyMMdd-HHmm}.patch" -f (Get-Date)); $local | Set-Content -Path $patch -Encoding utf8; Dire "modifications locales du clone gardées : $patch" }
& git -C $repo checkout -q -f --detach (& git -C $wt rev-parse HEAD) 2>&1 | ForEach-Object { "$_" } | Add-Content -Path $journal -Encoding utf8
if ($LASTEXITCODE -ne 0) { Dire "les scripts de mandy n'ont pas pu suivre (voir $journal) : l'exe est installé quand même." }
$ErrorActionPreference = 'Stop'
# Leonida Nights voit à ce fichier que ce leonida.exe a nos correctifs (Mandy.cs, UpgradeMandyOnce).
Set-Content -Path (Join-Path $repo 'd3d12\target\diag\notre-version.txt') -Value ("main {0}, installé le {1:dd/MM/yyyy HH:mm}" -f (& git -C $wt rev-parse --short origin/main), (Get-Date)) -Encoding utf8
Dire "installé. L'ancien exe est gardé : $copie"
