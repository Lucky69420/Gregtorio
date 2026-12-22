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

    public void Setup(ResourceData resources, string item, Action<Key> activate, Action<string> choose, Action<Command> send)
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
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var scroll = new ScrollContainer { CustomMinimumSize = new(230, 200) };
        scroll.AddChild(list);
        inventory.AddChild(scroll);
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
            list.AddChild(row);
        }
        inventory.AddChild(new HSeparator());
        inventory.AddChild(Text("CRAFT / BUILD", Gold));
        var choices = Industry.Buildings(resources);
        var menu = new OptionButton();
        foreach (var option in choices) menu.AddItem(option.Label);
        menu.ItemSelected += index => choose(choices[index].Key);
        inventory.AddChild(menu);
        SetupMachine(send);
        Submit = send;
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
        ActionButton(buttons, "E   Inspect", Key.E);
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
        {
            label.Text = sim.Count(id).ToString();
            label.GetParent<Control>().Visible = sim.Count(id) > 0;
        }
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
    readonly OptionButton process = new();
    readonly Button hold = new() { Text = "Hold to work" };
    readonly Button enable = new(), cancel = new() { Text = "Cancel batch" };
    readonly Button vent = new() { Text = "Vent and remove…" };
    readonly Label summary = Text("", Teal, 14), contents = Text("", Steel, 14);
    readonly VBoxContainer moves = new();
    readonly ProgressBar progress = new();
    readonly ConfirmationDialog confirm = new() { DialogText = "Remove the empty machine and discard remaining heat?" };
    PanelContainer machinePanel = null!;
    PanelData? panel;
    long selected;
    Tile anchor;
    string options = "", actions = "";
    public bool Working { get; private set; }
    public void Release() => Working = false;

    void SetupMachine(Action<Command> send)
    {
        var column = new VBoxContainer { CustomMinimumSize = new(348, 0) };
        var scroll = new ScrollContainer { CustomMinimumSize = new(380, 425) };
        scroll.AddChild(column);
        machinePanel = Panel(scroll, Control.LayoutPreset.TopLeft, new(16, 158));
        machinePanel.Hide();
        foreach (var label in new[] {summary, contents})
        {
            label.CustomMinimumSize = new(340, 0);
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        column.AddChild(summary);
        column.AddChild(process);
        column.AddChild(progress);
        var controls = new HBoxContainer();
        column.AddChild(controls);
        foreach (var b in new[] {hold, enable, cancel}) controls.AddChild(b);
        column.AddChild(contents);
        column.AddChild(moves);
        column.AddChild(vent);
        AddChild(confirm);
        process.ItemSelected += i => { if (i > 0 && panel != null) send(Industry.Select(selected, panel.Recipes[i-1].Key)); };
        enable.Pressed += () => send(new Enable(selected, !panel!.Enabled));
        cancel.Pressed += () => send(new Cancel(selected));
        hold.ButtonDown += () => Working = true;
        hold.ButtonUp += Release;
        vent.Pressed += () => confirm.PopupCentered();
        confirm.Confirmed += () => send(new Remove(anchor, true));
    }

    public void ShowMachine(long id, Tile tile, PanelData? data, long used, long limit)
    {
        if (id != selected || data == null)
        {
            Release();
            options = actions = "";
        }
        panel = data;
        selected = id;
        anchor = tile;
        machinePanel.Visible = data != null;
        if (data == null) return;
        summary.Text = $"{data.Title}   •   Pack {used}/{limit}\n{data.State}   {data.Progress}/{data.Duration} ticks\n{data.Details}";
        string key = string.Join(",", data.Recipes.Select(r => r.Label));
        if (options != key)
        {
            process.Clear();
            process.AddItem("Select recipe");
            process.SetItemDisabled(0, true);
            foreach (var r in data.Recipes) process.AddItem(r.Label);
            options = key;
        }
        process.Visible = data.Recipes.Length > 0;
        if (process.Visible) process.Select(Array.FindIndex(data.Recipes, r => r.Key == data.Selected) + 1);
        process.Disabled = data.Active;
        process.TooltipText = data.Active ? "Finish or cancel before switching" : "";
        hold.Visible = data.Manual && data.Duration > 0;
        enable.Visible = data.Fuel && data.Duration > 0;
        enable.Text = data.Enabled ? "Pause" : "Enable";
        cancel.Visible = data.Active;
        vent.Visible = data.Heat > 0;
        progress.Visible = data.Duration > 0;
        progress.MaxValue = Math.Max(1, data.Duration);
        progress.Value = data.Progress;
        contents.Text = data.Buffers + "\nClick one · Shift-click maximum";
        string current = string.Join(",", data.Transfers.Select(t => t.Key + t.Max));
        if (actions == current && (current != "" || moves.GetChildCount() == 0)) return;
        actions = current;
        foreach (var child in moves.GetChildren()) { moves.RemoveChild(child); child.QueueFree(); }
        foreach (var t in data.Transfers)
        {
            var button = new Button { Text = $"{t.Label} (max {t.Max})" };
            button.AddThemeFontSizeOverride("font_size", 14);
            button.Pressed += () => Submit!(t.Request with { Amount = Input.IsKeyPressed(Key.Shift) ? t.Max : 1 });
            moves.AddChild(button);
        }
    }

    Action<Command>? Submit;
}
