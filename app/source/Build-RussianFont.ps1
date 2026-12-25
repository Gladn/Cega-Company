param([string]$GamePath)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
. (Join-Path $root 'AutoInstall.ps1')
$game=Find-LethalCompany $GamePath
$managed=Join-Path $game 'Lethal Company_Data\Managed'
$core=Join-Path $root 'BepInEx\core'
$destination=Join-Path $root 'extras\BepInEx\plugins\CEGARussianFont'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$references=@('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','Assembly-CSharp.dll','Unity.Netcode.Runtime.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.UI.dll','UnityEngine.UIModule.dll','UnityEngine.TextRenderingModule.dll','UnityEngine.TextCoreFontEngineModule.dll','Unity.TextMeshPro.dll') | ForEach-Object { '/reference:'+(Join-Path $managed $_) }
$translator=Get-ChildItem (Join-Path $root 'BepInEx/plugins/RTLC-XUnity_AutoTranslator') -Recurse -Filter XUnity.AutoTranslator.Plugin.Core.dll | Select-Object -First 1
if (!$translator) { throw 'Build the mod pack before compiling the Russian text plugin.' }
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
& $compiler /nologo /codepage:65001 /noconfig /nostdlib+ /target:library /optimize+ ('/out:'+(Join-Path $destination 'CEGARussianFont.dll')) ('/reference:'+(Join-Path $core 'BepInEx.dll')) ('/reference:'+(Join-Path $core '0Harmony.dll')) ('/reference:'+$translator.FullName) @references (Join-Path $PSScriptRoot 'CEGARussianFont.cs') (Join-Path $PSScriptRoot 'CEGAContractText.cs') (Join-Path $PSScriptRoot 'CEGAScanTextGuard.cs') (Join-Path $PSScriptRoot 'CEGAScanFont.cs') (Join-Path $PSScriptRoot 'CEGAFontAtlasDiagnostics.cs') (Join-Path $PSScriptRoot 'CEGAInterfaceText.cs')
if ($LASTEXITCODE -ne 0) { throw 'Russian font compilation failed.' }
& (Join-Path $PSScriptRoot 'Build-PluginIntegrity.ps1') -ReleaseRoot $root -RecordPlugin RussianFont
