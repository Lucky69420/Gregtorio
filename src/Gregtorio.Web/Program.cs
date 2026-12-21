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
    private readonly Building rig = CatalogData["base:test_rig"];
    private readonly WorldFile codec = new("foundation.json", CatalogData);
    private readonly List<Command> pending = new();
    private Simulation world = new(69420, CatalogData);

    [JSInvokable]
    public void Build(int x, int y, bool rotated, bool remove)
    {
        Tile tile = new(0, x, y);
        pending.Add(remove ? new Remove(tile) : new Place(tile, rig.Id, rotated));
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
                    status = results[j] ?? (pending[j] is Remove ? "Removed" : "Placed");
            pending.Clear();
        }
        return new { world.Player.X, world.Player.Y, status };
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
            var s = Terrain.Sample(world.Seed, t);
            var entity = world.At(t);
            data[i] = (byte)((int)s.Ground | (int)s.Deposit << 2 |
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
