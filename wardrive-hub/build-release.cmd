@echo off
setlocal enabledelayedexpansion
cd /d "%~dp0"

REM ===================================================================
REM  Release-Build des Wardrive Hubs
REM  - Version wird beim Publish gestempelt (csproj bleibt unberuehrt)
REM  - self-contained Publish (kein .NET noetig)
REM  - ZIP fuer die Verteilung
REM  - version.json (Update-Check) + Flasher-Seiten
REM
REM  Aufruf:  build-release.cmd 1.0.1 [Release-Basis] [version.json-URL]
REM    z.B.   build-release.cmd 1.0.1 ^
REM             https://github.com/USER/REPO/releases/download ^
REM             https://USER.github.io/REPO/version.json
REM ===================================================================

set "VER=%~1"
if "%VER%"=="" (
  echo.
  echo   Aufruf:  build-release.cmd 1.0.0
  echo.
  pause
  exit /b 1
)
set "RELEASE_BASE=%~2"
if "%RELEASE_BASE%"=="" set "RELEASE_BASE=https://github.com/USER/REPO/releases/download"
set "PAGES_URL=%~3"
if "%PAGES_URL%"=="" set "PAGES_URL=https://USER.github.io/REPO/version.json"
set "ZIPURL=%RELEASE_BASE%/v%VER%/WardriveHub-%VER%.zip"

echo.
echo   Release-Build Version %VER%
echo   ------------------------------------------
echo.

REM --- Altes Release entfernen ---------------------------------
if exist "release" rmdir /s /q "release"
mkdir "release" 2>nul

REM --- Publish: self-contained, Version gestempelt --------------
dotnet publish wardrive-hub.csproj -c Release -r win-x64 --self-contained true ^
  -p:Version=%VER% -p:InformationalVersion=%VER% -p:AssemblyVersion=%VER% ^
  -p:DebugType=none -o "release\WardriveHub"
if errorlevel 1 (
  echo   FEHLER: Publish fehlgeschlagen.
  exit /b 1
)

REM --- Startdateien -------------------------------------------
for %%F in (run.cmd run-lan.cmd mock-server.cmd mock-server.ps1 README.md) do (
  if exist "%%F" copy /y "%%F" "release\WardriveHub\" >nul 2>&1
)
echo %VER%> "release\WardriveHub\VERSION.txt"

REM --- ZIP ----------------------------------------------------
powershell -NoProfile -Command "Compress-Archive -Path 'release\WardriveHub\*' -DestinationPath 'release\WardriveHub-%VER%.zip' -Force" >nul
if not exist "release\WardriveHub-%VER%.zip" (
  echo   FEHLER: ZIP konnte nicht erstellt werden.
  exit /b 1
)

REM --- version.json (Update-Check) ----------------------------
echo {"version":"%VER%","url":"%ZIPURL%","notes":"Wardrive Hub %VER% (Release v%VER%)"}> "release\version.json"

REM --- Flasher (GitHub Pages) ---------------------------------
if exist "..\wardrive-flasher\" (
  echo {"version":"%VER%","url":"%ZIPURL%","notes":"Wardrive Hub %VER% (Release v%VER%)"}> "..\wardrive-flasher\version.json"
  echo   Flasher-version.json aktualisiert.
)

echo.
echo   Fertig:
echo     release\WardriveHub\             (Programmordner, startbar)
echo     release\WardriveHub-%VER%.zip    (Update-Paket)
echo     release\version.json             (Update-Check, auch fuer die Page)
echo.
echo   Die ZIP enthaelt KEINE Laufzeitdaten - die liegen in
echo   %%APPDATA%%\WardriveHub\ und bleiben beim Update erhalten.
echo.
echo   Update-URL in den Einstellungen eintragen:
echo     %PAGES_URL%
echo.
pause
endlocal
