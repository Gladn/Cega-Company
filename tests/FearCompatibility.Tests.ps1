param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference='Stop'
$bep=Join-Path $ReleaseRoot 'BepInEx'
Add-Type -Path (Join-Path $bep 'core/Mono.Cecil.dll')
$path=Join-Path $ReleaseRoot 'extras/BepInEx/plugins/CEGAFearCompatibility/CEGAFearCompatibility.dll'
$plugin=[Reflection.Assembly]::LoadFile([IO.Path]::GetFullPath($path))
$policy=$plugin.GetType('CEGACompany.FearPlayerPolicy').GetMethod('ShouldApply')
foreach ($local in @($false,$true)) {
    foreach ($controlled in @($false,$true)) {
        foreach ($dead in @($false,$true)) {
            $actual=$policy.Invoke($null, [object[]]@($local,$controlled,$dead))
            if ($actual -ne ($local -and $controlled -and !$dead)) { throw 'Incorrect compiled fear-player policy.' }
        }
    }
}
$fear=Get-ChildItem (Join-Path $bep 'plugins/HQ_Team-FearOverhauledFORK') -Recurse -Filter FearOverhauled.dll
$assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($fear.FullName)
try {
    $methods=@($assembly.MainModule.GetType('FearOverhauled.Patches.PlayerControllerBPatch').Methods | Where-Object Name -eq PostUpdate)
    if ($methods.Count -ne 1 -or !$methods[0].IsStatic -or $methods[0].ReturnType.FullName -ne 'System.Void' -or $methods[0].Parameters.Count -ne 1 -or $methods[0].Parameters[0].ParameterType.FullName -ne 'GameNetcodeStuff.PlayerControllerB') { throw 'Unsupported real Fear target signature.' }
} finally { $assembly.Dispose() }
$assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($path)
try {
    $guard=$assembly.MainModule.GetType('CEGACompany.FearCompatibility').Methods | Where-Object Name -eq AllowFearUpdate
    if ($guard.Parameters[0].Name -ne '__0') { throw 'Static Harmony prefix must address the target argument, not __instance.' }
    $fields=@($guard.Body.Instructions | Where-Object { $_.Operand -is [Mono.Cecil.FieldReference] } | ForEach-Object { $_.Operand.Name })
    foreach($name in @('playersManager','localPlayerController','isPlayerControlled','isPlayerDead')) {
        if ($fields -notcontains $name) { throw "Missing player guard: $name" }
    }
} finally { $assembly.Dispose() }
Write-Host 'PASS: eight compiled player states, real Fear target signature and local-player field guards.'
