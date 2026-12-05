using System;
using System.Collections.Generic;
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

    /// <summary>Glas-Effekt hinter dem Fenster. state: 2 Farbe, 3 Blur, 4 Acrylic. Farbe 0xAABBGGRR.</summary>
    public static void Accent(IntPtr h, int state, uint abgr)
    {
        var accent = new ACCENT { State = state, Flags = 2, Color = abgr };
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

    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    /// <summary>Simuliert Win bzw. Win+Taste (Start, Schnelleinstellungen, Kalender, Desktop).</summary>
    public static void Win(byte? key = null)
    {
        keybd_event(0x5B, 0, 0, UIntPtr.Zero);
        if (key != null) { keybd_event(key.Value, 0, 0, UIntPtr.Zero); keybd_event(key.Value, 0, 2, UIntPtr.Zero); }
        keybd_event(0x5B, 0, 2, UIntPtr.Zero);
    }
}

/// <summary>Blendet die Windows-Taskbar aus (Auto-Ausblenden + Fenster verstecken) und stellt sie wieder her.</summary>
static class WinTaskbar
{
    [StructLayout(LayoutKind.Sequential)]
    struct ABD { public int cbSize; public IntPtr hWnd; public uint msg; public uint edge; public Native.RECT rc; public IntPtr lParam; }

    [DllImport("shell32.dll")] static extern uint SHAppBarMessage(uint m, ref ABD d);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string? t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string? t);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);

    static uint? original;
    static IntPtr lastMain;

    static IEnumerable<IntPtr> Trays()
    {
        var m = FindWindow("Shell_TrayWnd", null);
        if (m != IntPtr.Zero) yield return m;
        IntPtr s = IntPtr.Zero;
        while ((s = FindWindowEx(IntPtr.Zero, s, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) yield return s;
    }

    /// <summary>true, wenn gerade der Auto-Ausblenden-Zustand neu gesetzt wurde (dann Nimbus neu andocken).</summary>
    public static bool Hide()
    {
        var main = FindWindow("Shell_TrayWnd", null);
        if (main == IntPtr.Zero) return false;
        bool changed = false;
        if (main != lastMain)
        {
            var d = new ABD { cbSize = Marshal.SizeOf<ABD>(), hWnd = main };
            if (original == null) original = SHAppBarMessage(4, ref d); // ABM_GETSTATE
            d.lParam = (IntPtr)(original.Value | 1u);                   // ABS_AUTOHIDE
            SHAppBarMessage(10, ref d);                                 // ABM_SETSTATE
            lastMain = main;
            changed = true;
        }
        foreach (var t in Trays()) if (IsWindowVisible(t)) ShowWindow(t, 0);
        return changed;
    }

    public static void Restore()
    {
        var main = FindWindow("Shell_TrayWnd", null);
        if (main != IntPtr.Zero && original != null)
        {
            var d = new ABD { cbSize = Marshal.SizeOf<ABD>(), hWnd = main, lParam = (IntPtr)original.Value };
            SHAppBarMessage(10, ref d);
        }
        foreach (var t in Trays()) ShowWindow(t, 5);
        original = null; lastMain = IntPtr.Zero;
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
