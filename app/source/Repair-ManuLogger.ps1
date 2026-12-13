function Repair-CegaManuLogger([string]$BepRoot) {
    $path=Join-Path $BepRoot 'plugins/Generic_GMD-ManuLib/ManuLib.dll'
    if ((Get-FileHash -LiteralPath $path).Hash -ne '8E92571911F719F8B8E8CE352BBFF607C078C7C60F8BC4AB32EA2A257154FC8D') { throw 'Unknown ManuLib DLL; refusing to patch.' }
    if (!('Mono.Cecil.AssemblyDefinition' -as [type])) { [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $BepRoot 'core/Mono.Cecil.dll'))) | Out-Null }
    $assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($path)
    $bep=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $BepRoot 'core/BepInEx.dll'))
    $temporary=$path+'.cega.tmp'
    try {
        $factory=$bep.MainModule.GetType('BepInEx.Logging.Logger').Methods | Where-Object { $_.Name -eq 'CreateLogSource' -and $_.Parameters.Count -eq 1 }
        if (@($factory).Count -ne 1) { throw 'BepInEx logger factory signature changed.' }
        $reference=$assembly.MainModule.ImportReference($factory)
        $type=$assembly.MainModule.GetType('ManuLib.MLRunOnWakeup')
        foreach($name in @('Awake','Start','OnEnable','OnDisable')) {
            $method=$type.Methods | Where-Object Name -eq $name
            $loads=@($method.Body.Instructions | Where-Object { $_.OpCode.Code -eq 'Ldsfld' -and $_.Operand.FullName -eq 'BepInEx.Logging.ManualLogSource ManuLib.Plugin::ManuLogger' })
            if ($loads.Count -ne 1) { throw "Unexpected ManuLib callback: $name" }
            $load=$loads[0]; $next=$load.Next
            $il=$method.Body.GetILProcessor()
            # Preserve the event; initialize only its missing logger.
            foreach($instruction in @(
                [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Dup),
                [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Brtrue,$next),
                [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Pop),
                [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldstr,'ManuLib'),
                [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Call,$reference),
                [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Dup),
                [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Stsfld,$load.Operand)
            )) { $il.InsertBefore($next,$instruction) }
        }
        $assembly.Write($temporary)
    } finally { $assembly.Dispose(); $bep.Dispose() }
    Move-Item -LiteralPath $temporary -Destination $path -Force
    Write-Host 'REPAIRED: ManuLib callback logger initialization; UnityEvents preserved.'
}
