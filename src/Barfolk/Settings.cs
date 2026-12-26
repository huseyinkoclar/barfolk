using System.Globalization;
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

    /// <summary>"tr" or "en". Settings saved before there was a choice don't mention it, and were Turkish.</summary>
    public string Language { get; set; } = "tr";

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(File_)) ?? New(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return New(); }
    }

    /// <summary>The first start: speak the language Windows does.</summary>
    static Settings New() => new() { Language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? "tr" : "en" };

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
