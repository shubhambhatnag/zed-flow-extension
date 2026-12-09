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
    private RecentHistory history = null!;
    private PluginInitContext context = null!;
    private Settings settings = null!;

    public Main() : this(command => Process.Start(command)?.Dispose()) { }

    internal Main(Action<ProcessStartInfo> start) => this.start = start;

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
                Action = _ => Open(w, fromMenu: false)
            }).OrderByDescending(result => result.Score).ToList();
    }

    public List<Result> LoadContextMenus(Result result) => result.ContextData is Workspace w
        ? [new Result { Title = $"Open in Zed {w.Label}", SubTitle = w.Path, IcoPath = Icon,
            Action = _ => Open(w, fromMenu: true) }]
        : [];

    private bool Open(Workspace workspace, bool fromMenu)
    {
        history.Record(workspace.RecentKey);
        try
        {
            start(workspace.GetCommand(fromMenu));
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            context.API.ShowMsgError("Could not open workspace", ex.Message);
            return false;
        }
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
        return new UserControl { Content = panel };
    }
}
