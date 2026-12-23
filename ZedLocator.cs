using System.IO;
using System.Security;
using Microsoft.Win32;

namespace ZedWorkspaces;

internal sealed record ZedExecutableResult(string? Executable, IReadOnlyList<string> Searched);

internal static class ZedLocator
{
    private static readonly string[] ExecutableNames = ["zed.exe", "zed"];

    public static ZedExecutableResult Find(string? configuredPath)
    {
        var searched = new List<string>();
        string pathEnvironment = BuildPathEnvironment();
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

            string candidate;
            try
            {
                candidate = Path.GetFullPath(configured);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                candidate = configured;
            }
            searched.Add(candidate);
            return fileExists(candidate) ? candidate : null;
        }

        if (!string.IsNullOrWhiteSpace(pathEnvironment))
        {
            foreach (string raw in pathEnvironment.Split(Path.PathSeparator,
                         StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string directory = raw.Trim().Trim('"');
                if (directory.Length == 0)
                {
                    continue;
                }
                foreach (string name in ExecutableNames)
                {
                    string? found = CheckCandidate(Path.Combine(directory, name), fileExists, searched);
                    if (found is not null)
                    {
                        return found;
                    }
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            string root = Path.Combine(localAppData, "Programs", "Zed");
            foreach (string relative in new[]
                     {
                         Path.Combine("bin", "zed.exe"), Path.Combine("bin", "zed"), "Zed.exe", "zed.exe"
                     })
            {
                string? found = CheckCandidate(Path.Combine(root, relative), fileExists, searched);
                if (found is not null)
                {
                    return found;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(programFiles))
        {
            string root = Path.Combine(programFiles, "Zed");
            foreach (string relative in new[]
                     {
                         Path.Combine("bin", "zed.exe"), Path.Combine("bin", "zed"), "Zed.exe", "zed.exe"
                     })
            {
                string? found = CheckCandidate(Path.Combine(root, relative), fileExists, searched);
                if (found is not null)
                {
                    return found;
                }
            }
        }

        return null;
    }

    private static string? CheckCandidate(string candidate, Func<string, bool> fileExists, ICollection<string> searched)
    {
        string full;
        try
        {
            full = Path.GetFullPath(candidate);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            full = candidate;
        }
        if (searched.Contains(full, StringComparer.OrdinalIgnoreCase))
        {
            return fileExists(full) ? full : null;
        }
        searched.Add(full);
        return fileExists(full) ? full : null;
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
