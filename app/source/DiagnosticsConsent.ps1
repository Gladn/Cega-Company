function Write-CegaDiagnosticText([string]$Path, [string]$Value) {
    $temporary = $Path + '.' + [guid]::NewGuid().ToString('N') + '.tmp'
    try {
        [IO.File]::WriteAllText($temporary, $Value, [Text.UTF8Encoding]::new($false))
        if ([IO.File]::Exists($Path)) { [IO.File]::Replace($temporary, $Path, [NullString]::Value) }
        else { [IO.File]::Move($temporary, $Path) }
    } finally { [IO.File]::Delete($temporary) }
}

function Set-CegaDiagnosticsUpload([bool]$Enabled, [string]$Game) {
    Assert-GameClosed $Game
    $local = Join-Path $env:LOCALAPPDATA 'CEGA Company'
    $preferences = Join-Path $local 'Preferences.json'
    if (!$Enabled) {
        Write-CegaJson $preferences @{upload=$false}
        return
    }

    $secret = Read-Host 'Пароль для включения отправки логов' -AsSecureString
    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secret)
    try { $password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer); $secret.Dispose() }
    if ($password -cnotmatch '^[a-f0-9]{64}$') { throw 'Нужен пароль из 64 символов (0–9, a–f).' }

    $folder = Join-Path $local 'Diagnostics/OptIn'
    $peerPath = Join-Path $local 'Diagnostics/peer-id'
    [string]$peer = ''
    if ([IO.File]::Exists($peerPath)) { $peer = [IO.File]::ReadAllText($peerPath).Trim() }
    if ($peer -cnotmatch '^[A-Za-z0-9-]{8,80}$') { $peer = 'peer-' + [guid]::NewGuid().ToString('N') }
    $body = @{installId=('install-' + [guid]::NewGuid().ToString('N'));peerId=$peer} | ConvertTo-Json -Compress
    try {
        $registration = Invoke-RestMethod -UseBasicParsing -Method Post `
            -Uri 'https://cega-company.glladn.xyz/api/v1/diagnostics/activate' `
            -Headers @{Authorization="Bearer $password"} -ContentType 'application/json' `
            -Body $body -TimeoutSec 20 -MaximumRedirection 0
    } catch {
        if ($_.Exception.Response -and [int]$_.Exception.Response.StatusCode -eq 401) {
            throw 'Неверный пароль. Настройка отправки логов не изменилась.'
        }
        throw 'Регистрация в CEGA API не удалась. Настройка отправки логов не изменилась.'
    } finally { $password = $null }
    [string]$token = $registration.uploadToken
    if ($token -cnotmatch '^[a-f0-9]{64}$') { throw 'CEGA API вернул неверный токен установки.' }

    if ($Game) {
        $config = Join-Path $Game 'BepInEx/config/cega.company.diagnostics.cfg'
        if ([IO.File]::Exists($config)) {
            $text = [IO.File]::ReadAllText($config)
            $text = $text -replace '(?m)^Upload\s*=[^\r\n]*', 'Upload = true'
            $text = $text -replace '(?m)^Mode\s*=\s*Off[ \t]*(?=\r?$)', 'Mode = ErrorsOnly'
            $text = $text -replace '(?m)^UploadToken[ \t]*=[^\r\n]*(?:\r?\n)?', ''
            Write-CegaDiagnosticText $config $text
        }
    }
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
    Write-CegaDiagnosticText $peerPath $peer
    Write-CegaDiagnosticText (Join-Path $folder 'install-token') $token
    Write-CegaJson $preferences @{upload=$true}
}
