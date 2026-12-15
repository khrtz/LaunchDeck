using System.IO;
using System.Windows.Media.Imaging;
using LaunchDeck.Models;

namespace LaunchDeck.Services;

public sealed class CaptureLibrary(SteamIntegration steam)
{
    public IReadOnlyList<Capture> Read(LibraryEntry entry, IReadOnlyList<string> registeredFolders, int limit)
    {
        var autoFolders = entry.SteamAppId is { } id ? steam.CaptureFolders(id) : [];
        var paths = new Dictionary<string, Capture>(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in autoFolders.Concat(registeredFolders).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                foreach (var file in new DirectoryInfo(folder).EnumerateFiles())
                {
                    var extension = file.Extension.ToLowerInvariant();
                    bool video = extension is ".mp4" or ".mkv" or ".mov" or ".webm" or ".avi";
                    if (!video && extension is not (".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif")) continue;
                    paths.TryAdd(file.FullName, new(file.FullName, file.LastWriteTimeUtc.ToLocalTime(), video));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
        return paths.Values.OrderByDescending(item => item.CapturedAt)
            .ThenBy(item => item.Path, StringComparer.OrdinalIgnoreCase).Take(limit).ToArray();
    }

    public static BitmapSource? Thumbnail(Capture capture, int decodeWidth)
    {
        if (capture.IsVideo) return null;
        try
        {
            using var file = new FileStream(capture.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = decodeWidth;
            bitmap.StreamSource = file;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or FileFormatException) { return null; }
    }
}
