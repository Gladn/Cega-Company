param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot),[string]$FixtureParent=$env:TEMP,[string]$PythonExecutable,[switch]$OnlyHarness)
$ErrorActionPreference='Stop'
$ReleaseRoot=(Resolve-Path -LiteralPath $ReleaseRoot).ProviderPath
$fixture=Join-Path (Resolve-Path -LiteralPath $FixtureParent).ProviderPath ('runtime-fix-tests-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
$compiler=Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$exe=Join-Path $fixture 'Regression.exe'
$fixSources = @(Get-ChildItem -LiteralPath (Join-Path $ReleaseRoot 'source/CEGA.RuntimeFixes') -Recurse -File -Filter '*.cs' | Sort-Object FullName | ForEach-Object FullName)
$harnesses = @('RuntimeFixes.Harness.cs', 'Startup.Stubs.cs', 'GameplayFixes.Harness.cs', 'Pacing.Harness.cs', 'VoiceProfile.Harness.cs', 'CrewAppearance.Harness.cs') | ForEach-Object { Join-Path $PSScriptRoot $_ }
$gameplaySources = @('CEGAMimicBalance.cs', 'CEGAVoiceProfile.cs', 'CEGAVoicePolicy.cs', 'CEGACreatureVoiceState.cs', 'CEGABaitBridge.cs', 'CEGAVoiceTransfer.cs', 'CEGAVoiceWire.cs', 'CEGAVoiceLibrary.cs', 'CEGAVoiceLibrary.Packets.cs', 'CEGAVoiceLibrary.Storage.cs', 'CEGALocalVoiceCapture.cs', 'CEGABackgroundMusic.cs', 'CEGACrewAppearance.cs', 'CEGACrewLook.cs') | ForEach-Object { Join-Path $ReleaseRoot ('source/'+$_) }
& $compiler /nologo /codepage:65001 /target:exe /nowarn:0067,0649 ('/out:'+$exe) @harnesses @fixSources @gameplaySources
if ($LASTEXITCODE -ne 0) { throw 'Fixture compilation failed.' }
& $exe
if ($LASTEXITCODE -ne 0) { throw 'Runtime regression fixture failed.' }
if ($OnlyHarness) { return }
Add-Type -Path (Join-Path $ReleaseRoot 'BepInEx/core/Mono.Cecil.dll')
$assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $ReleaseRoot 'BepInEx/plugins/Generic_GMD-ManuLib/ManuLib.dll'))
try {
    foreach($name in @('Awake','Start','OnEnable','OnDisable')) {
        $method=$assembly.MainModule.GetType('ManuLib.MLRunOnWakeup').Methods | Where-Object Name -eq $name
        $calls=@($method.Body.Instructions | Where-Object {$_.Operand -is [Mono.Cecil.MethodReference]} | ForEach-Object {$_.Operand.FullName})
        if (@($calls | Where-Object {$_ -like '*UnityEvent::Invoke()*'}).Count -ne 1 -or @($calls | Where-Object {$_ -like '*Logger::CreateLogSource*'}).Count -ne 1) { throw "Event/logger fix missing: $name" }
    }
} finally { $assembly.Dispose() }
Write-Host 'PASS: all four real ManuLib callbacks retain their UnityEvent and create a missing logger.'
$casino = Get-Content -LiteralPath (Join-Path $ReleaseRoot 'extras/BepInEx/config/mrgrm7.LethalCasino.cfg') -Raw -Encoding UTF8
if ($casino -notmatch '(?m)^OverallDifficulty = CEGA\s*$') { throw 'Casino difficulty preset still replaces the custom odds.' }
function Sum-Casino([string]$pattern) {
    $sum = 0
    foreach ($match in [regex]::Matches($casino, $pattern)) { $sum += [double]$match.Groups[1].Value }
    return $sum
}
if ([math]::Abs((Sum-Casino '(?m)^SlotsChance\w+ = ([0-9.]+)\s*$') - 100) -gt 0.01) { throw 'Slot chances do not add up to 100.' }
if ([math]::Abs((Sum-Casino '(?m)^WheelChance\w+ = ([0-9.]+)\s*$') - 100) -gt 0.01) { throw 'Wheel chances do not add up to 100.' }
Write-Host 'PASS: casino odds stay custom and add up to 100.'
if ($PythonExecutable) {
    $assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $ReleaseRoot 'BepInEx/plugins/Y4NGZ313-Contracted/Y4NGZCompany.dll'))
    try {
        $type=$assembly.MainModule.GetType('Y4NGZCompany.Escalations.Bundy.BundyVoiceTable')
        $names=@($type.Methods | Where-Object Name -eq '.cctor' | ForEach-Object {$_.Body.Instructions} | Where-Object {$_.OpCode.Code -eq 'Ldstr'} | ForEach-Object {$_.Operand} | Sort-Object -Unique)
        $names | ConvertTo-Json | Set-Content (Join-Path $fixture 'voices.json') -Encoding UTF8
    } finally { $assembly.Dispose() }
    $assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $ReleaseRoot 'BepInEx/plugins/Beaniebe-Beanie_Lib/LethalGravityControl.dll'))
    try {
        $type=$assembly.MainModule.GetType('CustomShotgun')
        if (!$type) { throw 'Original CustomShotgun class is missing.' }
        @($type.Fields | Where-Object IsPublic | ForEach-Object Name) | ConvertTo-Json | Set-Content (Join-Path $fixture 'fields.json') -Encoding UTF8
    } finally { $assembly.Dispose() }
    & $PythonExecutable (Join-Path $PSScriptRoot 'ContentAssets.Tests.py') (Join-Path $ReleaseRoot 'BepInEx') (Join-Path $fixture 'voices.json') (Join-Path $fixture 'fields.json')
    if ($LASTEXITCODE -ne 0) { throw 'Content resource verification failed.' }
}
