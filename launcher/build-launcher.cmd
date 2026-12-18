@echo off
rem Builds Leonida Nights with the C# compiler supplied with Windows.
rem   build-launcher.cmd            -> "Leonida Nights.exe" in the repository root
rem   build-launcher.cmd <out.exe>  -> that file instead (the release workflow, tests)
rem The same sources give the same program apart from its time stamp and GUID.
setlocal EnableDelayedExpansion
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo The .NET Framework 4 C# compiler was not found.
  exit /b 1
)
set "OUT=%~f1"
if "%OUT%"=="" set "OUT=%~dp0..\Leonida Nights.exe"
rem Each translation in lang\ goes into the program as the resource lang.<code>.json (Languages.cs).
set "RES="
for %%f in ("%~dp0lang\*.json") do set RES=!RES! "/resource:%%~ff,lang.%%~nf.json"
rem The ray-traced passes' pipelines the launcher skips: inside the program, so a launcher without the scripts folder beside it skips them too.
set RES=!RES! "/resource:%~dp0..\scripts\rt_off_hashes.txt,rt_off_hashes.txt"
rem Leonida Nights: the mandy installer for a player starting from nothing (Mandy.cs, InstallMandy).
set RES=!RES! "/resource:%~dp0installer-mandy.ps1,installer-mandy.ps1"
rem The Veille shell background: a night beach made for the launcher (Veille.cs).
set RES=!RES! "/resource:%~dp0plage.jpg,plage.jpg"
set RES=!RES! "/resource:%~dp0cockpit.jpg,cockpit.jpg"
set RES=!RES! "/resource:%~dp0voiture.jpg,voiture.jpg"
set RES=!RES! "/resource:%~dp0nights-background.png,nights-background.png"
set RES=!RES! "/resource:%~dp0nights-garage.png,nights-garage.png"
rem Our hidden game mod (Larp.cs, InstallMenuMod), copied into LARP\mods before each play; the Garage page sends it orders.
if not exist "%~dp0mod\leonida_menu.dll" (
  echo Missing launcher\mod\leonida_menu.dll. See the build instructions in README.md.
  exit /b 1
)
set RES=!RES! "/resource:%~dp0mod\leonida_menu.dll,leonida_menu.dll"
rem And the mandy update with our fixes (M, and once for a mandy built without them: Mandy.cs, UpdateMandyOurs).
rem In the repository it is beside launcher\ ; in C:\Games\VI\Notre lanceur\src\launcher, two folders up.
rem La nouvelle interface (WebUi.cs) : la page (launcher\ui) en un zip, et les trois fichiers du SDK WebView2, dans le programme.
set "UIZIP=%TEMP%\ln-ui-%RANDOM%.zip"
powershell -NoProfile -ExecutionPolicy Bypass -Command "Add-Type -AssemblyName System.IO.Compression.FileSystem; $s='%~dp0ui'; $z=[IO.Compression.ZipFile]::Open('%UIZIP%','Create'); Get-ChildItem $s -Recurse -File | ForEach-Object { $n=$_.FullName.Substring($s.Length+1).Replace('\','/'); [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z,$_.FullName,$n,'Optimal') }; $z.Dispose()"
if errorlevel 1 exit /b 1
set RES=!RES! "/resource:%UIZIP%,ui.zip" "/resource:%~dp0wv2\Core.dll,wv2.Core.dll" "/resource:%~dp0wv2\WinForms.dll,wv2.WinForms.dll" "/resource:%~dp0wv2\WebView2Loader.dll,wv2.WebView2Loader.dll"
set "MAJ=%~dp0..\Mettre-a-jour-mandy.ps1"
if not exist "%MAJ%" set "MAJ=%~dp0..\..\Mettre-a-jour-mandy.ps1"
set RES=!RES! "/resource:%MAJ%,Mettre-a-jour-mandy.ps1"
pushd "%~dp0" || exit /b 1
"%CSC%" /nologo /target:winexe /optimize+ /win32icon:"%~dp0icon.ico" /out:"%OUT%" ^
  /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:Microsoft.VisualBasic.dll ^
  /reference:System.Core.dll /reference:System.Data.dll /reference:System.Management.dll /reference:System.Web.Extensions.dll ^
  /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll ^
  "/reference:%~dp0wv2\Core.dll" "/reference:%~dp0wv2\WinForms.dll" !RES! ^
  "VIctoryLauncher.cs" "Widgets.cs" "SmoothMotion.cs" "AmdFluidMotion.cs" "Gpus.cs" "Saves.cs" "Setup.cs" "Session.cs" ^
  "Hardware.cs" "Updater.cs" "ReleaseKey.cs" "Reports.cs" "Custom.cs" "ShadersPage.cs" "SessionLogs.cs" "WhatsNew.cs" "HardwareStats.cs" "Cleanup.cs" "Storage.cs" "Agility.cs" "French.cs" "Languages.cs" "PcTest.cs" "Mandy.cs" "Leonida.cs" "LeonidaShell.cs" "VictoryAmd.cs" "AutoReport.cs" "GameStop.cs" "Larp.cs" "Hdr.cs" "Unelevated.cs" "Gamepad.cs" "Outils.cs" "Telemetry.cs" "WingetTools.cs" "ShaderCompiler.cs" "LiveTiles.cs" "OverlayHud.cs" "Dlls.cs" "AbTest.cs" "Fans.cs" "Extras.cs" "Veille.cs" "VeilleOptions.cs" "PocketIos.cs" "WebUi.cs"
set "BUILDERR=%errorlevel%"
popd
del "%UIZIP%" 2>nul
if not "%BUILDERR%"=="0" exit /b 1
if not exist "%OUT%" (
  echo Compiler reported success but the launcher executable is missing.
  exit /b 1
)
echo Built: "%OUT%"
