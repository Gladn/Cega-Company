using System.Text.Json;
using CEGA.Core;
using Xunit;

namespace CEGA.Core.Tests;

public class ReadOnlyTests
{
    [Fact]
    public void ReadsThePackVersionAndRejectsABadFile()
    {
        var root = Temp();
        Write(Path.Combine(root, "app", "version.json"), Version("1.41"));
        var catalog = ProductCatalog.Read(root);
        Assert.Equal("1.41", catalog.Version);
        Assert.EndsWith("app", catalog.PayloadRoot, StringComparison.OrdinalIgnoreCase);
        File.WriteAllText(Path.Combine(root, "app", "version.json"), Version("1.4"));
        Assert.Throws<InvalidDataException>(() => ProductCatalog.Read(root));
    }

    [Fact]
    public void ParsesSteamLibrariesAndRefusesAnEscapingInstallDir()
    {
        var paths = GameLocator.LibraryPaths("\"path\" \"D:\\\\Steam\"\n\"1\" \"E:\\Games\"");
        Assert.Equal(@"D:\Steam", paths[0]);
        Assert.Equal(@"E:\Games", paths[1]);
        Assert.Equal("Lethal Company", GameLocator.InstallDirectory("\"installdir\" \"Lethal Company\""));
        Assert.Null(GameLocator.InstallDirectory("\"installdir\" \"..\\elsewhere\""));
    }

    [Fact]
    public void FindsAGameOnlyInsideTheLibraryCommonFolder()
    {
        var library = Temp();
        var game = Path.Combine(library, "steamapps", "common", "Lethal Company");
        Directory.CreateDirectory(game);
        File.WriteAllText(Path.Combine(game, "Lethal Company.exe"), "game");
        File.WriteAllText(Path.Combine(library, "steamapps", "appmanifest_1966720.acf"), "\"installdir\" \"Lethal Company\"");
        var found = GameLocator.FindInLibraries([library]);
        Assert.Equal(Path.GetFullPath(game).TrimEnd('\\'), found.Single());
        File.WriteAllText(Path.Combine(library, "steamapps", "appmanifest_1966720.acf"), "\"installdir\" \"C:/outside\"");
        Assert.Empty(GameLocator.FindInLibraries([library]));
    }

    [Fact]
    public void ChecksTheReceiptAndAChangedReleaseFile()
    {
        var game = Temp();
        foreach (var relative in new[] { "Lethal Company.exe", "BepInEx/core/BepInEx.Preloader.dll", "winhttp.dll", "doorstop_config.ini" })
        {
            var path = Path.Combine(game, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, relative);
        }
        var lockPath = Path.Combine(game, "MODS-LOCK.txt");
        File.WriteAllText(lockPath, "Author-Mod-1.0.0\n");
        var hash = Integrity.Sha256(lockPath);
        File.WriteAllText(Path.Combine(game, "CegaCompany-install.json"), "{\"product\":\"Cega Company\",\"version\":\"1.41\",\"modLockSha256\":\"" + hash + "\"}");
        Assert.True(Integrity.Game(game).Ok);
        Assert.Equal("1.41", Integrity.InstalledVersion(game));
        File.WriteAllText(lockPath, "changed\n");
        Assert.Contains("Список модов в игре не совпадает с квитанцией установки.", Integrity.Game(game).Problems);

        var pack = Temp();
        File.WriteAllText(Path.Combine(pack, "version.json"), Version("1.41"));
        var payload = Path.Combine(pack, "README.md");
        File.WriteAllText(payload, "hello");
        var digest = Integrity.Sha256(payload).ToLowerInvariant();
        File.WriteAllText(Path.Combine(pack, "release-manifest.json"), JsonSerializer.Serialize(new
        {
            product = "Cega Company",
            schemaVersion = 1,
            version = "1.41",
            files = new[] { new { path = "README.md", sha256 = digest } }
        }));
        Assert.True(Integrity.Release(pack).Ok);
        File.WriteAllText(payload, "changed");
        Assert.Contains("Изменён файл: README.md", Integrity.Release(pack).Problems);

        File.WriteAllText(Path.Combine(pack, "release-manifest.json"), JsonSerializer.Serialize(new
        {
            product = "Cega Company",
            schemaVersion = 1,
            version = "1.41",
            files = Array.Empty<object>()
        }));
        Assert.Contains("Манифест не содержит файлов.", Integrity.Release(pack).Problems);
        File.WriteAllText(Path.Combine(pack, "release-manifest.json"), JsonSerializer.Serialize(new
        {
            product = "Cega Company",
            schemaVersion = 1,
            version = "1.41",
            files = new[]
            {
                new { path = "README.md", sha256 = digest },
                new { path = "readme.md", sha256 = digest }
            }
        }));
        Assert.Contains("Повтор пути: readme.md", Integrity.Release(pack).Problems);
    }

    [Fact]
    public void FindsASteamFolderOnADriveAndRejectsAnEmptyManifestRoot()
    {
        var drive = Temp();
        var steam = Path.Combine(drive, "Steam");
        Directory.CreateDirectory(steam);
        Assert.Contains(steam, GameLocator.SteamFolders([drive]));
        var pack = Temp();
        File.WriteAllText(Path.Combine(pack, "version.json"), Version("1.41"));
        File.WriteAllText(Path.Combine(pack, "release-manifest.json"), "{\"product\":\"Cega Company\",\"schemaVersion\":1,\"version\":\"1.41\"}");
        Assert.Contains("Манифест не содержит файлов.", Integrity.Release(pack).Problems);
    }

    [Fact]
    public void RejectsAPathThatLeavesTheRoot()
    {
        var root = Temp();
        Assert.Throws<InvalidOperationException>(() => SafePath.Child(root, "..\\outside.txt"));
    }

    static string Temp()
    {
        var path = Path.Combine(Path.GetTempPath(), "cega-cli-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    static string Version(string version) => "{\"product\":\"Cega Company\",\"version\":\"" + version + "\",\"repository\":\"Gladn/Cega-Company\",\"assetName\":\"CegaCompany.zip\",\"schemaVersion\":1}";
}
