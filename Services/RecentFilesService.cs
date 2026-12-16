using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using QuickUpload.Models;

namespace QuickUpload.Services;

public class RecentFilesService
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp"
    };

    private static readonly HashSet<string> IgnoredExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".tmp", ".crdownload", ".part", ".opdownload", ".download", ".ini", ".lnk", ".url"
    };

    private static readonly HashSet<string> IgnoredFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "desktop.ini", "thumbs.db", ".ds_store"
    };

    public List<RecentFileItem> GetRecentFiles(AppSettings settings, bool imagesOnly = false)
    {
        var result = new List<RecentFileItem>();

        if (settings.IncludeClipboardImage)
        {
            var clipItem = TryCreateClipboardItem();
            if (clipItem != null)
            {
                result.Add(clipItem);
            }
        }

        var allFiles = new List<FileInfo>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var folder in settings.WatchedFolders)
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                continue;

            try
            {
                var dirInfo = new DirectoryInfo(folder);
                var searchOption = settings.IncludeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
                foreach (var file in dirInfo.EnumerateFiles("*", searchOption))
                {
                    if (!seenPaths.Add(file.FullName))
                        continue;

                    if (ShouldIgnore(file))
                        continue;

                    if (imagesOnly && !ImageExtensions.Contains(file.Extension))
                        continue;

                    allFiles.Add(file);
                }
            }
            catch
            {
                // Skip inaccessible folders
            }
        }

        var topFiles = allFiles
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .Take(settings.MaxItems)
            .ToList();

        int shortcutIndex = result.Count + 1;

        foreach (var file in topFiles)
        {
            bool isImage = ImageExtensions.Contains(file.Extension);
            var item = new RecentFileItem
            {
                FilePath = file.FullName,
                FileName = file.Name,
                FolderLabel = Path.GetFileName(file.DirectoryName?.TrimEnd(Path.DirectorySeparatorChar) ?? string.Empty),
                Extension = file.Extension,
                LastWriteTimeUtc = file.LastWriteTimeUtc,
                SizeBytes = file.Length,
                IsClipboard = false,
                IsImage = isImage,
                Thumbnail = isImage ? LoadThumbnail(file.FullName) : null,
                ShortcutKey = shortcutIndex <= 9 ? shortcutIndex.ToString() : string.Empty
            };

            result.Add(item);
            shortcutIndex++;
            if (result.Count >= settings.MaxItems)
                break;
        }

        return result;
    }

    public static string SaveClipboardImageToTemp()
    {
        if (!System.Windows.Clipboard.ContainsImage())
            throw new InvalidOperationException("No image on clipboard.");

        var image = System.Windows.Clipboard.GetImage();
        if (image == null)
            throw new InvalidOperationException("Could not read clipboard image.");

        // Never drop files into the user's Pictures folder: a picker that litters is a
        // picker you uninstall. Clipboard shots go to our own temp folder, and anything
        // older than a day is cleared out so an upload has time to finish first.
        var targetDir = Path.Combine(Path.GetTempPath(), "QuickUpload");
        Directory.CreateDirectory(targetDir);

        try
        {
            foreach (var old in Directory.EnumerateFiles(targetDir, "Screenshot_*.png"))
            {
                if (File.GetLastWriteTimeUtc(old) < DateTime.UtcNow.AddDays(-1))
                {
                    File.Delete(old);
                }
            }
        }
        catch
        {
            // Cleanup is best effort; a locked file must never break the upload.
        }

        var fileName = $"Screenshot_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png";
        var fullPath = Path.Combine(targetDir, fileName);

        using var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        encoder.Save(fs);

        return fullPath;
    }

    private static RecentFileItem? TryCreateClipboardItem()
    {
        try
        {
            if (!System.Windows.Clipboard.ContainsImage())
                return null;

            var img = System.Windows.Clipboard.GetImage();
            if (img == null)
                return null;

            return new RecentFileItem
            {
                FilePath = "__CLIPBOARD__",
                FileName = "Clipboard Screenshot",
                FolderLabel = "Clipboard",
                Extension = ".png",
                LastWriteTimeUtc = DateTime.UtcNow,
                SizeBytes = 0,
                IsClipboard = true,
                IsImage = true,
                Thumbnail = img,
                ShortcutKey = "1"
            };
        }
        catch
        {
            return null;
        }
    }

    private static bool ShouldIgnore(FileInfo file)
    {
        if (IgnoredFileNames.Contains(file.Name))
            return true;

        if (IgnoredExtensions.Contains(file.Extension))
            return true;

        if ((file.Attributes & FileAttributes.Hidden) != 0 ||
            (file.Attributes & FileAttributes.System) != 0)
            return true;

        if (file.Length == 0)
            return true;

        return false;
    }

    private static BitmapSource? LoadThumbnail(string path)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.DecodePixelWidth = 180;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }
}
