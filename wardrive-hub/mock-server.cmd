@echo off
cd /d "%~dp0"
echo   Startet den lokalen Testserver auf http://127.0.0.1:8788 ...
echo   Eingang landet in data\mock\incoming
echo.
powershell -ExecutionPolicy Bypass -File "%~dp0mock-server.ps1"
