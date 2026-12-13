function Repair-CegaCasinoApi([string]$BepRoot) {
    $path = Join-Path $BepRoot 'plugins\mrgrm7-LethalCasino\mrgrm7.LethalCasino.dll'
    $expected = '729F877D8C79E32BDE3B82C295E9C655F824660BF1A1A043C800FB248268C5EF'
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $expected) { throw 'Unexpected Casino 1.1.3 DLL; refusing to rewrite an unknown assembly.' }
    if (!('Mono.Cecil.AssemblyDefinition' -as [type])) { [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $BepRoot 'core\Mono.Cecil.dll'))) | Out-Null }
    $resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
    $resolver.AddSearchDirectory((Join-Path $BepRoot 'core'))
    $reader = New-Object Mono.Cecil.ReaderParameters
    $reader.AssemblyResolver = $resolver
    $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($path, $reader)
    $temporary = $path + '.v19.tmp'
    try {
        $roulette = $assembly.MainModule.GetType('LethalCasino.Custom.Roulette')
        $method = @($roulette.Methods | Where-Object Name -eq 'UpdateLocalPlayerBetHUD')
        if ($method.Count -ne 1) { throw 'Casino roulette method not found.' }
        $instructions = $method[0].Body.Instructions
        $matches = @($instructions | Where-Object { $_.OpCode.Code -eq [Mono.Cecil.Cil.Code]::Ldfld -and $_.Operand.FullName -eq 'UnityEngine.UI.Image HUDManager::loadingDarkenScreen' })
        if ($matches.Count -ne 1) { throw 'Unexpected Casino roulette IL.' }
        $index = $instructions.IndexOf($matches[0])
        if ($instructions[$index-1].Operand.FullName -ne 'HUDManager HUDManager::get_Instance()' -or
            $instructions[$index+1].OpCode.Code -ne [Mono.Cecil.Cil.Code]::Ldc_I4_0 -or
            $instructions[$index+2].Operand.FullName -ne 'System.Void UnityEngine.Behaviour::set_enabled(System.Boolean)') { throw 'Unexpected legacy darkening sequence.' }
        # The removed v81 image was only disabled here. Keep all bet text and accounting.
        foreach ($i in (($index-1)..($index+2))) { $instructions[$i].OpCode = [Mono.Cecil.Cil.OpCodes]::Nop; $instructions[$i].Operand = $null }
        # The separately installed v81 patch already bypasses this obsolete menu warning.
        # Remove its invalid call as well, so it cannot fail if reached through another hook.
        $menu = $assembly.MainModule.GetType('LethalCasino.Patches.MenuManagerPatch')
        $check = @($menu.Methods | Where-Object Name -eq 'CheckModConflicts')
        if ($check.Count -ne 1 -or $check[0].ReturnType.FullName -ne 'System.Void') { throw 'Casino conflict-warning method not found.' }
        if (!@($check[0].Body.Instructions | Where-Object { $_.Operand -and $_.Operand.ToString() -like '*MenuManager::DisplayMenuNotification*' }).Count) { throw 'Unexpected Casino warning IL.' }
        $check[0].Body.Instructions.Clear()
        $check[0].Body.ExceptionHandlers.Clear()
        $check[0].Body.Variables.Clear()
        $check[0].Body.Instructions.Add([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ret))
        $assembly.Write($temporary)
    } finally { $assembly.Dispose(); $resolver.Dispose() }
    Move-Item -LiteralPath $temporary -Destination $path -Force -ErrorAction Stop
    Write-Host 'REPAIRED: Casino 1.1.3 v81 roulette HUD and obsolete menu warning.'
}
function Disable-CegaOnlineTranslators([string]$BepRoot) {
    $prefix=[IO.Path]::GetFullPath($BepRoot).TrimEnd('\')+'\'
    $target=[IO.Path]::GetFullPath((Join-Path $BepRoot 'plugins\RTLC-XUnity_AutoTranslator\XUnity.AutoTranslator\Translators'))
    if (!$target.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe translator directory.' }
    $probe=$target
    while ($probe.Length -ge $prefix.Length) {
        if ((Test-Path -LiteralPath $probe) -and ((Get-Item -LiteralPath $probe -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Translator directory contains a link.' }
        $probe=Split-Path -Parent $probe
    }
    if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Recurse -Force -ErrorAction Stop }
    New-Item -ItemType Directory -Path $target -Force | Out-Null
    Write-Host 'Offline localization: online translator modules and external executables excluded.'
}
