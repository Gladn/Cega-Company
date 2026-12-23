param([string]$GamePath)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
. (Join-Path $root 'AutoInstall.ps1')
$game=Find-LethalCompany $GamePath
$managed=Join-Path $game 'Lethal Company_Data/Managed'
$core=Join-Path $root 'BepInEx/core'
$destination=Join-Path $root 'extras/BepInEx/plugins/CEGAMimicBalance'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$references=@('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.AIModule.dll','UnityEngine.PhysicsModule.dll','UnityEngine.AnimationModule.dll','UnityEngine.AudioModule.dll','Unity.Netcode.Runtime.dll','Unity.Collections.dll','DissonanceVoip.dll','Assembly-CSharp.dll') | ForEach-Object { '/reference:'+(Join-Path $managed $_) }
$compiler=Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
& $compiler /nologo /noconfig /nostdlib+ /target:library /optimize+ ('/out:'+(Join-Path $destination 'CEGAMimicBalance.dll')) ('/reference:'+(Join-Path $core 'BepInEx.dll')) ('/reference:'+(Join-Path $core '0Harmony.dll')) @references (Join-Path $PSScriptRoot 'CEGAMimicBalance.cs') (Join-Path $PSScriptRoot 'CEGAVoiceProfile.cs') (Join-Path $PSScriptRoot 'CEGAVoicePolicy.cs') (Join-Path $PSScriptRoot 'CEGACreatureVoiceState.cs') (Join-Path $PSScriptRoot 'CEGAVoiceTransfer.cs') (Join-Path $PSScriptRoot 'CEGAVoiceWire.cs') (Join-Path $PSScriptRoot 'CEGABaitBridge.cs') (Join-Path $PSScriptRoot 'CEGAVoiceLibrary.cs') (Join-Path $PSScriptRoot 'CEGAVoiceLibrary.Packets.cs') (Join-Path $PSScriptRoot 'CEGAVoiceLibrary.Storage.cs') (Join-Path $PSScriptRoot 'CEGALocalVoiceCapture.cs') (Join-Path $PSScriptRoot 'CEGAVoiceSync.cs') (Join-Path $PSScriptRoot 'CEGACrewLook.cs') (Join-Path $PSScriptRoot 'CEGACrewAppearance.cs') (Join-Path $PSScriptRoot 'CEGAPlayerMotion.cs') (Join-Path $PSScriptRoot 'CEGAPlayerMotionPatch.cs') (Join-Path $PSScriptRoot 'CEGACarriedLoot.cs') (Join-Path $PSScriptRoot 'CEGACarriedLootPatch.cs') (Join-Path $PSScriptRoot 'CEGAPlayerAct.cs') (Join-Path $PSScriptRoot 'CEGAAiLeaseBook.cs') (Join-Path $PSScriptRoot 'CEGAPlayerActPatch.cs') (Join-Path $PSScriptRoot 'CEGAPlayerEmote.cs') (Join-Path $PSScriptRoot 'CEGAPlayerEmotePatch.cs')
if ($LASTEXITCODE -ne 0) { throw 'Mimic balance compilation failed.' }
