; Stage 3, step 4: without "#" the operand is an address (A9 becomes A5),
; and without "$" the address is decimal (6002 is $1772).
  lda $ff
  sta 6002
