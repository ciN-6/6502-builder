; Every addressing mode of the 65C02, the forms a line takes, and expressions.
ptr = $10
table = $0300
COUNT = 10
MASK = (1 | 4) + 2

	.org $0400
start	lda #COUNT
start2: ldx #COUNT - 1
	LDY #<table
	ldy #>table
	lda #MASK & %110
	lda #~MASK
	lda #-1
	lda #'A'
	lda #COUNT * 3 / 2
	lda #1 << 4
	lda #$ff ^ $0f
	lda #(COUNT+2) >> 1

	; Implied, accumulator and stack
	nop
	asl
	asl a
	rol
	inc
	dec a
	pha
	phx
	phy
	plp
	plx
	ply
	rts
	rti
	brk

	; Page zero, chosen whenever the address fits in a byte
	lda ptr
	sta ptr + 1
	ldx ptr,y
	stx ptr,y
	lda ptr,x
	sta ptr, x
	stz ptr
	stz ptr,x
	tsb ptr
	trb ptr
	bit ptr,x
	lda forward_zp
	lda forward_zp,x

	; Absolute and indexed
	lda table
	sta table,x
	lda table,y
	stz table
	stz table,x
	tsb table
	trb table
	jmp start
	jsr start
	bit table,x
	ldx table,y
	sta ptr,y     ; no zp,y for STA: absolute
	lda forward_abs

	; Indirect
	lda (ptr),y
	sta (ptr,x)
	lda (ptr)
	sta (ptr)
	jmp (table)
	jmp (ptr)     ; JMP has no zp indirect: absolute
	jmp (table,x)
	lda (ptr + 2),y

	; Relative
back:
	bne back
	beq forward
	bcc forward
	bcs back
	bpl forward
	bmi back
	bvc forward
	bvs back
	bra back
forward:
	nop

	.word start, forward, $1234, COUNT
	.byte 1, $02, %11, "abc", 'd', -1, COUNT + 1
	.asciiz "end"

forward_zp = $20
forward_abs = $4567
