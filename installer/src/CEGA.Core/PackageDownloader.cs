using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CEGA.Core;

public sealed record PackageFetch(string Id, string Path, string Status, string Verification, string? Error, string? Sha256 = null);

public sealed record DownloadProgress(int Finished, int Total, long Bytes, string CurrentId, string Phase, string? Error);

public sealed class DownloadRequest
{
    public required string CacheDirectory { get; init; }
    public IReadOnlyList<string> ReadCaches { get; init; } = [];
    public required IReadOnlyList<string> Packages { get; init; }
    public int Concurrency { get; init; } = 4;
    public bool ParentHoldsInstallLock { get; init; }
    public TimeSpan NetworkIdleTimeout { get; init; } = TimeSpan.FromSeconds(60);
    public Func<int, TimeSpan>? Delay { get; init; }
    public Action<DownloadProgress>? Progress { get; init; }
}

public sealed class DownloadBatch
{
    public required IReadOnlyList<PackageFetch> Results { get; init; }
    public int Downloaded => Results.Count(item => item.Status == "downloaded");
    public int Cached => Results.Count(item => item.Status is "cached" or "reused");
}

public sealed class PermanentDownloadException : Exception
{
    public PermanentDownloadException(HttpStatusCode status) : base("HTTP " + (int)status) { }
}

public sealed class PackageDownloader
{
    public const string Verification = "content-integrity";
    public const long MaxEntryBytes = 800L * 1024 * 1024;
    public const long MaxArchiveBytes = 2L * 1024 * 1024 * 1024;
    static readonly Regex PackageId = new(@"^[A-Za-z0-9_]+-[A-Za-z0-9_]+-\d+\.\d+\.\d+$", RegexOptions.CultureInvariant);
    static readonly TimeSpan WaitBudget = TimeSpan.FromSeconds(45);

    public static bool IsPackageId(string id) => !string.IsNullOrEmpty(id) && PackageId.IsMatch(id);

    public static string DownloadUrl(string id)
    {
        if (!IsPackageId(id)) throw new InvalidOperationException("Invalid package id: " + id);
        var parts = id.Split('-');
        return "https://thunderstore.io/package/download/" + parts[0] + "/" + parts[1] + "/" + parts[2] + "/";
    }

