// PROTOTYPE, jetable. La vue : envoie des Commands, lit Snapshots et SimEvents, ne simule rien.
using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using AvaloniaEdit.Document;
using AvaloniaEdit.Highlighting;
using AvaloniaEdit.Highlighting.Xshd;
using Proto.Core;

namespace AvaloniaVue;

public sealed record OrderRow(string Product, string Customer, string Status, IBrush StatusBrush, string Reward, string Due);

public partial class MainView : UserControl
{
    enum Tool { Wire, Led, Delete }

    readonly bool _threaded;
    Simulator _sim = null!;
    TopLevel? _top;
    bool _attached;
    Snapshot? _snapshot;
    long _topologyVersion = -1;
    readonly List<SimEvent> _log = [];
    readonly ObservableCollection<string> _eventLines = [];
    readonly List<string> _consoleLines = [];
    readonly HashSet<string> _shortNets = [];
    int _nextCommand = 1, _nextId = 1;
    Tool _tool = Tool.Wire;
    int _lastCount = -1;

    public readonly BoardLayer Board = new();
    public readonly BuildLayer Build = new();
    public readonly StateLayer State = new();
    public readonly SmokeLayer Smoke = new();
    readonly List<Rect> _smokers = [];

    Matrix _view = Matrix.Identity;
    Point? _panStart; Matrix _panMatrix; bool _panMoved;

    // Mesures
    double _lastFrame = -1, _secondTimer, _elapsed, _frameMs;
    int _framesThisSecond, _framesPerSecond, _snapshotsThisSecond, _snapshotsPerSecond;

    public MainView() : this(threaded: true) { }

    public MainView(bool threaded)
    {
        _threaded = threaded;
        InitializeComponent();
        World.Children.AddRange([Board, Build, State, Smoke]);
        World.Width = Geo.WorldSize.Width; World.Height = Geo.WorldSize.Height;
        Events.ItemsSource = _eventLines;
        WireBench();
        WireEditor();
        Tr.I.LanguageChanged += () => { RefreshButtons(); RefreshEvents(); RefreshHint(); RefreshOrders(); };
        RefreshHint(); RefreshOrders();
    }

    /// Le dernier instantané lu (pour les tests).
    public Snapshot? LastSnapshot => _snapshot;
    public int ConsoleLineCount => _consoleLines.Count;
    public IReadOnlyList<string> ConsoleLines => _consoleLines;

