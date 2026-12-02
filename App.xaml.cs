using System;
using System.Threading;
using System.Windows;

namespace Nimbus;

public partial class App : Application
{
    private static Mutex? _mutex;
    private static EventWaitHandle? _show;

    protected override void OnStartup(StartupEventArgs e)
    {
        _mutex = new Mutex(true, "Nimbus.SingleInstance", out bool isNew);
        _show = new EventWaitHandle(false, EventResetMode.AutoReset, "Nimbus.ShowSettings");
        if (!isNew)
        {
            // Zweiter Start (Doppelklick auf die exe) -> Einstellungen der laufenden Instanz öffnen
            _show.Set();
            Shutdown();
            return;
        }
        base.OnStartup(e);
        var t = new Thread(() =>
        {
            while (_show.WaitOne())
            {
                try { Dispatcher.Invoke(() => (MainWindow as MainWindow)?.OpenSettings()); } catch { }
            }
        }) { IsBackground = true };
        t.Start();
    }
}
