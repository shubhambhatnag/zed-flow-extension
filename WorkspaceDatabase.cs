using System.IO;
using Microsoft.Data.Sqlite;

namespace ZedWorkspaces;

internal static class WorkspaceDatabase
{
    public static List<Workspace> Read(string path)
    {
        if (!Path.Exists(path))
            return [];

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false, DefaultTimeout = 5
        };
        using var connection = new SqliteConnection(connectionString.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT w.paths, rc.kind, rc.host, rc.user, rc.port
            FROM workspaces AS w
            LEFT JOIN remote_connections AS rc ON w.remote_connection_id = rc.id
            """;
        using var reader = command.ExecuteReader();
        var unique = new Dictionary<string, Workspace>(StringComparer.Ordinal);
        while (reader.Read())
        {
            if (reader.GetValue(0) is not string { Length: > 0 } rawPath)
                continue;
            var ssh = reader.GetValue(1) as string == "ssh" && !reader.IsDBNull(2);
            var workspace = new Workspace(rawPath, ssh ? reader.GetString(2) : null,
                ssh && !reader.IsDBNull(3) ? reader.GetString(3) : null,
                ssh && !reader.IsDBNull(4) ? reader.GetInt64(4) : null);
            var key = workspace.NormalizedPath;
            // The original deduplicates by path even across different remote hosts.
            if (!unique.TryGetValue(key, out var previous) || rawPath.Length < previous.Path.Length)
                unique[key] = workspace;
        }
        return unique.Values.OrderBy(w => WorkspaceText.Lower(w.Name), StringComparer.Ordinal).ToList();
    }
}
