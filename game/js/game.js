// 6502 Builder — Stage 1: wiring, bench, Arduino monitor, missions.
(function () {
  'use strict';

  const $ = s => document.querySelector(s);
  const SAVE_KEY = '6502builder.stage1.v1';
  const rnd = () => (Math.random() < 0.5 ? 1 : 0);
  const hex = (v, n) => v.toString(16).padStart(n, '0');

  const CONN = {
    none: { label: '—', long: 'Not connected', cls: 'c-none' },
    vcc: { label: '+5V', long: '+5 V (direct)', cls: 'c-vcc' },
    gnd: { label: 'GND', long: 'Ground (direct)', cls: 'c-gnd' },
    pu: { label: '1k↑5V', long: '1 kΩ resistor to +5 V', cls: 'c-pu' },
    pd: { label: '1k↓GND', long: '1 kΩ resistor to ground', cls: 'c-pd' },
    clock: { label: 'CLOCK', long: 'Clock module output', cls: 'c-clk' },
    osc: { label: '10MHz', long: '10 MHz crystal oscillator', cls: 'c-osc' },
    reset: { label: 'RESET', long: 'Reset circuit: 1 kΩ pull-up + button to ground', cls: 'c-rst' },
    led: { label: 'LED', long: 'LED + 220 Ω resistor to ground', cls: 'c-led' },
  };
  const CONN_ORDER = ['none', 'vcc', 'gnd', 'pu', 'pd', 'clock', 'osc', 'reset', 'led'];

  // ---------------------------------------------------------------- state
  const S = {
    wires: {}, probes: {}, mission: 0, friedCount: 0, speed: 23, quiz: {}, hintLevel: {},
    powered: false, fried: false, cpu: null, bus: null,
    clock: { running: false, phase: 0, level: 0 },
    resetHeld: false, resetLatch: false,
    noise: {}, nmiPrev: 1,
    serial: [], serialDirty: false, loopTimer: 0, oscWarned: false,
    stats: null, selected: 'VDD', completing: false,
    hist: [], histDirty: true,
  };
  const HIST = 32;
  const freshStats = () => ({
    ledEdges: 0, clockLines: 0, dataLines: 0, sawWrite: false,
    eaRun: 0, eaMax: 0, lastSync: null, countRun: 0, countMax: 0,
    rs: 0, rsLo: 0, rsVector: null, rsStartAddr: null, rsManual: false, rsManualDone: false,
  });
  S.stats = freshStats();

  function load() {
    try {
      const d = JSON.parse(localStorage.getItem(SAVE_KEY));
      if (d) Object.assign(S, {
        wires: d.wires || {}, probes: d.probes || {}, mission: d.mission || 0,
        friedCount: d.friedCount || 0, speed: d.speed ?? 23, quiz: d.quiz || {}, hintLevel: d.hintLevel || {},
      });
    } catch (e) { /* fresh start */ }
  }
  function save() {
    const { wires, probes, mission, friedCount, speed, quiz, hintLevel } = S;
    localStorage.setItem(SAVE_KEY, JSON.stringify({ wires, probes, mission, friedCount, speed, quiz, hintLevel }));
  }

  const w = n => S.wires[n] || 'none';
  const probed = n => !!S.probes[n];
  const anyProbe = () => Object.values(S.probes).some(Boolean);
  const fullLogging = () => ADDR_PINS.every(probed) && DATA_PINS.every(probed) && probed('PHI2') && probed('RWB');
  const outputsSafe = () => OUTPUT_PINS.every(n => !['vcc', 'gnd', 'clock', 'osc'].includes(w(n)));
  const hz = () => 0.5 * Math.pow(400, S.speed / 100);
  const fmtHz = () => { const h = hz(); return h < 10 ? h.toFixed(1) + ' Hz' : Math.round(h) + ' Hz'; };

  // --------------------------------------------------------- electricals
  function connLevel(c) {
    switch (c) {
      case 'vcc': case 'pu': return 1;
      case 'gnd': case 'pd': case 'led': return 0;
      case 'clock': return S.clock.level;
      case 'osc': return rnd();
      case 'reset': return (S.resetHeld || S.resetLatch) ? 0 : 1;
      default: return null; // floating
    }
  }
  function floatBit(n) {
    if (!(n in S.noise)) S.noise[n] = rnd();
    if (Math.random() < 0.12) S.noise[n] ^= 1;
    return S.noise[n];
  }
  const isFloating = n => connLevel(w(n)) === null;
  function inLevel(n) { const v = connLevel(w(n)); return v === null ? floatBit(n) : v; }
  const busEnabled = () => inLevel('BE') === 1;

  function readDataBus() {
    let v = 0;
    for (let i = 7; i >= 0; i--) { const l = connLevel(w('D' + i)); v = (v << 1) | (l === null ? rnd() : l); }
    return v;
  }

  const cpuPowered = () => S.powered && !S.fried && w('VDD') === 'vcc' && w('VSS') === 'gnd';
  function syncCpuPower() {
    if (cpuPowered() && !S.cpu) { S.cpu = new CPU(); S.nmiPrev = 1; S.bus = null; }
    if (!cpuPowered() && S.cpu) { S.cpu = null; S.bus = null; }
  }

  function checkHazards() {
    if (!S.powered || S.fried) return;
    const vdd = w('VDD'), vss = w('VSS');
    if (vdd === 'gnd' && vss === 'vcc')
      return fry('Reverse polarity! VDD was on ground and VSS on +5 V, so current flowed backwards through the chip.');
    if (vdd === 'vcc' && vss === 'gnd') {
      for (const n of OUTPUT_PINS) {
        const c = w(n);
        if (['vcc', 'gnd', 'clock', 'osc'].includes(c))
          return fry(`<b>${n}</b> is an <b>output</b>, but it was wired directly to ${CONN[c].long.toLowerCase()}. ` +
            `The processor drove the pin one way while your wire forced it the other, and something had to give. ` +
            `Outputs you don't need can simply be left unconnected.`);
      }
    }
  }

  function fry(msg) {
    S.fried = true; S.powered = false; S.cpu = null; S.bus = null;
    S.friedCount++; save();
    renderAll();
    const chip = document.querySelector('.chip');
    if (chip) {
      const smoke = document.createElement('div');
      smoke.className = 'smoke';
      for (let i = 0; i < 7; i++) {
        const s = document.createElement('span');
        s.style.setProperty('--dx', (Math.random() * 120 - 60) + 'px');
        s.style.animationDelay = (i * 0.12) + 's';
        smoke.appendChild(s);
      }
      chip.appendChild(smoke);
      setTimeout(() => smoke.remove(), 3200);
    }
    showModal(`<h2>💨 Magic smoke</h2><p>${msg}</p>
      <p class="muted">Chips fried so far: ${S.friedCount}. Luckily you have spares.</p>
      <div class="modal-actions"><button class="btn primary" data-close>OK — let me fix it</button></div>`);
  }

  // ------------------------------------------------------------ CPU edge
  function cpuEdge(manual) {
    if (!S.cpu) return;
    const nmi = inLevel('NMIB');
    const nmiEdge = S.nmiPrev === 1 && nmi === 0;
    S.nmiPrev = nmi;
    const env = { res: inLevel('RESB'), rdy: inLevel('RDY'), irq: inLevel('IRQB'), nmiEdge, readBus: readDataBus };
    S.resetLatch = false;
    const cyc = S.cpu.edge(env);
    S.bus = cyc;

    if (cyc.rw === 'w' && busEnabled()) {
      for (let i = 0; i < 8; i++) {
        const c = w('D' + i), bit = (cyc.d >> i) & 1;
        if ((c === 'vcc' && !bit) || (c === 'gnd' && bit) || c === 'clock' || c === 'osc') {
          fry(`The processor <b>wrote</b> $${hex(cyc.d, 2).toUpperCase()} to address $${hex(cyc.a, 4).toUpperCase()}, ` +
            `driving <b>D${i}</b> ${bit ? 'high' : 'low'} — but D${i} was wired directly to ${CONN[c].long.toLowerCase()}. ` +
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

  function trackStats(cyc, manual) {
    const st = S.stats;
    if (['A0', 'A1', 'A2', 'A3', 'A4'].every(p => w(p) === 'led')) st.ledEdges++;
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
  function arduinoLine() {
    const aP = ADDR_PINS.some(probed), dP = DATA_PINS.some(probed), rwP = probed('RWB');
    if (!aP && !dP && !rwP) return null;
    const on = !!S.cpu, b = S.bus, be = on && busEnabled();
    let addr = 0, abits = '';
    for (let i = 15; i >= 0; i--) {
      let bit;
      if (!probed('A' + i)) bit = rnd();          // unconnected Arduino input: noise
      else if (!on) bit = 0;                     // unpowered chip
      else if (!be) bit = rnd();                 // bus released: floating
      else bit = b ? (b.a >> i) & 1 : 0;
      abits += bit; addr = (addr << 1) | bit;
    }
    const dval = on && b ? b.d : readDataBus();
    let dbits = '', data = 0;
    for (let i = 7; i >= 0; i--) {
      const bit = probed('D' + i) ? (dval >> i) & 1 : rnd();
      dbits += bit; data = (data << 1) | bit;
    }
    let rw;
    if (!rwP) rw = rnd() ? 'r' : 'W';
    else if (!on) rw = 'W';
    else if (!be) rw = rnd() ? 'r' : 'W';
    else rw = b && b.rw === 'w' ? 'W' : 'r';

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
  function phi2Edge(manual) {
    cpuEdge(manual);
    if (probed('PHI2')) {
      const line = arduinoLine();
      if (line) {
        printLine(line);
        if (ADDR_PINS.every(probed)) S.stats.clockLines++;
        if (fullLogging()) S.stats.dataLines++;
      }
    }
  }
  function risingEdge(manual) {
    S.clock.level = 1;
    if (w('PHI2') === 'clock') phi2Edge(manual);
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

    const p2 = w('PHI2');
    if (p2 === 'osc') {
      if (S.cpu) for (let i = 0; i < 1500 && S.cpu; i++) cpuEdge(false);
      if (probed('PHI2')) {
        if (!S.oscWarned) { printLine('!! clock interrupts arriving ten million times a second — the Arduino cannot keep up'); S.oscWarned = true; }
        for (let k = 0; k < 3; k++) { const l = arduinoLine(); if (l) printLine(l.slice(0, (Math.random() * l.length) | 0) + '¿¿'); }
      }
    } else S.oscWarned = false;
    if (isFloating('PHI2') && S.powered && Math.random() < 0.04) phi2Edge(false);

    if (!probed('PHI2') && anyProbe()) {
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
    if (n === 'VDD' || n === 'VSS') return connLevel(w(n));
    if (w(n) === 'osc') return 'osc';
    if (info.dir === 'in' || info.dir === 'nc') return connLevel(w(n));
    if (!S.cpu) return info.dir === 'io' ? connLevel(w(n)) : 0;
    if (w('PHI2') === 'osc') return 'osc';
    const b = S.bus, be = busEnabled();
    if (n[0] === 'A') return be && b ? (b.a >> +n.slice(1)) & 1 : null;
    if (n[0] === 'D') return b ? (b.d >> +n.slice(1)) & 1 : connLevel(w(n));
    switch (n) {
      case 'RWB': return be ? (b && b.rw === 'w' ? 0 : 1) : null;
      case 'SYNC': return b && b.sync ? 1 : 0;
      case 'VPB': return b && b.vec ? 0 : 1;
      case 'MLB': return b && b.lock ? 0 : 1;
      case 'PHI2O': return connLevel(w('PHI2'));
      case 'PHI1O': { const l = connLevel(w('PHI2')); return l === null ? null : 1 - l; }
    }
    return null;
  }
  const levelText = l => l === 1 ? 'HIGH' : l === 0 ? 'LOW' : l === 'osc' ? 'toggling at 10 MHz' : 'floating';

  // -------------------------------------------------------------- board
  const slotEls = {}, lblEls = {};
  function renderBoard() {
    const slot = n => `<div class="slot" data-pin="${n}"><span class="probe-tag off"></span><button class="conn"></button><span class="leg"></span></div>`;
    const lbl = (n, i, side) => side === 'L'
      ? `<div class="lbl" data-pin="${n}"><b>${i}</b>${n}</div>`
      : `<div class="lbl" data-pin="${n}">${n}<b>${i}</b></div>`;
    const left = [], right = [], ll = [], rl = [];
    for (let i = 1; i <= 20; i++) { const n = PIN_NAMES[i - 1]; left.push(slot(n)); ll.push(lbl(n, i, 'L')); }
    for (let i = 40; i >= 21; i--) { const n = PIN_NAMES[i - 1]; right.push(slot(n)); rl.push(lbl(n, i, 'R')); }
    $('#board').innerHTML = `
      <div class="circ-holder" id="circL"></div>
      <div class="pins-col left">${left.join('')}</div>
      <div class="chip ${S.fried ? 'fried' : ''}">
        <div class="notch"></div><div class="dot1"></div>
        <div class="lbls left">${ll.join('')}</div>
        <div class="face">WDC<br>W65C02S6TPG-14<small>8-BIT MICROPROCESSOR · 8903</small></div>
        <div class="lbls right">${rl.join('')}</div>
      </div>
      <div class="pins-col right">${right.join('')}</div>
      <div class="circ-holder" id="circR"></div>`;
    document.querySelectorAll('.slot').forEach(el => {
      const n = el.dataset.pin;
      slotEls[n] = { el, conn: el.querySelector('.conn'), probe: el.querySelector('.probe-tag') };
      el.querySelector('.conn').addEventListener('click', e => { e.stopPropagation(); select(n); openPopover(n, e.currentTarget); });
    });
    document.querySelectorAll('.lbl').forEach(el => {
      lblEls[el.dataset.pin] = el;
      el.addEventListener('click', e => { e.stopPropagation(); select(el.dataset.pin); });
    });
    updateBoard();
  }

  function updateBoard() {
    for (const n of PIN_NAMES) {
      const s = slotEls[n]; if (!s) continue;
      const c = w(n);
      s.conn.className = 'conn ' + CONN[c].cls;
      s.conn.innerHTML = c === 'led' ? `<span class="ledbulb"></span>LED` : CONN[c].label;
      s.conn.title = `Pin ${PIN_NAMES.indexOf(n) + 1} ${n}: ${CONN[c].long}`;
      s.ledBulb = s.conn.querySelector('.ledbulb');
      s.leg = s.el.querySelector('.leg');
      if (probed(n)) { s.probe.textContent = 'D' + ARDUINO_PIN[n]; s.probe.classList.remove('off'); s.probe.title = `Wired to Arduino pin ${ARDUINO_PIN[n]}`; }
      else s.probe.classList.add('off');
      s.el.classList.toggle('sel', n === S.selected);
      lblEls[n].classList.toggle('sel', n === S.selected);
    }
    const chip = document.querySelector('.chip');
    if (chip) chip.classList.toggle('fried', S.fried);
    const [cl, cr] = Circuit.build(w);
    $('#circL').innerHTML = cl;
    $('#circR').innerHTML = cr;
    Circuit.bind($('#board'));
  }

  // What a wire on this pin carries right now, as shown on screen.
  function dispLevel(n) {
    if (!S.powered) return w(n) === 'none' ? null : (w(n) === 'clock' ? S.clock.level : 0);
    return pinLevel(n);
  }

  function busInfo() {
    const on = !!S.cpu, b = S.bus, be = on && connLevel(w('BE')) !== 0 && !isFloating('BE');
    const a = [], d = [];
    for (let i = 15; i >= 0; i--) a.push(!S.powered ? 0 : !on ? 0 : !be ? null : b ? (b.a >> i) & 1 : 0);
    const dv = on && b ? b.d : S.powered ? readDataBusStable() : 0;
    for (let i = 7; i >= 0; i--) d.push(dv === null ? null : (dv >> i) & 1);
    return {
      a, d,
      aHex: a.includes(null) ? '$????' : '$' + hex(a.reduce((v, x) => (v << 1) | x, 0), 4).toUpperCase(),
      dHex: d.includes(null) ? '$??' : '$' + hex(d.reduce((v, x) => (v << 1) | (x || 0), 0), 2).toUpperCase(),
      dir: on && be && b ? b.rw : null,
      ctrl: ['PHI2', 'RESB', 'RDY', 'IRQB', 'NMIB', 'BE', 'RWB', 'SYNC', 'VPB'].map(n => [n, dispLevel(n)]),
    };
  }
  // Data bus value for display, without re-rolling noise on floating lines every frame.
  function readDataBusStable() {
    let v = 0;
    for (let i = 7; i >= 0; i--) { const l = connLevel(w('D' + i)); if (l === null) return null; v = (v << 1) | l; }
    return v;
  }

  function renderLive() {
    for (const n of PIN_NAMES) {
      const s = slotEls[n];
      if (!s) continue;
      const l = dispLevel(n);
      const k = l === 1 ? '1' : l === 0 ? '0' : l === 'osc' ? 'osc' : 'z';
      if (s.leg.dataset.lv !== k) s.leg.dataset.lv = k;
      if (!s.ledBulb) continue;
      s.ledBulb.classList.toggle('on', l === 1);
      s.ledBulb.classList.toggle('dim', l === 'osc');
    }
    Circuit.update(dispLevel, S.powered, S.resetHeld);
    Circuit.updateBuses(busInfo());
    if (S.histDirty) { S.histDirty = false; Circuit.drawWave($('#wave'), S.hist, HIST); }
    $('#clockLed').classList.toggle('on', S.clock.level === 1);
    $('#powerLed').classList.toggle('on', S.powered);
    $('#btnPower').classList.toggle('on', S.powered);
    const btnRun = $('#btnRun');
    btnRun.textContent = S.clock.running ? 'Stop' : 'Run';
    btnRun.classList.toggle('on', S.clock.running);
    $('#btnStep').disabled = S.clock.running;
    $('#btnReplace').disabled = !S.fried;
    $('#friedCount').textContent = S.friedCount ? `${S.friedCount} fried` : '';
    $('#btnReset').classList.toggle('down', S.resetHeld);
    if (S.serialDirty) {
      S.serialDirty = false;
      const pre = $('#serial');
      pre.textContent = S.serial.join('\n');
      if ($('#autoscroll').checked) pre.scrollTop = pre.scrollHeight;
    }
  }

  function select(n) {
    S.selected = n;
    updateBoard();
    renderInspector(true);
  }

  // ----------------------------------------------------------- popover
  const pop = $('#popover');
  let popPin = null;
  function openPopover(n, anchor) {
    if (popPin === n && !pop.classList.contains('hidden')) return closePopover();
    popPin = n;
    const info = PIN_INFO[n], num = PIN_NAMES.indexOf(n) + 1;
    let h = `<div class="pop-head"><b>Pin ${num} · ${n}</b><span class="tag ${info.dir}">${DIR_LABEL[info.dir]}</span></div><div class="pop-opts">`;
    for (const c of CONN_ORDER)
      h += `<button class="opt ${CONN[c].cls} ${w(n) === c ? 'sel' : ''}" data-c="${c}"><span class="sw"></span>${CONN[c].long}</button>`;
    h += '</div>';
    if (ARDUINO_PIN[n] !== undefined) {
      h += `<label class="probe-opt"><input type="checkbox" id="popProbe" ${probed(n) ? 'checked' : ''}> Also wire to Arduino pin ${ARDUINO_PIN[n]}</label>`;
      const grp = n[0] === 'A' && n !== 'A' ? ADDR_PINS : n[0] === 'D' ? DATA_PINS : null;
      if (grp) {
        const label = grp === ADDR_PINS ? 'A0–A15' : 'D0–D7';
        h += `<div class="bulk"><button class="btn small" data-bulk="1">Wire all ${label} to Arduino</button><button class="btn small" data-bulk="0">Unwire all</button></div>`;
      }
    }
    pop.innerHTML = h;
    pop.classList.remove('hidden');
    const r = anchor.getBoundingClientRect(), pr = pop.getBoundingClientRect();
    let x = r.left < window.innerWidth / 2 ? r.right + 8 : r.left - pr.width - 8;
    x = Math.max(8, Math.min(x, window.innerWidth - pr.width - 8));
    const y = Math.max(8, Math.min(r.top - 40, window.innerHeight - pr.height - 8));
    pop.style.left = x + 'px'; pop.style.top = y + 'px';

    pop.querySelectorAll('.opt').forEach(b => b.addEventListener('click', () => { setWire(n, b.dataset.c); closePopover(); }));
    const cb = pop.querySelector('#popProbe');
    if (cb) cb.addEventListener('change', () => { S.probes[n] = cb.checked; save(); updateBoard(); });
    pop.querySelectorAll('[data-bulk]').forEach(b => b.addEventListener('click', () => {
      const grp = n[0] === 'A' ? ADDR_PINS : DATA_PINS;
      grp.forEach(p => { S.probes[p] = b.dataset.bulk === '1'; });
      save(); updateBoard(); closePopover();
    }));
  }
  function closePopover() { pop.classList.add('hidden'); popPin = null; }
  document.addEventListener('click', e => { if (!pop.contains(e.target)) closePopover(); });
  document.addEventListener('keydown', e => { if (e.key === 'Escape') { closePopover(); hideModal(); } });

  function setWire(n, c) {
    if (c === 'none') delete S.wires[n]; else S.wires[n] = c;
    save(); updateBoard(); renderInspector(true); checkHazards();
  }

  // ---------------------------------------------------------- inspector
  let inspSig = '';
  function renderInspector(force) {
    const n = S.selected, info = PIN_INFO[n], num = PIN_NAMES.indexOf(n) + 1;
    const lvl = levelText(pinLevel(n));
    const sig = n + w(n) + probed(n) + lvl;
    if (!force && sig === inspSig) return;
    inspSig = sig;
    $('#inspector').innerHTML = `
      <div class="panel-title">Datasheet</div>
      <h3>Pin ${num} · ${n} <span class="tag ${info.dir}">${DIR_LABEL[info.dir]}</span></h3>
      <div class="muted small">${info.title}</div>
      <p>${info.desc}</p>
      <div class="meta">
        <span>Wired to</span><b>${CONN[w(n)].long}</b>
        <span>Arduino</span><b>${ARDUINO_PIN[n] === undefined ? '—' : probed(n) ? 'pin ' + ARDUINO_PIN[n] : 'not wired (pin ' + ARDUINO_PIN[n] + ' reserved)'}</b>
        <span>Level now</span><b>${lvl}</b>
      </div>`;
  }

  // ------------------------------------------------------------- status
  let statusSig = '';
  function statusLines() {
    const L = [];
    if (S.fried) return [['bad', 'The chip is fried. Fix the wiring, then replace it on the bench.']];
    if (!S.powered) L.push(['info', 'Bench power is off.']);
    else if (!S.cpu) L.push(['bad', 'The chip has no power: VDD must go to +5 V and VSS to ground.']);
    if (S.cpu) {
      const p = w('PHI2');
      if (p === 'osc') L.push(['warn', 'PHI2 runs at 10 MHz — far too fast to watch.']);
      else if (p === 'clock') L.push(S.clock.running ? ['ok', `Clock running at ${fmtHz()}.`] : ['info', 'Clock stopped. Press Step to advance one cycle.']);
      else if (isFloating('PHI2')) L.push(['warn', 'PHI2 is floating: stray noise clocks the processor now and then.']);
      else L.push(['bad', 'No clock on PHI2 — the processor cannot do anything.']);
      for (const n of ['RDY', 'IRQB', 'NMIB', 'BE', 'SOB', 'RESB'])
        if (isFloating(n)) L.push(['warn', `${n} is floating — the processor is reacting to noise on it.`]);
      if (connLevel(w('RDY')) === 0) L.push(['bad', 'RDY is low: the processor is halted.']);
      if (connLevel(w('BE')) === 0) L.push(['bad', 'BE is low: the processor has let go of its address and data buses.']);
      if (['gnd', 'pd', 'led'].includes(w('RESB'))) L.push(['bad', 'RESB is held low: the processor is stuck in reset.']);
      if (['gnd', 'pd', 'led'].includes(w('IRQB'))) L.push(['warn', 'IRQB is held low: an interrupt is always being requested.']);
      if (S.cpu.stopped) L.push(['bad', 'The processor executed STP ($DB) and stopped. Only a reset wakes it.']);
      if (S.cpu.waiting) L.push(['warn', 'The processor executed WAI ($CB) and is waiting for an interrupt.']);
      if (S.resetHeld) L.push(['info', 'Reset button held down.']);
    }
    if (w('NC') !== 'none') L.push(['warn', 'Something is connected to NC (pin 35). The datasheet says to leave it alone.']);
    if (anyProbe() && !probed('PHI2')) L.push(['info', 'Arduino sketch is looping freely (clock not wired to pin 2).']);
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
  const G = { w, probed, S, get st() { return S.stats; }, fullLogging, outputsSafe };
  let missionSig = '';
  function objectiveStates() {
    const m = MISSIONS[S.mission];
    return m ? m.objectives.map(o => !!o.check(G)) : [];
  }
  function checkMission() {
    const m = MISSIONS[S.mission];
    const st = objectiveStates();
    const sig = S.mission + ':' + st.join(',') + ':' + (S.hintLevel[m && m.id] || 0) + JSON.stringify(S.quiz);
    if (sig !== missionSig) { missionSig = sig; renderMission(st); }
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

  function renderMission(states) {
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
    h += `<ul class="objectives">${m.objectives.map((o, i) => `<li class="${states[i] ? 'ok' : ''}"><span class="box"></span><span>${o.text}</span></li>`).join('')}</ul>`;
    h += `<div class="hints">${m.hints.slice(0, shown).map(t => `<div class="hint">${t}</div>`).join('')}`;
    if (shown < m.hints.length) h += `<button class="btn small" id="btnHint">${shown ? 'Another hint' : 'Show a hint'}</button>`;
    h += '</div>';
    el.innerHTML = h;
    const hb = $('#btnHint');
    if (hb) hb.addEventListener('click', () => { S.hintLevel[m.id] = shown + 1; save(); });
    el.querySelectorAll('[data-q]').forEach(b => b.addEventListener('click', () => {
      S.quiz[b.dataset.q] = +b.dataset.i; save();
    }));
  }

  function stageComplete() {
    showModal(`<h2>Stage 1 complete 🎉</h2>
      <p>From a bare chip to a processor you can watch fetching and executing instructions, one clock pulse at a time:</p>
      <ul><li>Power, input pins tied off, a static clock you can single-step, and a reset button.</li>
      <li>An Arduino logging every bus cycle: address, read/write, data.</li>
      <li>The reset sequence: seven cycles, then the vector at <code>$FFFC</code>/<code>$FFFD</code>.</li>
      <li><code>$EA</code> = <code>NOP</code>, two cycles each — your first "program".</li></ul>
      <p class="muted">Stage 2 — a ROM full of real instructions — is coming next.</p>
      <div class="modal-actions"><button class="btn primary" data-close>Keep tinkering</button></div>`);
  }

  function restartStage() {
    if (!confirm('Restart stage 1? This clears your wiring and mission progress.')) return;
    Object.assign(S, { wires: {}, probes: {}, mission: 0, quiz: {}, hintLevel: {}, powered: false, fried: false, cpu: null, bus: null, serial: [], serialDirty: true, hist: [], histDirty: true });
    S.clock.running = false; S.clock.level = 0;
    S.stats = freshStats();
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
  const rb = $('#btnReset');
  rb.addEventListener('pointerdown', () => { S.resetHeld = true; S.resetLatch = true; });
  ['pointerup', 'pointerleave', 'pointercancel'].forEach(ev => rb.addEventListener(ev, () => { S.resetHeld = false; }));
  $('#btnReplace').addEventListener('click', () => { S.fried = false; renderAll(); toast('Fresh chip seated in the breadboard.'); });
  $('#btnClear').addEventListener('click', () => { S.serial = []; S.serialDirty = true; });
  $('#btnMatrix').addEventListener('click', showMatrix);
  $('#btnRestart').addEventListener('click', restartStage);

  function renderAll() {
    renderBoard();
    renderInspector(true);
    renderStatus();
    renderProgress();
    missionSig = '';
    S.histDirty = true;
    speed.value = S.speed;
    $('#speedLabel').textContent = fmtHz();
  }

  window.addEventListener('resize', () => { S.histDirty = true; });

  load();
  renderAll();
  requestAnimationFrame(frame);
})();
