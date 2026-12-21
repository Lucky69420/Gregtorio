using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Gregtorio.Core;

namespace Gregtorio.Content;

public static class Catalog
{
    private record Document(int Version, Building[] Buildings);

    public static FrozenDictionary<string, Building> LoadBase()
    {
        using var stream = typeof(Catalog).Assembly.GetManifestResourceStream("buildings.json")!;
        return Parse(new StreamReader(stream).ReadToEnd());
    }

    public static FrozenDictionary<string, Building> Parse(string json)
    {
        var doc = JsonSerializer.Deserialize<Document>(json, new JsonSerializerOptions
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        });
        if (doc is not { Version: 1, Buildings.Length: > 0 })
            throw new InvalidDataException("Expected version 1 and at least one building.");

        var definitions = new Dictionary<string, Building>();
        foreach (var b in doc.Buildings)
        {
            if (b?.Id == null || !Regex.IsMatch(b.Id, @"\A[a-z][a-z0-9_]*:[a-z][a-z0-9_]*\z")
                || b.Width is < 1 or > 32 || b.Height is < 1 or > 32)
                throw new InvalidDataException($"Invalid building ID or footprint: {b?.Id}");
            if (!definitions.TryAdd(b.Id, b))
                throw new InvalidDataException($"Duplicate building: {b.Id}");
        }
        return definitions.ToFrozenDictionary();
    }
}
