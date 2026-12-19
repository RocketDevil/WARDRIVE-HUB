@echo off
setlocal enabledelayedexpansion
cd /d "%~dp0"

REM ===================================================================
REM  Release build of the wardrive hub
REM  - the version is stamped during the publish (the csproj stays untouched)
REM  - self-contained publish (no .NET needed)
REM  - ZIP for distribution
REM  - version.json (update check) + flasher pages
REM
REM  Usage:  build-release.cmd 1.0.6 [release base] [version.json URL]
REM    e.g.  build-release.cmd 1.0.6 ^
REM             https://github.com/USER/REPO/releases/download ^
REM             https://USER.codeberg.page/REPO/version.json
REM
REM  Note: the package is uploaded as a GitHub release asset - GitHub has no
REM  size limit for assets, while Codeberg's API truncates them at about
REM  35 MB. The version.json stays on the pages branch and points at that
REM  asset (see wardrive-hub/README.md, "Distribution & updates").
REM ===================================================================

set "VER=%~1"
if "%VER%"=="" (
  echo.
  echo   Usage:  build-release.cmd 1.0.6
  echo.
  pause
  exit /b 1
)
set "RELEASE_BASE=%~2"
if "%RELEASE_BASE%"=="" set "RELEASE_BASE=https://github.com/USER/REPO/releases/download"
set "PAGES_URL=%~3"
if "%PAGES_URL%"=="" set "PAGES_URL=https://USER.codeberg.page/REPO/version.json"
set "ZIPURL=%RELEASE_BASE%/v%VER%/WardriveHub-%VER%.zip"

echo.
echo   Release build version %VER%
echo   ------------------------------------------
echo.

REM --- Remove the old release ---------------------------------
if exist "release" rmdir /s /q "release"
mkdir "release" 2>nul

REM --- Publish: self-contained, version stamped --------------
dotnet publish wardrive-hub.csproj -c Release -r win-x64 --self-contained true ^
  -p:Version=%VER% -p:InformationalVersion=%VER% -p:AssemblyVersion=%VER% ^
  -p:DebugType=none -o "release\WardriveHub"
if errorlevel 1 (
  echo   ERROR: publish failed.
  exit /b 1
)

REM --- Launcher files -------------------------------------------
for %%F in (run.cmd run-lan.cmd mock-server.cmd mock-server.ps1 README.md) do (
  if exist "%%F" copy /y "%%F" "release\WardriveHub\" >nul 2>&1
)
echo %VER%> "release\WardriveHub\VERSION.txt"

REM --- ZIP ----------------------------------------------------
powershell -NoProfile -Command "Compress-Archive -Path 'release\WardriveHub\*' -DestinationPath 'release\WardriveHub-%VER%.zip' -Force" >nul
if not exist "release\WardriveHub-%VER%.zip" (
  echo   ERROR: the ZIP could not be created.
  exit /b 1
)

REM --- version.json (update check) ----------------------------
echo {"version":"%VER%","url":"%ZIPURL%","notes":"Wardrive Hub %VER% (Release v%VER%)"}> "release\version.json"

REM --- Flasher (GitHub Pages) ---------------------------------
if exist "..\wardrive-flasher\" (
  echo {"version":"%VER%","url":"%ZIPURL%","notes":"Wardrive Hub %VER% (Release v%VER%)"}> "..\wardrive-flasher\version.json"
  echo   Flasher version.json updated.
)

echo.
echo   Done:
echo     release\WardriveHub\             (program folder, ready to start)
echo     release\WardriveHub-%VER%.zip    (update package)
echo     release\version.json             (update check, also for the page)
echo.
echo   The ZIP contains NO runtime data - that lives in
echo   %%APPDATA%%\WardriveHub\ and survives the update.
echo.
echo   Enter the update URL in the settings:
echo     %PAGES_URL%
echo.
pause
endlocal
