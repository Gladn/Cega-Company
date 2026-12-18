param([string]$GamePath, [switch]$PrepareOnly)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'AutoInstall.ps1')
$game = Find-LethalCompany $GamePath
Assert-GameClosed $game
# Use a fresh physical copy for each preparation; never write to Steam.
$profile = Join-Path ([IO.Path]::GetTempPath()) ('CEGA-Startup-' + [guid]::NewGuid().ToString('N'))
$sourceItems = @(Get-ChildItem -LiteralPath $game -Force -Recurse)
if (@($sourceItems | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }).Count) { throw 'Source contains reparse points; refusing unsafe copy.' }
New-Item -ItemType Directory -Path $profile | Out-Null
& robocopy.exe $game $profile /E /XJ /R:1 /W:1 /NFL /NDL /NJH /NJS /NP
if ($LASTEXITCODE -ge 8) { throw "Profile copy failed: $profile" }
$plugins = Join-Path $profile 'BepInEx/plugins'
$matches = @(Get-ChildItem -LiteralPath $plugins -Recurse -File -Filter CEGARuntimeFixes.dll)
$loader = @(Get-ChildItem -LiteralPath $plugins -Recurse -File -Filter LethalLevelLoader.dll)
if ($matches.Count -ne 1 -or $loader.Count -ne 1) { throw 'Expected exactly one RuntimeFixes and LethalLevelLoader DLL.' }
$target = $matches[0].FullName

$core = Join-Path $profile 'BepInEx/core'
$managed = Join-Path $profile 'Lethal Company_Data/Managed'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$stage = Join-Path $profile ([guid]::NewGuid().ToString() + '.dll')
$refs = @('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.UI.dll','UnityEngine.UIModule.dll','UnityEngine.TextRenderingModule.dll','UnityEngine.TextCoreFontEngineModule.dll','Unity.TextMeshPro.dll','UnityEngine.AudioModule.dll','UnityEngine.ParticleSystemModule.dll','UnityEngine.PhysicsModule.dll','UnityEngine.AIModule.dll','Unity.Netcode.Runtime.dll','Assembly-CSharp.dll') | ForEach-Object { '/reference:' + (Join-Path $managed $_) }
$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'source/CEGA.RuntimeFixes') -Recurse -File -Filter '*.cs' | Sort-Object FullName | ForEach-Object FullName)
try {
    & $compiler /nologo /codepage:65001 /noconfig /nostdlib+ /target:library /optimize+ ('/out:'+$stage) ('/reference:'+(Join-Path $core 'BepInEx.dll')) ('/reference:'+(Join-Path $core '0Harmony.dll')) ('/reference:'+$loader[0].FullName) @refs @sources
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $stage)) { throw 'Compilation failed; installed game unchanged.' }
    Assert-GameClosed $game
    $expectedHash = (Get-FileHash -LiteralPath $stage -Algorithm SHA256).Hash
    Copy-Item -LiteralPath $stage -Destination $target -Force
    $logPath = Join-Path $profile 'BepInEx/LogOutput.log'
    if (Test-Path -LiteralPath $logPath) { Remove-Item -LiteralPath $logPath -Force }
    Write-Host "TEST RuntimeFixes 1.3.25 prepared: $profile"
    Write-Host "Logs: $logPath"
    Write-Host 'Normal Steam installation untouched. Unity saves may be shared.'
    Write-Host 'Steam launch redirection and shared saves are not verified; do not enter a save during this startup test.'
} finally { if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Force } }
# Only the player-invoked launcher starts the game; fixture checks use -PrepareOnly.
if ($PrepareOnly) { return }
Assert-GameClosed $game
$exe = Join-Path $profile 'Lethal Company.exe'
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Test executable missing.' }
if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $expectedHash) { throw 'Test DLL verification failed.' }
Write-Host "Launching isolated test: $exe"
# Independent desktop window, pumped on the launcher thread, not Unity's thread.
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$logo = @(Get-ChildItem -LiteralPath $plugins -Recurse -File -Filter 'cega-company.png')
if ($logo.Count -ne 1) { throw 'Expected exactly one CEGA branding PNG.' }
$form = New-Object System.Windows.Forms.Form
$form.FormBorderStyle = 'None'
$form.StartPosition = 'Manual'
$form.Bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$form.BackColor = [System.Drawing.Color]::Black
$form.TopMost = $true
$form.ShowInTaskbar = $false
$image = [System.Drawing.Image]::FromFile($logo[0].FullName)
$font = New-Object System.Drawing.Font('Segoe UI', 18)
$clock = [Diagnostics.Stopwatch]::StartNew()
$paint = {
    param($sender,$e)
    $w = $sender.ClientSize.Width
    $h = $sender.ClientSize.Height
    $width = [Math]::Min($w * .66, $h * .50 * $image.Width / $image.Height)
    $height = $width * $image.Height / $image.Width
    $rect = New-Object System.Drawing.Rectangle ([int](($w-$width)/2)), ([int]($h*.038)), ([int]$width), ([int]$height)
    $matrix = New-Object System.Drawing.Imaging.ColorMatrix
    $matrix.Matrix11 = .08
    $matrix.Matrix22 = .35
    $attrs = New-Object System.Drawing.Imaging.ImageAttributes
    try {
        $attrs.SetColorMatrix($matrix)
        $e.Graphics.DrawImage($image,$rect,0,0,$image.Width,$image.Height,[System.Drawing.GraphicsUnit]::Pixel,$attrs)
        $e.Graphics.DrawString('Loading game content...', $font, [System.Drawing.Brushes]::White, [single]($w*.40), [single]($h*.79))
        $e.Graphics.FillRectangle([System.Drawing.Brushes]::DimGray,[single]($w*.25),[single]($h*.855),[single]($w*.50),[single]($h*.005))
        $phase = ($clock.Elapsed.TotalSeconds * .45) % 1.6
        $x = .25 + .5 * [Math]::Min($phase,1.6-$phase)
        $e.Graphics.FillRectangle([System.Drawing.Brushes]::Firebrick,[single]($w*$x),[single]($h*.855),[single]($w*.10),[single]($h*.005))
    } finally { $attrs.Dispose() }
}
$form.Add_Paint($paint)
$form.KeyPreview = $true
$form.Add_KeyDown({ if ($_.KeyCode -eq 'Escape') { $form.Close() } })
try {
    $form.Show()
    [System.Windows.Forms.Application]::DoEvents()
    $process = Start-Process -FilePath $exe -WorkingDirectory $profile -PassThru
    while (!$form.IsDisposed -and !$process.HasExited -and $clock.Elapsed.TotalSeconds -lt 145) {
        [System.Windows.Forms.Application]::DoEvents()
        if (Test-Path -LiteralPath $logPath) {
            $tail = Get-Content -LiteralPath $logPath -Tail 150 -ErrorAction SilentlyContinue
            if ($tail -match 'Startup.Splash: render_handoff|Startup.Splash: closed;') { break }
        }
        if (!$form.IsDisposed) { $form.Invalidate() }
        Start-Sleep -Milliseconds 100
    }
} finally {
    $form.Dispose()
    $image.Dispose()
    $font.Dispose()
}

Write-Host "Started process ID: $($process.Id). Verify the test log appears at $logPath"
