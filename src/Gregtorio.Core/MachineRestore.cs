namespace Gregtorio.Core;

public sealed partial class Simulation
{
    private void RestoreMachines(MachineState[] states)
    {
        if (machines.Count != states.Length) throw new InvalidDataException("Missing machine state");
        long previous = 0;
        foreach (var m in states)
        {
            if (m == null || m.EntityId <= previous || !machines.ContainsKey(m.EntityId))
                throw new InvalidDataException("Invalid machine identity");
            previous = m.EntityId;
            var spec = Spec(m.EntityId);
            ProcessRecipe? recipe = null;
            if (m.Recipe != null && (!resources.Processes.TryGetValue(m.Recipe, out recipe) || recipe.Family != spec.Family))
                throw new InvalidDataException("Unknown process");
            if (m.Heat < 0 || m.Heat >= resources.Fuels.Max(f => f.Amount) ||
                ((m.Enabled || m.Heat > 0) && (recipe == null || spec.Provider != "FuelHeat")) ||
                (recipe == null || spec.Filters.IsEmpty ? m.Filter != null : !spec.Filters.Contains(m.Filter!)))
                throw new InvalidDataException("Invalid machine configuration");

            if (!spec.Filters.IsEmpty && !Footprint(m.EntityId).Any(t =>
                spec.Filters.Contains(resources.Sources.GetValueOrDefault(Baseline(t).Deposit)?.Id!)))
                throw new InvalidDataException("Miner has no underlying deposit");
            if (spec.Filters.IsEmpty && Footprint(m.EntityId).Any(t => SurfaceAt(t).Deposit != Deposit.None))
                throw new InvalidDataException("Machine overlaps a live deposit");
            if (m.Active is { } batch)
            {
                if (recipe == null || batch.Progress <= 0 || batch.Progress >= recipe.DurationTicks ||
                    batch.Inputs.IsDefault || batch.Outputs.IsDefault || !batch.Inputs.SequenceEqual(recipe.Inputs))
                    throw new InvalidDataException("Invalid in-process batch");
                if (m.Filter == null)
                {
                    if (batch.Deposit != null || !batch.Outputs.SequenceEqual(recipe.Outputs))
                        throw new InvalidDataException("Invalid output reservation");
                }
                else if (batch.Deposit is not Tile t || At(t)?.Id != m.EntityId || !Matches(t, m.Filter) ||
                         !batch.Outputs.SequenceEqual([new Ingredient(m.Filter, 1)]))
                    throw new InvalidDataException("Invalid deposit reservation");
            }
            foreach (var port in Enum.GetValues<Port>())
            {
                var entries = m.Items(port);
                if (entries.IsDefault) throw new InvalidDataException("Missing buffer");
                long space = Capacity(spec, port) - m.Reserved(port);
                string? prior = null;
                foreach (var item in entries)
                {
                    if (item?.Id == null || !resources.Items.ContainsKey(item.Id) ||
                        string.CompareOrdinal(prior, item.Id) >= 0 || item.Amount <= 0 || item.Amount > space ||
                        (port == Port.Output ? !PossibleOutput(spec, item.Id) : !Accepts(spec, recipe, port, item.Id)))
                        throw new InvalidDataException("Invalid machine inventory");
                    space -= item.Amount;
                    prior = item.Id;
                }
            }
            machines[m.EntityId] = m;
            if (m.Enabled) enabled.Add(m.EntityId);
        }
    }

    private bool PossibleOutput(MachineSpec spec, string id) => spec.Filters.Contains(id) ||
        resources.Processes.Values.Any(r => r.Family == spec.Family && r.Outputs.Any(i => i.Id == id));
}
