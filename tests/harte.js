// Runs game/js/cpu.js against Tom Harte's WDC 65C02 single-step tests
// (https://github.com/SingleStepTests/65x02, wdc65c02/v1): every bus cycle
// (address, data, read/write) and the final registers and memory must match.
//
//   node tests/harte.js <dir-with-xx.json-files> [maxTestsPerOpcode] [opcodeHex...]
//
// Get the data with tests/fetch-harte.sh. Truncated files are fine: only complete lines are used.
'use strict';
const fs = require('fs');
const path = require('path');
const vm = require('vm');

const [dir, maxArg, ...only] = process.argv.slice(2);
if (!dir) { console.error('usage: node tests/harte.js <dir> [max] [opcodes...]'); process.exit(2); }
const MAX = +maxArg || Infinity;

const ctx = vm.createContext({});
for (const f of ['opcodes.js', 'cpu.js'])
  vm.runInContext(fs.readFileSync(path.join(__dirname, '../game/js', f), 'utf8'), ctx, { filename: f });
const { CPU, cpuInstruction } = ctx;
const OPS = vm.runInContext("OPS", ctx);

function loadTests(file) {
  const out = [];
  for (const line of fs.readFileSync(file, 'utf8').split('\n')) {
    if (!line.startsWith('{')) continue;
    try { out.push(JSON.parse(line.trim().replace(/,$/, ''))); } catch { /* cut-off last line */ }
    if (out.length >= MAX) break;
  }
  return out;
}

function run(t) {
  const c = Object.create(CPU.prototype);
  const i = t.initial;
  Object.assign(c, { pc: i.pc, sp: i.s, A: i.a, X: i.x, Y: i.y, stopped: false, waiting: false });
  c.setP(i.p);
  const mem = new Map(i.ram);
  const cycles = [];
  const g = cpuInstruction(c);
  let step = g.next();
  while (!step.done) {
    const cy = step.value;
    if (cycles.length > 20) return { err: 'runaway (more than 20 cycles)' };
    if (cy.rw === 'r') {
      const v = mem.get(cy.a);
      cycles.push([cy.a, v === undefined ? null : v, 'read']);
      step = g.next(v === undefined ? 0 : v);
    } else {
      mem.set(cy.a, cy.d);
      cycles.push([cy.a, cy.d, 'write']);
      step = g.next();
    }
  }
  const f = t.final, errs = [];
  const got = { pc: c.pc, s: c.sp, a: c.A, x: c.X, y: c.Y, p: c.P() };
  for (const k of ['pc', 's', 'a', 'x', 'y', 'p'])
    if (got[k] !== f[k]) errs.push(`${k}: got ${hx(got[k])} want ${hx(f[k])}`);
  for (const [a, v] of f.ram) if (mem.get(a) !== v) errs.push(`ram[${hx(a)}]: got ${hx(mem.get(a))} want ${hx(v)}`);
  const want = t.cycles;
  const n = Math.max(want.length, cycles.length);
  for (let k = 0; k < n; k++) {
    const w = want[k], g2 = cycles[k];
    if (!w || !g2 || w[0] !== g2[0] || w[1] !== g2[1] || w[2] !== g2[2]) {
      errs.push(`cycle ${k + 1}: got ${fmt(g2)} want ${fmt(w)} (${cycles.length} vs ${want.length} cycles)`);
      break;
    }
  }
  return errs.length ? { err: errs.join('; ') } : null;
}
const hx = v => (v === undefined || v === null ? String(v) : '$' + v.toString(16).toUpperCase());
const fmt = c => (c ? `${hx(c[0])}=${hx(c[1])} ${c[2]}` : 'nothing');

let total = 0, failed = 0;
const failing = [];
const files = fs.readdirSync(dir).filter(f => /^[0-9a-f]{2}\.json$/.test(f))
  .filter(f => !only.length || only.includes(f.slice(0, 2)));
for (const f of files.sort()) {
  const tests = loadTests(path.join(dir, f));
  if (!tests.length) continue;
  let bad = 0, first = null;
  for (const t of tests) {
    const r = run(t);
    if (r) { bad++; if (!first) first = `${t.name}: ${r.err}`; }
  }
  total += tests.length; failed += bad;
  if (bad) failing.push(`${f.slice(0, 2)} ${OPS[parseInt(f, 16)].mn.padEnd(4)} ${bad}/${tests.length} fail — ${first}`);
}
console.log(failing.join('\n'));
console.log(`\n${total - failed}/${total} tests passed, ${failing.length} opcode(s) failing`);
process.exit(failed ? 1 : 0);
