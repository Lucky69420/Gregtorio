using Godot;
using Gregtorio.Core;

public partial class FieldHud : CanvasLayer
{
    const string Gold = "ffcc73", Teal = "94e8cf", Steel = "a5bbc4";
    readonly Label location = Text("", Gold, 17);
    readonly Label hint = Text("");
    readonly Label feedback = Text("", Teal);
    readonly Label capacity = Text("", Gold, 17);
    readonly Label requirements = Text("");
    readonly Label craftHint = Text("", Steel, 14);
    readonly Dictionary<string, Label> counts = new();
    readonly VBoxContainer inventory = new();
    PanelContainer pack = null!;
    Button mine = null!, build = null!;

    static Label Text(string text, string color = "eef2ef", int size = 15)
    {
        Label label = new() { Text = text };
        label.AddThemeColorOverride("font_color", new(color));
        label.AddThemeFontSizeOverride("font_size", size);
        return label;
    }

    PanelContainer Panel(Control content, Control.LayoutPreset anchor, Vector2 offset)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new("101b24f7"),
            BorderColor = new("ffb747"),
            BorderWidthTop = 3,
            ContentMarginLeft = 16, ContentMarginRight = 16,
            ContentMarginTop = 12, ContentMarginBottom = 12
        });
        AddChild(panel);
        panel.AddChild(content);
        panel.SetAnchorsAndOffsetsPreset(anchor, Control.LayoutPresetMode.Minsize);
        panel.Position += offset;
        return panel;
    }

    public void Setup(ResourceData resources, string item, Action<Key> activate)
    {
        Button ActionButton(Container row, string caption, Key key)
        {
            Button button = new() { Text = caption, FocusMode = Control.FocusModeEnum.None };
            button.AddThemeFontSizeOverride("font_size", 15);
            button.Pressed += () => activate(key);
            row.AddChild(button);
            return button;
        }

        VBoxContainer survey = new() { CustomMinimumSize = new(380, 0) };
        survey.AddChild(location);
        hint.CustomMinimumSize = new(380, 0);
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        survey.AddChild(hint);
        feedback.CustomMinimumSize = new(380, 0);
        feedback.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        survey.AddChild(feedback);
        Panel(survey, Control.LayoutPreset.TopLeft, new(16, 16));

        inventory.AddChild(capacity);
        inventory.AddChild(new HSeparator());
        foreach (var resource in resources.Items.Values.OrderBy(r => r.Name, StringComparer.Ordinal))
        {
            HBoxContainer row = new();
            var color = new Color(resources.Materials[resource.Material].Color);
            row.AddChild(Text("■ ", color.Lightened(.15f).ToHtml()));
            var name = Text(resource.Name);
            name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(name);
            counts[resource.Id] = Text("0");
            row.AddChild(counts[resource.Id]);
            inventory.AddChild(row);
        }
        inventory.AddChild(new HSeparator());
        inventory.AddChild(Text("HANDCRAFT    /    " + resources.Items[item].Name, Gold));
        inventory.AddChild(requirements);
        craftHint.CustomMinimumSize = new(220, 0);
        craftHint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        inventory.AddChild(craftHint);
        ActionButton(inventory, "C    Craft one", Key.C);
        pack = Panel(inventory, Control.LayoutPreset.TopRight, new(-16, 16));

        VBoxContainer toolbar = new();
        HBoxContainer buttons = new() { Alignment = BoxContainer.AlignmentMode.Center };
        toolbar.AddChild(buttons);
        mine = ActionButton(buttons, "M   Mine", Key.M);
        build = ActionButton(buttons, "B   Build", Key.B);
        ActionButton(buttons, "R   Rotate", Key.R);
        ActionButton(buttons, "I   Inventory", Key.I);
        ActionButton(buttons, "F5   Save", Key.F5);
        ActionButton(buttons, "F9   Load", Key.F9);
        var help = Text("WASD move    •    Wheel zoom    •    Left use tool    •    Shift + left return in mine mode    •    Right dismantle", Steel, 14);
        help.HorizontalAlignment = HorizontalAlignment.Center;
        toolbar.AddChild(help);
        Panel(toolbar, Control.LayoutPreset.CenterBottom, new(0, -16));
    }

    public void TogglePack() => pack.Visible = !pack.Visible;

    public void Refresh(Simulation sim, ResourceData resources, string item, bool building)
    {
        capacity.Text = $"PACK     {sim.Used} / {resources.Capacity}";
        foreach (var (id, label) in counts)
            label.Text = sim.Count(id).ToString();
        requirements.Text = string.Join("\n", resources.Recipes[item].Select(i =>
            $"  {sim.Count(i.Id)} / {i.Amount}    {resources.Items[i.Id].Name}"));
        craftHint.Text = sim.CanCraft(item) ?? "Ready to craft";
        mine.AddThemeColorOverride("font_color", new(building ? Steel : Gold));
        build.AddThemeColorOverride("font_color", new(building ? Gold : Steel));
    }

    public void ShowTarget(Tile cursor, bool building, string target, string message)
    {
        var speed = Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) > 1.0 / Simulation.Frequency
            ? "   •   Slow tick" : "";
        location.Text = $"TERRA     {cursor.X}, {cursor.Y}    /    {(building ? "BUILD" : "MINE")}{speed}";
        hint.Text = target;
        feedback.Text = message;
    }
}
