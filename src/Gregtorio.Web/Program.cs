using Gregtorio.Content;
using Gregtorio.Core;
using Gregtorio.Persistence;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;

var host = WebAssemblyHostBuilder.CreateDefault(args).Build();
await host.Services.GetRequiredService<IJSRuntime>().InvokeVoidAsync("startGame",
    DotNetObjectReference.Create(new Game()), Simulation.Frequency, Simulation.UnitsPerTile);
await host.RunAsync();

public sealed class Game
{
    private static readonly System.Collections.Frozen.FrozenDictionary<string, Building> CatalogData = Catalog.LoadBase();
    private static readonly ResourceData Resources = Catalog.LoadResources();
    private readonly Building rig = CatalogData["base:test_rig"];
    private readonly WorldFile codec = new("foundation.json", CatalogData, Resources);
    private readonly List<Command> pending = new();
    private Simulation world = new(69420, CatalogData, Resources);

    [JSInvokable]
    public void Act(int x, int y, bool rotated, string action)
    {
        Tile tile = new(0, x, y);
        pending.Add(action switch
        {
            "remove" => new Remove(tile),
            "mine" => new Mine(tile),
            "return" => new ReturnResource(tile),
            "craft" => new Craft(rig.Id),
            "build" => new Place(tile, rig.Id, rotated),
            _ => throw new ArgumentException("Unknown action")
        });
    }

    [JSInvokable]
    public object Advance(int ticks, int dx, int dy)
    {
        string? status = null;
        for (int i = 0; i < ticks; i++)
        {
            if (dx != 0 || dy != 0) pending.Add(new Move(dx, dy));
            var results = world.Step(pending.ToArray());
            for (int j = 0; j < results.Length; j++)
                if (pending[j] is not Move)
                    status = results[j] ?? (pending[j] switch
                    {
                        Remove => "Removed · Rig returned",
                        Craft => "Crafted · Select Build to place",
                        Mine m => "+1 " + NameAt(m.Target),
                        ReturnResource r => "Returned · " + NameAt(r.Target),
                        _ => "Placed"
                    });
            pending.Clear();
        }
        return new { world.Player.X, world.Player.Y, status };
    }

    private string? NameAt(Tile t) =>
        Resources.Sources.TryGetValue(Terrain.Sample(world.Seed, t).Deposit, out var source)
            ? Resources.Items[source.Id].Name : null;

    [JSInvokable]
    public object Inventory() => new
    {
        Resources.Capacity, world.Used,
        craftError = world.CanCraft(rig.Id),
        items = Resources.Items.Values.OrderBy(r => r.Id, StringComparer.Ordinal).Select(r => new
        {
            r.Id, r.Name, count = world.Count(r.Id),
            cost = Resources.Recipes[rig.Id].Where(i => i.Id == r.Id).Sum(i => i.Amount)
        }).ToArray()
    };

    [JSInvokable]
    public object Inspect(int x, int y)
    {
        var t = new Tile(0, x, y);
        return new { water = world.SurfaceAt(t).Ground == Ground.Water, name = NameAt(t), remaining = world.Remaining(t), reason = world.CanMine(t) };
    }

    [JSInvokable]
    public object Preview(int x, int y, bool rotated) =>
        rig.Cells(new(0, x, y), rotated).Select(t => new { t.X, t.Y, reason = world.Blocked(t) }).ToArray();

    // Packed visible tiles only. Low bits hold ground, then deposit and occupancy.
    [JSInvokable]
    public byte[] Region(int left, int top, int width, int height)
    {
        byte[] data = new byte[width * height];
        for (int i = 0; i < data.Length; i++)
        {
            Tile t = new(0, left + i % width, top + i / width);
            var s = world.SurfaceAt(t);
            var entity = world.At(t);
            data[i] = (byte)((int)s.Ground | (int)s.Deposit << 2 |
                (s.Deposit == Deposit.None && Terrain.Sample(world.Seed, t).Deposit != Deposit.None ? 32 : 0) |
                (entity == null ? 0 : entity.Placement.Anchor == t ? 128 : 64));
        }
        return data;
    }

    [JSInvokable] public string Save() => codec.Encode(world);
    [JSInvokable] public void Validate(string json) => codec.Decode(json);
    [JSInvokable]
    public void Load(string json)
    {
        world = codec.Decode(json);
        pending.Clear();
    }
}
