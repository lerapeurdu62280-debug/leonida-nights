@echo off
rem Builds Leonida Nights with the C# compiler supplied with Windows.
rem   build-launcher.cmd            -> "Leonida Nights.exe" in the repository root
rem   build-launcher.cmd <out.exe>  -> that file instead (the release workflow, tests)
rem /deterministic is not known to this compiler: the same sources give the same program apart
rem from its time stamp and GUID, which scripts\compare-launcher.ps1 leaves out when it compares.
setlocal EnableDelayedExpansion
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo The .NET Framework 4 C# compiler was not found.
  exit /b 1
)
set "OUT=%~1"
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
set "MAJ=%~dp0..\Mettre-a-jour-mandy.ps1"
if not exist "%MAJ%" set "MAJ=%~dp0..\..\Mettre-a-jour-mandy.ps1"
set RES=!RES! "/resource:%MAJ%,Mettre-a-jour-mandy.ps1"
"%CSC%" /nologo /target:winexe /optimize+ /win32icon:"%~dp0icon.ico" /out:"%OUT%" ^
  /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:Microsoft.VisualBasic.dll ^
  /reference:System.Core.dll /reference:System.Data.dll /reference:System.Management.dll /reference:System.Web.Extensions.dll ^
  /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll !RES! ^
  "%~dp0VIctoryLauncher.cs" "%~dp0Widgets.cs" "%~dp0SmoothMotion.cs" "%~dp0AmdFluidMotion.cs" "%~dp0Gpus.cs" "%~dp0Saves.cs" "%~dp0Setup.cs" "%~dp0Session.cs" ^
  "%~dp0Hardware.cs" "%~dp0Updater.cs" "%~dp0ReleaseKey.cs" "%~dp0Reports.cs" "%~dp0Custom.cs" "%~dp0ShadersPage.cs" "%~dp0SessionLogs.cs" "%~dp0WhatsNew.cs" "%~dp0HardwareStats.cs" "%~dp0Cleanup.cs" "%~dp0Storage.cs" "%~dp0Agility.cs" "%~dp0French.cs" "%~dp0Languages.cs" "%~dp0PcTest.cs" "%~dp0Mandy.cs" "%~dp0Leonida.cs" "%~dp0LeonidaShell.cs" "%~dp0VictoryAmd.cs" "%~dp0AutoReport.cs" "%~dp0GameStop.cs" "%~dp0Larp.cs" "%~dp0Outils.cs" "%~dp0Telemetry.cs" "%~dp0WingetTools.cs" "%~dp0ShaderCompiler.cs" "%~dp0LiveTiles.cs" "%~dp0OverlayHud.cs" "%~dp0Dlls.cs" "%~dp0AbTest.cs" "%~dp0Fans.cs" "%~dp0Extras.cs" "%~dp0Veille.cs" "%~dp0VeilleOptions.cs" "%~dp0PocketIos.cs"
if errorlevel 1 exit /b 1
echo Built: "%OUT%"
