param([string]$GamePath)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
. (Join-Path $root 'AutoInstall.ps1')
$game=Find-LethalCompany $GamePath
$managed=Join-Path $game 'Lethal Company_Data/Managed'
$core=Join-Path $root 'BepInEx/core'
$destination=Join-Path $root 'extras/BepInEx/plugins/CEGAUncanny'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$references=@('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.PhysicsModule.dll','UnityEngine.AIModule.dll','UnityEngine.AudioModule.dll','Unity.Netcode.Runtime.dll','Unity.Collections.dll','Assembly-CSharp.dll') | ForEach-Object { '/reference:'+(Join-Path $managed $_) }
$compiler=Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$folder=Join-Path $PSScriptRoot 'CEGA.Uncanny'
$audioNames=@('GirlLaugh_01','GirlLaugh_02','GirlLaugh_05','PossessedLaugh_01','GirlCrying_01','GirlCrying_02','GirlCrying_03','GirlCrying_04','Knocking_01','MetalScrape_01','MetalScrape_03','MetalScrape_07')
$resources=@($audioNames | ForEach-Object {
    $wav=Join-Path $folder ('Audio/Horror/'+$_+'.wav')
    if (-not (Test-Path -LiteralPath $wav -PathType Leaf)) { throw "Missing horror resource: $wav" }
    '/resource:'+$wav+',CEGA.Horror.'+$_+'.wav'
})
& $compiler @resources /nologo /codepage:65001 /noconfig /nostdlib+ /target:library /optimize+ ('/out:'+(Join-Path $destination 'CEGAUncanny.dll')) ('/reference:'+(Join-Path $core 'BepInEx.dll')) ('/reference:'+(Join-Path $core '0Harmony.dll')) @references (Join-Path $folder 'HorrorScale.cs') (Join-Path $folder 'BaitRules.cs') (Join-Path $folder 'MimicMemory.cs') (Join-Path $folder 'MemoryRoster.cs') (Join-Path $folder 'UncannyStats.cs') (Join-Path $folder 'UncannyPlugin.cs') (Join-Path $folder 'PhantomVisual.cs') (Join-Path $folder 'CrewSequence.cs')
if ($LASTEXITCODE -ne 0) { throw 'Uncanny compilation failed.' }
