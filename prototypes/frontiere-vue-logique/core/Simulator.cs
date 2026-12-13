// PROTOTYPE, jetable. Le cœur : un thread .NET dédié, qui possède le Build et l'état de simulation.
// Simulation volontairement naïve (pas à demi-cycle d'horloge, relaxation des Nets) : la question est la frontière, pas le moteur.
using System.Collections.Concurrent;
using System.Diagnostics;

namespace Proto.Core;

public sealed class Simulator : IDisposable
{
    // ---------- Les trois canaux, seule surface publique ----------
    readonly ConcurrentQueue<Command> _commands = new();
    readonly ConcurrentQueue<SimEvent> _events = new();
    readonly TripleBuffer<Snapshot> _snapshots = new(() => new Snapshot());

    public void Send(Command command) { _commands.Enqueue(command); _wake.Set(); }
    public bool TryReadEvent(out SimEvent e) => _events.TryDequeue(out e!);
    public bool TryReadSnapshot(out Snapshot s) => _snapshots.TryRead(out s);

    /// La vue l'appelle une fois par image : le cœur publie à la fin de sa tranche en cours (≤ 4 ms de temps simulé).
    /// Le rythme des instantanés est donc celui de l'affichage, sans minuterie côté cœur ; sans demande, rien n'est copié.
    public void RequestSnapshot() { Volatile.Write(ref _snapshotRequested, 1); _wake.Set(); }

    readonly AutoResetEvent _wake = new(false);
    int _snapshotRequested;

    readonly Thread? _thread;
    volatile bool _stop;

    /// threaded = false : pas de thread (navigateur WebAssembly sans threads) ; l'hôte appelle Pump à chaque image.
    public Simulator(ulong seed, bool threaded = true)
    {
        _rng = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
        Compile();
        if (!threaded) return;
        _thread = new Thread(Run) { IsBackground = true, Name = "simulation" };
        _thread.Start();
    }

    public void Dispose() { _stop = true; _wake.Set(); _thread?.Join(); }

    /// Mode coopératif seulement : simule jusqu'à budgetSeconds de temps réel, sur le thread de l'appelant.
    public void Pump(double budgetSeconds)
    {
        double end = _clock.Elapsed.TotalSeconds + budgetSeconds;
        while (Tick() > 0 && _clock.Elapsed.TotalSeconds < end) { }
    }

    // ---------- Build (thread de simulation seulement) ----------
    sealed record PartEntry(string Id, PartDef Def, Hole[] Pins);
    sealed record WireEntry(string Id, Hole A, Hole B);
    readonly List<PartEntry> _parts = [];
    readonly List<WireEntry> _wires = [];
    readonly Dictionary<Hole, string> _holeOwner = [];

    // ---------- Circuit compilé ----------
    Topology _topology = null!;
    long _topologyVersion;
    int[] _drivenNets = [];
    byte[] _netLevel = [];
    int[] _c0 = [], _c1 = [];
    bool[] _short = [];
    long[] _dutyAcc = [];
    long[] _visualAcc = [];
    float[] _lastDuty = [];
    float[] _lastVisual = [];
    long _samples;

    // Sorties : un emplacement par broche qui pilote un Net.
    int[] _slotNet = [];
    byte[] _slotValue = [];
    int[] _supplySlots = []; // T+, T-, B+, B-

    struct Osc { public int Vcc, Gnd, Slot; }
    sealed class CounterState { public int Count; public int PrevCp; public bool WasPowered; }
    struct Counter { public int Mr, Cp, Pe, Cep, Cet, Gnd, Vcc, Q0Slot, TcSlot; public CounterState State; }
    struct Led { public int Anode, Cathode, Visual; }
    Osc[] _oscs = [];
    Counter[] _counters = [];
    Led[] _leds = [];
    readonly Dictionary<string, CounterState> _counterStates = [];

    // ---------- Temps ----------
    bool _powered, _running;
    double _hz = 4;
    long _halfSteps;
    int _phase;
    int _lastCommandId;
    ulong _rng;

    readonly Stopwatch _clock = Stopwatch.StartNew();
    double _baseTime, _lastLagEvent = -10, _rateTime, _achieved;
    long _baseHalfSteps, _rateCycle;

