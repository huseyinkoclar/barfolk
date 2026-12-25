using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace Barfolk;

public sealed class Settings
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly string File_ = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Barfolk", "settings.json");

    public bool Muted { get; set; }
    public string? Character { get; set; }
    public string? Look { get; set; }

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(File_)) ?? new(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File_)!);
        File.WriteAllText(File_, JsonSerializer.Serialize(this));
    }

    /// <summary>Start with Windows. The registry is the only record, so it can't disagree with Task Manager's list.</summary>
    public static bool StartsWithWindows
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue("Barfolk") is string s && s == Command;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue("Barfolk", Command);
            else key.DeleteValue("Barfolk", throwOnMissingValue: false);
        }
    }

    static string Command => $"\"{Environment.ProcessPath}\"";
}
