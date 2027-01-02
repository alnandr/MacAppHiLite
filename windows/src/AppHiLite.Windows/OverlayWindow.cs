using System.ComponentModel;
using System.Runtime.InteropServices;

namespace AppHiLite.Windows;

/// <summary>A click-through, non-activating, per-pixel-alpha window above the taskbar.</summary>
internal sealed unsafe class OverlayWindow : IDisposable
{
    public const string ClassName = "AppHiLiteOverlay";
    public const int ExStyle = NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOPMOST |
                               NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;

    private static readonly NativeMethods.WndProc Proc = HandleMessage;
    private static bool registered;

    private IntPtr hwnd;
    private readonly IntPtr dc;
    private IntPtr bitmap, previous, bits;
    private int width, height;
    private GlowRenderer? renderer;
    private OutlineLayout layout;
    private HighlightColor color;
    private bool drawnSteady;

    public bool Visible { get; private set; }
    public IntPtr Handle => hwnd;

    public OverlayWindow()
    {
        Register();
        hwnd = NativeMethods.CreateWindowExW(ExStyle, ClassName, "", NativeMethods.WS_POPUP,
            0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, NativeMethods.GetModuleHandleW(null), IntPtr.Zero);
        if (hwnd == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        dc = NativeMethods.CreateCompatibleDC(IntPtr.Zero);
    }

    public void Show(OutlineLayout next, HighlightColor nextColor, float phase, bool steady)
    {
        if (next.IsEmpty)
        {
            Hide();
            return;
        }
        steady |= next.Style == OutlineStyle.FaintIcon;
        var changed = renderer == null || next != layout || nextColor != color;
        if (changed)
        {
            layout = next;
            color = nextColor;
            Allocate(next.Surface.Width, next.Surface.Height);
            Pixels.Clear();
            renderer = new GlowRenderer(next, nextColor);
        }
        else if (Visible && steady && drawnSteady)
        {
            return;
        }

        drawnSteady = steady;
        NativeMethods.GdiFlush();
        renderer!.Render(Pixels, phase, steady);
        Present();
        if (!Visible)
        {
            Visible = true;
            Raise(NativeMethods.SWP_SHOWWINDOW);
        }
    }

    public void Raise(uint extra = 0)
    {
        if (!Visible) return;
        NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE |
            NativeMethods.SWP_NOOWNERZORDER | extra);
    }

    /// <summary>True when another app's window sits above this overlay.</summary>
    public bool IsCovered()
    {
        var above = NativeMethods.GetWindow(hwnd, NativeMethods.GW_HWNDPREV);
        for (var i = 0; above != IntPtr.Zero && i < 64; i++)
        {
            if (NativeMethods.IsWindowVisible(above) && NativeMethods.ClassName(above) is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
                return true;
            above = NativeMethods.GetWindow(above, NativeMethods.GW_HWNDPREV);
        }
        return false;
    }

    public void Hide()
    {
        if (!Visible) return;
        NativeMethods.ShowWindow(hwnd, NativeMethods.SW_HIDE);
        Visible = false;
        // A full-screen surface is about 20 MB, so give it back between hovers.
        FreeSurface();
        renderer = null;
    }

    public void Dispose()
    {
        if (hwnd == IntPtr.Zero) return;
        FreeSurface();
        NativeMethods.DeleteDC(dc);
        NativeMethods.DestroyWindow(hwnd);
        hwnd = IntPtr.Zero;
        Visible = false;
    }

    private Span<uint> Pixels => new((void*)bits, width * height);

    private void Allocate(int w, int h)
    {
        if (bitmap != IntPtr.Zero && w == width && h == height) return;
        FreeSurface();
        var info = new NativeMethods.BITMAPINFOHEADER
        {
            biSize = sizeof(NativeMethods.BITMAPINFOHEADER), biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32
        };
        bitmap = NativeMethods.CreateDIBSection(dc, ref info, 0, out bits, IntPtr.Zero, 0);
        if (bitmap == IntPtr.Zero) throw new Win32Exception("Could not allocate the overlay surface.");
        previous = NativeMethods.SelectObject(dc, bitmap);
        width = w;
        height = h;
    }

    private void FreeSurface()
    {
        if (bitmap == IntPtr.Zero) return;
        NativeMethods.SelectObject(dc, previous);
        NativeMethods.DeleteObject(bitmap);
        bitmap = bits = IntPtr.Zero;
        width = height = 0;
    }

    private void Present()
    {
        var dst = new NativeMethods.POINT { X = layout.Surface.Left, Y = layout.Surface.Top };
        var size = new NativeMethods.SIZE { Width = width, Height = height };
        var src = new NativeMethods.POINT();
        var blend = new NativeMethods.BLENDFUNCTION
        {
            BlendOp = NativeMethods.AC_SRC_OVER, SourceConstantAlpha = 255, AlphaFormat = NativeMethods.AC_SRC_ALPHA
        };
        if (!NativeMethods.UpdateLayeredWindow(hwnd, IntPtr.Zero, ref dst, ref size, dc, ref src, 0, ref blend, NativeMethods.ULW_ALPHA))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    private static void Register()
    {
        if (registered) return;
        var wc = new NativeMethods.WNDCLASSEX
        {
            cbSize = Marshal.SizeOf<NativeMethods.WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(Proc),
            hInstance = NativeMethods.GetModuleHandleW(null),
            lpszClassName = ClassName
        };
        if (NativeMethods.RegisterClassExW(ref wc) == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
        registered = true;
    }

    private static IntPtr HandleMessage(IntPtr h, uint msg, IntPtr w, IntPtr l) => msg switch
    {
        NativeMethods.WM_NCHITTEST => new IntPtr(-1),    // HTTRANSPARENT
        NativeMethods.WM_MOUSEACTIVATE => new IntPtr(3), // MA_NOACTIVATE
        NativeMethods.WM_DPICHANGED => IntPtr.Zero,      // Geometry is already in physical pixels.
        _ => NativeMethods.DefWindowProcW(h, msg, w, l)
    };
}
