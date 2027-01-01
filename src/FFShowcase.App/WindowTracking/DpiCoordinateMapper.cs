namespace FFShowcase.App.WindowTracking;

public readonly record struct NormalizedRect(double X, double Y, double Width, double Height)
{
    public override string ToString() => $"{X:P1},{Y:P1} ({Width:P1}x{Height:P1})";
}

public readonly record struct DipRect(double Left, double Top, double Width, double Height)
{
    public override string ToString() => $"{Left:F1},{Top:F1} ({Width:F1}x{Height:F1} DIP)";
}

/// <summary>
/// Explicit conversions between Win32 physical pixels, WPF device-independent pixels (DIPs),
/// window client coordinates, and normalized [0..1] coordinates.
/// </summary>
public static class DpiCoordinateMapper
{
    public const double DefaultDpi = 96.0;

    public static uint GetWindowDpi(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero)
        {
            return (uint)DefaultDpi;
        }

        try
        {
            uint dpi = NativeMethods.GetDpiForWindow(hWnd);
            return dpi > 0 ? dpi : (uint)DefaultDpi;
        }
        catch (EntryPointNotFoundException)
        {
            return (uint)DefaultDpi;
        }
        catch (DllNotFoundException)
        {
            return (uint)DefaultDpi;
        }
    }

    public static double GetScaleFactor(uint dpi)
    {
        uint safeDpi = dpi > 0 ? dpi : (uint)DefaultDpi;
        return safeDpi / DefaultDpi;
    }

    public static int GetScalePercent(uint dpi) => (int)Math.Round(GetScaleFactor(dpi) * 100.0);

    public static double PhysicalToDip(double physicalValue, uint dpi)
    {
        return physicalValue / GetScaleFactor(dpi);
    }

    public static double DipToPhysical(double dipValue, uint dpi)
    {
        return dipValue * GetScaleFactor(dpi);
    }

    public static DipRect PhysicalRectToDip(RectInfo physicalRect, uint dpi)
    {
        double scale = GetScaleFactor(dpi);
        return new DipRect(
            physicalRect.Left / scale,
            physicalRect.Top / scale,
            physicalRect.Width / scale,
            physicalRect.Height / scale);
    }

    public static RectInfo ClientToScreen(RectInfo clientBoundsScreen, RectInfo clientRelativeRect)
    {
        return new RectInfo(
            clientBoundsScreen.Left + clientRelativeRect.Left,
            clientBoundsScreen.Top + clientRelativeRect.Top,
            clientBoundsScreen.Left + clientRelativeRect.Right,
            clientBoundsScreen.Top + clientRelativeRect.Bottom);
    }

    public static RectInfo ScreenToClient(RectInfo clientBoundsScreen, RectInfo screenRect)
    {
        return new RectInfo(
            screenRect.Left - clientBoundsScreen.Left,
            screenRect.Top - clientBoundsScreen.Top,
            screenRect.Right - clientBoundsScreen.Left,
            screenRect.Bottom - clientBoundsScreen.Top);
    }

    public static NormalizedRect ClientRectToNormalized(RectInfo clientRelativeRect, int clientWidth, int clientHeight)
    {
        if (clientWidth <= 0 || clientHeight <= 0)
        {
            return default;
        }

        return new NormalizedRect(
            (double)clientRelativeRect.Left / clientWidth,
            (double)clientRelativeRect.Top / clientHeight,
            (double)clientRelativeRect.Width / clientWidth,
            (double)clientRelativeRect.Height / clientHeight);
    }

    public static RectInfo NormalizedToClientRect(NormalizedRect normalized, int clientWidth, int clientHeight)
    {
        if (clientWidth <= 0 || clientHeight <= 0)
        {
            return default;
        }

        int left = (int)Math.Round(normalized.X * clientWidth);
        int top = (int)Math.Round(normalized.Y * clientHeight);
        int right = (int)Math.Round((normalized.X + normalized.Width) * clientWidth);
        int bottom = (int)Math.Round((normalized.Y + normalized.Height) * clientHeight);

        return new RectInfo(left, top, right, bottom);
    }
}
