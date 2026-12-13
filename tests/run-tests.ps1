$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$out = Join-Path $repo '.test-output'
$ui = Join-Path $out 'ui-fixture'
$engine = Join-Path $out 'engine'
New-Item -ItemType Directory -Force -Path (Join-Path $engine 'bin') | Out-Null
New-Item -ItemType Directory -Force -Path $ui | Out-Null
Set-Content -LiteralPath (Join-Path $engine 'bin/larp.exe') -Value 'test fixture; never executed'
$csc = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
if (!(Test-Path -LiteralPath $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe' }
$launcher = Join-Path $out 'Leonida Nights.exe'
& (Join-Path $repo 'launcher/build-launcher.cmd') $launcher
if ($LASTEXITCODE -ne 0) { throw 'Launcher build failed.' }
foreach ($test in @('TestLarp','TestExtras')) {
    & $csc /nologo /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "/out:$out\$test.exe" (Join-Path $PSScriptRoot ($test + '.cs'))
    if ($LASTEXITCODE -ne 0) { throw "Test build failed: $test" }
}
& $csc /nologo /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "/out:$ui\TestVeille.exe" (Join-Path $PSScriptRoot 'TestVeille.cs')
if ($LASTEXITCODE -ne 0) { throw 'Test build failed: TestVeille' }
& (Join-Path $out 'TestLarp.exe') $launcher (Join-Path $out 'settings') $engine
if ($LASTEXITCODE -ne 0) { throw 'LARP integration test failed.' }
& (Join-Path $out 'TestExtras.exe') $launcher
if ($LASTEXITCODE -ne 0) { throw 'Extras test failed.' }
& (Join-Path $ui 'TestVeille.exe') $launcher
if ($LASTEXITCODE -ne 0) { throw 'Launcher interface test failed.' }
Write-Host 'All tests passed. No game was launched.'
