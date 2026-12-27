using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace AppHiLite.Windows;

internal sealed class OverlayWindow : IDisposable
{
    private const string ClassName = "AppHiLiteOverlay";
    private static bool classRegistered;

    private IntPtr hwnd;
    private PixelRect lastBounds;
    private OutlineStyle lastStyle;
    private HighlightColor lastColor;
    private bool lastReduceMotion;
    private int lastPhaseBucket = -1;
    private bool visible;

    public OverlayWindow()
    {
        EnsureClass();
        hwnd = NativeMethods.CreateWindowEx(
            NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOPMOST |
            NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW,
            ClassName, "", NativeMethods.WS_POPUP,
            0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, NativeMethods.GetModuleHandle(null), IntPtr.Zero);
    }

    public void Show(PixelRect target, OutlineStyle style, HighlightColor color, uint dpi,
                     double pulseStart, bool reduceMotion)
    {
        if (hwnd == IntPtr.Zero || target.IsEmpty) return;

        var icon = style != OutlineStyle.Window;
        var reach = icon ? DpiMath.IconGlowReachPx(dpi, target.Width) : DpiMath.WindowGlowReachPx(dpi);
        var padding = Math.Max(reach, DpiMath.DipToPx(16, dpi));
        var stroke = icon ? DpiMath.IconStrokePx(dpi, target.Width) : DpiMath.WindowStrokePx(dpi);
        var outer = DpiMath.OverlayBounds(target, padding);
        var phase = reduceMotion ? 0f : (float)(((Now() - pulseStart) % GlowRenderer.PulseSeconds) / GlowRenderer.PulseSeconds);
        var bucket = reduceMotion ? 0 : (int)(phase * 30);

        if (visible && outer.Equals(lastBounds) && style == lastStyle && color == lastColor &&
            reduceMotion == lastReduceMotion && bucket == lastPhaseBucket)
        {
            NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            return;
        }

        lastBounds = outer;
        lastStyle = style;
        lastColor = color;
        lastReduceMotion = reduceMotion;
        lastPhaseBucket = bucket;

        var local = new RectangleF(padding, padding, target.Width, target.Height);
        // Keep the solid stroke inside a maximized window so it stays visible at the screen edge.
        if (!icon)
        {
            var inset = stroke / 2f + 1;
            local.Inflate(-inset, -inset);
        }

        using var bitmap = GlowRenderer.Render(outer.Width, outer.Height, local, style,
            HighlightPalette.For(color), stroke, reach, phase, reduceMotion);
        Present(bitmap, outer);
        visible = true;
    }

    public void Hide()
    {
        if (hwnd == IntPtr.Zero || !visible) return;
        NativeMethods.ShowWindow(hwnd, NativeMethods.SW_HIDE);
        visible = false;
        lastPhaseBucket = -1;
    }

    public void Dispose()
    {
        if (hwnd == IntPtr.Zero) return;
        NativeMethods.DestroyWindow(hwnd);
        hwnd = IntPtr.Zero;
    }

    private void Present(Bitmap bitmap, PixelRect outer)
    {
        var width = bitmap.Width;
        var height = bitmap.Height;
        var info = new BITMAPINFO
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = width,
                biHeight = -height,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0
            }
        };

        var screenDc = NativeMethods.GetDC(IntPtr.Zero);
        var memDc = NativeMethods.CreateCompatibleDC(screenDc);
        var dib = CreateDIBSection(memDc, ref info, 0, out var bits, IntPtr.Zero, 0);
        var old = NativeMethods.SelectObject(memDc, dib);
        var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            var bytes = Math.Abs(data.Stride) * height;
            var buffer = new byte[bytes];
            Marshal.Copy(data.Scan0, buffer, 0, bytes);
            Marshal.Copy(buffer, 0, bits, bytes);

            var dst = new NativeMethods.POINT { X = outer.Left, Y = outer.Top };
            var size = new NativeMethods.SIZE { Width = width, Height = height };
            var src = new NativeMethods.POINT();
            var blend = new NativeMethods.BLENDFUNCTION
            {
                BlendOp = NativeMethods.AC_SRC_OVER,
                SourceConstantAlpha = 255,
                AlphaFormat = NativeMethods.AC_SRC_ALPHA
            };
            NativeMethods.UpdateLayeredWindow(hwnd, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend,
                NativeMethods.ULW_ALPHA);
            NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, outer.Left, outer.Top, width, height,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }
        finally
        {
            bitmap.UnlockBits(data);
            NativeMethods.SelectObject(memDc, old);
            NativeMethods.DeleteObject(dib);
            NativeMethods.DeleteDC(memDc);
            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private static double Now() => Environment.TickCount64 / 1000.0;

    private static void EnsureClass()
    {
        if (classRegistered) return;
        var wc = new WNDCLASS
        {
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(WndProc),
            hInstance = NativeMethods.GetModuleHandle(null),
            lpszClassName = ClassName
        };
        RegisterClass(ref wc);
        classRegistered = true;
        GC.KeepAlive(WndProc);
    }

    private static readonly WndProcDelegate WndProc = (hwnd, msg, wParam, lParam) =>
        DefWindowProc(hwnd, msg, wParam, lParam);

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASS
    {
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        public int bmiColors;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClass(ref WNDCLASS lpWndClass);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint usage, out IntPtr ppvBits,
        IntPtr hSection, uint offset);
}
