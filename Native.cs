using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Nimbus;

static class Native
{
    public delegate bool EnumProc(IntPtr h, IntPtr l);

    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int left, top, right, bottom; }
    [StructLayout(LayoutKind.Sequential)] struct ACCENT { public int State; public int Flags; public uint Color; public int AnimId; }
    [StructLayout(LayoutKind.Sequential)] struct WCAD { public int Attribute; public IntPtr Data; public int SizeOfData; }

    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int n);
    [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr h, ref WCAD d);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);

    public static string ClassOf(IntPtr h)
    {
        var sb = new StringBuilder(256);
        GetClassName(h, sb, sb.Capacity);
        return sb.ToString();
    }

    /// <summary>Acrylic-Milchglas hinter dem Fenster. Farbe im Format 0xAABBGGRR.</summary>
    public static void Acrylic(IntPtr h, uint abgr)
    {
        var accent = new ACCENT { State = 4, Flags = 2, Color = abgr };
        int size = Marshal.SizeOf(accent);
        IntPtr p = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(accent, p, false);
            var d = new WCAD { Attribute = 19, Data = p, SizeOfData = size };
            SetWindowCompositionAttribute(h, ref d);
        }
        finally { Marshal.FreeHGlobal(p); }
    }
}

/// <summary>Meldet das Fenster als AppBar an, damit der Bildschirmrand reserviert wird.</summary>
static class AppBar
{
    [StructLayout(LayoutKind.Sequential)]
    struct APPBARDATA
    {
        public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge;
        public Native.RECT rc; public IntPtr lParam;
    }

    [DllImport("shell32.dll")] static extern uint SHAppBarMessage(uint msg, ref APPBARDATA data);

    const uint NEW = 0, REMOVE = 1, QUERYPOS = 2, SETPOS = 3;

    static APPBARDATA Make(IntPtr h) => new() { cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = h };

    public static void Register(IntPtr h)
    {
        var d = Make(h);
        d.uCallbackMessage = Native.RegisterWindowMessage("NimbusAppBar");
        SHAppBarMessage(NEW, ref d);
    }

    public static void Remove(IntPtr h)
    {
        var d = Make(h);
        SHAppBarMessage(REMOVE, ref d);
    }

    public static void Dock(IntPtr h, bool top, int heightPx)
    {
        int sw = Native.GetSystemMetrics(0), sh = Native.GetSystemMetrics(1);
        var d = Make(h);
        d.uEdge = top ? 1u : 3u;
        d.rc = new Native.RECT { left = 0, top = 0, right = sw, bottom = sh };
        SHAppBarMessage(QUERYPOS, ref d);
        if (top) d.rc.bottom = d.rc.top + heightPx; else d.rc.top = d.rc.bottom - heightPx;
        SHAppBarMessage(SETPOS, ref d);
        Native.SetWindowPos(h, new IntPtr(-1), d.rc.left, d.rc.top,
            d.rc.right - d.rc.left, d.rc.bottom - d.rc.top, 0x0010 /* NOACTIVATE */);
    }
}
