# FF Showcase — Technical Stack and Architecture

**Version:** 0.1  
**Purpose:** Implementation baseline for Cursor-assisted development  
**Target:** Windows 10/11 x64, BlueStacks

---

## 1. Recommended stack

| Area | Recommendation | Reason |
|---|---|---|
| Language | C# | Strong Windows desktop and Win32 interop support |
| Runtime | .NET 10 LTS | Long-term support baseline |
| Desktop UI | WPF | Mature Windows desktop framework; straightforward window styling and binding |
| IDE | Visual Studio Community or Cursor | Visual Studio for Windows SDK/build tooling; Cursor for AI-assisted editing |
| Windows integration | Win32 P/Invoke | Window discovery, client rectangles, styles, DPI, foreground state |
| Window capture | Windows Graphics Capture (WGC) | Primary candidate for capturing a specific window |
| Image processing | OpenCvSharp or SkiaSharp | Use OpenCvSharp for image analysis/cropping; SkiaSharp for drawing/rendering |
| Configuration | JSON | Human-readable calibration and template configuration |
| Local metadata | SQLite (later) | Add when sessions, templates, and settings need structured persistence |
| Logging | Microsoft.Extensions.Logging + local file provider | Structured local diagnostics |
| Tests | xUnit | Unit tests for coordinate math, configuration, and image logic |
| Version control | Git | Change history and safe rollback |

### Keep the first prototype small

Do not add every package on day one.

For Prototype 001, begin with:
- WPF and .NET 10.
- Win32 P/Invoke for window detection and tracking.
- A capture spike using Windows Graphics Capture.
- Basic PNG saving.

Add OpenCvSharp, SkiaSharp, SQLite, and xUnit only when the relevant milestone needs them.

## 2. Important technical decisions

### 2.1 Window tracking

Use Win32 APIs to:
- Enumerate top-level windows.
- Inspect window title, class name, process ID, visibility, and owner relationships.
- Identify the correct BlueStacks window using observed runtime evidence.
- Read the client rectangle and convert client coordinates to screen coordinates.
- Track move, resize, minimize, restore, and handle replacement.

Do not hardcode one BlueStacks executable name or window class as the only detection mechanism. BlueStacks versions can differ. Build a diagnostic mode that lists candidate windows and their properties.

Potential APIs:
- `EnumWindows`
- `GetWindowThreadProcessId`
- `IsWindowVisible`
- `IsIconic`
- `GetClientRect`
- `ClientToScreen`
- `GetWindowRect`
- `GetForegroundWindow`
- `GetWindowLongPtr`
- `SetWindowPos`

### 2.2 DPI awareness

- Declare Per-Monitor DPI Awareness V2 in the application manifest where supported.
- Keep coordinate spaces explicit in code: physical screen pixels, client coordinates, and normalized coordinates.
- Convert coordinates at the boundary of each operation.
- Do not mix WPF device-independent units with Win32 physical pixels without an explicit conversion.
- Test 100%, 125%, and 150% scaling, plus moving the emulator between monitors with different scaling.

### 2.3 Overlay behavior

- Use a separate transparent WPF window for the floating control.
- Keep the actual button interactive.
- Make only transparent/non-control regions click-through; do not make the entire overlay click-through.
- Use topmost behavior carefully and only while the target BlueStacks window is eligible.
- Hide on minimize and re-evaluate attachment when BlueStacks restores or recreates its window.
- Avoid stealing keyboard focus from BlueStacks when the user is not interacting with the overlay.

### 2.4 Screen capture

Primary candidate: Windows Graphics Capture (WGC) targeting the BlueStacks window.

Capture is a technical risk, not an assumed solved feature:
- Test with the actual BlueStacks version and GPU configuration.
- Verify that the captured frame contains the game content, not a black frame or only a shell surface.
- Handle resize and window recreation.
- Decide whether the desired capture includes the full window or only the client area.
- Crop to client content using verified coordinate transforms.

`PrintWindow` may be evaluated as an experiment, but must not be treated as a guaranteed fallback for GPU-rendered content.

### 2.5 Image processing

When needed:
- OpenCvSharp: crop, resize, pixel statistics, perceptual hash implementation or supporting operations.
- SkiaSharp: deterministic poster drawing and PNG encoding.

Keep image processing away from the UI thread. Avoid loading every full-resolution image into memory at once if a session becomes large.

### 2.6 Template engine

Use a JSON schema describing:
- Canvas size.
- Background.
- Sections and ordering.
- Grid dimensions.
- Tile aspect ratio and spacing.
- Text styles.
- Logo, QR, and watermark placement.
- Overflow rules.

The renderer should consume a template model and a poster data model. It should not contain hardcoded logic for each of the ten variants.

