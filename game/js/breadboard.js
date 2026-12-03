// The breadboard: holes, strips, rails, off-board modules, parts you place,
// and the electrical analysis (which nets connect to what).
'use strict';

const BB = (function () {
  // ------------------------------------------------------------ geometry
  const P = 16, COLS = 50, X0 = 40, VBW = 864, VBH = 600;
  const colX = c => X0 + c * P;
  const ROW_Y = { tp: 116, tn: 132, a: 164, b: 180, c: 196, d: 212, e: 228, f: 288, g: 304, h: 320, i: 336, j: 352, bp: 384, bn: 400 };
  const TOP = ['a', 'b', 'c', 'd', 'e'], BOT = ['f', 'g', 'h', 'i', 'j'], RAILS = ['tp', 'tn', 'bp', 'bn'];
  const ROWS = [...RAILS, ...TOP, ...BOT];
  const RAIL_NAME = { tp: '+ rail (top)', tn: '− rail (top)', bp: '+ rail (bottom)', bn: '− rail (bottom)' };
  const CHIP_Y = 258;

  const WIRE_COLORS = { auto: null, red: '#d8423a', black: '#2b2b2b', blue: '#2f6fd0', yellow: '#e8c12e', green: '#2f9e4f', white: '#e6e6e6', orange: '#e57c22' };
  const RIBBON = ['#7a4b2a', '#d8423a', '#e57c22', '#e8c12e', '#2f9e4f', '#2f6fd0', '#8a5ad0', '#8a8a8a', '#e6e6e6', '#2b2b2b'];

  const TERMS = {
    'x:psu+': { x: 62, y: 62, label: '+5V', name: 'bench supply +5 V' },
    'x:psu-': { x: 118, y: 62, label: 'GND', name: 'bench supply ground' },
    'x:clk': { x: 350, y: 62, label: 'CLK', name: 'clock module output' },
    'x:osc': { x: 430, y: 88, label: 'OUT', name: '10 MHz oscillator output' },
    'x:a2': { x: 336, y: 482, label: '2', name: 'Arduino pin 2 (interrupt)' },
    'x:a3': { x: 360, y: 482, label: '3', name: 'Arduino pin 3' },
    'x:agnd': { x: 336, y: 540, label: 'GND', name: 'Arduino ground' },
  };
  for (let k = 0; k < 16; k++) {
    TERMS['x:a' + (22 + 2 * k)] = { x: 432 + k * 24, y: 482, label: String(22 + 2 * k), name: `Arduino pin ${22 + 2 * k}` };
    TERMS['x:a' + (23 + 2 * k)] = { x: 432 + k * 24, y: 506, label: String(23 + 2 * k), name: `Arduino pin ${23 + 2 * k}`, below: true };
  }

  const isBoard = t => !t.startsWith('x:');
  const parseHole = t => { const [r, c] = t.split(':'); return { row: r, col: +c }; };
  function pos(t) {
    if (!isBoard(t)) return TERMS[t];
    const { row, col } = parseHole(t);
    return { x: colX(col), y: ROW_Y[row] };
  }
  function nodeOf(t) {
    if (!isBoard(t)) return t;
    const { row, col } = parseHole(t);
    if (RAILS.includes(row)) return 'R' + row;
    return (TOP.includes(row) ? 'T' : 'B') + col;
  }
  function holesOfNode(n) {
    if (n.startsWith('x:')) return [n];
    if (n[0] === 'R') { const r = n.slice(1); return Array.from({ length: COLS }, (_, c) => `${r}:${c}`); }
    const col = +n.slice(1);
    return (n[0] === 'T' ? TOP : BOT).map(r => `${r}:${col}`);
  }
  function holeName(t) {
    if (!isBoard(t)) return TERMS[t].name;
    const { row, col } = parseHole(t);
    if (RAILS.includes(row)) return RAIL_NAME[row];
    return `hole ${row}${col + 1}`;
  }
  // Pin p of the chip whose pin 1 sits at row f, column c0.
  const pinTerm = (p, c0) => (p <= 20 ? `f:${c0 + p - 1}` : `e:${c0 + 40 - p}`);

  // --------------------------------------------------------------- model
  const STOCK = { chip: 1, res1k: 12, res220: 6, led: 6, btn: 2 };
  let M = { chip: null, parts: [], nextId: 1 };
  let hooks = null, svg = null;
  let tool = 'select', wireColor = 'auto', pending = null, hover = null, mouse = null;
  let A = null; // current analysis
  let pressed = new Set();

  const kindOf = p => p.kind === 'res' ? (p.ohms === 1000 ? 'res1k' : 'res220') : p.kind;
  const used = k => k === 'chip' ? (M.chip ? 1 : 0) : M.parts.filter(p => kindOf(p) === k).length;
  const left = k => STOCK[k] - used(k);

  function occupancy() {
    const occ = new Map();
    if (M.chip) for (let p = 1; p <= 40; p++) occ.set(pinTerm(p, M.chip.c0), 'chip');
    for (const p of M.parts) for (const t of [p.a, p.b]) if (isBoard(t)) occ.set(t, p.id);
    return occ;
  }

  // ------------------------------------------------------------ analysis
  function analyze() {
    const parent = new Map();
    const find = x => {
      if (!parent.has(x)) parent.set(x, x);
      let r = x;
      while (parent.get(r) !== r) r = parent.get(r);
      while (parent.get(x) !== r) { const n = parent.get(x); parent.set(x, r); x = n; }
      return r;
    };
    const union = (a, b) => { const ra = find(a), rb = find(b); if (ra !== rb) parent.set(ra, rb); };

    for (const p of M.parts) {
      if (p.kind === 'wire') union(nodeOf(p.a), nodeOf(p.b));
      if (p.kind === 'btn' && pressed.has(p.id)) union(nodeOf(p.a), nodeOf(p.b));
    }
    const strong = new Map();
    const addStrong = (node, kind) => {
      const r = find(node), cur = strong.get(r);
      strong.set(r, !cur || cur === kind ? kind : 'short');
    };
    addStrong('x:psu+', 'vcc'); addStrong('x:psu-', 'gnd'); addStrong('x:agnd', 'gnd');
    addStrong('x:clk', 'clock'); addStrong('x:osc', 'osc');

    // How many distinct nodes each net holds (an Arduino pin alone in its net is unconnected).
    const size = new Map();
    const nodes = new Set([...parent.keys()]);
    for (const t of Object.keys(TERMS)) nodes.add(t);
    for (const p of M.parts) { nodes.add(nodeOf(p.a)); nodes.add(nodeOf(p.b)); }
    const pinRoot = {}, pinsIn = new Map();
    if (M.chip) PIN_NAMES.forEach((name, i) => {
      const n = nodeOf(pinTerm(i + 1, M.chip.c0));
      nodes.add(n);
      const r = find(n);
      pinRoot[name] = r;
      (pinsIn.get(r) || pinsIn.set(r, []).get(r)).push(name);
    });
    for (const n of nodes) { const r = find(n); size.set(r, (size.get(r) || 0) + 1); }
    // Parts touching a net also count as "something connected".
    const touched = new Set();
    for (const p of M.parts) { touched.add(find(nodeOf(p.a))); touched.add(find(nodeOf(p.b))); }

    // Resistors: adjacency between nets, and weak pulls to the rails.
    const resAdj = new Map(), weak = new Map();
    const addAdj = (r, o, ohms) => (resAdj.get(r) || resAdj.set(r, []).get(r)).push([o, ohms]);
    for (const p of M.parts) {
      if (p.kind !== 'res') continue;
      const ra = find(nodeOf(p.a)), rb = find(nodeOf(p.b));
      if (ra === rb) continue;
      addAdj(ra, rb, p.ohms); addAdj(rb, ra, p.ohms);
      for (const [x, y] of [[ra, rb], [rb, ra]]) {
        const s = strong.get(y);
        if (!strong.get(x) && (s === 'vcc' || s === 'gnd')) {
          const w = weak.get(x) || weak.set(x, { up: 0, down: 0 }).get(x);
          if (s === 'vcc') w.up = p.ohms; else w.down = p.ohms;
        }
      }
    }
    const ext = {};
    for (const name of PIN_NAMES) {
      const r = pinRoot[name];
      if (r === undefined) { ext[name] = 'none'; continue; }
      const s = strong.get(r);
      if (s) { ext[name] = s; continue; }
      const w = weak.get(r);
      ext[name] = w ? (w.up && !w.down ? 'pu' : w.down && !w.up ? 'pd' : 'div') : 'none';
    }
    A = { find, strong, weak, size, touched, pinRoot, pinsIn, resAdj, ext, rootOf: t => find(nodeOf(t)) };
    driveCache.clear();
  }

  // Level on a net right now: {lv: 1|0|'osc'|null, strong: bool}
  const driveCache = new Map();
  function strongDrive(r) {
    const s = A.strong.get(r), E = hooks.env();
    if (s === 'vcc') return { lv: E.powered ? 1 : 0 };
    if (s === 'gnd') return { lv: 0 };
    if (s === 'clock') return { lv: E.clockLevel };
    if (s === 'osc') return { lv: 'osc' };
    if (s === 'short') return { lv: null };
    const pins = A.pinsIn.get(r);
    if (pins && E.cpuOn) for (const p of pins) {
      const d = PIN_INFO[p].dir;
      if (d === 'out' || d === 'io') { const l = E.pinLevel(p); if (l === 0 || l === 1 || l === 'osc') return { lv: l }; }
    }
    return null;
  }
  function netDrive(r) {
    if (driveCache.has(r)) return driveCache.get(r);
    let d = strongDrive(r);
    if (d) d = { lv: d.lv, strong: true };
    else {
      const lv = [];
      for (const [o] of A.resAdj.get(r) || []) { const sd = strongDrive(o); if (sd && sd.lv !== null) lv.push(sd.lv); }
      d = { lv: lv.length && lv.every(x => x === lv[0]) ? lv[0] : null, strong: false };
    }
    driveCache.set(r, d);
    return d;
  }

  // ------------------------------------------------- structural queries
  const resBetween = (x, y) => (A.resAdj.get(x) || []).some(([o]) => o === y);
  const resToGnd = x => (A.resAdj.get(x) || []).some(([o]) => A.strong.get(o) === 'gnd');
  function hasLed(pin) {
    const P = A.pinRoot[pin];
    if (P === undefined) return false;
    return M.parts.some(p => {
      if (p.kind !== 'led' || p.burnt) return false;
      const a = A.rootOf(p.a), k = A.rootOf(p.b);
      const an = a === P ? 'direct' : resBetween(P, a) ? 'res' : null;
      const ca = A.strong.get(k) === 'gnd' ? 'direct' : resToGnd(k) ? 'res' : null;
      return an && ca && (an === 'res' || ca === 'res');
    });
  }
  function hasButtonToGnd(pin) {
    const P = A.pinRoot[pin];
    if (P === undefined) return false;
    return M.parts.some(p => {
      if (p.kind !== 'btn') return false;
      const x = A.rootOf(p.a), y = A.rootOf(p.b);
      return (x === P && A.strong.get(y) === 'gnd') || (y === P && A.strong.get(x) === 'gnd') ||
        (pressed.has(p.id) && x === P && A.strong.get(P) === 'gnd');
    });
  }
  const railPowered = kind => {
    const t = kind === 'vcc' ? 'x:psu+' : 'x:psu-', rails = kind === 'vcc' ? ['tp:0', 'bp:0'] : ['tn:0', 'bn:0'];
    return rails.some(h => A.rootOf(h) === A.rootOf(t));
  };
  const ardConnected = n => { const r = A.rootOf('x:a' + n); return A.size.get(r) > 1 || A.touched.has(r); };
  const ardGround = () => A.rootOf('x:agnd') === A.rootOf('x:psu-');
  function probed(sig) {
    if (sig === 'PHI2') return A.strong.get(A.rootOf('x:a2')) === 'clock';
    const r = A.pinRoot[sig];
    return r !== undefined && A.rootOf('x:a' + ARDUINO_PIN[sig]) === r;
  }
  function ardBit(n) {
    if (!ardGround() || !ardConnected(n)) return Math.random() < 0.5 ? 1 : 0;
    const d = netDrive(A.rootOf('x:a' + n));
    return d.lv === 0 || d.lv === 1 ? d.lv : (Math.random() < 0.5 ? 1 : 0);
  }
  function ardClockMode() {
    const s = A.strong.get(A.rootOf('x:a2'));
    return s === 'clock' ? 'clock' : s === 'osc' ? 'osc' : null;
  }
  const pinConnected = pin => { const r = A.pinRoot[pin]; return r !== undefined && (A.size.get(r) > 1 || A.touched.has(r)); };
  const weakOhms = pin => { const w = A.weak.get(A.pinRoot[pin]); return w ? (w.up || w.down) : 0; };
  const psuShorted = () => A.strong.get(A.rootOf('x:psu+')) === 'short' || A.strong.get(A.rootOf('x:psu-')) === 'short';
  const clockShorted = () => A.strong.get(A.rootOf('x:clk')) === 'short';

  // ------------------------------------------------------------ editing
  function changed() { analyze(); renderParts(); hooks.onChange(); }
  function addPart(p) { p.id = M.nextId++; M.parts.push(p); changed(); }
  function removePart(id) {
    const p = M.parts.find(x => x.id === id);
    if (!p) return;
    M.parts = p.group ? M.parts.filter(x => x.group !== p.group) : M.parts.filter(x => x.id !== id);
    pressed.delete(id);
    changed();
  }
  function placeChip(c0) { M.chip = { c0 }; changed(); }
  function removeChip() { M.chip = null; changed(); }

  function autoColor(a, b) {
    for (const t of [a, b]) {
      const s = A.strong.get(A.rootOf(t));
      if (s === 'vcc') return WIRE_COLORS.red;
      if (s === 'gnd') return WIRE_COLORS.black;
      if (s === 'clock') return WIRE_COLORS.yellow;
    }
    if (a.startsWith('x:a') || b.startsWith('x:a')) return WIRE_COLORS.white;
    return WIRE_COLORS.blue;
  }

  // Ribbon cable: every pin of a bus to its Arduino pin, through a free hole in each pin's strip.
  function toggleRibbon(bus) {
    const group = 'ribbon' + bus;
    if (M.parts.some(p => p.group === group)) { removePart(M.parts.find(p => p.group === group).id); return; }
    if (!M.chip) return hooks.toast('Place the processor first — the ribbon plugs into its pins\' columns.', 'warn');
    const occ = occupancy();
    const pins = bus === 'A' ? ADDR_PINS : DATA_PINS;
    const wires = [];
    for (const [i, pin] of pins.entries()) {
      const t = pinTerm(PIN_NAMES.indexOf(pin) + 1, M.chip.c0);
      const { row, col } = parseHole(t);
      const order = TOP.includes(row) ? ['a', 'b', 'c', 'd'] : ['j', 'i', 'h', 'g'];
      const free = order.map(r => `${r}:${col}`).find(h => !occ.has(h));
      if (!free) return hooks.toast(`No free hole left in ${pin}'s column for the ribbon.`, 'warn');
      wires.push({ kind: 'wire', a: free, b: 'x:a' + ARDUINO_PIN[pin], color: RIBBON[i % RIBBON.length], group });
    }
    for (const w of wires) { w.id = M.nextId++; M.parts.push(w); }
    changed();
  }

  // ----------------------------------------------------------- rendering
  const el = (id) => svg.querySelector('#' + id);
  function wirePath(a, b) {
    const dy = b.y - a.y, dx = b.x - a.x;
    if (Math.abs(dy) < 4) {
      const lift = Math.min(22, 7 + Math.abs(dx) * 0.18);
      return `M${a.x},${a.y} C${a.x},${a.y - lift} ${b.x},${b.y - lift} ${b.x},${b.y}`;
    }
    const my = (a.y + b.y) / 2;
    return `M${a.x},${a.y} C${a.x},${my} ${b.x},${my} ${b.x},${b.y}`;
  }

  function renderStatic() {
    let h = '';
    // modules
    h += `<g class="module-g"><rect class="mod psu" x="20" y="10" width="150" height="76" rx="6"/>
      <text class="mod-t" x="32" y="28">BENCH SUPPLY</text><text class="mod-s" x="32" y="40">5 V regulated</text>
      <circle id="bbPsuLed" class="mled red" cx="150" cy="25" r="4"/></g>`;
    h += `<g class="module-g"><rect class="mod clkm" x="196" y="10" width="186" height="76" rx="6"/>
      <text class="mod-t" x="208" y="28">CLOCK MODULE</text><text class="mod-s" x="208" y="40">555 · adjustable · single-step</text>
      <rect class="ic" x="212" y="50" width="34" height="20" rx="2"/><text class="ic-t" x="229" y="63">555</text>
      <circle id="bbClkLed" class="mled blue" cx="268" cy="60" r="4"/></g>`;
    h += `<g class="module-g"><rect class="mod osc" x="404" y="16" width="52" height="58" rx="8"/>
      <text class="osc-t" x="430" y="42">10.000</text><text class="osc-t" x="430" y="52">MHz</text></g>`;
    // breadboard body
    h += `<rect class="bb-body" x="16" y="98" width="${colX(COLS - 1) + 24 - 16}" height="318" rx="6"/>`;
    h += `<rect class="bb-gap" x="16" y="${CHIP_Y - 12}" width="${colX(COLS - 1) + 24 - 16}" height="24"/>`;
    const railLine = (y, cls) => `<line class="rail-line ${cls}" x1="${colX(0) - 8}" y1="${y}" x2="${colX(COLS - 1) + 8}" y2="${y}"/>`;
    h += railLine(106, 'plus') + railLine(142, 'minus') + railLine(374, 'plus') + railLine(410, 'minus');
    h += `<text class="rail-sign plus" x="24" y="120">+</text><text class="rail-sign minus" x="24" y="136">−</text>`;
    h += `<text class="rail-sign plus" x="24" y="388">+</text><text class="rail-sign minus" x="24" y="404">−</text>`;
    for (const r of [...TOP, ...BOT]) h += `<text class="row-l" x="26" y="${ROW_Y[r] + 3}">${r}</text>`;
    for (let c = 0; c < COLS; c += 5) {
      h += `<text class="col-l" x="${colX(c)}" y="152">${c + 1}</text><text class="col-l" x="${colX(c)}" y="368">${c + 1}</text>`;
    }
    for (const r of ROWS) for (let c = 0; c < COLS; c++)
      h += `<rect class="hole" x="${colX(c) - 3}" y="${ROW_Y[r] - 3}" width="6" height="6" rx="1"/>`;
    // Arduino
    h += `<rect class="ard" x="300" y="448" width="548" height="140" rx="8"/>
      <text class="ard-t" x="600" y="572">ARDUINO MEGA 2560</text>
      <rect class="hdr" x="${432 - 10}" y="472" width="${15 * 24 + 20}" height="44" rx="2"/>
      <rect class="hdr" x="326" y="472" width="44" height="20" rx="2"/>
      <rect class="hdr" x="326" y="530" width="20" height="20" rx="2"/>
      <text class="ard-s" x="348" y="466">interrupt · R/W</text>`;
    // terminals
    for (const [t, d] of Object.entries(TERMS)) {
      const ard = t.startsWith('x:a');
      h += `<rect class="term ${ard ? 'ard-pin' : ''}" x="${d.x - 4}" y="${d.y - 4}" width="8" height="8" rx="${ard ? 1 : 4}"/>`;
      h += `<text class="term-l ${ard ? 'ard-l' : ''}" x="${d.x}" y="${d.below ? d.y + 15 : d.y - 8}">${d.label}</text>`;
    }
    el('bbStatic').innerHTML = h;
  }

  function chipSvg(c0, ghost, valid) {
    const x0 = colX(c0) - 9, x1 = colX(c0 + 19) + 9;
    let h = `<g class="chip-g ${ghost ? 'ghost ' + (valid ? 'ok' : 'bad') : ''} ${!ghost && hooks.env().fried ? 'fried' : ''}" data-id="chip">`;
    for (let p = 1; p <= 40; p++) {
      const { x, y } = pos(pinTerm(p, c0));
      const name = PIN_NAMES[p - 1];
      h += p <= 20
        ? `<rect class="leg" data-pin="${name}" x="${x - 2.5}" y="${CHIP_Y + 20}" width="5" height="${y - CHIP_Y - 18}"/>`
        : `<rect class="leg" data-pin="${name}" x="${x - 2.5}" y="${y - 2}" width="5" height="${CHIP_Y - 20 - y + 2}"/>`;
    }
    h += `<rect class="chip-body" x="${x0}" y="${CHIP_Y - 22}" width="${x1 - x0}" height="44" rx="3"/>`;
    h += `<path class="chip-notch" d="M${x0},${CHIP_Y - 6} a6,6 0 0 1 0,12 z"/>`;
    h += `<circle class="chip-dot" cx="${colX(c0)}" cy="${CHIP_Y + 14}" r="2"/>`;
    if (!ghost) for (let p = 1; p <= 40; p++) {
      const { x } = pos(pinTerm(p, c0));
      const name = PIN_NAMES[p - 1];
      h += p <= 20
        ? `<text class="chip-l" transform="translate(${x + 2.3},${CHIP_Y + 19}) rotate(-90)">${name}</text>`
        : `<text class="chip-l" text-anchor="end" transform="translate(${x + 2.3},${CHIP_Y - 19}) rotate(-90)">${name}</text>`;
    }
    h += `<title>W65C02S — ${ghost ? 'click to seat it here' : 'pin 1 is marked by the dot and notch'}</title></g>`;
    return h;
  }

  function partSvg(p) {
    const a = pos(p.a), b = pos(p.b);
    const hit = `<path class="hit" d="${p.kind === 'wire' ? wirePath(a, b) : `M${a.x},${a.y} L${b.x},${b.y}`}"/>`;
    if (p.kind === 'wire') {
      const d = wirePath(a, b);
      return `<g class="part wire" data-id="${p.id}">${hit}<path class="wire-body" style="stroke:${p.color}" d="${d}"/>
        <path class="wire-sig" data-net="${p.id}" d="${d}"/>
        <circle class="wire-end" cx="${a.x}" cy="${a.y}" r="2.6" style="fill:${p.color}"/><circle class="wire-end" cx="${b.x}" cy="${b.y}" r="2.6" style="fill:${p.color}"/></g>`;
    }
    const mx = (a.x + b.x) / 2, my = (a.y + b.y) / 2;
    const ang = Math.atan2(b.y - a.y, b.x - a.x) * 180 / Math.PI;
    const len = Math.hypot(b.x - a.x, b.y - a.y);
    const leads = `<line class="lead" x1="${a.x}" y1="${a.y}" x2="${b.x}" y2="${b.y}"/>`;
    if (p.kind === 'res') {
      const bl = Math.min(26, Math.max(10, len - 8));
      const bands = p.ohms === 1000 ? ['#7a4b2a', '#141414', '#d8423a', '#c9a227'] : ['#d8423a', '#d8423a', '#7a4b2a', '#c9a227'];
      const step = (bl - 8) / 3;
      return `<g class="part res" data-id="${p.id}">${hit}${leads}<g transform="translate(${mx},${my}) rotate(${ang})">
        <rect class="res-body" x="${-bl / 2}" y="-4.2" width="${bl}" height="8.4" rx="4"/>
        ${bands.map((c, i) => `<rect x="${-bl / 2 + 3 + i * step}" y="-4.2" width="2.2" height="8.4" fill="${c}"/>`).join('')}
        </g><title>${p.ohms === 1000 ? '1 kΩ' : '220 Ω'} resistor</title></g>`;
    }
    if (p.kind === 'led') {
      const ux = (b.x - a.x) / (len || 1), uy = (b.y - a.y) / (len || 1);
      return `<g class="part led ${p.burnt ? 'burnt' : ''}" data-id="${p.id}">${hit}${leads}
        <circle class="led-glow" data-led="${p.id}" cx="${mx}" cy="${my}" r="12"/>
        <circle class="led-dome" data-led="${p.id}" cx="${mx}" cy="${my}" r="6.5"/>
        <text class="led-plus" x="${a.x + ux * 7 - uy * 8}" y="${a.y + uy * 7 + ux * 8 + 3}">+</text>
        <title>LED — the + leg (anode) is the long one${p.burnt ? ' · burned out' : ''}</title></g>`;
    }
    if (p.kind === 'btn') {
      return `<g class="part btn ${pressed.has(p.id) ? 'pressed' : ''}" data-id="${p.id}">${hit}${leads}
        <g transform="translate(${mx},${my})"><rect class="btn-body" x="-8" y="-8" width="16" height="16" rx="2"/>
        <circle class="btn-cap" r="5"/></g><title>Pushbutton — click and hold to press</title></g>`;
    }
    return '';
  }

  function renderParts() {
    el('bbChip').innerHTML = M.chip ? chipSvg(M.chip.c0, false) : '';
    const order = { res: 0, btn: 1, led: 2, wire: 3 };
    el('bbParts').innerHTML = [...M.parts].sort((x, y) => order[x.kind] - order[y.kind]).map(partSvg).join('');
    for (const g of el('bbParts').querySelectorAll('.part.btn')) {
      const id = +g.dataset.id;
      g.addEventListener('pointerdown', e => {
        if (tool !== 'select') return;
        e.stopPropagation(); g.setPointerCapture(e.pointerId);
        pressed.add(id); g.classList.add('pressed'); hooks.onPress(id, true); analyze();
      });
      const up = () => { if (!pressed.has(id)) return; pressed.delete(id); g.classList.remove('pressed'); hooks.onPress(id, false); analyze(); };
      g.addEventListener('pointerup', up); g.addEventListener('pointercancel', up);
    }
    legEls = [...el('bbChip').querySelectorAll('.leg')];
    sigEls = [...el('bbParts').querySelectorAll('.wire-sig')].map(e => [e, M.parts.find(p => p.id === +e.dataset.net)]);
    ledEls = M.parts.filter(p => p.kind === 'led').map(p => [p, [...el('bbParts').querySelectorAll(`[data-led="${p.id}"]`)]]);
    renderToolbar();
  }
  let legEls = [], sigEls = [], ledEls = [];

  // Live update each frame: wire signal glow, LEDs, chip legs, module LEDs.
  function live() {
    driveCache.clear();
    const E = hooks.env();
    el('bbPsuLed').classList.toggle('on', E.powered);
    el('bbClkLed').classList.toggle('on', E.clockLevel === 1);
    for (const leg of legEls) {
      const l = E.dispLevel(leg.dataset.pin);
      const k = l === 1 ? '1' : l === 0 ? '0' : l === 'osc' ? 'osc' : 'z';
      if (leg.dataset.lv !== k) leg.dataset.lv = k;
    }
    for (const [e, p] of sigEls) {
      if (!p) continue;
      const lv = netDrive(A.rootOf(p.a)).lv;
      const k = lv === 1 ? '1' : lv === 'osc' ? 'osc' : '0';
      if (e.dataset.lv !== k) e.dataset.lv = k;
    }
    for (const [p, els] of ledEls) {
      if (p.burnt) continue;
      const da = netDrive(A.rootOf(p.a)), dk = netDrive(A.rootOf(p.b));
      const on = (da.lv === 1 || da.lv === 'osc') && (dk.lv === 0 || dk.lv === 'osc');
      if (on && da.strong && dk.strong && A.strong.get(A.rootOf(p.a)) === 'vcc') {
        p.burnt = true; renderParts(); hooks.onChange();
        hooks.toast('Pop! An LED went straight across the supply with no resistor and burned out.', 'warn');
        return;
      }
      const k = on ? (da.lv === 'osc' || dk.lv === 'osc' ? 'dim' : 'on') : 'off';
      for (const x of els) if (x.dataset.st !== k) x.dataset.st = k;
    }
  }

  // ------------------------------------------------------- interaction
  function svgPoint(evt) {
    const pt = svg.createSVGPoint(); pt.x = evt.clientX; pt.y = evt.clientY;
    return pt.matrixTransform(svg.getScreenCTM().inverse());
  }
  function nearestTerm(p) {
    for (const [t, d] of Object.entries(TERMS)) if (Math.abs(p.x - d.x) <= 9 && Math.abs(p.y - d.y) <= 9) return t;
    const col = Math.round((p.x - X0) / P);
    if (col < 0 || col >= COLS || Math.abs(p.x - colX(col)) > 7) return null;
    for (const r of ROWS) if (Math.abs(p.y - ROW_Y[r]) <= 7) return `${r}:${col}`;
    return null;
  }
  function chipAnchor() {
    if (!hover || !isBoard(hover)) return null;
    const { col } = parseHole(hover);
    const c0 = Math.max(0, Math.min(COLS - 20, col - 9));
    const occ = occupancy();
    let valid = true;
    for (let p = 1; p <= 40; p++) if (occ.has(pinTerm(p, c0))) valid = false;
    return { c0, valid };
  }

  const TWO_LEG = { wire: 'wire', res1k: 'res', res220: 'res', led: 'led', btn: 'btn' };
  const TOOL_HINT = {
    select: 'Click a hole to see what is connected to it. Hold a pushbutton to press it.',
    remove: 'Click a part or wire to take it off the board.',
    chip: 'Move over the board and click to seat the chip across the center gap.',
    wire: 'Click where the wire starts, then where it ends. Right-click a wire to remove it.',
    res1k: 'Click the two holes for the resistor\'s legs.',
    res220: 'Click the two holes for the resistor\'s legs.',
    led: 'Click the hole for the + leg (anode, the long one) first, then the − leg.',
    btn: 'Click the two holes for the pushbutton\'s legs.',
  };

  function describe(t) {
    if (!t) return '';
    let s = holeName(t);
    const r = A.rootOf(t);
    const pins = (A.pinsIn.get(r) || []).map(n => `pin ${PIN_NAMES.indexOf(n) + 1} ${n}`);
    if (isBoard(t) && !RAILS.includes(parseHole(t).row)) {
      const { row, col } = parseHole(t);
      s += ` · strip ${col + 1}${TOP.includes(row) ? 'a–e' : 'f–j'}`;
    }
    const st = A.strong.get(r);
    const what = st === 'vcc' ? '+5 V' : st === 'gnd' ? 'ground' : st === 'clock' ? 'clock' : st === 'osc' ? '10 MHz' : st === 'short' ? '⚠ short circuit' : '';
    const bits = [...pins, what].filter(Boolean);
    return s + (bits.length ? ' → ' + bits.join(', ') : '');
  }

  function renderHover() {
    const hl = el('bbHl'), gh = el('bbGhost');
    let h = '';
    if (hover) {
      const r = A.rootOf(hover);
      const nodes = new Set();
      const all = new Set([...A.size.keys()]);
      for (const p of M.parts) { all.add(nodeOf(p.a)); all.add(nodeOf(p.b)); }
      all.add(nodeOf(hover));
      for (const n of all) if (A.find(n) === r) nodes.add(n);
      nodes.add(nodeOf(hover));
      for (const n of nodes) for (const t of holesOfNode(n)) {
        const q = pos(t);
        h += `<rect class="hl ${n === nodeOf(hover) ? 'strip' : 'net'}" x="${q.x - 5}" y="${q.y - 5}" width="10" height="10" rx="2"/>`;
      }
      const q = pos(hover);
      h += `<rect class="hl-cur" x="${q.x - 6}" y="${q.y - 6}" width="12" height="12" rx="3"/>`;
    }
    hl.innerHTML = h;

    let g = '';
    if (tool === 'chip' && !M.chip) {
      const a = chipAnchor();
      if (a) g = chipSvg(a.c0, true, a.valid);
    }
    if (pending && mouse) {
      const a = pos(pending), b = hover ? pos(hover) : mouse;
      g += `<path class="ghost-line ${pending.kind || ''}" d="${tool === 'wire' ? wirePath(a, b) : `M${a.x},${a.y} L${b.x},${b.y}`}"/>`;
    }
    gh.innerHTML = g;
    const info = document.getElementById('bbInfo');
    if (info) info.textContent = hover ? describe(hover) : (pending ? 'Now click the second hole.' : TOOL_HINT[tool]);
  }

  function onClick() {
    const t = hover;
    if (tool === 'chip') {
      if (M.chip) return hooks.toast('The processor is already on the board.', 'warn');
      const a = chipAnchor();
      if (!a) return;
      if (!a.valid) return hooks.toast('Those holes are taken — find 20 free columns across the center gap.', 'warn');
      placeChip(a.c0); setTool('select');
      return;
    }
    if (tool === 'select') {
      if (!t) return;
      const pins = A.pinsIn.get(A.rootOf(t));
      if (pins && pins.length) hooks.onSelectPin(pins[0]);
      return;
    }
    const kind = TWO_LEG[tool];
    if (!kind || !t) return;
    const occ = occupancy();
    if (kind !== 'wire' && !isBoard(t)) return hooks.toast('Parts plug into the breadboard — use a wire to reach a module.', 'warn');
    if (isBoard(t) && occ.has(t)) return hooks.toast('That hole is already in use. One leg per hole.', 'warn');
    if (!pending) {
      if (tool !== 'wire' && left(tool) <= 0) return hooks.toast('None left in the parts bin.', 'warn');
      pending = t;
      renderHover();
      return;
    }
    if (t === pending) { pending = null; renderHover(); return; }
    const part = { kind, a: pending, b: t };
    if (kind === 'res') part.ohms = tool === 'res1k' ? 1000 : 220;
    if (kind === 'wire') part.color = WIRE_COLORS[wireColor] || autoColor(pending, t);
    pending = null;
    addPart(part);
    renderHover();
  }

  function setTool(t) {
    tool = t; pending = null;
    svg.dataset.tool = t;
    renderToolbar(); renderHover();
  }

  function renderToolbar() {
    const tb = document.getElementById('bbToolbar');
    if (!tb) return;
    const item = (t, label, icon, count) =>
      `<button class="tool ${tool === t ? 'on' : ''}" data-tool="${t}" title="${label}">${icon}<span>${label}</span>${count !== undefined ? `<b class="${count ? '' : 'none'}">×${count}</b>` : ''}</button>`;
    const ribbon = bus => {
      const on = M.parts.some(p => p.group === 'ribbon' + bus);
      return `<button class="tool ribbon ${on ? 'placed' : ''}" data-ribbon="${bus}" title="${on ? 'Remove' : 'Plug in'} the ribbon cable">${ICON.ribbon}<span>${bus === 'A' ? 'Address' : 'Data'} ribbon</span><b>${on ? 'placed' : '→ Arduino'}</b></button>`;
    };
    tb.innerHTML = `
      <div class="tool-group">${item('select', 'Hand', ICON.hand)}${item('remove', 'Remove', ICON.remove)}</div>
      <div class="tool-group">${item('chip', 'W65C02S', ICON.chip, left('chip'))}${item('wire', 'Jumper wire', ICON.wire)}
        ${item('res1k', '1 kΩ', ICON.res, left('res1k'))}${item('res220', '220 Ω', ICON.res220, left('res220'))}
        ${item('led', 'LED', ICON.led, left('led'))}${item('btn', 'Button', ICON.btn, left('btn'))}</div>
      <div class="tool-group">${ribbon('A')}${ribbon('D')}</div>
      <div class="tool-group colors ${tool === 'wire' ? '' : 'hidden'}">${Object.entries(WIRE_COLORS).map(([k, c]) =>
        `<button class="swatch ${wireColor === k ? 'on' : ''}" data-color="${k}" title="${k}" style="${c ? 'background:' + c : ''}">${c ? '' : 'auto'}</button>`).join('')}</div>`;
    tb.querySelectorAll('[data-tool]').forEach(b => b.addEventListener('click', () => setTool(b.dataset.tool)));
    tb.querySelectorAll('[data-ribbon]').forEach(b => b.addEventListener('click', () => toggleRibbon(b.dataset.ribbon)));
    tb.querySelectorAll('[data-color]').forEach(b => b.addEventListener('click', () => { wireColor = b.dataset.color; renderToolbar(); }));
  }

  const ICON = {
    hand: '<svg viewBox="0 0 20 20"><path d="M5 2l10 8-5 1 3 6-2 1-3-6-3 4z"/></svg>',
    remove: '<svg viewBox="0 0 20 20"><path d="M4 4l12 12M16 4L4 16" stroke-width="2.4"/></svg>',
    chip: '<svg viewBox="0 0 20 20"><rect x="5" y="2" width="10" height="16" rx="1.5" class="f"/><path d="M2 5h3M2 9h3M2 13h3M15 5h3M15 9h3M15 13h3"/></svg>',
    wire: '<svg viewBox="0 0 20 20"><path d="M3 16C3 6 17 14 17 4" stroke="#2f6fd0" stroke-width="2.4"/><circle cx="3" cy="16" r="2" class="f"/><circle cx="17" cy="4" r="2" class="f"/></svg>',
    res: '<svg viewBox="0 0 20 20"><path d="M1 10h4M15 10h4"/><rect x="5" y="6.5" width="10" height="7" rx="3" fill="#d9c08f" stroke="none"/><path d="M7.5 6.5v7" stroke="#7a4b2a"/><path d="M10 6.5v7" stroke="#141414"/><path d="M12.5 6.5v7" stroke="#d8423a"/></svg>',
    res220: '<svg viewBox="0 0 20 20"><path d="M1 10h4M15 10h4"/><rect x="5" y="6.5" width="10" height="7" rx="3" fill="#d9c08f" stroke="none"/><path d="M7.5 6.5v7" stroke="#d8423a"/><path d="M10 6.5v7" stroke="#d8423a"/><path d="M12.5 6.5v7" stroke="#7a4b2a"/></svg>',
    led: '<svg viewBox="0 0 20 20"><path d="M8 13v6M12 13v4"/><path d="M5 13V8a5 5 0 0 1 10 0v5z" fill="#e0453a" stroke="none"/></svg>',
    btn: '<svg viewBox="0 0 20 20"><rect x="3" y="3" width="14" height="14" rx="2" class="f"/><circle cx="10" cy="10" r="4" fill="#e0453a" stroke="none"/></svg>',
    ribbon: '<svg viewBox="0 0 20 20"><path d="M2 4h16M2 7h16M2 10h16M2 13h16M2 16h16" stroke-width="1.6"/></svg>',
  };

  function init(svgEl, h) {
    svg = svgEl; hooks = h;
    svg.setAttribute('viewBox', `0 0 ${VBW} ${VBH}`);
    svg.innerHTML = '<g id="bbStatic"></g><g id="bbHl"></g><g id="bbChip"></g><g id="bbParts"></g><g id="bbGhost"></g>';
    renderStatic();
    analyze();
    renderParts();
    setTool('select');
    svg.addEventListener('pointermove', e => {
      mouse = svgPoint(e);
      const t = nearestTerm(mouse);
      if (t !== hover || pending || tool === 'chip') { hover = t; renderHover(); }
    });
    svg.addEventListener('pointerleave', () => { hover = null; mouse = null; renderHover(); });
    svg.addEventListener('click', e => {
      const part = e.target.closest('.part, .chip-g:not(.ghost)');
      if (tool === 'remove' && part) {
        if (part.dataset.id === 'chip') removeChip(); else removePart(+part.dataset.id);
        return;
      }
      if (tool === 'select' && part && part.dataset.id === 'chip') {
        const p = svgPoint(e), col = Math.round((p.x - X0) / P) - M.chip.c0;
        if (col >= 0 && col < 20) hooks.onSelectPin(PIN_NAMES[(p.y > CHIP_Y ? col + 1 : 40 - col) - 1]);
        return;
      }
      onClick();
    });
    svg.addEventListener('contextmenu', e => {
      const part = e.target.closest('.part');
      e.preventDefault();
      if (pending) { pending = null; renderHover(); return; }
      if (part) removePart(+part.dataset.id);
    });
    document.addEventListener('keydown', e => {
      if (e.key === 'Escape' && (pending || tool !== 'select')) { pending ? (pending = null, renderHover()) : setTool('select'); }
    });
  }

  return {
    init, live, analyze: () => { analyze(); },
    invalidate: () => driveCache.clear(),
    setPressed(set) { pressed = set; analyze(); },
    getModel: () => JSON.parse(JSON.stringify(M)),
    setModel(m) { M = m && m.parts ? m : { chip: null, parts: [], nextId: 1 }; analyze(); renderParts(); },
    clear() { M = { chip: null, parts: [], nextId: 1 }; pressed = new Set(); changed(); },
    refreshChip() { renderParts(); },
    ext: pin => (A ? A.ext[pin] : 'none'),
    chipPlaced: () => !!M.chip,
    hasLed, hasButtonToGnd, railPowered, probed, ardBit, ardClockMode, ardConnected, ardGround,
    pinConnected, weakOhms, psuShorted, clockShorted,
    describePinNet: pin => (A && A.pinRoot[pin] !== undefined ? describe(pinTerm(PIN_NAMES.indexOf(pin) + 1, M.chip.c0)) : 'chip not on the board'),
  };
})();
