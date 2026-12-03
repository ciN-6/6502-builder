// W65C02S 40-pin DIP pinout and datasheet notes (paraphrased).
'use strict';

const PIN_NAMES = [
  'VPB', 'RDY', 'PHI1O', 'IRQB', 'MLB', 'NMIB', 'SYNC', 'VDD',
  'A0', 'A1', 'A2', 'A3', 'A4', 'A5', 'A6', 'A7', 'A8', 'A9', 'A10', 'A11',
  'VSS', 'A12', 'A13', 'A14', 'A15',
  'D7', 'D6', 'D5', 'D4', 'D3', 'D2', 'D1', 'D0',
  'RWB', 'NC', 'BE', 'PHI2', 'SOB', 'PHI2O', 'RESB',
];

const ADDR_PINS = Array.from({ length: 16 }, (_, i) => 'A' + i);
const DATA_PINS = Array.from({ length: 8 }, (_, i) => 'D' + i);

const DIR_LABEL = { in: 'input', out: 'output', io: 'in / out', pwr: 'power', nc: 'no connect' };

const PIN_INFO = {
  VPB: { dir: 'out', title: 'Vector Pull', desc: 'Goes low while the processor is fetching an interrupt or reset vector. It is an output — the CPU drives it — so if you do not care about it, leave it unconnected.' },
  RDY: { dir: 'in', title: 'Ready', desc: 'Decides whether the processor runs or halts: high means run, low means stop and wait. The CPU definitely cares what is on this pin, so it must not float.' },
  PHI1O: { dir: 'out', title: 'Phase 1 clock out', desc: 'An inverted copy of the clock, offered to other chips. Output — nothing to hook up.' },
  IRQB: { dir: 'in', title: 'Interrupt Request', desc: 'Active low: bringing it low asks the processor to drop what it is doing and run an interrupt handler. Tie it high so nothing triggers an interrupt.' },
  MLB: { dir: 'out', title: 'Memory Lock', desc: 'Goes low during read-modify-write instructions so other bus masters keep out. Output.' },
  NMIB: { dir: 'in', title: 'Non-Maskable Interrupt', desc: 'Works like IRQB, except the processor cannot choose to ignore it. A falling edge triggers it. Tie it high.' },
  SYNC: { dir: 'out', title: 'Sync', desc: 'High during the clock cycle in which the processor fetches an opcode. Output.' },
  VDD: { dir: 'pwr', title: 'Positive supply', desc: 'Positive power for the chip: +5 V.' },
  VSS: { dir: 'pwr', title: 'Ground', desc: 'The 0 V ground reference.' },
  RWB: { dir: 'out', title: 'Read / Write', desc: 'Tells you which way the data bus is being used. High: the processor is reading, so the data pins are inputs. Low: it is writing, so the data pins are outputs.' },
  NC: { dir: 'nc', title: 'No connect', desc: 'Not connected to anything inside the chip. Do not connect anything here — easy.' },
  BE: { dir: 'in', title: 'Bus Enable', desc: 'Must be high for the processor to put anything on the address bus, data bus or R/W line. Low disconnects them so another device could take over the bus. We want it high all the time.' },
  PHI2: { dir: 'in', title: 'Clock input (Φ2)', desc: 'The system clock. Every rising edge moves the processor through one bus cycle. The W65C02S is a fully static design, so the clock can be held high or low — slowed, stopped, single-stepped — without losing the registers. The original 1975 NMOS 6502 forgot everything if its clock stopped or ran too slowly.' },
  SOB: { dir: 'in', title: 'Set Overflow', desc: 'A falling edge sets the overflow flag. The datasheet recommends against using it: just tie it high.' },
  PHI2O: { dir: 'out', title: 'Phase 2 clock out', desc: 'A buffered copy of the clock. Output.' },
  RESB: { dir: 'in', title: 'Reset', desc: 'Active low. It must be high while the processor runs, but you need a way to bring it low. After a reset, a short sequence runs and then the processor reads the reset vector — low byte from $FFFC, high byte from $FFFD — and starts executing the program at that address.' },
};
ADDR_PINS.forEach((n, i) => {
  PIN_INFO[n] = { dir: 'out', title: `Address line ${i}`, desc: `One of the sixteen address lines A0–A15. Together they hold the 16-bit address ($0000–$FFFF) the processor wants to read from or write to. All sixteen are outputs, so they can be left unconnected — or watched.` };
});
DATA_PINS.forEach((n, i) => {
  PIN_INFO[n] = { dir: 'io', title: `Data line ${i}`, desc: `One of the eight data bus lines D0–D7. They are inputs when the processor reads (R/W high) and outputs when it writes (R/W low). When the CPU reads, something has to be driving these pins — otherwise it reads garbage.` };
});

// Arduino Mega pins used in the video: A15..A0 on even pins 22..52,
// D7..D0 on odd pins 39..53, clock on pin 2 (interrupt), R/W on pin 3.
const ARDUINO_PIN = { PHI2: 2, RWB: 3 };
ADDR_PINS.forEach((n, i) => { ARDUINO_PIN[n] = 22 + 2 * (15 - i); });
DATA_PINS.forEach((n, i) => { ARDUINO_PIN[n] = 39 + 2 * (7 - i); });

const OUTPUT_PINS = PIN_NAMES.filter(n => PIN_INFO[n].dir === 'out');
