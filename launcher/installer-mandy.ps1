# Leonida Nights : installe mandy (ProjectLeonida/mandy) et ce qu'il lui faut, pour un joueur qui part de zéro.
# Lancé par le lanceur (Entrée quand mandy manque) ; chaque étape est sautée si elle est déjà faite. -En : en anglais.
#   1. Rust (rustup)                       winget Rustlang.Rustup
#   2. Outils de compilation C++ Microsoft  winget Microsoft.VisualStudio.2022.BuildTools (charge de travail VCTools)
#   3. mandy                               git clone, ou le ZIP de GitHub sans git
#   4. NVIDIA : DLSS (d3d12\Get-NVIDIA-DLSS.cmd) ; Windows 10 : D3D12 récent (d3d12\Get-D3D12.cmd)
#   5. AMD FSR 3 (génération d'images) : 2 DLL signées d'AMD, vérifiées par SHA-256
# Code de sortie 0 : mandy est prêt à être compilé (le lanceur enchaîne sur « Tout préparer »).
param(
    [Parameter(Mandatory = $true)][string]$Dest,
    [switch]$Nvidia,
    [switch]$Win10,
    [switch]$En
)
# Continue : PowerShell 5.1 prend la moindre ligne d'un outil sur stderr (rustup, git, winget) pour une erreur fatale.
# Chaque étape vérifie son résultat elle-même (Test-Path), et les téléchargements ont -ErrorAction Stop.
$ErrorActionPreference = 'Continue'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

function M($fr, $en) { if ($En) { $en } else { $fr } }
$Host.UI.RawUI.WindowTitle = M 'Leonida Nights - installation de mandy' 'Leonida Nights - installing mandy'
function Etape($n, $texte) { Write-Host ''; Write-Host ("[{0}/5] {1}" -f $n, $texte) -ForegroundColor Magenta }
function Ok($texte) { Write-Host "      OK  $texte" -ForegroundColor Green }
function Fin($code, $texte) {
    Write-Host ''
    Write-Host $texte -ForegroundColor $(if ($code -eq 0) { 'Green' } else { 'Red' })
    Write-Host ''
    Read-Host (M 'Appuie sur Entrée pour fermer cette fenêtre' 'Press Enter to close this window') | Out-Null
    exit $code
}
function Winget($id, $extra) {
    if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
        Fin 1 (M "winget est introuvable. Installe « Programme d'installation d'application » depuis le Microsoft Store, puis relance l'installation depuis Leonida Nights." "winget was not found. Install 'App Installer' from the Microsoft Store, then start the installation again from Leonida Nights.")
    }
    $wa = @('install', '--id', $id, '-e', '--accept-package-agreements', '--accept-source-agreements') + $extra
    & winget @wa
    # winget rend 0, ou un code « déjà installé » : on vérifie le résultat ensuite plutôt que le code.
}

Write-Host (M 'LEONIDA NIGHTS - installation de mandy' 'LEONIDA NIGHTS - installing mandy') -ForegroundColor Magenta
Write-Host (M 'Tout se fait tout seul. Windows peut te demander une autorisation (outils Microsoft) : accepte-la.' 'Everything happens by itself. Windows may ask for permission (Microsoft tools): accept it.')
Write-Host (M 'Compte de 15 à 45 minutes selon ta connexion. Tu peux laisser cette fenêtre travailler.' 'Allow 15 to 45 minutes depending on your connection. You can leave this window working.')

# 1. Rust
Etape 1 (M 'Rust (le langage dans lequel mandy est écrit)' 'Rust (the language mandy is written in)')
$cargoBin = Join-Path $env:USERPROFILE '.cargo\bin'
if (-not (Test-Path (Join-Path $cargoBin 'cargo.exe'))) {
    Winget 'Rustlang.Rustup' @('--silent')
    if (-not (Test-Path (Join-Path $cargoBin 'rustup.exe'))) { Fin 1 (M "Rust n'a pas pu être installé. Installe-le depuis https://rustup.rs puis relance." 'Rust could not be installed. Install it from https://rustup.rs then start again.') }
}
$env:Path = "$cargoBin;$env:Path"
& (Join-Path $cargoBin 'rustup.exe') default stable-msvc 2>&1 | Out-Null
Ok 'Rust'

# 2. Outils de compilation Microsoft (C++)
Etape 2 (M 'Outils de compilation C++ de Microsoft (Visual Studio Build Tools, plusieurs Go)' "Microsoft's C++ build tools (Visual Studio Build Tools, several GB)")
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
function VsCpp { (Test-Path $vswhere) -and [bool](& $vswhere -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath) }
if (-not (VsCpp)) {
    Winget 'Microsoft.VisualStudio.2022.BuildTools' @('--override', '--wait --passive --norestart --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended')
    if (-not (VsCpp)) { Fin 1 (M "Les outils de compilation Microsoft n'ont pas pu être installés (autorisation refusée ?). Relance l'installation depuis Leonida Nights." "Microsoft's build tools could not be installed (permission refused?). Start the installation again from Leonida Nights.") }
}
Ok (M 'outils de compilation' 'build tools')

