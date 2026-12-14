using System.Text.Json;
using CEGA.Core;

namespace CEGA.Cli;

static class ExtractCommand
{
    public static async Task<int> Run(string[] args)
    {
        var json = args.Any(arg => arg == "--json");
        try
        {
            string? cache = null;
            string? list = null;
            var concurrency = 4;
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] is "extract" or "--json" or "--parent-lock") continue;
                if (args[i] is "--cache" or "--list" or "--concurrency")
                {
                    if (i + 1 >= args.Length) throw new InvalidOperationException("Не хватает значения для " + args[i]);
                    var value = args[++i];
                    if (args[i - 1] == "--cache") cache = value;
                    else if (args[i - 1] == "--list") list = value;
                    else if (!int.TryParse(value, out concurrency)) throw new InvalidOperationException("Некорректная конкуренция распаковки.");
                    continue;
                }
                throw new InvalidOperationException("Неизвестный аргумент: " + args[i]);
            }
            if (string.IsNullOrWhiteSpace(cache) || string.IsNullOrWhiteSpace(list))
                throw new InvalidOperationException("Нужны --cache и --list.");
            var packages = new List<PackageFetch>();
            foreach (var line in File.ReadAllLines(list))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var parts = line.Split('\t');
                if (parts.Length != 4) throw new InvalidOperationException("Строка распаковки должна содержать id, путь, статус и sha256.");
                packages.Add(new PackageFetch(parts[0], parts[1], parts[2], PackageDownloader.Verification, null, parts[3]));
            }
            var results = await new PackageExtractor().ExtractAsync(cache, packages, concurrency, CancellationToken.None);
            if (json)
            {
                Console.WriteLine(JsonSerializer.Serialize(new
                {
                    engine = "C#",
                    installer = InstallerVersion.Current,
                    results = results.Select(item => new { item.Id, item.Path, item.Status, item.Error }).ToArray()
                }));
            }
            return results.Any(item => item.Status == "failed") ? 1 : 0;
        }
        catch (InvalidOperationException error)
        {
            Console.Error.WriteLine(json ? JsonSerializer.Serialize(new { engine = "C#", error = error.Message }) : error.Message);
            return 2;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(json ? JsonSerializer.Serialize(new { engine = "C#", error = error.Message }) : error.Message);
            return 3;
        }
    }
}
