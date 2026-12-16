using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using QuickUpload.Models;
using QuickUpload.Services;

namespace QuickUpload.UI;

public partial class SettingsWindow : Window, INotifyPropertyChanged
{
    private readonly AppSettings _settings;
    private string _selectedTheme;
    private string _selectedAccentColor;
    private int _selectedColumns;
    private int _selectedMaxItems;
    private string _selectedPosition;

    public System.Windows.Media.Brush AccentBrush { get; private set; } = null!;
    public System.Windows.Media.Brush WindowBgBrush { get; private set; } = null!;
    public System.Windows.Media.Brush HeaderBorderBrush { get; private set; } = null!;
    public System.Windows.Media.Brush FooterBgBrush { get; private set; } = null!;
    public System.Windows.Media.Brush CardBgBrush { get; private set; } = null!;
    public System.Windows.Media.Brush CardBorderBrush { get; private set; } = null!;
    public System.Windows.Media.Brush SurfaceBgBrush { get; private set; } = null!;
    public System.Windows.Media.Brush TextPrimaryBrush { get; private set; } = null!;
    public System.Windows.Media.Brush TextSecondaryBrush { get; private set; } = null!;
    public System.Windows.Media.Brush TextMutedBrush { get; private set; } = null!;

    public event PropertyChangedEventHandler? PropertyChanged;

    public SettingsWindow(AppSettings settings)
    {
        _settings = settings;
        _selectedTheme = settings.Theme;
        _selectedAccentColor = settings.AccentColor;
        _selectedColumns = settings.Columns;
        _selectedMaxItems = settings.MaxItems;
        _selectedPosition = settings.PopupPosition;

        ApplyThemeBrushes();
        InitializeComponent();
        DataContext = this;

        foreach (var folder in _settings.WatchedFolders)
        {
            FoldersListBox.Items.Add(folder);
        }

        SubfoldersCheckBox.IsChecked = _settings.IncludeSubfolders;
        OpacitySlider.Value = _settings.WindowOpacity;
        SearchBarCheckBox.IsChecked = _settings.ShowSearchBar;
        MetadataCheckBox.IsChecked = _settings.ShowMetadata;
        ShortcutsCheckBox.IsChecked = _settings.ShowShortcuts;

        EnableSoundsCheckBox.IsChecked = _settings.EnableSounds;
        HoverSoundCheckBox.IsChecked = _settings.HoverSound;
        ClickSoundCheckBox.IsChecked = _settings.ClickSound;
        VolumeSlider.Value = _settings.SoundVolume;

        ClipboardCheckBox.IsChecked = _settings.IncludeClipboardImage;
        StartupCheckBox.IsChecked = _settings.StartWithWindows;

        SelectTab("Folders");
        RefreshAllPills();
    }

    private void ApplyThemeBrushes()
    {
        var p = ThemePalette.ForTheme(_selectedTheme);
        AccentBrush = ParseBrush(_selectedAccentColor, "#7C5CFF");
        WindowBgBrush = ParseBrush(p.WindowBg, "#F711141E");
        HeaderBorderBrush = ParseBrush(p.HeaderBorder, "#1E2434");
        FooterBgBrush = ParseBrush(p.FooterBg, "#0D1018");
        CardBgBrush = ParseBrush(p.CardBg, "#181C2A");
        CardBorderBrush = ParseBrush(p.CardBorder, "#252C40");
        SurfaceBgBrush = ParseBrush(p.SurfaceBg, "#1A1F2E");
        TextPrimaryBrush = ParseBrush(p.TextPrimary, "#F8FAFC");
        TextSecondaryBrush = ParseBrush(p.TextSecondary, "#94A3B8");
        TextMutedBrush = ParseBrush(p.TextMuted, "#64748B");

        OnPropertyChanged(string.Empty);
    }

    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void TabFolders_Click(object sender, RoutedEventArgs e) => SelectTab("Folders");
    private void TabAppearance_Click(object sender, RoutedEventArgs e) => SelectTab("Appearance");
    private void TabSounds_Click(object sender, RoutedEventArgs e) => SelectTab("Sounds");

    private void SelectTab(string tab)
    {
        FoldersPanel.Visibility = tab == "Folders" ? Visibility.Visible : Visibility.Collapsed;
        AppearancePanel.Visibility = tab == "Appearance" ? Visibility.Visible : Visibility.Collapsed;
        SoundsPanel.Visibility = tab == "Sounds" ? Visibility.Visible : Visibility.Collapsed;

        StyleTab(TabFoldersBtn, tab == "Folders");
        StyleTab(TabAppearanceBtn, tab == "Appearance");
        StyleTab(TabSoundsBtn, tab == "Sounds");
    }

    private void StyleTab(System.Windows.Controls.Button btn, bool active)
    {
        btn.Background = active ? AccentBrush : CardBgBrush;
        btn.Foreground = active ? System.Windows.Media.Brushes.White : TextSecondaryBrush;
        btn.BorderBrush = active ? AccentBrush : CardBorderBrush;
    }

