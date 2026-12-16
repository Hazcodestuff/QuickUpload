using System.Diagnostics;
using System.IO;
using QuickUpload.Models;

namespace QuickUpload.Services;

public class DialogInterceptedEventArgs : EventArgs
{
    public IntPtr DialogHwnd { get; }
    public string TargetAppName { get; }

    public DialogInterceptedEventArgs(IntPtr dialogHwnd, string targetAppName)
    {
        DialogHwnd = dialogHwnd;
        TargetAppName = targetAppName;
    }
}

public class DialogInterceptor : IDisposable
{
    private IntPtr _showHook;
    private IntPtr _foregroundHook;
    private IntPtr _dialogHook;
    private NativeMethods.WinEventDelegate? _winEventDelegate;
    private readonly HashSet<IntPtr> _ignoredHwnds = new();
    private readonly HashSet<IntPtr> _processingHwnds = new();
    private readonly Dictionary<IntPtr, NativeMethods.RECT> _savedRects = new();
    private readonly uint _currentProcessId;
    private readonly AppSettings _settings;

    public event EventHandler<DialogInterceptedEventArgs>? DialogIntercepted;

    public DialogInterceptor(AppSettings settings)
    {
        _settings = settings;
        _currentProcessId = (uint)Environment.ProcessId;
    }

    public void Start()
    {
        if (_winEventDelegate != null) return;

        _winEventDelegate = OnWinEvent;

        _showHook = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_OBJECT_SHOW,
            NativeMethods.EVENT_OBJECT_SHOW,
            IntPtr.Zero,
            _winEventDelegate,
            0,
            0,
            NativeMethods.WINEVENT_OUTOFCONTEXT);

