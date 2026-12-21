param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot),[string]$FixtureParent=$env:TEMP)
$ErrorActionPreference='Stop'
$fixture=Join-Path (Resolve-Path -LiteralPath $FixtureParent).Path ('installer-fallback-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
$builder=Join-Path (Resolve-Path -LiteralPath $ReleaseRoot).Path 'Build.ps1'
$appRoot=Split-Path -Parent $builder
. (Join-Path $appRoot 'source/InstallerProcess.ps1')
$probe=Invoke-CegaCliProcess (Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe') @('-NoProfile','-Command','Write-Output fixture') 10
if ($probe.ExitCode -ne 0 -or $probe.Output -notmatch 'fixture') { throw 'Process runner failed.' }
$timedOut=$false
try {
    $null=Invoke-CegaCliProcess (Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe') @('-NoProfile','-Command','Start-Sleep 10') 1
} catch {
    if ($_.Exception.Message -notmatch 'не отвечает') { throw }
    $timedOut=$true
}
if (!$timedOut) { throw 'Hung process was not stopped.' }
$syntax=[System.Management.Automation.Language.Parser]::ParseFile($builder,[ref]$null,[ref]$null)
$definition=$syntax.Find({param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'Invoke-CegaPackageDownload'},$true)
. ([scriptblock]::Create($definition.Extent.Text))
$base=Join-Path $fixture 'app'
$cache=Join-Path $fixture 'cache'
New-Item -ItemType Directory -Path (Join-Path $base 'installer'),$cache | Out-Null
Set-Content -LiteralPath (Join-Path $base 'installer/CEGA.Cli.exe') 'fixture'
$readCaches=@()
$script:failure='doctor'
function Invoke-CegaCliProcess {
    param($Executable,$Arguments,$IdleSeconds)
    if ($Arguments[0] -eq $script:failure) { throw 'Simulated failure or timeout' }
    if ($Arguments[0] -eq 'doctor') { return @{ExitCode=0;Output='{}'} }
    if ($Arguments[0] -eq 'download') {
        $file=Join-Path $cache 'package.zip'
        Set-Content $file 'fixture'
        return @{ExitCode=0;Output=(@{engine='C#';results=@(@{id='A-B-1.0.0';path=$file;status='cached';sha256='abc'})} | ConvertTo-Json -Depth 5)}
    }
    $dir=Join-Path $cache 'extracted'
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
    return @{ExitCode=0;Output=(@{results=@(@{id='A-B-1.0.0';path=$dir;status='extracted'})} | ConvertTo-Json -Depth 5)}
}
foreach ($failure in @('doctor','download','extract')) {
    $script:failure=$failure
    Invoke-CegaPackageDownload @('A-B-1.0.0')
    if ($script:downloadEngine -ne 'PowerShell' -or $script:validatedPackages.Count -or $script:extractedPackages.Count) { throw "Fallback failed: $failure" }
}
$script:failure=''
Invoke-CegaPackageDownload @('A-B-1.0.0')
if ($script:downloadEngine -ne 'C#' -or !$script:extractedPackages.ContainsKey('A-B-1.0.0')) { throw 'C# success path failed.' }
Write-Host 'PASS: C# success and fallback at each stage.'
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
