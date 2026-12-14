using System.Text.Json;
using System.Text.RegularExpressions;

namespace CEGA.Core;

public sealed class ProductCatalog
{
    static readonly Regex VersionPattern = new(@"^\d+\.\d{2,}(\.\d+)?$", RegexOptions.CultureInvariant);
    static readonly Regex RepositoryPattern = new(@"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$", RegexOptions.CultureInvariant);

    public required string Product { get; init; }
    public required string Version { get; init; }
    public required string Repository { get; init; }
    public required string AssetName { get; init; }
    public required int SchemaVersion { get; init; }
    public required string PayloadRoot { get; init; }

    public static string PayloadRootOf(string root)
    {
        var full = Path.GetFullPath(root);
        if (File.Exists(Path.Combine(full, "app", "version.json"))) return Path.Combine(full, "app");
        return full;
    }

    public static ProductCatalog Read(string root)
    {
        var payload = PayloadRootOf(root);
        var path = Path.Combine(payload, "version.json");
        if (!File.Exists(path)) throw new InvalidDataException("Invalid Cega Company version.json.");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var item = document.RootElement;
        var product = Text(item, "product");
        var version = Text(item, "version");
        var repository = Text(item, "repository");
        var asset = Text(item, "assetName");
        var schema = item.TryGetProperty("schemaVersion", out var schemaValue) && schemaValue.TryGetInt32(out var number) ? number : -1;
        if (product != "Cega Company" || schema != 1 || !VersionPattern.IsMatch(version))
            throw new InvalidDataException("Invalid Cega Company version.json.");
        if (!RepositoryPattern.IsMatch(repository) || asset != "CegaCompany.zip")
            throw new InvalidDataException("Invalid GitHub release configuration.");
        return new ProductCatalog
        {
            Product = product,
            Version = version,
            Repository = repository,
            AssetName = asset,
            SchemaVersion = schema,
            PayloadRoot = payload
        };
    }

    public int CountLockPackages()
    {
        var path = Path.Combine(PayloadRoot, "MODS-LOCK.txt");
        if (!File.Exists(path)) return 0;
        return File.ReadLines(path).Count(line => line.Trim().Length > 0);
    }

    public int CountLocalPlugins()
    {
        var path = Path.Combine(PayloadRoot, "source", "mod-descriptions.json");
        if (!File.Exists(path)) return 0;
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.TryGetProperty("localPlugins", out var plugins) && plugins.ValueKind == JsonValueKind.Array
            ? plugins.GetArrayLength()
            : 0;
    }

    static string Text(JsonElement item, string name)
    {
        return item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";
    }
}
