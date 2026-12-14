using System.IO.Compression;
using System.Net;
using CEGA.Core;
using Xunit;

namespace CEGA.Core.Tests;

public class DownloadTests
{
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
        var handler = new ScriptHandler(_ => ZipResponse());
        var batch = await new PackageDownloader().FetchAsync(new DownloadRequest
        {
            CacheDirectory = cache,
            Packages = ["Author-Mod-1.2.3"],
            Delay = _ => TimeSpan.Zero
        }, handler, CancellationToken.None);
        Assert.Equal("downloaded", batch.Results[0].Status);
        Assert.Equal("zip-manifest", batch.Results[0].Verification);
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
        var handler = new ScriptHandler(_ =>
        {
            calls++;
            if (calls == 1) return new HttpResponseMessage((HttpStatusCode)429)
            {
                Headers = { RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.Zero) }
            };
            return ZipResponse();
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

    static string Temp()
    {
        var path = Path.Combine(Path.GetTempPath(), "cega-download-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    static void WriteZip(string path)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        var entry = zip.CreateEntry("manifest.json");
        using var writer = new StreamWriter(entry.Open());
        writer.Write("{\"name\":\"Mod\"}");
    }

    static HttpResponseMessage ZipResponse()
    {
        var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
        {
            var entry = zip.CreateEntry("manifest.json");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("{\"name\":\"Mod\"}");
        }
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
