# Waiting on the LCD

Have the whole message appear at 1 MHz, and fast: `Hello, ` on the first line, `world!` on the second, at 2,000 characters
a second or more. The LCD needs a moment to carry out each byte it receives. Your program will learn to wait for exactly
that long, and no longer.

You start from the build of the clean clock. There is nothing to buy.

## Take the block out

1. The message asked for is `Hello, ` and `world!`, with no block in front. In your program, remove the four lines of the
   full block: `lda #$00`, `sta PORTB`, `lda #$ff` and `jsr print_char`. Assemble, write the EEPROM, put it back, switch on
   and reset.

The screen stays blank. The display does not even come on.

## Count the cycles

At 1 MHz a cycle lasts 1 µs. From one pulse on [E](pin:core.lcd-8x2/6) to the next, the program runs these instructions:

| Instructions | Cycles |
|---|---|
| `rts`, back from the send | 6 |
| `lda` of the next byte | 2 |
| `jsr` to the send | 6 |
| `sta PORTB` | 4 |
| `lda` and `sta PORTA`, three times | 18 |
| Total | 36 |

The LCD needs 37 µs to carry out an instruction or a character, and 1.52 ms to clear the screen. While it is busy, it does
not take anything: the byte is lost, with no error. 36 µs is just too short. The second instruction, the one that turns the
display on, is already lost.

## Make the program wait

A `nop` does nothing and takes 2 cycles: 2 µs. You will put the same number of them at the start of the two subroutines,
right under `lcd_instruction:` and under `print_char:`. After each change: assemble, write the EEPROM, put it back, switch
on and reset.

2. Put ten in each.

```asm
  nop
  nop
  nop
  nop
  nop
  nop
  nop
  nop
  nop
  nop
```

The display comes on, with its cursor in the first cell, and no character. A send now takes 56 µs, enough for most
instructions, not for the clear: every letter arrives while the screen is still being cleared.

3. Make it 20 in each: copy the ten lines and paste them under themselves. Nothing more.
4. Make it 100 in each. `world!` shows, alone, on the second line: the clear has ended somewhere in the middle of the
   message.
5. Make it 750 in each: copy a block of 100 and paste it until you have 700, then add five blocks of ten. The whole message
   is there.

A send now takes 36 + 2 × 750 = 1,536 µs, just over the 1.52 ms of the clear. Try 740 if you like: 1,516 µs, and the `H`
is missing.

The **Whole message** validation does not fill. The message goes at fewer than 500 characters a second: only the clear is
that slow, and every send waits as long as it does.

## Look at E

6. Drag the tip of **CH1** of the [oscilloscope](part:core.oscilloscope) to a free hole in the column of
   [PA7](pin:core.w65c22/9), whose wire goes to E, and its ground to the **−** rail just below, a few holes away.
7. On the front of the oscilloscope or in its tab, set the time base to 5 ms a division, CH1 to 2 V a division, the
   trigger's source to CH1 and its mode to **Single**. Leave the slope on **Rising**.
8. With the power on and the message on the screen, press **ARM**, then press the reset button and release it.

One pulse for each byte sent, 18 in all, one every 1.5 ms: the frequency of CH1 reads about 650 Hz. The whole send takes
more than five divisions.

## Ask the LCD

The LCD can say when it is ready. With [RS](pin:core.lcd-8x2/4) at 0 and [RW](pin:core.lcd-8x2/5) at 1, it puts its **Busy
flag** on [DB7](pin:core.lcd-8x2/14) for as long as E is high: 1 while it is busy, 0 when it can take the next byte.

9. Remove every `nop`. Add this routine after the other subroutines, before `.org $fffc`:

```asm
lcd_wait:
  pha
  lda #%00000000  ; port B: inputs
  sta DDRB
lcd_busy:
  lda #RW
  sta PORTA
  lda #(RW | E)
  sta PORTA
  lda PORTB
  and #%10000000  ; the Busy flag, on DB7
  bne lcd_busy

  lda #RW
  sta PORTA
  lda #%11111111  ; port B: outputs again
  sta DDRB
  pla
  rts
```

10. Make this the first line of `lcd_instruction` and of `print_char`:

```asm
  jsr lcd_wait
```

To read, port B must be made of inputs: it is the LCD that drives these eight lines now. `pha` puts the byte to be sent
away on the stack and `pla` brings it back.

11. Assemble, write the EEPROM, put it back, switch on and reset. The whole message is there at once, and the **Whole
    message** validation is filled: about 4,000 characters a second.

## Compare on E

12. Press **ARM**, then reset, as in step 8.

The pulses now stand so close that they make one band, less than a division long, then nothing more. The program asks again
and again, and sends the next byte as soon as the LCD says it is ready. The same message has gone eight times faster.

A fixed wait has to be as long as the slowest case. Asking waits only as long as it takes.
