param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot),[string]$FixtureParent=$env:TEMP)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

$fixture=Join-Path (Resolve-Path -LiteralPath $FixtureParent).Path ('runtime-bootstrap-'+[guid]::NewGuid().ToString('N'))
$base=Join-Path $fixture 'app'
$profileFixture=Join-Path $fixture 'profile'
$archive=Join-Path $fixture 'runtime.zip'
$payload=Join-Path $fixture 'runtime-source'
New-Item -ItemType Directory -Path (Join-Path $base 'source'),$payload,$profileFixture | Out-Null
Set-Content -LiteralPath (Join-Path $payload 'dotnet.exe') 'runtime fixture'
[IO.Compression.ZipFile]::CreateFromDirectory($payload,$archive)
$checksum=(Get-FileHash -LiteralPath $archive -Algorithm SHA512).Hash.ToLowerInvariant()
$spec=Join-Path $base 'source/runtime.json'
@{version='10.0.0';url='https://example.invalid/runtime.zip';sha512=$checksum} | ConvertTo-Json | Set-Content -LiteralPath $spec -Encoding UTF8

$builder=Join-Path (Resolve-Path -LiteralPath $ReleaseRoot).Path 'Build.ps1'
$syntax=[System.Management.Automation.Language.Parser]::ParseFile($builder,[ref]$null,[ref]$null)
$bootstrap=$syntax.Find({param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'Initialize-CegaRuntime'},$true)
. ([scriptblock]::Create($bootstrap.Extent.Text))

$script:downloadCount=0
$script:downloadFails=$false
function Invoke-WebRequest {
    param([switch]$UseBasicParsing,[string]$Uri,[string]$OutFile,[int]$TimeoutSec)
    $script:downloadCount++
    if ($script:downloadFails) { throw 'Fixture network unavailable' }
    Copy-Item -LiteralPath $archive -Destination $OutFile
}
function Start-Sleep { param([int]$Seconds) }

$originalProfile=$env:LOCALAPPDATA
$originalRuntime=$env:DOTNET_ROOT
$originalUserHome=$HOME
try {
    $env:LOCALAPPDATA=$profileFixture
    $runtime=Join-Path $profileFixture 'CEGA Company/Runtime/10.0.0'
    if (!(Initialize-CegaRuntime) -or $env:DOTNET_ROOT -ne $runtime) { throw 'Fresh runtime setup failed.' }
    if ((Get-Content -LiteralPath (Join-Path $runtime '.cega-runtime-ok') -Raw).Trim() -ne $checksum) { throw 'Runtime did not write the verified marker.' }
    if (!(Initialize-CegaRuntime) -or $script:downloadCount -ne 1) { throw 'The verified runtime was not reused.' }
    if ($HOME -ne $originalUserHome) { throw 'Setup changed the protected PowerShell home.' }

    $script:downloadFails=$true
    @{version='10.0.1';url='https://example.invalid/runtime.zip';sha512=$checksum} | ConvertTo-Json | Set-Content -LiteralPath $spec -Encoding UTF8
    if ((Initialize-CegaRuntime) -or $script:downloadCount -ne 3) { throw 'An unavailable runtime did not return control to the fallback.' }
    if ($env:DOTNET_ROOT -ne $runtime) { throw 'The failed runtime download changed the previous runtime path.' }
    Write-Host 'PASS: fresh runtime setup, verified cache reuse and unavailable runtime fallback.'
} finally {
    $env:LOCALAPPDATA=$originalProfile
    $env:DOTNET_ROOT=$originalRuntime
}

$appRoot=Split-Path -Parent $builder
. (Join-Path $appRoot 'Update.ps1')
$originalInstaller=Join-Path $fixture 'original-installer'
$activeInstaller=Join-Path $fixture 'active-installer'
New-Item -ItemType Directory -Path $originalInstaller,$activeInstaller | Out-Null
$releaseInfo=Get-CegaVersion $appRoot
$releaseInfo.version='1.78'
$releaseInfo | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $originalInstaller 'version.json') -Encoding UTF8
$releaseInfo.version='1.79'
$releaseInfo | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $activeInstaller 'version.json') -Encoding UTF8
$candidate=Get-CegaRollbackRelease $originalInstaller $activeInstaller
if (!$candidate -or $candidate.ReleaseRoot -ne $originalInstaller) { throw 'Rollback could not select the original installer.' }
Write-Host 'PASS: rollback can select the original installer.'
