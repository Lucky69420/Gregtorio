using System.Collections.Frozen;

namespace Gregtorio.Core;

public abstract record Command;
public sealed record Move(int X, int Y) : Command;
public sealed record Place(Tile Anchor, string Definition, bool Rotated = false) : Command;
public sealed record Remove(Tile Target, bool Vent = false) : Command;
public sealed record Mine(Tile Target) : Command;
public sealed record ReturnResource(Tile Target) : Command;
public sealed record Craft(string Id) : Command;
public sealed record Entity(long Id, Place Placement);
public readonly record struct Player(int X, int Y)
{
    public Tile Tile => new(0, X >> 8, Y >> 8);
}
public sealed record Snapshot(int Version, int Seed, long Tick, long NextId, Player Player,
                              Building[] Definitions, Entity[] Entities,
                              InventoryEntry[] Inventory, Depletion[] Depletions, int TerrainVersion, string Fingerprint, MachineState[] Machines);

public sealed partial class Simulation(int seed, FrozenDictionary<string, Building> buildings, ResourceData resources)
{
    public const int Frequency = 60;
    public const int UnitsPerTile = 256;
    private readonly Dictionary<Chunk, Dictionary<int, Entity>> chunks = new();
    private readonly SortedDictionary<long, Entity> entities = new();
    private long nextId = 1;

    public int TerrainVersion { get; private init; } = 2;
    public Surface Baseline(Tile t) => Terrain.Sample(seed, t, TerrainVersion);
    public int Seed => seed;
    public long Tick { get; private set; }
    public Player Player { get; private set; } = new(128, 128);
    public Entity? At(Tile t) => chunks.GetValueOrDefault(t.Chunk)?.GetValueOrDefault(t.Index);

    public string? Blocked(Tile t) =>
        At(t) != null ? "Occupied" :
        Player.Tile == t ? "Player in footprint" :
        Baseline(t).Ground == Ground.Water ? "Water" : null;

    // One ordered input batch per physics step. Null denotes a committed command.
    public string?[] Step(params Command[] commands)
    {
        long tick = checked(Tick + 1);
        var results = new string?[commands.Length];
        for (int i = 0; i < commands.Length; i++)
            results[i] = commands[i] switch
            {
                Place p => nextId == long.MaxValue ? "ID limit" : Install(new(nextId, p), restoring: false),
                Remove r => Dismantle(r),
                MachineCommand c => Apply(c),
                Move m => Walk(m),
                Mine m => Extract(m.Target),
                ReturnResource r => Refill(r.Target),
                Craft c => Make(c.Id),
                _ => "Unknown command"
            };
        AdvanceMachines();
        Tick = tick;
        return results;
    }

    private string? Walk(Move m)
    {
        if (m.X is < -1 or > 1 || m.Y is < -1 or > 1) return "Invalid direction";
        int speed = m.X * m.Y == 0 ? 20 : 14;
        long x = Player.X + (long)m.X * speed, y = Player.Y + (long)m.Y * speed;
        if (x != (int)x || y != (int)y) return "World edge";
        var target = new Player((int)x, (int)y);
        if (target.Tile != Player.Tile && Blocked(target.Tile) is string reason) return reason;
        Player = target;
        return null;
    }

    private string? Install(Entity entity, bool restoring)
    {
        var p = entity.Placement;
        if (p?.Definition == null || !buildings.TryGetValue(p.Definition, out var building))
            return "Unknown building";
        if (p.Anchor.Planet < 0 ||
            p.Anchor.X > int.MaxValue - ((p.Rotated ? building.Height : building.Width) - 1) ||
            p.Anchor.Y > int.MaxValue - ((p.Rotated ? building.Width : building.Height) - 1))
            return "Invalid coordinates";
        if (!restoring && Site(p) is string problem) return problem;
        var cells = building.Cells(p.Anchor, p.Rotated).ToArray();
        foreach (var t in cells)
            if (Blocked(t) is string reason) return reason;

        // The placed entity now owns the item. Restored entities already paid this cost.
        if (!resources.Items.ContainsKey(p.Definition)) return "Unknown building item";
        if (!restoring)
        {
            if (Count(p.Definition) == 0) return "Craft first";
            Spend(p.Definition, 1);
        }
        entities.Add(entity.Id, entity);
        if (resources.Machines.ContainsKey(p.Definition))
            machines.Add(entity.Id, new(entity.Id, null, null, false, 0, [], [], [], null));
        foreach (var t in cells)
        {
            if (!chunks.TryGetValue(t.Chunk, out var chunk)) chunks[t.Chunk] = chunk = new();
            chunk.Add(t.Index, entity);
        }
        nextId = entity.Id + 1;
        return null;
    }

    private string? Dismantle(Remove command)
    {
        if (At(command.Target) is not Entity entity) return "Empty tile";
        if (Used >= resources.Capacity) return "Inventory full";
        if (Machine(entity.Id) is { } m)
        {
            if (!Accessible(entity.Id)) return "Out of reach";
            if (m.Active != null || !m.Input.IsEmpty || !m.Output.IsEmpty || !m.Fuel.IsEmpty)
                return "Drain before removal";
            if (m.Heat > 0 && !command.Vent) return "Confirm heat vent";
            machines.Remove(entity.Id);
            enabled.Remove(entity.Id);
            if (worker == entity.Id) worker = null;
        }
        var p = entity.Placement;
        foreach (var t in buildings[p.Definition].Cells(p.Anchor, p.Rotated))
        {
            var chunk = chunks[t.Chunk];
            chunk.Remove(t.Index);
            if (chunk.Count == 0) chunks.Remove(t.Chunk);
        }
        entities.Remove(entity.Id);
        Credit(p.Definition, 1);
        return null;
    }

    private Building[] Definitions() => buildings.Values.OrderBy(b => b.Id, StringComparer.Ordinal).ToArray();
    public Snapshot Capture() => new(3, seed, Tick, nextId, Player, Definitions(), entities.Values.ToArray(),
        inventory.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => new InventoryEntry(e.Key, e.Value)).ToArray(),
        depletions.Values.OrderBy(d => d.Tile.Planet).ThenBy(d => d.Tile.Y).ThenBy(d => d.Tile.X).ToArray(),
        TerrainVersion, resources.Fingerprint, machines.Values.ToArray());

    public static Simulation Restore(Snapshot s, FrozenDictionary<string, Building> catalog, ResourceData resources)
    {
        if (s is not { Version: 3, TerrainVersion: 1 or 2, Machines: not null, Tick: >= 0 and < long.MaxValue, Definitions: not null, Entities: not null })
            throw new InvalidDataException("Invalid snapshot or version");
        var sim = new Simulation(s.Seed, catalog, resources) { TerrainVersion = s.TerrainVersion, Tick = s.Tick, Player = s.Player };
        if (s.Fingerprint != resources.Fingerprint || !sim.Definitions().SequenceEqual(s.Definitions) ||
            sim.Baseline(s.Player.Tile).Ground == Ground.Water)
            throw new InvalidDataException("Content mismatch or invalid spawn");
        foreach (var entity in s.Entities)
            if (entity == null || entity.Id < sim.nextId || entity.Id >= s.NextId ||
                sim.Install(entity, restoring: true) != null)
                throw new InvalidDataException("Invalid entity or overlapping footprint");
        if (s.NextId < sim.nextId) throw new InvalidDataException("Invalid next ID");
        sim.nextId = s.NextId;
        sim.RestoreResources(s);
        sim.RestoreMachines(s.Machines);
        return sim;
    }
}
