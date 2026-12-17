@echo off
setlocal
echo CEGA BodyCam death test patch - original OpenBodyCams stays installed.
echo Close Lethal Company before applying.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0app\source\Test-Install-SpectatorBodyCam.ps1" %*
if errorlevel 1 (
  echo.
  echo Patch not installed. Check the error above. Existing game mods were preserved.
) else (
  echo.
  echo Patch installed locally for testing. This is not an official release.
)
pause
