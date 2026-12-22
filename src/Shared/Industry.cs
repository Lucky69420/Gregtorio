using Gregtorio.Core;

public record Choice(string Key, string Label);
public record MoveOption(string Key, string Label, long Max, Transfer Request);
public record PanelData(string Title, string State, string Details, int Progress, int Duration,
    Choice[] Recipes, string Selected, string Buffers, MoveOption[] Transfers,
    bool Manual, bool Fuel, bool Enabled, bool Active, long Heat);

// Shared read model for both hosts. Actions carry the original entity and item IDs.
public static class Industry
{
    public static Choice[] Buildings(ResourceData data) => data.Recipes.Keys
        .OrderBy(k => k == "base:test_rig" ? 2 : k == "base:stone_furnace" ? 0 : 1)
        .ThenBy(k => k, StringComparer.Ordinal).Select(k => new Choice(k, data.Items[k].Name)).ToArray();

    public static Configure Select(long id, string key)
    {
        var parts = key.Split('|');
        return new(id, parts[0], parts.Length > 1 ? parts[1] : null);
    }

    public static PanelData? Panel(Simulation s, ResourceData data, Building building, long id)
    {
        if (s.Machine(id) is not { } m) return null;
        var spec = s.Spec(id);
        string Name(string key) => data.Items[key].Name;
        string List(IEnumerable<Ingredient> entries) =>
            string.Join(" + ", entries.Select(i => $"{i.Amount} {Name(i.Id)}"));
        var recipes = data.Processes.Values.Where(r => r.Family == spec.Family)
            .OrderBy(r => r.Id, StringComparer.Ordinal).ToArray();
        var choices = recipes.Select(r => new Choice(r.Id, r.Id[5..].Replace('_',' '))).ToArray();
        if (!spec.Filters.IsEmpty)
            choices = spec.Filters.Select(k => new Choice(recipes.Single().Id + "|" + k,
                $"{Name(k)} · {s.Footprint(id).Where(t => data.Sources.GetValueOrDefault(s.Baseline(t).Deposit)?.Id == k).Sum(s.Remaining)} left")).ToArray();

        var recipe = m.Recipe == null ? null : data.Processes[m.Recipe];
        var details = recipe == null ? "" : m.Filter != null ? $"1 {Name(m.Filter)} per batch" :
            $"{List(recipe.Inputs)} → {List(recipe.Outputs)}";
        if (recipe != null) details += $" · {recipe.DurationTicks / (double)Simulation.Frequency:0.#}s";
        if (spec.Fuel > 0) details += "\nHeat " + m.Heat + " · " +
            string.Join(", ", data.Fuels.Select(f => $"{Name(f.Id)} {f.Amount}"));
        var transfers = new List<MoveOption>();
        var buffers = new List<string>();
        foreach (var port in Enum.GetValues<Port>())
        {
            long cap = Simulation.Capacity(spec, port);
            if (cap == 0) continue;
            var items = m.Items(port);
            string label = spec.Provider == "Storage" ? "Crate" : port.ToString();
            string held = m.Reserved(port) > 0 ? $" +{m.Reserved(port)} reserved" : "";
            buffers.Add($"{label} {items.Sum(i => i.Amount)}/{cap}{held}   {List(items)}");
            void Offer(string key, bool take)
            {
                var max = s.Maximum(id, port, key, take);
                if (max == 0) return;
                var text = take ? $"{label} → Pack" : $"Pack → {label}";
                transfers.Add(new($"{port}/{key}/{take}", $"{text} · {Name(key)}", max, new(id,port,key,1,take)));
            }
            foreach (var item in items) Offer(item.Id, true);
            foreach (string key in data.Items.Keys.Order(StringComparer.Ordinal))
                if (s.Count(key) > 0) Offer(key, false);
        }
        var p = s.Find(id)!.Placement;
        string size = p.Rotated ? $"{building.Height}×{building.Width}" : $"{building.Width}×{building.Height}";
        return new($"{Name(spec.Id)}  {size}", s.Status(id), details, m.Active?.Progress ?? 0,
            recipe?.DurationTicks ?? 0, choices, m.Recipe + (m.Filter == null ? "" : "|" + m.Filter),
            string.Join("\n", buffers), transfers.ToArray(), spec.Provider == "Manual",
            spec.Provider == "FuelHeat", m.Enabled, m.Active != null, m.Heat);
    }

    // Shared pixel masks: outline, shadow, body, highlight, productive indicator.
    public static string[] Sprite(string id) => id switch
    {
        "base:stone_furnace" => ["..0000..","..0220..",".033220.","03222220","02000020","02044020","01044010","00000000"],
        "base:workbench" => ["........","..00000.","...110..","...000..","03333330","01111110",".02..20.",".00..00."],
        "base:manual_crusher" => [".0...0..",".02120..",".00000..","03003000","01201204","000000.0","012210..","000000.."],
        "base:storage_crate" => ["00000000","03222230","03111130","03212230","03221230","03222130","03111130","00000000"],
        "base:charcoal_kiln" => ["...00...","..0330..",".022220.","03213220","02122210","02000020","01044010","00000000"],
        "base:mechanical_miner" => ["00000000","04211240","01033010","01022010","01031010","01012010","01.00.10","00....00"],
        _ => ["00000000","03333330","01000010","01333310","01000010","01333310","01111110","00000000"]
    };

    public static string[] Palette(string id, bool running) =>
        ["#18232b","#3a454c", id switch
        {
            "base:charcoal_kiln" => "#aa5431",
            "base:workbench" or "base:storage_crate" => "#a57041",
            "base:mechanical_miner" => "#dc8b37",
            _ => "#778791"
        }, "#d0c6a9", running ? "#ffac30" : "#293034"];
}
