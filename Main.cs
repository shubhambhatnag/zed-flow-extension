using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Flow.Launcher.Plugin;
using Microsoft.Data.Sqlite;

namespace ZedWorkspaces;

public sealed class Main : IPlugin, IContextMenu, ISettingProvider
{
    private const string Icon = "assets/zed.png";
    private readonly Action<ProcessStartInfo> start;
    private readonly Func<Settings, ZedExecutableResult> resolveZed;
    private RecentHistory history = null!;
    private PluginInitContext context = null!;
    private Settings settings = null!;

    public Main() : this(command => Process.Start(command)?.Dispose(), null) { }

    internal Main(Action<ProcessStartInfo> start, Func<Settings, ZedExecutableResult>? resolveZed = null)
    {
        this.start = start;
        this.resolveZed = resolveZed ?? (settings => ZedLocator.Find(settings.ZedExecutablePath));
    }

    public void Init(PluginInitContext context)
    {
        this.context = context;
        settings = context.API.LoadSettingJsonStorage<Settings>();
        history = new RecentHistory(context.CurrentPluginMetadata.PluginSettingsDirectoryPath);
    }

    public List<Result> Query(Query query)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string path = Path.Combine(home, settings.DbFilePath).Replace('/', '\\');
        List<Workspace> workspaces;
        try
        {
            workspaces = WorkspaceDatabase.Read(path);
        }
        catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return [new Result { Title = "Error reading DB", SubTitle = ex.Message, IcoPath = Icon }];
        }
        if (workspaces.Count == 0)
            return [new Result { Title = "No Zed workspaces found", SubTitle = path, IcoPath = Icon }];

        var filter = WorkspaceText.Lower(query.Search.Trim());
        var recents = history.Read();
        return workspaces.Where(w => WorkspaceText.Lower(w.Path).Contains(filter, StringComparison.Ordinal))
            .DistinctBy(w => (WorkspaceText.Lower(w.Title.Trim()), WorkspaceText.Lower(w.Path.Trim())))
            .Select(w => new Result
            {
                Title = w.Title, SubTitle = w.Path, IcoPath = Icon, ContextData = w,
                Score = (recents.IndexOf(w.RecentKey) + 1) * 1000,
                AsyncAction = _ => OpenAsync(w, fromMenu: false)
            }).OrderByDescending(result => result.Score).ToList();
    }

    public List<Result> LoadContextMenus(Result result) => result.ContextData is Workspace w
        ? [new Result { Title = $"Open in Zed {w.Label}", SubTitle = w.Path, IcoPath = Icon,
            AsyncAction = _ => OpenAsync(w, fromMenu: true) }]
        : [];

    private async ValueTask<bool> OpenAsync(Workspace workspace, bool fromMenu)
    {
        try
        {
            // Both the workspace and PATH entries can point to slow network shares.
            var missing = await Task.Run(() => Launch(workspace, fromMenu));
            if (missing is null)
                return true;

            string searched = missing.Searched.Count == 0
                ? ""
                : " Searched: " + string.Join("; ", missing.Searched.Take(6)) +
                  (missing.Searched.Count > 6 ? "; ..." : "");
            context.API.ShowMsgError("Could not find Zed",
                "Install Zed or set 'Zed Executable Path' in the plugin settings." + searched);
            return false;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            context.API.ShowMsgError("Could not open workspace", ex.Message);
            return false;
        }
    }

    private ZedExecutableResult? Launch(Workspace workspace, bool fromMenu)
    {
        history.Record(workspace.RecentKey);
        var command = workspace.GetCommand(fromMenu);
        if (command.FileName == Workspace.ZedCommand)
        {
            var resolution = resolveZed(settings);
            if (string.IsNullOrEmpty(resolution.Executable))
                return resolution;
            command.FileName = resolution.Executable;
        }
        start(command);
        return null;
    }

    public Control CreateSettingPanel()
    {
        var panel = new StackPanel { Margin = new Thickness(10) };
        var input = new TextBox { Text = settings.DbFilePath };
        panel.Children.Add(new Label { Content = "Zed Database File Path", Target = input });
        panel.Children.Add(input);
        panel.Children.Add(new TextBlock
        {
            Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap,
            Text = "Enter an absolute path or a path relative to your home directory. " +
                "For Zed Preview or Nightly, use 0-preview or 0-nightly."
        });
        input.TextChanged += (_, _) => settings.DbFilePath = input.Text;

        var zedInput = new TextBox { Text = settings.ZedExecutablePath };
        panel.Children.Add(new Label
        {
            Content = "Zed Executable Path (optional)", Target = zedInput, Margin = new Thickness(0, 12, 0, 0)
        });
        panel.Children.Add(zedInput);
        panel.Children.Add(new TextBlock
        {
            Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap,
            Text = "Leave empty to find zed.exe on PATH or in the default Zed install folders " +
                "(%LOCALAPPDATA%\\Programs\\Zed\\bin or %ProgramFiles%\\Zed\\bin). " +
                "Set this if Flow still cannot find Zed."
        });
        zedInput.TextChanged += (_, _) => settings.ZedExecutablePath = zedInput.Text;
        return new UserControl { Content = panel };
    }
}
