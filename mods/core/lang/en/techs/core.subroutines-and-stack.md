# Subroutines and the stack

Your program sends the same block for every instruction and again for every character. Written once as a *subroutine*, the
block will be called as often as needed. You will see it shrink the program, then break it, and you will follow the processor
call by call until you find why.

The [Arduino Mega](part:core.arduino-mega) stays wired as it is: it will tell you what the processor does. You need nothing
else, and nothing to buy.

## Write the block once

A subroutine is a label followed by code that ends with `rts`. The program goes to it with `jsr`, which means *jump to
subroutine*, and `rts`, *return from subroutine*, brings it back to the instruction after the `jsr`.

1. After `jmp loop`, at the very end of the program, write the block that sends an instruction to the LCD, with `rts` as its
   last line:

```asm
lcd_instruction:
  sta PORTB
  lda #0          ; an instruction
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA
  rts
```

2. Where the program sent an instruction, keep the line that puts it in A and replace the block by a call. For the first one:

```asm
  lda #%00111000  ; function set: 8 bits, two lines
  jsr lcd_instruction
```

Do the same for the four other instructions: display on, entry mode, clear the display and the second line.

## One call per character

The block that sends a character differs by one line: RS stays high.

3. Write it right after `lcd_instruction`, and in that order: the steps below read what the processor finds there.

```asm
print_char:
  sta PORTB
  lda #RS         ; a character
  sta PORTA
  lda #(RS | E)
  sta PORTA
  lda #RS
  sta PORTA
  rts
```

4. For each of the thirteen characters, keep the line that puts it in A and call `print_char`. Here is the whole program, to
   copy. Leave out `ldx #$ff` and `txs`, which you may have seen elsewhere: you will add them at the end.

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

  lda #%00111000  ; function set: 8 bits, two lines
  jsr lcd_instruction

  lda #%00001110  ; display on, cursor on
  jsr lcd_instruction

  lda #%00000110  ; entry mode: move right
  jsr lcd_instruction

  lda #%00000001  ; clear the display
  jsr lcd_instruction

  lda #"H"
  jsr print_char

  lda #"e"
  jsr print_char

  lda #"l"
  jsr print_char

  lda #"l"
  jsr print_char

  lda #"o"
  jsr print_char

  lda #","
  jsr print_char

  lda #" "
  jsr print_char

  lda #%11000000  ; go to the start of the second line
  jsr lcd_instruction

  lda #"w"
  jsr print_char

  lda #"o"
  jsr print_char

  lda #"r"
  jsr print_char

  lda #"l"
  jsr print_char

  lda #"d"
  jsr print_char

  lda #"!"
  jsr print_char

loop:
  jmp loop

lcd_instruction:
  sta PORTB
  lda #0          ; an instruction
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA
  rts

print_char:
  sta PORTB
  lda #RS         ; a character
  sta PORTA
  lda #(RS | E)
  sta PORTA
  lda #RS
  sta PORTA
  rts

  .org $fffc
  .word reset
  .word $0000
```

## Shorter, a little slower

5. Assemble. The program is much shorter, and each call costs a few cycles: `jsr` takes 6 and `rts` 6, around a block that
   has not changed.

| | Before | After |
|---|---|---|
| Size, without the vectors | 373 bytes | 141 bytes |
| Each call | none | 12 cycles more: `jsr` 6, `rts` 6 |

## The screen stays blank

6. Switch the workbench off before you take the EEPROM out. Write the new program, put the chip back, switch on and reset.

The screen stays blank. This is expected: the program is right, and something is missing from this computer. Follow the
processor with the Arduino to see what.

## Follow the call

7. Put the clock module in **STEP**, hold the reset button for a pulse or two, let go, and step on until the Arduino shows
   the read of `$20` at `$800C`: the opcode of `jsr`.

A `jsr` takes 6 cycles. Its address, `$8067`, is two bytes after the opcode, low byte first. The return address goes on the
**stack**, an area of memory the processor writes to. The Arduino shows an address from `$0100` to `$01FF`: call it *T*.

| Cycle | Address | Data | R/W | What happens |
|---|---|---|---|---|
| 1 | `$800C` | `$20` | r | The opcode of `jsr` |
| 2 | `$800D` | `$67` | r | The low byte of the subroutine's address |
| 3 | T | `$67` | r | An internal cycle: the processor reads the stack and uses nothing; the bus still holds the last byte |
| 4 | T | `$80` | W | The high byte of the return address, `$800E` |
| 5 | T − 1 | `$0E` | W | The low byte of the return address |
| 6 | `$800E` | `$80` | r | The high byte of the subroutine's address |

The return address is the one of the last byte of the `jsr`, and `rts` will add 1 to it. The next cycle is already the first
of the subroutine, at `$8067`. Step on through it: it sends the instruction to `$6000` and pulses `E` on `$6001`, as before.

## Follow the return

8. Step on to the read of `$60` at `$8079`: the opcode of `rts`.

An `rts` also takes 6 cycles. It reads back the two bytes the `jsr` wrote, and goes to the address they make.

| Cycle | Address | Data | R/W | What happens |
|---|---|---|---|---|
| 1 | `$8079` | `$60` | r | The opcode of `rts` |
| 2 | `$807A` | `$8D` | r | The next byte, which it does not use |
| 3 | T − 2 | `$8D` | r | An internal cycle, on the stack |
| 4 | T − 1 | `$8D` | r | The low byte of the return address |
| 5 | T | `$8D` | r | The high byte of the return address |
| 6 | `$8D8D` | — | r | It reads where those two bytes lead |

The two addresses are the ones the `jsr` wrote, and the processor reads `$8D` at both: nothing keeps what was written there,
so the bus still holds the last byte it carried, the `$8D` of the `sta` that starts `print_char`, which follows the `rts`.
The return address becomes `$8D8D`, and the processor is lost there.

## The stack

The stack is the page of memory from `$0100` to `$01FF`. A register of the processor, **S**, the stack pointer, holds the low
byte of the address where the next byte goes. `jsr` writes there, then moves S down by one, twice; `rts` moves S up by two
and reads. Like the other registers, S holds anything after a power-up: that is why the `jsr` wrote at T, a place nobody
chose.

## Choose the start

The stack should start at the top, `$01FF`, and grow down. S cannot be loaded directly: load X, then copy it with `txs`.

9. At the start of the program, right after `reset:`, add:

```asm
  ldx #$ff
  txs
```

10. Switch off, write the EEPROM, put it back, switch on and reset. Step to the first `jsr`: it now writes at `$01FF` and
    `$01FE`, whatever the power-up.

The program being three bytes longer, the `jsr` is now at `$800F`, and it returns to `$8011`.

| | Before the call | After the call |
|---|---|---|
| `$01FF` | nothing yet | `$80` |
| `$01FE` | nothing yet | `$11` |
| S | `$FF` | `$FD` |

The tech succeeds as soon as an `rts` reads those two addresses, whatever it finds there. The screen is still blank, and
that is expected: the stack has nowhere to keep what the `jsr` writes. The computer needs a memory it can write to.
