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

    static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Nimbus");
    static string FilePath => Path.Combine(Dir, "config.json");

    public static Config Load()
    {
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
