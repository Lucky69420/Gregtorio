using Godot;
using Gregtorio.Core;
using Gregtorio.Content;
using Gregtorio.Persistence;

public partial class WorldView : Node2D
{
    const int Size = 32;
    readonly Camera2D camera = new();
    readonly FieldHud hud = new();
    readonly List<Command> pending = new();
    readonly Dictionary<Chunk, ImageTexture> textures = new();
    static readonly System.Collections.Frozen.FrozenDictionary<string, Building> Buildings = Catalog.LoadBase();
    static readonly ResourceData Resources = Catalog.LoadResources();
    static readonly Dictionary<Deposit, Color> Minerals = Resources.Sources.ToDictionary(
        pair => pair.Key, pair => new Color(Resources.Materials[Resources.Items[pair.Value.Id].Material].Color));
    readonly Building rig = Buildings["base:test_rig"];
    Simulation sim = new(69420, Buildings, Resources);
    WorldFile file = null!;
    bool rotated, smoke, building;
    string message = "Mine deposits to craft your first rig.";
    Tile Cursor => AtPixel(GetGlobalMousePosition());
    static Tile AtPixel(Vector2 p) => new(0, Mathf.FloorToInt(p.X / Size), Mathf.FloorToInt(p.Y / Size));
    static Vector2 Pixel(Tile tile) => new(tile.X * Size, tile.Y * Size);
    Vector2 Center => new Vector2(sim.Player.X, sim.Player.Y) * Size / Simulation.UnitsPerTile;

