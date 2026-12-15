using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using LaunchDeck.Models;

namespace LaunchDeck.Services;

public sealed class ShortcutLibrary(string desktopPath)
{
    public string DesktopPath { get; } = desktopPath;
    public string GamesPath => Path.Combine(DesktopPath, "ゲーム");
    public string LaunchersPath => Path.Combine(DesktopPath, "ランチャー");

    public IReadOnlyList<LibraryEntry> Read(IReadOnlyDictionary<string, EntryKind> extras)
    {
        var paths = new Dictionary<string, EntryKind>(extras, StringComparer.OrdinalIgnoreCase);
        foreach (var (folder, kind) in new[] { (GamesPath, EntryKind.Game), (LaunchersPath, EntryKind.Launcher) })
        {
            try
            {
                foreach (var path in Directory.EnumerateFiles(folder).Where(IsSupported))
                    paths[path] = kind;
            }
            catch (DirectoryNotFoundException) { }
        }

        if (paths.Count == 0) return [];

        var entries = new List<LibraryEntry>();
        object? shell = null;
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType != null) shell = Activator.CreateInstance(shellType);
            foreach (var (path, kind) in paths)
                if (File.Exists(path) && IsSupported(path))
                    entries.Add(ReadEntry(path, kind, shell));
        }
        finally
        {
            if (shell != null) Marshal.FinalReleaseComObject(shell);
        }
        return entries;
    }

    public static bool IsSupported(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".lnk" or ".url" or ".exe";

    private static LibraryEntry ReadEntry(string path, EntryKind kind, object? shell)
    {
        var title = Path.GetFileNameWithoutExtension(path).Trim();
        string target = path;
        string? iconPath = null;
        var iconIndex = 0;
        try
        {
            if (Path.GetExtension(path).Equals(".url", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var line in File.ReadLines(path))
                {
                    if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)) target = line[4..].Trim();
                    if (line.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase)) iconPath = line[9..].Trim();
                    if (line.StartsWith("IconIndex=", StringComparison.OrdinalIgnoreCase))
                        int.TryParse(line[10..], out iconIndex);
                }
            }
            else if (Path.GetExtension(path).Equals(".lnk", StringComparison.OrdinalIgnoreCase) && shell != null)
            {
                dynamic link = ((dynamic)shell).CreateShortcut(path);
                try
                {
                    target = (string)link.TargetPath;
                    string location = link.IconLocation;
                    var separator = location.LastIndexOf(',');
                    if (separator >= 0)
                    {
                        iconPath = location[..separator].Trim();
                        int.TryParse(location[(separator + 1)..], out iconIndex);
                    }
                    else iconPath = location.Trim();
                    if (string.IsNullOrWhiteSpace(iconPath)) iconPath = target;
                }
                finally { Marshal.FinalReleaseComObject(link); }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or COMException)
        {
            // Keep the original shortcut available even if Windows cannot read its metadata.
        }

        if (!string.IsNullOrWhiteSpace(iconPath))
        {
            iconPath = Environment.ExpandEnvironmentVariables(iconPath.Trim('"'));
            if (!Path.IsPathFullyQualified(iconPath))
                iconPath = Path.Combine(Path.GetDirectoryName(path)!, iconPath);
        }

        const string steamPrefix = "steam://rungameid/";
        uint? steamId = target.StartsWith(steamPrefix, StringComparison.OrdinalIgnoreCase) &&
            uint.TryParse(target[steamPrefix.Length..], out var id) ? id : null;
        return new LibraryEntry(path, title, kind, GetPlatform(title, target, kind), iconPath, iconIndex, steamId);
    }

    private static string GetPlatform(string title, string target, EntryKind kind)
    {
        string hint = kind == EntryKind.Launcher ? title + " " + target : target;
        if (hint.Contains("steam", StringComparison.OrdinalIgnoreCase)) return "Steam";
        if (hint.Contains("epic", StringComparison.OrdinalIgnoreCase)) return "Epic Games";
        if (hint.Contains("hoyoplay", StringComparison.OrdinalIgnoreCase)) return "HoYoPlay";
        if (hint.Contains("netmarble", StringComparison.OrdinalIgnoreCase)) return "Netmarble";
        if (hint.Contains("ubisoft", StringComparison.OrdinalIgnoreCase)) return "Ubisoft";
        if (hint.Contains("google", StringComparison.OrdinalIgnoreCase) || title.EndsWith("(GPG)", StringComparison.OrdinalIgnoreCase))
            return "Google Play Games";
        if (hint.Contains("dlsite", StringComparison.OrdinalIgnoreCase)) return "DLsite";
        if (hint.StartsWith("browndust2:", StringComparison.OrdinalIgnoreCase)) return "PC 版";
        return kind == EntryKind.Game ? "Windows" : "ランチャー";
    }
}
