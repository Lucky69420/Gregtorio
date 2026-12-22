using System.Collections.Frozen;
using System.Collections.Immutable;

namespace Gregtorio.Core;

public sealed record Material(string Id, string Name, string Color);
public sealed record Resource(string Id, string Name, string Material, string Category = "Item");
public sealed record Ingredient(string Id, long Amount);
public sealed record Source(string Id, long Amount);

public sealed record WaterSource(string Id, string Name, string Unit);

// All quantities in this solid-only registry count individual items.
// Source.Amount is the starting reserve per tile. Recipes yield one item of their key.
public sealed record ResourceData(
    long Capacity, WaterSource Water,
    FrozenDictionary<string, Resource> Items,
    FrozenDictionary<Deposit, Source> Sources,
    FrozenDictionary<string, ImmutableArray<Ingredient>> Recipes)
{
    public required FrozenDictionary<string, MachineSpec> Machines { get; init; }
    public required FrozenDictionary<string, ProcessRecipe> Processes { get; init; }
    public required ImmutableArray<Ingredient> Fuels { get; init; }
    public required string Fingerprint { get; init; }
    public FrozenDictionary<string, Material> Materials { get; init; } = FrozenDictionary<string, Material>.Empty;
}

public sealed record MachineSpec(string Id, string Family, string Provider, int Input, int Output, int Fuel,
    ImmutableArray<string> Ports, ImmutableArray<string> Filters);

public sealed record ProcessRecipe(string Id, string Family, string Provider, int DurationTicks,
    ImmutableArray<Ingredient> Inputs, ImmutableArray<Ingredient> Outputs);