    public static IReadOnlyList<string> Normalize(IReadOnlyList<string> packages)
    {
        var ordered = new List<string>();
        var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in packages)
        {
            if (!IsPackageId(id)) throw new InvalidOperationException("Invalid package id: " + id);
            var key = id.ToLowerInvariant();
            if (seen.TryGetValue(key, out var prior))
            {
                if (!string.Equals(prior, id, StringComparison.Ordinal))
                    throw new InvalidOperationException("Package id case collision: " + prior + " / " + id);
                continue;
            }
            seen[key] = id;
            ordered.Add(id);
        }
        return ordered;
    }

    public async Task<DownloadBatch> FetchAsync(DownloadRequest request, HttpMessageHandler? handler, CancellationToken cancellation)
    {
        if (request.Concurrency < 1 || request.Concurrency > 8)
            throw new InvalidOperationException("Download concurrency must be from 1 to 8.");
        var packages = Normalize(request.Packages);
        Directory.CreateDirectory(request.CacheDirectory);
        using var installLock = request.ParentHoldsInstallLock ? null :
            await AcquireCacheLockAsync(request.CacheDirectory, ".cega-install.lock", "установки", cancellation);
        using var downloadLock = await AcquireCacheLockAsync(request.CacheDirectory, ".cega-download.lock", "загрузки", cancellation);
        foreach (var partial in Directory.EnumerateFiles(request.CacheDirectory, "*.part"))
        {
            try { File.Delete(partial); } catch (IOException) { }
        }
        var gate = new SemaphoreSlim(request.Concurrency);
        var results = new PackageFetch[packages.Count];
        var finished = 0;
        long bytes = 0;
        using var client = handler == null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        client.Timeout = TimeSpan.FromMinutes(30);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CegaCompany");
        var work = new List<Task>();
        for (var index = 0; index < packages.Count; index++)
        {
            var position = index;
            var id = packages[index];
            work.Add(Task.Run(async () =>
            {
                await gate.WaitAsync(cancellation);
                try
                {
                    var fetch = await FetchOneAsync(request, id, client, cancellation);
                    results[position] = fetch;
                    var done = Interlocked.Increment(ref finished);
                    if (fetch.Status == "downloaded") Interlocked.Add(ref bytes, new FileInfo(fetch.Path).Length);
                    request.Progress?.Invoke(new DownloadProgress(done, packages.Count, Interlocked.Read(ref bytes), id, fetch.Status, fetch.Error));
                }
                finally
                {
                    gate.Release();
                }
            }, cancellation));
        }
        await Task.WhenAll(work);
        return new DownloadBatch { Results = results };
    }

    static async Task<FileStream> AcquireCacheLockAsync(string directory, string name, string operation, CancellationToken cancellation)
    {
        var path = Path.Combine(directory, name);
        for (var attempt = 0; ; attempt++)
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException error) when (IsSharingViolation(error))
            {
                if (attempt >= 3)
                    throw new InvalidOperationException($"Кеш {operation} занят другим процессом: {path}", error);
                await Task.Delay(TimeSpan.FromMilliseconds(200), cancellation);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                throw new InvalidOperationException($"Не удалось открыть файл блокировки кеша '{path}': {error.Message}", error);
            }
        }
    }

    static bool IsSharingViolation(IOException error)
    {
        var code = error.HResult & 0xffff;
        return OperatingSystem.IsWindows() ? code is 32 or 33 : code == 11;
    }

    async Task<PackageFetch> FetchOneAsync(DownloadRequest request, string id, HttpClient client, CancellationToken cancellation)
    {
        var destination = Path.Combine(request.CacheDirectory, id + ".zip");
        if (ValidArchive(destination, out var cachedHash))
            return new PackageFetch(id, destination, "cached", Verification, null, cachedHash);
        if (File.Exists(destination)) TryDelete(destination);
        foreach (var readCache in request.ReadCaches)
        {
            var existing = Path.Combine(readCache, id + ".zip");
            if (ValidArchive(existing, out var reusedHash))
                return new PackageFetch(id, existing, "reused", Verification, null, reusedHash);
        }
        Exception? last = null;
        var waited = TimeSpan.Zero;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            cancellation.ThrowIfCancellationRequested();
            var partial = destination + "." + Guid.NewGuid().ToString("N") + ".part";
            try
            {
                var attemptResult = await DownloadOnceAsync(client, DownloadUrl(id), partial, request.NetworkIdleTimeout, cancellation);
                if (attemptResult.Permanent != null) return new PackageFetch(id, destination, "failed", Verification, attemptResult.Permanent.Message, null);
                if (!attemptResult.Ok)
                {
                    last = attemptResult.Error ?? new HttpRequestException("download failed");
                    TryDelete(partial);
                    if (attempt == 3) break;
                    var delay = NextDelay(request, attempt, attemptResult.RetryAfter, ref waited);
                    if (delay == Timeout.InfiniteTimeSpan) break;
                    if (delay > TimeSpan.Zero) await Task.Delay(delay, cancellation);
                    continue;
                }
                var hash = RequirePackage(partial, id);
                if (File.Exists(destination)) TryDelete(destination);
                File.Move(partial, destination);
                WriteSidecar(destination, hash);
                return new PackageFetch(id, destination, "downloaded", Verification, null, hash);
            }
            catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException or JsonException)
            {
                last = error;
                TryDelete(partial);
                if (attempt == 3) break;
                var delay = NextDelay(request, attempt, null, ref waited);
                if (delay == Timeout.InfiniteTimeSpan) break;
                if (delay > TimeSpan.Zero) await Task.Delay(delay, cancellation);
            }
        }
        return new PackageFetch(id, destination, "failed", Verification, last == null ? "download failed" : last.Message, null);
    }

    static TimeSpan NextDelay(DownloadRequest request, int attempt, TimeSpan? retryAfter, ref TimeSpan waited)
    {
        TimeSpan delay;
        if (request.Delay != null) delay = request.Delay(attempt);
        else if (retryAfter is TimeSpan hinted && hinted > TimeSpan.Zero && hinted <= TimeSpan.FromSeconds(30)) delay = hinted;
        else delay = TimeSpan.FromSeconds(Math.Pow(2, attempt - 1)) + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 250));
        if (waited + delay > WaitBudget) return Timeout.InfiniteTimeSpan;
        waited += delay;
        return delay;
    }

    sealed class Once
    {
        public bool Ok;
        public Exception? Permanent;
        public Exception? Error;
        public TimeSpan? RetryAfter;
    }

    static async Task<Once> DownloadOnceAsync(HttpClient client, string url, string partial, TimeSpan idleTimeout, CancellationToken cancellation)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        idle.CancelAfter(idleTimeout);
        try
        {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, idle.Token);
            var code = (int)response.StatusCode;
            if (code == 429 || code >= 500)
            {
                return new Once { RetryAfter = response.Headers.RetryAfter?.Delta, Error = new HttpRequestException("HTTP " + code) };
            }
            if (code == 404 || code is >= 400 and < 500)
                return new Once { Permanent = new PermanentDownloadException(response.StatusCode) };
            response.EnsureSuccessStatusCode();
            idle.CancelAfter(idleTimeout);
            await using var input = await response.Content.ReadAsStreamAsync(idle.Token);
            await using var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            var buffer = new byte[81920];
            while (true)
            {
                idle.CancelAfter(idleTimeout);
                var count = await input.ReadAsync(buffer.AsMemory(), idle.Token);
                if (count == 0) break;
                idle.CancelAfter(Timeout.InfiniteTimeSpan);
                await output.WriteAsync(buffer.AsMemory(0, count), cancellation);
            }
            return new Once { Ok = true };
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new IOException($"Thunderstore не передавал данные в течение {idleTimeout.TotalSeconds:g} с.");
        }
    }

    public static bool ValidArchive(string path) => ValidArchive(path, out _);

    public static bool ValidArchive(string path, out string hash)
    {
        hash = "";
        try
        {
            if (!File.Exists(path)) return false;
            var id = Path.GetFileNameWithoutExtension(path);
            if (!IsPackageId(id)) return false;
            if (SidecarMatches(path, out hash)) return true;
            hash = RequirePackage(path, id);
            WriteSidecar(path, hash);
            return true;
        }
        catch (Exception)
        {
            hash = "";
            return false;
        }
    }

    public static string RequirePackage(string path, string id)
    {
        if (!IsPackageId(id)) throw new InvalidDataException("Invalid package id: " + id);
        var expectedName = id.Split('-')[1];
        var expectedVersion = id.Split('-')[2];
        using var zip = ZipFile.OpenRead(path);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? manifest = null;
        long total = 0;
        foreach (var entry in zip.Entries)
        {
            var name = entry.FullName.Replace('\\', '/');
            if (name.Length == 0 || name.EndsWith("/", StringComparison.Ordinal)) continue;
            RejectUnsafe(name);
            if (!seen.Add(name)) throw new InvalidDataException("Duplicate zip entry: " + name);
            if (entry.Length > MaxEntryBytes) throw new InvalidDataException("Zip entry is too large: " + name);
            total += entry.Length;
            if (total > MaxArchiveBytes) throw new InvalidDataException("Zip is too large: " + path);
            using var stream = entry.Open();
            var buffer = new byte[81920];
            long read = 0;
            using var memory = string.Equals(name, "manifest.json", StringComparison.OrdinalIgnoreCase) ? new MemoryStream() : null;
            int count;
            while ((count = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                read += count;
                if (read > MaxEntryBytes) throw new InvalidDataException("Zip entry is too large: " + name);
                memory?.Write(buffer, 0, count);
            }
            if (memory != null) manifest = System.Text.Encoding.UTF8.GetString(memory.ToArray());
        }
        if (manifest == null) throw new InvalidDataException("Missing manifest: " + path);
        if (manifest.Length > 0 && manifest[0] == '\uFEFF') manifest = manifest.Substring(1);
        using var document = JsonDocument.Parse(manifest);
        var root = document.RootElement;
        var packageName = root.TryGetProperty("name", out var nameValue) ? nameValue.GetString() : null;
        var packageVersion = root.TryGetProperty("version_number", out var versionValue) ? versionValue.GetString() : null;
        if (!string.Equals(packageName, expectedName, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(packageVersion, expectedVersion, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Package identity does not match " + id);
        using var hasher = SHA256.Create();
        using var file = File.OpenRead(path);
        return Convert.ToHexString(hasher.ComputeHash(file)).ToLowerInvariant();
    }

    static void RejectUnsafe(string name)
    {
        if (name.StartsWith("/", StringComparison.Ordinal) || name.Contains(':') || name.Contains("//", StringComparison.Ordinal))
            throw new InvalidDataException("Unsafe zip entry: " + name);
        foreach (var part in name.Split('/'))
        {
            if (part is ".." or "." or "" || part.EndsWith(".", StringComparison.Ordinal) || part.EndsWith(" ", StringComparison.Ordinal))
                throw new InvalidDataException("Unsafe zip entry: " + name);
        }
    }

    static bool SidecarMatches(string path, out string hash)
    {
        hash = "";
        var sidecar = path + ".sha256";
        if (!File.Exists(sidecar)) return false;
        var text = File.ReadAllText(sidecar).Trim();
        var parts = text.Split(' ');
        if (parts.Length < 2 || parts[1] != Verification || parts[0].Length != 64) return false;
        using var hasher = SHA256.Create();
        using var file = File.OpenRead(path);
        var actual = Convert.ToHexString(hasher.ComputeHash(file)).ToLowerInvariant();
        if (!string.Equals(actual, parts[0], StringComparison.OrdinalIgnoreCase)) return false;
        hash = actual;
        return true;
    }

    static void WriteSidecar(string path, string hash)
    {
        File.WriteAllText(path + ".sha256", hash + " " + Verification + "\n");
    }

    static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { }
    }
}
