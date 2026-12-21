using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;
using Gregtorio.Core;

namespace Gregtorio.Persistence;

public sealed class WorldFile(string path, FrozenDictionary<string, Building> catalog)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        IgnoreReadOnlyProperties = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private Simulation Read(string file) => Decode(File.ReadAllText(file));

    public string Encode(Simulation sim) => JsonSerializer.Serialize(sim.Capture(), Options);

    public Simulation Decode(string json)
    {
        var snapshot = JsonSerializer.Deserialize<Snapshot>(json, Options)
            ?? throw new InvalidDataException("Empty snapshot");
        // Reject omitted fields that would otherwise silently become zero.
        if (!JsonNodeEqual(json, snapshot)) throw new InvalidDataException("Incomplete snapshot");
        return Simulation.Restore(snapshot, catalog);
    }

    private static bool JsonNodeEqual(string json, Snapshot snapshot) =>
        System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse(json),
            JsonSerializer.SerializeToNode(snapshot, Options));

    public Simulation Load() => Read(path);

    public void Save(Simulation sim)
    {
        string temp = path + ".tmp";
        try
        {
            using (var stream = File.Create(temp))
            {
                JsonSerializer.Serialize(stream, sim.Capture(), Options);
                stream.Flush(true);
            }
            Read(temp);
            if (File.Exists(path))
            {
                Read(path);
                File.Replace(temp, path, path + ".bak");
            }
            else File.Move(temp, path);
        }
        finally { File.Delete(temp); }
    }
}
