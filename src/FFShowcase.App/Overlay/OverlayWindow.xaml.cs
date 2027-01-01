using System.Windows;
using System.Windows.Interop;
using FFShowcase.App.WindowTracking;

namespace FFShowcase.App.Overlay;

/// <summary>
/// Small transparent floating control aligned to the target BlueStacks client rectangle.
/// Transparent regions outside the button pass mouse input through automatically via WPF
/// layered transparency, while the pill button stays clickable without stealing game focus.
/// </summary>
public partial class OverlayWindow : Window
{
    private const double MarginRightDip = 16.0;
    private const double MarginTopDip = 16.0;

    private IntPtr _overlayHandle;
    private bool _isEnabledByUser = true;

    public event Action? CaptureRequested;

    public bool IsEnabledByUser
    {
        get => _isEnabledByUser;
        set
        {
            _isEnabledByUser = value;
            if (!_isEnabledByUser && IsVisible)
            {
                Hide();
            }
        }
    }

    public OverlayWindow()
    {
        InitializeComponent();
        SourceInitialized += OverlayWindow_SourceInitialized;
    }

    private void OverlayWindow_SourceInitialized(object? sender, EventArgs e)
    {
        _overlayHandle = new WindowInteropHelper(this).Handle;
        if (_overlayHandle == IntPtr.Zero)
        {
            return;
        }

        // Prevent the floating control from stealing keyboard focus or cluttering Alt+Tab.
        long exStyle = NativeMethods.GetWindowLongPtr(_overlayHandle, NativeMethods.GWL_EXSTYLE).ToInt64();
        exStyle |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
        NativeMethods.SetWindowLongPtr(_overlayHandle, NativeMethods.GWL_EXSTYLE, new IntPtr(exStyle));
    }

    public void UpdateFromSnapshot(WindowTrackingSnapshot snapshot)
    {
        bool targetEligible = _isEnabledByUser
                              && snapshot.State == WindowTrackState.Tracking
                              && snapshot.ClientBoundsScreenPhysical.Width > 0
                              && snapshot.ClientBoundsScreenPhysical.Height > 0;

        if (!targetEligible)
        {
            if (IsVisible)
            {
                Hide();
            }

            return;
        }

        bool shouldBeTopmost = snapshot.IsForeground || IsMouseOver;

        if (!IsVisible)
        {
            Show();
        }

        if (_overlayHandle == IntPtr.Zero)
        {
            _overlayHandle = new WindowInteropHelper(this).Handle;
        }

        if (_overlayHandle == IntPtr.Zero)
        {
            return;
        }

        // Compute overlay position in physical screen pixels so multi-monitor DPI changes stay aligned.
        uint dpi = snapshot.Dpi;
        int overlayWidthPx = (int)Math.Round(DpiCoordinateMapper.DipToPhysical(Width, dpi));
        int overlayHeightPx = (int)Math.Round(DpiCoordinateMapper.DipToPhysical(Height, dpi));
        int marginRightPx = (int)Math.Round(DpiCoordinateMapper.DipToPhysical(MarginRightDip, dpi));
        int marginTopPx = (int)Math.Round(DpiCoordinateMapper.DipToPhysical(MarginTopDip, dpi));

        RectInfo client = snapshot.ClientBoundsScreenPhysical;
        int targetX = client.Right - overlayWidthPx - marginRightPx;
        int targetY = client.Top + marginTopPx;

        IntPtr zOrder = shouldBeTopmost ? NativeMethods.HWND_TOPMOST : NativeMethods.HWND_NOTOPMOST;
        Topmost = shouldBeTopmost;

        NativeMethods.SetWindowPos(
            _overlayHandle,
            zOrder,
            targetX,
            targetY,
            overlayWidthPx,
            overlayHeightPx,
            NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
    }

    private void FloatingCaptureButton_Click(object sender, RoutedEventArgs e)
    {
        CaptureRequested?.Invoke();
    }
}
