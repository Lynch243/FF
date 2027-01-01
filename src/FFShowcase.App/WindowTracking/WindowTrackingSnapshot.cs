namespace FFShowcase.App.WindowTracking;

public enum WindowTrackState
{
    Detached,
    Tracking,
    Minimized,
    Hidden,
    Lost
}

public sealed class WindowTrackingSnapshot
{
    public required WindowTrackState State { get; init; }
    public required IntPtr Handle { get; init; }
    public string HandleHex => Handle == IntPtr.Zero ? "-" : $"0x{Handle.ToInt64():X}";
    public required string Title { get; init; }
    public required string ProcessName { get; init; }
    public required int ProcessId { get; init; }
    public required string ClassName { get; init; }
    public required RectInfo WindowBoundsPhysical { get; init; }
    public required RectInfo ClientBoundsScreenPhysical { get; init; }
    public required DipRect ClientBoundsDip { get; init; }
    public required uint Dpi { get; init; }
    public int ScalePercent => DpiCoordinateMapper.GetScalePercent(Dpi);
    public required bool IsForeground { get; init; }
    public required bool IsReattached { get; init; }
    public required DateTime UpdatedAt { get; init; }

    public bool IsMeaningfulChangeFrom(WindowTrackingSnapshot? previous)
    {
        if (previous is null)
        {
            return true;
        }

        return State != previous.State
               || Handle != previous.Handle
               || Title != previous.Title
               || WindowBoundsPhysical != previous.WindowBoundsPhysical
               || ClientBoundsScreenPhysical != previous.ClientBoundsScreenPhysical
               || Dpi != previous.Dpi
               || IsForeground != previous.IsForeground
               || IsReattached != previous.IsReattached;
    }

    public string ToLogSummary()
    {
        return $"[Track:{State}] HWND={HandleHex} PID={ProcessId} Process={ProcessName} " +
               $"DPI={Dpi} ({ScalePercent}%) Foreground={IsForeground} Reattached={IsReattached} " +
               $"ClientPx={ClientBoundsScreenPhysical.FormatBounds()} ClientDip={ClientBoundsDip} " +
               $"WindowPx={WindowBoundsPhysical.FormatBounds()} Title=\"{Title}\"";
    }
}
