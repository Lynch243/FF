using System.Text;
using System.Windows.Threading;

namespace FFShowcase.App.WindowTracking;

/// <summary>
/// Tracks a confirmed target window's client rectangle, move/resize, minimize/restore,
/// foreground status, DPI changes, and attempts safe handle reattachment if recreated.
/// </summary>
public sealed class WindowTracker
{
    private const int ReattachIntervalTicks = 10; // ~1s at 100ms polling

    private readonly BlueStacksWindowDetector _detector;
    private readonly DispatcherTimer _timer;

    private IntPtr _targetHandle;
    private string _targetProcessName = string.Empty;
    private string _targetClassName = string.Empty;
    private string _targetTitle = string.Empty;
    private int _targetProcessId;
    private int _lostTickCounter;

    private WindowTrackingSnapshot? _lastSnapshot;

    public event Action<WindowTrackingSnapshot>? StateChanged;

    public WindowTrackingSnapshot? CurrentSnapshot => _lastSnapshot;
    public bool IsActive => _timer.IsEnabled;

    public WindowTracker(BlueStacksWindowDetector detector, TimeSpan? pollInterval = null)
    {
        _detector = detector;
        _timer = new DispatcherTimer
        {
            Interval = pollInterval ?? TimeSpan.FromMilliseconds(100)
        };
        _timer.Tick += Timer_Tick;
    }

    public void StartTracking(WindowCandidate target)
    {
        _targetHandle = target.Handle;
        _targetProcessName = target.ProcessName;
        _targetClassName = target.ClassName;
        _targetTitle = target.Title;
        _targetProcessId = target.ProcessId;
        _lostTickCounter = 0;
        _lastSnapshot = null;

        _timer.Start();
        PollOnce(forceEmit: true);
    }

    public void StopTracking()
    {
        _timer.Stop();
        _targetHandle = IntPtr.Zero;
        _lostTickCounter = 0;

        var detached = new WindowTrackingSnapshot
        {
            State = WindowTrackState.Detached,
            Handle = IntPtr.Zero,
            Title = string.Empty,
            ProcessName = string.Empty,
            ProcessId = 0,
            ClassName = string.Empty,
            WindowBoundsPhysical = default,
            ClientBoundsScreenPhysical = default,
            ClientBoundsDip = default,
            Dpi = (uint)DpiCoordinateMapper.DefaultDpi,
            IsForeground = false,
            IsReattached = false,
            UpdatedAt = DateTime.Now
        };

        _lastSnapshot = detached;
        StateChanged?.Invoke(detached);
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        PollOnce(forceEmit: false);
    }

