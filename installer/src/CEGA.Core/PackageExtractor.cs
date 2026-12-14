using System.IO.Compression;

namespace CEGA.Core;

public sealed record ExtractedPackage(string Id, string Path, string Status, string? Error);

public sealed class PackageExtractor
{
    public async Task<IReadOnlyList<ExtractedPackage>> ExtractAsync(string cacheDirectory, IReadOnlyList<PackageFetch> packages, int concurrency, CancellationToken cancellation)
    {
        if (concurrency < 1 || concurrency > 8) throw new InvalidOperationException("Extract concurrency must be from 1 to 8.");
        Directory.CreateDirectory(cacheDirectory);
        var gate = new SemaphoreSlim(concurrency);
        var results = new ExtractedPackage[packages.Count];
        var work = new List<Task>();
        for (var index = 0; index < packages.Count; index++)
        {
            var position = index;
            var package = packages[index];
            work.Add(Task.Run(async () =>
            {
                await gate.WaitAsync(cancellation);
                try
                {
                    results[position] = ExtractOne(cacheDirectory, package);
                }
                finally
                {
                    gate.Release();
                }
            }, cancellation));
        }
        await Task.WhenAll(work);
        return results;
    }

    static ExtractedPackage ExtractOne(string cacheDirectory, PackageFetch package)
    {
        if (package.Status == "failed" || string.IsNullOrEmpty(package.Sha256))
            return new ExtractedPackage(package.Id, "", "failed", package.Error ?? "Package was not verified.");
        var destination = Path.Combine(cacheDirectory, "extracted", package.Id, package.Sha256);
        var marker = Path.Combine(destination, ".cega-extract-ok");
        if (File.Exists(marker) && File.Exists(Path.Combine(destination, "manifest.json")) && File.ReadAllText(marker).Trim() == package.Sha256)
            return new ExtractedPackage(package.Id, destination, "cached", null);
        var staging = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            if (!PackageDownloader.ValidArchive(package.Path))
                return new ExtractedPackage(package.Id, "", "failed", "Package failed validation before extract.");
            Directory.CreateDirectory(staging);
            ZipFile.ExtractToDirectory(package.Path, staging);
            if (Directory.Exists(destination)) Directory.Delete(destination, true);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            Directory.Move(staging, destination);
            File.WriteAllText(marker, package.Sha256);
            return new ExtractedPackage(package.Id, destination, "extracted", null);
        }
        catch (Exception error)
        {
            try { if (Directory.Exists(staging)) Directory.Delete(staging, true); } catch (IOException) { }
            return new ExtractedPackage(package.Id, "", "failed", error.Message);
        }
    }
}
