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

    $source = Get-Content -LiteralPath (Join-Path $root 'app\source\CEGASpectatorBodyCam.cs') -Raw
    foreach ($required in @('new RenderTexture','AddComponent<Camera>','targetedPlayer','sharedMaterials','DisplayTint','RestoreMonitor','ForgetRound','ShouldRebuild','DisableCameraWhileTargetIsOnShip','IsMonitorPowered(round.mapScreen)','isScreenOn','selected.redirectToEnemy.eye','targetKind = "redirected enemy"','texture.IsCreated()','RenderPipelineManager.endCameraRendering += OnRendered','RenderPipelineManager.endCameraRendering -= OnRendered','signal && frameReady','CEGA render watchdog: rebuilding stalled feed','not rebuilding again','CEGA radar target: slot ','catch (Exception ex) { ReportError(ex); }')) {
        if (!$source.Contains($required)) { throw "Standalone camera contract missing: $required" }
    }
    if ($source.Contains('playerUsername')) { throw 'BodyCam log records a player name.' }
    foreach ($required in @('__0 != camera.feed','renderer.forceRenderingOff) continue','renderer.forceRenderingOff = true','renderer.forceRenderingOff = false','finalizer: new HarmonyMethod(typeof(SpectatorBodyCam), "AfterFeedCull")','__state.RestoreFirstPersonRenderers()','player.thisPlayerModelLOD2','mimic.maskTypes')) {
        if (!$source.Contains($required)) { throw "BodyCam first-person culling contract missing: $required" }
    }
    foreach ($list in @('app\mods.txt','app\MODS-LOCK.txt')) {
        if ((Get-Content -LiteralPath (Join-Path $root $list) -Raw) -match 'Zaggy1024-OpenBodyCams-') { throw 'Stock package still declared.' }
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

    Write-Host 'PASS: policy fixture and standalone source contracts; actual game compilation is separate.'
}
finally {
    if (Test-Path -LiteralPath $fixture) { Remove-Item -LiteralPath $fixture -Recurse -Force }
}
