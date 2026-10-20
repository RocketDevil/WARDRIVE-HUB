@echo off
setlocal
cd /d "%~dp0"

echo.
echo   PURE WARDRIVER - UPLOADER HUB  (LAN-Zugriff)
echo   ----------------------------------------
echo.
echo   Der Server hoert auf allen Netzwerkkarten, damit du
echo   z.B. vom Handy im WLAN darauf zugreifen kannst:
echo.
echo     http://%COMPUTERNAME%.local:8787
echo.

if not exist "data\" mkdir "data\" 2>nul

for /f "tokens=2 delims=:" %%a in ('ipconfig ^| findstr /c:"IPv4"') do (
  set IP=%%a
  goto :found
)
:found
set IP=%IP: =%
echo   Netzwerk-IP: http://%IP%:8787
echo.

start "" "http://%IP%:8787"

dotnet run --no-launch-profile --urls "http://0.0.0.0:8787"

endlocal
