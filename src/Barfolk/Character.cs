using System.IO;
using System.Text.Json;

namespace Barfolk;

/// <summary>A folder in assets/characters: character.json, sprites and lines. Adding a folder adds a character.</summary>
/// <param name="Name">In the menu.</param>
/// <param name="Fly">What the menu calls his flight.</param>
/// <param name="Looks">Folder inside sprites -> name in the menu; the first is the default. Without it he has just one look.</param>
public sealed record Character(string Name, string Fly, Dictionary<string, string>? Looks = null)
{
    public const string Default = "odin";

    public string Id { get; private init; } = "";
    public string Folder { get; private init; } = "";
    public string Sprites => Path.Combine(Folder, "sprites");
    public string Lines => Path.Combine(Folder, "lines", "tr.json");

    /// <summary>The look he was last seen in if he has it, otherwise his default.</summary>
    public string LookOr(string? look) =>
        Looks is null ? "" : look is not null && Looks.ContainsKey(look) ? look : Looks.Keys.First();

    public static List<Character> All(string assets) => Directory.GetDirectories(Path.Combine(assets, "characters"))
        .Select(folder => JsonSerializer.Deserialize<Character>(File.ReadAllText(Path.Combine(folder, "character.json")))! with
        {
            Id = Path.GetFileName(folder),
            Folder = folder,
        })
        .OrderByDescending(c => c.Id == Default).ThenBy(c => c.Name, StringComparer.CurrentCulture).ToList();
}
