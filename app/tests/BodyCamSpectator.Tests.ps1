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
    foreach ($forbidden in @('cam.enabled =','material.SetTexture','SetTargetToTransform','SetTargetToPlayer','SetScreenPowered','h.Patch')) {
        if ($source.Contains($forbidden)) { throw "Monitor repair must preserve stock camera behavior: $forbidden" }
    }
    foreach ($required in @('endCameraRendering','MonitorRenderer','GetTexture','sharedMaterials','AsyncGPUReadback.Request','GetData<Color32>','rendered > 0','BeforeRender','AfterRender','force.SetValue(__instance, __state.Value, null)','CEGA render transition')) {
        if (!$source.Contains($required)) { throw "Monitor recovery missing: $required" }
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

    Write-Host 'PASS: scoped ghost render permission and read-only GPU diagnostics compile.'
}
finally {
    if (Test-Path -LiteralPath $fixture) { Remove-Item -LiteralPath $fixture -Recurse -Force }
}
