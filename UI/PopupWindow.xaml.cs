using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using QuickUpload.Models;
using QuickUpload.Services;

namespace QuickUpload.UI;

public enum PopupAction
{
    None,
    FileSelected,
    BrowseFullFolder,
    Cancelled,
    Dismissed
}

public partial class PopupWindow : Window
{
    private readonly AppSettings _settings;
    private readonly RecentFilesService _recentService;
    private readonly bool _isPreviewMode;
    private List<RecentFileItem> _allItems = new();
    private List<RecentFileItem> _filteredItems = new();
    private bool _imagesOnly = false;
    private bool _actionHandled = false;
    private DateTime _shownAtUtc;

    public PopupAction ResultAction { get; private set; } = PopupAction.None;
    public string? SelectedFilePath { get; private set; }

    public System.Windows.Media.Brush AccentBrush { get; }
    public System.Windows.Media.Brush WindowBgBrush { get; }
    public System.Windows.Media.Brush HeaderBorderBrush { get; }
    public System.Windows.Media.Brush FooterBgBrush { get; }
    public System.Windows.Media.Brush CardBgBrush { get; }
    public System.Windows.Media.Brush CardHoverBgBrush { get; }
    public System.Windows.Media.Brush CardBorderBrush { get; }
    public System.Windows.Media.Brush PreviewBgBrush { get; }
    public System.Windows.Media.Brush SurfaceBgBrush { get; }
    public System.Windows.Media.Brush TextPrimaryBrush { get; }
    public System.Windows.Media.Brush TextSecondaryBrush { get; }
    public System.Windows.Media.Brush TextMutedBrush { get; }

    public Visibility ShowShortcutsVis => _settings.ShowShortcuts ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ShowMetadataVis => _settings.ShowMetadata ? Visibility.Visible : Visibility.Collapsed;

    public event EventHandler? SettingsRequested;

    public PopupWindow(AppSettings settings, RecentFilesService recentService, string targetAppName, bool isPreviewMode = false)
    {
        _settings = settings;
        _recentService = recentService;
        _isPreviewMode = isPreviewMode;

        var p = ThemePalette.ForTheme(_settings.Theme);
        AccentBrush = ParseBrush(_settings.AccentColor, "#7C5CFF");
        WindowBgBrush = ParseBrush(p.WindowBg, "#F711141E");
        HeaderBorderBrush = ParseBrush(p.HeaderBorder, "#1E2434");
        FooterBgBrush = ParseBrush(p.FooterBg, "#0D1018");
        CardBgBrush = ParseBrush(p.CardBg, "#181C2A");
        CardHoverBgBrush = ParseBrush(p.CardHoverBg, "#21273A");
        CardBorderBrush = ParseBrush(p.CardBorder, "#252C40");
        PreviewBgBrush = ParseBrush(p.PreviewBg, "#0F121B");
        SurfaceBgBrush = ParseBrush(p.SurfaceBg, "#1A1F2E");
        TextPrimaryBrush = ParseBrush(p.TextPrimary, "#F8FAFC");
        TextSecondaryBrush = ParseBrush(p.TextSecondary, "#94A3B8");
        TextMutedBrush = ParseBrush(p.TextMuted, "#64748B");

        InitializeComponent();
        DataContext = this;

        Width = _settings.Columns switch
        {
            2 => 410,
            4 => 720,
            _ => 580
        };

        MainBorder.Opacity = _settings.WindowOpacity;
        SearchBarContainer.Visibility = _settings.ShowSearchBar ? Visibility.Visible : Visibility.Collapsed;

        TargetAppText.Text = isPreviewMode ? "Preview Mode" : $"to {targetAppName}";
        if (isPreviewMode)
        {
            BrowseBtn.Content = "Open Folder";
        }

        LoadItems();
        PositionWindow();
        _shownAtUtc = DateTime.UtcNow;
        SoundService.PlayPopupOpen(_settings);
    }

