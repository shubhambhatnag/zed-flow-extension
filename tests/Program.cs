using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows.Controls;
using Flow.Launcher.Plugin;
using Microsoft.Data.Sqlite;
using ZedWorkspaces;

internal static class Program
{
    private static int checks;

    [STAThread]
    private static void Main()
    {
        var temp = Directory.CreateTempSubdirectory("zed-parity-").FullName;
        try
        {
            TestPlugin(temp);
            TestHistory(temp);
            TestZedLocator(temp);
            Equal("i\u0307stanbul", WorkspaceText.Lower("İstanbul"), "Python dotted-I history key");
            Equal("Ος", WorkspaceText.Capitalize("ΟΣ"), "Python final sigma");
            Equal("Sseta", WorkspaceText.Capitalize("ßeta"), "Python sharp-S title");
            Equal("Ffile", WorkspaceText.Capitalize("ﬃle"), "Python ligature title");
            Console.WriteLine($"Passed {checks} parity checks.");
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static void TestPlugin(string temp)
    {
        var db = Path.Combine(temp, "with spaces;preview.sqlite");
        var settings = new Settings();
        var api = DispatchProxy.Create<IPublicAPI, TestApi>();
        var testApi = (TestApi)(object)api;
        testApi.Settings = settings;
        var metadata = new PluginMetadata();
        typeof(PluginMetadata).GetProperty(nameof(metadata.PluginSettingsDirectoryPath))!.SetValue(metadata, temp);
        var context = new PluginInitContext(metadata, api);
        var launched = new List<ProcessStartInfo>();
        var plugin = new ZedWorkspaces.Main(launched.Add, _ => new ZedExecutableResult("zed", Array.Empty<string>()));
        plugin.Init(context);
        List<Result> Search(string text)
        {
            var query = new Query();
            typeof(Query).GetProperty(nameof(query.Search))!.SetValue(query, text);
            return plugin.Query(query);
        }

        Equal("AppData/Local/Zed/db/0-stable/db.sqlite", settings.DbFilePath, "default path");
        var migrated = JsonSerializer.Deserialize<Settings>("""{"dbFilePath":"AppData/Local/Zed/db/0-nightly/db.sqlite"}""")!;
        Equal("AppData/Local/Zed/db/0-nightly/db.sqlite", migrated.DbFilePath, "Python settings key");
        Equal(settings.DbFilePath, JsonSerializer.Deserialize<Settings>("""{"dbFilePath":null}""")!.DbFilePath, "null legacy setting");
        Equal("C:\\Tools\\zed.exe", JsonSerializer.Deserialize<Settings>("""{"zedExecutablePath":"C:\\Tools\\zed.exe"}""")!.ZedExecutablePath, "zed executable setting json");
        Equal("", JsonSerializer.Deserialize<Settings>("""{"zedExecutablePath":null}""")!.ZedExecutablePath, "null zed executable setting");
        Equal("Zed Workspaces", typeof(Settings).Assembly.GetName().Name, "original Flow settings folder");
        var ui = (StackPanel)((UserControl)plugin.CreateSettingPanel()).Content;
        var inputs = ui.Children.OfType<TextBox>().ToList();
        Equal(2, inputs.Count, "settings field count");
        var input = inputs[0];
        var zedInput = inputs[1];
        Equal(settings.DbFilePath, input.Text, "settings field");
        Equal("", zedInput.Text, "zed executable setting default");
        zedInput.Text = @"C:\Tools\zed.exe";
        Equal(@"C:\Tools\zed.exe", settings.ZedExecutablePath, "zed executable setting edit");
        zedInput.Text = "";
        Equal("", settings.ZedExecutablePath, "zed executable setting clear");
        input.Text = Path.GetRelativePath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), db);
        Equal(input.Text, settings.DbFilePath, "relative path edit");
        Equal("No Zed workspaces found", Search("").Single().Title, "missing DB");
        Equal(false, File.Exists(db), "missing DB is never created");

        using var writer = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = db, Pooling = false
        }.ToString());
        writer.Open();
        void Execute(string sql)
        {
            using var command = writer.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }
        Execute("PRAGMA journal_mode=WAL;");
        Execute(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "workspaces.sql")));

        var original = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "v1.7-results.json"));
        var golden = JsonSerializer.Deserialize<List<ReferenceResult>>(original)!;
        File.WriteAllText(Path.Combine(temp, "last_opened.json"),
            """["c:/work/camelcase|false|||","/home/me/remote one|true|devbox|alice|2202"]""");
        var all = Search("");
        Equal(golden.Count, all.Count, "original result count");
        foreach (var (expected, actual) in golden.Zip(all))
        {
            CheckRow(expected, actual, plugin);
        }

        foreach (var term in new[] { " pArEnT ", "/home/", "C:", "NO SUCH WORKSPACE", "É", "\\", "  " })
        {
            var expected = golden.Where(row => row.SubTitle.Contains(term.Trim(), StringComparison.OrdinalIgnoreCase));
            Equal(string.Join('\n', expected.Select(x => x.SubTitle)),
                  string.Join('\n', Search(term).Select(x => x.SubTitle)), $"filter '{term}'");
        }

        input.Text = db;
        Equal(db, settings.DbFilePath, "absolute path edit");
        var local = Path.Combine(temp, "my & project");
        Directory.CreateDirectory(local);
        using (var insert = writer.CreateCommand())
        {
            insert.CommandText = "INSERT INTO workspaces(paths) VALUES ($path)";
            insert.Parameters.AddWithValue("$path", local.Replace('\\', '/') + "/");
            insert.ExecuteNonQuery();
        }
        var live = Search("my & project").Single(); // committed in WAL after the preceding query
        bool identical(string[] expected, ProcessStartInfo command) =>
            new[] { command.FileName }.Concat(command.ArgumentList).SequenceEqual(expected);
        void CheckAction(Result row, bool menu, params string[] expected)
        {
            var action = menu ? plugin.LoadContextMenus(row).Single() : row;
            Equal(true, action.ExecuteAsync(new ActionContext()).AsTask().GetAwaiter().GetResult(), $"action {action.Title}");
            var command = launched[^1];
            Equal(true, identical(expected, command), $"argv for {action.Title}");
            Equal(expected[0] == "file:///", command.UseShellExecute, "shell selection");
            Equal(true, command.CreateNoWindow, "no console window");
        }
        CheckAction(live, false, "zed", local);
        CheckAction(live, true, "zed", live.SubTitle);

        var basePlugin = plugin;
        var resolverCalls = 0;
        plugin = new ZedWorkspaces.Main(launched.Add, _ =>
        {
            resolverCalls++;
            return new ZedExecutableResult(@"C:\Tools\zed.exe", Array.Empty<string>());
        });
        plugin.Init(context);
        CheckAction(Search("my & project").Single(), false, @"C:\Tools\zed.exe", local);
        Equal(1, resolverCalls, "resolved executable used for local workspace");
        CheckAction(Search("Foo & Bar").Single(), false, "wsl", "--exec", "zed", "/home/me/Foo & Bar");
        Equal(1, resolverCalls, "local Zed not resolved for WSL workspace");
        CheckAction(Search("Remote One").Single(), false, @"C:\Tools\zed.exe", "ssh://alice@devbox:2202/home/me/Remote One");
        Equal(2, resolverCalls, "resolved executable used for SSH workspace");

        // Hold the resolver open until Flow has regained control of the calling thread.
        foreach (bool fromMenu in new[] { false, true })
        {
            using var entered = new ManualResetEventSlim();
            using var resume = new ManualResetEventSlim();
            int caller = Environment.CurrentManagedThreadId;
            int worker = 0;
            plugin = new ZedWorkspaces.Main(launched.Add, _ =>
            {
                worker = Environment.CurrentManagedThreadId;
                entered.Set();
                if (!resume.Wait(TimeSpan.FromSeconds(10)))
                    throw new TimeoutException("Flow was blocked by executable discovery");
                return new ZedExecutableResult(@"C:\Tools\zed.exe", []);
            });
            plugin.Init(context);
            var result = Search("my & project").Single();
            var action = fromMenu ? plugin.LoadContextMenus(result).Single() : result;
            var pending = action.ExecuteAsync(new ActionContext());
            try
            {
                Equal(true, entered.Wait(TimeSpan.FromSeconds(10)), "resolution started");
                Equal(false, pending.IsCompleted, "Flow can continue during slow lookup");
                Equal(false, caller == worker, "resolution runs off the caller thread");
            }
            finally
            {
                resume.Set();
            }
            Equal(true, pending.AsTask().GetAwaiter().GetResult(), "launch after slow resolution");
            Equal(@"C:\Tools\zed.exe", launched[^1].FileName, "resolved command after slow lookup");
        }

        plugin = new ZedWorkspaces.Main(launched.Add, _ => new ZedExecutableResult(null, new[] { @"C:\missing\zed.exe" }));
        plugin.Init(context);
        var blockedRow = Search("my & project").Single();
        var launchedBefore = launched.Count;
        Equal(false, blockedRow.ExecuteAsync(new ActionContext()).AsTask().GetAwaiter().GetResult(),
            "missing Zed fails without throwing");
        Equal(launchedBefore, launched.Count, "missing Zed launches nothing");
        Equal(true, testApi.Errors.Count > 0 &&
                    testApi.Errors[^1].Title == "Could not find Zed" &&
                    testApi.Errors[^1].SubTitle.Contains(@"C:\missing\zed.exe"),
            "missing Zed shows an actionable error");
        plugin = basePlugin;

        Directory.Delete(local);
        CheckAction(live, false, "file:///");
        CheckAction(live, true, "zed", live.SubTitle);
        foreach (bool menu in new[] { false, true })
        {
            CheckAction(Search("Foo & Bar").Single(), menu, "wsl", "--exec", "zed", "/home/me/Foo & Bar");
            CheckAction(Search("Some Path").Single(), menu, "wsl", "--exec", "zed", "/mnt/c/Some Path");
            CheckAction(Search("Remote One").Single(), menu, "zed", "ssh://alice@devbox:2202/home/me/Remote One");
            CheckAction(Search("MIXed").Single(), menu, "zed", "ssh://buildbox/srv/MIXed");
            CheckAction(Search("user-only").Single(), menu, "zed", "ssh://bob@devbox/srv/user-only");
        }

        Equal("User-only (SSH: devbox)", Search("")[0].Title, "last context action ranks first");
        plugin = new ZedWorkspaces.Main(launched.Add, _ => new ZedExecutableResult("zed", Array.Empty<string>()));
        plugin.Init(context);
        Equal("User-only (SSH: devbox)", Search("")[0].Title, "ranking after reload");

        Execute("DELETE FROM workspaces");
        var empty = Search("").Single();
        Equal("No Zed workspaces found", empty.Title, "empty DB");
        Equal(db, empty.SubTitle, "empty DB path");
        Equal(0, plugin.LoadContextMenus(empty).Count, "empty state menu");
        Execute("DROP TABLE workspaces");
        Equal(true, Search("").Single().SubTitle.Contains("no such table"), "unreadable schema");
    }

    private static void CheckRow(ReferenceResult expected, Result actual, ZedWorkspaces.Main plugin)
    {
        Equal(expected.Title, actual.Title, "result title");
        Equal(expected.SubTitle, actual.SubTitle, "result subtitle and ordering");
        Equal(expected.Score, actual.Score, "recent score");
        Equal("assets/zed.png", actual.IcoPath, "result icon");
        var menu = plugin.LoadContextMenus(actual).Single();
        Equal(expected.MenuTitle, menu.Title, "menu label");
        Equal(expected.SubTitle, menu.SubTitle, "menu subtitle");
        Equal("assets/zed.png", menu.IcoPath, "menu icon");
    }

    private static void TestHistory(string temp)
    {
        var history = new RecentHistory(temp);
        var file = Path.Combine(temp, "last_opened.json");
        File.WriteAllText(file, "not json");
        Equal(0, history.Read().Count, "malformed history");
        File.WriteAllText(file, """[null, 1, "one", false]""");
        Equal("one", history.Read().Single(), "mixed history");
        Parallel.For(0, 100, i => history.Record($"key-{i}"));
        Equal(100, history.Read().Distinct().Count(), "concurrent distinct history");
        var oldest = history.Read()[0];
        history.Record("new-key");
        Equal(false, history.Read().Contains(oldest), "evict oldest");
        history.Record("new-key");
        Equal(100, history.Read().Count, "100 history entries after repeat");
        Equal("new-key", history.Read()[^1], "reopen promotes without duplication");
    }

    private static void TestZedLocator(string temp)
    {
        var root = Path.Combine(temp, "locator");
        Directory.CreateDirectory(root);
        string Touch(string relative)
        {
            string path = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "");
            return path;
        }
        var home = Path.Combine(root, "home");
        Directory.CreateDirectory(home);
        var emptyLocal = Path.Combine(root, "empty-local");
        var emptyPf = Path.Combine(root, "empty-pf");

        var configured = Touch(Path.Combine("custom", "zed.exe"));
        var searched = new List<string>();
        Equal(configured, ZedLocator.Find(configured, "", emptyLocal, emptyPf, home, File.Exists, searched), "configured zed path");
        var missing = Path.Combine(root, "missing", "zed.exe");
        searched.Clear();
        Equal<string?>(null, ZedLocator.Find(missing, "", emptyLocal, emptyPf, home, File.Exists, searched), "missing configured zed path");
        Equal(true, searched.Contains(missing), "missing configured path is reported");

        var relativeZed = Touch(Path.Combine("home", "tools", "zed.exe"));
        Equal(relativeZed, ZedLocator.Find(@"tools\zed.exe", "", emptyLocal, emptyPf, home, File.Exists, new List<string>()),
            "configured zed path relative to home");

        var quotedDir = Path.Combine(root, "quoted dir");
        var quotedZed = Touch(Path.Combine("quoted dir", "zed.exe"));
        var pathEnv = Path.Combine(root, "missing-path") + Path.PathSeparator + "\"" + quotedDir + "\"";
        Equal(quotedZed, ZedLocator.Find("", pathEnv, emptyLocal, emptyPf, home, File.Exists, new List<string>()),
            "zed found on PATH");

        var wrapper = Touch(Path.Combine("shell", "zed"));
        var shellDir = Path.GetDirectoryName(wrapper)!;
        Equal(quotedZed, ZedLocator.Find("", shellDir + ";" + pathEnv, emptyLocal, emptyPf, home, File.Exists, []),
            "extensionless script cannot shadow a later Windows CLI");
        Equal<string?>(null, ZedLocator.Find(wrapper, "", emptyLocal, emptyPf, home, File.Exists, []),
            "configured shell script is rejected");
        var repeated = string.Join(';', shellDir, shellDir.ToUpperInvariant(), Path.Combine(shellDir, "."), quotedDir);
        var probes = new List<string>();
        searched.Clear();
        Equal(quotedZed, ZedLocator.Find("", repeated, emptyLocal, emptyPf, home, path =>
        {
            probes.Add(path);
            return File.Exists(path);
        }, searched), "a duplicate miss does not stop the search");
        Equal(2, probes.Count, "case and dot variants are probed just once");
        Equal(true, probes.SequenceEqual(searched), "reported candidates match actual probes");

        var localRoot = Path.Combine(root, "local");
        var localZed = Touch(Path.Combine("local", "Programs", "Zed", "bin", "zed.exe"));
        Equal(localZed, ZedLocator.Find("", "", localRoot, emptyPf, home, File.Exists, new List<string>()),
            "local app data bin zed.exe fallback");

        var localMainRoot = Path.Combine(root, "local-main");
        var mainZed = Touch(Path.Combine("local-main", "Programs", "Zed", "Zed.exe"));
        Touch(Path.Combine("local-main", "Programs", "Zed", "bin", "zed"));
        Equal(mainZed, ZedLocator.Find("", "", localMainRoot, emptyPf, home, File.Exists, new List<string>()),
            "local app data main Zed.exe fallback");
        probes.Clear();
        var bin = Path.Combine(localMainRoot, "Programs", "Zed", "bin");
        Equal(mainZed, ZedLocator.Find("", bin, localMainRoot, emptyPf, home, path =>
        {
            probes.Add(path);
            return File.Exists(path);
        }, []), "skip extensionless script in default bin");
        Equal(2, probes.Count, "PATH and default locations share one set of probes");

        var programFilesRoot = Path.Combine(root, "pf");
        var pfZed = Touch(Path.Combine("pf", "Zed", "bin", "zed.exe"));
        Equal(pfZed, ZedLocator.Find("", "", emptyLocal, programFilesRoot, home, File.Exists, new List<string>()),
            "Program Files fallback");

        searched.Clear();
        Equal<string?>(null,
            ZedLocator.Find("", "", Path.Combine(root, "none-local"), Path.Combine(root, "none-pf"), home, File.Exists, searched),
            "zed not found");
        Equal(true,
            searched.Any(p => p.EndsWith(Path.Combine("Programs", "Zed", "bin", "zed.exe"), StringComparison.OrdinalIgnoreCase)),
            "searched list includes default install path");
    }

    private static void Equal<T>(T expected, T actual, string feature)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{feature}: expected '{expected}', got '{actual}'");
        checks++;
    }

    private sealed record ReferenceResult(string Title, string SubTitle, int Score, string MenuTitle);
}

public class TestApi : DispatchProxy
{
    public Settings Settings { get; set; } = new();
    public List<(string Title, string SubTitle)> Errors { get; } = new();
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method?.Name == "LoadSettingJsonStorage")
        {
            return Settings;
        }
        if (method?.Name == "ShowMsgError")
        {
            Errors.Add((args![0] as string ?? "", args.Length > 1 ? args[1] as string ?? "" : ""));
            return null;
        }
        throw new NotSupportedException(method?.Name);
    }
}
