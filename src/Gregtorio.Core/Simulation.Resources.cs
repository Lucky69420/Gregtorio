namespace Gregtorio.Core;

public sealed record InventoryEntry(string Id, long Amount);
public sealed record Depletion(Tile Tile, string Id, long Remaining);

public sealed partial class Simulation
{
    public const int MiningReach = 8;
    private readonly Dictionary<string, long> inventory = new(StringComparer.Ordinal);
    // Missing tiles use the initial reserve. A zero entry records exhaustion until the player returns a unit.
    private readonly Dictionary<Tile, Depletion> depletions = new();

    public long Used { get; private set; }
    public long Count(string id) => inventory.GetValueOrDefault(id);

    public long Remaining(Tile tile)
    {
        if (depletions.TryGetValue(tile, out var record)) return record.Remaining;
        return resources.Sources.GetValueOrDefault(Terrain.Sample(seed, tile).Deposit)?.Amount ?? 0;
    }

    public Surface SurfaceAt(Tile tile)
    {
        var surface = Terrain.Sample(seed, tile);
        return surface.Deposit != Deposit.None && depletions.GetValueOrDefault(tile)?.Remaining == 0
            ? new(surface.Ground) : surface;
    }

    private string? DepositAccess(Tile tile)
    {
        var here = Player.Tile;
        if (tile.Planet != here.Planet || Math.Abs((long)tile.X - here.X) > MiningReach ||
            Math.Abs((long)tile.Y - here.Y) > MiningReach) return "Out of reach";
        if (At(tile) != null) return "Occupied";
        var surface = Terrain.Sample(seed, tile);
        if (surface.Ground == Ground.Water) return $"{resources.Water.Name} · Liquid source";
        if (surface.Deposit == Deposit.None) return "No deposit";
        return null;
    }

    public string? CanMine(Tile tile)
    {
        if (DepositAccess(tile) is string reason) return reason;
        if (depletions.GetValueOrDefault(tile)?.Remaining == 0) return "Depleted";
        return Used >= resources.Capacity ? "Inventory full" : null;
    }

    private string? Extract(Tile tile)
    {
        if (CanMine(tile) is string reason) return reason;
        var source = resources.Sources[Terrain.Sample(seed, tile).Deposit];
        depletions[tile] = new(tile, source.Id, checked(Remaining(tile) - 1));
        Credit(source.Id, 1);
        return null;
    }

    public string? CanReturn(Tile tile)
    {
        if (DepositAccess(tile) is string reason) return reason;
        if (!depletions.TryGetValue(tile, out var reserve)) return "Deposit full";
        return Count(reserve.Id) > 0 ? null : $"No {resources.Items[reserve.Id].Name} in inventory";
    }

    private string? Refill(Tile tile)
    {
        if (CanReturn(tile) is string reason) return reason;
        var reserve = depletions[tile];
        long remaining = checked(reserve.Remaining + 1);
        var source = resources.Sources[Terrain.Sample(seed, tile).Deposit];
        Spend(reserve.Id, 1);
        if (remaining == source.Amount) depletions.Remove(tile);
        else depletions[tile] = reserve with { Remaining = remaining };
        return null;
    }

    public string? CanCraft(string id)
    {
        if (id == null || !resources.Recipes.TryGetValue(id, out var recipe)) return "Unknown recipe";
        // Validated recipes have distinct inputs and consume at least one unit per output.
        foreach (var input in recipe)
            if (Count(input.Id) < input.Amount) return $"Need {input.Amount} {resources.Items[input.Id].Name}";
        return null;
    }

    private string? Make(string id)
    {
        if (CanCraft(id) is string reason) return reason;
        foreach (var input in resources.Recipes[id]) Spend(input.Id, input.Amount);
        Credit(id, 1);
        return null;
    }

    // Callers preflight the complete transfer before committing any changes.
    private void Credit(string id, long amount)
    {
        inventory[id] = checked(Count(id) + amount);
        Used = checked(Used + amount);
    }

    private void Spend(string id, long amount)
    {
        long left = checked(inventory[id] - amount);
        if (left == 0) inventory.Remove(id);
        else inventory[id] = left;
        Used = checked(Used - amount);
    }

    private void RestoreResources(Snapshot s)
    {
        if (s.Inventory == null || s.Depletions == null)
            throw new InvalidDataException("Missing resource state");
        foreach (var entry in s.Inventory)
        {
            if (entry?.Id == null || !resources.Items.ContainsKey(entry.Id) || inventory.ContainsKey(entry.Id) ||
                entry.Amount <= 0 || entry.Amount > resources.Capacity - Used)
                throw new InvalidDataException("Invalid inventory entry");
            Credit(entry.Id, entry.Amount);
        }
        foreach (var d in s.Depletions)
        {
            if (d == null || d.Tile.Planet != Player.Tile.Planet ||
                !resources.Sources.TryGetValue(Terrain.Sample(seed, d.Tile).Deposit, out var source) ||
                d.Id != source.Id || d.Remaining < 0 || d.Remaining >= source.Amount ||
                !depletions.TryAdd(d.Tile, d))
                throw new InvalidDataException("Invalid deposit reserve");
        }
    }
}
