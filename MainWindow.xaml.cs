using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using LaunchDeck.Models;
using LaunchDeck.Services;
using LaunchDeck.ViewModels;

namespace LaunchDeck;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer updateTimer = new() { Interval = TimeSpan.FromSeconds(15) };

    public MainWindow()
    {
        InitializeComponent();
        var path = LibraryStateStore.DefaultPath;
        var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        DataContext = new LibraryViewModel(new ShortcutLibrary(desktopPath), new LibraryStateStore(path));
        updateTimer.Tick += async (_, _) =>
        {
            if (WindowState != WindowState.Minimized) await Model.RefreshUpdatesAsync();
        };
        Closed += (_, _) => updateTimer.Stop();
    }

    private LibraryViewModel Model => (LibraryViewModel)DataContext;

    private void WindowLoaded(object sender, RoutedEventArgs e)
    {
        SearchBox.Focus();
        updateTimer.Start();
    }
    private void MinimizeClick(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);
    private void MaximizeClick(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }
    private void CloseClick(object sender, RoutedEventArgs e) => Close();

    private void FilterChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is LibraryViewModel viewModel && sender is RadioButton { Tag: string tag })
            viewModel.Filter = Enum.Parse<LibraryFilter>(tag);
    }

    private void SortClick(object sender, RoutedEventArgs e) => Model.ToggleSort();
    private void RefreshClick(object sender, RoutedEventArgs e) => Model.Refresh();
    private void LaunchClick(object sender, RoutedEventArgs e) => Model.Launch();
    private void FavoriteClick(object sender, RoutedEventArgs e) => Model.ToggleFavorite();
    private void DownloadsClick(object sender, RoutedEventArgs e) => Model.OpenDownloads();

    private void PickGameClick(object sender, RoutedEventArgs e)
    {
        Model.PickGame();
        if (Model.Filter != LibraryFilter.Games || Model.Selected is not { } row) return;
        GamesNav.IsChecked = true;
        EntryList.ScrollIntoView(row);
    }

    private void AddCaptureFolderClick(object sender, RoutedEventArgs e) => AddCaptureFolder();

    private void AddCaptureFolder()
    {
        var dialog = new OpenFolderDialog { Title = "このゲームのスクショ・録画フォルダーを選ぶ" };
        if (dialog.ShowDialog(this) == true) Model.AddCaptureFolder(dialog.FolderName);
    }

    private void OpenGalleryClick(object sender, RoutedEventArgs e)
    {
        if (Model.Selected is not { IsGame: true } row) return;
        var gallery = new Views.CaptureGallery(row.Title, Model.OpenCapture) { Owner = this };
        var scan = Model.ReadGalleryAsync(row);
        gallery.Loaded += async (_, _) => gallery.ShowItems(await scan);
        gallery.ShowDialog();
    }

    private void ListDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(EntryList, source) is ListBoxItem)
            Model.Launch();
    }

    private void WindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
        }
        else if (e.Key == Key.Escape && SearchBox.IsKeyboardFocusWithin && Model.Search.Length > 0)
            SearchBox.Clear();
        else if (e.Key == Key.F5)
            Model.Refresh();
        else if (e.Key == Key.Enter && (SearchBox.IsKeyboardFocusWithin || EntryList.IsKeyboardFocusWithin))
            Model.Launch();
        else
            return;
        e.Handled = true;
    }

    private void OpenAddMenu(object sender, RoutedEventArgs e) => OpenMenu((FrameworkElement)sender,
        ("ゲームを追加", () => AddEntries(EntryKind.Game)),
        ("ランチャーを追加", () => AddEntries(EntryKind.Launcher)));

    private void OpenFolderMenu(object sender, RoutedEventArgs e) => OpenMenu((FrameworkElement)sender,
        ("ゲーム フォルダー", () => Model.OpenLibraryFolder(EntryKind.Game)),
        ("ランチャー フォルダー", () => Model.OpenLibraryFolder(EntryKind.Launcher)));

    private void EntryMenuClick(object sender, RoutedEventArgs e)
    {
        if (Model.Selected is not { } row) return;
        var actions = new List<(string Title, Action Execute)>
        {
            (row.VisibilityLabel, Model.ToggleHidden),
            ("元のフォルダーを開く", Model.ShowItemFolder)
        };
        if (Model.CanUnregister(row.Entry.Path)) actions.Add(("アプリでの登録を解除", Model.Unregister));
        if (row.IsGame)
        {
            actions.Add(("キャプチャーフォルダーを追加", AddCaptureFolder));
            foreach (var folder in row.Settings.CaptureFolders ?? [])
                actions.Add(($"キャプチャー登録を解除: {folder}", () => Model.RemoveCaptureFolder(folder)));
        }
        OpenMenu((FrameworkElement)sender, actions.ToArray());
    }

    private void AddEntries(EntryKind kind)
    {
        var dialog = new OpenFileDialog
        {
            Title = kind == EntryKind.Game ? "ゲームを追加" : "ランチャーを追加",
            Filter = "ショートカットとアプリ (*.lnk;*.url;*.exe)|*.lnk;*.url;*.exe",
            Multiselect = true,
            CheckFileExists = true,
            DereferenceLinks = false
        };
        if (dialog.ShowDialog(this) != true) return;
        Model.Add(dialog.FileNames, kind);
        (Model.Filter == LibraryFilter.Games ? GamesNav : LaunchersNav).IsChecked = true;
    }

    private static void OpenMenu(FrameworkElement anchor, params (string Title, Action Execute)[] actions)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            Background = (System.Windows.Media.Brush)anchor.FindResource("Panel"),
            Foreground = (System.Windows.Media.Brush)anchor.FindResource("Text"),
            BorderBrush = (System.Windows.Media.Brush)anchor.FindResource("Line")
        };
        foreach (var (title, execute) in actions)
        {
            var item = new MenuItem { Header = title, Padding = new Thickness(10, 7, 10, 7) };
            item.Click += (_, _) => execute();
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }
}
