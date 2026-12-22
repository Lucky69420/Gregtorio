using Gregtorio.Core;
using Gregtorio.Content;
using Gregtorio.Persistence;

static class IndustryTests
{
    static readonly System.Collections.Frozen.FrozenDictionary<string, Building> Buildings = Catalog.LoadBase();
    static readonly ResourceData Data = Catalog.LoadResources();
    static readonly WorldFile Codec = new("", Buildings, Data);
    const string Iron = "base:iron_ore", Bar = "base:iron_ingot", Coal = "base:coal", Wood = "base:wood";
    static readonly Tile Site = new(0, 1, -2);
    static Simulation Fresh() => new(69420, Buildings, Data);

    static Simulation Fixture(string kind, params InventoryEntry[] items)
    {
        var state = Fresh().Capture() with { Inventory = [new("base:" + kind, 1), .. items] };
        var world = Simulation.Restore(state, Buildings, Data);
        Commit(world, new Place(Site, "base:" + kind));
        return world;
    }

    static void Commit(Simulation s, params Command[] commands)
    {
        var errors = s.Step(commands);
        for (int i = 0; i < errors.Length; i++)
            if (errors[i] != null) throw new Exception($"{commands[i]} failed: {errors[i]}");
    }

    static void Wait(Simulation s, int count, params Command[] work)
    {
        for (int i = 0; i < count; i++) Commit(s, work);
    }

    static Simulation Reload(Simulation s)
    {
        var text = Codec.Encode(s);
        var copy = Codec.Decode(text);
        if (Codec.Encode(copy) != text) throw new Exception("Save drift");
        return copy;
    }

    public static void Run(Action<bool,string> check)
    {
        var furnace = Fixture("stone_furnace", new(Iron, 20), new(Coal, 2));
        var input = new Transfer(1, Port.Input, Iron, 16, false);
        var burn = new Transfer(1, Port.Fuel, Coal, 1, false);
        var raw = new Configure(1, "base:smelt_raw_iron");
        var start = new Enable(1, true);
        Commit(furnace, raw, input, burn);
        Wait(furnace, 10);
        check(furnace.Machine(1)!.Count(Port.Fuel, Coal) == 1, "disabled furnace spends nothing");
        Commit(furnace, start);
        var reject = furnace.Step(input with { Amount = 1 }, raw, new Remove(Site));
        check(reject.All(e => e != null) && furnace.Count(Iron) == 4, "input rollback space, switching and removal guarded");
        furnace = Reload(furnace);
        Commit(furnace, new Cancel(1));
        var m = furnace.Machine(1)!;
        check(m.Count(Port.Input, Iron) == 16 && m.Heat == 1198 && !m.Enabled, "cancel restores inputs only");
        Commit(furnace, start);
        Wait(furnace, 1200);
        m = furnace.Machine(1)!;
        check(m.Count(Port.Output, Bar) == 4 && m.Active?.Progress == 238 && m.Heat == 0, "starved mid-batch");
        Commit(furnace, burn);
        Wait(furnace, 1);
        check(furnace.Machine(1)!.Count(Port.Output, Bar) == 5, "resume and commit once");
        Wait(furnace, 900);
        check(furnace.Machine(1)!.Heat == 478, "no fuel waste when empty");
        Commit(furnace, new Transfer(1, Port.Output, Bar, 8, true));
        check(furnace.Step(new Remove(Site))[0] == "Confirm heat vent", "heat vent confirmation");
        Commit(furnace, new Remove(Site, true));
        check(furnace.Count("base:stone_furnace") == 1 && furnace.Count(Bar) == 8, "vent and recover exactly once");

        var bench = Fixture("workbench", new InventoryEntry(Wood, 8));
        Commit(bench, new Configure(1, "base:saw_planks"), new Transfer(1, Port.Input, Wood, 8, false));
        var work = new Work(1);
        Wait(bench, 119, work, work);
        bench = Reload(bench);
        Wait(bench, 100);
        check(bench.Machine(1)!.Active?.Progress == 119, "manual work scoped to one tick and transient");
        Wait(bench, 400, work);
        m = Reload(bench).Machine(1)!;
        check(m.Count(Port.Output, "base:plank") == 16 && m.Count(Port.Input, Wood) == 4 &&
              m.Active == null && bench.Status(1) == "Output full", "multi-output backpressure");
        check(bench.Step(new Configure(1,"base:cut_sticks"))[0] != null, "incompatible switch");
        Wait(bench, 160, new Move(-1, 0));
        check(bench.Step(work)[0] == "Out of reach", "manual range");

        var crate = Fixture("storage_crate", new InventoryEntry(Iron, 63));
        var store = input with { Amount = 63 };
        Commit(crate, store);
        crate = Reload(crate);
        check(crate.Maximum(1, Port.Input, Iron, true) == 63 &&
              crate.Step(store, store with { Amount = 0 }, store with { Amount = long.MaxValue },
                new Remove(Site)).All(e => e != null), "crate safe transfer and removal");
        Commit(crate, store with { Withdraw = true }, new Remove(Site));
        check(crate.Used == 64 && crate.Count(Iron) == 63, "crate conservation");
        foreach (var (fuel, bars, heat) in new[] { (Coal,5,0), ("base:charcoal",3,180) })
        {
            var trial = Fixture("stone_furnace", new(Iron, 10), new(fuel, 1));
            Commit(trial, raw, input with { Amount = 10 }, burn with { Id = fuel }, start);
            Wait(trial, bars * 240 - 1);
            Commit(trial, new Enable(1,false));
            Wait(trial, 40);
            check(trial.Machine(1)!.Count(Port.Output, Bar) == bars && trial.Machine(1)!.Heat == heat,
                $"exact {fuel} yield and paused heat");
        }
        var blocked = Fixture("stone_furnace", new(Iron, 2), new(Coal, 1));
        Commit(blocked, raw, input with { Amount = 2 }, burn);
        var full = blocked.Machine(1)! with { Output = [new(Bar,16)] };
        blocked = Simulation.Restore(blocked.Capture() with { Machines = [full] }, Buildings, Data);
        Commit(blocked, start);
        Wait(blocked, 400);
        check(blocked.Status(1) == "Output full" && blocked.Machine(1)!.Count(Port.Fuel,Coal) == 1 &&
              blocked.Machine(1)!.Count(Port.Input,Iron) == 2, "blocked furnace spends no fuel or inputs");
        var storeFull = Fixture("storage_crate");
        storeFull = Simulation.Restore(storeFull.Capture() with
        {
            Inventory = [new(Iron,1)],
            Machines = [storeFull.Machine(1)! with { Input = [new(Iron,128)] }]
        }, Buildings, Data);
        check(storeFull.Step(store with { Amount = 1 })[0] != null &&
              storeFull.Maximum(1,Port.Input,Iron,true) == 63, "full crate and pack-limited withdrawal");
        var final = Bootstrap(check);
        check(final == Bootstrap((_, _) => { }), "deterministic full route replay");
    }

