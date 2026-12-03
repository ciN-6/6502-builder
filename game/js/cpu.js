// A cycle-by-cycle W65C02S bus model.
// Each instruction is a generator that yields one bus cycle at a time
// ({a: address, rw: 'r'|'w', d?: data}) and receives the byte read back.
// ALU behaviour is simplified; bus traffic (what the Arduino sees) is the point.
'use strict';

const BusCycle = {
  R: (a, extra) => Object.assign({ a: a & 0xFFFF, rw: 'r' }, extra),
  W: (a, d, extra) => Object.assign({ a: a & 0xFFFF, rw: 'w', d: d & 0xFF }, extra),
};

(function () {
  const { R, W } = BusCycle;
  const r8 = () => (Math.random() * 256) | 0;
  const STORES = new Set(['STA', 'STX', 'STY', 'STZ']);
  const RMW = new Set(['ASL', 'LSR', 'ROL', 'ROR', 'INC', 'DEC', 'TSB', 'TRB']);
  const BRANCH = {
    BPL: c => !c.N, BMI: c => c.N, BVC: c => !c.V, BVS: c => c.V,
    BCC: c => !c.C, BCS: c => c.C, BNE: c => !c.Z, BEQ: c => c.Z, BRA: () => true,
  };

  function nz(c, v) { v &= 0xFF; c.Z = v === 0; c.N = !!(v & 0x80); return v; }

  function* fetch(c) { const v = yield R(c.pc); c.pc = (c.pc + 1) & 0xFFFF; return v; }
  function* push(c, v) { yield W(0x100 | c.sp, v); c.sp = (c.sp - 1) & 0xFF; }
  function* pull(c) { c.sp = (c.sp + 1) & 0xFF; return yield R(0x100 | c.sp); }

  function shift(c, mn, v) {
    let r;
    switch (mn) {
      case 'ASL': c.C = !!(v & 0x80); r = v << 1; break;
      case 'LSR': c.C = !!(v & 1); r = v >> 1; break;
      case 'ROL': r = (v << 1) | (c.C ? 1 : 0); c.C = !!(v & 0x80); break;
      case 'ROR': r = (v >> 1) | (c.C ? 0x80 : 0); c.C = !!(v & 1); break;
    }
    return nz(c, r);
  }

  function implied(c, mn) {
    switch (mn) {
      case 'CLC': c.C = false; break; case 'SEC': c.C = true; break;
      case 'CLI': c.I = false; break; case 'SEI': c.I = true; break;
      case 'CLV': c.V = false; break; case 'CLD': c.D = false; break; case 'SED': c.D = true; break;
      case 'TAX': c.X = nz(c, c.A); break; case 'TAY': c.Y = nz(c, c.A); break;
      case 'TXA': c.A = nz(c, c.X); break; case 'TYA': c.A = nz(c, c.Y); break;
      case 'TSX': c.X = nz(c, c.sp); break; case 'TXS': c.sp = c.X; break;
      case 'INX': c.X = nz(c, c.X + 1); break; case 'INY': c.Y = nz(c, c.Y + 1); break;
      case 'DEX': c.X = nz(c, c.X - 1); break; case 'DEY': c.Y = nz(c, c.Y - 1); break;
      case 'INC': c.A = nz(c, c.A + 1); break; case 'DEC': c.A = nz(c, c.A - 1); break;
      case 'ASL': case 'LSR': case 'ROL': case 'ROR': c.A = shift(c, mn, c.A); break;
    }
  }

  // ADC/SBC, including the 65C02's decimal mode (N and Z are valid in decimal mode on the 65C02).
  function adc(c, v) {
    const A = c.A, C = c.C ? 1 : 0;
    if (!c.D) {
      const s = A + v + C;
      c.V = !!(~(A ^ v) & (A ^ s) & 0x80); c.C = s > 0xFF; c.A = nz(c, s);
      return;
    }
    let al = (A & 0x0F) + (v & 0x0F) + C;
    if (al >= 0x0A) al = ((al + 0x06) & 0x0F) + 0x10;
    let s = (A & 0xF0) + (v & 0xF0) + al;
    const sv = ((A & 0xF0) << 24 >> 24) + ((v & 0xF0) << 24 >> 24) + al;
    c.V = sv < -128 || sv > 127;
    if (s >= 0xA0) s += 0x60;
    c.C = s >= 0x100; c.A = nz(c, s);
  }
  function sbc(c, v) {
    const A = c.A, C = c.C ? 1 : 0;
    const t = A - v - (1 - C);
    c.V = !!((A ^ v) & (A ^ t) & 0x80);
    if (!c.D) { c.C = t >= 0; c.A = nz(c, t); return; }
    const al = (A & 0x0F) - (v & 0x0F) + C - 1;
    let r = t;
    if (r < 0) r -= 0x60;
    if (al < 0) r -= 0x06;
    c.C = t >= 0; c.A = nz(c, r);
  }

  function operate(c, mn, v, mode) {
    switch (mn) {
      case 'LDA': c.A = nz(c, v); break; case 'LDX': c.X = nz(c, v); break; case 'LDY': c.Y = nz(c, v); break;
      case 'AND': c.A = nz(c, c.A & v); break; case 'ORA': c.A = nz(c, c.A | v); break; case 'EOR': c.A = nz(c, c.A ^ v); break;
      case 'ADC': adc(c, v); break;
      case 'SBC': sbc(c, v); break;
      case 'CMP': case 'CPX': case 'CPY': { const r = { CMP: c.A, CPX: c.X, CPY: c.Y }[mn]; c.C = r >= v; nz(c, r - v); break; }
      case 'BIT':
        c.Z = (c.A & v) === 0;
        if (mode !== 'imm') { c.N = !!(v & 0x80); c.V = !!(v & 0x40); } // BIT #imm only touches Z
        break;
    }
  }

  function rmw(c, mn, v) {
    if (mn === 'INC') return nz(c, v + 1);
    if (mn === 'DEC') return nz(c, v - 1);
    if (mn === 'TSB') { c.Z = (v & c.A) === 0; return v | c.A; }
    if (mn === 'TRB') { c.Z = (v & c.A) === 0; return v & ~c.A & 0xFF; }
    if (mn.startsWith('RMB')) return v & ~(1 << +mn[3]) & 0xFF;
    if (mn.startsWith('SMB')) return v | (1 << +mn[3]);
    return shift(c, mn, v);
  }

  // Undefined opcodes: the W65C02S runs them as NOPs of different lengths and timings.
  const NOP2 = new Set([0x02, 0x22, 0x42, 0x62, 0x82, 0xC2, 0xE2]);   // 2 bytes, 2 cycles
  const NOP_ZPX = new Set([0x54, 0xD4, 0xF4]);                         // 2 bytes, 4 cycles
  const NOP_ABS = new Set([0x5C, 0xDC, 0xFC]);                         // 3 bytes, 4 cycles

  function* exec(c, op) {
    const { mn, mode } = OPS[op];
    if (OPS[op].undef) {
      if ((op & 0x0F) === 0x03 || (op & 0x0F) === 0x0B) return;        // 1 byte, 1 cycle
      if (NOP2.has(op)) { yield* fetch(c); return; }
      if (op === 0x44) { const z = yield* fetch(c); yield R(z); return; }
      if (NOP_ZPX.has(op)) { const z = yield* fetch(c); yield R(z); yield R((z + c.X) & 0xFF); return; }
      if (NOP_ABS.has(op)) { yield* fetch(c); yield* fetch(c); yield R(c.pc - 1); return; }
    }
    switch (mn) {
      case 'BRK': {
        yield* fetch(c);
        yield* push(c, c.pc >> 8); yield* push(c, c.pc & 0xFF); yield* push(c, c.P() | 0x10);
        c.I = true; c.D = false;
        const lo = yield R(0xFFFE, { vec: 1 }); const hi = yield R(0xFFFF, { vec: 1 });
        c.pc = (hi << 8) | lo; return;
      }
      case 'JSR': {
        const lo = yield* fetch(c);
        yield R(0x100 | c.sp);
        yield* push(c, c.pc >> 8); yield* push(c, c.pc & 0xFF);
        const hi = yield R(c.pc);
        c.pc = (hi << 8) | lo; return;
      }
      case 'RTS': {
        yield R(c.pc); yield R(0x100 | c.sp);
        const lo = yield* pull(c); const hi = yield* pull(c);
        c.pc = (hi << 8) | lo; yield R(c.pc); c.pc = (c.pc + 1) & 0xFFFF; return;
      }
      case 'RTI': {
        yield R(c.pc); yield R(0x100 | c.sp);
        c.setP(yield* pull(c)); c.B = false;
        const lo = yield* pull(c); const hi = yield* pull(c);
        c.pc = (hi << 8) | lo; return;
      }
      case 'JMP': {
        const lo = yield* fetch(c);
        if (mode === 'abs') { const hi = yield R(c.pc); c.pc = (hi << 8) | lo; return; }
        const hi = yield* fetch(c);
        let p = (hi << 8) | lo;
        if (mode === 'ind') {
          // The 65C02 fixes the NMOS page-wrap bug with an extra cycle: it first reads the
          // wrapped address, then the correct one.
          const l2 = yield R(p); yield R((p & 0xFF00) | ((p + 1) & 0xFF)); const h2 = yield R(p + 1);
          c.pc = (h2 << 8) | l2; return;
        }
        yield R(c.pc - 2);                                               // (a,x)
        p = (p + c.X) & 0xFFFF;
        const l2 = yield R(p); const h2 = yield R(p + 1);
        c.pc = (h2 << 8) | l2; return;
      }
      case 'PHA': case 'PHP': case 'PHX': case 'PHY': {
        yield R(c.pc);
        yield* push(c, { PHA: c.A, PHP: c.P() | 0x10, PHX: c.X, PHY: c.Y }[mn]); return;
      }
      case 'PLA': case 'PLP': case 'PLX': case 'PLY': {
        yield R(c.pc); yield R(0x100 | c.sp);
        const v = yield* pull(c);
        if (mn === 'PLP') { c.setP(v); c.B = false; } else c[mn[2]] = nz(c, v);
        return;
      }
      case 'WAI': case 'STP':
        yield R(c.pc); yield R(c.pc);
        if (mn === 'WAI') c.waiting = true; else c.stopped = true;
        return;
    }

    if (mode === 'rel') {
      const off = yield* fetch(c);
      if (BRANCH[mn](c)) {
        yield R(c.pc);
        const to = (c.pc + ((off << 24) >> 24)) & 0xFFFF;
        if ((to ^ c.pc) & 0xFF00) yield R((c.pc & 0xFF00) | (to & 0xFF));
        c.pc = to;
      }
      return;
    }
    if (mode === 'zpr') {
      const zp = yield* fetch(c);
      const v = yield R(zp); yield R(zp);
      const off = yield* fetch(c);
      if (mn.startsWith('BBS') === !!((v >> +mn[3]) & 1)) {
        yield R(c.pc);
        const to = (c.pc + ((off << 24) >> 24)) & 0xFFFF;
        if ((to ^ c.pc) & 0xFF00) yield R(c.pc);
        c.pc = to;
      }
      return;
    }
    if (mode === 'imp' || mode === 'acc') { yield R(c.pc); implied(c, mn); return; }

    const store = STORES.has(mn);
    const modify = RMW.has(mn) || /^[RS]MB/.test(mn);
    const decimalExtra = c.D && (mn === 'ADC' || mn === 'SBC');
    if (mode === 'imm') {
      const v = yield* fetch(c);
      operate(c, mn, v, mode);
      if (decimalExtra) yield R(mn === 'ADC' ? 0x7F : 0x00);
      return;
    }

    let a;
    switch (mode) {
      case 'zp': a = yield* fetch(c); break;
      case 'zpx': case 'zpy': {
        const z = yield* fetch(c); yield R(z);
        a = (z + (mode === 'zpx' ? c.X : c.Y)) & 0xFF; break;
      }
      case 'abs': { const lo = yield* fetch(c); const hi = yield* fetch(c); a = (hi << 8) | lo; break; }
      case 'abx': case 'aby': {
        const lo = yield* fetch(c); const hi = yield* fetch(c);
        a = (((hi << 8) | lo) + (mode === 'abx' ? c.X : c.Y)) & 0xFFFF;
        const crossed = (a >> 8) !== hi;
        // Stores and INC/DEC always spend the fix-up cycle; reads and shifts only when the page changes.
        if (store || mn === 'INC' || mn === 'DEC' || crossed) yield R(c.pc - 1);
        break;
      }
      case 'izx': {
        const z = yield* fetch(c); yield R(z);
        const lo = yield R((z + c.X) & 0xFF); const hi = yield R((z + c.X + 1) & 0xFF);
        a = (hi << 8) | lo; break;
      }
      case 'izy': {
        const z = yield* fetch(c);
        const lo = yield R(z); const hi = yield R((z + 1) & 0xFF);
        a = (((hi << 8) | lo) + c.Y) & 0xFFFF;
        if (store || (a >> 8) !== hi) yield R(c.pc - 1);
        break;
      }
      case 'izp': {
        const z = yield* fetch(c);
        const lo = yield R(z); const hi = yield R((z + 1) & 0xFF);
        a = (hi << 8) | lo; break;
      }
    }
    if (store) { yield W(a, { STA: c.A, STX: c.X, STY: c.Y, STZ: 0 }[mn]); return; }
    if (modify) {
      const v = yield R(a, { lock: 1 }); yield R(a, { lock: 1 });
      yield W(a, rmw(c, mn, v), { lock: 1 }); return;
    }
    const v = yield R(a);
    operate(c, mn, v, mode);
    if (decimalExtra) yield R(a);
  }

  function* interrupt(c, vector) {
    yield R(c.pc); yield R(c.pc);
    yield* push(c, c.pc >> 8); yield* push(c, c.pc & 0xFF); yield* push(c, c.P() & ~0x10);
    c.I = true; c.D = false;
    const lo = yield R(vector, { vec: 1 }); const hi = yield R(vector + 1, { vec: 1 });
    c.pc = (hi << 8) | lo;
  }

  function* runLoop(c) {
    for (;;) {
      if (c.stopped) { yield R(c.pc, { halt: 'stp' }); continue; }
      if (c.waiting) {
        if (c.irqLine || c.nmiPending) c.waiting = false;
        else { yield R(c.pc, { halt: 'wai' }); continue; }
      }
      if (c.nmiPending) { c.nmiPending = false; yield* interrupt(c, 0xFFFA); continue; }
      if (c.irqLine && !c.I) { yield* interrupt(c, 0xFFFE); continue; }
      const op = yield R(c.pc, { sync: 1 });
      c.pc = (c.pc + 1) & 0xFFFF;
      yield* exec(c, op);
    }
  }

  // The datasheet's seven-cycle reset sequence, shaped like BRK: two internal cycles at the
  // program counter, three stack cycles (reads, not writes, on the 65C02), then the vector
  // at $FFFC/$FFFD. The sequence leaves S three lower, sets I and clears D.
  function* resetSeq(c) {
    c.stopped = false; c.waiting = false; c.nmiPending = false;
    yield R(c.pc); yield R(c.pc);
    yield R(0x100 | c.sp); yield R(0x100 | ((c.sp - 1) & 0xFF)); yield R(0x100 | ((c.sp - 2) & 0xFF));
    c.sp = (c.sp - 3) & 0xFF;
    const lo = yield R(0xFFFC, { vec: 1 });
    const hi = yield R(0xFFFD, { vec: 1 });
    c.pc = (hi << 8) | lo; c.I = true; c.D = false;
    yield* runLoop(c);
  }

  class CPU {
    constructor() {
      // Power-on state is undefined: random registers, random program counter.
      this.pc = (Math.random() * 65536) | 0;
      this.sp = r8(); this.A = r8(); this.X = r8(); this.Y = r8();
      for (const f of ['N', 'V', 'D', 'I', 'Z', 'C']) this[f] = Math.random() < 0.5;
      this.B = false;
      this.stopped = false; this.waiting = false;
      this.nmiPending = false; this.irqLine = false; this.resetArmed = false;
      this.gen = runLoop(this);
      this.cur = this.gen.next().value;
    }
    // Bit 5 always reads 1. B (bit 4) is kept as loaded; PLP and RTI clear it.
    P() {
      return (this.N << 7) | (this.V << 6) | 0x20 | (this.B << 4) | (this.D << 3) | (this.I << 2) | (this.Z << 1) | (+this.C);
    }
    setP(v) {
      this.B = !!(v & 0x10);
      this.N = !!(v & 0x80); this.V = !!(v & 0x40); this.D = !!(v & 8);
      this.I = !!(v & 4); this.Z = !!(v & 2); this.C = !!(v & 1);
    }
    // One rising edge of PHI2. env: {res, rdy, irq, nmiEdge, readBus()}.
    // Returns the bus cycle that just happened, with the data byte on the bus.
    edge(env) {
      if (env.res === 0) {
        this.resetArmed = true;
        return { a: this.cur.a, rw: 'r', d: env.readBus(), held: 'reset' };
      }
      let resetStart = false;
      if (this.resetArmed) {
        this.resetArmed = false;
        this.gen = resetSeq(this);
        this.cur = this.gen.next().value;
        resetStart = true;
      }
      if (env.nmiEdge) this.nmiPending = true;
      this.irqLine = env.irq === 0;
      const cyc = this.cur;
      if (env.rdy === 0) {
        return Object.assign({}, cyc, { d: cyc.rw === 'r' ? env.readBus() : cyc.d, held: 'rdy', sync: 0 });
      }
      let d;
      if (cyc.rw === 'r') { d = env.readBus(); this.cur = this.gen.next(d).value; }
      else { d = cyc.d; this.cur = this.gen.next().value; }
      return Object.assign({}, cyc, { d, resetStart });
    }
  }

  // Cycle count with all-zero data, flags clear, branches not taken.
  function baseCycles(op) {
    const c = Object.create(CPU.prototype);
    Object.assign(c, { pc: 0x200, sp: 0xFF, A: 0, X: 0, Y: 0, N: false, V: false, D: false, I: true, Z: false, C: false });
    const g = exec(c, op);
    let n = 1, step = g.next();
    while (!step.done) { n++; step = g.next(0); }
    return n;
  }

  // One instruction (opcode fetch + execution), for the reference tests.
  function* instruction(c) {
    const op = yield R(c.pc, { sync: 1 });
    c.pc = (c.pc + 1) & 0xFFFF;
    yield* exec(c, op);
  }

  const root = typeof window !== 'undefined' ? window : globalThis;
  root.CPU = CPU;
  root.baseCycles = baseCycles;
  root.cpuInstruction = instruction;
})();
