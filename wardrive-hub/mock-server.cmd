@echo off
cd /d "%~dp0"
echo   Starting the local test server on http://127.0.0.1:8788 ...
echo   Incoming files land in data\mock\incoming
echo.
powershell -ExecutionPolicy Bypass -File "%~dp0mock-server.ps1"
