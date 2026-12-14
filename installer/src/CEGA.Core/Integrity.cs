using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CEGA.Core;

public sealed class CheckResult
{
    public required bool Ok { get; init; }
    public int Checked { get; init; }
    public required IReadOnlyList<string> Problems { get; init; }
}

public static class Integrity
{
    static readonly string[] GameFiles =
    [
        "Lethal Company.exe",
        "BepInEx/core/BepInEx.Preloader.dll",
        "winhttp.dll",
        "doorstop_config.ini",
        "CegaCompany-install.json"
    ];

    public static string InstalledVersion(string? game)
    {
        if (string.IsNullOrEmpty(game)) return "не найдена";
        var receiptPath = Path.Combine(game, "CegaCompany-install.json");
        if (File.Exists(receiptPath))
        {
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(receiptPath));
                var root = document.RootElement;
                var product = root.TryGetProperty("product", out var productValue) ? productValue.GetString() : "";
                var version = root.TryGetProperty("version", out var versionValue) ? versionValue.GetString() ?? "" : "";
                if (product == "Cega Company" && Regex.IsMatch(version, @"^\d+\.\d{2,}(\.\d+)?$")) return version;
            }
            catch (JsonException) { }
        }
        if (Directory.Exists(Path.Combine(game, "BepInEx"))) return "старая сборка без номера версии";
        return "не установлена";
    }

    public static CheckResult Game(string? game)
    {
        var problems = new List<string>();
        if (string.IsNullOrEmpty(game))
        {
            problems.Add("Папка игры не найдена.");
            return new CheckResult { Ok = false, Problems = problems };
        }
        foreach (var relative in GameFiles)
        {
            if (!File.Exists(Path.Combine(game, relative.Replace('/', Path.DirectorySeparatorChar))))
                problems.Add("Нет файла: " + relative);
        }
        var receiptPath = Path.Combine(game, "CegaCompany-install.json");
        var lockPath = Path.Combine(game, "MODS-LOCK.txt");
        if (File.Exists(receiptPath) && File.Exists(lockPath))
        {
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(receiptPath));
                var hash = document.RootElement.TryGetProperty("modLockSha256", out var value) ? value.GetString() : null;
                if (!string.IsNullOrEmpty(hash) && !Regex.IsMatch(hash, "^[A-Fa-f0-9]{64}$"))
                    problems.Add("В квитанции повреждена контрольная сумма списка модов.");
                else if (!string.IsNullOrEmpty(hash) && !HexEquals(hash, Sha256(lockPath)))
                    problems.Add("Список модов в игре не совпадает с квитанцией установки.");
            }
            catch (JsonException)
            {
                problems.Add("Квитанция установки не читается.");
            }
        }
        return new CheckResult { Ok = problems.Count == 0, Problems = problems };
    }

    public static CheckResult Release(string root)
    {
        var payload = ProductCatalog.PayloadRootOf(root);
        var nested = Path.Combine(root, "app", "release-manifest.json");
        string manifestPath;
        string layoutRoot;
        if (!string.Equals(payload, Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase) && File.Exists(nested))
        {
            layoutRoot = Path.GetFullPath(root);
            manifestPath = nested;
        }
        else if (File.Exists(Path.Combine(payload, "release-manifest.json")))
        {
            layoutRoot = payload;
            manifestPath = Path.Combine(payload, "release-manifest.json");
        }
        else
        {
            return new CheckResult { Ok = false, Problems = ["Манифест релиза не найден."] };
        }
        var catalog = ProductCatalog.Read(layoutRoot);
        using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
        var item = document.RootElement;
        var problems = new List<string>();
        var product = item.TryGetProperty("product", out var productValue) ? productValue.GetString() : "";
        var schema = item.TryGetProperty("schemaVersion", out var schemaValue) && schemaValue.TryGetInt32(out var number) ? number : -1;
        var version = item.TryGetProperty("version", out var versionValue) ? versionValue.GetString() : "";
        if (product != "Cega Company" || schema != 1 || version != catalog.Version)
            problems.Add("Манифест не совпадает с version.json.");
        var checkedFiles = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!item.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array || files.GetArrayLength() == 0)
        {
            problems.Add("Манифест не содержит файлов.");
        }
        else
        {
            foreach (var entry in files.EnumerateArray())
            {
                checkedFiles++;
                var path = entry.TryGetProperty("path", out var pathValue) ? pathValue.GetString() ?? "" : "";
                var hash = entry.TryGetProperty("sha256", out var hashValue) ? hashValue.GetString() ?? "" : "";
                if (path.Trim().Length == 0 || !Regex.IsMatch(hash, "^[A-Fa-f0-9]{64}$"))
                {
                    problems.Add("Повреждена запись манифеста.");
                    continue;
                }
                if (!seen.Add(path.Replace('/', '\\')))
                {
                    problems.Add("Повтор пути: " + path);
                    continue;
                }
                string full;
                try { full = SafePath.Child(layoutRoot, path); }
                catch (InvalidOperationException error)
                {
                    problems.Add(error.Message);
                    continue;
                }
                if (!File.Exists(full))
                {
                    problems.Add("Нет файла: " + path);
                    continue;
                }
                if (!HexEquals(hash, Sha256(full))) problems.Add("Изменён файл: " + path);
            }
        }
        return new CheckResult { Ok = problems.Count == 0, Checked = checkedFiles, Problems = problems };
    }

    public static string Sha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    static bool HexEquals(string left, string right) => left.Equals(right, StringComparison.OrdinalIgnoreCase);
}
