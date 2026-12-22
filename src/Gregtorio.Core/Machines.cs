using System.Collections.Immutable;

namespace Gregtorio.Core;

public enum Port { Input, Output, Fuel }
public abstract record MachineCommand(long Machine) : Command;
public sealed record Configure(long Machine, string Recipe, string? Filter = null) : MachineCommand(Machine);
public sealed record Enable(long Machine, bool Enabled) : MachineCommand(Machine);
public sealed record Cancel(long Machine) : MachineCommand(Machine);
public sealed record Work(long Machine) : MachineCommand(Machine);
public sealed record Transfer(long Machine, Port Port, string Id, long Amount, bool Withdraw) : MachineCommand(Machine);

// Pure permission check. The engine owns all debits and advances at most once per tick.
public interface IWorkProvider
{
    bool Allows(long machine, ProcessRecipe recipe, long tick);
}

public sealed record Batch(int Progress, Tile? Deposit, ImmutableArray<Ingredient> Inputs,
    ImmutableArray<Ingredient> Outputs);
public sealed record MachineState(long EntityId, string? Recipe, string? Filter, bool Enabled, long Heat,
    ImmutableArray<Ingredient> Input, ImmutableArray<Ingredient> Output, ImmutableArray<Ingredient> Fuel, Batch? Active)
{
    public ImmutableArray<Ingredient> Items(Port port) => port switch
    {
        Port.Input => Input, Port.Output => Output, Port.Fuel => Fuel,
        _ => throw new ArgumentOutOfRangeException(nameof(port))
    };

    public long Count(Port port, string id) => Items(port).FirstOrDefault(i => i.Id == id)?.Amount ?? 0;
    public long Reserved(Port port) => Active == null ? 0 : port switch
    {
        Port.Input => Active.Inputs.Sum(i => i.Amount),
        Port.Output => Active.Outputs.Sum(i => i.Amount),
        _ => 0
    };

    internal MachineState Change(Port port, string id, long delta)
    {
        long next = checked(Count(port, id) + delta);
        if (next < 0) throw new InvalidOperationException("Unfunded debit");
        var entries = Items(port).Where(i => i.Id != id);
        if (next > 0) entries = entries.Append(new(id, next));
        var updated = entries.OrderBy(i => i.Id, StringComparer.Ordinal).ToImmutableArray();
        return port switch
        {
            Port.Input => this with { Input = updated },
            Port.Output => this with { Output = updated },
            _ => this with { Fuel = updated }
        };
    }
}

public sealed partial class Simulation
{
    private readonly SortedDictionary<long, MachineState> machines = new();
    private readonly SortedSet<long> enabled = new();
    private readonly HashSet<long> productive = new();
    private long? worker;
    public IWorkProvider? WorkProvider { get; init; }
    public MachineState? Machine(long id) => machines.GetValueOrDefault(id);
    public Entity? Find(long id) => entities.GetValueOrDefault(id);
    public bool Running(long id) => productive.Contains(id);
    public MachineSpec Spec(long id) => resources.Machines[entities[id].Placement.Definition];
    private ProcessRecipe? Recipe(MachineState m) => m.Recipe == null ? null : resources.Processes[m.Recipe];

    public IEnumerable<Tile> Footprint(long id)
    {
        var p = entities[id].Placement;
        return buildings[p.Definition].Cells(p.Anchor, p.Rotated);
    }

    private bool InReach(Tile t) => Player.Tile.Planet == t.Planet &&
        Math.Abs((long)Player.Tile.X - t.X) <= MiningReach && Math.Abs((long)Player.Tile.Y - t.Y) <= MiningReach;
    public bool Accessible(long id) => machines.ContainsKey(id) && Footprint(id).Any(InReach);

    private bool Accepts(MachineSpec spec, ProcessRecipe? recipe, Port port, string id) => port switch
    {
        Port.Input => spec.Provider == "Storage" || recipe?.Inputs.Any(i => i.Id == id) == true,
        Port.Fuel => spec.Fuel > 0 && resources.Fuels.Any(f => f.Id == id),
        _ => false
    };

    public static long Capacity(MachineSpec spec, Port port) => port switch
    {
        Port.Input => spec.Input, Port.Output => spec.Output, Port.Fuel => spec.Fuel, _ => 0
    };

    public long Maximum(long machine, Port port, string id, bool withdraw)
    {
        if (id == null || !resources.Items.ContainsKey(id) || !Enum.IsDefined(port) || !Accessible(machine)) return 0;
        var m = machines[machine];
        if (withdraw) return Math.Min(m.Count(port, id), resources.Capacity - Used);
        var spec = Spec(machine);
        if (!Accepts(spec, Recipe(m), port, id)) return 0;
        return Math.Min(Count(id), Capacity(spec, port) - m.Reserved(port) - m.Items(port).Sum(i => i.Amount));
    }

