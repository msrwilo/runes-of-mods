@echo off
title Runes of Magic - restore databases
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0restore-databases.ps1"
echo.
pause
