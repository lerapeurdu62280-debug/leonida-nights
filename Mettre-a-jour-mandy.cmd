@echo off
rem Notre lanceur : met mandy a jour avec nos correctifs et recompile leonida.exe.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Mettre-a-jour-mandy.ps1" %*
pause
