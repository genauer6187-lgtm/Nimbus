using System;
using System.Threading;
using System.Windows;

namespace Nimbus;

public partial class App : Application
{
    private static Mutex? _mutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        _mutex = new Mutex(true, "Nimbus.SingleInstance", out bool isNew);
        if (!isNew) { Shutdown(); return; }
        base.OnStartup(e);
    }
}
