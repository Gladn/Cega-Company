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
    $patchedHash = '84E0CBFE4419B94D92C4457264D0ADC8E38F81FA49BE660F9D7F35A993507DF9'
    if ((Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash -ne $originalHash) { throw 'Unsupported Unity settings revision; test not launched.' }
    if ((Get-FileHash -LiteralPath $assets -Algorithm SHA256).Hash -ne 'E77889B3B804695A55DC572DB13DA2E94DB37253DF0782F87F30DD9A46358CFB') { throw 'Unsupported Unity assets revision; test not launched.' }
    $bytes = [IO.File]::ReadAllBytes($settings)
    [Array]::Copy($bytes,1572,$bytes,1556,648)
    [Array]::Clear($bytes,2204,16)
    [Array]::Copy([BitConverter]::GetBytes([int]2),0,$bytes,1520,4)
    [Array]::Copy([BitConverter]::GetBytes([int]860),0,$bytes,504,4)
    [Array]::Copy([BitConverter]::GetBytes([single]45),0,$bytes,1552,4)
    $res = $assets + '.resS'
    $resOriginal = 'DBE1FFDF386553BA9B59C3FE27F6B19F88E6B51D57D29A7441286946DA94A31F'
    if ((Get-FileHash -LiteralPath $res -Algorithm SHA256).Hash -ne $resOriginal) { throw 'Unsupported texture stream revision.' }
    $logos = @(Get-ChildItem -LiteralPath $plugins -Recurse -File -Filter 'cega-company.png')
    if ($logos.Count -ne 1) { throw 'Expected exactly one CEGA branding PNG.' }
    Add-Type -AssemblyName System.Drawing
    Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
public static class CegaNativeBC1 {
    static int Pack(Color c) { return ((c.R>>3)<<11)|((c.G>>2)<<5)|(c.B>>3); }
    static Color Unpack(int c) { return Color.FromArgb(((c>>11)&31)*255/31,((c>>5)&63)*255/63,(c&31)*255/31); }
    static int Dist(Color a,Color b) { int r=a.R-b.R,g=a.G-b.G,z=a.B-b.B; return r*r+g*g+z*z; }
    public static byte[] Encode(string path) {
        using(var src=new Bitmap(path))
        using(var img=new Bitmap(424,424)) {
            using(var g=Graphics.FromImage(img)) {
                g.Clear(Color.Black);
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                float scale=Math.Min(424f/src.Width,424f/src.Height);
                float w=src.Width*scale,h=src.Height*scale;
                g.DrawImage(src,(424-w)/2,(424-h)/2,w,h);
            }
            byte[] output=new byte[89888]; int pos=0;
            Color[] pixels=new Color[16], palette=new Color[4];
            for(int y=0;y<424;y+=4) for(int x=0;x<424;x+=4) {
                int lo=65535,hi=0;
                for(int i=0;i<16;i++) { Color p=img.GetPixel(x+i%4,423-y-i/4); pixels[i]=p; int v=Pack(p); lo=Math.Min(lo,v);hi=Math.Max(hi,v); }
                if(hi==lo) { if(hi<65535) hi++; else lo--; }
                palette[0]=Unpack(hi); palette[1]=Unpack(lo);
                Color a=palette[0],b=palette[1];
                palette[2]=Color.FromArgb((2*a.R+b.R)/3,(2*a.G+b.G)/3,(2*a.B+b.B)/3);
                palette[3]=Color.FromArgb((a.R+2*b.R)/3,(a.G+2*b.G)/3,(a.B+2*b.B)/3);
                uint bits=0;
                for(int i=0;i<16;i++) { int best=0; for(int j=1;j<4;j++) if(Dist(pixels[i],palette[j])<Dist(pixels[i],palette[best])) best=j; bits|=(uint)best<<(2*i); }
                output[pos++]=(byte)hi;output[pos++]=(byte)(hi>>8);output[pos++]=(byte)lo;output[pos++]=(byte)(lo>>8);
                for(int j=0;j<4;j++) output[pos++]=(byte)(bits>>(8*j));
            }
            return output;
        }
    }
}
'@
    $encoded = [CegaNativeBC1]::Encode($logos[0].FullName)
    if ($encoded.Length -ne 89888) { throw 'Invalid BC1 output length.' }
    $stream = [IO.File]::ReadAllBytes($res)
    [Array]::Copy($encoded,0,$stream,8274480,89888)
    [IO.File]::WriteAllBytes($res,$stream)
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
    Write-Host 'Native splash candidate verified: Unity + CEGA candidate; requested CEGA duration 45 seconds.'
    Write-Warning 'PHOTOSENSITIVITY WARNING: This game contains flashing lights that may trigger seizures.'
    $logPath = Join-Path $profile 'BepInEx/LogOutput.log'
    if (Test-Path -LiteralPath $logPath) { Remove-Item -LiteralPath $logPath -Force }
    Write-Host "TEST RuntimeFixes 1.3.29 prepared: $profile"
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
Write-Host "Launching isolated test: $exe"
$playerLog = Join-Path $profile 'Player.log'
Write-Host "Unity log: $playerLog"
$process = Start-Process -FilePath $exe -WorkingDirectory $profile -ArgumentList ('-logFile "' + $playerLog + '"') -PassThru
Write-Host "Started process ID: $($process.Id). Verify the test log appears at $logPath"
