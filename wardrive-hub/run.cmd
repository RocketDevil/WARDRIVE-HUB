@echo off
setlocal
cd /d "%~dp0"

echo.
echo   PURE WARDRIVE - UPLOADER HUB
echo   ----------------------------------------
echo.

if not exist "data\" mkdir "data\" 2>nul

set PORT=8787
if not "%WARDROVE_HUB_PORT%"=="" set PORT=%WARDROVE_HUB_PORT%

echo   Starte Server auf http://localhost:%PORT% ...
echo   Beenden mit Strg+C
echo.

start "" "http://localhost:%PORT%"

dotnet run --no-launch-profile --urls "http://localhost:%PORT%"

endlocal
