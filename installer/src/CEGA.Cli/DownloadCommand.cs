using System.Text.Json;
using CEGA.Core;

namespace CEGA.Cli;

static class DownloadCommand
{
    public static async Task<int> Run(string[] args)
    {
        var json = args.Any(arg => arg == "--json");
        using var cancel = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancel.Cancel();
        };
        try
        {
            string? cache = null;
            string? list = null;
            var reads = new List<string>();
            var packages = new List<string>();
            var concurrency = 4;
            var parentLock = args.Any(arg => arg == "--parent-lock");
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] is "download" or "--json" or "--parent-lock") continue;
                if (args[i] is "--cache" or "--list" or "--read-cache" or "--package" or "--concurrency")
                {
                    if (i + 1 >= args.Length) throw new InvalidOperationException("Не хватает значения для " + args[i]);
                    var value = args[++i];
                    if (args[i - 1] == "--cache") cache = value;
                    else if (args[i - 1] == "--list") list = value;
                    else if (args[i - 1] == "--read-cache") reads.Add(value);
                    else if (args[i - 1] == "--package") packages.Add(value);
                    else if (!int.TryParse(value, out concurrency)) throw new InvalidOperationException("Некорректная конкуренция загрузок.");
                    continue;
                }
                throw new InvalidOperationException("Неизвестный аргумент: " + args[i]);
            }
            if (string.IsNullOrWhiteSpace(cache)) throw new InvalidOperationException("Нужен каталог кеша: --cache.");
            if (list != null)
            {
                foreach (var line in File.ReadAllLines(list))
                    if (!string.IsNullOrWhiteSpace(line)) packages.Add(line.Trim());
            }
            var started = DateTime.UtcNow;
            var batch = await new PackageDownloader().FetchAsync(new DownloadRequest
            {
                CacheDirectory = cache,
                ReadCaches = reads,
                Packages = packages,
                Concurrency = concurrency,
                ParentHoldsInstallLock = parentLock,
                Progress = progress =>
                {
                    var elapsed = Math.Max(0.001, (DateTime.UtcNow - started).TotalSeconds);
                    var rate = progress.Bytes / elapsed;
                    Console.Error.WriteLine(JsonSerializer.Serialize(new
                    {
                        @event = "progress",
                        finished = progress.Finished,
                        total = progress.Total,
                        bytes = progress.Bytes,
                        bytesPerSecond = (long)rate,
                        id = progress.CurrentId,
                        phase = progress.Phase
                    }));
                }
            }, null, cancel.Token);
            Write(json, batch);
            return batch.Results.Any(item => item.Status == "failed") ? 1 : 0;
        }
        catch (OperationCanceledException)
        {
            Fail(json, "Скачивание остановлено.");
            return 4;
        }
        catch (InvalidOperationException error)
        {
            Fail(json, error.Message);
            return 2;
        }
        catch (Exception error)
        {
            Fail(json, error.Message);
            return 3;
        }
    }

    static void Write(bool json, DownloadBatch batch)
    {
        if (json)
        {
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                engine = "C#",
                installer = InstallerVersion.Current,
                verification = PackageDownloader.Verification,
                downloaded = batch.Downloaded,
                cached = batch.Cached,
                results = batch.Results.Select(item => new { item.Id, item.Path, item.Status, item.Verification, item.Sha256, item.Error }).ToArray()
            }));
            return;
        }
        Console.WriteLine("Download Engine : C#");
        Console.WriteLine("Installer Version: " + InstallerVersion.Current);
        Console.WriteLine("Скачано: " + batch.Downloaded + ", уже было в кеше: " + batch.Cached + ".");
        foreach (var item in batch.Results.Where(item => item.Status == "failed"))
            Console.WriteLine(" - " + item.Id + ": " + item.Error);
    }

    static void Fail(bool json, string message)
    {
        if (json) Console.Error.WriteLine(JsonSerializer.Serialize(new { engine = "C#", error = message }));
        else Console.Error.WriteLine(message);
    }
}
