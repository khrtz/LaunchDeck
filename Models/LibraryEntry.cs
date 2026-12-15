namespace LaunchDeck.Models;

public enum EntryKind { Game, Launcher }

public sealed record LibraryEntry(
    string Path, string Title, EntryKind Kind, string Platform, string? IconPath, int IconIndex, uint? SteamAppId = null);
