using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Nimbus;

public record PinnedApp(string Path, ImageSource? Icon, string Name);
public record RunningWindow(IntPtr Handle, string Title, ImageSource? Icon, bool Active);

public partial class MainWindow : Window
{
    const double BarHeight = 56;
    const uint AcrylicTint = 0x991C1412; // AABBGGRR

    readonly Config cfg = Config.Load();
    readonly ObservableCollection<PinnedApp> pinned = new();
    readonly ObservableCollection<TodoItem> todos;
    readonly Dictionary<string, ImageSource?> iconCache = new();
    readonly Dictionary<uint, string?> pidPaths = new();
    string lastSignature = "";
    IntPtr hwnd, lastForeground;
    DateTime popupClosedAt = DateTime.MinValue;

    public MainWindow()
    {
        InitializeComponent();
        todos = new ObservableCollection<TodoItem>(cfg.Todos);
        PinnedList.ItemsSource = pinned;
        TodoList.ItemsSource = todos;
        NotesBox.Text = cfg.Notes;
        foreach (var p in cfg.Pinned.Where(File.Exists)) pinned.Add(MakePin(p));

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => { UpdateClock(); CheckFullscreen(); RefreshWindows(); };
        timer.Start();
        UpdateClock();
    }

    // ---------- Start / Docking ----------
    void OnSourceInitialized(object? sender, EventArgs e)
    {
        hwnd = new WindowInteropHelper(this).Handle;
        Native.Acrylic(hwnd, AcrylicTint);
        AppBar.Register(hwnd);
        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
        ApplyEdge();
    }

    void OnRendered(object? sender, EventArgs e) { Redock(); RefreshWindows(); }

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
        Root.BorderThickness = cfg.Top ? new Thickness(0, 0, 0, 1) : new Thickness(0, 1, 0, 0);
        TodoPopup.Placement = cfg.Top ? PlacementMode.Bottom : PlacementMode.Top;
        Redock();
    }

    void OnClosed(object? sender, EventArgs e) { AppBar.Remove(hwnd); Save(); }

    // ---------- Uhr & Vollbild ----------
    void UpdateClock()
    {
        var now = DateTime.Now;
        TimeText.Text = now.ToString("HH:mm");
        DateText.Text = now.ToString("ddd, d. MMM");
    }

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

    // ---------- Laufende Fenster ----------
    void RefreshWindows()
    {
        var fg = Native.GetForegroundWindow();
        if (fg != IntPtr.Zero && fg != hwnd) lastForeground = fg;

        var list = new List<RunningWindow>();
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
            list.Add(new RunningWindow(h, title, IconFor(PathOfPid(pid)), h == lastForeground));
            return true;
        }, IntPtr.Zero);

        var sig = string.Join("|", list.Select(w => $"{w.Handle}:{w.Title}:{w.Active}"));
        if (sig == lastSignature) return;
        lastSignature = sig;
        RunningList.ItemsSource = list;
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

    void OnRunningClick(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not RunningWindow w) return;
        if (w.Active && !Native.IsIconic(w.Handle)) { Native.ShowWindow(w.Handle, 6); return; } // minimieren
        if (Native.IsIconic(w.Handle)) Native.ShowWindow(w.Handle, 9);                           // wiederherstellen
        Native.SetForegroundWindow(w.Handle);
    }

    // ---------- Angeheftete Apps ----------
    PinnedApp MakePin(string path) => new(path, IconFor(path), System.IO.Path.GetFileNameWithoutExtension(path));

    void OnDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        foreach (var f in (string[])e.Data.GetData(DataFormats.FileDrop)!)
            if (File.Exists(f) && pinned.All(p => !p.Path.Equals(f, StringComparison.OrdinalIgnoreCase)))
                pinned.Add(MakePin(f));
        Save();
    }

    void OnPinnedClick(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not PinnedApp p) return;
        try { Process.Start(new ProcessStartInfo(p.Path) { UseShellExecute = true }); } catch { }
    }

    void OnUnpin(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is PinnedApp p) { pinned.Remove(p); Save(); }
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
