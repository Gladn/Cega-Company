@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0app\Test-Startup.ps1" %*
pause
