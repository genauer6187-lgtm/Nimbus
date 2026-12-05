using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace Nimbus;

public partial class SettingsWindow : Window
{
    static readonly string[] Palette =
        { "#8AB4FF", "#B388FF", "#FF8AD8", "#FF7A7A", "#FFB86B", "#F4E285", "#7DE0A1", "#5ED8E6", "#FFFFFF" };

    readonly MainWindow main;
    readonly Config cfg;
    bool ready;

    public SettingsWindow(MainWindow m)
    {
        InitializeComponent();
        main = m;
        cfg = m.Cfg;

        foreach (var hex in Palette)
        {
            var col = (Color)ColorConverter.ConvertFromString(hex);
            var sw = new Border
            {
                Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 8, 8),
                Background = new SolidColorBrush(col), Cursor = Cursors.Hand, ToolTip = hex,
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), BorderThickness = new Thickness(1)
            };
            string h = hex;
            sw.MouseLeftButtonUp += (_, _) => HexBox.Text = h;
            AccentPanel.Children.Add(sw);
        }
        PinList.ItemsSource = main.Pinned;
        LoadValues();
        ready = true;
    }

    void LoadValues()
    {
        bool was = ready; ready = false;
        HexBox.Text = cfg.Accent;
        OpacitySlider.Value = cfg.ChipOpacity;
        RadiusSlider.Value = cfg.ChipRadius;
        TintSlider.Value = cfg.GlassTint;
        GlassAcrylic.IsChecked = cfg.GlassMode == 0; GlassBlur.IsChecked = cfg.GlassMode == 1; GlassColor.IsChecked = cfg.GlassMode == 2;
        ReplaceBox.IsChecked = cfg.ReplaceTaskbar; SysAccentBox.IsChecked = cfg.UseSystemAccent;
        TopRadio.IsChecked = cfg.Top; BottomRadio.IsChecked = !cfg.Top;
        AutoStartBox.IsChecked = cfg.AutoStart;
        TodoBox.IsChecked = cfg.ShowTodo; DateBox.IsChecked = cfg.ShowDate; BatBox.IsChecked = cfg.ShowBattery;
        MediaBox.IsChecked = cfg.ShowMedia; StatsBox.IsChecked = cfg.ShowStats; ClockBox.IsChecked = cfg.ShowClock;
        H24Box.IsChecked = cfg.Use24h; SecBox.IsChecked = cfg.ShowSeconds;
        ready = was;
    }

    void Apply() { main.ApplySettings(); main.SaveConfig(); }

    void OnChanged(object sender, RoutedEventArgs e)
    {
        if (!ready) return;
        cfg.Top = TopRadio.IsChecked == true;
        cfg.GlassMode = GlassBlur.IsChecked == true ? 1 : GlassColor.IsChecked == true ? 2 : 0;
        cfg.ReplaceTaskbar = ReplaceBox.IsChecked == true; cfg.UseSystemAccent = SysAccentBox.IsChecked == true;
        cfg.ShowTodo = TodoBox.IsChecked == true; cfg.ShowDate = DateBox.IsChecked == true;
        cfg.ShowBattery = BatBox.IsChecked == true; cfg.ShowMedia = MediaBox.IsChecked == true;
        cfg.ShowStats = StatsBox.IsChecked == true; cfg.ShowClock = ClockBox.IsChecked == true;
        cfg.Use24h = H24Box.IsChecked == true; cfg.ShowSeconds = SecBox.IsChecked == true;
        bool auto = AutoStartBox.IsChecked == true;
        if (auto != cfg.AutoStart) { cfg.AutoStart = auto; SetAutoStart(auto); }
        Apply();
    }

    void OnSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!ready) return;
        cfg.ChipOpacity = OpacitySlider.Value;
        cfg.ChipRadius = RadiusSlider.Value;
        cfg.GlassTint = TintSlider.Value;
        Apply();
    }

    void OnHexChanged(object sender, TextChangedEventArgs e)
    {
        if (!ready) return;
        if (!Regex.IsMatch(HexBox.Text.Trim(), "^#[0-9A-Fa-f]{6}$")) return;
        cfg.Accent = HexBox.Text.Trim();
        Apply();
    }

    void OnAddPin(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Programme und Verknüpfungen|*.exe;*.lnk|Alle Dateien|*.*", Title = "App anheften" };
        if (dlg.ShowDialog(this) == true) main.PinPath(dlg.FileName);
    }

    void OnRemovePin(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is PinnedApp p) main.Unpin(p);
    }

    void OnReset(object sender, RoutedEventArgs e)
    {
        cfg.ResetAppearance();
        LoadValues();
        Apply();
    }

    static void SetAutoStart(bool on)
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (k == null) return;
            if (on) k.SetValue("Nimbus", "\"" + Environment.ProcessPath + "\"");
            else k.DeleteValue("Nimbus", false);
        }
        catch { }
    }
}
