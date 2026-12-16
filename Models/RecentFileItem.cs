using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuickUpload.Models;

public class RecentFileItem : INotifyPropertyChanged
{
    private bool _isSelected;

    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string FolderLabel { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public DateTime LastWriteTimeUtc { get; set; }
    public long SizeBytes { get; set; }
    public bool IsClipboard { get; set; }
    public bool IsImage { get; set; }
    public BitmapSource? Thumbnail { get; set; }
    public string ShortcutKey { get; set; } = string.Empty;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged();
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public string RelativeTimeText
    {
        get
        {
            if (IsClipboard) return "On clipboard";
            var span = DateTime.UtcNow - LastWriteTimeUtc;
            if (span.TotalSeconds < 60) return "Just now";
            if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes}m ago";
            if (span.TotalHours < 24) return $"{(int)span.TotalHours}h ago";
            if (span.TotalDays < 7) return $"{(int)span.TotalDays}d ago";
            return LastWriteTimeUtc.ToLocalTime().ToString("MMM d");
        }
    }

    public string FileSizeText
    {
        get
        {
            if (IsClipboard) return "PNG image";
            if (SizeBytes < 1024) return $"{SizeBytes} B";
            if (SizeBytes < 1024 * 1024) return $"{SizeBytes / 1024.0:F0} KB";
            return $"{SizeBytes / (1024.0 * 1024.0):F1} MB";
        }
    }

    public string BadgeText
    {
        get
        {
            if (IsClipboard) return "CLIP";
            var ext = Extension.TrimStart('.').ToUpperInvariant();
            return string.IsNullOrEmpty(ext) ? "FILE" : (ext.Length > 4 ? ext[..4] : ext);
        }
    }

    public System.Windows.Media.Brush BadgeBrush
    {
        get
        {
            var ext = Extension.ToLowerInvariant();
            string hex = ext switch
            {
                ".png" or ".jpg" or ".jpeg" or ".webp" or ".gif" or ".bmp" => "#7C5CFF",
                ".pdf" => "#E5484D",
                ".zip" or ".rar" or ".7z" => "#F59E0B",
                ".mp4" or ".mkv" or ".mov" or ".webm" => "#EC4899",
                ".doc" or ".docx" or ".txt" or ".md" => "#3B82F6",
                ".xls" or ".xlsx" or ".csv" => "#10B981",
                _ => "#64748B"
            };
            return (System.Windows.Media.Brush)new BrushConverter().ConvertFromString(hex)!;
        }
    }
}
