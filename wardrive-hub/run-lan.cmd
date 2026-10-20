@echo off
setlocal
cd /d "%~dp0"

echo.
echo   PURE WARDRIVER - UPLOADER HUB  (LAN access)
echo   ----------------------------------------
echo.
echo   The server listens on all network cards so that you can
echo   reach it from your phone on the same network:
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
echo   Network IP: http://%IP%:8787
echo.

start "" "http://%IP%:8787"

dotnet run --no-launch-profile --urls "http://0.0.0.0:8787"

endlocal
