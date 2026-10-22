@echo off
setlocal enabledelayedexpansion
cd /d "%~dp0"

REM ===================================================================
REM  PURE WARDRIVE - UPLOADER HUB
REM
REM  - bindet auf BEIDEN Loopback-Adressen (127.0.0.1 und [::1]):
REM    Firefox versucht zuerst IPv6 und blieb sonst bei
REM    "keine Verbindung" haengen.
REM  - der Browser oeffnet erst, wenn der Server wirklich antwortet
REM  - ein Update kann die self-contained-Exe hinterlassen haben, der
REM    Build erzeugt den Apphost aber nur neu, wenn er fehlt
REM ===================================================================

echo.
echo   PURE WARDRIVE - UPLOADER HUB
echo   ----------------------------------------
echo.

if not exist "data\" mkdir "data\" 2>nul

set PORT=8787
if not "%WARDROVE_HUB_PORT%"=="" set PORT=%WARDROVE_HUB_PORT%

REM --- laeuft schon eine Instanz? ---------------------------------
curl -s -o nul --max-time 3 "http://127.0.0.1:%PORT%/api/version"
if not errorlevel 1 (
  echo   Port %PORT% is already in use - the hub is running.
  echo   Opening the browser on the running instance.
  echo.
  start "" "http://localhost:%PORT%"
  exit /b 0
)

echo   Starting server on http://localhost:%PORT% ...
echo   Quit with Ctrl+C
echo.

REM --- Build-Ausgabe auffrischen (siehe Kopf) ---------------------
REM Nach einem Update liegt die self-contained-Version der App im
REM Build-Ordner. Deren hostfxr.dll/coreclr.dll hijacken den normalen
REM Apphost ("No frameworks were found"). hostfxr.dll ist deshalb das
REM Kennzeichen: wenn es da liegt, wird der Ordner einmal geleert und
REM neu gebaut.
if exist "bin\Debug\net8.0\hostfxr.dll" (
  echo   Build-Ordner wird einmal neu aufgebaut ...
  rmdir /s /q "bin\Debug\net8.0" >nul 2>&1
)

REM --- Browser erst oeffnen, wenn der Server wirklich antwortet ---
start "" /b powershell -NoProfile -WindowStyle Hidden -Command ^
  "$u='http://localhost:%PORT%'; for($i=0;$i -lt 120;$i++){ try { Invoke-WebRequest -UseBasicParsing -TimeoutSec 2 $u | Out-Null; Start-Process $u; break } catch { Start-Sleep -Milliseconds 500 } }"

dotnet run --no-launch-profile --urls "http://127.0.0.1:%PORT%;http://[::1]:%PORT%"

endlocal
