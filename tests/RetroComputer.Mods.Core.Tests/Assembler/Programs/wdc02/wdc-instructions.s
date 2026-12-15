; The WDC instructions of the W65C02S, which vasm only accepts with -wdc02.
flags = $12

  .org $8000
start:
  rmb0 flags
  smb7 flags
  bbr3 flags,start
  bbs4 flags,next
next:
  wai
  stp
