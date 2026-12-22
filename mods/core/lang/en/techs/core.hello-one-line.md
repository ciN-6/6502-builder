# Hello, world! on one line

LEDs show bits; a screen shows text. The [8×1 LCD](part:core.lcd-8x1) holds a small controller of its own: you send it
bytes, it draws the characters. It is a row of 8 cells, and `Hello, world!` has 13 characters, so the message will have
to scroll.

You need the LCD, a [potentiometer](part:core.potentiometer-10k) and 15 wires.

## Power

The board does not name its pins: pin 1 is at the top left of the connector, pin 2 beside it, pin 3 under pin 1, and so on
down to 14.

1. Lay the LCD beside the breadboard; its connector takes wires, like the Arduino's.
2. Wire [VSS](pin:core.lcd-8x1/1) to a **−** rail and [VDD](pin:core.lcd-8x1/2) to a **+** rail.

## Set the contrast

[V0](pin:core.lcd-8x1/3) sets the contrast: the closer it is to ground, the darker the dots. Set it now, before any
program for the LCD exists, and an empty screen will no longer be a mystery later.

3. Plant the potentiometer on the breadboard. Wire its [pin 1](pin:core.potentiometer-10k/1) to a **−** rail and its wiper,
   [pin 2](pin:core.potentiometer-10k/2), to V0. Its pin 3 stays free.
4. Switch the workbench on and turn the knob towards 0 until dark rectangles fill the row, one per cell. Then turn it back
   just enough for them to fade. The screen looks empty, and it is ready.

## Wire the ports

The LCD takes a whole byte at once, on DB0 to DB7: port B of the [65C22](part:core.w65c22) sends it. Three more lines, on
port A, say what to do with it:

- **RS** says what the byte is: 0 for an instruction, 1 for a character.
- **R/W** is 0 to write to the LCD, 1 to read from it. Here it is always 0.
- **E**, *enable*, is the signal to act: the LCD takes the byte when E goes from 1 back to 0.

5. Wire them:

| LCD | Pin | 65C22 |
|---|---|---|
| [DB0](pin:core.lcd-8x1/7) | 7 | [PB0](pin:core.w65c22/10) |
| [DB1](pin:core.lcd-8x1/8) | 8 | [PB1](pin:core.w65c22/11) |
| [DB2](pin:core.lcd-8x1/9) | 9 | [PB2](pin:core.w65c22/12) |
| [DB3](pin:core.lcd-8x1/10) | 10 | [PB3](pin:core.w65c22/13) |
| [DB4](pin:core.lcd-8x1/11) | 11 | [PB4](pin:core.w65c22/14) |
| [DB5](pin:core.lcd-8x1/12) | 12 | [PB5](pin:core.w65c22/15) |
| [DB6](pin:core.lcd-8x1/13) | 13 | [PB6](pin:core.w65c22/16) |
| [DB7](pin:core.lcd-8x1/14) | 14 | [PB7](pin:core.w65c22/17) |
| [E](pin:core.lcd-8x1/6) | 6 | [PA7](pin:core.w65c22/9) |
| [R/W](pin:core.lcd-8x1/5) | 5 | [PA6](pin:core.w65c22/8) |
| [RS](pin:core.lcd-8x1/4) | 4 | [PA5](pin:core.w65c22/7) |

The LEDs can stay on port B: they show in binary each byte you send. You can also remove them; the LCD works the same.

## Names for the addresses

`$6000` says little. The assembler lets you give a value a name with `=`, once, at the top of the source. The names start
in the first column, like labels, and produce no bytes.

6. In the Assembly tab, start a new program with the four registers of the 65C22, the three lines of port A, and the
   directions of both ports:

```asm
PORTB = $6000
PORTA = $6001
DDRB  = $6002
DDRA  = $6003

E  = %10000000
RW = %01000000
RS = %00100000

  .org $8000

reset:
  lda #%11111111  ; port B: eight outputs
  sta DDRB
  lda #%11100000  ; port A: PA7, PA6 and PA5 are outputs
  sta DDRA
```

`%` writes a number in binary, one digit per line of the port, bit 7 first: `E` is the bit of PA7, `RW` of PA6 and `RS` of
PA5.

## Send an instruction

Sending a byte always takes the same steps: put it on port B, set RS, then raise E and lower it again. The first
instruction, *function set*, tells the LCD how it is wired:

```asm
  lda #%00110000  ; function set: 8 bits, one line
  sta PORTB
  lda #0          ; an instruction
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA
```

Read it bit by bit. The first 1 from the left names the instruction, the bits after it are its options:

| Bits | Value | Meaning |
|---|---|---|
| 7 to 5 | `001` | Function set |
| 4 | `1` | Bytes come 8 bits at a time |
| 3 | `0` | One line |
| 2 | `0` | Characters of 5 × 8 dots |
| 1 and 0 | `00` | Not used |

