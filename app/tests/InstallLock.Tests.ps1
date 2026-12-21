$ErrorActionPreference = 'Stop'
$builder = Join-Path (Split-Path -Parent $PSScriptRoot) 'Build.ps1'
$syntax = [System.Management.Automation.Language.Parser]::ParseFile($builder, [ref]$null, [ref]$null)
$lockFunction = $syntax.Find({
    param($node)
    $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'Enter-CegaInstallLock'
}, $true)
. ([scriptblock]::Create($lockFunction.Extent.Text))

function Assert-LockError([string]$Expected) {
    $message = ''
    try { Enter-CegaInstallLock } catch { $message = $_.Exception.Message }
    if (!$message.Contains($Expected) -or !$message.Contains($lockPath)) {
        throw "Expected lock error '$Expected' with path '$lockPath'. Got '$message'."
    }
}

$cache = Join-Path ([IO.Path]::GetTempPath()) ('cega-lock-test-' + [guid]::NewGuid().ToString('N'))
$lockPath = Join-Path $cache '.cega-install.lock'
$script:installLock = $null
New-Item -ItemType Directory -Path $cache | Out-Null
try {
    $held = [IO.File]::Open($lockPath, 'CreateNew', 'ReadWrite', 'None')
    try {
        Assert-LockError 'Кеш установки занят другим процессом'
    } finally {
        $held.Dispose()
    }

    Enter-CegaInstallLock
    if (!$script:installLock) { throw 'An existing but unheld lock file is expected to allow installation.' }
    $script:installLock.Dispose()
    $script:installLock = $null

    Remove-Item -LiteralPath $lockPath
    New-Item -ItemType Directory -Path $lockPath | Out-Null
    Assert-LockError 'Не удалось открыть файл блокировки кеша'
    Write-Host 'PASS: exclusive holder, idle lock file, and invalid lock path.'
} finally {
    if ($script:installLock) { $script:installLock.Dispose() }
    Remove-Item -LiteralPath $lockPath -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $cache
}
