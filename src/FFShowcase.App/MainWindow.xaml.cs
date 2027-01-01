using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using FFShowcase.App.Capture;
using FFShowcase.App.Diagnostics;
using FFShowcase.App.Overlay;
using FFShowcase.App.WindowTracking;

namespace FFShowcase.App;

public partial class MainWindow : Window
{
    private readonly BlueStacksWindowDetector _detector = new();
    private readonly WindowTracker _tracker;
    private readonly OverlayWindow _overlayWindow;
    private readonly LocalLogger _logger = new();

    private IReadOnlyList<WindowCandidate> _currentWindows = Array.Empty<WindowCandidate>();
    private WindowCandidate? _confirmedTarget;
    private WindowTrackState _lastLoggedState = WindowTrackState.Detached;
    private uint _lastLoggedDpi;
    private IntPtr _lastLoggedHandle;
    private bool _captureInProgress;

    public MainWindow()
    {
        InitializeComponent();
        _tracker = new WindowTracker(_detector);
        _tracker.StateChanged += Tracker_StateChanged;

        _overlayWindow = new OverlayWindow();
        _overlayWindow.CaptureRequested += OverlayWindow_CaptureRequested;

        _logger.Info("App started (Milestone 5 — Capture spike).");
        RefreshWindows();
    }

    protected override void OnClosed(EventArgs e)
    {
        _tracker.StateChanged -= Tracker_StateChanged;
        _tracker.StopTracking();

        _overlayWindow.CaptureRequested -= OverlayWindow_CaptureRequested;
        _overlayWindow.Close();

        base.OnClosed(e);
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshWindows();
    }

