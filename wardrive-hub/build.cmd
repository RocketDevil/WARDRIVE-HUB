@echo off
setlocal
cd /d "%~dp0"

echo   Release build ...
dotnet build -c Release -o ".\publish"

echo.
echo   Done. Start with: publish\wardrive-hub.exe --urls http://localhost:8787
echo.

endlocal
