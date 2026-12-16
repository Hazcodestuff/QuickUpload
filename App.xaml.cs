using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows;
using QuickUpload.Models;
using QuickUpload.Services;
using QuickUpload.UI;

namespace QuickUpload;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private System.Windows.Forms.ToolStripMenuItem? _toggleMenuItem;
    private AppSettings _settings = null!;
    private RecentFilesService _recentService = null!;
    private DialogInterceptor _interceptor = null!;
    private PopupWindow? _activePopup;
    private SettingsWindow? _settingsWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(true, "QuickUpload_SingleInstance_Mutex_v1", out bool createdNew);
        if (!createdNew)
        {
            System.Windows.MessageBox.Show("QuickUpload is already running in your system tray.", "QuickUpload", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        _settings = AppSettings.Load();
        _recentService = new RecentFilesService();
        _interceptor = new DialogInterceptor(_settings);
        _interceptor.DialogIntercepted += OnDialogIntercepted;

        SetupTrayIcon();
        _interceptor.Start();
    }

    private void SetupTrayIcon()
    {
        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = CreateAppIcon(),
            Text = "QuickUpload — Watching for upload dialogs",
            Visible = true
        };

        var menu = new System.Windows.Forms.ContextMenuStrip();

        _toggleMenuItem = new System.Windows.Forms.ToolStripMenuItem(
            _settings.IsEnabled ? "Pause Interception" : "Resume Interception",
            null,
            (_, _) => ToggleEnabled());

        var previewItem = new System.Windows.Forms.ToolStripMenuItem(
            "Open Recent Files",
            null,
            (_, _) => ShowPreviewPopup());

        var settingsItem = new System.Windows.Forms.ToolStripMenuItem(
            "Settings...",
            null,
            (_, _) => OpenSettings());

        var exitItem = new System.Windows.Forms.ToolStripMenuItem(
            "Exit",
            null,
            (_, _) => ExitApp());

        menu.Items.Add(_toggleMenuItem);
        menu.Items.Add(previewItem);
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add(settingsItem);
        menu.Items.Add(exitItem);

        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) => ShowPreviewPopup();
    }

    private void ToggleEnabled()
    {
        _settings.IsEnabled = !_settings.IsEnabled;
        _settings.Save();

        if (_toggleMenuItem != null)
        {
            _toggleMenuItem.Text = _settings.IsEnabled ? "Pause Interception" : "Resume Interception";
        }

        if (_trayIcon != null)
        {
            _trayIcon.Text = _settings.IsEnabled
                ? "QuickUpload — Watching for upload dialogs"
                : "QuickUpload — Paused";
        }
    }

    private void OnDialogIntercepted(object? sender, DialogInterceptedEventArgs e)
    {
        Dispatcher.Invoke(() =>
        {
            if (_activePopup != null)
            {
                _interceptor.ShowNativeDialog(e.DialogHwnd);
                return;
            }

            try
            {
                ShowInterceptorPopup(e.DialogHwnd, e.TargetAppName);
            }
            catch
            {
                // Never leave the other app's dialog hidden with no window of ours on
                // screen: put it back and let the user carry on normally.
                _activePopup = null;
                _interceptor.ShowNativeDialog(e.DialogHwnd);
            }
        });
    }

    private void ShowInterceptorPopup(IntPtr dialogHwnd, string appName)
    {
        var popup = new PopupWindow(_settings, _recentService, appName, isPreviewMode: false);
        _activePopup = popup;

        bool openedSettings = false;
        popup.SettingsRequested += (_, _) =>
        {
            openedSettings = true;
            _interceptor.ShowNativeDialog(dialogHwnd);
            OpenSettings();
        };

        popup.Closed += async (_, _) =>
        {
            _activePopup = null;
            if (openedSettings) return;

            switch (popup.ResultAction)
            {
                case PopupAction.FileSelected when !string.IsNullOrEmpty(popup.SelectedFilePath):
                    await _interceptor.InjectFileAndConfirmAsync(dialogHwnd, popup.SelectedFilePath);
                    break;

                case PopupAction.BrowseFullFolder:
                    _interceptor.ShowNativeDialog(dialogHwnd);
                    break;

                case PopupAction.Dismissed:
                    // Focus was lost, so nothing was picked: give the app's own dialog
                    // back instead of cancelling the upload the user was in.
                    _interceptor.ShowNativeDialog(dialogHwnd);
                    break;

                case PopupAction.Cancelled:
                case PopupAction.None:
                    _interceptor.CancelNativeDialog(dialogHwnd);
                    break;
            }
        };

        popup.Show();
        popup.Activate();
    }

    private void ShowPreviewPopup()
    {
        if (_activePopup != null)
        {
            _activePopup.Activate();
            return;
        }

        var popup = new PopupWindow(_settings, _recentService, "Preview", isPreviewMode: true);
        _activePopup = popup;

        popup.SettingsRequested += (_, _) => OpenSettings();
        popup.Closed += (_, _) =>
        {
            _activePopup = null;

            if (popup.ResultAction == PopupAction.FileSelected && !string.IsNullOrEmpty(popup.SelectedFilePath))
            {
                try
                {
                    var list = new System.Collections.Specialized.StringCollection { popup.SelectedFilePath };
                    System.Windows.Clipboard.SetFileDropList(list);
                }
                catch { }
            }
            else if (popup.ResultAction == PopupAction.BrowseFullFolder)
            {
                var firstFolder = _settings.WatchedFolders.FirstOrDefault(Directory.Exists)
                    ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                // Use default shell association so RustyFiles opens when set as default file manager
                Process.Start(new ProcessStartInfo(firstFolder) { UseShellExecute = true });
            }
        };

        popup.Show();
        popup.Activate();
    }

    private void OpenSettings()
    {
        if (_settingsWindow != null)
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(_settings);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.ShowDialog();
    }

    private void ExitApp()
    {
        _interceptor.Dispose();
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        Shutdown();
    }

    private static Icon CreateAppIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var bgBrush = new SolidBrush(Color.FromArgb(124, 92, 255));
            using var path = new GraphicsPath();
            int r = 7;
            path.AddArc(1, 1, r * 2, r * 2, 180, 90);
            path.AddArc(31 - r * 2, 1, r * 2, r * 2, 270, 90);
            path.AddArc(31 - r * 2, 31 - r * 2, r * 2, r * 2, 0, 90);
            path.AddArc(1, 31 - r * 2, r * 2, r * 2, 90, 90);
            path.CloseFigure();
            g.FillPath(bgBrush, path);

            using var pen = new Pen(Color.White, 2.8f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            g.DrawLine(pen, 16, 22, 16, 10);
            g.DrawLine(pen, 11, 15, 16, 10);
            g.DrawLine(pen, 21, 15, 16, 10);
            g.DrawLine(pen, 10, 24, 22, 24);
        }

        IntPtr hIcon = bmp.GetHicon();
        return Icon.FromHandle(hIcon);
    }
}
