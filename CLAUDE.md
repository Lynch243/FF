# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project overview

FF Showcase is a local-first Windows desktop app (C# / WPF / .NET 10) that attaches a floating overlay to a running BlueStacks window, captures user-requested screenshots, and renders Free Fire account showcase posters from JSON-driven templates. See `README.md` for the project summary, `PRD.md` for product scope and acceptance criteria, and `TECH_STACK.md` for the architecture and milestone sequence — read all three before implementing a feature.

The app is Windows-only (`net10.0-windows`, WPF, Win32 P/Invoke) and cannot be built or run on this (macOS) machine; `dotnet` is not installed here. Treat build/run verification as something the human does on a Windows box — describe the commands below rather than executing them.

## Hard boundary — do not cross

The app must never modify game files, read/write process memory, intercept packets, call game APIs, automate gameplay, or touch Garena credentials. Capture happens only on explicit user action via the overlay button. Any feature request that implies automated gameplay or memory/network access to Free Fire is out of scope — flag it instead of implementing it.

## Commands

```bash
dotnet build FFShowcase.sln              # build the solution
dotnet run --project src/FFShowcase.App  # run the WPF app
```

There are no tests yet (xUnit is planned per `TECH_STACK.md` but not added — do not add a test project speculatively; add it only when a milestone needs it).

## Current state vs. planned structure

The solution is currently a single project, `src/FFShowcase.App`, with detector/tracker/overlay code living directly inside it. `TECH_STACK.md` §3 describes a target multi-project split (`FFShowcase.Core`, `FFShowcase.WindowTracking`, `FFShowcase.Capture`, `FFShowcase.ImageProcessing`, `FFShowcase.Renderer`) — per that doc, do not split into projects preemptively; keep everything in `FFShowcase.App` until a working vertical slice proves the boundaries.

Progress is tracked as milestones (see `TECH_STACK.md` §6 and `PRD.md` §12). As of this writing the app has completed through **Milestone 4 — Overlay** (window diagnostics UI, live tracking, floating overlay with click-through transparency). Milestone 5 (Windows Graphics Capture spike) is **written but unverified**: `Capture/WindowCaptureService.cs` grabs one full-window frame via WGC and saves a PNG to `%LOCALAPPDATA%/FFShowcase/captures/`, wired from `OverlayWindow.CaptureRequested` in `MainWindow`. It has never been built or run against real BlueStacks — treat M5 as open until the human confirms a non-black PNG. Client-area cropping is deferred. Milestone 6 and beyond are not implemented. Work one milestone at a time and check which milestone is current before starting a feature.

## Architecture

### Window detection and tracking (`WindowTracking/`)

- `BlueStacksWindowDetector` — enumerates top-level visible windows via `EnumWindows`/P-Invoke (`NativeMethods.cs`) and scores each as a likely BlueStacks window using combined hints on process name, window title, and window class (see `ProcessHints`/`TitleHints`/`ClassHints`). It deliberately does not hardcode a single exe/class — BlueStacks versions differ — and returns `WindowCandidate` with a human-readable `MatchReason`.
- `WindowTracker` — polls the confirmed target window on a `DispatcherTimer` (100ms default), computing window/client rects, DPI, foreground state, and visibility/minimized state into a `WindowTrackingSnapshot`, raised via `StateChanged`. If the handle disappears it periodically (`ReattachIntervalTicks`) tries to re-find a replacement window matching the same process/class via `TryFindReplacementWindow`, so a BlueStacks restart doesn't permanently lose tracking. Snapshots are only re-emitted when `IsMeaningfulChangeFrom` the previous one (or `forceEmit`) to avoid flooding the UI/log.
- `DpiCoordinateMapper` — the single place that converts between coordinate spaces: Win32 physical pixels, WPF DIPs, and normalized `[0..1]` client-relative coordinates (the latter is how calibration presets will be stored, per `PRD.md` FR-3, so presets survive different BlueStacks resolutions/DPI). Do not mix physical pixels and WPF DIPs elsewhere without going through this mapper.

### Overlay (`Overlay/`)

`OverlayWindow` is a separate transparent WPF window, not a child control of `MainWindow`. It:
- Sets `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW` on its `HWND` (via P/Invoke, in `SourceInitialized`) so it never steals keyboard focus from BlueStacks or appears in Alt+Tab.
- Repositions itself in *physical pixels* on every `WindowTrackingSnapshot` (`UpdateFromSnapshot`), anchoring to the tracked client rect's top-right corner, converting its own DIP size/margins to physical px via `DpiCoordinateMapper` first.
- Hides itself whenever the target isn't `Tracking` (minimized/hidden/lost) or the user disabled it, and only raises itself topmost when BlueStacks is foreground or the mouse is over the overlay — it should not force itself above unrelated apps otherwise.

### Main window (`MainWindow.xaml.cs`)

Acts as the diagnostic/control surface: lists window candidates (`BlueStacksWindowDetector`), lets the user confirm a target, starts/stops `WindowTracker`, toggles the overlay, and renders live tracking info (state, DPI/scale, physical/DIP rects, foreground). It also owns `LocalLogger` and logs state transitions (not every poll tick) to `%LOCALAPPDATA%/FFShowcase/logs/diagnostics-yyyy-MM-dd.log`.

### Diagnostics (`Diagnostics/LocalLogger.cs`)

Minimal timestamped file logger under `%LOCALAPPDATA%/FFShowcase/logs/`. Swallows its own write failures so logging can never crash the UI. This is intentionally simple (no `Microsoft.Extensions.Logging` yet) — don't upgrade it until a milestone needs structured logging.

## Working conventions (from `TECH_STACK.md` §7)

- Keep coordinate spaces explicit: physical screen pixels, WPF DIPs, and normalized `[0..1]`. Convert at the boundary using `DpiCoordinateMapper`, never ad hoc.
- Avoid adding packages/projects ahead of the milestone that needs them (OpenCvSharp, SkiaSharp, SQLite, xUnit are all deferred).
- Don't claim a capture/rendering feature works unless it has actually been built and tested on real BlueStacks — label anything unverified as such, since GPU-rendered capture (Windows Graphics Capture) is an explicit technical risk (`PRD.md` §10), not an assumed-solved problem.