    private string? Apply(MachineCommand command)
    {
        long id = command.Machine;
        if (!machines.TryGetValue(id, out var m)) return "Unknown machine";
        if (!Accessible(id)) return "Out of reach";
        var spec = Spec(id);
        switch (command)
        {
            case Transfer t:
                if (t.Amount <= 0 || t.Amount > Maximum(id, t.Port, t.Id, t.Withdraw))
                    return "Check item, amount and available space";
                var updated = m.Change(t.Port, t.Id, t.Withdraw ? -t.Amount : t.Amount);
                if (t.Withdraw) Credit(t.Id, t.Amount);
                else Spend(t.Id, t.Amount);
                machines[id] = updated;
                break;
            case Configure c:
                if (m.Active != null) return "Finish or cancel the batch";
                if (c.Recipe == null || !resources.Processes.TryGetValue(c.Recipe, out var r) ||
                    r.Family != spec.Family || (spec.Filters.IsEmpty ? c.Filter != null : !spec.Filters.Contains(c.Filter!)))
                    return "Invalid recipe or filter";
                if (m.Input.Any(i => !Accepts(spec, r, Port.Input, i.Id))) return "Drain incompatible input";
                machines[id] = m with { Recipe = r.Id, Filter = c.Filter, Enabled = false };
                enabled.Remove(id);
                break;
            case Enable e:
                if (spec.Provider != "FuelHeat" || m.Recipe == null) return "Configure a fuel machine first";
                machines[id] = m with { Enabled = e.Enabled };
                if (e.Enabled) enabled.Add(id); else enabled.Remove(id);
                break;
            case Work:
                if (spec.Provider != "Manual" || m.Recipe == null) return "Select a manual recipe";
                worker = id;
                break;
            case Cancel:
                if (m.Active == null) return "No active batch";
                foreach (var i in m.Active.Inputs) m = m.Change(Port.Input, i.Id, i.Amount);
                machines[id] = m with { Active = null, Enabled = false };
                enabled.Remove(id);
                if (worker == id) worker = null;
                break;
            default: return "Unknown operation";
        }
        return null;
    }

    private Ingredient? NextFuel(MachineState m) =>
        resources.Fuels.FirstOrDefault(f => m.Count(Port.Fuel, f.Id) > 0);

    private string? Check(MachineState m, out Tile? deposit)
    {
        deposit = m.Active?.Deposit;
        var r = Recipe(m);
        if (r == null) return Spec(m.EntityId).Provider == "Storage" ? "Storage" : "Choose recipe";
        if (r.Provider == "FuelHeat" && !m.Enabled) return "Disabled";
        if (m.Active == null)
        {
            foreach (var i in r.Inputs)
                if (m.Count(Port.Input, i.Id) < i.Amount) return "Need " + resources.Items[i.Id].Name;
            long amount = m.Filter == null ? r.Outputs.Sum(i => i.Amount) : 1;
            if (m.Output.Sum(i => i.Amount) + amount > Spec(m.EntityId).Output) return "Output full";
            if (m.Filter != null)
            {
                foreach (var tile in Footprint(m.EntityId))
                    if (Matches(tile, m.Filter)) { deposit = tile; break; }
                if (deposit == null) return "Deposit depleted";
            }
        }
        if (deposit is Tile reserved && !Matches(reserved, m.Filter!)) return "Deposit depleted";
        if (r.Provider == "Manual" && (worker != m.EntityId || !Accessible(m.EntityId))) return "Needs manual work";
        if (r.Provider == "FuelHeat" && m.Heat == 0 && NextFuel(m) == null) return "No fuel";
        return WorkProvider?.Allows(m.EntityId, r, Tick) == false ? "Work unavailable" : null;
    }

    public string Status(long id) => !Accessible(id) ? "Out of reach" :
        Running(id) ? "Running" : Check(machines[id], out _) ?? "Ready";

    private void Process(long id)
    {
        var m = machines[id];
        if (Check(m, out var deposit) != null) return;
        var r = Recipe(m)!;
        if (m.Active == null)
        {
            foreach (var i in r.Inputs) m = m.Change(Port.Input, i.Id, -i.Amount);
            ImmutableArray<Ingredient> outputs = m.Filter == null ? r.Outputs : [new(m.Filter, 1)];
            m = m with { Active = new(0, deposit, r.Inputs, outputs) };
        }
        if (r.Provider == "FuelHeat")
        {
            if (m.Heat == 0)
            {
                var f = NextFuel(m)!;
                m = m.Change(Port.Fuel, f.Id, -1) with { Heat = f.Amount };
            }
            m = m with { Heat = m.Heat - 1 };
        }
        var batch = m.Active! with { Progress = m.Active.Progress + 1 };
        if (batch.Progress == r.DurationTicks)
        {
            if (deposit is Tile t) depletions[t] = new(t, m.Filter!, Remaining(t) - 1);
            foreach (var i in batch.Outputs) m = m.Change(Port.Output, i.Id, i.Amount);
            m = m with { Active = null };
        }
        else m = m with { Active = batch };
        machines[id] = m;
        productive.Add(id);
    }

    private void AdvanceMachines()
    {
        productive.Clear();
        if (worker is long id) enabled.Add(id);
        foreach (long active in enabled) Process(active);
        if (worker is long manual) enabled.Remove(manual);
        worker = null;
    }

    private bool Matches(Tile t, string filter) =>
        resources.Sources.GetValueOrDefault(SurfaceAt(t).Deposit)?.Id == filter;

    public string? Site(Place p)
    {
        if (p?.Definition == null || !buildings.TryGetValue(p.Definition, out var b)) return "Unknown building";
        if (p.Anchor.Planet < 0 ||
            p.Anchor.X > int.MaxValue - ((p.Rotated ? b.Height : b.Width) - 1) ||
            p.Anchor.Y > int.MaxValue - ((p.Rotated ? b.Width : b.Height) - 1)) return "Invalid coordinates";
        bool eligible = false;
        resources.Machines.TryGetValue(p.Definition, out var spec);
        foreach (var t in b.Cells(p.Anchor, p.Rotated))
        {
            if (Blocked(t) is string reason) return reason;
            if (spec == null) continue;
            var deposit = SurfaceAt(t).Deposit;
            if (deposit == Deposit.None) continue;
            if (spec.Filters.IsEmpty) return "Clear deposits first";
            eligible |= spec.Filters.Contains(resources.Sources[deposit].Id);
        }
        return spec != null && !spec.Filters.IsEmpty && !eligible ? "Need mineral deposit" : null;
    }
}
