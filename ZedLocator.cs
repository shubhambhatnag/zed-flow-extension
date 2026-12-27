using System.IO;
using System.Security;
using Microsoft.Win32;

namespace ZedWorkspaces;

internal sealed record ZedExecutableResult(string? Executable, IReadOnlyList<string> Searched);

internal static class ZedLocator
{
    public static ZedExecutableResult Find(string? configuredPath)
    {
        var searched = new List<string>();
        string pathEnvironment = string.IsNullOrWhiteSpace(configuredPath) ? BuildPathEnvironment() : "";
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string homeDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string? found = Find(configuredPath, pathEnvironment, localAppData, programFiles, homeDirectory,
            File.Exists, searched);
        return new ZedExecutableResult(found, searched);
    }

    internal static string? Find(string? configuredPath, string? pathEnvironment, string? localAppData,
        string? programFiles, string? homeDirectory, Func<string, bool> fileExists, ICollection<string> searched)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            string configured = configuredPath.Trim().Trim('"');
            configured = Environment.ExpandEnvironmentVariables(configured);
            if (configured == "~" || configured.StartsWith("~\\", StringComparison.Ordinal) ||
                configured.StartsWith("~/", StringComparison.Ordinal))
            {
                if (!string.IsNullOrEmpty(homeDirectory))
                {
                    configured = Path.Combine(homeDirectory, configured.Length > 1 ? configured[2..] : "");
                }
            }
            else if (!Path.IsPathRooted(configured) && !string.IsNullOrEmpty(homeDirectory))
            {
                configured = Path.Combine(homeDirectory, configured);
            }

            string candidate = Normalize(configured);
            searched.Add(candidate);
            return candidate.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && fileExists(candidate)
                ? candidate : null;
        }

        // Zed installs a shell script named "zed" alongside its Windows CLI.
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in Candidates(pathEnvironment, localAppData, programFiles))
        {
            string candidate = Normalize(path);
            if (!seen.Add(candidate))
                continue;
            searched.Add(candidate);
            if (fileExists(candidate))
                return candidate;
        }
        return null;
    }

    private static IEnumerable<string> Candidates(string? pathEnvironment, string? localAppData, string? programFiles)
    {
        if (!string.IsNullOrWhiteSpace(pathEnvironment))
        {
            foreach (string raw in pathEnvironment.Split(Path.PathSeparator,
                         StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string directory = raw.Trim().Trim('"');
                if (directory.Length > 0)
                    yield return Path.Combine(directory, "zed.exe");
            }
        }

        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            string root = Path.Combine(localAppData, "Programs", "Zed");
            yield return Path.Combine(root, "bin", "zed.exe");
            yield return Path.Combine(root, "Zed.exe");
        }

        if (!string.IsNullOrWhiteSpace(programFiles))
        {
            string root = Path.Combine(programFiles, "Zed");
            yield return Path.Combine(root, "bin", "zed.exe");
            yield return Path.Combine(root, "Zed.exe");
        }
    }

    private static string Normalize(string candidate)
    {
        try
        {
            return Path.GetFullPath(candidate);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return candidate;
        }
    }

    private static string BuildPathEnvironment()
    {
        var parts = new List<string>();
        Add(Environment.GetEnvironmentVariable("PATH"));
        Add(ReadRegistryPath(Registry.CurrentUser, "Environment"));
        Add(ReadRegistryPath(Registry.LocalMachine,
            @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment"));
        return string.Join(Path.PathSeparator, parts);

        void Add(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }
            parts.Add(Environment.ExpandEnvironmentVariables(value));
        }
    }

    private static string ReadRegistryPath(RegistryKey root, string subKey)
    {
        try
        {
            using RegistryKey? key = root.OpenSubKey(subKey);
            return key?.GetValue("Path", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "";
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return "";
        }
    }
}
