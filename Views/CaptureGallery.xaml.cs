using System.Windows;
using System.Windows.Controls;
using LaunchDeck.ViewModels;

namespace LaunchDeck.Views;

public partial class CaptureGallery : Window
{
    private readonly Action<CaptureTile> open;

    public CaptureGallery(string title, Action<CaptureTile> open)
    {
        InitializeComponent();
        GameTitle.Text = title;
        this.open = open;
    }

    public void ShowItems(IReadOnlyList<CaptureTile> items)
    {
        GalleryItems.ItemsSource = items;
        GallerySummary.Text = items.Count == 0
            ? "キャプチャーがありません。ゲームの詳細にある ＋ から保存先を追加できます。"
            : items.Count == 120 ? "新しい順に最大120件を表示しています" : $"{items.Count} 件";
    }

    private void OpenItem(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: CaptureTile tile }) open(tile);
    }
}