# 3. mandy
Etape 3 (M 'mandy (téléchargement depuis github.com/ProjectLeonida/mandy)' 'mandy (download from github.com/ProjectLeonida/mandy)')
if (Test-Path (Join-Path $Dest 'scripts\play-d3d12.ps1')) {
    Ok (M 'déjà là' 'already there')
} else {
    New-Item -ItemType Directory -Force (Split-Path $Dest) | Out-Null
    if (Get-Command git -ErrorAction SilentlyContinue) {
        # Sans l'historique des gros fichiers : plus rapide, et « git pull » marche pour les mises à jour.
        & git clone --filter=blob:none https://github.com/ProjectLeonida/mandy.git $Dest
    } else {
        $zip = Join-Path $env:TEMP 'mandy-main.zip'; $tmp = Join-Path $env:TEMP 'mandy-main-extrait'
        Write-Host (M '      (git absent : téléchargement du ZIP, quelques minutes)' '      (no git: downloading the ZIP, a few minutes)')
        Invoke-WebRequest -Uri 'https://github.com/ProjectLeonida/mandy/archive/refs/heads/main.zip' -OutFile $zip -UseBasicParsing
        if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
        Expand-Archive $zip $tmp
        Move-Item (Get-ChildItem $tmp -Directory | Select-Object -First 1).FullName $Dest
        Remove-Item $zip, $tmp -Recurse -Force -ErrorAction SilentlyContinue
    }
    if (-not (Test-Path (Join-Path $Dest 'scripts\play-d3d12.ps1'))) { Fin 1 (M "mandy n'a pas pu être téléchargé (connexion ?). Relance l'installation depuis Leonida Nights." 'mandy could not be downloaded (connection?). Start the installation again from Leonida Nights.') }
    Ok $Dest
}

# 4. Fichiers propres à la carte et à Windows
Etape 4 (M 'Fichiers de ta carte graphique et de Windows' 'Files for your graphics card and Windows')
if ($Nvidia) { & cmd /c "`"$(Join-Path $Dest 'd3d12\Get-NVIDIA-DLSS.cmd')`" < nul"; Ok 'NVIDIA DLSS' } else { Ok (M 'rien à faire pour cette carte' 'nothing to do for this card') }
if ($Win10) { & cmd /c "`"$(Join-Path $Dest 'd3d12\Get-D3D12.cmd')`" < nul"; Ok (M 'Direct3D 12 récent pour Windows 10' 'newer Direct3D 12 for Windows 10') }

# 5. AMD FSR 3 (génération d'images x2, toutes les cartes) : les DLL signées d'AMD, vérifiées comme chez edupode.
Etape 5 (M "AMD FSR 3 (génération d'images), depuis le GitHub d'AMD" "AMD FSR 3 (frame generation), from AMD's GitHub")
$bin = Join-Path $Dest 'd3d12\amd-sdk\FidelityFX\bin'
$base = 'https://raw.githubusercontent.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK/v2.4.0/Kits/FidelityFX'
$files = [ordered]@{
    'amd_fidelityfx_loader_dx12.dll'          = 'E2191D3C0828BE45EB8AFFD4E3EC0378F2293ADC345B772A7170EDCF3B021ECB'
    'amd_fidelityfx_framegeneration_dx12.dll' = 'E6843252F58B0341A0D80F6A20BC0D840643EE95BC48C22CAC08745344577BB6'
}
New-Item -ItemType Directory -Force $bin | Out-Null
try {
    foreach ($name in $files.Keys) {
        $to = Join-Path $bin $name
        if ((Test-Path $to) -and (Get-FileHash $to -Algorithm SHA256).Hash -eq $files[$name]) { continue }
        Invoke-WebRequest -Uri "$base/signedbin/$name" -OutFile "$to.part" -UseBasicParsing -ErrorAction Stop
        if ((Get-FileHash "$to.part" -Algorithm SHA256).Hash -ne $files[$name]) { Remove-Item "$to.part" -Force; throw (M "$name n'est pas le fichier attendu" "$name is not the expected file") }
        Move-Item "$to.part" $to -Force
    }
    try { Invoke-WebRequest -Uri "$base/docs/license.md" -OutFile (Join-Path $bin 'amd-fidelityfx-license.md') -UseBasicParsing } catch { }
    Ok 'FSR 3'
} catch { Write-Host ((M "      FSR 3 non installé ({0}) : le jeu marche sans, sans la génération d'images." "      FSR 3 not installed ({0}): the game runs without it, with no frame generation.") -f $_.Exception.Message) -ForegroundColor Yellow }

Fin 0 (M "mandy est installé. Le lanceur enchaîne sur « Tout préparer » : la 1re fois, mandy se compile puis traduit les shaders (de 10 à 40 minutes, sans fenêtre de jeu). Ensuite, Entrée pour jouer." "mandy is installed. The launcher goes on with 'Prepare all': the first time, mandy builds itself then translates the shaders (10 to 40 minutes, with no game window). Then, Enter to play.")