    private void CardsGrid_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is UniformGrid grid)
        {
            grid.Columns = _settings.Columns;
        }
    }

    private void LoadItems()
    {
        _allItems = _recentService.GetRecentFiles(_settings, _imagesOnly);
        ApplySearchFilter();
    }

    private void ApplySearchFilter()
    {
        string query = SearchBox.Text.Trim();
        _filteredItems = string.IsNullOrEmpty(query)
            ? _allItems.ToList()
            : _allItems.Where(x => x.FileName.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        FilesItemsControl.ItemsSource = _filteredItems;
        EmptyStateText.Visibility = _filteredItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateMultiSelectButton();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        SearchPlaceholder.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        ApplySearchFilter();
    }

    private void PositionWindow()
    {
        NativeMethods.GetCursorPos(out var pt);
        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(pt.X, pt.Y));
        var workArea = screen.WorkingArea;

        double dpiScale = 1.0;
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget != null)
        {
            dpiScale = source.CompositionTarget.TransformToDevice.M11;
        }
        else
        {
            using var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero);
            dpiScale = g.DpiX / 96.0;
        }

        double workLeft = workArea.Left / dpiScale;
        double workTop = workArea.Top / dpiScale;
        double workRight = workArea.Right / dpiScale;
        double workBottom = workArea.Bottom / dpiScale;

        double w = Width;
        double h = 440;

        if (string.Equals(_settings.PopupPosition, "Center", StringComparison.OrdinalIgnoreCase))
        {
            Left = workLeft + (workRight - workLeft - w) / 2;
            Top = workTop + (workBottom - workTop - h) / 2;
            return;
        }

        double cursorX = pt.X / dpiScale;
        double cursorY = pt.Y / dpiScale;

        double left = cursorX - (w / 2);
        double top = cursorY - 40;

        if (left < workLeft + 12) left = workLeft + 12;
        if (left + w > workRight - 12) left = workRight - w - 12;
        if (top < workTop + 12) top = workTop + 12;
        if (top + h > workBottom - 12) top = workBottom - h - 12;

        Left = left;
        Top = top;
    }

    private static System.Windows.Media.Brush ParseBrush(string hex, string fallbackHex)
    {
        try
        {
            return (System.Windows.Media.Brush)new BrushConverter().ConvertFromString(hex)!;
        }
        catch
        {
            return (System.Windows.Media.Brush)new BrushConverter().ConvertFromString(fallbackHex)!;
        }
    }

    private void SelectSingleItem(RecentFileItem item)
    {
        if (_actionHandled) return;
        _actionHandled = true;
        SoundService.PlayClick(_settings);

        try
        {
            SelectedFilePath = item.IsClipboard
                ? RecentFilesService.SaveClipboardImageToTemp()
                : item.FilePath;

            ResultAction = PopupAction.FileSelected;
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Could not prepare file: {ex.Message}", "QuickUpload", MessageBoxButton.OK, MessageBoxImage.Warning);
            ResultAction = PopupAction.Cancelled;
        }

        Close();
    }

    private void UploadSelected_Click(object sender, RoutedEventArgs e)
    {
        if (_actionHandled) return;
        var selected = _allItems.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0) return;

        _actionHandled = true;
        SoundService.PlayClick(_settings);

        try
        {
            var paths = new List<string>();
            foreach (var item in selected)
            {
                paths.Add(item.IsClipboard ? RecentFilesService.SaveClipboardImageToTemp() : item.FilePath);
            }

            SelectedFilePath = paths.Count == 1
                ? paths[0]
                : string.Join(" ", paths.Select(p => $"\"{p}\""));

            ResultAction = PopupAction.FileSelected;
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Could not prepare files: {ex.Message}", "QuickUpload", MessageBoxButton.OK, MessageBoxImage.Warning);
            ResultAction = PopupAction.Cancelled;
        }

        Close();
    }

    private void UpdateMultiSelectButton()
    {
        int count = _allItems.Count(x => x.IsSelected);
        if (count > 0)
        {
            UploadSelectedBtn.Content = count == 1 ? "Upload 1 File" : $"Upload {count} Files";
            UploadSelectedBtn.Visibility = Visibility.Visible;
        }
        else
        {
            UploadSelectedBtn.Visibility = Visibility.Collapsed;
        }
    }

    private void FileCard_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        SoundService.PlayHover(_settings);
    }

    private void FileCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is RecentFileItem item)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                SoundService.PlayClick(_settings);
                item.IsSelected = !item.IsSelected;
                UpdateMultiSelectButton();
                return;
            }

            SelectSingleItem(item);
        }
    }

    private void ContextCopy_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.MenuItem mi && mi.Tag is RecentFileItem item)
        {
            try
            {
                SoundService.PlayClick(_settings);
                string path = item.IsClipboard ? RecentFilesService.SaveClipboardImageToTemp() : item.FilePath;
                var list = new System.Collections.Specialized.StringCollection { path };
                System.Windows.Clipboard.SetFileDropList(list);
            }
            catch { }
        }
    }

    private void ContextOpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.MenuItem mi && mi.Tag is RecentFileItem item && !item.IsClipboard)
        {
            var dir = Path.GetDirectoryName(item.FilePath);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                SoundService.PlayClick(_settings);
                Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true });
            }
        }
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        if (_actionHandled) return;
        _actionHandled = true;
        SoundService.PlayClick(_settings);
        ResultAction = PopupAction.BrowseFullFolder;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (_actionHandled) return;
        _actionHandled = true;
        ResultAction = PopupAction.Cancelled;
        Close();
    }

    private void FilterAll_Click(object sender, RoutedEventArgs e)
    {
        SoundService.PlayClick(_settings);
        _imagesOnly = false;
        FilterAllBtn.Background = AccentBrush;
        FilterAllBtn.Foreground = System.Windows.Media.Brushes.White;
        FilterImagesBtn.Background = SurfaceBgBrush;
        FilterImagesBtn.Foreground = TextSecondaryBrush;
        LoadItems();
    }

    private void FilterImages_Click(object sender, RoutedEventArgs e)
    {
        SoundService.PlayClick(_settings);
        _imagesOnly = true;
        FilterImagesBtn.Background = AccentBrush;
        FilterImagesBtn.Foreground = System.Windows.Media.Brushes.White;
        FilterAllBtn.Background = SurfaceBgBrush;
        FilterAllBtn.Foreground = TextSecondaryBrush;
        LoadItems();
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        SoundService.PlayClick(_settings);
        if (!_actionHandled)
        {
            _actionHandled = true;
            ResultAction = PopupAction.Dismissed;
            SettingsRequested?.Invoke(this, EventArgs.Empty);
            Close();
            return;
        }

        SettingsRequested?.Invoke(this, EventArgs.Empty);
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Cancel_Click(sender, e);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.OemQuestion && !SearchBox.IsFocused)
        {
            SearchBox.Focus();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            if (_allItems.Any(x => x.IsSelected))
            {
                UploadSelected_Click(sender, e);
                e.Handled = true;
                return;
            }
            if (_filteredItems.Count > 0 && SearchBox.IsFocused)
            {
                SelectSingleItem(_filteredItems[0]);
                e.Handled = true;
                return;
            }
        }

        if (SearchBox.IsFocused)
            return;

        if (e.Key == Key.B)
        {
            Browse_Click(sender, e);
            e.Handled = true;
            return;
        }

        int index = e.Key switch
        {
            Key.D1 or Key.NumPad1 => 0,
            Key.D2 or Key.NumPad2 => 1,
            Key.D3 or Key.NumPad3 => 2,
            Key.D4 or Key.NumPad4 => 3,
            Key.D5 or Key.NumPad5 => 4,
            Key.D6 or Key.NumPad6 => 5,
            Key.D7 or Key.NumPad7 => 6,
            Key.D8 or Key.NumPad8 => 7,
            Key.D9 or Key.NumPad9 => 8,
            _ => -1
        };

        if (index >= 0 && index < _filteredItems.Count)
        {
            SelectSingleItem(_filteredItems[index]);
            e.Handled = true;
        }
    }

    private void Window_Deactivated(object sender, EventArgs e)
    {
        if ((DateTime.UtcNow - _shownAtUtc).TotalMilliseconds < 300)
            return;

        if (!_actionHandled)
        {
            _actionHandled = true;
            // Losing focus is not a cancel: the app's own dialog is handed back, so a
            // stray click never kills the upload the user already started.
            ResultAction = PopupAction.Dismissed;
            Close();
        }
    }
}
