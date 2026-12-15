using System.IO;
using System.Text.Json;
using LaunchDeck.Models;

namespace LaunchDeck.Services;

public sealed record EntrySettings(bool Favorite = false, bool Hidden = false, DateTimeOffset? LastLaunched = null,
    IReadOnlyList<string>? CaptureFolders = null);

public sealed class LibraryState
{
    public Dictionary<string, EntrySettings> Entries { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, EntryKind> Extras { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public EntrySettings For(string path) => Entries.GetValueOrDefault(path) ?? new();
}

public sealed class LibraryStateStore(string filePath)
{
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LaunchDeck", "library.json");

    public LibraryState Load()
    {
        if (!File.Exists(filePath)) return new();
        var state = JsonSerializer.Deserialize<LibraryState>(File.ReadAllText(filePath))
            ?? throw new JsonException("Empty library state.");
        return new()
        {
            Entries = new(state.Entries ?? [], StringComparer.OrdinalIgnoreCase),
            Extras = new(state.Extras ?? [], StringComparer.OrdinalIgnoreCase)
        };
    }

    public void Save(LibraryState state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        string temporary = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
