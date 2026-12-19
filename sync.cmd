@echo off
setlocal enabledelayedexpansion
cd /d "%~dp0"

REM ===================================================================
REM  Sync auf beide Forges
REM   - Codeberg = Haupthost  (Codeberg Pages + Releases)
REM   - GitHub   = Spiegel   (GitHub Pages + Releases, eigenes Release)
REM  Beide bekommen denselben Stand; der Hub prueft sein Update-URL
REM  gegen einen der beiden version.json.
REM
REM  Aufruf:  sync.cmd
REM ===================================================================

echo.
echo   Sync nach Codeberg (Haupthost) ...
echo   ----------------------------------------
git push codeberg main
if errorlevel 1 echo   FEHLER: Codeberg-Push fehlgeschlagen
git push codeberg pages
if errorlevel 1 echo   FEHLER: Codeberg-Push (pages) fehlgeschlagen

echo.
echo   Sync nach GitHub (Spiegel) ...
echo   ----------------------------------------
git push origin main
if errorlevel 1 echo   FEHLER: GitHub-Push fehlgeschlagen (Konto gesperrt? dann spaeter erneut)
git push origin pages
if errorlevel 1 echo   FEHLER: GitHub-Push (pages) fehlgeschlagen

echo.
echo   Stand ...
echo   ----------------------------------------
for /f "tokens=*" %%a in ('git log --oneline -1') do echo   HEAD      : %%a
for /f "tokens=*" %%a in ('git rev-parse --short codeberg/main 2^>nul') do echo   codeberg : %%a
for /f "tokens=*" %%a in ('git rev-parse --short origin/main 2^>nul') do echo   github  : %%a

echo.
echo   Erreichbarkeit ...
echo   ----------------------------------------
echo   (erwartet: Codeberg-Pages version.json 200,
echo    GitHub-Release-ZIP 200, GitHub-Seite 200)
echo   Achtung: die ZIP-URL enthaelt die Version - bei jedem
echo   Release auf die neue Nummer anpassen.
for %%U in (
  https://rocketdevil.codeberg.page/WARDRIVE-HUB/version.json
  https://github.com/RocketDevil/WARDRIVE-HUB/releases/download/v1.0.6/WardriveHub-1.0.6.zip
  https://github.com/RocketDevil/WARDRIVE-HUB
) do (
  curl -s -o nul -w "  %%U  ->  %%{http_code}\n" --max-time 25 -L %%U
)

echo.
pause
endlocal