    // ---------- Cycle de vie : un instantané demandé par image, au rythme de l'affichage ----------

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _top = TopLevel.GetTopLevel(this);
        _sim = new Simulator(seed: 6502, threaded: _threaded);
        _attached = true;
        SendInitialBuild();
        var o = App.Options;
        if (o.Has("speed")) Speed.Value = Math.Log10(o.Number("speed", 4));
        if (o.Has("instant")) LedMode.IsChecked = true;
        if (o.Has("short")) ToggleShort();
        if (o.Has("collide")) Send(new AddWire(NewId("w"), new Hole(12, Proto.Core.Board.RowA), new Hole(20, Proto.Core.Board.RowA)));
        if (o.Has("tab")) Tabs.SelectedIndex = (int)o.Number("tab", 0);
        if (o.Has("zoom")) Dispatcher.UIThread.Post(() => ZoomAt(Viewport.Bounds.Center, o.Number("zoom", 1)), DispatcherPriority.Background);
        if (o.Has("bench")) Dispatcher.UIThread.Post(() =>
        {
            for (int i = 0; i < 3; i++) Console.WriteLine($"BENCH {(_threaded ? "desktop" : "browser")} {Benchmark(2):0} cycles/s");
        }, DispatcherPriority.Background);
        _top?.RequestAnimationFrame(OnFrame);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        _sim.Dispose();
        base.OnDetachedFromVisualTree(e);
    }

    void OnFrame(TimeSpan time)
    {
        if (!_attached) return;
        var watch = Stopwatch.StartNew();
        double now = time.TotalSeconds, dt = _lastFrame < 0 ? 0 : Math.Min(0.1, now - _lastFrame);
        _lastFrame = now;

        while (_sim.TryReadEvent(out var ev)) HandleEvent(ev);
        if (_sim.TryReadSnapshot(out var s))
        {
            _snapshot = s;
            _snapshotsThisSecond++;
            if (s.Topology.Version != _topologyVersion)
            {
                _topologyVersion = s.Topology.Version;
                Build.SetTopology(s.Topology);
                RefreshHotParts();
            }
            State.SetSnapshot(s);
            ConsoleCounter(s);
            RefreshButtons();
        }
        State.Time = now;
        if (State.HotParts.Count > 0) State.InvalidateVisual();
        if (_smokers.Count > 0 || Smoke.Count > 0) Smoke.Update(dt, _smokers);
        RefreshStats();

        _sim.RequestSnapshot();
        if (!_threaded) _sim.Pump(0.008); // navigateur sans threads : la simulation partage l'image

        _frameMs = watch.Elapsed.TotalMilliseconds;
        _framesThisSecond++;
        _elapsed += dt;
        _secondTimer += dt;
        if (_secondTimer >= 1)
        {
            _secondTimer -= 1;
            _framesPerSecond = _framesThisSecond; _framesThisSecond = 0;
            _snapshotsPerSecond = _snapshotsThisSecond; _snapshotsThisSecond = 0;
            if (App.Options.Has("stats") && _snapshot is { } snap)
                Console.WriteLine($"STATS t={_elapsed:0.0}s fps={_framesPerSecond} snapshots/s={_snapshotsPerSecond} target={snap.TargetHz:0} " +
                                  $"achieved={snap.AchievedHz:0} cycles={snap.Cycle} frameMs={_frameMs:0.00} stateRenderUs={State.LastRenderMicroseconds:0} " +
                                  $"buildRenders={Build.Renders} boardRenders={Board.Renders} smoke={Smoke.Count}");
        }
        if (App.Options.Has("shot") && _elapsed >= App.Options.Number("after", 3)) SaveShot();
        _top?.RequestAnimationFrame(OnFrame);
    }

    void SaveShot()
    {
        string path = App.Options.Get("shot", "shot.png");
        App.Options.Remove("shot");
        var root = (Visual?)_top ?? this;
        var size = new PixelSize((int)root.Bounds.Width, (int)root.Bounds.Height);
        using var bitmap = new RenderTargetBitmap(size, new Vector(96, 96));
        bitmap.Render(root);
        #pragma warning disable CS0618 // prototype
        bitmap.Save(path);
#pragma warning restore CS0618
        Console.WriteLine($"SHOT {path}");
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) desktop.Shutdown();
    }

    // ---------- Commandes ----------

    public int Send(Command command)
    {
        command = command with { Id = _nextCommand++ };
        _sim.Send(command);
        return command.Id;
    }

    string NewId(string prefix) => prefix + _nextId++;

    void SendInitialBuild() { foreach (var c in InitialBuild()) Send(c); }

    /// Le circuit du prototype Godot : oscillateur → 74HC161 → 4 LED.
    public static List<Command> InitialBuild()
    {
        const int A = Proto.Core.Board.RowA, J = Proto.Core.Board.RowJ, F = Proto.Core.Board.RowF;
        const int TopPlus = Proto.Core.Board.TopPlus, TopMinus = Proto.Core.Board.TopMinus;
        const int BottomPlus = Proto.Core.Board.BottomPlus, BottomMinus = Proto.Core.Board.BottomMinus;
        var list = new List<Command> { new SetSpeed(4), new PlacePart("osc1", "osc", [new Hole(3, F)]), new PlacePart("u1", "counter", [new Hole(10, F)]) };
        int id = 0;
        void Wire(Hole a, Hole b) => list.Add(new AddWire("w" + ++id, a, b));
        Wire(new(10, A), new(10, TopPlus));          // VCC du compteur
        Wire(new(17, J), new(17, BottomMinus));      // GND du compteur
        Wire(new(10, J), new(10, BottomPlus));       // /MR à 1
        Wire(new(16, J), new(16, BottomPlus));       // CEP à 1
        Wire(new(16, A), new(16, TopPlus));          // CET à 1
        Wire(new(17, A), new(17, TopPlus));          // /PE à 1
        Wire(new(3, A), new(3, TopPlus));            // VCC de l'oscillateur
        Wire(new(4, J), new(4, BottomMinus));        // GND de l'oscillateur
        Wire(new(4, A + 1), new(11, J - 1));         // OUT → CP
        for (int col = 12; col <= 15; col++)         // Q0..Q3 → LED → rail −
            list.Add(new PlacePart("led" + col, "led", [new Hole(col, A), new Hole(col, TopMinus)]));
        list.Add(new SetPower(true));
        list.Add(new SetRunning(true));
        return list;
    }

    /// Débit brut de la simulation, sans affichage : cycles simulés par seconde de temps réel, sur le thread de l'appelant.
    public static double Benchmark(double seconds)
    {
        using var sim = new Simulator(seed: 6502, threaded: false);
        int n = 1;
        foreach (var c in InitialBuild()) sim.Send(c with { Id = n++ });
        sim.Send(new SetSpeed(8_000_000) { Id = n++ }); // au-delà de ce qu'elle peut tenir : on mesure le plafond
        sim.Pump(0.05); // compilation et premier passage
        sim.RequestSnapshot(); sim.Pump(0); sim.TryReadSnapshot(out var start);
        long startCycle = start.Cycle;
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed.TotalSeconds < seconds) sim.Pump(0.1);
        sim.RequestSnapshot(); sim.Pump(0); sim.TryReadSnapshot(out var end);
        return (end.Cycle - startCycle) / watch.Elapsed.TotalSeconds;
    }

    void ToggleShort()
    {
        if (_snapshot?.Topology.Wires.Any(w => w.Id == "short") == true) Send(new RemoveWire("short"));
        else Send(new AddWire("short", new Hole(28, Proto.Core.Board.TopPlus), new Hole(28, Proto.Core.Board.TopMinus)));
    }

    // ---------- Événements : journal, Console, fumée ----------

    void HandleEvent(SimEvent e)
    {
        _log.Add(e);
        if (_log.Count > 12) _log.RemoveAt(0);
        RefreshEvents();
        WriteConsole(EventLine(e));
        string? net = e.Message.Args.FirstOrDefault(a => a.Name == "net").Text;
        if (e.Message.Key == "net.short" && net is not null) _shortNets.Add(net);
        if (e.Message.Key == "net.short_cleared" && net is not null) _shortNets.Remove(net);
        RefreshHotParts();
    }

    /// Une Part dont une broche touche un Net en court-circuit rougit et fume (la vraie partie viendra du modèle thermique).
    void RefreshHotParts()
    {
        State.HotParts.Clear();
        _smokers.Clear();
        if (_snapshot?.Topology is not { } topology || _shortNets.Count == 0) return;
        for (int i = 0; i < topology.Parts.Length; i++)
        {
            var part = topology.Parts[i];
            if (part.Def.Footprint != Footprint.Dip) continue;
            if (part.PinNets.Any(n => _shortNets.Contains(topology.NetName[n])))
            {
                State.HotParts.Add(i);
                _smokers.Add(BuildLayer.DipBody(part));
            }
        }
    }

    string EventLine(SimEvent e) => $"[{e.Cycle}] {(e.CommandId > 0 ? $"#{e.CommandId} " : "")}{Tr.I.Format(e.Message)}";

    void ConsoleCounter(Snapshot s)
    {
        if (!s.Running || s.TargetHz > 20) { _lastCount = -1; return; }
        var counter = s.Topology.Parts.FirstOrDefault(p => p.Def.Kind == "counter");
        if (counter is null) return;
        int count = 0;
        for (int b = 0; b < 4; b++) if (s.NetLevel[counter.PinNets[13 - b]] == Level.High) count |= 1 << b;
        if (count == _lastCount) return;
        _lastCount = count;
        WriteConsole(Tr.I.T("console.count", ("bits", Convert.ToString(count, 2).PadLeft(4, '0'))));
    }

    public void WriteConsole(string line)
    {
        _consoleLines.Add(line);
        if (_consoleLines.Count > 300) _consoleLines.RemoveAt(0);
        ConsoleText.Text = string.Join('\n', _consoleLines);
        ConsoleScroll.ScrollToEnd();
    }

    // ---------- Saisie : toujours des Commands ; zoom et déplacement propres à la vue ----------

    void WireBench()
    {
        PowerButton.Click += (_, _) => Send(new SetPower(!(_snapshot?.Powered ?? false)));
        RunButton.Click += (_, _) => Send(new SetRunning(!(_snapshot?.Running ?? false)));
        StepButton.Click += (_, _) => Send(new Step(1));
        Speed.ValueChanged += (_, e) => Send(new SetSpeed(Math.Pow(10, e.NewValue)));
        WireTool.Click += (_, _) => SetTool(Tool.Wire);
        LedTool.Click += (_, _) => SetTool(Tool.Led);
        DeleteTool.Click += (_, _) => SetTool(Tool.Delete);
        LedMode.IsCheckedChanged += (_, _) => { State.InstantLeds = LedMode.IsChecked == true; State.InvalidateVisual(); RefreshButtons(); };
        ShortButton.Click += (_, _) => ToggleShort();
        LangButton.Click += (_, _) => Tr.I.Language = Tr.I.Language == "fr" ? "en" : "fr";

        Viewport.SizeChanged += (_, _) => { if (!_userMovedView) FitBoard(); };
        Viewport.PointerPressed += OnPointerPressed;
        Viewport.PointerMoved += OnPointerMoved;
        Viewport.PointerReleased += OnPointerReleased;
        Viewport.PointerWheelChanged += (_, e) => { ZoomAt(e.GetPosition(Viewport), Math.Pow(1.15, e.Delta.Y)); e.Handled = true; };
        RefreshButtons();
    }

    bool _userMovedView;

    void FitBoard()
    {
        var size = Viewport.Bounds.Size;
        double scale = Math.Min(size.Width / Geo.WorldSize.Width, size.Height / Geo.WorldSize.Height) * 0.98;
        if (scale <= 0) return;
        _view = Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(
            (size.Width - Geo.WorldSize.Width * scale) / 2, (size.Height - Geo.WorldSize.Height * scale) / 2);
        World.RenderTransform = new MatrixTransform(_view);
    }

    void SetTool(Tool tool) { _tool = tool; State.Pending = null; State.InvalidateVisual(); RefreshHint(); }

    void ZoomAt(Point p, double factor)
    {
        double scale = _view.M11 * factor;
        if (scale < 0.4 || scale > 12) return;
        _userMovedView = true;
        _view = _view * Matrix.CreateTranslation(-p.X, -p.Y) * Matrix.CreateScale(factor, factor) * Matrix.CreateTranslation(p.X, p.Y);
        World.RenderTransform = new MatrixTransform(_view);
    }

    void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(Viewport);
        if (point.Properties.IsMiddleButtonPressed || point.Properties.IsRightButtonPressed)
        {
            _panStart = point.Position; _panMatrix = _view; _panMoved = false;
            e.Pointer.Capture(Viewport);
            return;
        }
        if (!point.Properties.IsLeftButtonPressed || Geo.HoleAt(e.GetPosition(World)) is not { } hole) return;
        ClickHole(hole);
    }

    /// Public pour les tests : la même logique qu'un clic gauche sur un trou.
    public void ClickHole(Hole hole)
    {
        if (_tool == Tool.Delete)
        {
            var topology = _snapshot?.Topology;
            if (topology?.Wires.FirstOrDefault(w => w.A == hole || w.B == hole) is { } wire) Send(new RemoveWire(wire.Id));
            else if (topology?.Parts.FirstOrDefault(p => p.Pins.Contains(hole)) is { } part) Send(new RemovePart(part.Id));
            return;
        }
        if (State.Pending is not { } first) { State.Pending = hole; State.InvalidateVisual(); return; }
        State.Pending = null;
        State.InvalidateVisual();
        if (_tool == Tool.Wire) Send(new AddWire(NewId("w"), first, hole));
        else Send(new PlacePart(NewId("led"), "led", [first, hole]));
    }

    void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_panStart is not { } start) return;
        var delta = e.GetPosition(Viewport) - start;
        if (Math.Abs(delta.X) + Math.Abs(delta.Y) > 4) _panMoved = _userMovedView = true;
        _view = _panMatrix * Matrix.CreateTranslation(delta.X, delta.Y);
        World.RenderTransform = new MatrixTransform(_view);
    }

    void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_panStart is null) return;
        _panStart = null;
        e.Pointer.Capture(null);
        if (!_panMoved && e.InitialPressMouseButton == MouseButton.Right) { State.Pending = null; State.InvalidateVisual(); }
    }

    // ---------- Textes formatés : refaits à la main au changement de langue ----------

    void RefreshStats()
    {
        if (_snapshot is not { } s) return;
        var tr = Tr.I;
        Stats.Text = string.Join("\n",
            tr.T("ui.cycles", ("n", s.Cycle.ToString("N0", tr.Culture))),
            tr.T("ui.sim_time", ("t", s.SimSeconds.ToString("0.000", tr.Culture))),
            tr.T("ui.target", ("hz", tr.Hz(s.TargetHz))),
            tr.T("ui.achieved", ("hz", tr.Hz(s.AchievedHz))),
            tr.T("ui.rates", ("snaps", _snapshotsPerSecond), ("fps", _framesPerSecond)),
            tr.T("ui.versions", ("topo", s.Topology.Version), ("seq", s.Seq), ("ack", s.LastCommandId), ("sent", _nextCommand - 1)),
            $"frame {_frameMs.ToString("0.00", tr.Culture)} ms   state {State.LastRenderMicroseconds.ToString("0", tr.Culture)} µs   " +
            $"{(_threaded ? "thread" : "coop")}");
    }

    void RefreshButtons()
    {
        PowerButton.Content = Tr.I[_snapshot?.Powered == true ? "ui.power_on" : "ui.power_off"];
        RunButton.Content = Tr.I[_snapshot?.Running == true ? "ui.pause" : "ui.run"];
        LedMode.Content = Tr.I[State.InstantLeds ? "ui.led_instant" : "ui.led_duty"];
    }

    void RefreshHint() => Hint.Text = Tr.I[_tool switch { Tool.Wire => "ui.hint.wire", Tool.Led => "ui.hint.led", _ => "ui.hint.delete" }];

    void RefreshEvents()
    {
        _eventLines.Clear();
        foreach (var e in _log) _eventLines.Add(EventLine(e));
    }

    void RefreshOrders()
    {
        var tr = Tr.I;
        string Money(decimal amount) => amount.ToString("C0", tr.Culture);
        IBrush open = Geo.Brush(Color.FromRgb(40, 90, 160)), done = Geo.Brush(Color.FromRgb(40, 120, 60));
        Orders.ItemsSource = new[]
        {
            new OrderRow(tr["order.product.counter"], tr["order.customer.school"], tr["order.status.open"], open,
                tr.T("order.reward", ("money", Money(1200))), tr.T("order.due", ("days", 3))),
            new OrderRow(tr["order.product.blinker"], tr["order.customer.lab"], tr["order.status.open"], open,
                tr.T("order.reward", ("money", Money(350))), tr.T("order.due", ("days", 12))),
            new OrderRow(tr["order.product.clock"], tr["order.customer.shop"], tr["order.status.done"], done,
                tr.T("order.reward", ("money", Money(800))), ""),
        };
    }

    // ---------- Editor : coloration et erreurs ligne / colonne ----------

    static readonly HashSet<string> Mnemonics = [.. ("adc and asl bcc bcs beq bit bmi bne bpl brk bvc bvs clc cld cli clv cmp cpx cpy dec dex dey " +
        "eor inc inx iny jmp jsr lda ldx ldy lsr nop ora pha php pla plp rol ror rti rts sbc sec sed sei sta stx sty tax tay tsx txa txs tya").Split(' ')];

    void WireEditor()
    {
        using (var stream = typeof(MainView).Assembly.GetManifestResourceStream("asm6502.xshd")!)
        using (var reader = System.Xml.XmlReader.Create(stream))
            Editor.SyntaxHighlighting = HighlightingLoader.Load(reader, HighlightingManager.Instance);
        Editor.Text = """
            ; Blink the LEDs on port B of the 6522 (PROTOTYPE sample)
            PORTB = $6000
            DDRB  = $6002

              .org $8000

            reset:
              lda #$ff
              sta DDRB      ; port B: all outputs

              lda #%01010000
            loop:
              sta PORTB
              ror
              jmp loop

              .org $fffc
              .word reset
              .word $0000
            """;
        AssembleButton.Click += (_, _) => Assemble();
    }

    /// Faux assembleur : vérifie seulement les mnémoniques, pour juger le renvoi d'une erreur vers l'Editor.
    public void Assemble()
    {
        var document = Editor.Document;
        foreach (var line in document.Lines)
        {
            string text = document.GetText(line);
            int comment = text.IndexOf(';');
            if (comment >= 0) text = text[..comment];
            int col = 0;
            if (text.Length > 0 && !char.IsWhiteSpace(text[0])) // étiquette ou constante en colonne 1
            {
                if (text.Contains('=')) continue;
                while (col < text.Length && !char.IsWhiteSpace(text[col])) col++;
            }
            while (col < text.Length && char.IsWhiteSpace(text[col])) col++;
            if (col >= text.Length || text[col] == '.') continue;
            int end = col;
            while (end < text.Length && !char.IsWhiteSpace(text[end])) end++;
            string word = text[col..end];
            if (Mnemonics.Contains(word.ToLowerInvariant())) continue;
            WriteConsole(Tr.I.T("asm.unknown", ("line", line.LineNumber), ("col", col + 1), ("word", word)));
            Editor.Select(line.Offset + col, word.Length);
            Editor.TextArea.Caret.Location = new TextLocation(line.LineNumber, col + 1);
            Editor.ScrollToLine(line.LineNumber);
            return;
        }
        WriteConsole(Tr.I.T("asm.ok", ("lines", document.LineCount)));
    }
}
