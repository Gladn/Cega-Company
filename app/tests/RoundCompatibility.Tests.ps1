$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root 'source/CEGA.RuntimeFixes'
$files = @('Networking/PrefabRegistrationFix.cs','Networking/DisconnectCallbackFix.cs',
    'Traps/CooldownLifecycleFix.cs','Ship/CatSaveIndexFix.cs','PatchTarget.cs') |
    ForEach-Object { Join-Path $source $_ }
$files += Join-Path $root 'source/CEGAFontAtlasDiagnostics.cs'
$exe = Join-Path $env:TEMP ('cega-round-' + [guid]::NewGuid().ToString('N') + '.exe')
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
    & $compiler /nologo /target:exe /nowarn:0649 ('/out:' + $exe) @files (Join-Path $PSScriptRoot 'RoundCompatibility.Harness.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Round compatibility fixture compilation failed.' }
    & $exe
    if ($LASTEXITCODE -ne 0) { throw 'Round compatibility fixture failed.' }
} finally {
    if (Test-Path -LiteralPath $exe -PathType Leaf) { Remove-Item -LiteralPath $exe -Force }
}

. (Join-Path $root 'Presets.ps1')
foreach ($accent in @([char]0xfffd,[char]0x00c9)) {
    $folder = Join-Path $env:TEMP ('cega-tracks-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $folder -ErrorAction Stop | Out-Null
    try {
        $grave = if ([int]$accent -eq 0xfffd) { $accent } else { [char]0x00e8 }
        $before = @("${accent}quinoxe.mp3","Oxyg${grave}ne.mp3","Other${accent}.mp3")
        $after = @('Equinoxe.mp3','Oxygene.mp3',"Other${accent}.mp3")
        foreach ($name in $before) { [IO.File]::WriteAllText((Join-Path $folder $name),$name) }
        Repair-CegaBackgroundTrackNames $folder
        Repair-CegaBackgroundTrackNames $folder
        for ($i=0; $i -lt $after.Count; $i++) {
            $content = [IO.File]::ReadAllText((Join-Path $folder $after[$i]))
            if ($content -cne $before[$i]) { throw "Unexpected content in $($after[$i])" }
        }
    } finally {
        foreach ($name in ($before + $after)) {
            $path = Join-Path $folder $name
            if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path -Force }
        }
        [IO.Directory]::Delete($folder)
    }
}
Write-Host 'PASS: repeated background track name repair preserves file contents.'
