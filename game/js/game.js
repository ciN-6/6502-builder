// 6502 Builder — Stage 1: bench, CPU clocking, Arduino monitor, missions.
// Wiring lives on the breadboard (breadboard.js); this file reads it through BB.
(function () {
  'use strict';

  const $ = s => document.querySelector(s);
  const SAVE_KEY = '6502builder.stage1.v2';
  const rnd = () => (Math.random() < 0.5 ? 1 : 0);
  const hex = (v, n) => v.toString(16).padStart(n, '0');
  const HIST = 32;

  // The sketch from the video: A15..A0 on 22,24..52 · D7..D0 on 39,41..53 · R/W on 3 · clock on 2.
  const SKETCH_ADDR = ADDR_PINS.slice().reverse().map(p => ARDUINO_PIN[p]);
  const SKETCH_DATA = DATA_PINS.slice().reverse().map(p => ARDUINO_PIN[p]);

  // ---------------------------------------------------------------- state
  const S = {
    mission: 0, friedCount: 0, speed: 23, quiz: {}, hintLevel: {},
    powered: false, fried: false, cpu: null, bus: null,
    clock: { running: false, phase: 0, level: 0 },
    pressed: new Set(), latched: new Set(),
    noise: {}, nmiPrev: 1,
    serial: [], serialDirty: false, loopTimer: 0, oscWarned: false,
    stats: null, selected: 'VDD', completing: false,
    hist: [], histDirty: true,
  };
  const freshStats = () => ({
    ledEdges: 0, clockLines: 0, dataLines: 0, sawWrite: false,
    eaRun: 0, eaMax: 0, lastSync: null, countRun: 0, countMax: 0,
    rs: 0, rsLo: 0, rsVector: null, rsStartAddr: null, rsManual: false, rsManualDone: false,
  });
  S.stats = freshStats();

  let savedModel = null;
  function load() {
    try {
      const d = JSON.parse(localStorage.getItem(SAVE_KEY));
      if (d) {
        Object.assign(S, { mission: d.mission || 0, friedCount: d.friedCount || 0, speed: d.speed ?? 23, quiz: d.quiz || {}, hintLevel: d.hintLevel || {} });
        savedModel = d.model;
      }
    } catch (e) { /* fresh start */ }
  }
  function save() {
    const { mission, friedCount, speed, quiz, hintLevel } = S;
    localStorage.setItem(SAVE_KEY, JSON.stringify({ model: BB.getModel(), mission, friedCount, speed, quiz, hintLevel }));
  }

  const ext = n => BB.ext(n);
  const probed = n => BB.probed(n);
  const fullLogging = () => ADDR_PINS.every(probed) && DATA_PINS.every(probed) && probed('PHI2') && probed('RWB') && BB.ardGround();
  const outputsSafe = () => OUTPUT_PINS.every(n => !['vcc', 'gnd', 'clock', 'osc'].includes(ext(n)));
  const hz = () => 0.5 * Math.pow(400, S.speed / 100);
  const fmtHz = () => { const h = hz(); return h < 10 ? h.toFixed(1) + ' Hz' : Math.round(h) + ' Hz'; };

  // --------------------------------------------------------- electricals
  // What the outside world puts on a pin: vcc gnd pu pd clock osc short div none.
  function connLevel(c) {
    switch (c) {
      case 'vcc': case 'pu': return 1;
      case 'gnd': case 'pd': return 0;
      case 'clock': return S.clock.level;
      case 'osc': return rnd();
      default: return null; // floating, shorted, or fought over
    }
  }
  function floatBit(n) {
    if (!(n in S.noise)) S.noise[n] = rnd();
    if (Math.random() < 0.12) S.noise[n] ^= 1;
    return S.noise[n];
  }
  const isFloating = n => connLevel(ext(n)) === null && ext(n) !== 'osc';
  function inLevel(n) { const v = connLevel(ext(n)); return v === null ? floatBit(n) : v; }
  const busEnabled = () => inLevel('BE') === 1;

  function readDataBus() {
    let v = 0;
    for (let i = 7; i >= 0; i--) { const l = connLevel(ext('D' + i)); v = (v << 1) | (l === null ? rnd() : l); }
    return v;
  }

  const cpuPowered = () => S.powered && !S.fried && BB.chipPlaced() && ext('VDD') === 'vcc' && ext('VSS') === 'gnd';
  function syncCpuPower() {
    if (cpuPowered() && !S.cpu) { S.cpu = new CPU(); S.nmiPrev = 1; S.bus = null; }
    if (!cpuPowered() && S.cpu) { S.cpu = null; S.bus = null; }
  }

  const CONN_TEXT = {
    vcc: '+5 V', gnd: 'ground', pu: 'a resistor to +5 V', pd: 'a resistor to ground', clock: 'the clock module',
    osc: 'the 10 MHz oscillator', short: 'a short circuit', div: 'resistors to both +5 V and ground', none: 'nothing',
  };

  function checkHazards() {
    if (!S.powered) return;
    if (BB.psuShorted()) {
      S.powered = false;
      showModal(`<h2>⚡ Short circuit</h2><p>+5 V and ground are connected directly to each other somewhere on the board,
        so the bench supply shut itself off. Hover the rails to follow the red/black nets and find the wire that bridges them.</p>
        <div class="modal-actions"><button class="btn primary" data-close>OK</button></div>`);
      return;
    }
    if (S.fried || !BB.chipPlaced()) return;
    if (ext('VDD') === 'gnd' && ext('VSS') === 'vcc')
      return fry('Reverse polarity! VDD was on ground and VSS on +5 V, so current flowed backwards through the chip.');
    if (ext('VDD') === 'vcc' && ext('VSS') === 'gnd') {
      for (const n of OUTPUT_PINS) {
        const c = ext(n);
        if (['vcc', 'gnd', 'clock', 'osc'].includes(c))
          return fry(`<b>${n}</b> (pin ${PIN_NAMES.indexOf(n) + 1}) is an <b>output</b>, but it was wired directly to ${CONN_TEXT[c]}. ` +
            `The processor drove the pin one way while your wire forced it the other, and something had to give. ` +
            `Outputs you don't need can simply be left unconnected.`);
      }
    }
  }

  function fry(msg) {
    S.fried = true; S.powered = false; S.cpu = null; S.bus = null;
    S.friedCount++; save();
    BB.refreshChip();
    const chip = document.querySelector('.chip-g:not(.ghost) .chip-body');
    if (chip) {
      const r = chip.getBoundingClientRect(), smoke = document.createElement('div');
      smoke.className = 'smoke';
      smoke.style.left = (r.left + r.width / 2) + 'px'; smoke.style.top = (r.top + r.height / 2) + 'px';
      for (let i = 0; i < 7; i++) {
        const s = document.createElement('span');
        s.style.setProperty('--dx', (Math.random() * 120 - 60) + 'px');
        s.style.animationDelay = (i * 0.12) + 's';
        smoke.appendChild(s);
      }
      document.body.appendChild(smoke);
      setTimeout(() => smoke.remove(), 3200);
    }
    showModal(`<h2>💨 Magic smoke</h2><p>${msg}</p>
      <p class="muted">Chips fried so far: ${S.friedCount}. Luckily you have spares — fix the wiring, then use "Replace chip" on the bench.</p>
      <div class="modal-actions"><button class="btn primary" data-close>OK — let me fix it</button></div>`);
    renderAll();
  }

  // ------------------------------------------------------------ buttons
  function pressSet() { return new Set([...S.pressed, ...S.latched]); }
  function onPress(id, down) {
    if (down) { S.pressed.add(id); S.latched.add(id); } else S.pressed.delete(id);
    BB.setPressed(pressSet());
    checkHazards();
  }

  // ------------------------------------------------------------ CPU edge
  function cpuEdge(manual) {
    if (!S.cpu) return;
    const nmi = inLevel('NMIB');
    const nmiEdge = S.nmiPrev === 1 && nmi === 0;
    S.nmiPrev = nmi;
    const env = { res: inLevel('RESB'), rdy: inLevel('RDY'), irq: inLevel('IRQB'), nmiEdge, readBus: readDataBus };
    if (S.latched.size) { S.latched.clear(); BB.setPressed(pressSet()); }
    const cyc = S.cpu.edge(env);
    S.bus = cyc;

    if (cyc.rw === 'w' && busEnabled()) {
      for (let i = 0; i < 8; i++) {
        const c = ext('D' + i), bit = (cyc.d >> i) & 1;
        if ((c === 'vcc' && !bit) || (c === 'gnd' && bit) || c === 'clock' || c === 'osc') {
          fry(`The processor <b>wrote</b> $${hex(cyc.d, 2).toUpperCase()} to address $${hex(cyc.a, 4).toUpperCase()}, ` +
            `driving <b>D${i}</b> ${bit ? 'high' : 'low'} — but D${i} was wired directly to ${CONN_TEXT[c]}. ` +
            `A direct wire fights the processor when it writes. Use a 1 kΩ resistor so the processor can overpower it.`);
          return;
        }
      }
    }
    trackStats(cyc, manual);
    const be = busEnabled();
    S.hist.push({ a: be ? cyc.a : null, d: cyc.d, rw: be ? cyc.rw : null, sync: cyc.sync, vec: cyc.vec, res: env.res });
    if (S.hist.length > HIST) S.hist.shift();
    S.histDirty = true;
  }

  const ledsOnA0toA4 = () => ['A0', 'A1', 'A2', 'A3', 'A4'].every(BB.hasLed);
  function trackStats(cyc, manual) {
    const st = S.stats;
    if (ledsOnA0toA4()) st.ledEdges++;
    if (cyc.rw === 'r' && cyc.d === 0xEA && !cyc.held) { st.eaRun++; st.eaMax = Math.max(st.eaMax, st.eaRun); }
    else st.eaRun = 0;
    if (cyc.sync) {
      if (st.lastSync !== null && cyc.a === ((st.lastSync + 1) & 0xFFFF)) { st.countRun++; st.countMax = Math.max(st.countMax, st.countRun); }
      else st.countRun = 0;
      st.lastSync = cyc.a;
    }
    if (cyc.resetStart) { st.rs = 1; st.rsManual = manual; }
    else if (st.rs >= 1 && st.rs < 4 && !manual) st.rsManual = false;
    if (st.rs === 1 && cyc.a === 0xFFFC && cyc.rw === 'r') { st.rs = 2; st.rsLo = cyc.d; }
    else if (st.rs === 2 && cyc.a === 0xFFFD && cyc.rw === 'r') { st.rs = 3; st.rsVector = (cyc.d << 8) | st.rsLo; }
    else if (st.rs === 3 && cyc.sync) { st.rs = 4; st.rsStartAddr = cyc.a; if (st.rsManual) st.rsManualDone = true; }
    if (cyc.rw === 'w' && fullLogging() && busEnabled()) st.sawWrite = true;
  }

  // ------------------------------------------------------------- Arduino
  // The sketch reads whatever is wired to its pins — miswire it and it prints nonsense.
  function arduinoLine() {
    const aP = SKETCH_ADDR.some(BB.ardConnected), dP = SKETCH_DATA.some(BB.ardConnected), rwP = BB.ardConnected(3);
    if (!aP && !dP && !rwP) return null;
    BB.invalidate();
    let addr = 0, abits = '';
    for (const n of SKETCH_ADDR) { const b = BB.ardBit(n); abits += b; addr = (addr << 1) | b; }
    let data = 0, dbits = '';
    for (const n of SKETCH_DATA) { const b = BB.ardBit(n); dbits += b; data = (data << 1) | b; }
    const rw = BB.ardBit(3) ? 'r' : 'W';
    let s = '';
    if (aP) s += abits;
    if (dP) s += (s ? '   ' : '') + dbits;
    if (aP) s += '   ' + hex(addr, 4);
    if (rwP) s += '  ' + rw;
    if (dP) s += ' ' + hex(data, 2);
    return s;
  }

  function printLine(s) {
    S.serial.push(s);
    if (S.serial.length > 600) S.serial.splice(0, S.serial.length - 600);
    S.serialDirty = true;
  }

  // --------------------------------------------------------------- clock
  function ardEdge() {
    const line = arduinoLine();
    if (!line) return;
    printLine(line);
    if (ADDR_PINS.every(probed) && BB.ardGround()) S.stats.clockLines++;
    if (fullLogging()) S.stats.dataLines++;
  }
  function risingEdge(manual) {
    S.clock.level = 1;
    if (ext('PHI2') === 'clock') cpuEdge(manual);
    if (BB.ardClockMode() === 'clock') ardEdge();
  }

  // ---------------------------------------------------------- main loop
  let last = performance.now(), statusTimer = 0;
  function frame(t) {
    const dt = Math.min(0.1, (t - last) / 1000); last = t;
    syncCpuPower();

    if (S.clock.running) {
      S.clock.phase += dt * hz();
      let n = 0;
      while (S.clock.phase >= 1 && n < 80) { S.clock.phase -= 1; risingEdge(false); n++; }
      if (S.clock.phase >= 1) S.clock.phase %= 1;
      S.clock.level = S.clock.phase < 0.5 ? 1 : 0;
    }

    if (ext('PHI2') === 'osc' && S.cpu) for (let i = 0; i < 1500 && S.cpu; i++) cpuEdge(false);
    if (BB.ardClockMode() === 'osc') {
      if (!S.oscWarned) { printLine('!! clock interrupts arriving ten million times a second — the Arduino cannot keep up'); S.oscWarned = true; }
      for (let k = 0; k < 3; k++) { const l = arduinoLine(); if (l) printLine(l.slice(0, (Math.random() * l.length) | 0) + '¿¿'); }
    } else S.oscWarned = false;
    if (S.cpu && isFloating('PHI2') && Math.random() < 0.04) cpuEdge(false);

    if (!BB.ardClockMode()) {
      S.loopTimer += dt;
      let k = 0;
      while (S.loopTimer > 0.04 && k++ < 5) { S.loopTimer -= 0.04; const l = arduinoLine(); if (l) printLine(l); }
      if (S.loopTimer > 0.04) S.loopTimer = 0;
    }

    renderLive();
    statusTimer += dt;
    if (statusTimer > 0.2) { statusTimer = 0; renderStatus(); renderInspector(); }
    checkMission();
    requestAnimationFrame(frame);
  }

  // ------------------------------------------------------------ pin levels
  function pinLevel(n) {
    const info = PIN_INFO[n];
    if (n === 'VDD' || n === 'VSS') return S.powered ? connLevel(ext(n)) : (ext(n) === 'none' ? null : 0);
    if (ext(n) === 'osc') return 'osc';
    if (info.dir === 'in' || info.dir === 'nc') return connLevel(ext(n));
    if (!S.cpu) return info.dir === 'io' ? connLevel(ext(n)) : 0;
    if (ext('PHI2') === 'osc') return 'osc';
    const b = S.bus, be = busEnabled();
    if (n[0] === 'A') return be && b ? (b.a >> +n.slice(1)) & 1 : null;
    if (n[0] === 'D') return b ? (b.d >> +n.slice(1)) & 1 : connLevel(ext(n));
    switch (n) {
      case 'RWB': return be ? (b && b.rw === 'w' ? 0 : 1) : null;
      case 'SYNC': return b && b.sync ? 1 : 0;
      case 'VPB': return b && b.vec ? 0 : 1;
      case 'MLB': return b && b.lock ? 0 : 1;
      case 'PHI2O': return connLevel(ext('PHI2'));
      case 'PHI1O': { const l = connLevel(ext('PHI2')); return l === null ? null : 1 - l; }
    }
    return null;
  }
  const dispLevel = n => {
    if (!BB.chipPlaced()) return null;
    if (!S.powered) return ext(n) === 'clock' ? S.clock.level : ext(n) === 'none' ? null : 0;
    return pinLevel(n);
  };
  const levelText = l => l === 1 ? 'HIGH' : l === 0 ? 'LOW' : l === 'osc' ? 'toggling at 10 MHz' : 'floating';

  // ------------------------------------------------------------- buses
  function readDataBusStable() {
    let v = 0;
    for (let i = 7; i >= 0; i--) { const l = connLevel(ext('D' + i)); if (l === null) return null; v = (v << 1) | l; }
    return v;
  }
  function busInfo() {
    const on = !!S.cpu, b = S.bus, be = on && connLevel(ext('BE')) !== 0 && !isFloating('BE');
    const a = [], d = [];
    for (let i = 15; i >= 0; i--) a.push(!S.powered || !on ? 0 : !be ? null : b ? (b.a >> i) & 1 : 0);
    const dv = on && b ? b.d : S.powered ? readDataBusStable() : 0;
    for (let i = 7; i >= 0; i--) d.push(dv === null ? null : (dv >> i) & 1);
    return {
      a, d,
      aHex: a.includes(null) ? '$????' : '$' + hex(a.reduce((v, x) => (v << 1) | x, 0), 4).toUpperCase(),
      dHex: d.includes(null) ? '$??' : '$' + hex(d.reduce((v, x) => (v << 1) | x, 0), 2).toUpperCase(),
      dir: on && be && b ? b.rw : null,
      ctrl: ['PHI2', 'RESB', 'RDY', 'IRQB', 'NMIB', 'BE', 'RWB', 'SYNC', 'VPB'].map(n => [n, dispLevel(n)]),
    };
  }

  function renderLive() {
    BB.live();
    Buses.updateBuses(busInfo());
    if (S.histDirty) { S.histDirty = false; Buses.drawWave($('#wave'), S.hist, HIST); }
    $('#powerLed').classList.toggle('on', S.powered);
    $('#btnPower').classList.toggle('on', S.powered);
    $('#clockLed').classList.toggle('on', S.clock.level === 1);
    const btnRun = $('#btnRun');
    btnRun.textContent = S.clock.running ? 'Stop' : 'Run';
    btnRun.classList.toggle('on', S.clock.running);
    $('#btnStep').disabled = S.clock.running;
    $('#btnReplace').disabled = !S.fried;
    $('#friedCount').textContent = S.friedCount ? `${S.friedCount} fried` : '';
    if (S.serialDirty) {
      S.serialDirty = false;
      const pre = $('#serial');
      pre.textContent = S.serial.join('\n');
      if ($('#autoscroll').checked) pre.scrollTop = pre.scrollHeight;
    }
  }

  // ---------------------------------------------------------- inspector
  let inspSig = '';
  function renderInspector(force) {
    const n = S.selected, info = PIN_INFO[n], num = PIN_NAMES.indexOf(n) + 1;
    const lvl = BB.chipPlaced() ? levelText(dispLevel(n)) : '—';
    const c = ext(n), ohms = BB.weakOhms(n);
    const wired = (c === 'pu' || c === 'pd') && ohms ? `${ohms === 1000 ? '1 kΩ' : '220 Ω'} resistor to ${c === 'pu' ? '+5 V' : 'ground'}` : CONN_TEXT[c];
    const ard = ARDUINO_PIN[n];
    const sig = n + c + ohms + probed(n) + lvl + BB.chipPlaced();
    if (!force && sig === inspSig) return;
    inspSig = sig;
    $('#inspector').innerHTML = `
      <div class="panel-title">Datasheet</div>
      <h3>Pin ${num} · ${n} <span class="tag ${info.dir}">${DIR_LABEL[info.dir]}</span></h3>
      <div class="muted small">${info.title}</div>
      <p>${info.desc}</p>
      <div class="meta">
        <span>Wired to</span><b>${BB.chipPlaced() ? wired : 'chip not on the board'}</b>
        <span>Arduino</span><b>${ard === undefined ? '—' : probed(n) ? 'pin ' + ard + ' ✓' : 'not wired (sketch expects pin ' + ard + ')'}</b>
        <span>Level now</span><b>${lvl}</b>
      </div>`;
  }

  // ------------------------------------------------------------- status
  let statusSig = '';
  function statusLines() {
    const L = [];
    if (!BB.chipPlaced()) L.push(['info', 'No processor on the breadboard yet.']);
    if (S.fried) return [['bad', 'The chip is fried. Fix the wiring, then replace it on the bench.']];
    if (!S.powered) L.push(['info', 'Bench power is off.']);
    else if (BB.chipPlaced() && !S.cpu) L.push(['bad', 'The chip has no power: VDD (pin 8) must reach +5 V and VSS (pin 21) ground.']);
    if (BB.clockShorted()) L.push(['bad', 'The clock module output is shorted to a supply rail.']);
    if (S.cpu) {
      const p = ext('PHI2');
      if (p === 'osc') L.push(['warn', 'PHI2 runs at 10 MHz — far too fast to watch.']);
      else if (p === 'clock') L.push(S.clock.running ? ['ok', `Clock running at ${fmtHz()}.`] : ['info', 'Clock stopped. Press Step to advance one cycle.']);
      else if (isFloating('PHI2')) L.push(['warn', 'PHI2 is floating: stray noise clocks the processor now and then.']);
      else L.push(['bad', 'No clock on PHI2 — the processor cannot do anything.']);
      for (const n of ['RDY', 'IRQB', 'NMIB', 'BE', 'SOB', 'RESB'])
        if (isFloating(n)) L.push(['warn', `${n} is floating — the processor is reacting to noise on it.`]);
      if (connLevel(ext('RDY')) === 0) L.push(['bad', 'RDY is low: the processor is halted.']);
      if (connLevel(ext('BE')) === 0) L.push(['bad', 'BE is low: the processor has let go of its address and data buses.']);
      if (connLevel(ext('RESB')) === 0) L.push(['info', 'RESB is low: the processor is held in reset.']);
      if (connLevel(ext('IRQB')) === 0) L.push(['warn', 'IRQB is low: an interrupt is always being requested.']);
      if (S.cpu.stopped) L.push(['bad', 'The processor executed STP ($DB) and stopped. Only a reset wakes it.']);
      if (S.cpu.waiting) L.push(['warn', 'The processor executed WAI ($CB) and is waiting for an interrupt.']);
    }
    if (BB.chipPlaced() && BB.pinConnected('NC')) L.push(['warn', 'Something is connected to NC (pin 35). The datasheet says to leave it alone.']);
    const anyArd = [...SKETCH_ADDR, ...SKETCH_DATA, 3, 2].some(BB.ardConnected);
    if (anyArd && !BB.ardGround()) L.push(['warn', 'The Arduino\'s ground isn\'t connected to the breadboard\'s ground, so its readings are meaningless.']);
    if (anyArd && !BB.ardClockMode()) L.push(['info', 'Arduino sketch is looping freely (clock not wired to pin 2).']);
    return L;
  }
  function renderStatus() {
    const L = statusLines();
    const sig = JSON.stringify(L);
    if (sig === statusSig) return;
    statusSig = sig;
    $('#status').innerHTML = L.map(([k, t]) => `<li class="${k}">${t}</li>`).join('');
  }

  // ----------------------------------------------------------- missions
  const G = {
    ext, probed, S, get st() { return S.stats; }, fullLogging, outputsSafe,
    chip: () => BB.chipPlaced(), ohms: BB.weakOhms, hasLed: BB.hasLed, hasButtonToGnd: BB.hasButtonToGnd,
    railPowered: BB.railPowered, ardGround: BB.ardGround, pinConnected: BB.pinConnected,
  };
  let missionSig = '';
  const objectiveStates = () => { const m = MISSIONS[S.mission]; return m ? m.objectives.map(o => !!o.check(G)) : []; };
  function checkMission() {
    const m = MISSIONS[S.mission];
    const st = objectiveStates();
    const notice = m && m.notice ? m.notice(G) : null;
    const sig = S.mission + ':' + st.join(',') + ':' + (S.hintLevel[m && m.id] || 0) + JSON.stringify(S.quiz) + (notice || '');
    if (sig !== missionSig) { missionSig = sig; renderMission(st, notice); }
    if (m && !S.completing && st.every(Boolean)) {
      S.completing = true;
      setTimeout(() => {
        S.completing = false;
        toast(`Mission complete: ${m.title}`);
        S.mission++;
        S.stats = freshStats();
        save();
        renderProgress();
        if (S.mission >= MISSIONS.length) stageComplete();
      }, 900);
    }
  }

  function renderProgress() {
    $('#progress').innerHTML = MISSIONS.map((m, i) =>
      `<span class="dot ${i < S.mission ? 'done' : i === S.mission ? 'cur' : ''}" title="${i + 1}. ${m.title}"></span>`).join('');
  }

  function renderMission(states, notice) {
    const el = $('#mission');
    const m = MISSIONS[S.mission];
    if (!m) {
      el.innerHTML = `<div class="stage-done">
        <div class="kicker">Stage 1 complete</div>
        <h2>It's alive — sort of.</h2>
        <p>The processor powers up, resets, reads its reset vector, and executes instructions. Right now the only
        instruction it can ever get is the <code>NOP</code> you hard-wired with eight resistors.</p>
        <p>Next up, a ROM chip the processor can fetch real instructions from — on the road to printing "Hello, world".</p>
        <ul class="objectives">${STAGES.map(s => `<li class="${s.locked ? 'locked' : 'ok'}"><span class="box"></span><span>Stage ${s.id}: ${s.name}${s.locked ? ' — coming soon' : ''}</span></li>`).join('')}</ul>
        <button class="btn" id="btnReplay">Replay stage 1</button></div>`;
      $('#btnReplay').addEventListener('click', restartStage);
      return;
    }
    const shown = S.hintLevel[m.id] || 0;
    let h = `<div class="kicker">Mission ${S.mission + 1} of ${MISSIONS.length}</div><h2>${m.title}</h2><div class="story">${m.story}</div>`;
    if (m.quiz) {
      h += '<div class="quiz">';
      for (const q of m.quiz) {
        h += `<div class="q">${q.q}</div><div class="opts">`;
        q.options.forEach((o, i) => {
          const picked = S.quiz[q.id] === i;
          h += `<button class="btn opt ${picked ? (i === q.answer ? 'right' : 'wrong') : ''}" data-q="${q.id}" data-i="${i}">${o}</button>`;
        });
        h += '</div>';
      }
      h += '</div>';
    }
    if (notice) h += `<div class="notice">${notice}</div>`;
    h += `<ul class="objectives">${m.objectives.map((o, i) => `<li class="${states[i] ? 'ok' : ''}"><span class="box"></span><span>${o.text}</span></li>`).join('')}</ul>`;
    h += `<div class="hints">${m.hints.slice(0, shown).map(t => `<div class="hint">${t}</div>`).join('')}`;
    if (shown < m.hints.length) h += `<button class="btn small" id="btnHint">${shown ? 'Another hint' : 'Show a hint'}</button>`;
    h += '</div>';
    el.innerHTML = h;
    const hb = $('#btnHint');
    if (hb) hb.addEventListener('click', () => { S.hintLevel[m.id] = shown + 1; save(); });
    el.querySelectorAll('[data-q]').forEach(b => b.addEventListener('click', () => { S.quiz[b.dataset.q] = +b.dataset.i; save(); }));
  }

  function stageComplete() {
    showModal(`<h2>Stage 1 complete 🎉</h2>
      <p>From a bare chip to a processor you can watch fetching and executing instructions, one clock pulse at a time:</p>
      <ul><li>Power, input pins tied off, a static clock you can single-step, and a reset button.</li>
      <li>An Arduino logging every bus cycle: address, read/write, data.</li>
      <li>The seven-cycle reset sequence, ending with the vector at <code>$FFFC</code>/<code>$FFFD</code>.</li>
      <li><code>$EA</code> = <code>NOP</code>, two cycles each — your first "program".</li></ul>
      <p class="muted">Stage 2 — a ROM full of real instructions — is coming next.</p>
      <div class="modal-actions"><button class="btn primary" data-close>Keep tinkering</button></div>`);
  }

  function restartStage() {
    if (!confirm('Restart stage 1? This empties the breadboard and clears your mission progress.')) return;
    Object.assign(S, { mission: 0, quiz: {}, hintLevel: {}, powered: false, fried: false, cpu: null, bus: null, serial: [], serialDirty: true, hist: [], histDirty: true });
    S.clock.running = false; S.clock.level = 0;
    S.stats = freshStats();
    BB.clear();
    save(); hideModal(); renderAll();
  }

  // ------------------------------------------------------ opcode matrix
  function showMatrix() {
    let h = '<h2>W65C02S opcode matrix</h2><p class="muted small">Row = high hex digit, column = low hex digit. Click a cell for details.</p><table class="matrix"><tr><th></th>';
    for (let lo = 0; lo < 16; lo++) h += `<th>${lo.toString(16).toUpperCase()}</th>`;
    h += '</tr>';
    for (let hi = 0; hi < 16; hi++) {
      h += `<tr><th>${hi.toString(16).toUpperCase()}</th>`;
      for (let lo = 0; lo < 16; lo++) {
        const op = hi * 16 + lo, o = OPS[op];
        h += o.undef ? `<td class="undef" data-op="${op}">—</td>` : `<td data-op="${op}">${o.mn}<small>${MODE_INFO[o.mode][0]}</small></td>`;
      }
      h += '</tr>';
    }
    h += '</table><div class="matrix-info" id="matrixInfo">Pick an opcode.</div><div class="modal-actions"><button class="btn" data-close>Close</button></div>';
    showModal(h);
    document.querySelectorAll('.matrix td').forEach(td => td.addEventListener('click', () => {
      document.querySelectorAll('.matrix td.sel').forEach(x => x.classList.remove('sel'));
      td.classList.add('sel');
      const op = +td.dataset.op, o = OPS[op];
      const code = '$' + hex(op, 2).toUpperCase();
      if (o.undef) { $('#matrixInfo').innerHTML = `<b>${code}</b> — reserved. On the W65C02S it behaves as a NOP.`; return; }
      const [short, long] = MODE_INFO[o.mode];
      let cyc = baseCycles(op) + ' cycles';
      if (o.mode === 'rel') cyc = '2 cycles (+1 if the branch is taken)';
      if (o.mode === 'zpr') cyc = '5 cycles (+1 if the branch is taken)';
      $('#matrixInfo').innerHTML = `<b>${code} · ${o.mn}</b> — addressing mode <b>${long}</b> (<code>${short}</code>), ${cyc}.<br>${MNEMONIC_INFO[o.mn] || ''}`;
    }));
  }

  // -------------------------------------------------------- modal/toast
  function showModal(html) {
    $('#modalCard').innerHTML = html;
    $('#modal').classList.remove('hidden');
    $('#modalCard').querySelectorAll('[data-close]').forEach(b => b.addEventListener('click', hideModal));
  }
  function hideModal() { $('#modal').classList.add('hidden'); }
  $('#modal').addEventListener('click', e => { if (e.target.id === 'modal') hideModal(); });
  document.addEventListener('keydown', e => { if (e.key === 'Escape') hideModal(); });
  function toast(msg, kind) {
    const t = document.createElement('div');
    t.className = 'toast ' + (kind || '');
    t.textContent = msg;
    $('#toasts').appendChild(t);
    setTimeout(() => t.remove(), 3200);
  }

  // -------------------------------------------------------------- bench
  $('#btnPower').addEventListener('click', () => {
    if (S.fried) { toast('Replace the fried chip first.', 'warn'); return; }
    S.powered = !S.powered;
    if (S.powered) checkHazards();
  });
  $('#btnRun').addEventListener('click', () => {
    S.clock.running = !S.clock.running;
    if (!S.clock.running) { S.clock.level = 0; S.clock.phase = 0; }
  });
  $('#btnStep').addEventListener('click', () => {
    if (S.clock.running) return;
    risingEdge(true);
    setTimeout(() => { if (!S.clock.running) S.clock.level = 0; }, 140);
  });
  const speed = $('#speed');
  speed.addEventListener('input', () => { S.speed = +speed.value; $('#speedLabel').textContent = fmtHz(); save(); });
  $('#btnReplace').addEventListener('click', () => { S.fried = false; BB.refreshChip(); renderAll(); toast('Fresh chip seated in the breadboard.'); });
  $('#btnClear').addEventListener('click', () => { S.serial = []; S.serialDirty = true; });
  $('#btnMatrix').addEventListener('click', showMatrix);
  $('#btnRestart').addEventListener('click', restartStage);
  $('#btnClearBoard').addEventListener('click', () => {
    if (!confirm('Take everything off the breadboard?')) return;
    S.powered = false; BB.clear();
  });
  window.addEventListener('resize', () => { S.histDirty = true; });

  function renderAll() {
    renderInspector(true);
    renderStatus();
    renderProgress();
    missionSig = '';
    S.histDirty = true;
    speed.value = S.speed;
    $('#speedLabel').textContent = fmtHz();
  }

  load();
  BB.init($('#bb'), {
    env: () => ({ powered: S.powered, clockLevel: S.clock.level, cpuOn: !!S.cpu, pinLevel, dispLevel, fried: S.fried }),
    onChange: () => { save(); checkHazards(); renderInspector(true); },
    onSelectPin: pin => { S.selected = pin; renderInspector(true); },
    onPress,
    toast,
  });
  if (savedModel) BB.setModel(savedModel);
  renderAll();
  requestAnimationFrame(frame);
})();
