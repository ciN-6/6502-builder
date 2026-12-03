// Stage 1 missions. Each objective's check(G) is evaluated every frame.
// G exposes: w(pin) -> connection, probed(pin), S (game state), st (mission stats).
'use strict';

const HIGH = c => c === 'vcc' || c === 'pu';

const STAGES = [
  { id: 1, name: 'The bare processor', locked: false },
  { id: 2, name: 'A ROM full of instructions', locked: true },
  { id: 3, name: 'Hello, world', locked: true },
];

const MISSIONS = [
  {
    id: 'power',
    title: 'Power to the chip',
    story: `
      <p>On your breadboard sits a <b>W65C02S</b> — a modern, still-in-production version of the 6502,
      a design from 1975 that ended up inside a whole generation of home computers and game consoles.</p>
      <p>Right now it is just a piece of plastic. Before it can do anything, it needs power.
      Click any pin's socket to wire it, and click a pin's name to read its datasheet entry.</p>`,
    objectives: [
      { text: 'Connect <b>VDD</b> (pin 8) to +5 V', check: G => G.w('VDD') === 'vcc' },
      { text: 'Connect <b>VSS</b> (pin 21) to ground', check: G => G.w('VSS') === 'gnd' },
    ],
    hints: [
      'In the datasheet VDD is positive power and VSS is ground.',
      'Click the socket next to pin 8 and choose "+5 V (direct)". Then do pin 21 with "Ground (direct)".',
    ],
  },
  {
    id: 'inputs',
    title: 'Tie down the inputs',
    story: `
      <p>Powered up, the chip still would not do much. Go round the pins one by one.</p>
      <p><b>Outputs</b> are driven by the processor: if you don't care about them yet, leave them unconnected.
      <b>Inputs</b> are different — the processor reacts to whatever is on them, and an unconnected input
      just floats and picks up noise. Give every input a sensible level so the processor can run.</p>
      <p><i>Two inputs — the clock and reset — get their own missions next.</i></p>`,
    objectives: [
      { text: '<b>RDY</b> high, so the processor runs instead of halting', check: G => HIGH(G.w('RDY')) },
      { text: '<b>IRQB</b> high, so no interrupt is requested', check: G => HIGH(G.w('IRQB')) },
      { text: '<b>NMIB</b> high, so no non-maskable interrupt fires', check: G => HIGH(G.w('NMIB')) },
      { text: '<b>BE</b> high, so the processor can drive its buses', check: G => HIGH(G.w('BE')) },
      { text: '<b>SOB</b> high, as the datasheet recommends', check: G => HIGH(G.w('SOB')) },
      { text: 'Nothing connected to <b>NC</b>, no output tied to a supply', check: G => G.w('NC') === 'none' && G.outputsSafe() },
    ],
    hints: [
      'The inputs on this chip are RDY (2), IRQB (4), NMIB (6), BE (36), PHI2 (37), SOB (38) and RESB (40).',
      'Names ending in B are active low: they do their thing when pulled low. Tie them to +5 V to keep them quiet.',
    ],
  },
  {
    id: 'clock',
    title: 'Give it a heartbeat',
    story: `
      <p>Like every computer, this one needs a clock. You could plug a 10 MHz crystal oscillator straight into PHI2 —
      but then everything would happen ten million times a second.</p>
      <p>Instead, use the adjustable <b>clock module</b> on the bench: you can slow it down, stop it, and
      single-step it one clean pulse at a time.</p>
      <p>That only works because the W65C02S is <b>fully static</b>: its registers survive a stopped clock.
      The original NMOS 6502 would lose its registers if its clock stopped or ran too slowly.</p>`,
    objectives: [
      { text: 'Connect <b>PHI2</b> (pin 37) to the clock module', check: G => G.w('PHI2') === 'clock' },
    ],
    hints: [
      'PHI2 is pin 37 on the right-hand side. Pick "Clock module output".',
      'Try the 10 MHz oscillator later if you are curious — then switch back.',
    ],
  },
  {
    id: 'reset',
    title: 'A reset button',
    story: `
      <p>The last input is <b>RESB</b>. It has to be high while the processor runs, but you also need a way
      to bring it low to reset the processor.</p>
      <p>The classic answer: tie it to +5 V through a 1 kΩ resistor, and put a pushbutton between the pin and ground.
      Not pressed, the resistor holds the pin high. Pressed, the button shorts it to ground.</p>`,
    objectives: [
      { text: 'Connect <b>RESB</b> (pin 40) to a reset circuit', check: G => G.w('RESB') === 'reset' },
    ],
    hints: [
      'Wiring RESB straight to +5 V would run fine, but you could never reset the processor.',
      'Pick "Reset circuit: 1 kΩ pull-up + button to ground" for pin 40.',
    ],
  },
  {
    id: 'leds',
    title: 'Is anybody home?',
    story: `
      <p>Everything the processor needs is connected. Switch on the power, start the clock and press reset.
      Is it doing anything? Hard to tell — nothing is connected to its outputs.</p>
      <p>Hook a few <b>LEDs</b> (each with a 220 Ω resistor to ground) to the first five address lines, A0 to A4,
      and watch.</p>`,
    objectives: [
      { text: 'LEDs on <b>A0–A4</b> (pins 9–13)', check: G => ['A0', 'A1', 'A2', 'A3', 'A4'].every(p => G.w(p) === 'led') },
      { text: 'Turn on the bench power', check: G => G.S.powered && !!G.S.cpu },
      { text: 'Start the clock running', check: G => G.S.clock.running },
      { text: 'Watch the LEDs for 10 clock pulses', check: G => G.st.ledEdges >= 10 },
    ],
    hints: [
      'The address lines A0–A4 are pins 9 to 13, on the left side.',
      'The power switch and the clock module\'s Run button are on the bench below the breadboard.',
    ],
  },
  {
    id: 'arduino',
    title: 'Bring in the Arduino',
    story: `
      <p>Something is happening… but five LEDs don't say much, and watching all forty pins by eye is hopeless.</p>
      <p>A logic analyzer could capture every signal, but for a circuit this slow an <b>Arduino Mega</b> is plenty
      — and it has around fifty digital inputs. Wire all <b>sixteen address lines</b> to it.</p>
      <p>Then connect the clock to <b>Arduino pin 2</b>. The sketch attaches an interrupt to that pin, so it prints
      exactly one line per rising clock edge instead of spewing lines as fast as it can loop.</p>`,
    objectives: [
      { text: 'Wire <b>A0–A15</b> to the Arduino', check: G => ADDR_PINS.every(G.probed) },
      { text: 'Wire the clock (<b>PHI2</b>) to Arduino pin 2', check: G => G.probed('PHI2') },
      { text: 'Get 10 lines on the serial monitor, one per clock pulse', check: G => G.st.clockLines >= 10 },
    ],
    hints: [
      'Open any address pin\'s menu: there is a button to wire all of A0–A15 at once.',
      'If the monitor spews lines even with the clock stopped, the clock isn\'t wired to the Arduino yet. Tick "Also wire to Arduino pin 2" on PHI2.',
    ],
  },
  {
    id: 'databus',
    title: 'Watch the data bus',
    story: `
      <p>Addresses are only half the story. Wire the eight <b>data lines</b> to the Arduino as well,
      plus the <b>R/W</b> line to Arduino pin 3.</p>
      <p>The sketch then prints each cycle in hex: the address, <code>r</code> or <code>W</code> for read or write,
      and the byte on the data bus.</p>`,
    objectives: [
      { text: 'Wire <b>D0–D7</b> to the Arduino', check: G => DATA_PINS.every(G.probed) },
      { text: 'Wire <b>RWB</b> (pin 34) to Arduino pin 3', check: G => G.probed('RWB') },
      { text: 'Log 20 cycles with address, R/W and data', check: G => G.st.dataLines >= 20 },
      { text: 'Catch the processor <b>writing</b> to the data bus', check: G => G.st.sawWrite },
    ],
    hints: [
      'The data pins D7–D0 are pins 26–33 on the right-hand side. Their menu can wire all eight at once.',
      'Writes happen now and then. Let the clock run a bit faster with the speed slider.',
    ],
  },
  {
    id: 'predictable',
    title: 'Feed it something predictable',
    story: `
      <p>The address jumps all over the place, the data looks random, and it reads and writes seemingly at random.</p>
      <p>Here's why: whenever it <i>reads</i>, nothing is driving the data pins except the Arduino, which only listens.
      So the processor reads garbage — and garbage instructions mean garbage behaviour.</p>
      <p>Give every data line a default value through a <b>1 kΩ resistor</b> to +5 V or ground.
      If the processor ever writes, it can easily overpower a resistor — a direct wire would fight it.
      Set the data bus to <b><code>1110 1010</code></b> (D7 down to D0).</p>`,
    objectives: [
      {
        text: 'D7…D0 = <code>1110 1010</code> through 1 kΩ resistors',
        check: G => DATA_PINS.every((p, i) => G.w(p) === (((0xEA >> i) & 1) ? 'pu' : 'pd')),
      },
      { text: 'Watch the processor read the same byte 10 times in a row', check: G => G.st.eaMax >= 10 },
      { text: 'Notice the address counting up, one by one', check: G => G.st.countMax >= 6 },
    ],
    hints: [
      'D7 is pin 26 and D0 is pin 33. A 1 means "1 kΩ resistor to +5 V", a 0 means "1 kΩ resistor to ground".',
      'Bit pattern: D7=1, D6=1, D5=1, D4=0, D3=1, D2=0, D1=1, D0=0.',
      'If the address isn\'t counting, press reset — something may have left the processor in a strange state.',
    ],
  },
  {
    id: 'resetseq',
    title: 'Follow the reset sequence',
    story: `
      <p>Things are much more predictable now. So what happens on reset? The datasheet says: a reset sequence of
      <b>seven clock cycles</b>, then the processor loads its program counter from the <b>reset vector</b> —
      the low byte at <code>$FFFC</code> and the high byte at <code>$FFFD</code> — and starts the program there.</p>
      <p>Stop the clock, press <b>Reset</b>, then <b>Step</b> the clock and count. Which bytes does it read from the
      vector? Where does it go next?</p>`,
    objectives: [
      { text: 'Watch it read the reset vector at <code>$FFFC</code> and <code>$FFFD</code>', check: G => G.st.rs >= 3 && G.fullLogging() },
      { text: 'See it start fetching instructions at <code>$EAEA</code>', check: G => G.st.rs === 4 && G.st.rsStartAddr === 0xEAEA },
      { text: 'Single-step through the whole sequence, clock stopped', check: G => G.st.rsManualDone },
    ],
    hints: [
      'Order matters: Stop the clock, press Reset once, then press Step and watch the monitor.',
      'Seven steps of housekeeping, then $FFFC, then $FFFD. The vector it reads is made of whatever is on the data bus.',
    ],
  },
  {
    id: 'quiz',
    title: 'What did it just run?',
    story: `
      <p>The processor read <code>$EA</code> from both <code>$FFFC</code> and <code>$FFFD</code>, jumped to
      <code>$EAEA</code>, and read <code>$EA</code> there too — as an instruction. Then it moves to the next address
      every two clock pulses, forever.</p>
      <p>Open the <b>Opcode matrix</b> (top right) and look up row E, column A.</p>`,
    quiz: [
      { id: 'q1', q: 'What instruction is opcode $EA?', options: ['LDA', 'NOP — no operation', 'JMP', 'BRK'], answer: 1 },
      { id: 'q2', q: 'How many clock cycles does each one take?', options: ['1', '2', '3', '7'], answer: 1 },
      {
        id: 'q3', q: 'Why does the program start at $EAEA?',
        options: [
          'The 6502 always starts at $EAEA',
          'It read $EA as both bytes of the reset vector, because $EA is all it can ever read',
          'The Arduino told it to',
          'Pressing reset sets every register to $EA',
        ],
        answer: 1,
      },
    ],
    objectives: [
      { text: 'Identify opcode $EA', check: G => G.S.quiz.q1 === 1 },
      { text: 'Count its clock cycles', check: G => G.S.quiz.q2 === 1 },
      { text: 'Explain where the program starts', check: G => G.S.quiz.q3 === 1 },
    ],
    hints: [
      'In the matrix, the row is the first hex digit and the column the second. The little "i" under it means implied addressing.',
      'Look at the serial monitor: how many lines does each address appear on?',
    ],
  },
];