    public override void _Ready()
    {
        AddChild(camera);
        camera.Position = Center;
        AddChild(hud);
        hud.Setup(Resources, rig.Id, Activate);
        hud.Refresh(sim, Resources, rig.Id, building);
        file = new(ProjectSettings.GlobalizePath("user://foundation.json"), Buildings, Resources);
        smoke = OS.GetCmdlineUserArgs().Contains("--smoke");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } mouse)
            Click(mouse.ButtonIndex, AtPixel(GetCanvasTransform().AffineInverse() * mouse.Position), mouse.ShiftPressed);
        if (e is InputEventKey { Pressed: true, Echo: false } key) Activate(key.Keycode);
    }

    void Activate(Key key)
    {
        try
        {
            switch (key)
            {
                case Key.M: building = false; break;
                case Key.B: building = true; break;
                case Key.C: pending.Add(new Craft(rig.Id)); break;
                case Key.I: hud.TogglePack(); break;
                case Key.R:
                    building = true;
                    rotated = !rotated;
                    break;
                case Key.F5:
                    file.Save(sim);
                    message = $"Saved tick {sim.Tick}";
                    break;
                case Key.F9:
                    sim = file.Load();
                    pending.Clear();
                    textures.Clear();
                    message = $"Loaded tick {sim.Tick}";
                    break;
                default: return;
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or
                                  System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            message = "File error: " + ex.Message;
            GD.PrintErr(message);
        }
        hud.Refresh(sim, Resources, rig.Id, building);
    }

    void Click(MouseButton button, Tile tile, bool returning = false)
    {
        switch (button)
        {
            case MouseButton.Left:
                pending.Add(building ? new Place(tile, rig.Id, rotated)
                    : returning ? new ReturnResource(tile) : new Mine(tile));
                break;
            case MouseButton.Right: pending.Add(new Remove(tile)); break;
            case MouseButton.WheelUp:
            case MouseButton.WheelDown:
                float step = button == MouseButton.WheelUp ? .25f : -.25f;
                camera.Zoom = Vector2.One * Mathf.Clamp(camera.Zoom.X + step, .5f, 3f);
                break;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        int Axis(Key plus, Key minus) => (Input.IsPhysicalKeyPressed(plus) ? 1 : 0)
                                      - (Input.IsPhysicalKeyPressed(minus) ? 1 : 0);
        int x = Axis(Key.D, Key.A), y = Axis(Key.S, Key.W);
        var probe = new Tile(0, -3, -3);
        if (smoke && sim.Tick == 0)
        {
            x = 1;
            Click(MouseButton.WheelUp, probe);
            Click(MouseButton.Left, new(0, -5, -3));
            Click(MouseButton.Left, new(0, -5, -3));
            Click(MouseButton.Left, new(0, 3, 3));
            Click(MouseButton.Left, new(0, 3, 3));
            var wood = new Tile(0, 0, 6);
            for (int i = 0; i < 4; i++) Click(MouseButton.Left, wood);
            for (int i = 0; i < 3; i++) Click(MouseButton.Left, wood, returning: true);
            Activate(Key.C);
            Activate(Key.B);
            Click(MouseButton.Left, probe);
        }
        if (x != 0 || y != 0) pending.Add(new Move(x, y));
        var results = sim.Step(pending.ToArray());
        for (int i = 0; i < results.Length; i++)
        {
            if (pending[i] is Move) continue;
            if (results[i] is string reason) message = reason;
            else if (pending[i] is Mine mine)
            {
                var deposit = Terrain.Sample(sim.Seed, mine.Target).Deposit;
                var source = Resources.Sources[deposit];
                message = $"+1 {Resources.Items[source.Id].Name}";
                if (sim.Remaining(mine.Target) == 0)
                {
                    message += "   •   Tile depleted";
                    textures.Remove(mine.Target.Chunk);
                }
            }
            else if (pending[i] is ReturnResource returned)
            {
                var deposit = Terrain.Sample(sim.Seed, returned.Target).Deposit;
                message = $"Returned 1 {Resources.Items[Resources.Sources[deposit].Id].Name} to deposit";
                textures.Remove(returned.Target.Chunk);
            }
            else message = pending[i] switch
            {
                Craft => "Rig crafted   •   B to build",
                Place => "Rig placed",
                Remove => "Rig returned to pack",
                _ => "Done"
            };
            hud.Refresh(sim, Resources, rig.Id, building);
        }
        pending.Clear();
        camera.Position = Center;
        QueueRedraw();

        if (smoke && sim.Tick >= 4 && (textures.Count > 0 || sim.Tick >= 60))
        {
            bool ok = sim.Used == 0 && sim.Remaining(new(0, 0, 6)) == 3 && sim.Player.X == 148 && camera.Position == new Vector2(18.5f, 16)
                      && camera.Zoom.X == 1.25f && sim.At(probe) != null && textures.Count > 0
                      && AtPixel(new(-1, -33)) == new Tile(0, -1, -2) && Engine.PhysicsTicksPerSecond == Simulation.Frequency;
            GD.Print(ok ? "Resources smoke PASS" : "Resources smoke FAIL");
            GetTree().Quit(ok ? 0 : 1);
        }
    }

    public override void _Draw()
    {
        Vector2 half = GetViewportRect().Size / camera.Zoom / 2;
        Tile lo = AtPixel(Center - half), hi = AtPixel(Center + half);
        if (textures.Count > 64) textures.Clear();
        for (int y = lo.Chunk.Y; y <= hi.Chunk.Y; y++)
            for (int x = lo.Chunk.X; x <= hi.Chunk.X; x++)
            {
                var chunk = new Chunk(0, x, y);
                if (!textures.TryGetValue(chunk, out var texture))
                    textures[chunk] = texture = Paint(chunk);
                DrawTextureRect(texture, new Rect2(new Vector2(x, y) * 1024, Vector2.One * 1024), false);
            }

        for (int y = lo.Y; y <= hi.Y; y++)
            for (int x = lo.X; x <= hi.X; x++)
            {
                var tile = new Tile(0, x, y);
                if (sim.At(tile) is Entity entity) DrawPanel(Pixel(tile), entity.Placement.Anchor == tile);
            }

        Vector2 p = Center.Round();
        Box(p, -10, 5, 21, 6, "223239");
        Box(p, -8, -6, 16, 14, "273744");
        Box(p, -6, -5, 12, 10, "e67b38");
        Box(p, -8, -11, 16, 10, "ffd474");
        Box(p, -10, -6, 20, 3, "ed9635");
        Box(p, -5, -3, 10, 5, "173343");
        Box(p, -3, -3, 6, 2, "8de5e7");

        var cursor = Cursor;
        if (!building)
        {
            var surface = Terrain.Sample(sim.Seed, cursor);
            bool returning = Input.IsKeyPressed(Key.Shift);
            string? problem = returning ? sim.CanReturn(cursor) : sim.CanMine(cursor);
            string info = surface.Ground.ToString();
            if (Resources.Sources.TryGetValue(surface.Deposit, out var source))
            {
                info = $"{Resources.Items[source.Id].Name}    •    {sim.Remaining(cursor)} left";
                if (problem != null) info += $"    •    {problem}";
                else if (returning) info += "    •    Return one";
            }
            if (sim.At(cursor) != null) info = "Rig    •    Right click to recover";
            var target = new Rect2(Pixel(cursor), Vector2.One * Size);
            if (problem == null) DrawRect(target, new Color("79ffca42"));
            DrawRect(target, Colors.White, false, 2);
            hud.ShowTarget(cursor, building, info, message);
            return;
        }

        string? unavailable = sim.Count(rig.Id) == 0 ? "Craft a rig first" : null;
        string? reason = unavailable;
        foreach (var cell in rig.Cells(cursor, rotated))
        {
            var blocked = sim.Blocked(cell) ?? unavailable;
            reason ??= blocked;
            var rect = new Rect2(Pixel(cell), Vector2.One * Size);
            DrawRect(rect, new Color(blocked == null ? "79ffca42" : "ff654455"));
            DrawRect(rect, Colors.White, false, 2);
            if (blocked != null)
            {
                DrawLine(rect.Position, rect.End, Colors.White, 2);
                DrawLine(rect.Position + new Vector2(32, 0), rect.End - new Vector2(32, 0), Colors.White, 2);
            }
        }
        hud.ShowTarget(cursor, building, reason ?? "Buildable", message);
    }

    void Box(Vector2 p, int x, int y, int w, int h, string color) =>
        DrawRect(new Rect2(p + new Vector2(x, y), new Vector2(w, h)), new Color(color));

    void DrawPanel(Vector2 p, bool anchor)
    {
        Box(p, 0, 0, 32, 32, "192531");
        Box(p, 2, 2, 28, 26, "516877");
        Box(p, 2, 2, 28, 2, "98abb2");
        Box(p, 6, 7, 20, 16, "253847");
        for (int i = 0; i < 4; i++) Box(p, 8, 9 + i * 4, 16, 2, anchor ? "ffc056" : "748d95");
    }

    ImageTexture Paint(Chunk chunk)
    {
        using var image = Image.CreateEmpty(256, 256, false, Image.Format.Rgba8);
        Color[] land = [new("59755a"), new("886d53"), new("656967"), new("31667a")];
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                var tile = new Tile(chunk.Planet, chunk.X * 32 + x, chunk.Y * 32 + y);
                var s = Terrain.Sample(sim.Seed, tile);
                int pattern = (tile.X * 73 ^ tile.Y * 131) & 31;
                var c = land[(int)s.Ground].Lightened(pattern * .0015f);
                int u = x * 8, v = y * 8;
                image.FillRect(new(u, v, 8, 8), c.Darkened(.09f));
                image.FillRect(new(u, v, 7, 7), c);
                image.FillRect(new(u + pattern % 5, v + pattern % 7, 2, 1), c.Lightened(.11f));
                image.SetPixel(u + 1, v + pattern % 6, c.Darkened(.17f));
                if (s.Deposit == Deposit.None) continue;
                var mineral = Minerals[s.Deposit];
                if (sim.Remaining(tile) == 0)
                {
                    // A hollow marker keeps exhausted deposits discoverable for returns.
                    image.FillRect(new(u + 1, v + 1, 6, 6), mineral);
                    image.FillRect(new(u + 2, v + 2, 4, 4), c.Darkened(.35f));
                    continue;
                }
                if (s.Deposit == Deposit.Wood)
                {
                    image.FillRect(new(u + 1, v + 2, 6, 5), mineral.Darkened(.4f));
                    image.FillRect(new(u + 1, v + 1, 6, 2), mineral);
                    image.FillRect(new(u + 1, v + 4, 6, 2), mineral);
                    image.FillRect(new(u + 1, v + 1, 2, 2), mineral.Lightened(.4f));
                    image.FillRect(new(u + 1, v + 4, 2, 2), mineral.Lightened(.4f));
                    continue;
                }
                if (s.Deposit == Deposit.Stone)
                {
                    image.FillRect(new(u + 1, v + 3, 6, 4), mineral.Darkened(.4f));
                    image.FillRect(new(u + 1, v + 2, 3, 4), mineral);
                    image.FillRect(new(u + 5, v + 4, 2, 2), mineral.Lightened(.2f));
                    continue;
                }
                image.FillRect(new(u + 1, v + 3, 6, 4), mineral.Darkened(.4f));
                image.FillRect(new(u + 2, v + 2, 4, 4), mineral);
                image.FillRect(new(u + 3, v + 1, 2, 2), mineral.Lightened(.35f));
            }
        return ImageTexture.CreateFromImage(image);
    }
}
