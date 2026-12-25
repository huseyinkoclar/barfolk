using System.IO;
using System.Text.Json;

namespace Barfolk;

/// <summary>Joke lines by category. Each category is shuffled and used up before anything repeats.</summary>
public sealed class Lines(Dictionary<string, string[]> lines, Random? random = null)
{
    readonly Random _rnd = random ?? new Random();
    readonly Dictionary<string, Queue<string>> _bags = [];

    public static Lines Load(string file) =>
        new(JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(file))!);

    public string? Pick(string category)
    {
        if (!lines.TryGetValue(category, out var all) || all.Length == 0) return null;
        if (!_bags.TryGetValue(category, out var bag) || bag.Count == 0)
        {
            var shuffled = all.ToArray();
            _rnd.Shuffle(shuffled);
            _bags[category] = bag = new Queue<string>(shuffled);
        }
        return bag.Dequeue();
    }
}
