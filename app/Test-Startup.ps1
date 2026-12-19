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
    # Native splash experiment: exact known Unity asset revision, isolated copy only.
    $data = Join-Path $profile 'Lethal Company_Data'
    $settings = Join-Path $data 'globalgamemanagers'
    $assets = Join-Path $data 'globalgamemanagers.assets'
    $originalHash = '7FD137F06F804676F067E8711D6279B22E597609ED557481EE9E4F55BD8316AC'
    $patchedHash = '63BE2619F33E12F436C5C4597304B67CE9A8664DC92D51E4842FAD3A33B68FB2'
    if ((Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash -ne $originalHash) { throw 'Unsupported Unity settings revision; test not launched.' }
    if ((Get-FileHash -LiteralPath $assets -Algorithm SHA256).Hash -ne 'E77889B3B804695A55DC572DB13DA2E94DB37253DF0782F87F30DD9A46358CFB') { throw 'Unsupported Unity assets revision; test not launched.' }
    $bytes = [IO.File]::ReadAllBytes($settings)
    [Array]::Copy($bytes,1572,$bytes,1556,648)
    [Array]::Clear($bytes,2204,16)
    [Array]::Copy([BitConverter]::GetBytes([int]2),0,$bytes,1520,4)
    [Array]::Copy([BitConverter]::GetBytes([int]860),0,$bytes,504,4)
    [Array]::Copy([BitConverter]::GetBytes([single]120),0,$bytes,1552,4)
    $res = $assets + '.resS'
    $resOriginal = 'DBE1FFDF386553BA9B59C3FE27F6B19F88E6B51D57D29A7441286946DA94A31F'
    if ((Get-FileHash -LiteralPath $res -Algorithm SHA256).Hash -ne $resOriginal) { throw 'Unsupported texture stream revision.' }
    $logos = @(Get-ChildItem -LiteralPath $plugins -Recurse -File -Filter 'cega-company.png')
    if ($logos.Count -ne 1) { throw 'Expected exactly one CEGA branding PNG.' }
    # Preserve existing stream bytes; append a new uncompressed RGBA32 image.
    Add-Type -AssemblyName System.Drawing
    Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
public static class CegaNativeRGBA {
    public static byte[] Encode(string path) {
        using(var src=new Bitmap(path))
        using(var img=new Bitmap(2048,2048)) {
            using(var g=Graphics.FromImage(img)) {
                g.Clear(Color.Black);
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                float scale=Math.Min(2048f/src.Width,2048f/src.Height);
                float w=src.Width*scale,h=src.Height*scale;
                // Shift artwork within the existing square without cropping or resizing.
                float top=(2048-h)/2;
                float shift=Math.Min(top,2048f*0.18f);
                g.DrawImage(src,(2048-w)/2,top-shift,w,h);
            }
            byte[] output=new byte[2048*2048*4]; int pos=0;
            for(int y=2047;y>=0;y--) for(int x=0;x<2048;x++) {
                Color p=img.GetPixel(x,y);
                output[pos++]=p.R; output[pos++]=(byte)Math.Round(p.G*0.28);
                output[pos++]=(byte)Math.Round(p.B*0.59); output[pos++]=255;
            }
            return output;
        }
    }
}
'@
    $encoded = [CegaNativeRGBA]::Encode($logos[0].FullName)
    if ($encoded.Length -ne 16777216) { throw 'Invalid RGBA output length.' }
    $metadata = [IO.File]::ReadAllBytes($assets)
    $texture = 499704
    $sprite = 89057960
    foreach ($entry in @(@(40,2048),@(44,2048),@(48,16777216),@(56,4),@(128,16669456),@(132,0),@(136,16777216))) {
        [Array]::Copy([BitConverter]::GetBytes([int]$entry[1]),0,$metadata,($texture+$entry[0]),4)
    }
    foreach ($offset in @(40,44,388,392)) {
        [Array]::Copy([BitConverter]::GetBytes([single]2048),0,$metadata,($sprite+$offset),4)
    }
    foreach ($offset in @(72,416,424)) {
        [Array]::Copy([BitConverter]::GetBytes([single](100.0*2048/424)),0,$metadata,($sprite+$offset),4)
    }
    foreach ($offset in @(420,428)) {
        [Array]::Copy([BitConverter]::GetBytes([single]1024),0,$metadata,($sprite+$offset),4)
    }
    $assetPatched = '29DC0D71E0B0BB40035595ACC3FDAD42D5935A47658B2CF2F5DF821324D7AB52'
    [IO.File]::WriteAllBytes($assets,$metadata)
    if ((Get-FileHash -LiteralPath $assets -Algorithm SHA256).Hash -ne $assetPatched) { throw 'RGBA metadata candidate mismatch.' }
    $stream = [IO.File]::Open($res,[IO.FileMode]::Append,[IO.FileAccess]::Write)
    try { $stream.Write($encoded,0,$encoded.Length) } finally { $stream.Dispose() }
    if ((Get-Item -LiteralPath $res).Length -ne 33446672) { throw 'RGBA stream length mismatch.' }
    if ((Get-FileHash -LiteralPath (Join-Path $game 'Lethal Company_Data/globalgamemanagers.assets') -Algorithm SHA256).Hash -ne 'E77889B3B804695A55DC572DB13DA2E94DB37253DF0782F87F30DD9A46358CFB') { throw 'Original assets changed.' }
    $resPatched = (Get-FileHash -LiteralPath $res -Algorithm SHA256).Hash
    if ($resPatched -eq $resOriginal) { throw 'Texture replacement did not change stream.' }
    if ((Get-FileHash -LiteralPath (Join-Path $game 'Lethal Company_Data/globalgamemanagers.assets.resS') -Algorithm SHA256).Hash -ne $resOriginal) { throw 'Original texture stream changed.' }
    Write-Host "Native CEGA texture candidate SHA256: $resPatched"
    $candidate = $settings + '.cega-stage'
    try {
        [IO.File]::WriteAllBytes($candidate,$bytes)
        if ((Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash -ne $patchedHash) { throw 'Splash candidate hash mismatch.' }
        $backup = $settings + '.cega-original'
        [IO.File]::Replace($candidate,$settings,$backup)
        if ((Get-FileHash -LiteralPath $backup -Algorithm SHA256).Hash -ne $originalHash) { throw 'Splash backup hash mismatch.' }
        if ((Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash -ne $patchedHash) { throw 'Splash activation hash mismatch.' }
    } finally { if (Test-Path -LiteralPath $candidate) { Remove-Item -LiteralPath $candidate -Force } }
    if ((Get-FileHash -LiteralPath (Join-Path $game 'Lethal Company_Data/globalgamemanagers') -Algorithm SHA256).Hash -ne $originalHash) { throw 'Original settings changed; test not launched.' }
    Write-Host 'Native splash candidate verified: Unity + CEGA candidate; requested CEGA duration 120 seconds.'
    Write-Warning 'PHOTOSENSITIVITY WARNING: This game contains flashing lights that may trigger seizures.'
    $logPath = Join-Path $profile 'BepInEx/LogOutput.log'
    if (Test-Path -LiteralPath $logPath) { Remove-Item -LiteralPath $logPath -Force }
    Write-Host "TEST RuntimeFixes 1.3.34 prepared: $profile"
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
if ((Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash -ne $patchedHash) { throw 'Splash verification failed before launch.' }
if ((Get-FileHash -LiteralPath $res -Algorithm SHA256).Hash -ne $resPatched) { throw "Texture stream changed before launch." }
if ((Get-FileHash -LiteralPath $assets -Algorithm SHA256).Hash -ne $assetPatched) { throw "RGBA metadata changed before launch." }
Write-Host "Launching isolated test: $exe"
$playerLog = Join-Path $profile 'Player.log'
Write-Host "Unity log: $playerLog"
$process = Start-Process -FilePath $exe -WorkingDirectory $profile -ArgumentList ('-logFile "' + $playerLog + '"') -PassThru
Write-Host "Started process ID: $($process.Id). Verify the test log appears at $logPath"
