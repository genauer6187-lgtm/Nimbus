using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Nimbus;

/// <summary>CPU, RAM, Akku und Netzwerk-Durchsatz ohne zusätzliche Pakete.</summary>
sealed class SystemStats
{
    [StructLayout(LayoutKind.Sequential)] struct FT { public uint Lo, Hi; public ulong V => ((ulong)Hi << 32) | Lo; }
    [StructLayout(LayoutKind.Sequential)] struct MEM { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirt, AvailVirt, AvailExt; }
    [StructLayout(LayoutKind.Sequential)] struct PWR { public byte Ac, Flag, Percent, Saver; public int Life, FullLife; }

    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out FT idle, out FT kernel, out FT user);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PWR p);

    ulong pi, pk, pu; bool first = true;
    long lastRx, lastTx; DateTime lastNet = DateTime.MinValue;

    public double Cpu()
    {
        if (!GetSystemTimes(out var i, out var k, out var u)) return 0;
        double r = 0;
        if (!first)
        {
            ulong di = i.V - pi, dt = (k.V - pk) + (u.V - pu);
            if (dt > 0) r = 100.0 * (dt - di) / dt;
        }
        first = false; pi = i.V; pk = k.V; pu = u.V;
        return Math.Clamp(r, 0, 100);
    }

    public double Ram()
    {
        var m = new MEM { Length = (uint)Marshal.SizeOf<MEM>() };
        return GlobalMemoryStatusEx(ref m) ? m.Load : 0;
    }

    public (bool present, int percent, bool charging) Battery()
    {
        if (!GetSystemPowerStatus(out var p) || (p.Flag & 128) != 0 || p.Percent > 100) return (false, 0, false);
        return (true, p.Percent, p.Ac == 1);
    }

    public (double down, double up) Net()
    {
        long rx = 0, tx = 0;
        try
        {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up) continue;
                if (n.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                var s = n.GetIPv4Statistics();
                rx += s.BytesReceived; tx += s.BytesSent;
            }
        }
        catch { }
        var now = DateTime.UtcNow;
        double down = 0, up = 0;
        if (lastNet != DateTime.MinValue)
        {
            double sec = Math.Max(0.2, (now - lastNet).TotalSeconds);
            down = Math.Max(0, (rx - lastRx) / sec); up = Math.Max(0, (tx - lastTx) / sec);
        }
        lastRx = rx; lastTx = tx; lastNet = now;
        return (down, up);
    }

    // ---- GPU (3D-Engine, über Windows-Leistungsindikatoren) ----
    readonly List<PerformanceCounter> gpu = new();
    int gpuTick; double gpuLast; bool gpuFailed;

    /// <summary>Wird im Hintergrund aufgerufen.</summary>
    public double Gpu()
    {
        if (gpuFailed) return 0;
        try
        {
            if (gpuTick++ % 8 == 0)
            {
                foreach (var c in gpu) c.Dispose();
                gpu.Clear();
                var cat = new PerformanceCounterCategory("GPU Engine");
                foreach (var n in cat.GetInstanceNames().Where(n => n.Contains("engtype_3D")))
                {
                    try { var c = new PerformanceCounter("GPU Engine", "Utilization Percentage", n, true); c.NextValue(); gpu.Add(c); } catch { }
                }
                return gpuLast;
            }
            double sum = 0;
            foreach (var c in gpu) { try { sum += c.NextValue(); } catch { } }
            return gpuLast = Math.Clamp(sum, 0, 100);
        }
        catch { gpuFailed = true; return 0; }
    }
}
