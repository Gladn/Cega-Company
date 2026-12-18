@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0app\Test-Cosmetics.ps1" %*
pause
