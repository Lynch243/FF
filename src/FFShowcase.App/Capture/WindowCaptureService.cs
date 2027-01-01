using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using WinRT;

namespace FFShowcase.App.Capture;

public sealed record CaptureResult(
    bool Success,
    string Message,
    string? FilePath = null,
    int Width = 0,
    int Height = 0,
    bool LooksBlank = false);

/// <summary>
/// Milestone 5 capture spike: grabs ONE frame of a top-level window via Windows Graphics Capture
/// and saves it as PNG. Captures the whole window (title bar included), not only the client area —
/// cropping to the client rect is deliberately deferred until real BlueStacks output is inspected.
/// UNVERIFIED: written without a Windows machine; must be built and tested on real BlueStacks.
/// </summary>
public static class WindowCaptureService
{
    private static readonly TimeSpan FirstFrameTimeout = TimeSpan.FromSeconds(3);

    public static string CaptureDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FFShowcase",
        "captures");

    public static async Task<CaptureResult> CaptureWindowAsync(IntPtr hwnd)
    {
        try
        {
            if (!GraphicsCaptureSession.IsSupported())
            {
                return new CaptureResult(false, "Windows Graphics Capture is not supported on this system.");
            }

            GraphicsCaptureItem item = CreateItemForWindow(hwnd);
            using IDirect3DDevice device = CreateDirect3DDevice();
            using Direct3D11CaptureFramePool pool = Direct3D11CaptureFramePool.CreateFreeThreaded(
                device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 1, item.Size);
            using GraphicsCaptureSession session = pool.CreateCaptureSession(item);

            var firstFrame = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            pool.FrameArrived += (_, _) => firstFrame.TrySetResult(true);
            session.IsCursorCaptureEnabled = false;
            session.StartCapture();

            if (await Task.WhenAny(firstFrame.Task, Task.Delay(FirstFrameTimeout)) != firstFrame.Task)
            {
                return new CaptureResult(false, "No frame arrived within 3s (window minimized, or WGC returns nothing for it).");
            }

            using Direct3D11CaptureFrame? frame = pool.TryGetNextFrame();
            if (frame is null)
            {
                return new CaptureResult(false, "FrameArrived fired but TryGetNextFrame returned null.");
            }

            using SoftwareBitmap bitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface);
            bool blank = LooksBlank(bitmap);
            string path = await SavePngAsync(bitmap);

            return new CaptureResult(
                true,
                $"Saved {bitmap.PixelWidth}x{bitmap.PixelHeight} frame" + (blank ? " — WARNING: looks all black" : ""),
                path,
                bitmap.PixelWidth,
                bitmap.PixelHeight,
                blank);
        }
        catch (Exception ex)
        {
            return new CaptureResult(false, $"{ex.GetType().Name}: {ex.Message}");
        }
    }

    // Samples ~6% of pixels; "blank" = fewer than 1% of samples have any channel above 16.
    private static bool LooksBlank(SoftwareBitmap bitmap)
    {
        var buffer = new Windows.Storage.Streams.Buffer((uint)(bitmap.PixelWidth * bitmap.PixelHeight * 4));
        bitmap.CopyToBuffer(buffer);
        byte[] px = buffer.ToArray();

        int samples = 0, lit = 0;
        for (int i = 0; i + 3 < px.Length; i += 4 * 17)
        {
            samples++;
            if (px[i] > 16 || px[i + 1] > 16 || px[i + 2] > 16)
            {
                lit++;
            }
        }

        return samples == 0 || lit * 100 < samples;
    }

    private static async Task<string> SavePngAsync(SoftwareBitmap bitmap)
    {
        using var stream = new InMemoryRandomAccessStream();
        BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetSoftwareBitmap(bitmap);
        await encoder.FlushAsync();

        Directory.CreateDirectory(CaptureDirectory);
        string path = Path.Combine(CaptureDirectory, $"capture-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");
        stream.Seek(0);
        using FileStream file = File.Create(path);
        await stream.AsStreamForRead().CopyToAsync(file);
        return path;
    }

    // ---- Win32 / COM interop (no extra packages) ----

    private static GraphicsCaptureItem CreateItemForWindow(IntPtr hwnd)
    {
        const string classId = "Windows.Graphics.Capture.GraphicsCaptureItem";
        Guid interopIid = typeof(IGraphicsCaptureItemInterop).GUID;

        Marshal.ThrowExceptionForHR(WindowsCreateString(classId, classId.Length, out IntPtr hstring));
        IntPtr factory;
        try
        {
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(hstring, ref interopIid, out factory));
        }
        finally
        {
            WindowsDeleteString(hstring);
        }

        var interop = (IGraphicsCaptureItemInterop)Marshal.GetObjectForIUnknown(factory);
        Marshal.Release(factory);

        Guid itemIid = new("79C3F95B-31F7-4EC2-A464-632EF5D30760"); // IGraphicsCaptureItem
        IntPtr itemPtr = interop.CreateForWindow(hwnd, ref itemIid);
        try
        {
            return GraphicsCaptureItem.FromAbi(itemPtr);
        }
        finally
        {
            Marshal.Release(itemPtr);
        }
    }

    private static IDirect3DDevice CreateDirect3DDevice()
    {
        const int D3D_DRIVER_TYPE_HARDWARE = 1;
        const uint D3D11_CREATE_DEVICE_BGRA_SUPPORT = 0x20;
        const uint D3D11_SDK_VERSION = 7;

        Marshal.ThrowExceptionForHR(D3D11CreateDevice(
            IntPtr.Zero, D3D_DRIVER_TYPE_HARDWARE, IntPtr.Zero, D3D11_CREATE_DEVICE_BGRA_SUPPORT,
            IntPtr.Zero, 0, D3D11_SDK_VERSION, out IntPtr d3dDevice, out _, out IntPtr context));

        IntPtr dxgiDevice = IntPtr.Zero;
        IntPtr inspectable = IntPtr.Zero;
        try
        {
            Guid dxgiIid = new("54EC77FA-1377-44E6-8C32-88FD5F44C84C"); // IDXGIDevice
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(d3dDevice, ref dxgiIid, out dxgiDevice));
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgiDevice, out inspectable));
            return MarshalInterface<IDirect3DDevice>.FromAbi(inspectable);
        }
        finally
        {
            foreach (IntPtr p in new[] { inspectable, dxgiDevice, context, d3dDevice })
            {
                if (p != IntPtr.Zero)
                {
                    Marshal.Release(p);
                }
            }
        }
    }

    [ComImport]
    [Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGraphicsCaptureItemInterop
    {
        IntPtr CreateForWindow(IntPtr window, ref Guid iid);
        IntPtr CreateForMonitor(IntPtr monitor, ref Guid iid);
    }

    [DllImport("combase.dll")]
    private static extern int WindowsCreateString([MarshalAs(UnmanagedType.LPWStr)] string source, int length, out IntPtr hstring);

    [DllImport("combase.dll")]
    private static extern int WindowsDeleteString(IntPtr hstring);

    [DllImport("combase.dll")]
    private static extern int RoGetActivationFactory(IntPtr classId, ref Guid iid, out IntPtr factory);

    [DllImport("d3d11.dll")]
    private static extern int D3D11CreateDevice(
        IntPtr adapter, int driverType, IntPtr software, uint flags,
        IntPtr featureLevels, uint featureLevelCount, uint sdkVersion,
        out IntPtr device, out int featureLevel, out IntPtr immediateContext);

    [DllImport("d3d11.dll")]
    private static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgiDevice, out IntPtr graphicsDevice);
}
