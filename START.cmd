@echo off
cd /d "%~dp0"
set "CEGA_ENTRY=%~dp0CegaCompany.ps1"
if exist "%~dp0app\CegaCompany.ps1" set "CEGA_ENTRY=%~dp0app\CegaCompany.ps1"
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%CEGA_ENTRY%" %*
if errorlevel 1 pause
