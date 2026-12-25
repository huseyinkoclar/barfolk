using System.IO;
using System.Text.Json;

namespace Barfolk;

public sealed record AppRules(string[] Browsers, Dictionary<string, string[]> Sites, Dictionary<string, string[]> Apps);

/// <summary>
/// Turns the foreground window into a joke category such as "code" or "video".
/// The window title is only compared with the keywords here; it is never stored or sent anywhere.
/// </summary>
public sealed class Activity(AppRules rules)
{
    public static Activity Load(string file) =>
        new(JsonSerializer.Deserialize<AppRules>(File.ReadAllText(file))!);

    public string Categorize(string process, string title)
    {
        bool Is(string name) => name.Equals(process, StringComparison.OrdinalIgnoreCase);

        if (rules.Browsers.Any(Is))
            return rules.Sites.FirstOrDefault(s => s.Value.Any(k => title.Contains(k, StringComparison.OrdinalIgnoreCase))).Key ?? "browser";
        return rules.Apps.FirstOrDefault(a => a.Value.Any(Is)).Key ?? "random";
    }
}
