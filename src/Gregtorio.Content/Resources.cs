using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.RegularExpressions;
using Gregtorio.Core;

namespace Gregtorio.Content;

public static partial class Catalog
{
    private sealed record SourceEntry(string Deposit, string Id, long Amount);
    private sealed record RecipeEntry(string Id, string Output, Ingredient[] Inputs);
    private sealed record ResourceDocument(int Version, long Capacity, WaterSource Water, Material[] Materials,
        Resource[] Items, SourceEntry[] Sources, RecipeEntry[] Recipes, Dictionary<string,string[]> Forms,
        MachineSpec[] Machines, Ingredient[] Fuels, ProcessRecipe[] Processes);

    public static ResourceData LoadResources() => ParseResources(ReadEmbedded("resources.json"));

    public static ResourceData ParseResources(string json)
    {
        var doc = JsonSerializer.Deserialize<ResourceDocument>(json, Options);
        if (doc is not { Version: 1, Capacity: > 0, Materials.Length: > 0, Items.Length: > 0,
            Sources.Length: > 0, Recipes.Length: > 0, Forms: not null, Machines.Length: > 0, Fuels.Length: > 0, Processes.Length: > 0 })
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
            if (item == null || item.Category != "Item" || !ValidId(item.Id) || string.IsNullOrWhiteSpace(item.Name) ||
                item.Material == null || !materials.ContainsKey(item.Material) || !items.TryAdd(item.Id, item))
                throw new InvalidDataException($"Invalid item, material reference or duplicate ID: {item?.Id}");
        }

        foreach (var (material, forms) in doc.Forms.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            if (!materials.ContainsKey(material) || forms == null) throw new InvalidDataException("Unknown form material");
            foreach (var suffix in forms)
            {
                var id = "base:" + suffix;
                if (!ValidId(id) || !items.TryAdd(id, new(id, char.ToUpperInvariant(suffix[0]) +
                    suffix[1..].Replace('_', ' '), material)))
                    throw new InvalidDataException($"Invalid or duplicate form {id}");
            }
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
            if (recipe?.Output == null || recipe.Id != "base:craft_" + recipe.Output.Split(':').Last() || !items.ContainsKey(recipe.Output) ||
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

        var buildings = LoadBase();
        var machines = new Dictionary<string, MachineSpec>();
        var families = new Dictionary<string, MachineSpec>();
        var mined = sources.Values.Select(s => s.Id).ToHashSet();
        foreach (var m in doc.Machines)
        {
            if (m?.Id == null || !buildings.ContainsKey(m.Id) || m.Id == "base:test_rig" ||
                string.IsNullOrEmpty(m.Family) || !machines.TryAdd(m.Id, m) || !families.TryAdd(m.Family, m) ||
                m.Input < 0 || m.Output < 0 || m.Fuel < 0 || m.Filters.IsDefault || m.Ports.IsDefault ||
                !m.Ports.SequenceEqual(new[]{"Input","Output","Fuel"}.Where((_,i) => new[]{m.Input,m.Output,m.Fuel}[i] > 0)) ||
                m.Filters.Distinct().Count() != m.Filters.Length || m.Filters.Any(id => !mined.Contains(id) || id == "base:wood") ||
                !(m.Provider switch
                {
                    "Storage" => m.Input > 0 && m.Output == 0 && m.Fuel == 0 && m.Filters.IsEmpty,
                    "Manual" => m.Output > 0 && m.Input > 0 && m.Fuel == 0 && m.Filters.IsEmpty,
                    "FuelHeat" => m.Output > 0 && m.Fuel > 0 && (m.Input > 0) == m.Filters.IsEmpty,
                    _ => false
                })) throw new InvalidDataException($"Invalid machine {m?.Id}");
        }
        if (machines.Count != buildings.Count - 1) throw new InvalidDataException("Missing machine");
        var fuelIds = new HashSet<string>();
        foreach (var f in doc.Fuels)
            if (f?.Id == null || !items.ContainsKey(f.Id) || f.Amount <= 0 || !fuelIds.Add(f.Id))
                throw new InvalidDataException("Invalid fuel");
        if (!fuelIds.SetEquals(["base:coal","base:charcoal"]) || doc.Fuels[0].Id != "base:coal")
            throw new InvalidDataException("Invalid primitive fuel priority");

        void ValidateBatch(ImmutableArray<Ingredient> batch, int capacity, bool extraction)
        {
            if (batch.IsDefault || batch.IsEmpty != extraction) throw new InvalidDataException("Invalid batch");
            var seen = new HashSet<string>();
            long space = capacity;
            foreach (var part in batch)
            {
                if (part?.Id == null || !items.ContainsKey(part.Id) || !seen.Add(part.Id) ||
                    part.Amount <= 0 || part.Amount > space) throw new InvalidDataException("Invalid batch quantity or ID");
                space -= part.Amount;
            }
        }
        var processes = new Dictionary<string, ProcessRecipe>();
        foreach (var r in doc.Processes)
        {
            if (r == null || !ValidId(r.Id) || !processes.TryAdd(r.Id, r) || doc.Recipes.Any(h => h.Id == r.Id) ||
                r.Family == null || !families.TryGetValue(r.Family, out var m) || m.Provider != r.Provider ||
                m.Output == 0 || r.DurationTicks <= 0)
                throw new InvalidDataException($"Invalid process {r?.Id}");
            ValidateBatch(r.Inputs, m.Input, !m.Filters.IsEmpty);
            ValidateBatch(r.Outputs, m.Output, !m.Filters.IsEmpty);
        }
        foreach (var m in machines.Values)
            if (m.Output > 0 && !processes.Values.Any(r => r.Family == m.Family))
                throw new InvalidDataException($"Missing recipes for {m.Id}");

        // Grow the reachable set from gatherable resources, independent of JSON recipe order.
        var reachable = sources.Values.Select(s => s.Id).ToHashSet();
        int before;
        do
        {
            before = reachable.Count;
            foreach (var (output, inputs) in recipes)
                if (inputs.All(i => reachable.Contains(i.Id))) reachable.Add(output);
            foreach (var r in processes.Values)
                if (reachable.Contains(families[r.Family].Id) && r.Inputs.All(i => reachable.Contains(i.Id)) &&
                    (r.Provider != "FuelHeat" || fuelIds.Any(reachable.Contains)))
                    reachable.UnionWith(r.Outputs.Select(i => i.Id));
        } while (before != reachable.Count);
        foreach (var id in items.Keys)
            if (!reachable.Contains(id)) throw new InvalidDataException($"Unreachable item: {id}");
        foreach (var id in buildings.Keys)
            if (!recipes.ContainsKey(id) || sources.Values.Any(s => s.Id == id))
                throw new InvalidDataException($"Building must be crafted: {id}");

        return new(doc.Capacity, doc.Water, items.ToFrozenDictionary(), sources.ToFrozenDictionary(), recipes.ToFrozenDictionary())
        {
            Materials = materials.ToFrozenDictionary(),
            Machines = machines.ToFrozenDictionary(),
            Processes = processes.ToFrozenDictionary(),
            Fuels = [..doc.Fuels],
            Fingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(doc))))
        };
    }
}
