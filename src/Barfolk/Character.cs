using System.IO;
using System.Text.Json;

namespace Barfolk;

/// <summary>A folder in assets/characters: character.json, sprites and lines. Adding a folder adds a character.</summary>
/// <remarks>character.en.json and lines/en.json are the same in English; what is missing there is shown in Turkish.</remarks>
/// <param name="Name">In the menu.</param>
/// <param name="Fly">What the menu calls his flight.</param>
/// <param name="Looks">Folder inside sprites -> name in the menu; the first is the default. Without it he has just one look.</param>
public sealed record Character(string Name, string Fly, Dictionary<string, string>? Looks = null)
{
    public const string Default = "odin";

    public string Id { get; private init; } = "";
    public string Folder { get; private init; } = "";
    public string Sprites => Path.Combine(Folder, "sprites");
    public string Lines { get; private init; } = "";

    /// <summary>The look he was last seen in if he has it, otherwise his default.</summary>
    public string LookOr(string? look) =>
        Looks is null ? "" : look is not null && Looks.ContainsKey(look) ? look : Looks.Keys.First();

    public static List<Character> All(string assets, string language = "tr") => Directory.GetDirectories(Path.Combine(assets, "characters"))
        .Select(folder => JsonSerializer.Deserialize<Character>(File.ReadAllText(Either(folder, $"character.{language}.json", "character.json")))! with
        {
            Id = Path.GetFileName(folder),
            Folder = folder,
            Lines = Either(Path.Combine(folder, "lines"), $"{language}.json", "tr.json"),
        })
        .OrderByDescending(c => c.Id == Default).ThenBy(c => c.Name, StringComparer.CurrentCulture).ToList();

    static string Either(string folder, string wanted, string otherwise) =>
        Path.Combine(folder, File.Exists(Path.Combine(folder, wanted)) ? wanted : otherwise);
}
