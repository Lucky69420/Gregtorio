using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Gregtorio.Core;

namespace Gregtorio.Persistence;

public sealed class WorldFile(string path, FrozenDictionary<string, Building> catalog, ResourceData resources)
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
        if (JsonNode.Parse(json) is not JsonObject root)
            throw new InvalidDataException("Expected a world snapshot");
        try { return Restore(root); }
        catch (ArgumentException ex)
        {
            // JsonObject materializes keys lazily and throws on duplicate properties.
            throw new InvalidDataException("Invalid snapshot fields", ex);
        }
    }

    private Simulation Restore(JsonObject root)
    {
        // Foundation saves had neither inventory nor extraction. Preserve existing
        // rigs and reject mixed schemas rather than discarding any resource state.
        if (root["Version"] is JsonValue v && v.TryGetValue<int>(out int version) && version == 1)
        {
            if (root.ContainsKey("Inventory") || root.ContainsKey("Depletions"))
                throw new InvalidDataException("Unexpected resource data in a v1 world");
            root["Version"] = 2;
            root["Inventory"] = new JsonArray();
            root["Depletions"] = new JsonArray();
        }
        if (root["Version"] is JsonValue legacy && legacy.TryGetValue<int>(out int schema) && schema == 2)
        {
            Building[] old = [new("base:test_rig", 2, 3)];
            if (!JsonNode.DeepEquals(root["Definitions"], JsonSerializer.SerializeToNode(old, Options)) ||
                root.ContainsKey("Machines") || root.ContainsKey("TerrainVersion") || root.ContainsKey("Fingerprint"))
                throw new InvalidDataException("Invalid legacy definitions");
            root["Definitions"] = JsonSerializer.SerializeToNode(catalog.Values.OrderBy(b => b.Id, StringComparer.Ordinal), Options);
            root["Machines"] = new JsonArray();
            root["TerrainVersion"] = 1;
            root["Fingerprint"] = resources.Fingerprint;
            root["Version"] = 3;
        }
        var snapshot = root.Deserialize<Snapshot>(Options)
            ?? throw new InvalidDataException("Empty snapshot");
        // Reject omitted fields that would otherwise silently become zero.
        if (!JsonNode.DeepEquals(root, JsonSerializer.SerializeToNode(snapshot, Options)))
            throw new InvalidDataException("Incomplete snapshot");
        return Simulation.Restore(snapshot, catalog, resources);
    }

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
