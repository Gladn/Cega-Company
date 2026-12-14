using System.Diagnostics;
using System.Text.Json;
using CEGA.Core;
using Microsoft.Win32;

var json = args.Any(arg => arg == "--json");
var earlyCommand = args.FirstOrDefault(arg => !arg.StartsWith("--", StringComparison.Ordinal));
if (earlyCommand == "download")
    return await CEGA.Cli.DownloadCommand.Run(args);
if (earlyCommand == "extract")
    return await CEGA.Cli.ExtractCommand.Run(args);
if (earlyCommand == "doctor")
{
    Console.WriteLine(JsonSerializer.Serialize(new { engine = "C#", installer = InstallerVersion.Current, ok = true }));
    return 0;
}
if (!KnownArguments(args))
{
    Fail(json, "Команды: info, verify. Ключи: --root, --game, --json.");
    return 2;
}
var rootArg = Option(args, "--root");
var gameArg = Option(args, "--game");
var command = args.FirstOrDefault(arg => !arg.StartsWith("--", StringComparison.Ordinal));
if (command is not ("info" or "verify"))
{
    Fail(json, "Команды: info, verify. Ключи: --root, --game, --json.");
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
    var release = command == "verify" ? Integrity.Release(root) : new CheckResult { Ok = true, Problems = [] };
    var installed = command == "verify" ? Integrity.Game(game) : new CheckResult { Ok = true, Problems = [] };
    watch.Stop();
    if (json)
    {
        Console.WriteLine(JsonSerializer.Serialize(command == "info"
            ? (object)new
            {
                installer = InstallerVersion.Current,
                product = catalog.Version,
                game,
                installed = Integrity.InstalledVersion(game),
                packages = catalog.CountLockPackages(),
                localPlugins = catalog.CountLocalPlugins(),
                elapsedMs = watch.ElapsedMilliseconds
            }
            : new
            {
                installer = InstallerVersion.Current,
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
        Console.WriteLine("Установщик C#: " + InstallerVersion.Current);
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
catch (Exception error)
{
    Fail(json, error.Message);
    return error is InvalidDataException or InvalidOperationException ? 2 : 3;
}

static void Fail(bool json, string message)
{
    if (json) Console.Error.WriteLine(JsonSerializer.Serialize(new { error = message }));
    else Console.Error.WriteLine(message);
}

static bool KnownArguments(string[] values)
{
    for (var i = 0; i < values.Length; i++)
    {
        if (values[i] is not ("--json" or "--root" or "--game") && values[i].StartsWith("--", StringComparison.Ordinal))
            return false;
        if (values[i] is "--root" or "--game" && (i + 1 >= values.Length || values[i + 1].StartsWith("--", StringComparison.Ordinal)))
            return false;
    }
    return true;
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
    try
    {
        foreach (var process in Process.GetProcessesByName("steam"))
        {
            try
            {
                var file = process.MainModule?.FileName;
                if (!string.IsNullOrEmpty(file)) roots.Add(Path.GetDirectoryName(file)!);
            }
            catch (Exception) { }
        }
    }
    catch (Exception) { }
    roots.AddRange(GameLocator.SteamFolders(DriveInfo.GetDrives().Where(drive => drive.IsReady).Select(drive => drive.RootDirectory.FullName)));
    return roots;
}
