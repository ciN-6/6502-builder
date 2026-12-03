// Stage 1 missions. Each objective's check(G) is evaluated every frame.
// G exposes: ext(pin) -> what the board connects to the pin (vcc gnd pu pd clock osc short div none),
// ohms(pin), hasLed(pin), hasButtonToGnd(pin), railPowered(kind), probed(signal), ardGround(),
// chip(), S (game state), st (mission stats).
'use strict';

const HIGH = c => c === 'vcc' || c === 'pu';

const STAGES = [
  { id: 1, name: 'The bare processor', locked: false },
  { id: 2, name: 'A ROM full of instructions', locked: true },
  { id: 3, name: 'Hello, world', locked: true },
];

const MISSIONS = [
  {
    id: 'seat',
    title: 'Seat the processor',
    story: `
      <p>On the bench: a breadboard, a parts bin, and a <b>W65C02S</b> — a modern, still-in-production version of the
      6502, the 1975 design that ended up inside a whole generation of home computers and game consoles.</p>
      <p>How a breadboard works: each short column of five holes (<b>a–e</b>, or <b>f–j</b>) is one metal strip, so
      anything plugged into the same strip is connected. The long rows at the top and bottom are the <b>power rails</b>.
      Hover any hole to see what it connects to.</p>
      <p>A chip goes <b>across the center gap</b>, so each of its pins gets its own strip.</p>`,
    objectives: [
      { text: 'Pick the <b>W65C02S</b> from the parts bin and seat it across the center gap', check: G => G.chip() },
    ],
    hints: [
      'Click "W65C02S" in the parts bin, move over the board, and click when the outline is green.',
      'Leave some free columns on either side — you\'ll want room for other parts later.',
    ],
  },
  {
    id: 'power',
    title: 'Power to the chip',
    story: `
      <p>The chip needs power. Run <b>jumper wires</b> from the bench supply to the breadboard's rails, then from the rails
      to the chip's power pins.</p>
      <p><b>VDD</b> (pin 8) is positive power and <b>VSS</b> (pin 21) is ground. Click a pin on the chip to read its
      datasheet entry. To reach a pin, put a wire in any free hole of that pin's strip.</p>`,
    objectives: [
      { text: 'Wire the supply\'s <b>+5V</b> to a <b>+</b> rail', check: G => G.railPowered('vcc') },
      { text: 'Wire the supply\'s <b>GND</b> to a <b>−</b> rail', check: G => G.railPowered('gnd') },
      { text: 'Connect <b>VDD</b> (pin 8) to +5 V', check: G => G.ext('VDD') === 'vcc' },
      { text: 'Connect <b>VSS</b> (pin 21) to ground', check: G => G.ext('VSS') === 'gnd' },
    ],
    hints: [
      'Pins 1–20 run left to right along the bottom of the chip (row f); pins 21–40 come back right to left along the top (row e).',
      'The top and bottom rails are not connected to each other. If you use both, add jumper wires between them.',
      'Wire colour "auto" picks red for +5 V, black for ground and yellow for the clock.',
    ],
  },
  {
    id: 'inputs',
    title: 'Tie down the inputs',
    story: `
      <p>Powered up, the chip still would not do much. Go round the pins one by one.</p>
      <p><b>Outputs</b> are driven by the processor: if you don't care about them yet, leave them unconnected.
      <b>Inputs</b> are different — the processor reacts to whatever is on them, and an unconnected input
      just floats and picks up noise. Wire every input that matters to a sensible level.</p>
      <p><i>Two inputs — the clock and reset — get their own missions next.</i></p>`,
    objectives: [
      { text: '<b>RDY</b> (pin 2) high, so the processor runs', check: G => HIGH(G.ext('RDY')) },
      { text: '<b>IRQB</b> (pin 4) high, so no interrupt is requested', check: G => HIGH(G.ext('IRQB')) },
      { text: '<b>NMIB</b> (pin 6) high, so no non-maskable interrupt fires', check: G => HIGH(G.ext('NMIB')) },
      { text: '<b>BE</b> (pin 36) high, so the processor can drive its buses', check: G => HIGH(G.ext('BE')) },
      { text: '<b>SOB</b> (pin 38) high, as the datasheet recommends', check: G => HIGH(G.ext('SOB')) },
      { text: 'Nothing on <b>NC</b>, no output tied to a supply', check: G => !G.pinConnected('NC') && G.outputsSafe() },
    ],
    hints: [
      'A short wire from each pin\'s strip to the nearest + rail is all it takes.',
      'Names ending in B are active low: they do their thing when pulled low. Tie them to +5 V to keep them quiet.',
    ],
  },
  {
    id: 'clock',
    title: 'Give it a heartbeat',
    story: `
      <p>Like every computer, this one needs a clock. The 10 MHz crystal oscillator could feed PHI2 directly —
      but then everything would happen ten million times a second.</p>
      <p>Instead, use the adjustable <b>clock module</b>: you can slow it down, stop it, and single-step it one clean
      pulse at a time (its controls are on the bench panel).</p>
      <p>That only works because the W65C02S is <b>fully static</b>: its registers survive a stopped clock.
      The original NMOS 6502 would lose its registers if its clock stopped or ran too slowly.</p>`,
    objectives: [
      { text: 'Wire the clock module\'s <b>CLK</b> output to <b>PHI2</b> (pin 37)', check: G => G.ext('PHI2') === 'clock' },
    ],
    hints: [
      'PHI2 is pin 37, on the top row of the chip, fourth from the right.',
      'Try the 10 MHz oscillator later if you are curious — then switch back.',
    ],
  },
  {
    id: 'reset',
    title: 'A reset button',
    story: `
      <p>The last input is <b>RESB</b> (pin 40). It must be high while the processor runs, but you also need a way
      to bring it low to reset the processor.</p>
      <p>The classic circuit: a <b>1 kΩ resistor</b> from the pin to +5 V, and a <b>pushbutton</b> from the pin to ground.
      Not pressed, the resistor holds the pin high. Pressed, the button connects it straight to ground — and the
      resistor keeps that from being a short circuit.</p>`,
    objectives: [
      { text: 'A <b>1 kΩ resistor</b> from RESB\'s strip to +5 V', check: G => (G.ext('RESB') === 'pu' && G.ohms('RESB') === 1000) || (G.ext('RESB') === 'gnd' && G.hasButtonToGnd('RESB')) },
      { text: 'A <b>pushbutton</b> from RESB\'s strip to ground', check: G => G.hasButtonToGnd('RESB') },
    ],
    hints: [
      'RESB is pin 40, the top-left pin of the chip. Its strip is rows a–e of that column.',
      'A resistor or button can bridge from a strip straight into a rail — or use a wire to get there.',
      'Wiring RESB straight to +5 V would run fine, but you could never reset the processor.',
    ],
  },
  {
    id: 'leds',
    title: 'Is anybody home?',
    story: `
      <p>Everything the processor needs is connected. Switch on the power, start the clock, and press your reset button.
      Is it doing anything? Hard to tell — nothing is connected to its outputs.</p>
      <p>Put <b>LEDs</b> on the first five address lines, A0 to A4 (pins 9–13). Each one needs a <b>220 Ω resistor</b>
      in series to limit the current, and goes to ground. LEDs only work one way round: current flows in at the
      <b>+ leg</b> (anode) and out to ground.</p>`,
    objectives: [
      { text: 'An LED with a 220 Ω resistor on each of <b>A0–A4</b>', check: G => ['A0', 'A1', 'A2', 'A3', 'A4'].every(G.hasLed) },
      { text: 'Turn on the bench power', check: G => G.S.powered && !!G.S.cpu },
      { text: 'Start the clock running', check: G => G.S.clock.running },
      { text: 'Watch the LEDs for 10 clock pulses', check: G => G.st.ledEdges >= 10 },
    ],
    hints: [
      'One way: resistor from A0\'s strip (rows g–j) to a free strip outside the chip, then the LED from that strip (+ leg) to the − rail.',
      'If an LED never lights, check it isn\'t in backwards: the + leg must face the address line.',
      'Running short of room? Wires can carry an address line to a free area of the board.',
    ],
  },
  {
    id: 'arduino',
    title: 'Bring in the Arduino',
    story: `
      <p>Something is happening… but five LEDs don't say much, and watching all forty pins by eye is hopeless.</p>
      <p>A logic analyzer could capture every signal, but for a circuit this slow an <b>Arduino Mega</b> is plenty
      — it has around fifty digital inputs. Its sketch expects <b>A15 on pin 22 down to A0 on pin 52</b>.
      Plug the <b>address ribbon cable</b> in to wire all sixteen at once.</p>
      <p>The Arduino also needs to share a <b>ground</b> with the breadboard, or its readings mean nothing.
      Then connect the clock to <b>Arduino pin 2</b>: the sketch attaches an interrupt to it and prints one line per
      rising edge instead of spewing lines as fast as it can loop.</p>`,
    objectives: [
      { text: 'Connect <b>A0–A15</b> to Arduino pins 52…22', check: G => ADDR_PINS.every(G.probed) },
      { text: 'Wire the Arduino\'s <b>GND</b> to the breadboard ground', check: G => G.ardGround() },
      { text: 'Wire the clock to Arduino <b>pin 2</b>', check: G => G.probed('PHI2') },
      { text: 'Get 10 lines on the serial monitor, one per clock pulse', check: G => G.st.clockLines >= 10 },
    ],
    hints: [
      'The "Address ribbon" button in the parts bin plugs a 16-wire ribbon between the chip\'s address strips and the Arduino.',
      'For the clock, run a wire from the clock module\'s CLK (or PHI2\'s strip) to Arduino pin 2.',
    ],
  },
  {
    id: 'databus',
    title: 'Watch the data bus',
    story: `
      <p>Addresses are only half the story. Connect the eight <b>data lines</b> too — the sketch expects
      <b>D7 on pin 39 up to D0 on pin 53</b> — plus the <b>R/W</b> line on Arduino <b>pin 3</b>.</p>
      <p>The sketch then prints each cycle in hex: the address, <code>r</code> or <code>W</code> for read or write,
      and the byte on the data bus.</p>`,
    objectives: [
      { text: 'Connect <b>D0–D7</b> to Arduino pins 53…39', check: G => DATA_PINS.every(G.probed) },
      { text: 'Wire <b>RWB</b> (pin 34) to Arduino pin 3', check: G => G.probed('RWB') },
      { text: 'Log 20 cycles with address, R/W and data', check: G => G.st.dataLines >= 20 },
      { text: 'Catch the processor <b>writing</b> to the data bus', check: G => G.st.sawWrite },
    ],
    hints: [
      'There is a data ribbon in the parts bin too.',
      'Writes happen now and then. Let the clock run faster with the speed slider.',
    ],
    // Data lines tied to fixed levels limit the processor to a few bytes, which usually means it never
    // writes (with $EA it only ever runs NOPs) — the last objective would never complete.
    notice: G => {
      const tied = DATA_PINS.filter(p => ['pu', 'pd', 'vcc', 'gnd'].includes(G.ext(p)));
      if (G.st.sawWrite || !tied.length) return null;
      return `${tied.length === 8 ? 'Every data line is' : `${tied.length} data line${tied.length > 1 ? 's are' : ' is'}`} already
        tied to a fixed level, so the processor can only read the few bytes those connections allow — and those
        usually never make it write. <b>Take the data-line resistors off for now</b> so the bus floats again;
        you'll put them back in the next mission.`;
    },
  },
  {
    id: 'predictable',
    title: 'Feed it something predictable',
    story: `
      <p>The address jumps all over the place, the data looks random, and it reads and writes seemingly at random.</p>
      <p>Here's why: whenever it <i>reads</i>, nothing is driving the data pins except the Arduino, which only listens.
      So the processor reads garbage — and garbage instructions mean garbage behaviour.</p>
      <p>Give every data line a default value with a <b>1 kΩ resistor</b> to +5 V or ground. If the processor ever writes,
      it can easily overpower a resistor — a direct wire would fight it. Set the data bus to
      <b><code>1110 1010</code></b> (D7 down to D0).</p>`,
    objectives: [
      {
        text: 'D7…D0 = <code>1110 1010</code> through 1 kΩ resistors',
        check: G => DATA_PINS.every((p, i) => G.ext(p) === (((0xEA >> i) & 1) ? 'pu' : 'pd') && G.ohms(p) === 1000),
      },
      { text: 'Watch the processor read the same byte 10 times in a row', check: G => G.st.eaMax >= 10 },
      { text: 'Notice the address counting up, one by one', check: G => G.st.countMax >= 6 },
    ],
    hints: [
      'D7 is pin 26 and D0 is pin 33, along the top of the chip. Their strips run up to the top rails.',
      'A 1 means a resistor up to the + rail, a 0 means a resistor to the − rail: D7=1, D6=1, D5=1, D4=0, D3=1, D2=0, D1=1, D0=0.',
      'If the address isn\'t counting, press reset — something may have left the processor in a strange state.',
    ],
  },
  {
    id: 'resetseq',
    title: 'Follow the reset sequence',
    story: `
      <p>Things are much more predictable now. So what happens on reset? The datasheet says: when RESB goes back high,
      a reset sequence lasting <b>seven clock cycles</b> runs, and the processor loads its program counter from the
      <b>reset vector</b> — the low byte at <code>$FFFC</code> and the high byte at <code>$FFFD</code> — then starts
      the program there.</p>
      <p>Stop the clock, press your <b>reset button</b>, then <b>Step</b> the clock and count. Which bytes does it read from
      the vector? Where does it go next?</p>`,
    objectives: [
      { text: 'Watch it read the reset vector at <code>$FFFC</code> and <code>$FFFD</code>', check: G => G.st.rs >= 3 && G.fullLogging() },
      { text: 'See it start fetching instructions at <code>$EAEA</code>', check: G => G.st.rs === 4 && G.st.rsStartAddr === 0xEAEA },
      { text: 'Single-step through the whole sequence, clock stopped', check: G => G.st.rsManualDone },
    ],
    hints: [
      'Order matters: Stop the clock, click your pushbutton once, then press Step and watch the monitor.',
      'Seven cycles: two at the program counter, three on the stack page ($01xx), then $FFFC and $FFFD. The vector it reads is made of whatever is on the data bus.',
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
