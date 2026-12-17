$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Windows C# compiler not found.' }
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('cega-bodycam-spectator-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $fixture | Out-Null
try {
    $out = Join-Path $fixture 'Spectator.exe'
    & $compiler /nologo /target:exe /optimize+ ('/out:'+$out) (Join-Path $root 'app\source\CEGASpectatorFeedPolicy.cs') (Join-Path $PSScriptRoot 'BodyCamSpectator.Harness.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Spectator target policy failed to compile.' }
    & $out
    if ($LASTEXITCODE -ne 0) { throw 'Spectator target policy fixture failed.' }

    # Compile the actual plugin source against isolated Unity/BepInEx/Harmony stubs.
    # This proves syntax/reference wiring, but does NOT prove gameplay/rendering.
    $library = Join-Path $fixture 'SpectatorBridge.dll'
    & $compiler /nologo /target:library /optimize+ ('/out:'+$library) (Join-Path $root 'app\source\CEGASpectatorFeedPolicy.cs') (Join-Path $root 'app\source\CEGASpectatorBodyCam.cs') (Join-Path $PSScriptRoot 'BodyCamSpectator.Stubs.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Spectator BodyCam plugin failed to compile against fixture API.' }

    $stock = Join-Path $root 'app\extras\BepInEx\config\Zaggy1024.OpenBodyCams.cfg'
    $config = Get-Content -LiteralPath $stock -Raw
    if ($config -notmatch '(?m)^Enabled = false\s*$') { throw 'Stock camera purchase was re-enabled.' }
    if ($config -notmatch '(?m)^EnableCamera = true\s*$') { throw 'Stock camera was switched off.' }
    if (Test-Path -LiteralPath (Join-Path $root 'app\extras\BepInEx\plugins\CEGABodyCam\CEGABodyCam.dll')) {
        throw 'Old render-patching CEGA Body Cam was repackaged.'
    }

    $source = Get-Content -LiteralPath (Join-Path $root 'app\source\CEGASpectatorBodyCam.cs') -Raw
    foreach ($forbidden in @('ApplyCullingOverrides','RevertCullingOverrides',
        'ApplyRenderingOverrides','RenderTexture','MonitorOnMaterial','UpdateScreenMaterial',
        'SetMonitorMaterial')) {
        if ($source.Contains($forbidden)) { throw "Spectator bridge must not patch rendering: $forbidden" }
    }
    if ($source.Contains('radar.isScreenOn')) {
        throw 'Spectator bridge references nonexistent v81 ManualCameraRenderer.isScreenOn.'
    }
    foreach ($required in @('LateUpdate','BeforeRender','AfterRender','ForceEnableCamera',
        'ForceTargetInvalid','CurrentTarget','IsScreenPowered','UseSpectatorFallback','textureCreated','cameraEnabled')) {
        if (!$source.Contains($required)) { throw "Spectator bridge API missing: $required" }
    }
    foreach ($forbidden in @('SetTargetToPlayer','SetScreenPowered','SyncBodyCamToRadarMap')) {
        if ($source.Contains($forbidden)) { throw "Recovery must preserve stock power and radar synchronization: $forbidden" }
    }
    foreach ($relative in @('app\source\Build-SpectatorBodyCam.ps1',
                             'app\source\Test-Install-SpectatorBodyCam.ps1',
                             'app\tests\BodyCamPackage.Tests.ps1')) {
        $tokens = $null
        $errors = $null
        [System.Management.Automation.Language.Parser]::ParseFile(
            (Join-Path $root $relative), [ref]$tokens, [ref]$errors) | Out-Null
        if ($errors -and $errors.Count -gt 0) {
            throw "PowerShell parse failed for $relative : $($errors[0].Message)"
        }
    }

    Write-Host 'PASS: spectator patch stays isolated from the render stack.'
}
finally {
    if (Test-Path -LiteralPath $fixture) { Remove-Item -LiteralPath $fixture -Recurse -Force }
}
