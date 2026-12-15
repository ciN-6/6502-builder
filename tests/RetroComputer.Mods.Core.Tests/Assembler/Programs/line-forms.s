; The forms a line takes in vasm's oldstyle syntax.
BASE=$0200
LIMIT = BASE+$10	; a tab before the comment

	.org $c000
label_alone:
label_colon: nop
label_no_colon	nop
  indented: lda #1
  indented_alone:
data .byte "a;b", ';'
text: .asciiz 'say "hi"'
	.word label_alone,label_colon , LIMIT
upper: LDX #$0A
	Sta BASE,X
	ROR A
	jmp (upper)

;comment in column 1
       ; indented comment
