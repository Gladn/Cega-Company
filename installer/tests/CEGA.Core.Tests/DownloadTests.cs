using System.IO.Compression;
using System.Net;
using CEGA.Core;
using Xunit;

namespace CEGA.Core.Tests;

public class DownloadTests
{
    [Fact]
    public async Task StopsRetryingAnIdleResponseAndKeepsVerifiedPackages()
    {
        var cache = Temp();
        var cached = Path.Combine(cache, "Author-Mod-1.0.0.zip");
        WriteZip(cached);
        var calls = 0;
        using var handler = new ScriptHandler(_ =>
        {
            calls++;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new IdleBody()) };
        });
        var batch = await new PackageDownloader().FetchAsync(new DownloadRequest
        {
            CacheDirectory = cache,
            Packages = ["Author-Mod-1.0.0", "Author-Idle-1.0.0"],
            Delay = _ => TimeSpan.Zero,
            NetworkIdleTimeout = TimeSpan.FromMilliseconds(50)
        }, handler, CancellationToken.None);
        Assert.Equal("cached", batch.Results[0].Status);
        Assert.Equal("failed", batch.Results[1].Status);
        Assert.Contains("Thunderstore", batch.Results[1].Error);
        Assert.Equal(3, calls);
        Assert.True(File.Exists(cached));
        Assert.Empty(Directory.GetFiles(cache, "*.part"));
    }

    sealed class IdleBody : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }

    [Fact]
    public async Task ReusesAValidCacheAndDoesNotDownloadItAgain()
    {
        var cache = Temp();
        WriteZip(Path.Combine(cache, "Author-Mod-1.0.0.zip"));
        var handler = new FailHandler();
        var batch = await new PackageDownloader().FetchAsync(new DownloadRequest
        {
            CacheDirectory = cache,
            Packages = ["Author-Mod-1.0.0"],
            Delay = _ => TimeSpan.Zero
        }, handler, CancellationToken.None);
        Assert.Equal("cached", batch.Results[0].Status);
        Assert.Equal(0, batch.Downloaded);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task DownloadsAMissingPackageOnceAndRejectsABadArchive()
    {
        var cache = Temp();
        var handler = new ScriptHandler(ZipResponse);
        var batch = await new PackageDownloader().FetchAsync(new DownloadRequest
        {
            CacheDirectory = cache,
            Packages = ["Author-Mod-1.2.3"],
            Delay = _ => TimeSpan.Zero
        }, handler, CancellationToken.None);
        Assert.Equal("downloaded", batch.Results[0].Status);
        Assert.Equal("content-integrity", batch.Results[0].Verification);
        Assert.True(PackageDownloader.ValidArchive(Path.Combine(cache, "Author-Mod-1.2.3.zip")));

        var again = await new PackageDownloader().FetchAsync(new DownloadRequest
        {
            CacheDirectory = cache,
            Packages = ["Author-Mod-1.2.3"],
            Delay = _ => TimeSpan.Zero
        }, new FailHandler(), CancellationToken.None);
        Assert.Equal("cached", again.Results[0].Status);

        var bad = Temp();
        await Assert.ThrowsAsync<InvalidDataException>(async () =>
        {
            var broken = await new PackageDownloader().FetchAsync(new DownloadRequest
            {
                CacheDirectory = bad,
                Packages = ["Author-Mod-9.0.0"],
                Delay = _ => TimeSpan.Zero
            }, new ScriptHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent("not a zip"u8.ToArray())
            }), CancellationToken.None);
            Assert.Equal("failed", broken.Results[0].Status);
            Assert.False(File.Exists(Path.Combine(bad, "Author-Mod-9.0.0.zip")));
            throw new InvalidDataException(broken.Results[0].Error);
        });
    }

    [Fact]
    public async Task Retries429AndReusesAnOlderCacheWithoutCopying()
    {
        var read = Temp();
        WriteZip(Path.Combine(read, "Author-Old-1.0.0.zip"));
        var cache = Temp();
        var calls = 0;
        var handler = new ScriptHandler(request =>
        {
            calls++;
            if (calls == 1) return new HttpResponseMessage((HttpStatusCode)429)
            {
                Headers = { RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.Zero) }
            };
            return ZipResponse(request);
        });
        var batch = await new PackageDownloader().FetchAsync(new DownloadRequest
        {
            CacheDirectory = cache,
            ReadCaches = [read],
            Packages = ["Author-Old-1.0.0", "Author-New-2.0.0"],
            Delay = _ => TimeSpan.Zero
        }, handler, CancellationToken.None);
        Assert.Equal("reused", batch.Results[0].Status);
        Assert.Equal("downloaded", batch.Results[1].Status);
        Assert.False(File.Exists(Path.Combine(cache, "Author-Old-1.0.0.zip")));
        Assert.True(calls >= 2);
    }

    [Fact]
    public void RejectsAnUnsafeIdAndASecondDownloader()
    {
        Assert.False(PackageDownloader.IsPackageId("../evil"));
        Assert.Throws<InvalidOperationException>(() => PackageDownloader.DownloadUrl("bad"));
        var cache = Temp();
        using var held = new FileStream(Path.Combine(cache, ".cega-download.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        Assert.Throws<InvalidOperationException>(() => new PackageDownloader().FetchAsync(new DownloadRequest
        {
            CacheDirectory = cache,
            Packages = ["Author-Mod-1.0.0"]
        }, new FailHandler(), CancellationToken.None).GetAwaiter().GetResult());
    }

    [Theory]
    [InlineData(".cega-install.lock")]
    [InlineData(".cega-download.lock")]
    public async Task DistinguishesActiveLockFromAnUnusablePath(string lockName)
    {
        var cache = Temp();
        var path = Path.Combine(cache, lockName);
        var request = new DownloadRequest { CacheDirectory = cache, Packages = [] };
        var downloader = new PackageDownloader();
        using var handler = new FailHandler();

        using (var held = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
        {
            var busy = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                downloader.FetchAsync(request, handler, CancellationToken.None));
            Assert.Contains("занят другим процессом", busy.Message);
            Assert.Contains(path, busy.Message);
        }

        Assert.Empty((await downloader.FetchAsync(request, handler, CancellationToken.None)).Results);
        File.Delete(path);
        Directory.CreateDirectory(path);

        var failed = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            downloader.FetchAsync(request, handler, CancellationToken.None));
        Assert.Contains("Не удалось открыть файл блокировки кеша", failed.Message);
        Assert.Contains(path, failed.Message);
    }

    [Fact]
    public async Task AcceptsAManifestWithAByteOrderMark()
    {
        var cache = Temp();
        var batch = await new PackageDownloader().FetchAsync(new DownloadRequest
        {
            CacheDirectory = cache,
            Packages = ["Author-Marked-1.0.0"],
            Delay = _ => TimeSpan.Zero
        }, new ScriptHandler(_ =>
        {
            var memory = new MemoryStream();
            using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
            using (var output = zip.CreateEntry("manifest.json").Open())
            {
                output.Write(new byte[] { 0xEF, 0xBB, 0xBF }, 0, 3);
                var text = "{\"name\":\"Marked\",\"version_number\":\"1.0.0\"}"u8;
                output.Write(text);
            }
            memory.Position = 0;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(memory) };
        }), CancellationToken.None);
        Assert.Equal("downloaded", batch.Results[0].Status);
        Assert.Null(batch.Results[0].Error);
    }

    [Fact]
    public async Task DoesNotRetryAMissingPackage()
    {
        var calls = 0;
        var batch = await new PackageDownloader().FetchAsync(new DownloadRequest
        {
            CacheDirectory = Temp(),
            Packages = ["Author-Gone-1.0.0"],
            Delay = _ => TimeSpan.Zero
        }, new ScriptHandler(_ =>
        {
            calls++;
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }), CancellationToken.None);
        Assert.Equal("failed", batch.Results[0].Status);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task DownloadsARepeatedIdOnce()
    {
        var calls = 0;
        var batch = await new PackageDownloader().FetchAsync(new DownloadRequest
        {
            CacheDirectory = Temp(),
            Packages = ["Author-Mod-1.0.0", "Author-Mod-1.0.0"],
            Delay = _ => TimeSpan.Zero
        }, new ScriptHandler(request =>
        {
            calls++;
            return ZipResponse(request);
        }), CancellationToken.None);
        Assert.Single(batch.Results);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task RejectsACaseCollisionAndABadManifest()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => new PackageDownloader().FetchAsync(new DownloadRequest
        {
            CacheDirectory = Temp(),
            Packages = ["Author-Mod-1.0.0", "author-mod-1.0.0"]
        }, new FailHandler(), CancellationToken.None));

        var cache = Temp();
        var mismatched = Path.Combine(cache, "Author-Mod-1.0.0.zip");
        WriteZip(mismatched, "Other", "9.9.9");
        Assert.False(PackageDownloader.ValidArchive(mismatched));

        var duplicate = Path.Combine(cache, "Author-Copy-1.0.0.zip");
        using (var zip = ZipFile.Open(duplicate, ZipArchiveMode.Create))
        {
            using (var writer = new StreamWriter(zip.CreateEntry("manifest.json").Open()))
                writer.Write("{\"name\":\"Copy\",\"version_number\":\"1.0.0\"}");
            zip.CreateEntry("A.txt");
            zip.CreateEntry("a.txt");
        }
        Assert.False(PackageDownloader.ValidArchive(duplicate));
    }

    [Fact]
    public async Task UsesTheValidCopyWhenThePrimaryArchiveIsCorrupt()
    {
        var read = Temp();
        WriteZip(Path.Combine(read, "Author-Old-1.0.0.zip"));
        var cache = Temp();
        File.WriteAllBytes(Path.Combine(cache, "Author-Old-1.0.0.zip"), [1, 2, 3]);
        var batch = await new PackageDownloader().FetchAsync(new DownloadRequest
        {
            CacheDirectory = cache,
            ReadCaches = [read],
            Packages = ["Author-Old-1.0.0"],
            Delay = _ => TimeSpan.Zero
        }, new FailHandler(), CancellationToken.None);
        Assert.Equal("reused", batch.Results[0].Status);
        Assert.Equal(Path.Combine(read, "Author-Old-1.0.0.zip"), batch.Results[0].Path);
    }

    [Fact]
    public async Task ExtractsAVerifiedPackageOnce()
    {
        var cache = Temp();
        var batch = await new PackageDownloader().FetchAsync(new DownloadRequest
        {
            CacheDirectory = cache,
            Packages = ["Author-Mod-1.0.0"],
            Delay = _ => TimeSpan.Zero
        }, new ScriptHandler(ZipResponse), CancellationToken.None);
        var first = await new PackageExtractor().ExtractAsync(cache, batch.Results, 2, CancellationToken.None);
        var second = await new PackageExtractor().ExtractAsync(cache, batch.Results, 2, CancellationToken.None);
        Assert.Equal("extracted", first[0].Status);
        Assert.Equal("cached", second[0].Status);
        Assert.True(File.Exists(Path.Combine(first[0].Path, "manifest.json")));
    }

    static string Temp()
    {
        var path = Path.Combine(Path.GetTempPath(), "cega-download-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    static void WriteZip(string path, string? name = null, string? version = null)
    {
        var parts = Path.GetFileNameWithoutExtension(path).Split('-');
        name ??= parts[1];
        version ??= parts[2];
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using var writer = new StreamWriter(zip.CreateEntry("manifest.json").Open());
        writer.Write("{\"name\":\"" + name + "\",\"version_number\":\"" + version + "\"}");
    }

    static HttpResponseMessage ZipResponse(HttpRequestMessage request)
    {
        var parts = request.RequestUri!.AbsolutePath.Trim('/').Split('/');
        var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
        using (var writer = new StreamWriter(zip.CreateEntry("manifest.json").Open()))
            writer.Write("{\"name\":\"" + parts[^2] + "\",\"version_number\":\"" + parts[^1] + "\"}");
        memory.Position = 0;
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(memory) };
    }

    sealed class FailHandler : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            throw new HttpRequestException("handler should not be called");
        }
    }

    sealed class ScriptHandler(Func<HttpRequestMessage, HttpResponseMessage> next) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(next(request));
    }
}
