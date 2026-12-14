using System.Diagnostics;
using System.Text.Json;
using CEGA.Core;
using Microsoft.Win32;

var json = args.Any(arg => arg == "--json");
var rootArg = Option(args, "--root");
var gameArg = Option(args, "--game");
var command = args.FirstOrDefault(arg => !arg.StartsWith("--", StringComparison.Ordinal));
if (command is not ("info" or "verify"))
{
    Console.Error.WriteLine("Команды: info, verify. Ключи: --root, --game, --json.");
    return 2;
}

var watch = Stopwatch.StartNew();
string root;
try
{
    root = rootArg ?? Directory.GetCurrentDirectory();
    var catalog = ProductCatalog.Read(root);
    string? game = null;
    string? gameProblem = null;
    try
    {
        game = gameArg != null
            ? GameLocator.RequireExplicit(gameArg)
            : SingleGame(GameLocator.FindInLibraries(SteamRoots()));
    }
    catch (Exception error) when (error is InvalidOperationException or IOException)
    {
        gameProblem = error.Message;
    }
    var release = Integrity.Release(root);
    var installed = Integrity.Game(game);
    watch.Stop();
    if (json)
    {
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            installer = "0.1.0",
            product = catalog.Version,
            game,
            installed = Integrity.InstalledVersion(game),
            packages = catalog.CountLockPackages(),
            localPlugins = catalog.CountLocalPlugins(),
            releaseOk = release.Ok,
            gameOk = installed.Ok,
            problems = release.Problems.Concat(installed.Problems).ToArray(),
            elapsedMs = watch.ElapsedMilliseconds
        }));
    }
    else if (command == "info")
    {
        Console.WriteLine("Установщик C#: 0.1.0");
        Console.WriteLine("Cega Company: " + catalog.Version);
        Console.WriteLine("Установленная сборка: " + Integrity.InstalledVersion(game));
        Console.WriteLine(game == null ? "Папка игры: не найдена." : "Папка игры: " + game);
        if (gameProblem != null) Console.WriteLine(gameProblem);
        Console.WriteLine("Состав: " + catalog.CountLockPackages() + " пакетов Thunderstore, " + catalog.CountLocalPlugins() + " локальных плагинов CEGA.");
        Console.WriteLine("Чтение заняло " + watch.ElapsedMilliseconds + " мс. Скачивание и установка этой командой не выполняются.");
    }
    else
    {
        Console.WriteLine(release.Ok
            ? "Установщик: совпадает с манифестом (" + release.Checked + " файлов)."
            : "Установщик: есть расхождения.");
        foreach (var problem in release.Problems.Take(15)) Console.WriteLine(" - " + problem);
        Console.WriteLine(installed.Ok ? "Игра: загрузчик и квитанция на месте." : "Игра: проверка не пройдена.");
        foreach (var problem in installed.Problems.Take(15)) Console.WriteLine(" - " + problem);
        Console.WriteLine("Проверка заняла " + watch.ElapsedMilliseconds + " мс.");
    }
    return command == "info" || (release.Ok && installed.Ok) ? 0 : 1;
}
catch (InvalidDataException error)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}

static string? Option(string[] values, string name)
{
    for (var i = 0; i < values.Length - 1; i++)
        if (values[i] == name) return values[i + 1];
    return null;
}

static string? SingleGame(IReadOnlyList<string> games)
{
    if (games.Count == 0) return null;
    if (games.Count > 1) throw new InvalidOperationException("Несколько установок игры. Укажите одну через --game.");
    return games[0];
}

static IEnumerable<string> SteamRoots()
{
    var roots = new List<string>();
    foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
    {
        foreach (var name in new[] { @"Software\Valve\Steam", @"SOFTWARE\WOW6432Node\Valve\Steam", @"SOFTWARE\Valve\Steam" })
        {
            using var key = hive.OpenSubKey(name);
            if (key == null) continue;
            foreach (var valueName in new[] { "SteamPath", "InstallPath" })
            {
                if (key.GetValue(valueName) is string path && path.Length > 0) roots.Add(path);
            }
        }
    }
    return roots;
}
