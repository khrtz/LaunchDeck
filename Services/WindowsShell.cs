using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LaunchDeck.Models;

namespace LaunchDeck.Services;

public static class WindowsShell
{
    public static void OpenSteamDownloads()
    {
        using var process = Process.Start(new ProcessStartInfo("steam://open/downloads") { UseShellExecute = true });
    }

    public static void Open(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
            throw new FileNotFoundException("起動先のファイルまたはフォルダーが見つかりません。", path);
        using var process = Process.Start(new ProcessStartInfo(path)
        {
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(path) ?? ""
        });
    }

    public static ImageSource? LoadIcon(LibraryEntry entry)
    {
        if (entry.IconPath is { } path && File.Exists(path))
        {
            if (Path.GetExtension(path).Equals(".ico", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    using var stream = File.OpenRead(path);
                    var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    var frame = decoder.Frames.OrderByDescending(frame => frame.PixelWidth).FirstOrDefault();
                    if (frame != null)
                    {
                        frame.Freeze();
                        return frame;
                    }
                }
                catch (Exception e) when (e is IOException or NotSupportedException or ArgumentException or FileFormatException) { }
            }
            SHDefExtractIcon(path, entry.IconIndex, 0, out var handle, IntPtr.Zero, 96);
            if (handle != IntPtr.Zero)
                return ReadIcon(handle);
        }

        // An Internet Shortcut's default shell icon represents the file type, not the game.
        if (Path.GetExtension(entry.Path).Equals(".url", StringComparison.OrdinalIgnoreCase))
            return null;

        var info = new ShellFileInfo();
        if (SHGetFileInfo(entry.Path, 0, ref info, (uint)Marshal.SizeOf<ShellFileInfo>(), 0x00000100) != IntPtr.Zero &&
            info.Icon != IntPtr.Zero)
            return ReadIcon(info.Icon);
        return null;
    }

    private static BitmapSource ReadIcon(IntPtr handle)
    {
        try
        {
            var result = Imaging.CreateBitmapSourceFromHIcon(handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            result.Freeze();
            return result;
        }
        finally { DestroyIcon(handle); }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileInfo
    {
        public IntPtr Icon;
        public int IconIndex;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
    }

    [DllImport("shell32.dll", EntryPoint = "SHGetFileInfoW", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string path, uint attributes, ref ShellFileInfo info, uint size, uint flags);

    [DllImport("shell32.dll", EntryPoint = "SHDefExtractIconW", CharSet = CharSet.Unicode)]
    private static extern int SHDefExtractIcon(string path, int index, uint flags, out IntPtr large, IntPtr small, uint size);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);
}
