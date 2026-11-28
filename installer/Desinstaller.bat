@echo off
title DevourMorePlayers - desinstallation
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0fichiers\installer.ps1" -Uninstall
echo.
pause