    void Run()
    {
        while (!_stop)
        {
            if (Tick() > 0) continue;
            // Attente sur un événement : réveillée tout de suite par une demande d'instantané ou une commande,
            // quelle que soit la résolution de la minuterie Windows (~15,6 ms pour Thread.Sleep).
            double untilNextStep = _running ? 1 / (_hz * 2) : 1;
            if (untilNextStep > 0.002) _wake.WaitOne(TimeSpan.FromSeconds(Math.Min(untilNextStep, 0.1)));
            else Thread.Yield();
        }
    }

    /// Une tranche : commandes, au plus 4 ms de temps simulé, instantané si demandé. Retourne le nombre de demi-pas faits.
    long Tick()
    {
        double now = _clock.Elapsed.TotalSeconds;
        bool rebase = DrainCommands();
        if (rebase) { _baseTime = now; _baseHalfSteps = _halfSteps; }

        long done = 0;
        if (_running)
        {
            long target = _baseHalfSteps + (long)((now - _baseTime) * _hz * 2);
            long todo = target - _halfSteps;
            if (todo > _hz * 2 * 0.25) // plus de 250 ms de retard : on lâche le temps perdu
            {
                if (now - _lastLagEvent > 2)
                {
                    _lastLagEvent = now;
                    Emit(EventKind.Warning, 0, new Message("sim.lagging", MsgArg.Hz("target", _hz), MsgArg.Hz("achieved", _achieved)));
                }
                _baseTime = now; _baseHalfSteps = _halfSteps; todo = 0;
            }
            long chunk = Math.Max(1, (long)(_hz * 2 * 0.004)); // au plus 4 ms de temps simulé par tranche
            done = Math.Min(todo, chunk);
            for (long i = 0; i < done; i++) HalfStep();
        }

        if (now - _rateTime >= 1)
        {
            long cycle = _halfSteps / 2;
            _achieved = (cycle - _rateCycle) / (now - _rateTime);
            _rateCycle = cycle; _rateTime = now;
        }

        if (Interlocked.Exchange(ref _snapshotRequested, 0) == 1) Publish(_achieved);
        return done;
    }

    /// Retourne vrai si l'horloge doit être recalée (vitesse, marche/arrêt).
    bool DrainCommands()
    {
        bool rebase = false;
        while (_commands.TryDequeue(out var command))
        {
            _lastCommandId = command.Id;
            switch (command)
            {
                case PlacePart p: TryPlacePart(p); break;
                case RemovePart r:
                    if (_parts.RemoveAll(x => x.Id == r.PartId) > 0) { FreeHoles(r.PartId); _counterStates.Remove(r.PartId); Compile(); }
                    else Reject(r, "cmd.rejected.unknown_id", MsgArg.Raw("id", r.PartId));
                    break;
                case AddWire w: TryAddWire(w); break;
                case RemoveWire w:
                    if (_wires.RemoveAll(x => x.Id == w.WireId) > 0) { FreeHoles(w.WireId); Compile(); }
                    else Reject(w, "cmd.rejected.unknown_id", MsgArg.Raw("id", w.WireId));
                    break;
                case SetPower p:
                    if (_powered != p.On)
                    {
                        _powered = p.On;
                        Emit(EventKind.Info, 0, new Message(p.On ? "sim.power_on" : "sim.power_off"));
                    }
                    break;
                case SetRunning r: _running = r.Running; rebase = true; break;
                case SetSpeed s: _hz = Math.Clamp(s.Hz, 0.1, 100_000_000); rebase = true; break;
                case Step s:
                    if (_running) Reject(s, "cmd.rejected.step_while_running");
                    else for (int i = 0; i < s.Cycles * 2; i++) HalfStep();
                    break;
            }
        }
        return rebase;
    }

    void TryPlacePart(PlacePart p)
    {
        var def = Catalog.Get(p.Kind);
        if (def is null) { Reject(p, "cmd.rejected.unknown_kind", MsgArg.Raw("kind", p.Kind)); return; }
        var pins = Catalog.PinHoles(def, p.Anchors);
        if (!ClaimHoles(p, def.NameKey, p.PartId, pins)) return;
        _parts.Add(new PartEntry(p.PartId, def, pins));
        Compile();
    }

