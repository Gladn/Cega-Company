@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Test-CreatureVoice.ps1" %*
set "RC=%ERRORLEVEL%"
pause
exit /b %RC%
