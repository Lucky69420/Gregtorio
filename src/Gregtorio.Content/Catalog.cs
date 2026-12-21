using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Gregtorio.Core;

namespace Gregtorio.Content;

public static partial class Catalog
{
    private record Document(int Version, Building[] Buildings);

    private static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private static bool ValidId(string? id) =>
        id != null && Regex.IsMatch(id, @"\A[a-z][a-z0-9_]*:[a-z][a-z0-9_]*\z");

    public static FrozenDictionary<string, Building> LoadBase() => Parse(ReadEmbedded("buildings.json"));

    private static string ReadEmbedded(string name)
    {
        using var stream = typeof(Catalog).Assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static FrozenDictionary<string, Building> Parse(string json)
    {
        var doc = JsonSerializer.Deserialize<Document>(json, Options);
        if (doc is not { Version: 1, Buildings.Length: > 0 })
            throw new InvalidDataException("Expected version 1 and at least one building.");

        var definitions = new Dictionary<string, Building>();
        foreach (var b in doc.Buildings)
        {
            if (b == null || !ValidId(b.Id)
                || b.Width is < 1 or > 32 || b.Height is < 1 or > 32)
                throw new InvalidDataException($"Invalid building ID or footprint: {b?.Id}");
            if (!definitions.TryAdd(b.Id, b))
                throw new InvalidDataException($"Duplicate building: {b.Id}");
        }
        return definitions.ToFrozenDictionary();
    }
}
