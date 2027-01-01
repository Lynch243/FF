namespace FFShowcase.App.WindowTracking;

public readonly record struct RectInfo(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;

    public string FormatBounds() => $"{Left},{Top} ({Width}x{Height})";

    public override string ToString() => FormatBounds();
}

public sealed class WindowCandidate
{
    public required IntPtr Handle { get; init; }
    public string HandleHex => $"0x{Handle.ToInt64():X}";
    public required string Title { get; init; }
    public required string ClassName { get; init; }
    public required int ProcessId { get; init; }
    public required string ProcessName { get; init; }
    public required bool IsVisible { get; init; }
    public required bool IsMinimized { get; init; }
    public required IntPtr OwnerHandle { get; init; }
    public bool HasOwner => OwnerHandle != IntPtr.Zero;
    public string OwnerHandleHex => HasOwner ? $"0x{OwnerHandle.ToInt64():X}" : "-";
    public required RectInfo WindowBounds { get; init; }
    public required RectInfo ClientBoundsScreen { get; init; }
    public required bool IsLikelyBlueStacks { get; init; }
    public required string MatchReason { get; init; }

    public string MatchLabel => IsLikelyBlueStacks ? "Candidate" : "Other";

    public string ToLogSummary()
    {
        return $"[{MatchLabel}] HWND={HandleHex} PID={ProcessId} Process={ProcessName} " +
               $"Class={ClassName} Title=\"{Title}\" Visible={IsVisible} Minimized={IsMinimized} " +
               $"Owner={OwnerHandleHex} Window={WindowBounds.FormatBounds()} " +
               $"ClientScreen={ClientBoundsScreen.FormatBounds()} Reason=\"{MatchReason}\"";
    }
}
