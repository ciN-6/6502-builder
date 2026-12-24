# A message in memory

Have the LCD read `6502` on its first line and `Builder` on its second, from a text that your program keeps in memory and
prints with one short loop. To say something else, you will then only have to change that text.

You start from the build of *Waiting on the LCD*. There is nothing to buy.

## One loop for every character

So far each character has had its own `lda` and its own `jsr print_char`. A loop can send them all.

1. In your program, remove all the lines from `lda #"H"` to the `jsr print_char` that follows `lda #"!"`: the thirteen
   characters, and the instruction that goes to the second line. Put these lines in their place:

```asm
  ldx #0
print:
  lda message,x
  beq loop
  jsr print_char
  inx
  jmp print
```

`lda message,x` loads the byte that is X places after the label `message`. X starts at 0, and `inx` adds 1 to it: each
turn of the loop takes the next character. `print_char` leaves X as it is.

2. Under the line `jmp loop`, add the text:

```asm
message: .asciiz "6502Builder"
```

`.asciiz` puts these characters in the EEPROM, one byte each, followed by a byte at 0. The processor never runs them as
instructions: it stays on `jmp loop`, just before.

## The end of the text

That 0 tells the loop where to stop. Each time `lda` loads a byte, the processor notes whether it is 0 in its **Z flag**:
1 when the byte is 0, 0 otherwise. `beq` jumps only when the Z flag is 1. So at the end of the text the program goes to
`loop`, without sending the 0 to the LCD. Without `beq`, the loop would carry on into whatever follows the text, and never
stop.

3. Assemble, write the EEPROM, put it back, switch on and reset.

The first line reads `6502Buil` and the second stays empty. The **Whole message** validation does not fill.

## Forty characters to a line

The LCD keeps 40 characters for each line, and its screen shows the first 8 of them. The `der` of `Builder` is there, in
cells that you do not see. The 41st character is the first of the second line.

| Characters of the text | Where they go |
|---|---|
| 1 to 8 | First line, on the screen |
| 9 to 40 | First line, out of sight |
| 41 to 48 | Second line, on the screen |

4. Fill the first line with spaces: put 36 of them between `6502` and `Builder`. With the 4 characters of `6502`, that
   makes 40, and the `B` is the 41st.

```asm
message: .asciiz "6502                                    Builder"
```

5. Assemble, write the EEPROM, put it back, switch on and reset.

`6502` is on the first line, `Builder` on the second, and the **Whole message** validation is filled. With one space
fewer, the `B` stays out of sight at the end of the first line, and the second reads `uilder`. With one more, the word
starts in the second cell.
