using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace QuickUpload.Models;

public class ThemePalette
{
    public string WindowBg { get; init; } = "#F711141E";
    public string HeaderBorder { get; init; } = "#1E2434";
    public string FooterBg { get; init; } = "#0D1018";
    public string CardBg { get; init; } = "#181C2A";
    public string CardHoverBg { get; init; } = "#21273A";
    public string CardBorder { get; init; } = "#252C40";
    public string PreviewBg { get; init; } = "#0F121B";
    public string SurfaceBg { get; init; } = "#1A1F2E";
    public string TextPrimary { get; init; } = "#F8FAFC";
    public string TextSecondary { get; init; } = "#94A3B8";
    public string TextMuted { get; init; } = "#64748B";

    public static ThemePalette ForTheme(string themeName) => themeName switch
    {
        "Carbon" => new ThemePalette
        {
            WindowBg = "#F7141416",
            HeaderBorder = "#242428",
            FooterBg = "#0E0E10",
            CardBg = "#1C1C20",
            CardHoverBg = "#26262C",
            CardBorder = "#2E2E35",
            PreviewBg = "#101012",
            SurfaceBg = "#222227",
            TextPrimary = "#FAFAFA",
            TextSecondary = "#A1A1AA",
            TextMuted = "#71717A"
        },
        "Cyber" => new ThemePalette
        {
            WindowBg = "#F70D0B14",
            HeaderBorder = "#241C38",
            FooterBg = "#09070F",
            CardBg = "#171324",
            CardHoverBg = "#221C36",
            CardBorder = "#2F254A",
            PreviewBg = "#0B0912",
            SurfaceBg = "#1D1730",
            TextPrimary = "#F5F3FF",
            TextSecondary = "#A78BFA",
            TextMuted = "#7C6BA6"
        },
        "Light" => new ThemePalette
        {
            WindowBg = "#F7F8FAFC",
            HeaderBorder = "#E2E8F0",
            FooterBg = "#F1F5F9",
            CardBg = "#FFFFFF",
            CardHoverBg = "#F1F5F9",
            CardBorder = "#CBD5E1",
            PreviewBg = "#E2E8F0",
            SurfaceBg = "#E2E8F0",
            TextPrimary = "#0F172A",
            TextSecondary = "#475569",
            TextMuted = "#64748B"
        },
        _ => new ThemePalette() // Midnight
    };
}

public class AppSettings
{
    private const string RunRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppRunName = "QuickUpload";

    public List<string> WatchedFolders { get; set; } = new();
    public bool IncludeSubfolders { get; set; } = false;
    public int MaxItems { get; set; } = 6;
    public int Columns { get; set; } = 3;
    public string Theme { get; set; } = "Midnight"; // Midnight, Carbon, Cyber, Light
    public string AccentColor { get; set; } = "#7C5CFF";
    public string PopupPosition { get; set; } = "Cursor"; // Cursor, Center
    public double WindowOpacity { get; set; } = 0.96;
    public bool ShowSearchBar { get; set; } = true;
    public bool ShowShortcuts { get; set; } = true;
    public bool ShowMetadata { get; set; } = true;
    public bool IncludeClipboardImage { get; set; } = true;
    public bool EnableSounds { get; set; } = true;
    public bool HoverSound { get; set; } = true;
    public bool ClickSound { get; set; } = true;
    public double SoundVolume { get; set; } = 0.5;
    public bool IsEnabled { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;

    public static string SettingsDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuickUpload");

    public static string SettingsFilePath =>
        Path.Combine(SettingsDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                var json = File.ReadAllText(SettingsFilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                if (loaded != null)
                {
                    if (loaded.WatchedFolders == null || loaded.WatchedFolders.Count == 0)
                        loaded.WatchedFolders = GetDefaultFolders();
                    loaded.MaxItems = Math.Clamp(loaded.MaxItems, 3, 24);
                    loaded.Columns = Math.Clamp(loaded.Columns, 2, 4);
                    loaded.WindowOpacity = Math.Clamp(loaded.WindowOpacity, 0.75, 1.0);
                    loaded.SoundVolume = Math.Clamp(loaded.SoundVolume, 0.1, 1.0);
                    if (string.IsNullOrWhiteSpace(loaded.AccentColor))
                        loaded.AccentColor = "#7C5CFF";
                    if (string.IsNullOrWhiteSpace(loaded.PopupPosition))
                        loaded.PopupPosition = "Cursor";
                    if (string.IsNullOrWhiteSpace(loaded.Theme))
                        loaded.Theme = "Midnight";
                    return loaded;
                }
            }
        }
        catch
        {
        }

        var defaults = new AppSettings
        {
            WatchedFolders = GetDefaultFolders()
        };
        defaults.Save();
        return defaults;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsFilePath, json);
        }
        catch
        {
        }
    }

    public void ApplyStartupRegistry()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, writable: true);
            if (key == null) return;

            if (StartWithWindows)
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath))
                {
                    key.SetValue(AppRunName, $"\"{exePath}\"");
                }
            }
            else
            {
                key.DeleteValue(AppRunName, throwOnMissingValue: false);
            }
        }
        catch
        {
        }
    }

    public static List<string> GetDefaultFolders()
    {
        var folders = new List<string>();
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        var candidates = new[]
        {
            Path.Combine(pictures, "Screenshots"),
            Path.Combine(userProfile, "Downloads"),
            Path.Combine(userProfile, "Downloads", "Recent!"),
            desktop,
            Path.Combine(localAppData, "Packages", "MicrosoftWindows.Client.CBS_cw5n1h2txyewy", "TempState", "ScreenClip")
        };

        foreach (var dir in candidates)
        {
            if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir) &&
                !folders.Contains(dir, StringComparer.OrdinalIgnoreCase))
            {
                folders.Add(dir);
            }
        }

        return folders;
    }
}