### 2.7 Local data

For the first prototype, simple JSON settings and folders are enough.

Possible later local structure:

```text
%LOCALAPPDATA%/
  FFShowcase/
    settings/
      appsettings.json
      calibration.json
    sessions/
      session-2027-01-01/
        captures/
        tiles/
        exports/
    logs/
```

Use SQLite only when session metadata, template catalog, or searchable capture history requires it.

---

## 3. Suggested solution structure

Start with one WPF application project. Split into projects when code boundaries become clear; do not create a large empty multi-project solution on day one.

Target structure after the first few milestones:

```text
FFShowcase/
├── FFShowcase.sln
├── src/
│   ├── FFShowcase.App/
│   │   ├── App.xaml
│   │   ├── MainWindow.xaml
│   │   ├── Overlay/
│   │   ├── Views/
│   │   └── ViewModels/
│   ├── FFShowcase.Core/
│   │   ├── Models/
│   │   ├── Interfaces/
│   │   └── Configuration/
│   ├── FFShowcase.WindowTracking/
│   │   ├── BlueStacksWindowDetector.cs
│   │   ├── WindowTracker.cs
│   │   └── DpiCoordinateMapper.cs
│   ├── FFShowcase.Capture/
│   │   ├── WindowCaptureService.cs
│   │   └── CaptureResult.cs
│   ├── FFShowcase.ImageProcessing/
│   │   ├── GridCropper.cs
│   │   └── DuplicateDetector.cs
│   └── FFShowcase.Renderer/
│       ├── TemplateRenderer.cs
│       └── PngExporter.cs
├── templates/
├── assets/
├── tests/
└── docs/
```

For Prototype 001, it is acceptable to keep detector and capture code in the WPF project until the behavior is proven. Refactor only after the first working vertical slice.

## 4. Prototype 001 architecture

```text
WPF Application
    |
    +-- BlueStacksWindowDetector
    |       |
    |       +-- Enumerate candidate windows
    |       +-- Select target window
    |
    +-- WindowTracker
    |       |
    |       +-- Read client rectangle
    |       +-- Detect move/resize/minimize/restore
    |
    +-- OverlayWindow
    |       |
    |       +-- Position floating button
    |       +-- Hide/show based on target state
    |       +-- Handle button click
    |
    +-- WindowCaptureService
            |
            +-- Capture target window
            +-- Validate captured frame
            +-- Save PNG locally
```

## 5. Prototype 001 acceptance criteria

1. App launches without errors.
2. App can list candidate BlueStacks windows with title, process ID, class name, and window handle.
3. User can select or confirm the target BlueStacks window.
4. Overlay appears at a defined position relative to the target client area.
5. Overlay follows move and resize.
6. Overlay hides when BlueStacks is minimized.
7. Overlay reattaches after restore or window-handle replacement.
8. Clicking the button captures the target window and saves a timestamped PNG.
9. Capture failures are shown clearly and written to a local log.
10. No game memory, packets, credentials, or game APIs are accessed.

## 6. Development sequence

### Milestone 1 — Empty WPF shell
- Create solution and app.
- Add a basic main window.
- Confirm build and launch.

### Milestone 2 — Window diagnostics
- Enumerate top-level windows.
- Display candidate BlueStacks windows.
- Log process ID, title, class name, and bounds.
- Confirm the correct target manually.

### Milestone 3 — Window tracking
- Track client rectangle.
- Handle move, resize, minimize, and restore.
- Add DPI-aware coordinate conversion.

### Milestone 4 — Overlay
- Create a small transparent floating control.
- Keep the button clickable.
- Make non-control transparent regions click-through.
- Align with the BlueStacks client rectangle.

### Milestone 5 — Capture spike
- Test Windows Graphics Capture against BlueStacks.
- Save a PNG.
- Verify actual game content is present.
- Record limitations and tested configurations.

### Milestone 6 — Integrate capture button
- Wire the overlay button to capture.
- Save to a known local folder.
- Show success/failure feedback.

---

## 7. Cursor working agreement

Cursor should:
- Read `PRD.md`, `TECH_STACK.md`, and this rule file before implementing features.
- Work on one milestone at a time.
- Explain changes in beginner-friendly language.
- List files created or modified.
- Provide exact commands to build and run.
- Build after meaningful changes and fix errors before moving on.
- Avoid unnecessary packages and architecture.
- Ask before introducing a major dependency or changing the stack.
- Never claim a feature works unless it has been built and tested or clearly label it as unverified.
- Keep all game interaction out of scope.

The human developer should:
- Run the app after each milestone.
- Share the exact error message when something fails.
- Keep Git commits after working milestones.
- Test with the actual BlueStacks setup early, not only with mock windows.
