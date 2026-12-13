param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference='Stop'
Add-Type -Path (Join-Path $ReleaseRoot 'BepInEx/core/Mono.Cecil.dll')
$path=Join-Path $ReleaseRoot 'BepInEx/plugins/RTLC-XUnity_AutoTranslator/XUnity.AutoTranslator/XUnity.AutoTranslator.Plugin.Core.dll'
$a=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($path)
try {
    $m=$a.MainModule.GetType('XUnity.AutoTranslator.Plugin.Core.Utilities.TextGetterCompatModeHelper').Methods|Where-Object Name -eq ReplaceTextWithOriginal
    $call=@($m.Body.Instructions|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.FullName -eq 'System.Reflection.MethodBase System.Diagnostics.StackFrame::GetMethod()'})
    if($call.Count -ne 1){throw 'Unexpected stack frame inspection.'}
    $guard=@($call[0].Next,$call[0].Next.Next,$call[0].Next.Next.Next,$call[0].Next.Next.Next.Next)
    if(($guard|ForEach-Object {$_.OpCode.Code.ToString()}) -join ',' -ne 'Dup,Brtrue,Pop,Br'){throw 'Missing null-frame guard.'}
    if($guard[1].Operand.Operand.Name -ne 'get_DeclaringType' -or $guard[3].Operand.OpCode.Code -ne 'Ldarg_1' -or $guard[3].Operand.Next.Next.Operand.Name -ne 'get_OriginalText'){throw 'Wrong null-frame fallback semantics.'}
    # Execute the four actual guard instructions from the patched DLL in a tiny
    # engine-free method, mapping their two destinations to observable results.
    $probe=[Reflection.Emit.DynamicMethod]::new('TextGetterFrameProbe',[string],[Type[]]@([Reflection.MethodBase],[string],[string]))
    $il=$probe.GetILGenerator();$normal=$il.DefineLabel();$original=$il.DefineLabel()
    $il.Emit([Reflection.Emit.OpCodes]::Ldarg_0)
    foreach($i in $guard){switch($i.OpCode.Code.ToString()){
        Dup {$il.Emit([Reflection.Emit.OpCodes]::Dup)}
        Brtrue {$il.Emit([Reflection.Emit.OpCodes]::Brtrue,$normal)}
        Pop {$il.Emit([Reflection.Emit.OpCodes]::Pop)}
        Br {$il.Emit([Reflection.Emit.OpCodes]::Br,$original)}
    }}
    $il.MarkLabel($normal);$il.Emit([Reflection.Emit.OpCodes]::Pop);$il.Emit([Reflection.Emit.OpCodes]::Ldarg_2);$il.Emit([Reflection.Emit.OpCodes]::Ret)
    $il.MarkLabel($original);$il.Emit([Reflection.Emit.OpCodes]::Ldarg_1);$il.Emit([Reflection.Emit.OpCodes]::Ret)
    $delegate=$probe.CreateDelegate([Func[Reflection.MethodBase,string,string,string]])
    if($delegate.Invoke($null,'original','translated') -ne 'original'){throw 'Null frame failed to preserve original text.'}
    $method=[string].GetMethod('ToString',[Type[]]@())
    if($delegate.Invoke($method,'original','translated') -ne 'translated'){throw 'Valid caller changed path.'}
    Write-Host 'PASS: real translator null-frame guard executes both branches and preserves original-text fallback.'
} finally {$a.Dispose()}
