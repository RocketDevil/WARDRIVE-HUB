@echo off
setlocal enabledelayedexpansion
cd /d "%~dp0"

REM ===================================================================
REM  PURE WARDRIVE - UPLOADER HUB  (LAN access)
REM
REM  - "*" bindet alle Netzwerkkarten (IPv4 und IPv6), damit der Hub
REM    auch aus dem WLAN erreichbar ist
REM  - der Browser oeffnet erst, wenn der Server wirklich antwortet
REM ===================================================================

echo.
echo   PURE WARDRIVE - UPLOADER HUB  (LAN access)
echo   ----------------------------------------
echo.
echo   The server listens on all network cards so that you can
echo   reach it from your phone on the same network:
echo.
echo     http://%COMPUTERNAME%.local:8787
echo.

if not exist "data\" mkdir "data\" 2>nul

set PORT=8787
if not "%WARDROVE_HUB_PORT%"=="" set PORT=%WARDROVE_HUB_PORT%

curl -s -o nul --max-time 3 "http://127.0.0.1:%PORT%/api/version"
if not errorlevel 1 (
  echo   Port %PORT% is already in use - the hub is running.
  echo   Opening the browser on the running instance.
  echo.
  start "" "http://localhost:%PORT%"
  exit /b 0
)

for /f "tokens=2 delims=:" %%a in ('ipconfig ^| findstr /c:"IPv4"') do (
  set IP=%%a
  goto :found
)
:found
set IP=%IP: =%
echo   Network IP: http://%IP%:%PORT%
echo.

echo   Starting server on port %PORT% ...
echo   Quit with Ctrl+C
echo.

for %%F in ("bin\Debug\net8.0\wardrive-hub.exe" "bin\Debug\net8.0\wardrive-hub.deps.json" "bin\Debug\net8.0\wardrive-hub.runtimeconfig.json") do if exist "%%F" del /q "%%F" >nul 2>&1

start "" /b powershell -NoProfile -WindowStyle Hidden -Command ^
  "$u='http://localhost:%PORT%'; for($i=0;$i -lt 120;$i++){ try { Invoke-WebRequest -UseBasicParsing -TimeoutSec 2 $u | Out-Null; Start-Process $u; break } catch { Start-Sleep -Milliseconds 500 } }"

dotnet run --no-launch-profile --urls "http://*:%PORT%"

endlocal
