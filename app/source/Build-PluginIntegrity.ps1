param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot),[switch]$Verify,[string]$RecordPlugin)
$ErrorActionPreference='Stop'
$ReleaseRoot=(Resolve-Path -LiteralPath $ReleaseRoot).ProviderPath
$manifest=Join-Path $ReleaseRoot 'source/plugin-builds.json'
$specs=@{
    RuntimeFixes=@{ Binary='extras/BepInEx/plugins/CEGARuntimeFixes/CEGARuntimeFixes.dll'; Builder='source/Build-RuntimeFixes.ps1'; Markers=@('EarlyStartup','AutoOnlineStartup','StartupSplashController') }
    RussianFont=@{ Binary='extras/BepInEx/plugins/CEGARussianFont/CEGARussianFont.dll'; Builder='source/Build-RussianFont.ps1'; Markers=@('TranslateInterfaceText','set_enableWordWrapping','set_enableAutoSizing') }
    Shlyopok=@{ Binary='extras/BepInEx/plugins/CEGAShlyopok/CEGAShlyopok.dll'; Builder='source/Build-Shlyopok.ps1'; Markers=@('ShlyopokPlugin','ShlyopokVisual','ShlyopokAssets','ShlyopokMusic') }
    SoloAdmin=@{ Binary='extras/BepInEx/plugins/CEGASoloAdmin/CEGASoloAdmin.dll'; Builder='source/Build-SoloAdmin.ps1'; Markers=@('SoloAdminPlugin','SoloAuthority','SoloSpawning','SoloMovement') }
}
function Get-PluginInputs([string]$Name) {
    $paths=@('source/Build-PluginIntegrity.ps1',$specs[$Name].Builder)
    if ($Name -eq 'RuntimeFixes') {
        $base=Join-Path $ReleaseRoot 'source/CEGA.RuntimeFixes'
        foreach($file in Get-ChildItem -LiteralPath $base -Recurse -File -Filter '*.cs') {
            $paths+=($file.FullName.Substring($ReleaseRoot.Length+1).Replace('\','/'))
        }
    } elseif ($Name -eq 'SoloAdmin') {
        foreach($file in Get-ChildItem -LiteralPath (Join-Path $ReleaseRoot 'source/CEGA.SoloAdmin') -File -Filter '*.cs') {
            $paths+=($file.FullName.Substring($ReleaseRoot.Length+1).Replace('\','/'))
        }
    } elseif ($Name -eq 'Shlyopok') {
        $paths+=@('source/CEGA.Shlyopok/ShlyopokAssets.cs','source/CEGA.Shlyopok/ShlyopokVisual.cs',
            'source/CEGA.Shlyopok/ShlyopokPlugin.cs','source/CEGA.Shlyopok/ShlyopokMusic.cs','source/CEGA.Shlyopok/Pack-Mesh.py',
            'source/CEGA.Shlyopok/mesh.bin','source/CEGA.Shlyopok/coat-atlas.png','source/CEGA.Shlyopok/music.wav')
    } else {
        $paths+=@('source/CEGARussianFont.cs','source/CEGAContractText.cs','source/CEGAScanTextGuard.cs','source/CEGAScanFont.cs','source/CEGAFontAtlasDiagnostics.cs','source/CEGAInterfaceText.cs')
    }
    [string[]]$ordered=$paths
    [Array]::Sort($ordered,[StringComparer]::Ordinal)
    return $ordered
}
function Get-PluginSourceHash([string]$Name) {
    $stream=[IO.MemoryStream]::new()
    $sha=[Security.Cryptography.SHA256]::Create()
    try {
        foreach($path in (Get-PluginInputs $Name)) {
            $fullPath=Join-Path $ReleaseRoot $path
            if ($Name -eq 'Shlyopok' -and $path -eq 'source/CEGA.Shlyopok/music.wav') {
                # The release embeds this original cue in the DLL and omits the loose WAV.
                $expected=(Get-Content -LiteralPath (Join-Path $ReleaseRoot 'source/CEGA.Shlyopok/music.sha256') -Raw).Trim()
                if ($expected -notmatch '^[a-f0-9]{64}$') { throw 'Invalid Shlyopok music checksum.' }
                if (Test-Path -LiteralPath $fullPath -PathType Leaf) {
                    if ((Get-FileHash -LiteralPath $fullPath -Algorithm SHA256).Hash -ine $expected) { throw 'Shlyopok music checksum mismatch.' }
                } elseif (Test-Path -LiteralPath (Join-Path $ReleaseRoot '.source-layout')) {
                    throw 'Shlyopok music source is missing.'
                }
                $text='sha256:'+$expected.ToLowerInvariant()
            } elseif ($Name -eq 'Shlyopok' -and [IO.Path]::GetExtension($path) -in @('.bin','.png')) {
                $text='sha256:'+(Get-FileHash -LiteralPath $fullPath -Algorithm SHA256).Hash.ToLowerInvariant()
            } else {
                $text=[IO.File]::ReadAllText($fullPath).Replace("`r`n","`n").Replace("`r","`n")
            }
            $bytes=[Text.Encoding]::UTF8.GetBytes($path+[char]0+$text+[char]0)
            $stream.Write($bytes,0,$bytes.Length)
        }
        $stream.Position=0
        return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','').ToLowerInvariant()
    } finally {$sha.Dispose(); $stream.Dispose()}
}
function Test-PluginMarkers([string]$Name) {
    $binary=Join-Path $ReleaseRoot $specs[$Name].Binary
    if(!(Test-Path -LiteralPath $binary -PathType Leaf)){throw "Missing plugin: $binary"}
    $ascii=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($binary))
    foreach($marker in $specs[$Name].Markers) {
        if(!$ascii.Contains($marker)){throw "Plugin $Name lacks expected metadata: $marker"}
    }
}
if($RecordPlugin) {
    if($Verify -or !$specs.ContainsKey($RecordPlugin)){throw 'Invalid plugin record request.'}
    Test-PluginMarkers $RecordPlugin
    $records=@{}
    if(Test-Path -LiteralPath $manifest) {
        $previous=[IO.File]::ReadAllText($manifest) | ConvertFrom-Json
        foreach($entry in $previous.plugins.PSObject.Properties){$records[$entry.Name]=$entry.Value}
    }
    $records[$RecordPlugin]=[ordered]@{
        sourceSha256=(Get-PluginSourceHash $RecordPlugin)
        binarySha256=(Get-FileHash -LiteralPath (Join-Path $ReleaseRoot $specs[$RecordPlugin].Binary) -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    $ordered=[ordered]@{}
    foreach($name in @('RuntimeFixes','RussianFont','Shlyopok','SoloAdmin')){if($records.ContainsKey($name)){$ordered[$name]=$records[$name]}}
    $json=([ordered]@{schemaVersion=1; plugins=$ordered} | ConvertTo-Json -Depth 5)
    [IO.File]::WriteAllText($manifest,$json+"`n",[Text.UTF8Encoding]::new($false))
    return
}
if(!$Verify){throw 'Specify -Verify or -RecordPlugin after a successful compilation.'}
if(!(Test-Path -LiteralPath $manifest -PathType Leaf)){throw 'Plugin build records are missing.'}
$data=[IO.File]::ReadAllText($manifest) | ConvertFrom-Json
if($data.schemaVersion -ne 1){throw 'Unsupported plugin build record.'}
foreach($name in @('RuntimeFixes','RussianFont','Shlyopok','SoloAdmin')) {
    $record=$data.plugins.$name
    if(!$record){throw "Missing build record for $name."}
    Test-PluginMarkers $name
    if((Get-PluginSourceHash $name) -ne $record.sourceSha256){throw "Stale $name source. Rebuild the plugin."}
    $hash=(Get-FileHash -LiteralPath (Join-Path $ReleaseRoot $specs[$name].Binary) -Algorithm SHA256).Hash.ToLowerInvariant()
    if($hash -ne $record.binarySha256){throw "Unexpected $name DLL. Rebuild the plugin."}
}
Write-Host 'PASS: plugin source and binary records match.'
