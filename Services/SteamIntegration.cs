using System.IO;
using Microsoft.Win32;
using LaunchDeck.Models;

namespace LaunchDeck.Services;

public sealed class SteamIntegration(string? steamPath)
{
    private const ulong Uninstalled = 1, UpdateRequired = 2, FullyInstalled = 4, FilesMissing = 32,
        FilesCorrupt = 128, UpdateRunning = 256, UpdatePaused = 512, UpdateStarted = 1024,
        Downloading = 1 << 20, Staging = 1 << 21, Committing = 1 << 22;

    public static SteamIntegration ForCurrentUser()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
        var path = key?.GetValue("SteamPath") as string
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        return new SteamIntegration(Path.GetFullPath(path));
    }

    public IReadOnlyDictionary<uint, GameUpdate> ReadUpdates(IEnumerable<uint> appIds)
    {
        var updates = new Dictionary<uint, GameUpdate>();
        if (steamPath == null || !Directory.Exists(steamPath)) return updates;
        var folders = ReadFolders();
        foreach (uint id in appIds.Distinct())
        {
            GameUpdate? update = null;
            foreach (string folder in folders)
            {
                string manifest = Path.Combine(folder, "steamapps", $"appmanifest_{id}.acf");
                if (!File.Exists(manifest)) continue;
                try
                {
                    update = ReadUpdate(SteamKeyValues.Read(manifest)["AppState"], folder);
                    if (update.Kind != UpdateKind.Unknown) break;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    update = new(UpdateKind.Unknown, "Steam の情報を読み直しています。");
                }
            }
            updates[id] = update ?? new(UpdateKind.Unknown, "Steam のローカルデータにインストール情報がありません。");
        }
        return updates;
    }

    public IEnumerable<string> CaptureFolders(uint appId)
    {
        if (steamPath == null) return [];
        try
        {
            return Directory.GetDirectories(Path.Combine(steamPath, "userdata"))
                .Select(user => Path.Combine(user, "760", "remote", appId.ToString(), "screenshots")).ToArray();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    private IReadOnlyList<string> ReadFolders()
    {
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { steamPath! };
        try
        {
            var data = SteamKeyValues.Read(Path.Combine(steamPath!, "steamapps", "libraryfolders.vdf"))["libraryfolders"];
            if (data == null) return folders.ToArray();
            foreach (var (key, value) in data.Children)
            {
                if (!uint.TryParse(key, out _)) continue;
                string? path = value.Text("path") ?? value.Value;
                if (!string.IsNullOrEmpty(path) && Path.IsPathFullyQualified(path)) folders.Add(path);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { }
        return folders.ToArray();
    }

    private static GameUpdate ReadUpdate(SteamKeyValues? info, string folder)
    {
        if (info == null || !ulong.TryParse(info.Text("StateFlags"), out var flags))
            return new(UpdateKind.Unknown, "Steam の状態を判定できません。");

        long Remaining(string total, string done) => Math.Max(0, Number(total) - Number(done));
        long Number(string key) => long.TryParse(info.Text(key), out var number) ? Math.Max(0, number) : 0;

        bool active = (flags & (UpdateRunning | Downloading | Staging | Committing)) != 0;
        bool needsUpdate = (flags & (UpdateRequired | UpdateStarted | UpdatePaused | FilesMissing | FilesCorrupt)) != 0;
        if (active || needsUpdate)
        {
            long download = Remaining("BytesToDownload", "BytesDownloaded");
            long stage = Remaining("BytesToStage", "BytesStaged");
            long minRemaining = Math.Max(download, stage);
            var free = GetFreeSpace(folder);
            if (minRemaining > 0 && free is { } available && available < minRemaining)
                return new(UpdateKind.LowSpace, $"残り作業は約 {FormatSize(minRemaining)}、空きは {FormatSize(available)} です。ローカル情報からの推定です。");

            if ((flags & UpdatePaused) != 0)
                return new(UpdateKind.Paused, "Steam のダウンロード画面から再開できます。");
            if (active)
            {
                var total = Number("BytesToDownload");
                var stagedTotal = Number("BytesToStage");
                var percent = download > 0 && total > 0 ? (int)(100d * (total - download) / total)
                    : stage > 0 && stagedTotal > 0 ? (int)(100d * (stagedTotal - stage) / stagedTotal) : (int?)null;
                return new(UpdateKind.Updating, download > 0 ? "Steam でダウンロード中です。" : "Steam で更新を適用中です。", percent);
            }
            return new(UpdateKind.Required, "Steam のローカル情報に更新が記録されています。");
        }

        if ((flags & FullyInstalled) != 0 && (flags & Uninstalled) == 0)
        {
            var name = info.Text("installdir");
            if (!string.IsNullOrWhiteSpace(name) && Directory.Exists(Path.Combine(folder, "steamapps", "common", name)))
                return new(UpdateKind.Ready, "Steam のローカル情報ではインストール済みです。");
            return new(UpdateKind.Unknown, "Steam に登録されたインストール先が見つかりません。");
        }
        return (flags & Uninstalled) != 0
            ? new(UpdateKind.NotInstalled, "Steam からインストールできます。")
            : new(UpdateKind.Unknown, "Steam の状態を判定できません。");
    }

    private static long? GetFreeSpace(string path)
    {
        try { return new DriveInfo(Path.GetPathRoot(path)!).AvailableFreeSpace; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }

    private static string FormatSize(long bytes) => bytes >= 1L << 30
        ? $"{bytes / (double)(1L << 30):0.0} GiB" : $"{bytes / (double)(1L << 20):0.0} MiB";
}
