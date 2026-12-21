# Assembly

Typing a program byte by byte works, but you have to know that `LDA #$FF` is `A9 FF` and count by hand where `JMP`
jumps to. An *assembler* does that for you: you write the instructions by their names, it writes the bytes. The
Editor now has an **Assembly** tab beside the hex one, and the assembler is the one of the processor on your
workbench, the [W65C02S](part:core.w65c02s): nothing to download or build.

## Read the chip back

1. Drag the EEPROM onto the [programmer](part:core.programmer) and press "Read chip → Editor". The hex tab shows the
   blink program as you wrote it: `A9 FF 8D 02 60 A9 55 8D 00 60 A9 AA 8D 00 60 4C 05 80`. Read it back one
   instruction at a time: `A9` is `LDA` with the next byte as its value, `8D` is `STA` with the next two bytes as an
   address, low byte first, and `4C` is `JMP`.

## Mnemonics

Each instruction has a three-letter name, its *mnemonic*: `LDA` loads the accumulator, `STA` stores it, `JMP` jumps.

2. In the Assembly tab, write these lines and press "Assemble":

```asm
  .org $8000
  lda #$ff
  sta $6002
```

The first line tells the assembler where the bytes go; it comes back below.

3. Open the hex tab: the image starts with `A9 FF 8D 02 60`, the first five bytes of the blink program. Every byte the
   source does not write is `$00`.

The assembler reads `lda` and `LDA` alike. Everything after a `;` is a comment, for you only.

## Indent every instruction

Whatever starts in the first column is a *label*, a name for an address. That is why every instruction above starts
with spaces.

4. Remove the spaces before `lda` and assemble: the assembler refuses, and underlines `lda` with the reason. Put the
   spaces back.

## `#` and `$`

5. Remove the `#` from `lda #$ff` and assemble. The first byte becomes `A5`: without `#`, `$ff` is no longer a value
   but an address, and `lda $ff` loads the byte found at address `$FF`. Put the `#` back.
6. Remove the `$` and assemble. `#ff` is now refused: without `$` a number is decimal, and `ff` is not a decimal
   number. `#255` gives `A9 FF` again; `sta 6002` would store at the decimal address 6002, `$1772`.

`$` writes a number in hexadecimal, `%` in binary, nothing in decimal; `#` makes it the value itself.

## Write the whole loop

7. Write the rest of the blink program in mnemonics:

```asm
  .org $8000
  lda #$ff
  sta $6002

  lda #$55
  sta $6000
  lda #$aa
  sta $6000
  jmp $8005
```

Assemble and look at the hex tab: the program is there, but the reset vector is not.

## `.org`

A line starting with a `.` is a *directive*: an order to the assembler, not an instruction for the processor.
`.org` says at which address the next bytes go.

8. Remove the `.org $8000` line and assemble. The assembler refuses: with no `.org`, it starts at address `$0000`,
   where the processor does not find the EEPROM. The processor reaches the chip from `$8000`, chip address `$0000`
   being CPU address `$8000`; that is where the program goes. Put the line back, indented like an instruction.

## `.word` and the reset vector

`.word` writes a 16-bit value as two bytes, low byte first, exactly as the processor reads an address.

9. At the end, add:

```asm
  .org $fffc
  .word $8000
```

The reset vector, `$00 $80`, lands at `$FFFC`, chip address `$7FFC`.

## 32,768 bytes

An assembler writes a file from the first byte to the last, the gaps filled with zeros. With the vector at
`$FFFC`–`$FFFD`, the file would stop two bytes short of the end of the chip. Add one more `.word $0000` after the
vector, for the interrupt vector at `$FFFE`, and the file covers `$8000` to `$FFFF`: exactly the 32,768 bytes of the
EEPROM. In the game the Editor's image is always 32,768 bytes, so the line changes nothing here, but it keeps the
listing the same as you would burn it.

## Labels

Counting that the loop starts at `$8005` is the assembler's job too. A label in the first column, followed by `:`,
names the address of what comes next.

10. Name the start `reset:` and the loop `loop:`, jump to `loop` and point the vector at `reset`:

```asm
  .org $8000

reset:
  lda #$ff
  sta $6002

loop:
  lda #$55
  sta $6000
  lda #$aa
  sta $6000
  jmp loop

  .org $fffc
  .word reset
  .word $0000
```

11. Assemble it. The hex tab holds the blink program exactly as you typed it in hex, with `4C 05 80` for `jmp loop`
    and `00 80` at `$7FFC`. Write it to the EEPROM, put it back and run: the LEDs blink as before.

When the source and the image no longer match, because you changed one of them since you last assembled, the Assembly
tab says the image is not up to date. A chip written with the programmer keeps the source it was written with, and
"Read chip → Editor" brings it back.

## Rotate through the carry

Now that the assembler counts the bytes for you, changing the program is a matter of a few lines. `ror`, *rotate
right*, shifts every bit of the accumulator one place to the right: bit 0 goes into the carry flag, and the carry
comes back into bit 7. The carry is a ninth bit, hidden from the LEDs.

12. Change the loop to load `$50` once, then rotate it and show it, again and again:

```asm
  .org $8000

reset:
  lda #$ff
  sta $6002

  lda #$50
loop:
  ror
  sta $6000
  jmp loop

  .org $fffc
  .word reset
  .word $0000
```

`lda #$50` stays out of the loop: inside, it would load the same value again at every turn.

13. Assemble, write the EEPROM, put it back and reset. Two lit LEDs walk along the row, one step per store. Once a
    turn, a lit LED leaves one end and stays away for a step before it comes back at the other: it is in the carry,
    the hidden ninth position. The carry is whatever it was after the reset, so you may see a third lit LED
    travelling with the other two.

The **Rotation** validation watches the same eight LEDs as Blink, in the same order. It waits for `$50`, then checks
each step of `ror` through the carry, always the same way, for two whole turns: 18 steps.

## A faster clock

At {core.clock-module.grade.slow.frequency}, each turn of the loop takes several seconds. The clock module also comes
at {core.clock-module.grade.fast.frequency}, for {core.clock-module.grade.fast.price}. It is equipment: you buy it
once, out of a positive balance, and keep it. It goes on sale in the Shop once you have moved on from *Assembly* to the
tech that follows it. Your clock module is then the faster one, and its knob turns on to 20, 50, 100, 200 and
{core.clock-module.grade.fast.frequency}.