    private void ShowAllCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        RefreshWindows();
    }

    private void WindowsDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (WindowsDataGrid.SelectedItem is WindowCandidate selected)
        {
            SelectedSummaryText.Text =
                $"Selected: {selected.Title} | {selected.ProcessName} (PID {selected.ProcessId}) | " +
                $"Class {selected.ClassName} | HWND {selected.HandleHex} | Client {selected.ClientBoundsScreen}";
            ConfirmTargetButton.IsEnabled = true;
        }
        else
        {
            SelectedSummaryText.Text = "Selected window: (none)";
            ConfirmTargetButton.IsEnabled = false;
        }
    }

    private void ConfirmTargetButton_Click(object sender, RoutedEventArgs e)
    {
        if (WindowsDataGrid.SelectedItem is not WindowCandidate selected)
        {
            return;
        }

        _confirmedTarget = selected;
        ConfirmedTargetText.Text =
            $"Confirmed target: {selected.Title} | {selected.ProcessName} (PID {selected.ProcessId}) | HWND {selected.HandleHex}";
        StatusTextBlock.Text = $"Target confirmed. Live tracking started. Log file: {_logger.LogFilePath}";
        _logger.Info($"TARGET CONFIRMED: {selected.ToLogSummary()}");

        StopTrackingButton.IsEnabled = true;
        _tracker.StartTracking(selected);
    }

    private void StopTrackingButton_Click(object sender, RoutedEventArgs e)
    {
        _tracker.StopTracking();
        StopTrackingButton.IsEnabled = false;
        StatusTextBlock.Text = $"Stopped tracking. Log file: {_logger.LogFilePath}";
        _logger.Info("Tracking stopped by user.");
    }

    private void ShowOverlayCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        _overlayWindow.IsEnabledByUser = ShowOverlayCheckBox.IsChecked == true;
        if (_tracker.CurrentSnapshot is WindowTrackingSnapshot snapshot)
        {
            _overlayWindow.UpdateFromSnapshot(snapshot);
        }
    }

    private async void OverlayWindow_CaptureRequested()
    {
        if (_captureInProgress)
        {
            return;
        }

        if (_tracker.CurrentSnapshot is not { State: WindowTrackState.Tracking } snapshot)
        {
            StatusTextBlock.Text = "Capture skipped: no tracked BlueStacks window (confirm a target first).";
            _logger.Info("CAPTURE SKIPPED: target not in Tracking state.");
            return;
        }

        _captureInProgress = true;
        try
        {
            StatusTextBlock.Text = "Capturing...";
            CaptureResult result = await WindowCaptureService.CaptureWindowAsync(snapshot.Handle);

            string context = $"HWND={snapshot.HandleHex} DPI={snapshot.Dpi} " +
                             $"WindowPx={snapshot.WindowBoundsPhysical.FormatBounds()} " +
                             $"ClientPx={snapshot.ClientBoundsScreenPhysical.FormatBounds()}";
            if (result.Success)
            {
                StatusTextBlock.Text = $"{result.Message}: {result.FilePath}";
                _logger.Info($"CAPTURE OK: {result.Width}x{result.Height} Blank={result.LooksBlank} File={result.FilePath} {context}");
            }
            else
            {
                StatusTextBlock.Text = $"Capture failed: {result.Message}";
                _logger.Error($"CAPTURE FAILED: {result.Message} {context}");
            }
        }
        finally
        {
            _captureInProgress = false;
        }
    }

    private void Tracker_StateChanged(WindowTrackingSnapshot snapshot)
    {
        _overlayWindow.UpdateFromSnapshot(snapshot);

        TrackingStateText.Text = snapshot.IsReattached
            ? $"Tracking state: {snapshot.State} (reattached {snapshot.HandleHex})"
            : $"Tracking state: {snapshot.State} ({snapshot.HandleHex})";

        TrackingDpiText.Text = snapshot.State == WindowTrackState.Detached
            ? "DPI / Scale: -"
            : $"DPI / Scale: {snapshot.Dpi} DPI ({snapshot.ScalePercent}%)";

        TrackingClientPxText.Text = snapshot.State is WindowTrackState.Detached or WindowTrackState.Lost
            ? "Client Rect (physical px): -"
            : $"Client Rect (physical px): {snapshot.ClientBoundsScreenPhysical}";

        TrackingClientDipText.Text = snapshot.State is WindowTrackState.Detached or WindowTrackState.Lost
            ? "Client Rect (WPF DIPs): -"
            : $"Client Rect (WPF DIPs): {snapshot.ClientBoundsDip}";

        TrackingWindowPxText.Text = snapshot.State is WindowTrackState.Detached or WindowTrackState.Lost
            ? "Window Rect (physical px): -"
            : $"Window Rect (physical px): {snapshot.WindowBoundsPhysical}";

        TrackingMetaText.Text = snapshot.State == WindowTrackState.Detached
            ? "Foreground: - | Updated: -"
            : $"Foreground: {(snapshot.IsForeground ? "Yes" : "No")} | Updated: {snapshot.UpdatedAt:HH:mm:ss.fff}";

        if (snapshot.IsReattached)
        {
            ConfirmedTargetText.Text =
                $"Confirmed target: {snapshot.Title} | {snapshot.ProcessName} (PID {snapshot.ProcessId}) | HWND {snapshot.HandleHex} (reattached)";
            _logger.Info($"TARGET REATTACHED: {snapshot.ToLogSummary()}");
        }
        else if (snapshot.State != _lastLoggedState
                 || snapshot.Dpi != _lastLoggedDpi
                 || snapshot.Handle != _lastLoggedHandle)
        {
            _logger.Info(snapshot.ToLogSummary());
        }

        _lastLoggedState = snapshot.State;
        _lastLoggedDpi = snapshot.Dpi;
        _lastLoggedHandle = snapshot.Handle;
    }

    private void LogSnapshotButton_Click(object sender, RoutedEventArgs e)
    {
        LogCurrentSnapshot("Manual snapshot");
        StatusTextBlock.Text = $"Logged {_currentWindows.Count} window(s) to {_logger.LogFilePath}";
    }

    private void OpenLogsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_logger.LogDirectory);
            Process.Start(new ProcessStartInfo("explorer.exe", _logger.LogDirectory)
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _logger.Error("Failed to open log folder.", ex);
            MessageBox.Show(
                $"Could not open log folder:\n{_logger.LogDirectory}\n\n{ex.Message}",
                "FF Showcase",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void RefreshWindows()
    {
        bool showAll = ShowAllCheckBox.IsChecked == true;
        IntPtr? previouslySelectedHandle = (WindowsDataGrid.SelectedItem as WindowCandidate)?.Handle;

        try
        {
            _currentWindows = _detector.EnumerateTopLevelWindows(includeAllVisible: showAll);
            WindowsDataGrid.ItemsSource = _currentWindows;

            if (previouslySelectedHandle is IntPtr handle)
            {
                WindowCandidate? match = _currentWindows.FirstOrDefault(w => w.Handle == handle);
                if (match is not null)
                {
                    WindowsDataGrid.SelectedItem = match;
                }
            }

            int candidateCount = _currentWindows.Count(w => w.IsLikelyBlueStacks);
            if (_currentWindows.Count == 0 && !showAll)
            {
                StatusTextBlock.Text =
                    "No likely BlueStacks windows found. Start BlueStacks or enable 'Show all visible top-level windows'. " +
                    $"Log: {_logger.LogFilePath}";
            }
            else
            {
                StatusTextBlock.Text =
                    $"Showing {_currentWindows.Count} window(s) ({candidateCount} likely BlueStacks candidate(s)). " +
                    $"Log: {_logger.LogFilePath}";
            }

            LogCurrentSnapshot(showAll ? "Refresh (all visible)" : "Refresh (candidates only)");
        }
        catch (Exception ex)
        {
            _logger.Error("Failed to enumerate windows.", ex);
            StatusTextBlock.Text = $"Error enumerating windows: {ex.Message}";
        }
    }

    private void LogCurrentSnapshot(string reason)
    {
        _logger.Info($"--- {reason}: {_currentWindows.Count} window(s) ---");
        foreach (WindowCandidate window in _currentWindows)
        {
            _logger.Info(window.ToLogSummary());
        }
    }
}
