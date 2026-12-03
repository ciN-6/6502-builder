// Runs a Klaus Dormann functional test image (https://github.com/Klaus2m5/6502_65C02_functional_tests)
// on game/js/cpu.js. The program loops on itself ("jmp *") when it finishes: at the success address
// if everything passed, anywhere else if a check failed.
//
//   node tests/klaus.js <image.bin> <successAddressHex> [startHex=0400]
//
// Known values for the prebuilt bin_files: 6502_functional_test.bin 3469, 65C02_extended_opcodes_test.bin 24f1.
'use strict';
const fs = require('fs');
const path = require('path');
const vm = require('vm');

const [bin, okHex, startHex = '0400'] = process.argv.slice(2);
if (!bin || !okHex) { console.error('usage: node tests/klaus.js <image.bin> <successHex> [startHex]'); process.exit(2); }

const ctx = vm.createContext({});
for (const f of ['opcodes.js', 'cpu.js'])
  vm.runInContext(fs.readFileSync(path.join(__dirname, '../game/js', f), 'utf8'), ctx, { filename: f });
const { CPU, cpuInstruction } = ctx;

const mem = new Uint8Array(65536);
mem.set(fs.readFileSync(bin).subarray(0, 65536));
const c = Object.create(CPU.prototype);
Object.assign(c, { pc: parseInt(startHex, 16), sp: 0xFF, A: 0, X: 0, Y: 0, stopped: false, waiting: false });
c.setP(0x24);

const ok = parseInt(okHex, 16);
let instructions = 0, cycles = 0;
const t0 = Date.now();
for (;;) {
  const before = c.pc;
  const g = cpuInstruction(c);
  let step = g.next();
  while (!step.done) {
    const cy = step.value;
    cycles++;
    if (cy.rw === 'r') step = g.next(mem[cy.a]);
    else { mem[cy.a] = cy.d; step = g.next(); }
  }
  instructions++;
  if (c.pc === before) break;                       // jmp * / branch-to-self: the test has ended
  if (instructions > 200e6) { console.log('gave up after 200M instructions'); process.exit(1); }
}
const hx = v => '$' + v.toString(16).toUpperCase().padStart(4, '0');
const secs = ((Date.now() - t0) / 1000).toFixed(1);
if (c.pc === ok) {
  console.log(`PASS ${path.basename(bin)}: reached ${hx(ok)} after ${instructions.toLocaleString()} instructions, ${cycles.toLocaleString()} cycles (${secs}s)`);
} else {
  console.log(`FAIL ${path.basename(bin)}: trapped at ${hx(c.pc)} after ${instructions.toLocaleString()} instructions — look it up in the .lst file`);
  console.log(`  A=${c.A.toString(16)} X=${c.X.toString(16)} Y=${c.Y.toString(16)} P=${c.P().toString(16)} S=${c.sp.toString(16)}`);
  process.exit(1);
}
