function Repair-CegaOpenLibTerminal([string]$BepRoot) {
    $path=Join-Path $BepRoot 'plugins/darmuh-OpenLib/OpenLib.dll'
    if ((Get-FileHash -LiteralPath $path).Hash -ne '6F3F233F6DEDF0EBB404810B9033674F7706757CD91117DA24823D1C8CE0A878') {
        throw 'Unknown OpenLib DLL; update the v81 terminal patch before changing the pinned package.'
    }
    if (!('Mono.Cecil.AssemblyDefinition' -as [type])) {
        [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $BepRoot 'core/Mono.Cecil.dll'))) | Out-Null
    }
    $assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($path)
    $temporary=$path+'.cega.tmp'
    try {
        $module=$assembly.MainModule
        $sites=@(foreach ($type in $module.GetTypes()) {
            foreach ($method in $type.Methods) {
                if (!$method.HasBody) { continue }
                foreach ($instruction in $method.Body.Instructions) {
                    if ($instruction.OpCode.Code -eq 'Newobj' -and $instruction.Operand.FullName -eq 'System.Void CompatibleNoun::.ctor()') {
                        $instruction
                    }
                }
            }
        })
        if ($sites.Count -ne 8) { throw 'Unexpected OpenLib CompatibleNoun constructor call sites.' }
        $types=@{}
        foreach ($type in $module.GetTypeReferences()) { $types[$type.FullName]=$type }
        $constructor=[Mono.Cecil.MethodReference]::new('.ctor',$module.TypeSystem.Void,$types['CompatibleNoun'])
        $constructor.HasThis=$true
        foreach ($name in 'TerminalKeyword','TerminalNode') {
            if (!$types[$name]) { throw "OpenLib terminal type missing: $name" }
            $constructor.Parameters.Add([Mono.Cecil.ParameterDefinition]::new($types[$name]))
        }
        # v81's constructor only sets noun and result. OpenLib fills both fields
        # after construction, including paths that intentionally leave one null.
        $flags=[Enum]::Parse([Mono.Cecil.MethodAttributes],'Assembly, Static')
        $factory=[Mono.Cecil.MethodDefinition]::new('CreateEmptyCompatibleNounV81',$flags,$types['CompatibleNoun'])
        $module.GetType('OpenLib.CoreMethods.AddingThings').Methods.Add($factory)
        $il=$factory.Body.GetILProcessor()
        $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldnull)
        $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldnull)
        $il.Emit([Mono.Cecil.Cil.OpCodes]::Newobj,$constructor)
        $il.Emit([Mono.Cecil.Cil.OpCodes]::Ret)
        foreach ($site in $sites) {
            $site.OpCode=[Mono.Cecil.Cil.OpCodes]::Call
            $site.Operand=$factory
        }
        $assembly.Write($temporary)
    } finally { $assembly.Dispose() }
    Move-Item -LiteralPath $temporary -Destination $path -Force
    Write-Host 'REPAIRED: all eight OpenLib CompatibleNoun allocations use the v81 terminal constructor.'
}
