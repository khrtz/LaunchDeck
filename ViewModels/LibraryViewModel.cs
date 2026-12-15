using System.Text;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows.Media;
using LaunchDeck.Models;
using LaunchDeck.Services;

namespace LaunchDeck.ViewModels;

public enum LibraryFilter { Games, Launchers, Favorites, Recent, Hidden, Updates }

public sealed record LibraryRow(LibraryEntry Entry, EntrySettings Settings, ImageSource? Icon, GameUpdate Update)
{
    public string Title => Entry.Title;
    public string Platform => Entry.Platform;
    public bool IsFavorite => Settings.Favorite;
    public string Initials => Title.Length == 0 ? "?" : Title[..System.Globalization.StringInfo.GetNextTextElement(Title).Length].ToUpperInvariant();
    public string LastLaunch => Settings.LastLaunched?.ToLocalTime().ToString("yyyy/MM/dd  HH:mm") ?? "起動履歴なし";
    public string FavoriteLabel => IsFavorite ? "お気に入りから外す" : "お気に入りに追加";
    public string VisibilityLabel => Settings.Hidden ? "ライブラリに戻す" : "ライブラリから隠す";
    public bool IsGame => Entry.Kind == EntryKind.Game;
    public bool IsSteamGame => Entry.SteamAppId != null;
}

public sealed class LibraryViewModel : INotifyPropertyChanged
{
    private readonly ShortcutLibrary library;
    private readonly LibraryStateStore store;
    private readonly GameContentViewModel content;
    private readonly Dictionary<string, ImageSource?> icons = new(StringComparer.OrdinalIgnoreCase);
    private LibraryState state = new();
    private IReadOnlyList<LibraryEntry> entries = [];
    private bool canSave = true;
    private LibraryRow? selected;
    private LibraryFilter filter;
    private string search = "";
    private string status = "";
    private bool newestFirst;
    private int updateRequest;