    void TryAddWire(AddWire w)
    {
        if (w.A == w.B) { Reject(w, "cmd.rejected.same_hole", MsgArg.Raw("hole", w.A.ToString())); return; }
        if (!ClaimHoles(w, "part.kind.wire", w.WireId, [w.A, w.B])) return;
        _wires.Add(new WireEntry(w.WireId, w.A, w.B));
        Compile();
    }

    bool ClaimHoles(Command c, string kindKey, string owner, Hole[] holes)
    {
        foreach (var h in holes)
        {
            if (!Board.InBounds(h)) { Reject(c, "cmd.rejected.off_board", MsgArg.Key("kind", kindKey)); return false; }
            if (_holeOwner.ContainsKey(h)) { Reject(c, "cmd.rejected.hole_occupied", MsgArg.Key("kind", kindKey), MsgArg.Raw("hole", h.ToString())); return false; }
        }
        foreach (var h in holes) _holeOwner[h] = owner;
        return true;
    }

    void FreeHoles(string owner)
    {
        foreach (var h in _holeOwner.Where(kv => kv.Value == owner).Select(kv => kv.Key).ToList()) _holeOwner.Remove(h);
    }

    void Reject(Command c, string key, params MsgArg[] args) => Emit(EventKind.Rejected, c.Id, new Message(key, args));

    void Emit(EventKind kind, int commandId, Message message) => _events.Enqueue(new SimEvent(kind, _halfSteps / 2, commandId, message));

    // ---------- Compilation : Build → Nets → structures de simulation (allocations permises ici seulement) ----------

    void Compile()
    {
        // Les courts-circuits survivent à la recompilation par nom de Net : seul un vrai changement émet un événement.
        var shortedNames = new HashSet<string>();
        for (int n = 0; n < _short.Length; n++) if (_short[n]) shortedNames.Add(_topology.NetName[n]);
        var parent = new int[Board.StripCount];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        foreach (var w in _wires) parent[Find(Board.Strip(w.A))] = Find(Board.Strip(w.B));

        var netOfRoot = new Dictionary<int, int>();
        var netOfStrip = new int[Board.StripCount];
        for (int s = 0; s < Board.StripCount; s++)
        {
            int root = Find(s);
            if (!netOfRoot.TryGetValue(root, out int net)) netOfRoot[root] = net = netOfRoot.Count;
            netOfStrip[s] = net;
        }
        int netCount = netOfRoot.Count;

        var netOfHole = new int[Board.Cols * Board.Rows];
        var netName = new string[netCount];
        for (int row = 0; row < Board.Rows; row++)
            for (int col = 0; col < Board.Cols; col++)
            {
                var h = new Hole(col, row);
                int net = netOfHole[Board.Index(h)] = netOfStrip[Board.Strip(h)];
                netName[net] ??= h.ToString();
            }
        int NetOf(Hole h) => netOfHole[Board.Index(h)];

        var slotNets = new List<int>();
        int AddSlot(int net) { slotNets.Add(net); return slotNets.Count - 1; }
        _supplySlots = [AddSlot(NetOf(new(0, Board.TopPlus))), AddSlot(NetOf(new(0, Board.TopMinus))),
                        AddSlot(NetOf(new(0, Board.BottomPlus))), AddSlot(NetOf(new(0, Board.BottomMinus)))];

        var placements = new List<PartPlacement>();
        var oscs = new List<Osc>(); var counters = new List<Counter>(); var leds = new List<Led>();
        int visualCount = 0;
        foreach (var p in _parts)
        {
            var nets = p.Pins.Select(NetOf).ToArray();
            placements.Add(new PartPlacement(p.Id, p.Def, p.Pins, nets, visualCount));
            switch (p.Def.Kind)
            {
                case "osc": oscs.Add(new Osc { Gnd = nets[1], Vcc = nets[3], Slot = AddSlot(nets[2]) }); break;
                case "counter":
                    if (!_counterStates.TryGetValue(p.Id, out var state)) _counterStates[p.Id] = state = new CounterState();
                    int q0 = AddSlot(nets[13]); AddSlot(nets[12]); AddSlot(nets[11]); AddSlot(nets[10]);
                    counters.Add(new Counter
                    {
                        Mr = nets[0], Cp = nets[1], Cep = nets[6], Gnd = nets[7], Pe = nets[8], Cet = nets[9], Vcc = nets[15],
                        Q0Slot = q0, TcSlot = AddSlot(nets[14]), State = state,
                    });
                    break;
                case "led": leds.Add(new Led { Anode = nets[0], Cathode = nets[1], Visual = visualCount }); break;
            }
            visualCount += p.Def.VisualChannels;
        }
        _counterPinNets = _parts.Where(p => p.Def.Kind == "counter").Select(p => p.Pins.Select(NetOf).ToArray()).ToArray();

        _oscs = [.. oscs]; _counters = [.. counters]; _leds = [.. leds];
        _slotNet = [.. slotNets];
        _slotValue = new byte[_slotNet.Length];
        Array.Fill(_slotValue, Level.Z);
        _drivenNets = _slotNet.Distinct().ToArray();
        _netLevel = new byte[netCount]; Array.Fill(_netLevel, Level.Z);
        _c0 = new int[netCount]; _c1 = new int[netCount]; _short = new bool[netCount];
        _dutyAcc = new long[netCount]; _lastDuty = new float[netCount];
        _visualAcc = new long[visualCount]; _lastVisual = new float[visualCount];
        _samples = 0;

        _topology = new Topology
        {
            Version = ++_topologyVersion,
            Parts = [.. placements],
            Wires = _wires.Select(w => new WirePlacement(w.Id, w.A, w.B, NetOf(w.A))).ToArray(),
            NetOfHole = netOfHole,
            NetCount = netCount,
            NetName = netName,
            VisualCount = visualCount,
        };
        for (int n = 0; n < netCount; n++) _short[n] = shortedNames.Contains(netName[n]);
        Settle(); // le circuit recompilé à chaud repart de l'état courant
        DetectShorts();
    }
    int[][] _counterPinNets = [];

