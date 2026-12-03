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
  function branch(c, off) { c.pc = (c.pc + ((off << 24) >> 24)) & 0xFFFF; }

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

  function operate(c, mn, v) {
    switch (mn) {
      case 'LDA': c.A = nz(c, v); break; case 'LDX': c.X = nz(c, v); break; case 'LDY': c.Y = nz(c, v); break;
      case 'AND': c.A = nz(c, c.A & v); break; case 'ORA': c.A = nz(c, c.A | v); break; case 'EOR': c.A = nz(c, c.A ^ v); break;
      case 'ADC': { const s = c.A + v + (c.C ? 1 : 0); c.V = !!(~(c.A ^ v) & (c.A ^ s) & 0x80); c.C = s > 0xFF; c.A = nz(c, s); break; }
      case 'SBC': { const s = c.A - v - (c.C ? 0 : 1); c.V = !!((c.A ^ v) & (c.A ^ s) & 0x80); c.C = s >= 0; c.A = nz(c, s); break; }
      case 'CMP': case 'CPX': case 'CPY': { const r = { CMP: c.A, CPX: c.X, CPY: c.Y }[mn]; c.C = r >= v; nz(c, r - v); break; }
      case 'BIT': c.Z = (c.A & v) === 0; c.N = !!(v & 0x80); c.V = !!(v & 0x40); break;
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

  function* exec(c, op) {
    const { mn, mode } = OPS[op];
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
        c.setP(yield* pull(c));
        const lo = yield* pull(c); const hi = yield* pull(c);
        c.pc = (hi << 8) | lo; return;
      }
      case 'JMP': {
        const lo = yield* fetch(c);
        const hi = yield R(c.pc);
        if (mode === 'abs') { c.pc = (hi << 8) | lo; return; }
        c.pc = (c.pc + 1) & 0xFFFF;
        let p = (hi << 8) | lo;
        if (mode === 'iax') p = (p + c.X) & 0xFFFF;
        yield R(c.pc - 1);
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
        if (mn === 'PLP') c.setP(v); else c[mn[2]] = nz(c, v);
        return;
      }
      case 'WAI': case 'STP':
        yield R(c.pc); yield R(c.pc);
        if (mn === 'WAI') c.waiting = true; else c.stopped = true;
        return;
    }

    if (mode === 'rel') {
      const off = yield* fetch(c);
      if (BRANCH[mn](c)) { yield R(c.pc); branch(c, off); }
      return;
    }
    if (mode === 'zpr') {
      const zp = yield* fetch(c);
      const v = yield R(zp); yield R(zp);
      const off = yield* fetch(c);
      const bit = (v >> +mn[3]) & 1;
      if (mn.startsWith('BBS') === !!bit) { yield R(c.pc); branch(c, off); }
      return;
    }
    if (mode === 'imp' || mode === 'acc') { yield R(c.pc); implied(c, mn); return; }
    if (mode === 'imm') { operate(c, mn, yield* fetch(c)); return; }

    let a;
    switch (mode) {
      case 'zp': a = yield* fetch(c); break;
      case 'zpx': case 'zpy': {
        const z = yield* fetch(c); yield R(c.pc - 1);
        a = (z + (mode === 'zpx' ? c.X : c.Y)) & 0xFF; break;
      }
      case 'abs': { const lo = yield* fetch(c); const hi = yield* fetch(c); a = (hi << 8) | lo; break; }
      case 'abx': case 'aby': {
        const lo = yield* fetch(c); const hi = yield* fetch(c);
        a = (((hi << 8) | lo) + (mode === 'abx' ? c.X : c.Y)) & 0xFFFF;
        if (STORES.has(mn) || RMW.has(mn)) yield R(c.pc - 1);
        break;
      }
      case 'izx': {
        const z = yield* fetch(c); yield R(c.pc - 1);
        const lo = yield R((z + c.X) & 0xFF); const hi = yield R((z + c.X + 1) & 0xFF);
        a = (hi << 8) | lo; break;
      }
      case 'izy': case 'izp': {
        const z = yield* fetch(c);
        const lo = yield R(z); const hi = yield R((z + 1) & 0xFF);
        a = (((hi << 8) | lo) + (mode === 'izy' ? c.Y : 0)) & 0xFFFF; break;
      }
    }
    if (STORES.has(mn)) { yield W(a, { STA: c.A, STX: c.X, STY: c.Y, STZ: 0 }[mn]); return; }
    if (RMW.has(mn) || /^[RS]MB/.test(mn)) {
      const v = yield R(a, { lock: 1 }); yield R(a, { lock: 1 });
      yield W(a, rmw(c, mn, v), { lock: 1 }); return;
    }
    operate(c, mn, yield R(a));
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

  // Seven cycles of internal housekeeping (all reads on the 65C02),
  // then the reset vector at $FFFC/$FFFD.
  function* resetSeq(c) {
    c.stopped = false; c.waiting = false; c.nmiPending = false;
    yield R(c.pc); yield R(c.pc); yield R(c.pc); yield R(c.pc + 1);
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
      this.stopped = false; this.waiting = false;
      this.nmiPending = false; this.irqLine = false; this.resetArmed = false;
      this.gen = runLoop(this);
      this.cur = this.gen.next().value;
    }
    P() {
      return (this.N << 7) | (this.V << 6) | 0x20 | (this.D << 3) | (this.I << 2) | (this.Z << 1) | (+this.C);
    }
    setP(v) {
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

  window.CPU = CPU;
  window.baseCycles = baseCycles;
})();
