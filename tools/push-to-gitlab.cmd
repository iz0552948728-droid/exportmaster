@echo off
chcp 65001 > nul
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0push-to-gitlab.ps1"
echo.
pause