    // Specification §7. Every item comes from commands against a fresh world.
    static string Bootstrap(Action<bool,string> check)
    {
        var s = Fresh();
        var tiles = (from y in Enumerable.Range(-8,17) from x in Enumerable.Range(-8,17)
                     select new Tile(0,x,y)).ToArray();
        long GroundCount(Deposit d) => tiles.Where(t => s.Baseline(t).Deposit == d).Sum(s.Remaining);
        var reserve = new Tile(0,-8,-5);
        int gathered = 0;
        void Gather(Deposit d, int n)
        {
            while (n-- > 0)
            {
                var t = tiles.First(t => t != reserve && s.SurfaceAt(t).Deposit == d && s.CanMine(t) == null);
                Commit(s, new Mine(t));
                gathered++;
            }
        }
        long Build(string name, int x, int y)
        {
            string id = "base:" + name;
            Tile tile = new(0,x,y);
            Commit(s, new Craft(id), new Place(tile,id));
            return s.At(tile)!.Id;
        }
        void Fuel(long id, string item, int count) => Commit(s, new Transfer(id, Port.Fuel, item, count, false));
        void Run(long id, string name, int batches)
        {
            var r = Data.Processes["base:" + name];
            Commit(s, new Configure(id,r.Id));
            foreach (var input in r.Inputs)
                Commit(s, new Transfer(id, Port.Input, input.Id, input.Amount * batches, false));
            int ticks = r.DurationTicks * batches;
            if (r.Provider == "Manual") Wait(s, ticks, new Work(id));
            else
            {
                Commit(s, new Enable(id,true));
                Wait(s, ticks - 1);
                Commit(s, new Enable(id,false));
            }
            foreach (var output in r.Outputs)
                Commit(s, new Transfer(id, Port.Output, output.Id, output.Amount * batches, true));
        }
        Gather(Deposit.Stone,14);
        Gather(Deposit.Wood,8);
        Gather(Deposit.Iron,16);
        Gather(Deposit.Coal,2);
        var f = Build("stone_furnace",1,-2);
        var b = Build("workbench",-2,-2);
        Build("storage_crate",0,-3);
        Fuel(f,Coal,2);
        Run(f,"smelt_raw_iron",8);
        check(s.Machine(f)!.Heat == 480 && s.Count(Bar) == 8,"raw route");
        Run(b,"form_iron_plate",6);
        Run(b,"form_iron_rod",2);
        Run(b,"form_iron_gear",1);
        var c = Build("manual_crusher",-3,1);
        Gather(Deposit.Iron,2);
        Gather(Deposit.Stone,6);
        Run(c,"crush_iron",2);
        Run(f,"smelt_crushed_iron",2);
        Run(b,"form_iron_plate",2);
        var k = Build("charcoal_kiln",1,1);
        Gather(Deposit.Wood,6);
        Gather(Deposit.Coal,1);
        Fuel(k,Coal,1);
        Run(k,"make_charcoal",3);
        Fuel(f,"base:charcoal",6);
        Gather(Deposit.Iron,18);
        Gather(Deposit.Copper,3);
        foreach (var n in new[]{16,2})
        {
            Run(c,"crush_iron",n);
            Run(f,"smelt_crushed_iron",n);
        }
        Run(c,"crush_copper",3);
        Run(f,"smelt_crushed_copper",3);
        Run(b,"form_iron_plate",16);
        Run(b,"form_iron_rod",2);
        Run(b,"form_iron_gear",3);
        Run(b,"form_copper_plate",2);
        Run(b,"form_copper_rod",1);
        Run(b,"draw_copper_wire",2);
        Gather(Deposit.Wood,4);
        Gather(Deposit.Coal,1);
        check(s.Site(new(new(0,3,-2),"base:mechanical_miner")) != null,"miner needs mineral");
        var miner = Build("mechanical_miner",-8,-5);
        Fuel(miner,Coal,1);
        Commit(s,new Configure(miner,"base:extract_selected_solid",Iron));
        var on = new Enable(miner,true);
        Commit(s,on);
        s = Reload(s);
        check(s.Machine(miner)!.Active!.Deposit == reserve && s.Remaining(reserve) == 4 &&
              s.CanMine(reserve) != null,"row-major reservation survives reload");
        var fork = Reload(s);
        Commit(fork,new Cancel(miner), new Remove(reserve,true));
        check(fork.Remaining(reserve) == 4 && fork.Count(Iron) == 0,"cancel miner without phantom extraction");
        var empty = Reload(s);
        Wait(empty, 719);
        Wait(empty, 300);
        check(empty.Status(miner) == "Deposit depleted" && empty.Machine(miner)!.Heat == 480,
            "exhausted miner burns no more fuel");
        Commit(empty, new Transfer(miner,Port.Output,Iron,4,true),new Remove(reserve,true));
        check(empty.Remaining(reserve) == 0 && empty.Count(Iron) == 4, "removal retains depletion");
        Wait(s,719);
        Commit(s,new Enable(miner,false));
        check(s.Machine(f)!.Heat == 360 && s.Machine(k)!.Heat == 120 && s.Machine(miner)!.Heat == 480,
              "exact furnace, kiln and miner heat ledger");
        check(gathered == 81 && GroundCount(Deposit.Iron) == 8 && GroundCount(Deposit.Copper) == 13 &&
              GroundCount(Deposit.Wood) == 14 && GroundCount(Deposit.Stone) == 12 && GroundCount(Deposit.Coal) == 12,
              "81 manually gathered plus 4 extracted, exact reserves");
        check(s.Used == 9 && s.Count("base:iron_plate") == 4 && s.Count("base:iron_gear") == 1 &&
              s.Count("base:copper_wire") == 4 && s.Capture().Machines.Length == 6 &&
              s.Capture().Machines.All(m => m.Active == null && m.Input.IsEmpty && m.Fuel.IsEmpty &&
                  (m.EntityId == miner ? m.Count(Port.Output,Iron) == 4 : m.Output.IsEmpty)), "final stockpile");
        return Codec.Encode(Reload(s));
    }
}
