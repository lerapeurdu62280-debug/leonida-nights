# Leonida Nights : prépare les fichiers d'une release que les lanceurs installés prennent tout seuls.
#   .\signer-release.ps1 -Version 1.0.3 -Exe "C:\...\Leonida Nights.exe" -Out <dossier> [-Notes "..."]
# Écrit dans <dossier> : Leonida-Nights.exe, manifest.json (version, adresse, SHA-256, taille) et manifest.sig
# (RSA-SHA256 par la clé privée de nouvelle-cle-release.ps1). Les trois vont dans la release vVersion.
# Le lanceur (Updater.cs) n'installe que si la signature et le SHA-256 correspondent.
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$Exe,
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$Notes = '',
    [string]$Repo = 'lerapeurdu62280-debug/leonida-nights'
)
$ErrorActionPreference = 'Stop'
$priv = Join-Path $env:USERPROFILE '.leonida-nights\cle-release-privee.xml'
if (-not (Test-Path $priv)) { throw "Clé privée introuvable : $priv" }
New-Item -ItemType Directory -Force $Out | Out-Null
$asset = Join-Path $Out 'Leonida-Nights.exe'
Copy-Item $Exe $asset -Force
$file = [ordered]@{
    name   = 'Leonida Nights.exe'
    url    = "https://github.com/$Repo/releases/download/v$Version/Leonida-Nights.exe"
    sha256 = (Get-FileHash $asset -Algorithm SHA256).Hash.ToLowerInvariant()
    size   = (Get-Item $asset).Length
}
$json = [ordered]@{ version = $Version; notes = $Notes; files = @($file) } | ConvertTo-Json -Depth 4
$bytes = New-Object System.Text.UTF8Encoding $false
$data = $bytes.GetBytes($json)
[IO.File]::WriteAllBytes((Join-Path $Out 'manifest.json'), $data)
$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider
$rsa.FromXmlString([IO.File]::ReadAllText($priv))
$sig = $rsa.SignData($data, 'SHA256')
[IO.File]::WriteAllText((Join-Path $Out 'manifest.sig'), [Convert]::ToBase64String($sig))
# Contrôle : la signature se vérifie avec la seule moitié publique, comme dans le lanceur.
$pub = New-Object System.Security.Cryptography.RSACryptoServiceProvider
$pub.FromXmlString($rsa.ToXmlString($false))
if (-not $pub.VerifyData($data, 'SHA256', $sig)) { throw 'La signature ne se vérifie pas.' }
Write-Host "Prêt dans $Out : Leonida-Nights.exe, manifest.json, manifest.sig (signature vérifiée)"
