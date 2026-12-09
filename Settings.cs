using System.Text.Json.Serialization;

namespace ZedWorkspaces;

public sealed class Settings
{
    // Preserve both the Python settings file name (Settings.json) and its key.
    [JsonPropertyName("dbFilePath")]
    public string DbFilePath { get; set; } = "AppData/Local/Zed/db/0-stable/db.sqlite";
}