    private void PollOnce(bool forceEmit)
    {
        bool isReattached = false;

        if (_targetHandle == IntPtr.Zero || !NativeMethods.IsWindow(_targetHandle))
        {
            _lostTickCounter++;

            if (_lostTickCounter % ReattachIntervalTicks == 0)
            {
                WindowCandidate? replacement = TryFindReplacementWindow();
                if (replacement is not null)
                {
                    _targetHandle = replacement.Handle;
                    _targetProcessId = replacement.ProcessId;
                    _targetProcessName = replacement.ProcessName;
                    _targetClassName = replacement.ClassName;
                    _targetTitle = replacement.Title;
                    _lostTickCounter = 0;
                    isReattached = true;
                }
            }

            if (!isReattached)
            {
                var lostSnapshot = new WindowTrackingSnapshot
                {
                    State = WindowTrackState.Lost,
                    Handle = _targetHandle,
                    Title = _targetTitle,
                    ProcessName = _targetProcessName,
                    ProcessId = _targetProcessId,
                    ClassName = _targetClassName,
                    WindowBoundsPhysical = default,
                    ClientBoundsScreenPhysical = default,
                    ClientBoundsDip = default,
                    Dpi = (uint)DpiCoordinateMapper.DefaultDpi,
                    IsForeground = false,
                    IsReattached = false,
                    UpdatedAt = DateTime.Now
                };

                EmitIfChanged(lostSnapshot, forceEmit);
                return;
            }
        }
        else
        {
            _lostTickCounter = 0;
        }

        bool isVisible = NativeMethods.IsWindowVisible(_targetHandle);
        bool isMinimized = NativeMethods.IsIconic(_targetHandle);

        WindowTrackState state = !isVisible
            ? WindowTrackState.Hidden
            : isMinimized
                ? WindowTrackState.Minimized
                : WindowTrackState.Tracking;

        NativeMethods.GetWindowThreadProcessId(_targetHandle, out uint rawPid);
        _targetProcessId = (int)rawPid;

        string currentTitle = GetWindowTitle(_targetHandle);
        if (!string.IsNullOrEmpty(currentTitle))
        {
            _targetTitle = currentTitle;
        }

        RectInfo windowBounds = GetWindowBounds(_targetHandle);
        RectInfo clientBoundsScreen = GetClientBoundsInScreenCoordinates(_targetHandle);
        uint dpi = DpiCoordinateMapper.GetWindowDpi(_targetHandle);
        DipRect clientBoundsDip = DpiCoordinateMapper.PhysicalRectToDip(clientBoundsScreen, dpi);
        bool isForeground = NativeMethods.GetForegroundWindow() == _targetHandle;

        var snapshot = new WindowTrackingSnapshot
        {
            State = state,
            Handle = _targetHandle,
            Title = _targetTitle,
            ProcessName = _targetProcessName,
            ProcessId = _targetProcessId,
            ClassName = _targetClassName,
            WindowBoundsPhysical = windowBounds,
            ClientBoundsScreenPhysical = clientBoundsScreen,
            ClientBoundsDip = clientBoundsDip,
            Dpi = dpi,
            IsForeground = isForeground,
            IsReattached = isReattached,
            UpdatedAt = DateTime.Now
        };

        EmitIfChanged(snapshot, forceEmit);
    }

    private void EmitIfChanged(WindowTrackingSnapshot snapshot, bool forceEmit)
    {
        if (!forceEmit && !snapshot.IsMeaningfulChangeFrom(_lastSnapshot))
        {
            return;
        }

        _lastSnapshot = snapshot;
        StateChanged?.Invoke(snapshot);
    }

    private WindowCandidate? TryFindReplacementWindow()
    {
        if (string.IsNullOrWhiteSpace(_targetProcessName) && string.IsNullOrWhiteSpace(_targetClassName))
        {
            return null;
        }

        IReadOnlyList<WindowCandidate> candidates = _detector.EnumerateTopLevelWindows(includeAllVisible: true);

        return candidates.FirstOrDefault(c =>
            string.Equals(c.ProcessName, _targetProcessName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(c.ClassName, _targetClassName, StringComparison.Ordinal) &&
            !c.HasOwner &&
            c.ClientBoundsScreen.Width > 0 &&
            c.ClientBoundsScreen.Height > 0);
    }

    private static string GetWindowTitle(IntPtr hWnd)
    {
        int length = NativeMethods.GetWindowTextLength(hWnd);
        if (length <= 0)
        {
            return string.Empty;
        }

        var buffer = new StringBuilder(length + 1);
        _ = NativeMethods.GetWindowText(hWnd, buffer, buffer.Capacity);
        return buffer.ToString();
    }

    private static RectInfo GetWindowBounds(IntPtr hWnd)
    {
        if (!NativeMethods.GetWindowRect(hWnd, out NativeMethods.RECT rect))
        {
            return default;
        }

        return new RectInfo(rect.Left, rect.Top, rect.Right, rect.Bottom);
    }

    private static RectInfo GetClientBoundsInScreenCoordinates(IntPtr hWnd)
    {
        if (!NativeMethods.GetClientRect(hWnd, out NativeMethods.RECT clientRect))
        {
            return default;
        }

        var topLeft = new NativeMethods.POINT { X = 0, Y = 0 };
        if (!NativeMethods.ClientToScreen(hWnd, ref topLeft))
        {
            return new RectInfo(0, 0, clientRect.Right, clientRect.Bottom);
        }

        int width = clientRect.Right - clientRect.Left;
        int height = clientRect.Bottom - clientRect.Top;
        return new RectInfo(topLeft.X, topLeft.Y, topLeft.X + width, topLeft.Y + height);
    }
}
