param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot),[string]$GamePath)
$ErrorActionPreference='Stop'
$ReleaseRoot=(Resolve-Path -LiteralPath $ReleaseRoot).ProviderPath
. (Join-Path $ReleaseRoot 'AutoInstall.ps1')
$game=Find-LethalCompany $GamePath
$managed=Join-Path $game 'Lethal Company_Data/Managed'
Add-Type -Path (Join-Path $ReleaseRoot 'BepInEx/core/Mono.Cecil.dll')
$assemblies=New-Object 'System.Collections.Generic.List[Mono.Cecil.AssemblyDefinition]'
function Open-Assembly($Path) { $a=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($Path); $assemblies.Add($a); return $a }
function Get-Method($Type,[string]$Name) { $m=@($Type.Methods|Where-Object Name -eq $Name); if($m.Count -ne 1){throw "Ambiguous target: $($Type.FullName)::$Name"};return $m[0] }
function Assert-Count($Method,[string]$Pattern,[int]$Expected) {
    $hits=@($Method.Body.Instructions|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.FullName -like $Pattern})
    if($hits.Count -ne $Expected){throw "Changed patch site: $($Method.FullName) / $Pattern / $($hits.Count)"}
}
try {
    $base=Open-Assembly (Join-Path $managed 'Assembly-CSharp.dll')
    $schedule = Get-Method ($base.MainModule.GetType('RoundManager')) 'PlotOutEnemiesForNextHour'
    Assert-Count $schedule '*UnityEngine.Mathf::Clamp(System.Int32,System.Int32,System.Int32)' 1
    Assert-Count $schedule '*System.Random::Next(System.Int32,System.Int32)' 1
    Assert-Count $schedule '*RoundManager::AssignRandomEnemyToVent(EnemyVent,System.Single)' 1
    $dunGen = Open-Assembly (Join-Path $managed 'DunGen.dll')
    $branches = Get-Method ($dunGen.MainModule.GetType('DunGen.BranchCountHelper')) 'ComputeBranchCounts'
    if ($branches.Parameters.Count -ne 4 -or $branches.Parameters[3].ParameterType.FullName -ne 'System.Int32[]&') { throw 'Changed DunGen branch plan.' }
    $pairs = Get-Method ($dunGen.MainModule.GetType('DunGen.DoorwayPairFinder')) 'GetDoorwayPairs'
    if ($pairs.ReturnType.FullName -ne 'System.Collections.Generic.Queue`1<DunGen.DoorwayPair>') { throw 'Changed DunGen doorway candidates.' }
    Assert-Count (Get-Method ($dunGen.MainModule.GetType('DunGen.DungeonGenerator')) 'AddTile') '*DunGen.DoorwayPairFinder::GetDoorwayPairs*' 1
    Assert-Count (Get-Method ($base.MainModule.GetType('GameNetcodeStuff.PlayerControllerB')) 'GrabObjectClientRpc') '*UnityEngine.Transform::SetParent(UnityEngine.Transform,System.Boolean)' 2
    $camera=Get-Method ($base.MainModule.GetType('StartOfRound')) 'SwitchCamera'
    Assert-Count $camera '*StormyWeather::SwitchCamera(UnityEngine.Camera)' 1
    Assert-Count $camera '*UnityEngine.Behaviour::set_enabled(System.Boolean)' 2
    foreach($target in @(@('EnemyVent','SyncVentSpawnTimeClientRpc'),@('HUDManager','Awake'),@('HUDManager','CanPlayerScan'),@('MeteorShowers','MeteorUpdate'),@('MeteorShowers','Update'),@('UnlockableSuit','SwitchSuitClientRpc'))) { Get-Method ($base.MainModule.GetType($target[0])) $target[1] | Out-Null }
    $lobbyStart = $base.MainModule.GetType('StartOfRound').Methods | Where-Object { $_.Name -eq 'Start' -and $_.Parameters.Count -eq 0 }
    if (@($lobbyStart).Count -ne 1) { throw 'Missing StartOfRound.Start.' }
    $genLevel = $base.MainModule.GetType('RoundManager').Methods | Where-Object { $_.Name -eq 'GenerateNewLevelClientRpc' -and $_.Parameters.Count -eq 5 }
    if (@($genLevel).Count -ne 1) { throw 'Changed RoundManager.GenerateNewLevelClientRpc signature.' }
    if(!@($base.MainModule.GetType('HUDManager').Fields|Where-Object Name -eq 'totalValueText').Count){throw 'Missing HUDManager.totalValueText field.'}
    $net=Open-Assembly (Join-Path $managed 'Unity.Netcode.Runtime.dll')
    $netPrefabs=$net.MainModule.GetType('Unity.Netcode.NetworkPrefabs')
    $register=Get-Method $netPrefabs 'AddPrefabRegistration'
    Assert-Count $register '*Dictionary*<System.UInt32,Unity.Netcode.NetworkPrefab>::ContainsKey(*)' 1
    $getHash=Get-Method ($net.MainModule.GetType('Unity.Netcode.NetworkPrefab')) 'get_SourcePrefabGlobalObjectIdHash'
    $hashReads=@($getHash.Body.Instructions | Where-Object {
        $_.OpCode.Code -eq 'Ldfld' -and $_.Operand.FullName -eq 'System.UInt32 Unity.Netcode.NetworkObject::GlobalObjectIdHash'
    })
    if (!$hashReads.Count) { throw 'Network prefab hash no longer reads its NetworkObject.' }
    $tmp=Open-Assembly (Join-Path $managed 'Unity.TextMeshPro.dll')
    $addGlyph=Get-Method ($tmp.MainModule.GetType('TMPro.TMP_FontAsset')) 'TryAddCharacterInternal'
    if ($addGlyph.FullName -ne 'System.Boolean TMPro.TMP_FontAsset::TryAddCharacterInternal(System.UInt32,TMPro.TMP_Character&)') {
        throw 'Changed TMP glyph fallback signature.'
    }
    Assert-Count $addGlyph '*UnityEngine.Debug::LogWarning(System.Object,UnityEngine.Object)' 1
    $plugins=Join-Path $ReleaseRoot 'BepInEx/plugins'
    $loader=Open-Assembly (Join-Path $plugins 'IAmBatby-LethalLevelLoader/LethalLevelLoader.dll')
    $pick=Get-Method ($loader.MainModule.GetType('LethalLevelLoader.LethalLevelLoaderNetworkManager')) 'GetRandomExtendedDungeonFlowServerRpc'
    Assert-Count $pick '*DungeonManager::GetValidExtendedDungeonFlows(LethalLevelLoader.ExtendedLevel,System.Boolean)' 1
    $insanity=Open-Assembly (Join-Path $plugins 'CptDristyler-InsanityModV81/InsanityMod/InsanityMod.dll')
    $tick=Get-Method ($insanity.MainModule.GetType('InsanityMod.Managers.InsanityManager')) 'Tick'
    Assert-Count $tick '*ModConfig::get_InsanityRateInFacility()' 1
    Assert-Count $tick '*InsanityModifiers::ComputeBonusRate(*)' 1
    $cats=(Open-Assembly (Join-Path $plugins 'Jordo-NeedyCats/NeedyCats.dll')).MainModule.GetType('NeedyCats.NeedyCatProp')
    $load=$cats.NestedTypes | Where-Object Name -like '<NetworkSafeLoadItemSaveData>*'
    if (@($load).Count -ne 1) { throw 'Changed NeedyCats save iterator.' }
    $checks=@((Get-Method $load 'MoveNext').Body.Instructions | Where-Object {
        $_.OpCode.Code -eq 'Ldfld' -and $_.Operand.Name -eq 'CatNames' -and $_.Operand.FieldType.IsArray -and
        $_.Next.OpCode.Code -eq 'Ldlen' -and $_.Next.Next.OpCode.Code -eq 'Conv_I4' -and
        $_.Next.Next.Next.OpCode.Code -in 'Ble','Ble_S'
    })
    if ($checks.Count -ne 1) { throw 'Changed NeedyCats name check. Review CatSaveIndex before updating.' }
    $cruiser=(Open-Assembly (Join-Path $plugins 'DiggC-CruiserImproved/CruiserImproved/DiggC.CruiserImproved.dll')).MainModule.GetType('CruiserImproved.Network.NetworkSync')
    $unlocks=(Open-Assembly (Join-Path $plugins 'explodingMods-LethalMoonUnlocks/LethalMoonUnlocks.dll')).MainModule.GetType('LethalMoonUnlocks.NetworkManager')
    foreach ($site in @(@($cats,'OnDestroy','remove_OnClientConnectedCallback'),@($cruiser,'Cleanup','remove_OnClientDisconnectCallback'),@($unlocks,'IsServer','get_IsServer'))) {
        $calls=@((Get-Method $site[0] $site[1]).Body.Instructions | Where-Object {
            $_.OpCode.Code -eq 'Callvirt' -and $_.Operand.DeclaringType.FullName -eq 'Unity.Netcode.NetworkManager' -and $_.Operand.Name -eq $site[2]
        })
        if ($calls.Count -ne 1) { throw "Changed disconnect call site for $($site[2])." }
    }
    $trigger=(Open-Assembly (Join-Path $plugins 'XuXiaolan-CodeRebirth/CodeRebirth/CodeRebirth.dll')).MainModule.GetType('CodeRebirth.src.MiscScripts.BetterCooldownTrigger')
    Get-Method $trigger 'OnEnable' | Out-Null
    $cleanup=(Get-Method $trigger 'OnDisable').Body.Instructions
    $unsubscribe=@($cleanup | Where-Object {
        $_.OpCode.Code -eq 'Call' -and $_.Operand.FullName -eq 'StartOfRound StartOfRound::get_Instance()' -and
        $_.Next.OpCode.Code -eq 'Ldfld' -and $_.Next.Operand.Name -eq 'playerTeleportedEvent'
    })
    if ($unsubscribe.Count -ne 1 -or $cleanup[$cleanup.Count - 1].OpCode.Code -ne 'Ret') { throw 'Changed CodeRebirth cleanup.' }
    Write-Host 'PASS: v81 prefab ID, TMP glyph lookup, saved cat index, disconnect callbacks and CodeRebirth cleanup sites.'
    if(!@($netPrefabs.Properties|Where-Object Name -eq 'Prefabs').Count){throw 'Missing NetworkPrefabs.Prefabs property.'}
    $stage=$net.MainModule.GetType('Unity.Netcode.NetworkBehaviour').Fields|Where-Object Name -eq '__rpc_exec_stage'
    $enum=$net.MainModule.GetType($stage.FieldType.FullName)
    if(!$enum -or ($enum.Fields|Where-Object Name -eq Execute).Constant -ne 1){throw 'Unsupported RPC execution enum.'}
    $fuel=Open-Assembly (Join-Path $ReleaseRoot 'BepInEx/plugins/etherealemil-UsualScrap/UsualScrap.dll')
    $type=$fuel.MainModule.GetType('UsualScrap.Behaviors.FuelCylinderScript')
    foreach($name in @('currentTime','currentEffectTime','startingEffectTime','defusalActive','activated','FireSound','FireEffect','WildFireEffect')) { if(!@($type.Fields|Where-Object Name -eq $name).Count){throw "Missing fuel field: $name"} }
    $writes=@((Get-Method $type 'DropAndShipUpdate').Body.Instructions|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'set_Value' -and $_.Operand.DeclaringType.FullName -eq 'Unity.Netcode.NetworkVariable`1<System.Boolean>'})
    if($writes.Count -ne 1){throw 'Changed server defusal write site.'}
    $lgu=Open-Assembly (Join-Path $ReleaseRoot 'BepInEx/plugins/malco-Lategame_Upgrades/MoreShipUpgrades/MoreShipUpgrades.dll')
    $type=$lgu.MainModule.GetType('MoreShipUpgrades.UpgradeComponents.Items.Contracts.Extraction.ExtractPlayerScript')
    $iterator=$type.NestedTypes|Where-Object Name -like '<AudioStream>*'
    if(@($iterator).Count -ne 1 -or !@($iterator.Fields|Where-Object Name -eq '<>4__this').Count){throw 'Changed extraction iterator owner.'}
    $move=Get-Method $iterator 'MoveNext'
    $sites=@($move.Body.Instructions|Where-Object {$_.OpCode.Code -eq 'Ldstr' -and $_.Operand -eq 'lost' -and $_.Next.Operand -is [Mono.Cecil.MethodReference] -and $_.Next.Operand.Name -eq 'PlayAudioClientRpc'})
    if($sites.Count -ne 1){throw 'Changed extraction sound category patch site.'}
    $emotes=Open-Assembly (Join-Path $ReleaseRoot 'BepInEx/plugins/FlipMods-TooManyEmotes/TooManyEmotes.dll')
    $type=$emotes.MainModule.GetType('TooManyEmotes.Patches.ThirdPersonEmoteController')
    foreach($name in @('gameplayCamera','emoteCamera','emoteCameraPivot','isPerformingEmote')) {if(!@($type.Fields|Where-Object Name -eq $name).Count){throw "Missing emote field: $name"}}
    if(!@($type.Properties|Where-Object Name -eq 'localPlayerCameraContainer').Count){throw 'Missing emote camera-container getter.'}
    $masked=$base.MainModule.GetType('MaskedPlayerEnemy')
    foreach($name in @('maskTypes','maskEyesGlow','maskEyesGlowLight')){if(!@($masked.Fields|Where-Object Name -eq $name).Count){throw "Missing mask visual field: $name"}}
    foreach($name in @('Update','SetMaskType','SetMaskGlow','SetVisibilityOfMaskedEnemy')){Get-Method $masked $name|Out-Null}
    $skinPath=Get-ChildItem (Join-Path $ReleaseRoot 'BepInEx/plugins/ALAN_TEAM-SkinwalkersCompat') -Recurse -Filter '*.dll'|Select-Object -First 1
    $skin=Open-Assembly $skinPath.FullName
    $behaviour=$skin.MainModule.GetType('SkinwalkersCompat.SkinwalkerBehaviour')
    foreach($name in @('ai','audioSource','nextTimeToPlayAudio')){if(!@($behaviour.Fields|Where-Object Name -eq $name).Count){throw "Missing voice field: $name"}}
    foreach($name in @('Initialize','AttemptPlaySound','SetNextTime')){Get-Method $behaviour $name|Out-Null}
    $sample=@($skin.MainModule.GetType('SkinwalkersCompat.SkinwalkerModPersistent').Methods|Where-Object {$_.Name -eq 'TryGetSample' -and $_.Parameters.Count -eq 2 -and $_.ReturnType.FullName -eq 'System.Boolean'})
    if($sample.Count -ne 1){throw 'Voice sample hook signature changed.'}
    $trapDll=Get-ChildItem (Join-Path $ReleaseRoot 'BepInEx/plugins/HQ_Team-LethalThingsReloaded') -Recurse -Filter LethalThings.dll|Select-Object -First 1
    $trap=(Open-Assembly $trapDll.FullName).MainModule.GetType('LethalThings.MonoBehaviours.TeleporterTrap')
    foreach($name in @('OnTriggerStay','TeleportEnemy','TeleportEnemyCoroutine','PlayPrimeServerRpc','TeleportPlayerServerRpc')) {
        Get-Method $trap $name|Out-Null
    }
    foreach($name in @('teleportCooldown','teleportingAI')) {
        if(!@($trap.Fields|Where-Object Name -eq $name).Count){throw "Missing trap field: $name"}
    }
    $playerRpc=Get-Method $trap 'TeleportPlayerServerRpc'
    Assert-Count $playerRpc '*::TeleportPlayerClientRpc(System.Int32,UnityEngine.Vector3)' 1
    $screamsDll=Get-ChildItem (Join-Path $ReleaseRoot 'BepInEx/plugins/egeadam-MoreScreams') -Recurse -Filter MoreScreams.dll|Select-Object -First 1
    $screams=(Open-Assembly $screamsDll.FullName).MainModule
    $voiceConfig=$screams.GetType('MoreScreams.Patches.AudioConfig')
    foreach($name in @('get_DeadBodyT','get_AudioSourceT','get_IsAliveOrShuttedUp')) {Get-Method $voiceConfig $name|Out-Null}
    if(!@($voiceConfig.Fields|Where-Object Name -eq 'playerControllerB').Count){throw 'Missing death voice player field'}
    Get-Method ($screams.GetType('MoreScreams.Patches.UpdatePlayerVoiceEffectsPatch')) 'Prefix'|Out-Null
    Write-Host 'PASS: real pinned DLL targets, RPC execution stage, both pickup sites, camera calls, server defusal write and the exact LGU sound-category bug.'
} finally { foreach($a in $assemblies){$a.Dispose()} }
