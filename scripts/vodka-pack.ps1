# Fabrique le paquet VODKA complet du lanceur (VODKA + ses composants officiels) et le publie dans la release vodka-<tag>.
#   .\vodka-pack.ps1            -> dernière version de skuza-oss/vodka
#   .\vodka-pack.ps1 -Tag v0.6.3
# Écrit ensuite le tag et l'empreinte dans launcher\Outils.cs : il reste à publier le lanceur (il installe la nouvelle version tout seul).
param([string]$Tag = '', [string]$Repo = 'lerapeurdu62280-debug/leonida-nights')
$ErrorActionPreference = 'Stop'
if (!$Tag) { $Tag = (gh release view -R skuza-oss/vodka --json tagName --jq .tagName) }
$work = Join-Path $env:TEMP ('vodka-pack-' + $Tag); if (Test-Path $work) { Remove-Item -Recurse -Force $work }
New-Item -ItemType Directory -Force $work | Out-Null
gh release download $Tag -R skuza-oss/vodka -p vodka-win64.zip -p SHA256SUMS.txt -D $work
if ($LASTEXITCODE -ne 0) { throw "VODKA $Tag introuvable." }
$want = ((Get-Content (Join-Path $work 'SHA256SUMS.txt')) | Where-Object { $_ -match 'vodka-win64\.zip' } | Select-Object -First 1).Split(' ')[0].ToLower()
$got = (Get-FileHash (Join-Path $work 'vodka-win64.zip') -Algorithm SHA256).Hash.ToLower()
if (!$want -or $want -ne $got) { throw 'vodka-win64.zip : empreinte SHA-256 différente de SHA256SUMS.txt.' }
$bin = Join-Path $work 'pack\bin'
Expand-Archive (Join-Path $work 'vodka-win64.zip') $bin
if (!(Test-Path (Join-Path $bin 'vodka.exe'))) { throw 'vodka.exe absent du zip.' }
& (Join-Path $bin 'scripts\get-runtimes.ps1') -Destination $bin -Components @('D3D12','DLSS','Streamline','MFG','FSR','SDL3')
foreach ($f in 'D3D12\D3D12Core.dll', 'SDL3.dll') { if (!(Test-Path (Join-Path $bin $f))) { throw "composant manquant : $f" } }
Set-Content (Join-Path $work 'pack\BUILD.txt') "VODKA $Tag`r`nhttps://github.com/skuza-oss/vodka" -Encoding ASCII
$zip = Join-Path $work 'vodka-pack.zip'
Compress-Archive (Join-Path $work 'pack\*') $zip
$sha = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
$rel = "vodka-$Tag"
$ErrorActionPreference = 'Continue'
gh release view $rel -R $Repo 2>&1 | Out-Null
if ($LASTEXITCODE -eq 0) { gh release upload $rel $zip -R $Repo --clobber }
else { gh release create $rel $zip -R $Repo --latest=false --title "VODKA $Tag (paquet du lanceur)" --notes "VODKA $Tag de skuza-oss/vodka (GPL-3.0, sources : https://github.com/skuza-oss/vodka/tree/$Tag) avec ses composants officiels (DirectX 12 Agility SDK, DLSS, Streamline, MFG-Unlocker, FSR, SDL3 ; licences dans le zip). Installé tout seul par le lanceur Leonida Nights sur les cartes NVIDIA RTX.`n`nEI S.O.S INFO LUDO" }
if ($LASTEXITCODE -ne 0) { throw 'publication du paquet impossible.' }
$ErrorActionPreference = 'Stop'
$cs = Join-Path $PSScriptRoot '..\launcher\Outils.cs'
$t = [IO.File]::ReadAllText($cs)
$t = [regex]::Replace($t, 'VodkaTag = "[^"]*"', "VodkaTag = `"$Tag`"")
$t = [regex]::Replace($t, 'VodkaPackSha = "[^"]*"', "VodkaPackSha = `"$sha`"")
$exeSha = (Get-FileHash (Join-Path $bin 'vodka.exe') -Algorithm SHA256).Hash.ToLower()
$t = [regex]::Replace($t, 'VodkaExeSha = "[^"]*"', "VodkaExeSha = `"$exeSha`"")
[IO.File]::WriteAllText($cs, $t, (New-Object Text.UTF8Encoding $false))
"Paquet $rel publié : $([math]::Round((Get-Item $zip).Length / 1MB)) Mo, SHA-256 $sha"
