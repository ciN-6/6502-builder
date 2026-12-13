// PROTOTYPE, jetable. La scène : envoie des Commands, lit Snapshots et SimEvents, ne simule rien.
using Godot;
using Proto.Core;
using Proto.View;

public partial class Main : Node2D
{
    enum Tool { Wire, Led, Delete }

    Simulator _sim = null!;
    Snapshot? _snapshot;
    long _topologyVersion = -1;
    readonly List<SimEvent> _log = [];
    int _nextCommand = 1, _nextId = 1;
    Tool _tool = Tool.Wire;

    BuildLayer _build = null!;
    StateLayer _state = null!;
    Label _stats = null!, _events = null!, _hint = null!;
    Button _power = null!, _run = null!, _ledMode = null!;
    HSlider _speed = null!;

    // Mesures
    int _snapshotsThisSecond, _snapshotsPerSecond;
    double _secondTimer, _elapsed;

    // Arguments de ligne de commande (après « -- ») pour les captures et mesures automatiques.
    readonly Dictionary<string, string> _args = [];

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            var parts = arg.TrimStart('-').Split('=', 2);
            _args[parts[0]] = parts.Length > 1 ? parts[1] : "";
        }
        TranslationServer.SetLocale(_args.GetValueOrDefault("locale", "en"));

        AddChild(new BoardLayer());
        AddChild(_build = new BuildLayer());
        AddChild(_state = new StateLayer());
        BuildHud();

        _sim = new Simulator(seed: 6502);
        SendInitialBuild();
        if (_args.TryGetValue("speed", out var speed)) _speed.Value = Math.Log10(double.Parse(speed, System.Globalization.CultureInfo.InvariantCulture));
        if (_args.ContainsKey("instant")) _ledMode.ButtonPressed = true;
        if (_args.ContainsKey("short")) ToggleShort();
        if (_args.ContainsKey("collide")) Send(new AddWire(NewId("w"), new Hole(12, Board.RowA), new Hole(20, Board.RowA)));
    }

    int Send(Command command)
    {
        command = command with { Id = _nextCommand++ };
        _sim.Send(command);
        return command.Id;
    }

    string NewId(string prefix) => prefix + _nextId++;

    void SendInitialBuild()
    {
        Send(new SetSpeed(4));
        Send(new PlacePart("osc1", "osc", [new Hole(3, Board.RowF)]));
        Send(new PlacePart("u1", "counter", [new Hole(10, Board.RowF)]));
        void Wire(Hole a, Hole b) => Send(new AddWire(NewId("w"), a, b));
        Wire(new(10, Board.RowA), new(10, Board.TopPlus));        // VCC du compteur
        Wire(new(17, Board.RowJ), new(17, Board.BottomMinus));    // GND du compteur
        Wire(new(10, Board.RowJ), new(10, Board.BottomPlus));     // /MR à 1
        Wire(new(16, Board.RowJ), new(16, Board.BottomPlus));     // CEP à 1
        Wire(new(16, Board.RowA), new(16, Board.TopPlus));        // CET à 1
        Wire(new(17, Board.RowA), new(17, Board.TopPlus));        // /PE à 1
        Wire(new(3, Board.RowA), new(3, Board.TopPlus));          // VCC de l'oscillateur
        Wire(new(4, Board.RowJ), new(4, Board.BottomMinus));      // GND de l'oscillateur
        Wire(new(4, Board.RowA + 1), new(11, Board.RowJ - 1));    // OUT → CP
        for (int col = 12; col <= 15; col++)                      // Q0..Q3 → LED → rail −
            Send(new PlacePart(NewId("led"), "led", [new Hole(col, Board.RowA), new Hole(col, Board.TopMinus)]));
        Send(new SetPower(true));
        Send(new SetRunning(true));
    }

    public override void _Process(double delta)
    {
        while (_sim.TryReadEvent(out var e))
        {
            _log.Add(e);
            if (_log.Count > 10) _log.RemoveAt(0);
            RefreshEvents();
        }

        if (_sim.TryReadSnapshot(out var s))
        {
            _snapshot = s;
            _snapshotsThisSecond++;
            if (s.Topology.Version != _topologyVersion)
            {
                _topologyVersion = s.Topology.Version;
                _build.SetTopology(s.Topology);
            }
            _state.SetSnapshot(s);
            RefreshButtons();
        }
        RefreshStats();
        _sim.RequestSnapshot(); // un instantané par image affichée

        _elapsed += delta;
        _secondTimer += delta;
        if (_secondTimer >= 1)
        {
            _secondTimer -= 1;
            _snapshotsPerSecond = _snapshotsThisSecond;
            _snapshotsThisSecond = 0;
            if (_args.ContainsKey("stats") && _snapshot is { } snap)
                GD.Print($"STATS t={_elapsed:0.0}s fps={Engine.GetFramesPerSecond()} snapshots/s={_snapshotsPerSecond} " +
                         $"target={snap.TargetHz:0} achieved={snap.AchievedHz:0} cycles={snap.Cycle} stateDrawUs={_state.LastDrawMicroseconds:0} " +
                         $"buildRedraws={_build.Redraws}");
        }
        if (_args.TryGetValue("shot", out var path) && _elapsed >= double.Parse(_args.GetValueOrDefault("after", "3"), System.Globalization.CultureInfo.InvariantCulture))
        {
            _args.Remove("shot");
            GetViewport().GetTexture().GetImage().SavePng(path);
            GD.Print($"SHOT {path}");
            GetTree().Quit();
        }
    }

    public override void _ExitTree() => _sim.Dispose();

    // ---------- Saisie : toujours des Commands, jamais d'écriture directe dans le Build ----------

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { Pressed: true } mb) return;
        if (mb.ButtonIndex == MouseButton.Right) { _state.Pending = null; _state.QueueRedraw(); return; }
        if (mb.ButtonIndex != MouseButton.Left || Geo.HoleAt(GetGlobalMousePosition()) is not { } hole) return;

        if (_tool == Tool.Delete)
        {
            var topology = _snapshot?.Topology;
            if (topology?.Wires.FirstOrDefault(w => w.A == hole || w.B == hole) is { } wire) Send(new RemoveWire(wire.Id));
            else if (topology?.Parts.FirstOrDefault(p => p.Pins.Contains(hole)) is { } part) Send(new RemovePart(part.Id));
            return;
        }
        if (_state.Pending is not { } first) { _state.Pending = hole; _state.QueueRedraw(); return; }
        _state.Pending = null;
        _state.QueueRedraw();
        if (_tool == Tool.Wire) Send(new AddWire(NewId("w"), first, hole));
        else Send(new PlacePart(NewId("led"), "led", [first, hole]));
    }

    void ToggleShort()
    {
        if (_snapshot?.Topology.Wires.Any(w => w.Id == "short") == true) Send(new RemoveWire("short"));
        else Send(new AddWire("short", new Hole(28, Board.TopPlus), new Hole(28, Board.TopMinus)));
    }

    // ---------- HUD ----------

    void BuildHud()
    {
        var layer = new CanvasLayer();
        AddChild(layer);
        var panel = new VBoxContainer { Position = new Vector2(830, 14), Size = new Vector2(436, 690) };
        panel.AddThemeConstantOverride("separation", 6);
        layer.AddChild(panel);

        var title = new Label { Text = "ui.title" }; // clé statique : Godot la traduit seul et la retraduit au changement de langue
        title.AddThemeFontSizeOverride("font_size", 18);
        panel.AddChild(title);
        panel.AddChild(_stats = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(436, 0) });
        _stats.AddThemeFontSizeOverride("font_size", 14);

        var row = new HBoxContainer();
        panel.AddChild(row);
        row.AddChild(_power = new Button());
        _power.Pressed += () => Send(new SetPower(!(_snapshot?.Powered ?? false)));
        row.AddChild(_run = new Button());
        _run.Pressed += () => Send(new SetRunning(!(_snapshot?.Running ?? false)));
        var step = new Button { Text = "ui.step" };
        step.Pressed += () => Send(new Step(1));
        row.AddChild(step);

        panel.AddChild(new Label { Text = "ui.speed" });
        panel.AddChild(_speed = new HSlider { MinValue = -1, MaxValue = 6.3, Step = 0.01, Value = Math.Log10(4) });
        _speed.ValueChanged += v => Send(new SetSpeed(Math.Pow(10, v)));

        var tools = new HBoxContainer();
        panel.AddChild(tools);
        var group = new ButtonGroup();
        foreach (var (tool, key) in new[] { (Tool.Wire, "ui.tool.wire"), (Tool.Led, "ui.tool.led"), (Tool.Delete, "ui.tool.delete") })
        {
            var b = new Button { Text = key, ToggleMode = true, ButtonGroup = group, ButtonPressed = tool == _tool };
            b.Pressed += () => { _tool = tool; _state.Pending = null; RefreshHint(); };
            tools.AddChild(b);
        }
        panel.AddChild(_hint = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(436, 0) });

        panel.AddChild(_ledMode = new Button { ToggleMode = true });
        _ledMode.Toggled += on => { _state.InstantLeds = on; _state.QueueRedraw(); RefreshButtons(); };
        var shortButton = new Button { Text = "ui.short" };
        shortButton.Pressed += ToggleShort;
        panel.AddChild(shortButton);
        var lang = new Button { Text = "ui.lang" };
        lang.Pressed += () =>
        {
            TranslationServer.SetLocale(TranslationServer.GetLocale().StartsWith("fr") ? "en" : "fr");
            RefreshButtons(); RefreshEvents(); RefreshHint(); // textes formatés : à refaire à la main
        };
        panel.AddChild(lang);

        panel.AddChild(new Label { Text = "ui.events" });
        panel.AddChild(_events = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(436, 0) });
        _events.AddThemeFontSizeOverride("font_size", 12);
        RefreshButtons(); RefreshHint();
    }

    void RefreshStats()
    {
        if (_snapshot is not { } s) return;
        _stats.Text = string.Join("\n",
            I18n.T("ui.cycles", ("n", s.Cycle.ToString("N0", I18n.Culture))),
            I18n.T("ui.sim_time", ("t", s.SimSeconds.ToString("0.000", I18n.Culture))),
            I18n.T("ui.target", ("hz", I18n.Hz(s.TargetHz))),
            I18n.T("ui.achieved", ("hz", I18n.Hz(s.AchievedHz))),
            I18n.T("ui.rates", ("snaps", _snapshotsPerSecond), ("fps", Engine.GetFramesPerSecond())),
            I18n.T("ui.versions", ("topo", s.Topology.Version), ("seq", s.Seq), ("ack", s.LastCommandId), ("sent", _nextCommand - 1)));
    }

    void RefreshButtons()
    {
        _power.Text = _snapshot?.Powered == true ? "ui.power_on" : "ui.power_off";
        _run.Text = _snapshot?.Running == true ? "ui.pause" : "ui.run";
        _ledMode.Text = _state.InstantLeds ? "ui.led_instant" : "ui.led_duty";
    }

    void RefreshHint() => _hint.Text = I18n.T(_tool switch { Tool.Wire => "ui.hint.wire", Tool.Led => "ui.hint.led", _ => "ui.hint.delete" });

    void RefreshEvents() => _events.Text = string.Join("\n", _log.Select(e =>
        $"[{e.Cycle}] {(e.CommandId > 0 ? $"#{e.CommandId} " : "")}{I18n.Format(e.Message)}"));
}
