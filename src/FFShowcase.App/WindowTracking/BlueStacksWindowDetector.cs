using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace FFShowcase.App.WindowTracking;

public sealed class BlueStacksWindowDetector
{
    private static readonly string[] ProcessHints =
    [
        "bluestacks",
        "hd-player",
        "hd-frontend",
        "hd-agent",
        "nxt"
    ];

    private static readonly string[] TitleHints =
    [
        "bluestacks",
        "free fire",
        "app player"
    ];

    private static readonly string[] ClassHints =
    [
        "bluestacks",
        "qt5",
        "qt6",
        "renderwindow"
    ];

    public IReadOnlyList<WindowCandidate> EnumerateTopLevelWindows(bool includeAllVisible = false)
    {
        var results = new List<WindowCandidate>();
        var processNameCache = new Dictionary<int, string>();
        int currentProcessId = Environment.ProcessId;

        NativeMethods.EnumWindows((hWnd, _) =>
        {
            bool isVisible = NativeMethods.IsWindowVisible(hWnd);
            if (!isVisible)
            {
                return true;
            }

            NativeMethods.GetWindowThreadProcessId(hWnd, out uint rawPid);
            int pid = (int)rawPid;
            if (pid == currentProcessId)
            {
                return true;
            }

            string title = GetWindowTitle(hWnd);
            string className = GetWindowClassName(hWnd);
            string processName = GetProcessNameSafe(pid, processNameCache);
            bool isMinimized = NativeMethods.IsIconic(hWnd);
            IntPtr ownerHandle = NativeMethods.GetWindow(hWnd, NativeMethods.GW_OWNER);

            RectInfo windowBounds = GetWindowBounds(hWnd);
            RectInfo clientBoundsScreen = GetClientBoundsInScreenCoordinates(hWnd);

            (bool isLikely, string reason) = EvaluateBlueStacksLikelihood(title, className, processName);

            if (!includeAllVisible && !isLikely)
            {
                return true;
            }

            results.Add(new WindowCandidate
            {
                Handle = hWnd,
                Title = title,
                ClassName = className,
                ProcessId = pid,
                ProcessName = processName,
                IsVisible = isVisible,
                IsMinimized = isMinimized,
                OwnerHandle = ownerHandle,
                WindowBounds = windowBounds,
                ClientBoundsScreen = clientBoundsScreen,
                IsLikelyBlueStacks = isLikely,
                MatchReason = reason
            });

            return true;
        }, IntPtr.Zero);

        return results
            .OrderByDescending(w => w.IsLikelyBlueStacks)
            .ThenBy(w => w.HasOwner)
            .ThenByDescending(w => w.ClientBoundsScreen.Width * w.ClientBoundsScreen.Height)
            .ThenBy(w => w.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static (bool IsLikely, string Reason) EvaluateBlueStacksLikelihood(
        string title,
        string className,
        string processName)
    {
        var reasons = new List<string>();

        if (ContainsAny(processName, ProcessHints, out string? processHint))
        {
            reasons.Add($"process~{processHint}");
        }

        if (ContainsAny(title, TitleHints, out string? titleHint))
        {
            reasons.Add($"title~{titleHint}");
        }

        if (ContainsAny(className, ClassHints, out string? classHint))
        {
            reasons.Add($"class~{classHint}");
        }

        bool isLikely = reasons.Count > 0;
        return (isLikely, isLikely ? string.Join(", ", reasons) : "no heuristic match");
    }

    private static bool ContainsAny(string value, string[] hints, out string? matchedHint)
    {
        if (!string.IsNullOrEmpty(value))
        {
            foreach (string hint in hints)
            {
                if (value.Contains(hint, StringComparison.OrdinalIgnoreCase))
                {
                    matchedHint = hint;
                    return true;
                }
            }
        }

        matchedHint = null;
        return false;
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

    private static string GetWindowClassName(IntPtr hWnd)
    {
        var buffer = new StringBuilder(256);
        int length = NativeMethods.GetClassName(hWnd, buffer, buffer.Capacity);
        return length > 0 ? buffer.ToString() : string.Empty;
    }

    private static string GetProcessNameSafe(int pid, Dictionary<int, string> cache)
    {
        if (cache.TryGetValue(pid, out string? cached))
        {
            return cached;
        }

        string name;
        try
        {
            using var process = Process.GetProcessById(pid);
            name = process.ProcessName;
        }
        catch (ArgumentException)
        {
            name = "<exited>";
        }
        catch (InvalidOperationException)
        {
            name = "<exited>";
        }
        catch (Win32Exception)
        {
            name = "<access denied>";
        }

        cache[pid] = name;
        return name;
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