    // ---------- Simulation (boucle chaude : aucune allocation) ----------

    void HalfStep()
    {
        _halfSteps++;
        _phase ^= 1;
        Settle();
        DetectShorts();
        _samples++;
        foreach (int n in _drivenNets) if (_netLevel[n] == Level.High) _dutyAcc[n]++;
        foreach (var led in _leds)
            if (_netLevel[led.Anode] == Level.High && _netLevel[led.Cathode] == Level.Low) _visualAcc[led.Visual]++;
    }

    void Settle()
    {
        byte supplyHigh = _powered ? Level.High : Level.Z, supplyLow = _powered ? Level.Low : Level.Z;
        _slotValue[_supplySlots[0]] = supplyHigh; _slotValue[_supplySlots[1]] = supplyLow;
        _slotValue[_supplySlots[2]] = supplyHigh; _slotValue[_supplySlots[3]] = supplyLow;
        for (int iteration = 0; iteration < 6; iteration++)
        {
            Resolve();
            bool changed = false;
            foreach (var osc in _oscs)
                changed |= Drive(osc.Slot, IsPowered(osc.Vcc, osc.Gnd) ? (byte)_phase : Level.Z);
            for (int i = 0; i < _counters.Length; i++) changed |= EvalCounter(i);
            if (!changed) break;
        }
        Resolve();
    }

    bool Drive(int slot, byte value)
    {
        if (_slotValue[slot] == value) return false;
        _slotValue[slot] = value;
        return true;
    }

    void Resolve()
    {
        foreach (int n in _drivenNets) { _c0[n] = 0; _c1[n] = 0; }
        for (int s = 0; s < _slotNet.Length; s++)
        {
            byte v = _slotValue[s];
            if (v == Level.Low) _c0[_slotNet[s]]++;
            else if (v == Level.High) _c1[_slotNet[s]]++;
        }
        foreach (int n in _drivenNets)
            _netLevel[n] = _c0[n] > 0 && _c1[n] > 0 ? Level.X : _c1[n] > 0 ? Level.High : _c0[n] > 0 ? Level.Low : Level.Z;
    }

