param([string]$GamePath)
$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'app'
. (Join-Path $source 'AutoInstall.ps1')
$game = Find-LethalCompany $GamePath
$profile = Join-Path $env:LOCALAPPDATA ('CEGA-PR95\profile-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $profile -Force | Out-Null
Start-Transcript -Path (Join-Path $profile 'prepare.log')
try {
    # Copy only; never modify the normal installation.
    & robocopy.exe $game $profile /E /XJ /R:1 /W:1 /XF LogOutput.log /XD cache
    if ($LASTEXITCODE -ge 8) { throw 'Game copy failed' }
    $stage = Join-Path $profile 'test-build'
    New-Item -ItemType Directory -Path $stage | Out-Null
    Copy-Item (Join-Path $source 'source') $stage -Recurse
    foreach ($dependency in @('AutoInstall.ps1', 'Common.ps1')) {
        Copy-Item -LiteralPath (Join-Path $source $dependency) -Destination $stage
    }
    Copy-Item (Join-Path $profile 'BepInEx') $stage -Recurse
    & (Join-Path $stage 'source\Build-RussianFont.ps1') -GamePath $profile
    $dll = Join-Path $stage 'extras\BepInEx\plugins\CEGARussianFont\CEGARussianFont.dll'
    if (!(Test-Path -LiteralPath $dll -PathType Leaf)) { throw 'Compiled DLL missing' }
    $targets = @(Get-ChildItem (Join-Path $profile 'BepInEx\plugins') -Recurse -Filter CEGARussianFont.dll)
    if ($targets.Count -ne 1) { throw 'Expected exactly one installed Russian font plugin' }
    Copy-Item -LiteralPath $dll -Destination $targets[0].FullName -Force
    Remove-Item -LiteralPath $stage -Recurse -Force
    Get-FileHash -LiteralPath $targets[0].FullName
    New-Item -ItemType File -Path (Join-Path $profile 'READY') | Out-Null
    Write-Host "Prepared: $profile"
    Write-Host "Logs: $profile\BepInEx\LogOutput.log"
    Write-Host 'Unity saves may be shared with the normal game. Close the game before testing.'
    if ((Read-Host 'Type RUN to start the isolated copy') -ceq 'RUN') {
        Start-Process -FilePath (Join-Path $profile 'Lethal Company.exe') -WorkingDirectory $profile
    }
} finally { Stop-Transcript }
