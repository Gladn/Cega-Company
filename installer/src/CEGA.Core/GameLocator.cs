using System.Text.RegularExpressions;

namespace CEGA.Core;

public static class GameLocator
{
    public const int AppId = 1966720;

    public static string RequireExplicit(string path)
    {
        var full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        SafePath.RejectLinks(full);
        if (!File.Exists(Path.Combine(full, "Lethal Company.exe")))
            throw new InvalidOperationException("GamePath must be the folder containing Lethal Company.exe.");
        return full;
    }

    public static IReadOnlyList<string> LibraryPaths(string vdf)
    {
        var found = new List<string>();
        foreach (Match match in Regex.Matches(vdf, "\"path\"\\s+\"([^\"\\r\\n]+)\"|\"\\d+\"\\s+\"([A-Za-z]:[^\"\\r\\n]+)\""))
        {
            var value = match.Groups[1].Success && match.Groups[1].Value.Length > 0
                ? match.Groups[1].Value
                : match.Groups[2].Value;
            if (value.Length > 0) found.Add(value.Replace(@"\\", @"\"));
        }
        return found;
    }

    public static IReadOnlyList<string> SteamFolders(IEnumerable<string> driveRoots)
    {
        var found = new List<string>();
        foreach (var drive in driveRoots)
        {
            if (string.IsNullOrWhiteSpace(drive)) continue;
            foreach (var relative in new[] { "Steam", "SteamLibrary", @"Program Files (x86)\Steam", @"Program Files\Steam" })
            {
                var candidate = Path.Combine(drive, relative);
                if (Directory.Exists(candidate)) found.Add(candidate);
            }
        }
        return found;
    }

    public static string? InstallDirectory(string acf)
    {
        var match = Regex.Match(acf, "\"installdir\"\\s+\"([^\"\\r\\n]+)\"");
        var name = match.Success ? match.Groups[1].Value : "Lethal Company";
        if (name is "." or ".." || name.IndexOfAny(['\\', '/', ':']) >= 0) return null;
        return name;
    }

    public static IReadOnlyList<string> FindInLibraries(IEnumerable<string> steamRoots)
    {
        var games = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in steamRoots.Where(item => !string.IsNullOrWhiteSpace(item)).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            AddGame(games, root);
            foreach (var relative in new[] { @"steamapps\libraryfolders.vdf", @"config\libraryfolders.vdf" })
            {
                var vdf = Path.Combine(root, relative);
                if (!File.Exists(vdf)) continue;
                foreach (var library in LibraryPaths(File.ReadAllText(vdf))) AddGame(games, library);
            }
        }
        return games.ToList();
    }

    static void AddGame(ISet<string> games, string library)
    {
        var apps = Path.Combine(library, "steamapps");
        var manifest = Path.Combine(apps, "appmanifest_" + AppId + ".acf");
        var installDir = "Lethal Company";
        if (File.Exists(manifest))
        {
            var parsed = InstallDirectory(File.ReadAllText(manifest));
            if (parsed == null) return;
            installDir = parsed;
        }
        var game = Path.Combine(apps, "common", installDir);
        if (File.Exists(Path.Combine(game, "Lethal Company.exe")))
            games.Add(Path.GetFullPath(game).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
    }
}
