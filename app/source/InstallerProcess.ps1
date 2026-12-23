function ConvertTo-CegaProcessArgument([string]$Value) {
    # Windows command-line quoting, including trailing backslashes.
    '"' + [regex]::Replace([regex]::Replace($Value, '(\\*)"', '$1$1\"'), '(\\+)$', '$1$1') + '"'
}

function Assert-CegaPackageArchive([string]$Path, [string]$Id) {
    if ($Id -notmatch '^[A-Za-z0-9_]+-([A-Za-z0-9_]+)-(\d+\.\d+\.\d+)$') { throw "Invalid package: $Id" }
    $expectedName = $Matches[1]
    $expectedVersion = $Matches[2]
    $zip = [IO.Compression.ZipFile]::OpenRead($Path)
    try {
        $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
        $total = 0L
        $manifest = $null
        $buffer = New-Object byte[] 81920
        foreach ($entry in $zip.Entries) {
            $name = $entry.FullName.Replace('\','/')
            if (!$name -or $name.EndsWith('/')) { continue }
            if ($name.StartsWith('/') -or $name.Contains(':') -or !$seen.Add($name)) { throw "Unsafe zip entry: $name" }
            foreach ($part in $name.Split('/')) {
                if (!$part -or $part -in '.', '..' -or $part.EndsWith('.') -or $part.EndsWith(' ')) { throw "Unsafe zip entry: $name" }
            }
            $total += $entry.Length
            if ($entry.Length -gt 800MB -or $total -gt 2GB) { throw "Zip size limit exceeded: $Id" }
            $stream = $entry.Open()
            $memory = if ($name -eq 'manifest.json') { New-Object IO.MemoryStream } else { $null }
            try {
                $read = 0L
                while (($count = $stream.Read($buffer,0,$buffer.Length)) -gt 0) {
                    $read += $count
                    if ($read -gt 800MB) { throw "Zip entry size limit exceeded: $name" }
                    if ($memory) { $memory.Write($buffer,0,$count) }
                }
                if ($memory) { $manifest = [Text.Encoding]::UTF8.GetString($memory.ToArray()).TrimStart([char]0xfeff) | ConvertFrom-Json }
            } finally { $stream.Dispose(); if ($memory) { $memory.Dispose() } }
        }
        if (!$manifest -or $manifest.name -ne $expectedName -or $manifest.version_number -ne $expectedVersion) { throw "Package identity mismatch: $Id" }
    } finally { $zip.Dispose() }
}

function Invoke-CegaCliProcess([string]$Executable, [string[]]$Arguments, [int]$IdleSeconds = 240) {
    $process = New-Object Diagnostics.Process
    $process.StartInfo.FileName = $Executable
    $process.StartInfo.Arguments = (($Arguments | ForEach-Object { ConvertTo-CegaProcessArgument $_ }) -join ' ')
    $process.StartInfo.UseShellExecute = $false
    $process.StartInfo.CreateNoWindow = $true
    $process.StartInfo.RedirectStandardOutput = $true
    $process.StartInfo.RedirectStandardError = $true
    $process.StartInfo.StandardOutputEncoding = [Text.Encoding]::UTF8
    $process.StartInfo.StandardErrorEncoding = [Text.Encoding]::UTF8
    $process.StartInfo.EnvironmentVariables['DOTNET_DISABLE_GUI_ERRORS'] = '1'
    $started = $false
    try {
        if (!$process.Start()) { throw 'Не удалось запустить C# CLI.' }
        $started = $true
        $output = $process.StandardOutput.ReadToEndAsync()
        $errorLine = $process.StandardError.ReadLineAsync()
        $idle = [Diagnostics.Stopwatch]::StartNew()
        while (!$process.HasExited) {
            if ($errorLine -and $errorLine.IsCompleted) {
                $line = $errorLine.GetAwaiter().GetResult()
                if ($null -eq $line) { $errorLine = $null }
                else {
                    if ($line) {
                        # CLI progress uses ASCII labels across Windows console code pages.
                        $line = $line -replace '  downloaded  ', '  downloaded  ' -replace '  cached  ', '  using cache  ' -replace '  reused  ', '  using previous cache  ' -replace '  failed  ', '  failed  '
                        Write-Host $line
                    }
                    $idle.Restart()
                    $errorLine = $process.StandardError.ReadLineAsync()
                }
            }
            if ($idle.Elapsed.TotalSeconds -ge $IdleSeconds) {
                try { $process.Kill(); if (!$process.WaitForExit(10000)) { throw 'Process did not exit.' } }
                catch { throw "CEGA_CLI_STOP_FAILED: $($_.Exception.Message)" }
                throw "C# CLI не отвечает более $IdleSeconds с."
            }
            Start-Sleep -Milliseconds 100
        }
        if (!$output.Wait(10000)) { throw 'C# CLI не завершил вывод.' }
        return [pscustomobject]@{ ExitCode = $process.ExitCode; Output = $output.Result }
    } finally {
        if ($started -and !$process.HasExited) {
            try { $process.Kill(); $null = $process.WaitForExit(10000) } catch {}
        }
        $process.Dispose()
    }
}
