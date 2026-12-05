using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Nimbus;

public class TodoItem
{
    public string Text { get; set; } = "";
    public bool Done { get; set; }
}

public class Config
{
    public bool Top { get; set; }
    public List<string> Pinned { get; set; } = new();
    public List<TodoItem> Todos { get; set; } = new();
    public string Notes { get; set; } = "";

    public string Accent { get; set; } = "#8AB4FF";
    public bool UseSystemAccent { get; set; }
    public int GlassMode { get; set; }            // 0 Acrylic, 1 Blur, 2 Farbe
    public double GlassTint { get; set; } = 0.55; // Dichte der Leiste
    public double ChipOpacity { get; set; } = 0.16;
    public double ChipRadius { get; set; } = 16;
    public bool ReplaceTaskbar { get; set; } = true;
    public bool ShowTodo { get; set; } = true;
    public bool ShowDate { get; set; } = true;
    public bool ShowBattery { get; set; } = true;
    public bool ShowStats { get; set; } = true;
    public bool ShowMedia { get; set; } = true;
    public bool ShowClock { get; set; } = true;
    public bool Use24h { get; set; } = true;
    public bool ShowSeconds { get; set; }
    public bool AutoStart { get; set; }

    public static bool FirstRun { get; private set; }

    public void ResetAppearance()
    {
        Accent = "#8AB4FF"; UseSystemAccent = false; GlassMode = 0; GlassTint = 0.55;
        ChipOpacity = 0.16; ChipRadius = 16;
        ShowTodo = ShowDate = ShowBattery = ShowStats = ShowMedia = ShowClock = true;
        Use24h = true; ShowSeconds = false;
    }

    static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Nimbus");
    static string FilePath => Path.Combine(Dir, "config.json");

    public static Config Load()
    {
        FirstRun = !File.Exists(FilePath);
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Config>(File.ReadAllText(FilePath)) ?? new(); }
        catch { }
        return new();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