    void DetectShorts()
    {
        foreach (int n in _drivenNets)
        {
            bool isShort = _c0[n] > 0 && _c1[n] > 0;
            if (isShort == _short[n]) continue;
            _short[n] = isShort;
            Emit(EventKind.Warning, 0, new Message(isShort ? "net.short" : "net.short_cleared", MsgArg.Raw("net", _topology.NetName[n])));
        }
    }

    bool IsPowered(int vcc, int gnd) => _netLevel[vcc] == Level.High && _netLevel[gnd] == Level.Low;

    /// Entrée logique : un Net flottant ou en conflit se lit comme du bruit à graine.
    int Read(int net)
    {
        byte l = _netLevel[net];
        if (l <= Level.High) return l;
        _rng ^= _rng << 13; _rng ^= _rng >> 7; _rng ^= _rng << 17;
        return (int)(_rng & 1);
    }

    bool EvalCounter(int i)
    {
        ref var c = ref _counters[i];
        var st = c.State;
        bool changed = false;
        if (!IsPowered(c.Vcc, c.Gnd))
        {
            st.WasPowered = false;
            for (int b = 0; b < 4; b++) changed |= Drive(c.Q0Slot + b, Level.Z);
            return changed | Drive(c.TcSlot, Level.Z);
        }
        if (!st.WasPowered) { st.WasPowered = true; st.Count = (int)(_rng >> 3 & 15); st.PrevCp = Read(c.Cp); }

        int cp = Read(c.Cp);
        if (Read(c.Mr) == 0) st.Count = 0;
        else if (cp == 1 && st.PrevCp == 0)
        {
            if (Read(c.Pe) == 0)
            {
                var pins = _counterPinNets[i];
                st.Count = Read(pins[2]) | Read(pins[3]) << 1 | Read(pins[4]) << 2 | Read(pins[5]) << 3;
            }
            else if (Read(c.Cep) == 1 && Read(c.Cet) == 1) st.Count = (st.Count + 1) & 15;
        }
        st.PrevCp = cp;
        for (int b = 0; b < 4; b++) changed |= Drive(c.Q0Slot + b, (byte)(st.Count >> b & 1));
        return changed | Drive(c.TcSlot, st.Count == 15 && _netLevel[c.Cet] == Level.High ? Level.High : Level.Low);
    }

    // ---------- Publication ----------

    void Publish(double achieved)
    {
        var s = _snapshots.WriteBuffer;
        s.Seq++;
        s.Topology = _topology;
        s.Cycle = _halfSteps / 2;
        s.SimSeconds = _halfSteps / (2 * _hz); // approximatif quand la vitesse a changé : prototype
        s.TargetHz = _hz;
        s.AchievedHz = _running ? achieved : 0;
        s.Running = _running;
        s.Powered = _powered;
        s.LastCommandId = _lastCommandId;
        if (s.NetLevel.Length != _topology.NetCount)
        {
            s.NetLevel = new byte[_topology.NetCount];
            s.NetDuty = new float[_topology.NetCount];
        }
        if (s.Visuals.Length != _topology.VisualCount) s.Visuals = new float[_topology.VisualCount];

        Array.Copy(_netLevel, s.NetLevel, _netLevel.Length);
        if (_samples > 0)
        {
            for (int n = 0; n < _dutyAcc.Length; n++) { _lastDuty[n] = (float)_dutyAcc[n] / _samples; _dutyAcc[n] = 0; }
            for (int v = 0; v < _visualAcc.Length; v++) { _lastVisual[v] = (float)_visualAcc[v] / _samples; _visualAcc[v] = 0; }
            _samples = 0;
        }
        else
        {
            // À l'arrêt : pas de fenêtre de moyenne, on publie l'état instantané.
            for (int n = 0; n < _netLevel.Length; n++) _lastDuty[n] = _netLevel[n] == Level.High ? 1 : 0;
            foreach (var led in _leds)
                _lastVisual[led.Visual] = _netLevel[led.Anode] == Level.High && _netLevel[led.Cathode] == Level.Low ? 1 : 0;
        }
        Array.Copy(_lastDuty, s.NetDuty, _lastDuty.Length);
        Array.Copy(_lastVisual, s.Visuals, _lastVisual.Length);
        _snapshots.Publish();
    }
}