        _foregroundHook = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero,
            _winEventDelegate,
            0,
            0,
            NativeMethods.WINEVENT_OUTOFCONTEXT);

        _dialogHook = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_SYSTEM_DIALOGSTART,
            NativeMethods.EVENT_SYSTEM_DIALOGSTART,
            IntPtr.Zero,
            _winEventDelegate,
            0,
            0,
            NativeMethods.WINEVENT_OUTOFCONTEXT);

        Log("DialogInterceptor started.");
    }

    public void Stop()
    {
        if (_showHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_showHook);
            _showHook = IntPtr.Zero;
        }

        if (_foregroundHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_foregroundHook);
            _foregroundHook = IntPtr.Zero;
        }

        if (_dialogHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_dialogHook);
            _dialogHook = IntPtr.Zero;
        }

        _winEventDelegate = null;
    }

    private void SuppressDialogWindow(IntPtr hwnd)
    {
        if (!NativeMethods.IsWindow(hwnd)) return;

        if (!_savedRects.ContainsKey(hwnd) && NativeMethods.GetWindowRect(hwnd, out var rect))
        {
            // Only save valid on-screen coordinates
            if (rect.Left > -10000 && rect.Top > -10000)
            {
                _savedRects[hwnd] = rect;
            }
        }

        NativeMethods.SetWindowPos(
            hwnd,
            IntPtr.Zero,
            -32000,
            -32000,
            0,
            0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_HIDEWINDOW);
        NativeMethods.ShowWindow(hwnd, NativeMethods.SW_HIDE);
    }

    public void ShowNativeDialog(IntPtr dialogHwnd)
    {
        if (!NativeMethods.IsWindow(dialogHwnd)) return;

        _ignoredHwnds.Add(dialogHwnd);
        if (_savedRects.TryGetValue(dialogHwnd, out var rect))
        {
            _savedRects.Remove(dialogHwnd);
            NativeMethods.SetWindowPos(
                dialogHwnd,
                IntPtr.Zero,
                rect.Left,
                rect.Top,
                0,
                0,
                NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_SHOWWINDOW);
        }
        else
        {
            NativeMethods.ShowWindow(dialogHwnd, NativeMethods.SW_SHOW);
        }

        NativeMethods.SetForegroundWindow(dialogHwnd);
    }

    public void CancelNativeDialog(IntPtr dialogHwnd)
    {
        if (!NativeMethods.IsWindow(dialogHwnd)) return;

        _ignoredHwnds.Add(dialogHwnd);
        _savedRects.Remove(dialogHwnd);
        NativeMethods.PostMessage(dialogHwnd, NativeMethods.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
    }

    public async Task<bool> InjectFileAndConfirmAsync(IntPtr dialogHwnd, string filePath)
    {
        if (!NativeMethods.IsWindow(dialogHwnd)) return false;

        _ignoredHwnds.Add(dialogHwnd);
        _savedRects.Remove(dialogHwnd);

        IntPtr editHwnd = FindFileNameEditControl(dialogHwnd);
        IntPtr okBtn = NativeMethods.GetDlgItem(dialogHwnd, NativeMethods.IDOK);

        if (editHwnd == IntPtr.Zero || okBtn == IntPtr.Zero)
        {
            Log($"Inject failed: editHwnd={editHwnd}, okBtn={okBtn}");
            ShowNativeDialog(dialogHwnd);
            return false;
        }

        NativeMethods.SendMessage(editHwnd, NativeMethods.WM_SETTEXT, IntPtr.Zero, filePath);
        await Task.Delay(30);

        NativeMethods.PostMessage(dialogHwnd, NativeMethods.WM_COMMAND, (IntPtr)NativeMethods.IDOK, okBtn);
        await Task.Delay(180);

        if (NativeMethods.IsWindow(dialogHwnd))
        {
            NativeMethods.SendMessage(okBtn, NativeMethods.BM_CLICK, IntPtr.Zero, IntPtr.Zero);
            await Task.Delay(120);
        }

        if (NativeMethods.IsWindow(dialogHwnd))
        {
            ShowNativeDialog(dialogHwnd);
            NativeMethods.SendMessage(editHwnd, NativeMethods.WM_SETTEXT, IntPtr.Zero, filePath);
            await Task.Delay(30);
            NativeMethods.SendMessage(okBtn, NativeMethods.BM_CLICK, IntPtr.Zero, IntPtr.Zero);
            await Task.Delay(150);
        }

        // A closed dialog is the only proof the app took the file. If it is still there
        // the path was rejected, so hand the visible dialog back instead of pretending.
        if (NativeMethods.IsWindow(dialogHwnd))
        {
            ShowNativeDialog(dialogHwnd);
            Log("Injection did not take, dialog left open.");
            return false;
        }

        return true;
    }

    private void OnWinEvent(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (!_settings.IsEnabled) return;
        if (hwnd == IntPtr.Zero || idObject != 0) return;

        // If this dialog is currently suppressed (waiting on user), keep it hidden if Windows tries to re-show it
        if (_savedRects.ContainsKey(hwnd) && !_ignoredHwnds.Contains(hwnd))
        {
            SuppressDialogWindow(hwnd);
            return;
        }

        if (_ignoredHwnds.Contains(hwnd) || _processingHwnds.Contains(hwnd)) return;
        if (!NativeMethods.IsWindow(hwnd)) return;

        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == _currentProcessId) return;

        string cls = NativeMethods.GetWindowClass(hwnd);
        if (!string.Equals(cls, "#32770", StringComparison.Ordinal))
            return;

        _processingHwnds.Add(hwnd);
        _ = InspectAndInterceptAsync(hwnd, pid);
    }

    private async Task InspectAndInterceptAsync(IntPtr hwnd, uint pid)
    {
        try
        {
            // Windows recycles window handles, so drop every entry whose window is gone.
            // A stale handle could otherwise hide or close a later, unrelated dialog.
            _ignoredHwnds.RemoveWhere(h => !NativeMethods.IsWindow(h));
            foreach (var stale in _savedRects.Keys.Where(k => !NativeMethods.IsWindow(k)).ToList())
            {
                _savedRects.Remove(stale);
            }

            bool isFileOpen = false;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                if (!NativeMethods.IsWindow(hwnd)) return;

                if (NativeMethods.IsWindowVisible(hwnd) && IsFileOpenDialog(hwnd))
                {
                    isFileOpen = true;
                    break;
                }

                await Task.Delay(20);
            }

            if (!isFileOpen || _ignoredHwnds.Contains(hwnd))
            {
                return;
            }

            SuppressDialogWindow(hwnd);

            // Re-suppress once more after 40ms in case IFileOpenDialog calls ShowWindow after init
            _ = Task.Run(async () =>
            {
                await Task.Delay(40);
                if (NativeMethods.IsWindow(hwnd) && _savedRects.ContainsKey(hwnd) && !_ignoredHwnds.Contains(hwnd))
                {
                    SuppressDialogWindow(hwnd);
                }
            });

            string appName = ResolveAppName(hwnd, pid);
            Log($"Intercepted #32770 {hwnd} title='{NativeMethods.GetWindowTitle(hwnd)}' app='{appName}'");
            DialogIntercepted?.Invoke(this, new DialogInterceptedEventArgs(hwnd, appName));
        }
        finally
        {
            _processingHwnds.Remove(hwnd);
        }
    }

    private static bool IsFileOpenDialog(IntPtr hwnd)
    {
        string title = NativeMethods.GetWindowTitle(hwnd);
        if (string.IsNullOrWhiteSpace(title))
            return false;

        if (title.Contains("Save", StringComparison.OrdinalIgnoreCase) ||
            title.Contains("Print", StringComparison.OrdinalIgnoreCase) ||
            title.Contains("Properties", StringComparison.OrdinalIgnoreCase) ||
            title.Contains("Export", StringComparison.OrdinalIgnoreCase) ||
            title.Contains("Select Folder", StringComparison.OrdinalIgnoreCase) ||
            title.Contains("Choose Folder", StringComparison.OrdinalIgnoreCase) ||
            title.Contains("Browse For Folder", StringComparison.OrdinalIgnoreCase) ||
            title.Contains("Select Directory", StringComparison.OrdinalIgnoreCase) ||
            title.Contains("Choose Directory", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        IntPtr okBtn = NativeMethods.GetDlgItem(hwnd, NativeMethods.IDOK);
        IntPtr cancelBtn = NativeMethods.GetDlgItem(hwnd, NativeMethods.IDCANCEL);
        if (okBtn == IntPtr.Zero || cancelBtn == IntPtr.Zero)
            return false;

        // The confirm button has to say exactly "Open". Anything else (Select Folder,
        // Choose, Run, Yes, Save...) is not a file-open dialog and is left alone.
        string okText = NativeMethods.GetWindowTitle(okBtn).Replace("&", string.Empty).Trim().TrimEnd('.', ' ');
        if (!okText.Equals("Open", StringComparison.OrdinalIgnoreCase))
            return false;

        IntPtr editHwnd = FindFileNameEditControl(hwnd);
        if (editHwnd == IntPtr.Zero)
            return false;

        // A folder picker carries a shell view as well, so the button text above is the
        // real gate. The shell view only confirms this is a standard file dialog.
        bool hasShellView = false;
        NativeMethods.EnumChildWindows(hwnd, (child, _) =>
        {
            string childClass = NativeMethods.GetWindowClass(child);
            if (childClass is "SHELLDLL_DefView" or "DUIViewWndClassName" or "DirectUIHWND")
            {
                hasShellView = true;
                return false;
            }
            return true;
        }, IntPtr.Zero);

        return hasShellView;
    }

    private static IntPtr FindFileNameEditControl(IntPtr dialogHwnd)
    {
        IntPtr comboEx = NativeMethods.GetDlgItem(dialogHwnd, NativeMethods.IDC_CMB13);
        if (comboEx != IntPtr.Zero)
        {
            IntPtr editInside = FindFirstChildByClass(comboEx, "Edit");
            if (editInside != IntPtr.Zero)
                return editInside;
        }

        IntPtr nestedEdit = IntPtr.Zero;
        NativeMethods.EnumChildWindows(dialogHwnd, (child, _) =>
        {
            int id = NativeMethods.GetDlgCtrlID(child);
            string cls = NativeMethods.GetWindowClass(child);

            if (id == NativeMethods.IDC_CMB13 && cls is "ComboBox" or "ComboBoxEx32")
            {
                IntPtr edit = FindFirstChildByClass(child, "Edit");
                if (edit != IntPtr.Zero)
                {
                    nestedEdit = edit;
                    return false;
                }
            }

            if (id == NativeMethods.IDC_EDT1 && cls == "Edit")
            {
                nestedEdit = child;
                return false;
            }

            return true;
        }, IntPtr.Zero);

        return nestedEdit;
    }

    private static IntPtr FindFirstChildByClass(IntPtr parent, string targetClass)
    {
        IntPtr found = IntPtr.Zero;
        NativeMethods.EnumChildWindows(parent, (child, _) =>
        {
            if (string.Equals(NativeMethods.GetWindowClass(child), targetClass, StringComparison.Ordinal))
            {
                found = child;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private static string ResolveAppName(IntPtr hwnd, uint pid)
    {
        try
        {
            IntPtr owner = NativeMethods.GetWindow(hwnd, NativeMethods.GW_OWNER);
            if (owner != IntPtr.Zero)
            {
                NativeMethods.GetWindowThreadProcessId(owner, out uint ownerPid);
                if (ownerPid != 0) pid = ownerPid;
            }

            using var proc = Process.GetProcessById((int)pid);
            string name = proc.ProcessName;

            return name.ToLowerInvariant() switch
            {
                "chrome" => "Google Chrome",
                "msedge" => "Microsoft Edge",
                "firefox" => "Firefox",
                "opera" => "Opera",
                "brave" => "Brave",
                "discord" => "Discord",
                "whatsapp" => "WhatsApp",
                "telegram" => "Telegram",
                "slack" => "Slack",
                "teams" or "ms-teams" => "Microsoft Teams",
                "code" => "VS Code",
                _ => char.ToUpperInvariant(name[0]) + name[1..]
            };
        }
        catch
        {
            return "App";
        }
    }

    // Release builds write nothing. The log records other apps' dialog titles, which can
    // contain folder and file names, and a shipped build has no use for it.
    private static readonly bool LoggingEnabled =
#if DEBUG
        true;
#else
        false;
#endif

    private static void Log(string message)
    {
        if (!LoggingEnabled) return;

        try
        {
            Directory.CreateDirectory(AppSettings.SettingsDirectory);
            File.AppendAllText(
                Path.Combine(AppSettings.SettingsDirectory, "debug.log"),
                $"[{DateTime.Now:HH:mm:ss.fff}] {message}{Environment.NewLine}");
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        Stop();
    }
}
