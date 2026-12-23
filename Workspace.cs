using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace ZedWorkspaces;

internal sealed record Workspace(string Path, string? Host = null, string? User = null, long? Port = null)
{
    public bool IsSsh => Host is not null;
    private bool IsWsl => !IsSsh && IsWslPath(Path);
    public string Label => IsSsh ? $"(SSH: {Host})" : IsWsl ? "(WSL)" : "(Windows)";

    private static bool IsWslPath(string path) =>
        path.StartsWith("/home/", StringComparison.Ordinal) || path.StartsWith("/mnt/", StringComparison.Ordinal);

    public string NormalizedPath
    {
        get
        {
            var normalized = Path.Replace('\\', '/');
            while (normalized.Contains("//", StringComparison.Ordinal))
                normalized = normalized.Replace("//", "/");
            return WorkspaceText.Lower(normalized.Length > 1 ? normalized.TrimEnd('/') : normalized);
        }
    }

    private string PortText => Port is null or 0 ? "" : Port.Value.ToString(CultureInfo.InvariantCulture);
    public string RecentKey => $"{NormalizedPath}|{(IsSsh ? "true" : "false")}|{Host}|{User}|{PortText}";

    // pathlib on Windows drops empty and "." segments, including trailing ones.
    private string[] Components => Path[(System.IO.Path.GetPathRoot(Path)?.Length ?? 0)..]
        .Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries)
        .Where(part => part != ".").ToArray();

    public string Name => Components.LastOrDefault() ?? "";
    public string Title
    {
        get
        {
            var name = Name is { Length: > 0 } leaf ? leaf : Path;
            var capitalized = WorkspaceText.Capitalize(name);
            return IsSsh || IsWsl ? $"{capitalized} {Label}" : capitalized;
        }
    }

    // Mirrors the branches in GetCommand: WSL uses wsl, a missing local path
    // opened with Enter uses the file browser, everything else needs the Zed CLI.
    public bool UsesLocalZed(bool fromMenu)
    {
        if (!string.IsNullOrEmpty(Host))
        {
            return true;
        }
        if (IsWslPath(Path))
        {
            return false;
        }
        return fromMenu || System.IO.Path.Exists(Path);
    }

    public ProcessStartInfo GetCommand(bool fromMenu, string zedExecutable = "zed")
    {
        var command = new ProcessStartInfo { UseShellExecute = false, CreateNoWindow = true };
        string executable = string.IsNullOrWhiteSpace(zedExecutable) ? "zed" : zedExecutable;
        if (!string.IsNullOrEmpty(Host))
        {
            command.FileName = executable;
            string user = string.IsNullOrEmpty(User) ? "" : User + "@";
            string port = PortText.Length == 0 ? "" : ":" + PortText;
            command.ArgumentList.Add($"ssh://{user}{Host}{port}{Path}");
        }
        else if (IsWslPath(Path))
        {
            command.FileName = "wsl";
            command.ArgumentList.Add("--exec");
            command.ArgumentList.Add("zed");
            command.ArgumentList.Add(Path);
        }
        else if (!fromMenu && !System.IO.Path.Exists(Path))
        {
            command.FileName = "file:///";
            command.UseShellExecute = true;
        }
        else
        {
            command.FileName = executable;
            var native = (System.IO.Path.GetPathRoot(Path) ?? "").Replace('/', '\\');
            var parts = Components;
            if (native.StartsWith(@"\\") && parts.Length != 0 && !native.EndsWith('\\'))
                native += "\\";
            native += string.Join("\\", parts);
            command.ArgumentList.Add(fromMenu ? Path : (native.Length == 0 ? "." : native));
        }
        return command;
    }
}
