function Repair-CegaTextGetter([string]$BepRoot) {
    $path=Join-Path $BepRoot 'plugins/RTLC-XUnity_AutoTranslator/XUnity.AutoTranslator/XUnity.AutoTranslator.Plugin.Core.dll'
    if((Get-FileHash -LiteralPath $path).Hash -ne '2494ECC74D32EFBCACA541CC41E5E9A37E37B58D74C213036F1EB9ED3438D13D'){throw 'Unknown translator DLL; refusing to patch.'}
    if(!('Mono.Cecil.AssemblyDefinition' -as [type])){[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $BepRoot 'core/Mono.Cecil.dll')))|Out-Null}
    $a=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($path)
    $temp=$path+'.cega.tmp'
    try {
        $m=$a.MainModule.GetType('XUnity.AutoTranslator.Plugin.Core.Utilities.TextGetterCompatModeHelper').Methods|Where-Object Name -eq ReplaceTextWithOriginal
        $calls=@($m.Body.Instructions|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.FullName -eq 'System.Reflection.MethodBase System.Diagnostics.StackFrame::GetMethod()'})
        $fallback=@($m.Body.Instructions|Where-Object {$_.OpCode.Code -eq 'Ldarg_1' -and $_.Next.OpCode.Code -eq 'Ldloc_0'})
        if($calls.Count -ne 1 -or $fallback.Count -ne 2){throw 'Unexpected translator compatibility method.'}
        $next=$calls[0].Next
        if($next.Operand.Name -ne 'get_DeclaringType'){throw 'Unexpected caller inspection.'}
        $il=$m.Body.GetILProcessor()
        foreach($i in @(
            [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Dup),
            [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Brtrue,$next),
            [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Pop),
            [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Br,$fallback[1])
        )){$il.InsertBefore($next,$i)}
        $a.Write($temp)
    } finally {$a.Dispose()}
    Move-Item -LiteralPath $temp -Destination $path -Force
    Write-Host 'REPAIRED: missing translator caller frame; original-text compatibility preserved.'
}
