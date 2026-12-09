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
        ((TestApi)(object)api).Settings = settings;
        var metadata = new PluginMetadata();
        typeof(PluginMetadata).GetProperty(nameof(metadata.PluginSettingsDirectoryPath))!.SetValue(metadata, temp);
        var context = new PluginInitContext(metadata, api);
        var launched = new List<ProcessStartInfo>();
        var plugin = new ZedWorkspaces.Main(launched.Add);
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
        Equal("Zed Workspaces", typeof(Settings).Assembly.GetName().Name, "original Flow settings folder");
        var ui = (StackPanel)((UserControl)plugin.CreateSettingPanel()).Content;
        var input = ui.Children.OfType<TextBox>().Single();
        Equal(settings.DbFilePath, input.Text, "settings field");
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
            Equal(true, action.Action(new ActionContext()), $"action {action.Title}");
            var command = launched[^1];
            Equal(true, identical(expected, command), $"argv for {action.Title}");
            Equal(expected[0] == "file:///", command.UseShellExecute, "shell selection");
            Equal(true, command.CreateNoWindow, "no console window");
        }
        CheckAction(live, false, "zed", local);
        CheckAction(live, true, "zed", live.SubTitle);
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
        plugin = new ZedWorkspaces.Main(launched.Add);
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
    protected override object? Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "LoadSettingJsonStorage" ? Settings : throw new NotSupportedException(method?.Name);
}
