$ErrorActionPreference='Stop'
$source=Split-Path -Parent $PSScriptRoot
$tempParent=[IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$fixture=Join-Path $tempParent ('cega-plugin-integrity-'+[guid]::NewGuid().ToString('N'))
try {
    New-Item -ItemType Directory -Path (Join-Path $fixture 'source') -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $source 'source/CEGA.RuntimeFixes') -Destination (Join-Path $fixture 'source') -Recurse
    Copy-Item -LiteralPath (Join-Path $source 'source/CEGA.Shlyopok') -Destination (Join-Path $fixture 'source') -Recurse
    Copy-Item -LiteralPath (Join-Path $source 'source/CEGA.SoloAdmin') -Destination (Join-Path $fixture 'source') -Recurse
    foreach($name in @('Build-PluginIntegrity.ps1','Build-RuntimeFixes.ps1','Build-RussianFont.ps1','Build-Shlyopok.ps1','Build-SoloAdmin.ps1','plugin-builds.json','CEGARussianFont.cs','CEGAContractText.cs','CEGAScanTextGuard.cs','CEGAScanFont.cs','CEGAFontAtlasDiagnostics.cs','CEGAInterfaceText.cs')) {
        Copy-Item -LiteralPath (Join-Path $source ('source/'+$name)) -Destination (Join-Path $fixture 'source')
    }
    foreach($name in @('CEGARuntimeFixes','CEGARussianFont','CEGAShlyopok','CEGASoloAdmin')) {
        $relative="extras/BepInEx/plugins/$name"
        New-Item -ItemType Directory -Path (Join-Path $fixture $relative) -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $source "$relative/$name.dll") -Destination (Join-Path $fixture $relative)
    }
    $verify=Join-Path $fixture 'source/Build-PluginIntegrity.ps1'
    & $verify -ReleaseRoot $fixture -Verify
    foreach($relative in @('source/CEGAInterfaceText.cs','source/CEGA.RuntimeFixes/Startup/AutoOnlineStartup.cs',
        'source/CEGA.Shlyopok/ShlyopokVisual.cs','source/CEGA.Shlyopok/ShlyopokSpace.cs',
        'source/CEGA.Shlyopok/ShlyopokPlugin.cs','source/CEGA.Shlyopok/mesh.bin','source/CEGA.Shlyopok/coat-atlas.png','source/CEGAScanFont.cs',
        'extras/BepInEx/plugins/CEGARuntimeFixes/CEGARuntimeFixes.dll','extras/BepInEx/plugins/CEGARussianFont/CEGARussianFont.dll',
        'extras/BepInEx/plugins/CEGAShlyopok/CEGAShlyopok.dll','source/CEGA.SoloAdmin/SoloAuthority.cs',
        'extras/BepInEx/plugins/CEGASoloAdmin/CEGASoloAdmin.dll')) {
        $file=Join-Path $fixture $relative
        $original=[IO.File]::ReadAllBytes($file)
        try {
            $stream=[IO.File]::Open($file,[IO.FileMode]::Append)
            try {$stream.WriteByte($(if ($relative -like '*.sha256') { 65 } else { 10 }))} finally {$stream.Dispose()}
            $failed=$false
            try {& $verify -ReleaseRoot $fixture -Verify} catch {$failed=$true}
            if(!$failed){throw "Integrity check accepted modified $relative"}
        } finally {[IO.File]::WriteAllBytes($file,$original)}
    }
    Write-Host 'PASS: stale source, assets and changed DLLs are rejected for all tracked plugins.'
} finally {
    $full=[IO.Path]::GetFullPath($fixture)
    if((Split-Path $full -Parent).TrimEnd('\') -ne $tempParent.TrimEnd('\') -or (Split-Path $full -Leaf) -notmatch '^cega-plugin-integrity-[a-f0-9]{32}$'){throw 'Unexpected fixture path'}
    if(Test-Path -LiteralPath $full){Remove-Item -LiteralPath $full -Recurse -Force}
}
