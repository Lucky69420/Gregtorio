using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.RegularExpressions;
using Gregtorio.Core;

namespace Gregtorio.Content;

public static partial class Catalog
{
    private sealed record SourceEntry(string Deposit, string Id, long Amount);
    private sealed record RecipeEntry(string Output, Ingredient[] Inputs);
    private sealed record ResourceDocument(int Version, long Capacity, WaterSource Water, Material[] Materials,
        Resource[] Items, SourceEntry[] Sources, RecipeEntry[] Recipes);

    public static ResourceData LoadResources() => ParseResources(ReadEmbedded("resources.json"));

    public static ResourceData ParseResources(string json)
    {
        var doc = JsonSerializer.Deserialize<ResourceDocument>(json, Options);
        if (doc is not { Version: 1, Capacity: > 0, Materials.Length: > 0, Items.Length: > 0,
            Sources.Length: > 0, Recipes.Length: > 0 })
            throw new InvalidDataException("Expected version 1, positive capacity and nonempty resource tables.");

        var materials = new Dictionary<string, Material>();
        foreach (var m in doc.Materials)
        {
            if (m == null || !ValidId(m.Id) || string.IsNullOrWhiteSpace(m.Name) ||
                m.Color == null || !Regex.IsMatch(m.Color, @"\A#[a-fA-F0-9]{6}\z") || !materials.TryAdd(m.Id, m))
                throw new InvalidDataException($"Invalid or duplicate material: {m?.Id}");
        }

        var items = new Dictionary<string, Resource>();
        foreach (var item in doc.Items)
        {
            if (item == null || !ValidId(item.Id) || string.IsNullOrWhiteSpace(item.Name) ||
                item.Material == null || !materials.ContainsKey(item.Material) || !items.TryAdd(item.Id, item))
                throw new InvalidDataException($"Invalid item, material reference or duplicate ID: {item?.Id}");
        }

        if (doc.Water is not { Unit: "mL" } || !ValidId(doc.Water.Id) ||
            string.IsNullOrWhiteSpace(doc.Water.Name) || items.ContainsKey(doc.Water.Id))
            throw new InvalidDataException("Expected a distinct water source measured in mL.");

        var sources = new Dictionary<Deposit, Source>();
        foreach (var s in doc.Sources)
        {
            if (s == null || s.Id == null || !items.ContainsKey(s.Id) || s.Amount <= 0 ||
                !Enum.TryParse<Deposit>(s.Deposit, out var deposit) || !Enum.IsDefined(deposit) ||
                deposit == Deposit.None || deposit.ToString() != s.Deposit ||
                !sources.TryAdd(deposit, new Source(s.Id, s.Amount)))
                throw new InvalidDataException($"Invalid or duplicate source: {s?.Deposit} ({s?.Id})");
        }
        foreach (var deposit in Enum.GetValues<Deposit>())
            if (deposit != Deposit.None && !sources.ContainsKey(deposit))
                throw new InvalidDataException($"Missing source for {deposit}");

        var recipes = new Dictionary<string, ImmutableArray<Ingredient>>();
        foreach (var recipe in doc.Recipes)
        {
            if (recipe?.Output == null || !items.ContainsKey(recipe.Output) ||
                recipe.Inputs is not { Length: > 0 } || recipes.ContainsKey(recipe.Output))
                throw new InvalidDataException($"Invalid or duplicate recipe: {recipe?.Output}");

            long remaining = doc.Capacity;
            var used = new HashSet<string>();
            foreach (var input in recipe.Inputs)
            {
                if (input?.Id == null || !items.ContainsKey(input.Id) || !used.Add(input.Id) ||
                    input.Amount <= 0 || input.Amount > remaining)
                    throw new InvalidDataException($"Invalid ingredient {input?.Id} for {recipe.Output}");
                remaining -= input.Amount;
            }
            recipes.Add(recipe.Output, [.. recipe.Inputs]);
        }

        // Grow the reachable set from gatherable resources, independent of JSON recipe order.
        var reachable = sources.Values.Select(s => s.Id).ToHashSet();
        int before;
        do
        {
            before = reachable.Count;
            foreach (var (output, inputs) in recipes)
                if (inputs.All(i => reachable.Contains(i.Id))) reachable.Add(output);
        } while (before != reachable.Count);
        foreach (var id in items.Keys)
            if (!reachable.Contains(id)) throw new InvalidDataException($"Unreachable item: {id}");
        foreach (var id in LoadBase().Keys)
            if (!recipes.ContainsKey(id) || sources.Values.Any(s => s.Id == id))
                throw new InvalidDataException($"Building must be crafted: {id}");

        return new(doc.Capacity, doc.Water, items.ToFrozenDictionary(), sources.ToFrozenDictionary(), recipes.ToFrozenDictionary())
        {
            Materials = materials.ToFrozenDictionary()
        };
    }
}
