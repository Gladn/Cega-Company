param([string]$GamePath, [string]$BepRoot)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
. (Join-Path $root 'AutoInstall.ps1')
$game = Find-LethalCompany $GamePath
$managed = Join-Path $game 'Lethal Company_Data\Managed'
if (!$BepRoot) { $BepRoot = Join-Path $root 'extras\BepInEx' }
$core = Join-Path $BepRoot 'core'
if (!(Test-Path -LiteralPath (Join-Path $core 'BepInEx.dll'))) {
    throw 'Run Build.ps1 -BuildOnly to obtain BepInEx compiler references first.'
}
foreach ($dll in @('BepInEx.dll','0Harmony.dll')) {
    if (!(Test-Path -LiteralPath (Join-Path $core $dll))) {
        throw "Missing compiler reference: $dll"
    }
}
$destination = Join-Path $BepRoot 'plugins\CEGASpectatorBodyCam'
New-Item -ItemType Directory -Force -Path $destination | Out-Null
$references = @('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll',
    'UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.IMGUIModule.dll','UnityEngine.InputLegacyModule.dll','Unity.Netcode.Runtime.dll','Assembly-CSharp.dll') |
    ForEach-Object {
        $p = Join-Path $managed $_
        if (!(Test-Path -LiteralPath $p)) { throw "Missing game compiler reference: $p" }
        '/reference:' + $p
    }
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Windows C# compiler not found.' }
$output = Join-Path $destination 'CEGASpectatorBodyCam.dll'
$arguments = @('/nologo','/noconfig','/nostdlib+','/target:library','/optimize+',
    ('/out:' + $output),
    ('/reference:' + (Join-Path $core 'BepInEx.dll')),
    ('/reference:' + (Join-Path $core '0Harmony.dll'))) +
    $references +
    @((Join-Path $PSScriptRoot 'CEGASpectatorFeedPolicy.cs'),(Join-Path $PSScriptRoot 'CEGASpectatorBodyCam.cs'))
& $compiler @arguments
if ($LASTEXITCODE -ne 0) { throw 'Spectator BodyCam compilation failed.' }
Write-Host "READY: $output"
Write-Host 'Not installed in the running game. Use a staged, backed-up installation.'
