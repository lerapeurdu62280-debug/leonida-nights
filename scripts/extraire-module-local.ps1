param([Parameter(Mandatory=$true)][string]$Launcher)
$ErrorActionPreference = 'Stop'
$expected = '4412C2914907D3F5AC33C67FF7ECF1B0D0E55E0AA7DA56323B2B9E2D441A4C36'
$inputPath = (Resolve-Path -LiteralPath $Launcher).Path
$assembly = [Reflection.Assembly]::ReflectionOnlyLoadFrom($inputPath)
$stream = $assembly.GetManifestResourceStream('leonida_menu.dll')
if ($null -eq $stream) { throw 'Ce lanceur ne contient pas la ressource leonida_menu.dll.' }
try {
    $buffer = New-Object IO.MemoryStream
    try { $stream.CopyTo($buffer); $bytes = $buffer.ToArray() } finally { $buffer.Dispose() }
} finally { $stream.Dispose() }
$sha = [Security.Cryptography.SHA256]::Create()
try { $hash = [BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-', '') } finally { $sha.Dispose() }
if ($hash -ne $expected) { throw "Empreinte inattendue : $hash. Aucun fichier modifie." }
$directory = Join-Path $PSScriptRoot '..\launcher\mod'
$target = Join-Path $directory 'leonida_menu.dll'
if (Test-Path -LiteralPath $target) {
    if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $expected) { throw 'Un module different existe deja : aucun fichier remplace.' }
    Write-Host 'Le module attendu est deja present.'
    return
}
New-Item -ItemType Directory -Path $directory -Force | Out-Null
[IO.File]::WriteAllBytes([IO.Path]::GetFullPath($target), $bytes)
Write-Host "Module extrait : $target"
