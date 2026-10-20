@echo off
setlocal
cd /d "%~dp0"

echo   Release-Build ...
dotnet build -c Release -o ".\publish"

echo.
echo   Fertig. Start mit: publish\wardrive-hub.exe --urls http://localhost:8787
echo.

endlocal
