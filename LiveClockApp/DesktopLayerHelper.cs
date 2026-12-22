using System.IO;
using System.Runtime.InteropServices;

namespace LiveClockApp;

internal enum DesktopLayerMode
{
    Unattached,
    Win10WorkerW,
    Win11RaisedProgman
}

internal static class DiagnosticsLog
{
    public static string LogPath { get; } = Path.Combine(SettingsStore.SettingsDirectory, "startup.log");

    public static void Reset()
    {
        try
        {
            Directory.CreateDirectory(SettingsStore.SettingsDirectory);
            File.WriteAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] LiveClockApp started (PID {Environment.ProcessId}, Exe={Environment.ProcessPath}){Environment.NewLine}");
        }
        catch { }
    }

    public static void Write(string message)
    {
        try
        {
            Directory.CreateDirectory(SettingsStore.SettingsDirectory);
            File.AppendAllText(LogPath, $"[{DateTime.Now:HH:mm:ss.fff}] {message}{Environment.NewLine}");
        }
        catch { }
    }
}

internal static class DesktopLayerHelper
{
    private static readonly HashSet<string> IgnoredShellClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "TaskListThumbnailWnd",
        "NotifyIconOverflowWindow",
        "MultitaskingViewFrame",
        "ForegroundStaging",
        "DV2ControlHost",
        "Windows.UI.Core.CoreWindow"
    };

    public static DesktopLayerMode CurrentMode { get; private set; } = DesktopLayerMode.Unattached;
    public static IntPtr AttachedProgman { get; private set; }
    public static IntPtr AttachedHost { get; private set; }
    public static IntPtr ShellDefView { get; private set; }
    private static bool _ownsHostWindow;

    public static void ApplyBaseWindowStyles(IntPtr hwnd)
    {
        long exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        exStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(exStyle));
    }

    public static DesktopLayerMode AttachBehindDesktopIcons(IntPtr hwnd)
    {
        CleanupHostWindow(hwnd);

        IntPtr progman = NativeMethods.FindWindow("Progman", null);
        if (progman == IntPtr.Zero)
        {
            DiagnosticsLog.Write("Progman not found; staying unattached.");
            CurrentMode = DesktopLayerMode.Unattached;
            return CurrentMode;
        }

        // Request Explorer to spawn the background WorkerW layer (works on Win10 and Win11 24H2+/25H2).
        NativeMethods.SendMessageTimeout(
            progman,
            NativeMethods.SPAWN_WORKER_MSG,
            new IntPtr(0xD),
            new IntPtr(0x1),
            NativeMethods.SMTO_NORMAL,
            1000,
            out _);

        NativeMethods.RECT monBounds = GetPrimaryBoundsOrFallback();

        // Layout 1: Windows 11 24H2+ / 25H2 (SHELLDLL_DefView and WorkerW are children of Progman).
        IntPtr progmanDefView = NativeMethods.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        IntPtr progmanWorkerW = NativeMethods.FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);

        DiagnosticsLog.Write(
            $"Progman=0x{progman:X} DefView=0x{progmanDefView:X} ProgmanWorkerW=0x{progmanWorkerW:X} Mon={monBounds.Left},{monBounds.Top} {monBounds.Width}x{monBounds.Height}");

        if (progmanDefView != IntPtr.Zero && (progmanWorkerW != IntPtr.Zero || FindLegacyWorkerW() == IntPtr.Zero))
        {
            var topLeft = new NativeMethods.POINT { X = monBounds.Left, Y = monBounds.Top };
            NativeMethods.ScreenToClient(progman, ref topLeft);

            // WPF's HwndWrapper rejects adding WS_EX_LAYERED post-creation via SetWindowLongPtr.
            // Use a plain Win32 WS_EX_LAYERED child host under Progman with LWA_ALPHA=255,
            // then embed the opaque hardware-accelerated WPF ClockWindow cleanly inside it.
            IntPtr hInstance = NativeMethods.GetModuleHandle(null);
            int hostExStyle = NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
            int hostStyle = NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE | NativeMethods.WS_CLIPCHILDREN | NativeMethods.WS_CLIPSIBLINGS;

            IntPtr host = NativeMethods.CreateWindowEx(
                hostExStyle,
                "STATIC",
                "LiveClockDesktopHost",
                hostStyle,
                topLeft.X,
                topLeft.Y,
                monBounds.Width,
                monBounds.Height,
                progman,
                IntPtr.Zero,
                hInstance,
                IntPtr.Zero);

            if (host != IntPtr.Zero)
            {
                bool lwaOk = NativeMethods.SetLayeredWindowAttributes(host, 0, 255, NativeMethods.LWA_ALPHA);
                int lwaErr = lwaOk ? 0 : Marshal.GetLastWin32Error();

                long hostActualEx = NativeMethods.GetWindowLongPtr(host, NativeMethods.GWL_EXSTYLE).ToInt64();
                DiagnosticsLog.Write($"Host=0x{host:X} ex=0x{hostActualEx:X} SetLayeredWindowAttributes ok={lwaOk} err={lwaErr}");

                // Z-order host directly behind SHELLDLL_DefView (above WorkerW).
                bool hostSwpOk = NativeMethods.SetWindowPos(
                    host,
                    progmanDefView,
                    topLeft.X,
                    topLeft.Y,
                    monBounds.Width,
                    monBounds.Height,
                    NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_FRAMECHANGED | NativeMethods.SWP_SHOWWINDOW);

                // Reparent WPF ClockWindow inside the layered Win32 host at (0,0).
                long childStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE).ToInt64();
                childStyle &= ~NativeMethods.WS_POPUP;
                childStyle |= NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE;
                NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE, new IntPtr(childStyle));

                NativeMethods.SetParent(hwnd, host);
                bool childSwpOk = NativeMethods.SetWindowPos(
                    hwnd,
                    IntPtr.Zero,
                    0,
                    0,
                    monBounds.Width,
                    monBounds.Height,
                    NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_FRAMECHANGED | NativeMethods.SWP_SHOWWINDOW);

                NativeMethods.ShowWindow(hwnd, NativeMethods.SW_SHOWNOACTIVATE);
                NativeMethods.UpdateWindow(hwnd);
                NativeMethods.ShowWindow(host, NativeMethods.SW_SHOWNOACTIVATE);
                NativeMethods.UpdateWindow(host);

                NativeMethods.GetWindowRect(hwnd, out NativeMethods.RECT childRect);
                DiagnosticsLog.Write(
                    $"Attached Win11RaisedProgman: hostSwp={hostSwpOk} childSwp={childSwpOk} childParent=0x{NativeMethods.GetParent(hwnd):X} childVis={NativeMethods.IsWindowVisible(hwnd)} childRect={childRect.Left},{childRect.Top} {childRect.Width}x{childRect.Height}");

                CurrentMode = DesktopLayerMode.Win11RaisedProgman;
                AttachedProgman = progman;
                AttachedHost = host;
                ShellDefView = progmanDefView;
                _ownsHostWindow = true;

                DumpProgmanChildren(progman);
                return CurrentMode;
            }

            DiagnosticsLog.Write($"CreateWindowEx for LiveClockDesktopHost failed (err={Marshal.GetLastWin32Error()})");
        }

        // Layout 2: Windows 10 / older Windows 11 (empty top-level WorkerW sibling right behind DefView's WorkerW).
        IntPtr legacyWorkerW = FindLegacyWorkerW();
        if (legacyWorkerW == IntPtr.Zero)
        {
            NativeMethods.SendMessageTimeout(
                progman,
                NativeMethods.SPAWN_WORKER_MSG,
                IntPtr.Zero,
                IntPtr.Zero,
                NativeMethods.SMTO_NORMAL,
                1000,
                out _);
            legacyWorkerW = FindLegacyWorkerW();
        }

        if (legacyWorkerW != IntPtr.Zero)
        {
            long exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
            exStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TRANSPARENT;
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(exStyle));

            long style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE).ToInt64();
            style &= ~NativeMethods.WS_POPUP;
            style |= NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE;
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE, new IntPtr(style));

            NativeMethods.SetParent(hwnd, legacyWorkerW);

            var topLeft = new NativeMethods.POINT { X = monBounds.Left, Y = monBounds.Top };
            NativeMethods.ScreenToClient(legacyWorkerW, ref topLeft);

            NativeMethods.SetWindowPos(
                hwnd,
                IntPtr.Zero,
                topLeft.X,
                topLeft.Y,
                monBounds.Width,
                monBounds.Height,
                NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_FRAMECHANGED | NativeMethods.SWP_SHOWWINDOW);

            NativeMethods.ShowWindow(hwnd, NativeMethods.SW_SHOWNOACTIVATE);
            NativeMethods.UpdateWindow(hwnd);

            DiagnosticsLog.Write($"Attached Win10WorkerW: parent=0x{legacyWorkerW:X} visible={NativeMethods.IsWindowVisible(hwnd)}");

            CurrentMode = DesktopLayerMode.Win10WorkerW;
            AttachedProgman = progman;
            AttachedHost = legacyWorkerW;
            ShellDefView = IntPtr.Zero;
            _ownsHostWindow = false;
            return CurrentMode;
        }

        DiagnosticsLog.Write("Could not locate raised Progman or legacy WorkerW.");
        CurrentMode = DesktopLayerMode.Unattached;
        return CurrentMode;
    }

    public static bool EnsureAttached(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd))
        {
            return false;
        }

        if (CurrentMode == DesktopLayerMode.Unattached ||
            AttachedHost == IntPtr.Zero ||
            !NativeMethods.IsWindow(AttachedHost) ||
            NativeMethods.GetParent(hwnd) != AttachedHost)
        {
            AttachBehindDesktopIcons(hwnd);
            return true;
        }

        if (CurrentMode == DesktopLayerMode.Win11RaisedProgman)
        {
            IntPtr progman = NativeMethods.FindWindow("Progman", null);
            IntPtr defView = progman != IntPtr.Zero
                ? NativeMethods.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null)
                : IntPtr.Zero;
            IntPtr workerW = progman != IntPtr.Zero
                ? NativeMethods.FindWindowEx(progman, IntPtr.Zero, "WorkerW", null)
                : IntPtr.Zero;

            if (progman != AttachedProgman || defView == IntPtr.Zero || NativeMethods.GetParent(AttachedHost) != progman)
            {
                AttachBehindDesktopIcons(hwnd);
                return true;
            }

            if (workerW != IntPtr.Zero)
            {
                bool foundHostBeforeWorker = false;
                bool defViewIsAboveHost = false;

                IntPtr cursor = NativeMethods.GetWindow(defView, NativeMethods.GW_HWNDNEXT);
                while (cursor != IntPtr.Zero)
                {
                    if (cursor == AttachedHost)
                    {
                        defViewIsAboveHost = true;
                        break;
                    }
                    if (cursor == workerW)
                    {
                        break;
                    }
                    cursor = NativeMethods.GetWindow(cursor, NativeMethods.GW_HWNDNEXT);
                }

                if (defViewIsAboveHost)
                {
                    cursor = NativeMethods.GetWindow(AttachedHost, NativeMethods.GW_HWNDNEXT);
                    while (cursor != IntPtr.Zero)
                    {
                        if (cursor == workerW)
                        {
                            foundHostBeforeWorker = true;
                            break;
                        }
                        cursor = NativeMethods.GetWindow(cursor, NativeMethods.GW_HWNDNEXT);
                    }
                }

                if (!defViewIsAboveHost || !foundHostBeforeWorker)
                {
                    NativeMethods.SetWindowPos(
                        AttachedHost,
                        defView,
                        0,
                        0,
                        0,
                        0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
                    ShellDefView = defView;
                    DiagnosticsLog.Write("Watchdog restored host Z-order between SHELLDLL_DefView and WorkerW.");
                    return true;
                }
            }
        }
        else if (CurrentMode == DesktopLayerMode.Win10WorkerW)
        {
            IntPtr currentLegacy = FindLegacyWorkerW();
            if (currentLegacy != AttachedHost)
            {
                AttachBehindDesktopIcons(hwnd);
                return true;
            }
        }

        return false;
    }

    public static void UpdatePositionAndSize(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !TryGetPrimaryMonitorBounds(out NativeMethods.RECT monBounds))
        {
            return;
        }

        if (CurrentMode == DesktopLayerMode.Win11RaisedProgman && AttachedHost != IntPtr.Zero && NativeMethods.IsWindow(AttachedHost))
        {
            var topLeft = new NativeMethods.POINT { X = monBounds.Left, Y = monBounds.Top };
            if (AttachedProgman != IntPtr.Zero)
            {
                NativeMethods.ScreenToClient(AttachedProgman, ref topLeft);
            }

            IntPtr insertAfter = ShellDefView != IntPtr.Zero ? ShellDefView : IntPtr.Zero;
            uint hostFlags = NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW | (insertAfter == IntPtr.Zero ? NativeMethods.SWP_NOZORDER : 0);
            NativeMethods.SetWindowPos(AttachedHost, insertAfter, topLeft.X, topLeft.Y, monBounds.Width, monBounds.Height, hostFlags);
            NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, 0, 0, monBounds.Width, monBounds.Height, NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
            return;
        }

        IntPtr parent = NativeMethods.GetParent(hwnd);
        var pt = new NativeMethods.POINT { X = monBounds.Left, Y = monBounds.Top };
        if (parent != IntPtr.Zero)
        {
            NativeMethods.ScreenToClient(parent, ref pt);
        }
        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, pt.X, pt.Y, monBounds.Width, monBounds.Height, NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
    }

    public static void Detach(IntPtr hwnd)
    {
        CleanupHostWindow(hwnd);
    }

    private static void CleanupHostWindow(IntPtr hwnd)
    {
        if (hwnd != IntPtr.Zero && NativeMethods.IsWindow(hwnd) && AttachedHost != IntPtr.Zero && NativeMethods.GetParent(hwnd) == AttachedHost)
        {
            NativeMethods.SetParent(hwnd, IntPtr.Zero);
        }

        if (_ownsHostWindow && AttachedHost != IntPtr.Zero && NativeMethods.IsWindow(AttachedHost))
        {
            NativeMethods.DestroyWindow(AttachedHost);
        }

        _ownsHostWindow = false;
        AttachedHost = IntPtr.Zero;
        AttachedProgman = IntPtr.Zero;
        ShellDefView = IntPtr.Zero;
        CurrentMode = DesktopLayerMode.Unattached;
    }

    private static NativeMethods.RECT GetPrimaryBoundsOrFallback()
    {
        if (TryGetPrimaryMonitorBounds(out NativeMethods.RECT monBounds))
        {
            return monBounds;
        }

        var primary = System.Windows.Forms.Screen.PrimaryScreen;
        if (primary is not null)
        {
            return new NativeMethods.RECT
            {
                Left = primary.Bounds.Left,
                Top = primary.Bounds.Top,
                Right = primary.Bounds.Right,
                Bottom = primary.Bounds.Bottom
            };
        }

        return new NativeMethods.RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };
    }

    public static bool TryGetPrimaryMonitorBounds(out NativeMethods.RECT bounds)
    {
        return TryGetPrimaryMonitorInfo(out bounds, out _);
    }

    public static bool TryGetPrimaryMonitorInfo(out NativeMethods.RECT bounds, out NativeMethods.RECT workArea)
    {
        IntPtr hMon = NativeMethods.MonitorFromPoint(new NativeMethods.POINT { X = 0, Y = 0 }, NativeMethods.MONITOR_DEFAULTTOPRIMARY);
        var info = new NativeMethods.MONITORINFO
        {
            cbSize = Marshal.SizeOf<NativeMethods.MONITORINFO>()
        };

        if (hMon != IntPtr.Zero && NativeMethods.GetMonitorInfo(hMon, ref info))
        {
            bounds = info.rcMonitor;
            workArea = info.rcWork;
            return true;
        }

        bounds = default;
        workArea = default;
        return false;
    }

    public static bool IsFullscreenOrMaximizedOnPrimary(IntPtr ownHwnd)
    {
        IntPtr fg = NativeMethods.GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == ownHwnd || fg == AttachedHost)
        {
            return false;
        }

        if (!NativeMethods.IsWindowVisible(fg) || NativeMethods.IsIconic(fg))
        {
            return false;
        }

        string className = NativeMethods.GetWindowClassName(fg);
        if (IgnoredShellClasses.Contains(className))
        {
            return false;
        }

        if (NativeMethods.DwmGetWindowAttribute(fg, NativeMethods.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 &&
            cloaked != 0)
        {
            return false;
        }

        IntPtr primaryMonitor = NativeMethods.MonitorFromPoint(new NativeMethods.POINT { X = 0, Y = 0 }, NativeMethods.MONITOR_DEFAULTTOPRIMARY);
        IntPtr fgMonitor = NativeMethods.MonitorFromWindow(fg, NativeMethods.MONITOR_DEFAULTTONEAREST);
        if (primaryMonitor == IntPtr.Zero || fgMonitor != primaryMonitor)
        {
            return false;
        }

        if (NativeMethods.IsZoomed(fg))
        {
            return true;
        }

        if (!NativeMethods.GetWindowRect(fg, out NativeMethods.RECT winRect) ||
            !TryGetPrimaryMonitorInfo(out NativeMethods.RECT monBounds, out NativeMethods.RECT workArea))
        {
            return false;
        }

        return CoversAtLeast(winRect, monBounds, 0.98) || CoversAtLeast(winRect, workArea, 0.98);
    }

    private static bool CoversAtLeast(NativeMethods.RECT window, NativeMethods.RECT target, double ratio)
    {
        int left = Math.Max(window.Left, target.Left);
        int top = Math.Max(window.Top, target.Top);
        int right = Math.Min(window.Right, target.Right);
        int bottom = Math.Min(window.Bottom, target.Bottom);

        if (right <= left || bottom <= top || target.Width <= 0 || target.Height <= 0)
        {
            return false;
        }

        double overlapArea = (double)(right - left) * (bottom - top);
        double targetArea = (double)target.Width * target.Height;
        return overlapArea / targetArea >= ratio;
    }

    private static void DumpProgmanChildren(IntPtr progman)
    {
        IntPtr cursor = NativeMethods.GetWindow(progman, 5 /* GW_CHILD */);
        int idx = 0;
        while (cursor != IntPtr.Zero && idx < 12)
        {
            string cls = NativeMethods.GetWindowClassName(cursor);
            long st = NativeMethods.GetWindowLongPtr(cursor, NativeMethods.GWL_STYLE).ToInt64();
            long ex = NativeMethods.GetWindowLongPtr(cursor, NativeMethods.GWL_EXSTYLE).ToInt64();
            NativeMethods.GetWindowRect(cursor, out NativeMethods.RECT r);
            DiagnosticsLog.Write(
                $"  Progman[{idx}] 0x{cursor:X} '{cls}' vis={NativeMethods.IsWindowVisible(cursor)} st=0x{st:X} ex=0x{ex:X} rect={r.Left},{r.Top} {r.Width}x{r.Height}");
            cursor = NativeMethods.GetWindow(cursor, NativeMethods.GW_HWNDNEXT);
            idx++;
        }
    }

    private static IntPtr FindLegacyWorkerW()
    {
        IntPtr target = IntPtr.Zero;

        NativeMethods.EnumWindows((topHandle, _) =>
        {
            IntPtr defView = NativeMethods.FindWindowEx(topHandle, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero)
            {
                IntPtr sibling = NativeMethods.FindWindowEx(IntPtr.Zero, topHandle, "WorkerW", null);
                if (sibling != IntPtr.Zero)
                {
                    target = sibling;
                    return false;
                }
            }
            return true;
        }, IntPtr.Zero);

        return target;
    }
}
