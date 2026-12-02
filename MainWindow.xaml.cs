using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;

namespace Nimbus;

public record PinnedApp(string Path, string Target, ImageSource? Icon, string Name);

public record DockItem(string Path, ImageSource? Icon, string Name, string Tip, IntPtr Handle, bool Pinned, bool Running, bool Active)
{
    public string MenuText => Pinned ? "Von Leiste lösen" : "An Leiste anheften";
}

record Win(IntPtr H, string Title, string? Path);

public partial class MainWindow : Window
{
    const double BarHeight = 72;

    readonly Config cfg = Config.Load();
    readonly ObservableCollection<PinnedApp> pinned = new();
    readonly ObservableCollection<TodoItem> todos;
    readonly Dictionary<string, ImageSource?> iconCache = new();
    readonly Dictionary<uint, string?> pidPaths = new();
    readonly SystemStats stats = new();
    readonly MediaWatcher media = new();
    string lastSignature = "";
    IntPtr hwnd, lastForeground;
    DateTime popupClosedAt = DateTime.MinValue;

    public MainWindow()
    {
        InitializeComponent();
        todos = new ObservableCollection<TodoItem>(cfg.Todos);
        TodoList.ItemsSource = todos;
        NotesBox.Text = cfg.Notes;
        foreach (var p in cfg.Pinned.Where(File.Exists)) pinned.Add(MakePin(p));

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => Tick();
        timer.Start();
        Tick();
    }

    // ---------- Start / Docking ----------
    void OnSourceInitialized(object? sender, EventArgs e)
    {
        hwnd = new WindowInteropHelper(this).Handle;
        AppBar.Register(hwnd);
        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
        ApplyEdge();
    }

    void OnRendered(object? sender, EventArgs e) { Redock(); RefreshDock(); }

    IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == 0x007E) Dispatcher.BeginInvoke(Redock); // WM_DISPLAYCHANGE
        return IntPtr.Zero;
    }

    void Redock()
    {
        if (hwnd == IntPtr.Zero) return;
        int px = (int)Math.Ceiling(BarHeight * VisualTreeHelper.GetDpi(this).DpiScaleY);
        AppBar.Dock(hwnd, cfg.Top, px);
    }

    void ApplyEdge()
    {
        TodoPopup.Placement = cfg.Top ? PlacementMode.Bottom : PlacementMode.Top;
        Redock();
    }

    void OnClosed(object? sender, EventArgs e) { AppBar.Remove(hwnd); Save(); }

    // ---------- Takt ----------
    void Tick()
    {
        var now = DateTime.Now;
        TimeText.Text = now.ToString("HH:mm");
        DateText.Text = now.ToString("ddd, d. MMM");
        DateShort.Text = now.ToString("d MMM");

        double cpu = stats.Cpu(), ram = stats.Ram();
        CpuText.Text = $"{cpu:0}%"; CpuBar.Value = cpu;
        RamText.Text = $"{ram:0}%"; RamBar.Value = ram;
        var (down, up) = stats.Net();
        NetDown.Text = "↓" + Rate(down);
        NetUp.Text = "↑" + Rate(up);

        var (present, pct, charging) = stats.Battery();
        BatPill.Visibility = present ? Visibility.Visible : Visibility.Collapsed;
        if (present) { BatText.Text = (charging ? "⚡" : "") + pct + "%"; BatBar.Value = pct; }

        CheckFullscreen();
        RefreshDock();
        _ = UpdateMediaAsync();
    }

    static string Rate(double b) => b >= 1048576 ? $"{b / 1048576:0.0}M" : b >= 1024 ? $"{b / 1024:0}K" : $"{b:0}B";

    void CheckFullscreen()
    {
        var fg = Native.GetForegroundWindow();
        bool full = false;
        if (fg != IntPtr.Zero && fg != hwnd)
        {
            var cls = Native.ClassOf(fg);
            if (cls is not ("Progman" or "WorkerW" or "Shell_TrayWnd") && Native.GetWindowRect(fg, out var r))
                full = r.left <= 0 && r.top <= 0 &&
                       r.right >= Native.GetSystemMetrics(0) && r.bottom >= Native.GetSystemMetrics(1);
        }
        if (full && Visibility == Visibility.Visible) Visibility = Visibility.Hidden;
        else if (!full && Visibility != Visibility.Visible) Visibility = Visibility.Visible;
    }

    // ---------- Media ----------
    async Task UpdateMediaAsync()
    {
        await media.UpdateAsync();
        MediaPill.Visibility = media.Available ? Visibility.Visible : Visibility.Collapsed;
        MediaTitle.Text = media.Title;
        MediaArtist.Text = media.Artist;
        PlayGlyph.Text = media.Playing ? "\uE769" : "\uE768";
    }

    void OnMediaPrev(object sender, RoutedEventArgs e) => _ = media.PrevAsync();
    void OnMediaNext(object sender, RoutedEventArgs e) => _ = media.NextAsync();
    void OnMediaPlay(object sender, RoutedEventArgs e) => _ = media.ToggleAsync();

    // ---------- Dock (angeheftet + laufend) ----------
    List<Win> ScanWindows()
    {
        var list = new List<Win>();
        Native.EnumWindows((h, _) =>
        {
            if (h == hwnd || !Native.IsWindowVisible(h)) return true;
            int ex = Native.GetWindowLong(h, -20);
            bool appWindow = (ex & 0x40000) != 0, toolWindow = (ex & 0x80) != 0;
            if (toolWindow && !appWindow) return true;
            if (Native.GetWindow(h, 4) != IntPtr.Zero && !appWindow) return true; // hat Owner
            int len = Native.GetWindowTextLength(h);
            if (len == 0) return true;
            Native.DwmGetWindowAttribute(h, 14, out int cloaked, 4);
            if (cloaked != 0) return true;

            var sb = new StringBuilder(len + 1);
            Native.GetWindowText(h, sb, sb.Capacity);
            var title = sb.ToString();
            if (title == "Program Manager") return true;

            Native.GetWindowThreadProcessId(h, out uint pid);
            list.Add(new Win(h, title, PathOfPid(pid)));
            return true;
        }, IntPtr.Zero);
        return list;
    }

    static bool Matches(PinnedApp p, Win w) =>
        w.Path != null &&
        (string.Equals(w.Path, p.Target, StringComparison.OrdinalIgnoreCase) ||
         string.Equals(System.IO.Path.GetFileNameWithoutExtension(w.Path), p.Name, StringComparison.OrdinalIgnoreCase));

    void RefreshDock()
    {
        var fg = Native.GetForegroundWindow();
        if (fg != IntPtr.Zero && fg != hwnd) lastForeground = fg;

        var wins = ScanWindows();
        var items = new List<DockItem>();
        var used = new HashSet<IntPtr>();

        foreach (var p in pinned)
        {
            var m = wins.Where(w => Matches(p, w)).ToList();
            foreach (var w in m) used.Add(w.H);
            var cur = m.FirstOrDefault(w => w.H == lastForeground);
            var pick = cur ?? m.FirstOrDefault();
            items.Add(new DockItem(p.Path, p.Icon, p.Name, pick != null ? $"{p.Name} – {pick.Title}" : p.Name,
                pick?.H ?? IntPtr.Zero, true, m.Count > 0, cur != null));
        }

        foreach (var g in wins.Where(w => !used.Contains(w.H)).GroupBy(w => w.Path ?? w.Title))
        {
            var cur = g.FirstOrDefault(w => w.H == lastForeground);
            var first = cur ?? g.First();
            var name = first.Path != null ? System.IO.Path.GetFileNameWithoutExtension(first.Path) : first.Title;
            items.Add(new DockItem(first.Path ?? "", IconFor(first.Path), name, first.Title, first.H, false, true, cur != null));
        }

        var sig = string.Join("|", items.Select(i => $"{i.Path}:{i.Handle}:{i.Active}:{i.Running}:{i.Pinned}"));
        if (sig == lastSignature) return;
        lastSignature = sig;
        DockList.ItemsSource = items;
    }

    string? PathOfPid(uint pid)
    {
        if (pidPaths.TryGetValue(pid, out var cached)) return cached;
        if (pidPaths.Count > 500) pidPaths.Clear();
        string? path = null;
        try { path = Process.GetProcessById((int)pid).MainModule?.FileName; } catch { }
        return pidPaths[pid] = path;
    }

    ImageSource? IconFor(string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (iconCache.TryGetValue(path, out var cached)) return cached;
        ImageSource? src = null;
        try
        {
            using var ic = System.Drawing.Icon.ExtractAssociatedIcon(path);
            if (ic != null)
            {
                var bmp = Imaging.CreateBitmapSourceFromHIcon(ic.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                bmp.Freeze();
                src = bmp;
            }
        }
        catch { }
        return iconCache[path] = src;
    }

    void OnDockClick(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not DockItem d) return;
        if (d.Handle != IntPtr.Zero)
        {
            if (d.Active && !Native.IsIconic(d.Handle)) { Native.ShowWindow(d.Handle, 6); return; } // minimieren
            if (Native.IsIconic(d.Handle)) Native.ShowWindow(d.Handle, 9);                           // wiederherstellen
            Native.SetForegroundWindow(d.Handle);
        }
        else if (!string.IsNullOrEmpty(d.Path))
        {
            try { Process.Start(new ProcessStartInfo(d.Path) { UseShellExecute = true }); } catch { }
        }
    }

    // ---------- Anheften ----------
    static string ResolveTarget(string path)
    {
        try
        {
            if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                var t = Type.GetTypeFromProgID("WScript.Shell");
                if (t != null)
                {
                    dynamic sh = Activator.CreateInstance(t)!;
                    dynamic lnk = sh.CreateShortcut(path);
                    string target = lnk.TargetPath;
                    if (!string.IsNullOrEmpty(target)) return target;
                }
            }
        }
        catch { }
        return path;
    }

    PinnedApp MakePin(string path) =>
        new(path, ResolveTarget(path), IconFor(path), System.IO.Path.GetFileNameWithoutExtension(path));

    void OnDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        foreach (var f in (string[])e.Data.GetData(DataFormats.FileDrop)!)
            if (File.Exists(f) && pinned.All(p => !p.Path.Equals(f, StringComparison.OrdinalIgnoreCase)))
                pinned.Add(MakePin(f));
        Save();
        RefreshDock();
    }

    void OnPinToggle(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not DockItem d || string.IsNullOrEmpty(d.Path)) return;
        if (d.Pinned) { var p = pinned.FirstOrDefault(x => x.Path == d.Path); if (p != null) pinned.Remove(p); }
        else if (pinned.All(x => !x.Path.Equals(d.Path, StringComparison.OrdinalIgnoreCase))) pinned.Add(MakePin(d.Path));
        Save();
        lastSignature = "";
        RefreshDock();
    }

    // ---------- Todos & Notizen ----------
    void OnTodoClick(object sender, RoutedEventArgs e)
    {
        if ((DateTime.Now - popupClosedAt).TotalMilliseconds < 250) return; // Klick schloss das Popup gerade
        TodoPopup.IsOpen = true;
    }

    void OnTodoOpened(object? sender, EventArgs e) => TodoInput.Focus();
    void OnTodoClosed(object? sender, EventArgs e) { popupClosedAt = DateTime.Now; Save(); }

    void OnTodoKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || string.IsNullOrWhiteSpace(TodoInput.Text)) return;
        todos.Add(new TodoItem { Text = TodoInput.Text.Trim() });
        TodoInput.Clear();
        Save();
    }

    void OnTodoToggle(object sender, RoutedEventArgs e) => Save();

    void OnTodoDelete(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is TodoItem t) { todos.Remove(t); Save(); }
    }

    void OnNotesLostFocus(object sender, RoutedEventArgs e) => Save();

    // ---------- Menü ----------
    void OnDockTop(object sender, RoutedEventArgs e) { cfg.Top = true; Save(); ApplyEdge(); }
    void OnDockBottom(object sender, RoutedEventArgs e) { cfg.Top = false; Save(); ApplyEdge(); }
    void OnExit(object sender, RoutedEventArgs e) => Application.Current.Shutdown();

    void Save()
    {
        cfg.Pinned = pinned.Select(p => p.Path).ToList();
        cfg.Todos = todos.ToList();
        cfg.Notes = NotesBox.Text;
        cfg.Save();
    }
}