    private void RefreshAllPills()
    {
        ApplyThemeBrushes();

        foreach (var child in ColorSwatchesPanel.Children)
        {
            if (child is System.Windows.Controls.Button btn && btn.Tag is string hex)
            {
                btn.BorderThickness = string.Equals(hex, _selectedAccentColor, StringComparison.OrdinalIgnoreCase)
                    ? new Thickness(2.5)
                    : new Thickness(0);
            }
        }

        UpdatePillGroup(ThemePanel, _selectedTheme);
        UpdatePillGroup(ColumnsPanel, _selectedColumns.ToString());
        UpdatePillGroup(MaxItemsPanel, _selectedMaxItems.ToString());
        UpdatePillGroup(PositionPanel, _selectedPosition);

        if (FoldersPanel.Visibility == Visibility.Visible) SelectTab("Folders");
        else if (AppearancePanel.Visibility == Visibility.Visible) SelectTab("Appearance");
        else SelectTab("Sounds");
    }

    private void UpdatePillGroup(System.Windows.Controls.Panel panel, string activeTag)
    {
        foreach (var child in panel.Children)
        {
            if (child is System.Windows.Controls.Button btn && btn.Tag is string tag)
            {
                bool active = string.Equals(tag, activeTag, StringComparison.OrdinalIgnoreCase);
                btn.Background = active ? AccentBrush : CardBgBrush;
                btn.Foreground = active ? System.Windows.Media.Brushes.White : TextSecondaryBrush;
                btn.BorderBrush = active ? AccentBrush : CardBorderBrush;
            }
        }
    }

    private void ThemeBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string theme)
        {
            _selectedTheme = theme;
            RefreshAllPills();
        }
    }

    private void ColorSwatch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string hex)
        {
            _selectedAccentColor = hex;
            RefreshAllPills();
        }
    }

    private void ColumnsBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && int.TryParse(btn.Tag?.ToString(), out int cols))
        {
            _selectedColumns = cols;
            RefreshAllPills();
        }
    }

    private void MaxItemsBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && int.TryParse(btn.Tag?.ToString(), out int max))
        {
            _selectedMaxItems = max;
            RefreshAllPills();
        }
    }

    private void PositionBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string pos)
        {
            _selectedPosition = pos;
            RefreshAllPills();
        }
    }

    private void TestSound_Click(object sender, RoutedEventArgs e)
    {
        var temp = new AppSettings
        {
            EnableSounds = EnableSoundsCheckBox.IsChecked == true,
            ClickSound = true,
            SoundVolume = VolumeSlider.Value
        };
        SoundService.PlayClick(temp);
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select a folder to watch for recent uploads",
            UseDescriptionForTitle = true
        };

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            AddFolderIfMissing(dialog.SelectedPath);
        }
    }

    private void QuickAddScreenshots_Click(object sender, RoutedEventArgs e)
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
        if (Directory.Exists(path)) AddFolderIfMissing(path);
    }

    private void QuickAddDownloads_Click(object sender, RoutedEventArgs e)
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (Directory.Exists(path)) AddFolderIfMissing(path);
    }

    private void AddFolderIfMissing(string path)
    {
        bool exists = FoldersListBox.Items.Cast<string>()
            .Any(x => string.Equals(x, path, StringComparison.OrdinalIgnoreCase));

        if (!exists)
        {
            FoldersListBox.Items.Add(path);
        }
    }

    private void RemoveFolder_Click(object sender, RoutedEventArgs e)
    {
        if (FoldersListBox.SelectedItem != null)
        {
            FoldersListBox.Items.Remove(FoldersListBox.SelectedItem);
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _settings.WatchedFolders = FoldersListBox.Items.Cast<string>().ToList();
        _settings.IncludeSubfolders = SubfoldersCheckBox.IsChecked == true;
        _settings.Theme = _selectedTheme;
        _settings.AccentColor = _selectedAccentColor;
        _settings.Columns = _selectedColumns;
        _settings.MaxItems = _selectedMaxItems;
        _settings.PopupPosition = _selectedPosition;
        _settings.WindowOpacity = OpacitySlider.Value;
        _settings.ShowSearchBar = SearchBarCheckBox.IsChecked == true;
        _settings.ShowMetadata = MetadataCheckBox.IsChecked == true;
        _settings.ShowShortcuts = ShortcutsCheckBox.IsChecked == true;
        _settings.EnableSounds = EnableSoundsCheckBox.IsChecked == true;
        _settings.HoverSound = HoverSoundCheckBox.IsChecked == true;
        _settings.ClickSound = ClickSoundCheckBox.IsChecked == true;
        _settings.SoundVolume = VolumeSlider.Value;
        _settings.IncludeClipboardImage = ClipboardCheckBox.IsChecked == true;
        _settings.StartWithWindows = StartupCheckBox.IsChecked == true;

        _settings.Save();
        _settings.ApplyStartupRegistry();
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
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
}