Every other instruction reads the same way; the table is in the [LCD](part:core.lcd-8x1)'s datasheet. Two more finish the
initialisation. `%00001110` turns the display and its cursor on. `%00000110` makes the cursor move one cell right after
each character.

## The first character

A character is sent the same way, with RS at 1, before, during and after the pulse on E:

```asm
  lda #"H"
  sta PORTB
  lda #RS         ; a character
  sta PORTA
  lda #(RS | E)
  sta PORTA
  lda #RS
  sta PORTA
```

`"H"` is the code of the letter H, `$48`: the assembler looks it up for you. `RS | E` has both bits at 1.

7. Here is the whole program. Complete yours, assemble it, write the EEPROM, put it back and reset:

```asm
PORTB = $6000
PORTA = $6001
DDRB  = $6002
DDRA  = $6003

E  = %10000000
RW = %01000000
RS = %00100000

  .org $8000

reset:
  lda #%11111111  ; port B: eight outputs
  sta DDRB
  lda #%11100000  ; port A: PA7, PA6 and PA5 are outputs
  sta DDRA

  lda #%00110000  ; function set: 8 bits, one line
  sta PORTB
  lda #0          ; an instruction
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA

  lda #%00001110  ; display on, cursor on
  sta PORTB
  lda #0
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA

  lda #%00000110  ; entry mode: move right
  sta PORTB
  lda #0
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA

  lda #"H"
  sta PORTB
  lda #RS         ; a character
  sta PORTA
  lda #(RS | E)
  sta PORTA
  lda #RS
  sta PORTA

loop:
  jmp loop

  .org $fffc
  .word reset
  .word $0000
```

At {core.clock-module.grade.slow.frequency}, the `H` appears about 12 seconds after the reset. The program then jumps in
place: the LCD keeps the text in its own memory and redraws it by itself, so the processor has nothing left to do.

## Clear the display

8. Press the reset button again and wait: the screen shows `HH`. The LCD has no reset pin. It kept the first `H`, and the
   cursor after it.
9. Send one more instruction, right after the entry mode. `%00000001` erases the text and brings the cursor and the
   display back to the start:

```asm
  lda #%00000001  ; clear the display
  sta PORTB
  lda #0
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA
```

Assemble, write the EEPROM and reset: a single `H`, however many times you reset.

## The whole message

10. Copy the block that sends `"H"`, once for each character that follows, and change only the character: `"e"`, `"l"`,
    `"l"`, `"o"`, `","`, `" "`, `"w"`, `"o"`, `"r"`, `"l"`, `"d"`, `"!"`. The loop `jmp loop` stays at the end.
11. Assemble, write the EEPROM and reset. After about 43 seconds the whole message has been sent, but the screen stops at
    `Hello, w`. The LCD's memory holds all 13 characters; the screen shows the first 8.

## Make it scroll

`%00011000` shifts the display one cell to the left: the memory does not change, the 8 cells look at it one character
further.

12. Replace the loop at the end, `loop:` and `jmp loop`, with this one:

```asm
  lda #%00011000  ; shift the display one cell left
  sta PORTB
  lda #0          ; an instruction
  sta PORTA

scroll:
  lda #E
  sta PORTA
  lda #0
  sta PORTA
  jmp scroll
```

The byte stays on port B, so each pulse on E sends the same instruction again: the text moves one cell every
1.5 seconds.

13. Assemble, write the EEPROM and reset. The **Scrolling message** validation waits for `Hello, w`, then counts each shift:
    the tech succeeds at the fifth, when `, world!` shows, about 51 seconds after the reset.

The loop never ends. The LCD's line is 80 characters long, and the display comes back to the start after 80 shifts: at
{core.clock-module.grade.slow.frequency}, the screen stays empty for about 90 seconds before the message returns.

## Optional: a faster clock

The clock module at {core.clock-module.grade.fast.frequency} is now in the Shop, for
{core.clock-module.grade.fast.price}. You do not need it to succeed.

14. Buy it, put it in the place of the slow one and turn its knob up to {core.clock-module.grade.fast.frequency}. Reset: the
    message is written in about a second, then blurs. Each shift lasts 30 ms, too short to read, and the validation wants
    each view of the message to stay at least 250 ms.
15. Make the processor wait between two shifts. Replace the loop with this one:

```asm
scroll:
  lda #E
  sta PORTA
  lda #0
  sta PORTA

  ldx #50
wait:
  dex
  bne wait
  jmp scroll
```

`ldx #50` loads 50 into X, a register you had not used yet. `dex` takes 1 away from it, and `bne`, *branch if not equal*,
goes back to `wait` until X reaches 0. Fifty turns take about half a second at
{core.clock-module.grade.fast.frequency}: assemble, write the EEPROM and reset, and the message scrolls at a pace you can
read.