    public LibraryViewModel(ShortcutLibrary library, LibraryStateStore store, SteamIntegration? steam = null)
    {
        this.library = library;
        this.store = store;
        content = new(steam ?? SteamIntegration.ForCurrentUser());
        try { state = store.Load(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            canSave = false;
            Status = "設定を読み込めませんでした。既存の設定ファイルを保持しています。";
        }
        Refresh(report: false);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public IReadOnlyList<LibraryRow> Rows { get; private set; } = [];
    public LibraryFilter Filter
    {
        get => filter;
        set { if (filter != value) { filter = value; Rebuild(); } }
    }

    public string Search
    {
        get => search;
        set { if (search != value) { search = value; Changed(); Rebuild(); } }
    }

    public LibraryRow? Selected
    {
        get => selected;
        set
        {
            if (selected == value) return;
            selected = value;
            Changed();
            Changed(nameof(HasSelection));
        }
    }

    public bool HasSelection => Selected != null;
    public bool IsEmpty => Rows.Count == 0;
    public string Heading => Filter switch
    {
        LibraryFilter.Launchers => "ランチャー",
        LibraryFilter.Favorites => "お気に入り",
        LibraryFilter.Recent => "最近の起動",
        LibraryFilter.Hidden => "非表示",
        LibraryFilter.Updates => "Steam の更新",
        _ => "ゲーム"
    };
    public string EmptyMessage => Search.Trim().Length > 0 ? "一致する項目が見つかりません"
        : Filter switch
        {
            LibraryFilter.Favorites => "☆ でゲームやランチャーを追加できます",
            LibraryFilter.Recent => "ここに起動履歴が表示されます",
            LibraryFilter.Hidden => "非表示の項目はありません",
            LibraryFilter.Updates => "Steam のゲームがライブラリにありません",
            _ => "右上の ＋ から項目を追加できます"
        };

    public string Summary => $"{Rows.Count} 件";
    public string SortLabel => Filter == LibraryFilter.Updates ? "状態順" : Filter == LibraryFilter.Recent || newestFirst ? "起動順" : "名前順";
    public string Status { get => status; private set { status = value; Changed(); } }

    public void ToggleSort()
    {
        if (Filter is LibraryFilter.Recent or LibraryFilter.Updates) return;
        newestFirst = !newestFirst;
        Rebuild();
    }

    public void Refresh(bool report = true)
    {
        try
        {
            entries = library.Read(state.Extras);
            icons.Clear();
            Rebuild();
            _ = RefreshUpdatesAsync();
            if (report) Status = $"ライブラリを更新しました（{entries.Count} 件）";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            Status = $"ライブラリを読み込めませんでした。{e.Message}";
        }
    }

    public void Add(IEnumerable<string> paths, EntryKind kind)
    {
        var added = new List<string>();
        foreach (var path in paths)
            if (ShortcutLibrary.IsSupported(path) && File.Exists(path) &&
                !entries.Any(entry => StringComparer.OrdinalIgnoreCase.Equals(entry.Path, path)) &&
                state.Extras.TryAdd(path, kind))
                added.Add(path);

        if (added.Count == 0) { Status = "追加できる新しい項目はありません。"; return; }
        if (!Save())
        {
            foreach (var path in added) state.Extras.Remove(path);
            return;
        }
        search = "";
        Changed(nameof(Search));
        filter = kind == EntryKind.Game ? LibraryFilter.Games : LibraryFilter.Launchers;
        Refresh(report: false);
        Selected = Rows.FirstOrDefault(row => row.Entry.Path == added[0]) ?? Selected;
        Status = $"{added.Count} 件追加しました";
    }

    public void ToggleFavorite() => UpdateSelected(settings => settings with { Favorite = !settings.Favorite });
    public void ToggleHidden() => UpdateSelected(settings => settings with { Hidden = !settings.Hidden });

    public async Task RefreshUpdatesAsync()
    {
        int request = ++updateRequest;
        var ids = entries.Where(entry => entry.SteamAppId.HasValue).Select(entry => entry.SteamAppId!.Value).Distinct().ToArray();
        var updates = await content.ReadUpdatesAsync(ids);
        if (request == updateRequest && content.ApplyUpdates(updates)) Rebuild();
    }

    public void PickGame()
    {
        var candidates = entries.Where(entry => entry.Kind == EntryKind.Game && !state.For(entry.Path).Hidden)
            .Where(entry => GetUpdate(entry).Kind is UpdateKind.Ready or UpdateKind.Unknown).ToArray();
        var ready = candidates.Where(entry => GetUpdate(entry).Kind == UpdateKind.Ready).ToArray();
        if (ready.Length > 0) candidates = ready;
        if (candidates.Length == 0) { Status = "今選べるゲームがありません。"; return; }
        var otherGames = candidates.Where(entry => entry.Path != Selected?.Entry.Path).ToArray();
        if (otherGames.Length > 0) candidates = otherGames;
        var pick = candidates[Random.Shared.Next(candidates.Length)];
        search = "";
        Changed(nameof(Search));
        filter = LibraryFilter.Games;
        Rebuild();
        Selected = Rows.First(row => row.Entry.Path == pick.Path);
        Status = $"今日の一本：{pick.Title}";
    }

    public void AddCaptureFolder(string path)
    {
        if (Selected is not { IsGame: true } row || !Directory.Exists(path)) return;
        var folders = row.Settings.CaptureFolders ?? [];
        if (folders.Contains(path, StringComparer.OrdinalIgnoreCase))
        {
            Status = "このフォルダーは登録済みです。";
            return;
        }
        UpdateSelected(settings => settings with { CaptureFolders = [.. folders, path] });
    }

    public void RemoveCaptureFolder(string path) => UpdateSelected(settings => settings with
    {
        CaptureFolders = (settings.CaptureFolders ?? []).Where(folder => !StringComparer.OrdinalIgnoreCase.Equals(folder, path)).ToArray()
    });

    public Task<IReadOnlyList<CaptureTile>> ReadGalleryAsync(LibraryRow row) =>
        content.ReadGalleryAsync(row.Entry, row.Settings.CaptureFolders ?? []);

    public void OpenCapture(CaptureTile tile) => OpenAction(() => WindowsShell.Open(tile.Capture.Path));

    public void OpenDownloads() => OpenAction(WindowsShell.OpenSteamDownloads);

    private void OpenAction(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception)
        {
            Status = $"開けませんでした。{e.Message}";
        }
    }

    private GameUpdate GetUpdate(LibraryEntry entry) =>
        entry.SteamAppId is { } id && content.Updates.TryGetValue(id, out var value) ? value : GameUpdate.Unknown;

    public bool CanUnregister(string path) => state.Extras.ContainsKey(path);

    public void Unregister()
    {
        if (Selected is not { } row || !state.Extras.Remove(row.Entry.Path, out var kind)) return;
        if (!Save())
        {
            state.Extras[row.Entry.Path] = kind;
            return;
        }
        Refresh(report: false);
        Status = $"{row.Title} の登録を解除しました";
    }

    public void Launch()
    {
        if (Selected is not { } item) return;
        try
        {
            WindowsShell.Open(item.Entry.Path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Status = $"起動できませんでした。 {e.Message}";
            return;
        }
        Status = $"{item.Title} の起動を Windows に渡しました";
        UpdateSelected(settings => settings with { LastLaunched = DateTimeOffset.UtcNow });
    }

    public void ShowItemFolder()
    {
        if (Selected is { } item) OpenFolder(Path.GetDirectoryName(item.Entry.Path)!);
    }

    public void OpenLibraryFolder(EntryKind kind)
    {
        var folder = kind == EntryKind.Game ? library.GamesPath : library.LaunchersPath;
        OpenAction(() =>
        {
            Directory.CreateDirectory(folder);
            WindowsShell.Open(folder);
        });
    }

    private void OpenFolder(string path)
    {
        try { WindowsShell.Open(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Status = $"フォルダーを開けませんでした。 {e.Message}";
        }
    }

    private void UpdateSelected(Func<EntrySettings, EntrySettings> update)
    {
        if (Selected is not { } item) return;
        var path = item.Entry.Path;
        var existed = state.Entries.TryGetValue(path, out var previous);
        state.Entries[path] = update(state.For(path));
        if (Save()) Rebuild();
        else if (existed) state.Entries[path] = previous!;
        else state.Entries.Remove(path);
    }

    private bool Save()
    {
        try
        {
            if (!canSave) throw new IOException("既存の設定ファイルを読み込めません。");
            store.Save(state);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Status = $"設定を保存できませんでした。 {e.Message}";
            return false;
        }
    }

    private void Rebuild()
    {
        var selectedPath = Selected?.Entry.Path;
        var query = search.Trim().Normalize(NormalizationForm.FormKC);
        var candidates = entries.Select(entry => (Entry: entry, Settings: state.For(entry.Path)))
            .Where(row => Filter == LibraryFilter.Hidden ? row.Settings.Hidden : !row.Settings.Hidden)
            .Where(row => Filter switch
            {
                LibraryFilter.Games => row.Entry.Kind == EntryKind.Game,
                LibraryFilter.Launchers => row.Entry.Kind == EntryKind.Launcher,
                LibraryFilter.Favorites => row.Settings.Favorite,
                LibraryFilter.Recent => row.Settings.LastLaunched != null,
                LibraryFilter.Updates => row.Entry.SteamAppId != null,
                _ => true
            })
            .Where(row => query.Length == 0 ||
                row.Entry.Title.Normalize(NormalizationForm.FormKC).Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                row.Entry.Platform.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                (Filter == LibraryFilter.Updates && GetUpdate(row.Entry).Label.Contains(query, StringComparison.OrdinalIgnoreCase)));

        var ordered = Filter switch
        {
            LibraryFilter.Updates => candidates.OrderBy(row => UpdateOrder(GetUpdate(row.Entry).Kind)).ThenBy(row => row.Entry.Title),
            LibraryFilter.Recent => candidates.OrderByDescending(row => row.Settings.LastLaunched).ThenBy(row => row.Entry.Title),
            _ when newestFirst => candidates.OrderByDescending(row => row.Settings.LastLaunched).ThenBy(row => row.Entry.Title),
            _ => candidates.OrderBy(row => row.Entry.Title).ThenBy(row => row.Entry.Platform)
        };
        Rows = ordered.Select(row =>
        {
            if (!icons.TryGetValue(row.Entry.Path, out var icon))
            {
                icon = WindowsShell.LoadIcon(row.Entry);
                icons[row.Entry.Path] = icon;
            }
            return new LibraryRow(row.Entry, row.Settings, icon, GetUpdate(row.Entry));
        }).ToArray();

        Changed(nameof(Rows));
        Selected = Rows.FirstOrDefault(row => row.Entry.Path == selectedPath) ?? Rows.FirstOrDefault();
        Changed(nameof(Filter));
        Changed(nameof(Heading));
        Changed(nameof(Summary));
        Changed(nameof(SortLabel));
        Changed(nameof(IsEmpty));
        Changed(nameof(EmptyMessage));
    }

    private static int UpdateOrder(UpdateKind kind) => kind switch
    {
        UpdateKind.LowSpace => 0, UpdateKind.Updating => 1, UpdateKind.Paused => 2, UpdateKind.Required => 3,
        UpdateKind.Ready => 4, UpdateKind.NotInstalled => 5, _ => 6
    };

    private void Changed([CallerMemberName] string? property = null) => PropertyChanged?.Invoke(this, new(property));
}
