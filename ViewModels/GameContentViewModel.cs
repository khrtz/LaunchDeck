using System.IO;
using System.Windows.Media.Imaging;
using LaunchDeck.Models;
using LaunchDeck.Services;

namespace LaunchDeck.ViewModels;

public sealed record CaptureTile(Capture Capture, BitmapSource? Preview)
{
    public string Title => Path.GetFileName(Capture.Path);
    public string Date => Capture.CapturedAt.ToString("yyyy/MM/dd  HH:mm");
    public string Format => Capture.IsVideo ? "録画 ▶" : "スクリーンショット";
}

public sealed class GameContentViewModel(SteamIntegration steam)
{
    private readonly CaptureLibrary captures = new(steam);
    public IReadOnlyDictionary<uint, GameUpdate> Updates { get; private set; } = new Dictionary<uint, GameUpdate>();

    public Task<IReadOnlyDictionary<uint, GameUpdate>> ReadUpdatesAsync(IReadOnlyList<uint> appIds) =>
        Task.Run(() => steam.ReadUpdates(appIds));

    public bool ApplyUpdates(IReadOnlyDictionary<uint, GameUpdate> updates)
    {
        bool changed = updates.Count != Updates.Count ||
            updates.Any(pair => !Updates.TryGetValue(pair.Key, out var old) || old != pair.Value);
        if (changed) Updates = updates;
        return changed;
    }

    public Task<IReadOnlyList<CaptureTile>> ReadGalleryAsync(LibraryEntry entry, IReadOnlyList<string> folders) => Task.Run<IReadOnlyList<CaptureTile>>(() =>
        captures.Read(entry, folders, 120).Select(capture => new CaptureTile(capture, CaptureLibrary.Thumbnail(capture, 256))).ToArray());
}
