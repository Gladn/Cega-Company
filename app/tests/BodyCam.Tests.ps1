param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference='Stop'
$ReleaseRoot=(Resolve-Path -LiteralPath $ReleaseRoot).ProviderPath
$compiler=Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$fixture=Join-Path ([IO.Path]::GetTempPath()) ('bodycam-tests-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
$exe=Join-Path $fixture 'BodyCam.exe'
& $compiler /nologo /target:exe ('/out:'+$exe) (Join-Path $ReleaseRoot 'source/CEGASpectatorFeedPolicy.cs') (Join-Path $PSScriptRoot 'BodyCamSpectator.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Independent body cam fixture compilation failed.' }
& $exe
if ($LASTEXITCODE -ne 0) { throw 'Independent body cam fixture failed.' }
$legacy=Join-Path $fixture 'LegacyBodyCam.exe'
& $compiler /nologo /target:exe ('/out:'+$legacy) (Join-Path $ReleaseRoot 'source/CEGABodyCamFeed.cs') (Join-Path $PSScriptRoot 'BodyCam.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Legacy body cam fixture compilation failed.' }
& $legacy
if ($LASTEXITCODE -ne 0) { throw 'Legacy body cam fixture failed.' }
$camera=Get-Content -LiteralPath (Join-Path $ReleaseRoot 'extras/BepInEx/config/cega.company.bodycamspectator.cfg') -Raw -Encoding UTF8
foreach ($line in @('EnableCamera = true','DisableCameraWhileTargetIsOnShip = false','Resolution = 320','Framerate = 20','RenderDistance = 25')) {
    if ($camera -notmatch ('(?m)^'+[regex]::Escape($line)+'\s*$')) { throw "Body cam preset missing: $line" }
}
if (Test-Path -LiteralPath (Join-Path $ReleaseRoot 'extras/BepInEx/config/Zaggy1024.OpenBodyCams.cfg')) { throw 'Stock OpenBodyCams config is still packaged.' }
$configuration=Get-Content -LiteralPath (Join-Path $ReleaseRoot 'CONFIGURATION.md') -Raw -Encoding UTF8
if ($configuration -notmatch 'EnableCamera = true') { throw 'CONFIGURATION.md does not keep the camera enabled.' }
if ($configuration -notmatch 'DisableCameraWhileTargetIsOnShip = false') { throw 'CONFIGURATION.md still turns the body cam off on the ship.' }
if ($configuration -notmatch 'cega\.company\.bodycamspectator\.cfg') { throw 'CONFIGURATION.md does not name the spectator preset.' }
Write-Host 'PASS: independent feed watchdog, legacy feed fixture and always-on preset.'
$crew=Join-Path $fixture 'CrewLook.exe'
& $compiler /nologo /target:exe ('/out:'+$crew) (Join-Path $ReleaseRoot 'source/CEGACrewLook.cs') (Join-Path $PSScriptRoot 'CrewLook.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Crew look fixture compilation failed.' }
& $crew
if ($LASTEXITCODE -ne 0) { throw 'Crew look fixture failed.' }
$motion=Join-Path $fixture 'PlayerMotion.exe'
& $compiler /nologo /target:exe ('/out:'+$motion) (Join-Path $ReleaseRoot 'source/CEGAPlayerMotion.cs') (Join-Path $PSScriptRoot 'PlayerMotion.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Player motion fixture compilation failed.' }
& $motion
if ($LASTEXITCODE -ne 0) { throw 'Player motion fixture failed.' }
$loot=Join-Path $fixture 'CarriedLoot.exe'
& $compiler /nologo /target:exe ('/out:'+$loot) (Join-Path $ReleaseRoot 'source/CEGACarriedLoot.cs') (Join-Path $PSScriptRoot 'CarriedLoot.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Carried loot fixture compilation failed.' }
& $loot
if ($LASTEXITCODE -ne 0) { throw 'Carried loot fixture failed.' }
$act=Join-Path $fixture 'PlayerAct.exe'
& $compiler /nologo /target:exe ('/out:'+$act) (Join-Path $ReleaseRoot 'source/CEGAPlayerAct.cs') (Join-Path $PSScriptRoot 'PlayerAct.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Player act fixture compilation failed.' }
& $act
if ($LASTEXITCODE -ne 0) { throw 'Player act fixture failed.' }
$christmas=Join-Path $fixture 'Christmas.exe'
& $compiler /nologo /target:exe ('/out:'+$christmas) (Join-Path $ReleaseRoot 'source/CEGAChristmas.cs') (Join-Path $PSScriptRoot 'Christmas.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Christmas fixture compilation failed.' }
& $christmas
if ($LASTEXITCODE -ne 0) { throw 'Christmas fixture failed.' }
$emote=Join-Path $fixture 'PlayerEmote.exe'
& $compiler /nologo /target:exe ('/out:'+$emote) (Join-Path $ReleaseRoot 'source/CEGAPlayerEmote.cs') (Join-Path $PSScriptRoot 'PlayerEmote.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Player emote fixture compilation failed.' }
& $emote
if ($LASTEXITCODE -ne 0) { throw 'Player emote fixture failed.' }
