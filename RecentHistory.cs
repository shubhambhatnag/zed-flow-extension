using System.IO;
using System.Text.Json;

namespace ZedWorkspaces;

internal sealed class RecentHistory(string directory)
{
    private readonly string file = Path.Combine(directory, "last_opened.json");
    private readonly object gate = new();

    public List<string> Read()
    {
        lock (gate)
        {
            try
            {
                using var data = JsonDocument.Parse(File.ReadAllBytes(file));
                return data.RootElement.ValueKind == JsonValueKind.Array
                    ? data.RootElement.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String)
                        .Select(x => x.GetString()!).ToList()
                    : [];
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return [];
            }
        }
    }

    public void Record(string key)
    {
        lock (gate)
        {
            var recents = Read();
            recents.RemoveAll(item => item == key);
            recents.Add(key);
            try
            {
                Directory.CreateDirectory(directory);
                var temp = file + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(recents.TakeLast(100)));
                File.Move(temp, file, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Opening a workspace still works in a read-only profile.
            }
        }
    }
}
