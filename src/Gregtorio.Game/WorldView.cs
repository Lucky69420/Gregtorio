using Godot;
using Gregtorio.Core;
using Gregtorio.Content;
using Gregtorio.Persistence;

public partial class WorldView : Node2D
{
    const int Size = 32;
    readonly Camera2D camera = new();
    readonly Label hud = new() { Position = new(18, 12) };
    readonly List<Command> pending = new();
    readonly Dictionary<Chunk, ImageTexture> textures = new();
    static readonly System.Collections.Frozen.FrozenDictionary<string, Building> Buildings = Catalog.LoadBase();
    readonly Building rig = Buildings["base:test_rig"];
    Simulation sim = new(69420, Buildings);
    WorldFile file = null!;
    bool rotated, smoke;
    string message = "Foundation   /   Test rig";
    Tile Cursor => AtPixel(GetGlobalMousePosition());
    static Tile AtPixel(Vector2 p) => new(0, Mathf.FloorToInt(p.X / Size), Mathf.FloorToInt(p.Y / Size));
    static Vector2 Pixel(Tile tile) => new(tile.X * Size, tile.Y * Size);
    Vector2 Center => new Vector2(sim.Player.X, sim.Player.Y) * Size / Simulation.UnitsPerTile;

    public override void _Ready()
    {
        AddChild(camera);
        camera.Position = Center;
        var layer = new CanvasLayer();
        AddChild(layer);
        layer.AddChild(new ColorRect { Color = new("101b24ee"), Size = new(720, 72) });
        layer.AddChild(hud);
        hud.AddThemeColorOverride("font_color", new("ffda91"));
        file = new(ProjectSettings.GlobalizePath("user://foundation.json"), Buildings);
        smoke = OS.GetCmdlineUserArgs().Contains("--smoke");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } mouse)
            Click(mouse.ButtonIndex, AtPixel(GetCanvasTransform().AffineInverse() * mouse.Position));
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        try
        {
            switch (key.Keycode)
            {
                case Key.R: rotated = !rotated; break;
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
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or
                                  System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            message = "File error: " + ex.Message;
            GD.PrintErr(message);
        }
    }

    void Click(MouseButton button, Tile tile)
    {
        switch (button)
        {
            case MouseButton.Left: pending.Add(new Place(tile, rig.Id, rotated)); break;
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
            Click(MouseButton.Left, probe);
        }
        if (x != 0 || y != 0) pending.Add(new Move(x, y));
        var results = sim.Step(pending.ToArray());
        for (int i = 0; i < results.Length; i++)
            if (pending[i] is not Move) message = results[i] ?? (pending[i] is Place ? "Placed" : "Removed");
        pending.Clear();
        camera.Position = Center;
        QueueRedraw();

        if (smoke && sim.Tick >= 4 && (textures.Count > 0 || sim.Tick >= 60))
        {
            bool ok = sim.Player.X == 148 && camera.Position == new Vector2(18.5f, 16)
                      && camera.Zoom.X == 1.25f && sim.At(probe) != null && textures.Count > 0
                      && AtPixel(new(-1, -33)) == new Tile(0, -1, -2) && Engine.PhysicsTicksPerSecond == Simulation.Frequency;
            GD.Print(ok ? "Foundation smoke PASS" : "Foundation smoke FAIL");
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
        string? reason = null;
        foreach (var cell in rig.Cells(cursor, rotated))
        {
            var blocked = sim.Blocked(cell);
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
        var speed = Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) > 1.0 / Simulation.Frequency ? "Slow tick  " : "";
        hud.Text = $"{speed}TERRA   /   {cursor.X}, {cursor.Y}     {reason ?? "Buildable"}     •     {message}\n" +
                   "WASD move    Wheel zoom    R rotate    Left build    Right remove    F5 save    F9 load";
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
        Color[] ore = [Colors.Transparent, new("b8ccdb"), new("eb915e"), new("27303a"), new("a48352")];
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
                var mineral = ore[(int)s.Deposit];
                image.FillRect(new(u + 1, v + 3, 6, 4), mineral.Darkened(.4f));
                image.FillRect(new(u + 2, v + 2, 4, 4), mineral);
                image.FillRect(new(u + 3, v + 1, 2, 2), mineral.Lightened(.35f));
            }
        return ImageTexture.CreateFromImage(image);
    }
}
