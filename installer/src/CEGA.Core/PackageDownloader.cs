using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;

namespace CEGA.Core;

public sealed record PackageFetch(string Id, string Path, string Status, string Verification, string? Error);

public sealed class DownloadRequest
{
    public required string CacheDirectory { get; init; }
    public IReadOnlyList<string> ReadCaches { get; init; } = [];
    public required IReadOnlyList<string> Packages { get; init; }
    public int Concurrency { get; init; } = 4;
    public Func<int, TimeSpan>? Delay { get; init; }
}

public sealed class DownloadBatch
{
    public required IReadOnlyList<PackageFetch> Results { get; init; }
    public int Downloaded => Results.Count(item => item.Status == "downloaded");
    public int Cached => Results.Count(item => item.Status is "cached" or "reused");
}

public sealed class PackageDownloader
{
    static readonly Regex PackageId = new(@"^[A-Za-z0-9_]+-[A-Za-z0-9_]+-\d+\.\d+\.\d+$", RegexOptions.CultureInvariant);
    const string Verification = "zip-manifest";

    public static bool IsPackageId(string id) => !string.IsNullOrEmpty(id) && PackageId.IsMatch(id);

    public static string DownloadUrl(string id)
    {
        if (!IsPackageId(id)) throw new InvalidOperationException("Invalid package id: " + id);
        var parts = id.Split('-');
        return "https://thunderstore.io/package/download/" + parts[0] + "/" + parts[1] + "/" + parts[2] + "/";
    }

    public async Task<DownloadBatch> FetchAsync(DownloadRequest request, HttpMessageHandler? handler, CancellationToken cancellation)
    {
        if (request.Concurrency < 1 || request.Concurrency > 8)
            throw new InvalidOperationException("Download concurrency must be from 1 to 8.");
        foreach (var id in request.Packages)
            if (!IsPackageId(id)) throw new InvalidOperationException("Invalid package id: " + id);
        Directory.CreateDirectory(request.CacheDirectory);
        var lockPath = Path.Combine(request.CacheDirectory, ".cega-download.lock");
        FileStream lockStream;
        try
        {
            lockStream = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            throw new InvalidOperationException("Другая установка уже скачивает пакеты.");
        }
        using (lockStream)
        {
            var gate = new SemaphoreSlim(request.Concurrency);
            var results = new PackageFetch[request.Packages.Count];
            using var client = handler == null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
            client.Timeout = TimeSpan.FromMinutes(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("CegaCompany");
            var work = new List<Task>();
            for (var index = 0; index < request.Packages.Count; index++)
            {
                var position = index;
                var id = request.Packages[index];
                work.Add(Task.Run(async () =>
                {
                    await gate.WaitAsync(cancellation);
                    try
                    {
                        results[position] = await FetchOneAsync(request, id, client, cancellation);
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
    }

    async Task<PackageFetch> FetchOneAsync(DownloadRequest request, string id, HttpClient client, CancellationToken cancellation)
    {
        var destination = Path.Combine(request.CacheDirectory, id + ".zip");
        if (ValidArchive(destination))
            return new PackageFetch(id, destination, "cached", Verification, null);
        foreach (var readCache in request.ReadCaches)
        {
            var existing = Path.Combine(readCache, id + ".zip");
            if (ValidArchive(existing))
                return new PackageFetch(id, existing, "reused", Verification, null);
        }
        var partial = destination + ".part";
        if (File.Exists(partial)) File.Delete(partial);
        Exception? last = null;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                await DownloadAsync(client, DownloadUrl(id), partial, cancellation);
                RequireManifest(partial);
                if (File.Exists(destination)) File.Delete(destination);
                File.Move(partial, destination);
                return new PackageFetch(id, destination, "downloaded", Verification, null);
            }
            catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException)
            {
                last = error;
                if (File.Exists(partial)) File.Delete(partial);
                if (attempt == 3) break;
                var delay = request.Delay != null ? request.Delay(attempt) : TimeSpan.FromSeconds(2 * attempt);
                if (delay > TimeSpan.Zero) await Task.Delay(delay, cancellation);
            }
        }
        return new PackageFetch(id, destination, "failed", Verification, last == null ? "download failed" : last.Message);
    }

    static async Task DownloadAsync(HttpClient client, string url, string partial, CancellationToken cancellation)
    {
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellation);
            if ((int)response.StatusCode == 429 || (int)response.StatusCode >= 500)
            {
                if (attempt == 3) response.EnsureSuccessStatusCode();
                var wait = TimeSpan.FromSeconds(2 * attempt);
                if (response.Headers.RetryAfter?.Delta is TimeSpan retry && retry > TimeSpan.Zero && retry < TimeSpan.FromSeconds(30))
                    wait = retry;
                await Task.Delay(wait, cancellation);
                continue;
            }
            response.EnsureSuccessStatusCode();
            await using var input = await response.Content.ReadAsStreamAsync(cancellation);
            await using var output = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None);
            await input.CopyToAsync(output, cancellation);
            return;
        }
    }

    public static bool ValidArchive(string path)
    {
        try
        {
            if (!File.Exists(path)) return false;
            RequireManifest(path);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static void RequireManifest(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var manifest = false;
        foreach (var entry in zip.Entries)
        {
            var name = entry.FullName.Replace('\\', '/');
            if (name.Length == 0 || name.EndsWith("/", StringComparison.Ordinal)) continue;
            if (name.StartsWith("/", StringComparison.Ordinal) || name.Contains(':') || name.Contains("//", StringComparison.Ordinal))
                throw new InvalidDataException("Unsafe zip entry: " + name);
            foreach (var part in name.Split('/'))
            {
                if (part is ".." or "." or "" || part.EndsWith(".", StringComparison.Ordinal) || part.EndsWith(" ", StringComparison.Ordinal))
                    throw new InvalidDataException("Unsafe zip entry: " + name);
            }
            if (string.Equals(name, "manifest.json", StringComparison.OrdinalIgnoreCase)) manifest = true;
        }
        if (!manifest) throw new InvalidDataException("Missing manifest: " + path);
    }
}
