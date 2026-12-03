// W65C02S opcode matrix: 16 rows (high nibble) x 16 columns (low nibble).
'use strict';

const OP_ROWS = [
  'BRK stk,ORA izx,---,---,TSB zp,ORA zp,ASL zp,RMB0 zp,PHP stk,ORA imm,ASL acc,---,TSB abs,ORA abs,ASL abs,BBR0 zpr',
  'BPL rel,ORA izy,ORA izp,---,TRB zp,ORA zpx,ASL zpx,RMB1 zp,CLC imp,ORA aby,INC acc,---,TRB abs,ORA abx,ASL abx,BBR1 zpr',
  'JSR abs,AND izx,---,---,BIT zp,AND zp,ROL zp,RMB2 zp,PLP stk,AND imm,ROL acc,---,BIT abs,AND abs,ROL abs,BBR2 zpr',
  'BMI rel,AND izy,AND izp,---,BIT zpx,AND zpx,ROL zpx,RMB3 zp,SEC imp,AND aby,DEC acc,---,BIT abx,AND abx,ROL abx,BBR3 zpr',
  'RTI stk,EOR izx,---,---,---,EOR zp,LSR zp,RMB4 zp,PHA stk,EOR imm,LSR acc,---,JMP abs,EOR abs,LSR abs,BBR4 zpr',
  'BVC rel,EOR izy,EOR izp,---,---,EOR zpx,LSR zpx,RMB5 zp,CLI imp,EOR aby,PHY stk,---,---,EOR abx,LSR abx,BBR5 zpr',
  'RTS stk,ADC izx,---,---,STZ zp,ADC zp,ROR zp,RMB6 zp,PLA stk,ADC imm,ROR acc,---,JMP ind,ADC abs,ROR abs,BBR6 zpr',
  'BVS rel,ADC izy,ADC izp,---,STZ zpx,ADC zpx,ROR zpx,RMB7 zp,SEI imp,ADC aby,PLY stk,---,JMP iax,ADC abx,ROR abx,BBR7 zpr',
  'BRA rel,STA izx,---,---,STY zp,STA zp,STX zp,SMB0 zp,DEY imp,BIT imm,TXA imp,---,STY abs,STA abs,STX abs,BBS0 zpr',
  'BCC rel,STA izy,STA izp,---,STY zpx,STA zpx,STX zpy,SMB1 zp,TYA imp,STA aby,TXS imp,---,STZ abs,STA abx,STZ abx,BBS1 zpr',
  'LDY imm,LDA izx,LDX imm,---,LDY zp,LDA zp,LDX zp,SMB2 zp,TAY imp,LDA imm,TAX imp,---,LDY abs,LDA abs,LDX abs,BBS2 zpr',
  'BCS rel,LDA izy,LDA izp,---,LDY zpx,LDA zpx,LDX zpy,SMB3 zp,CLV imp,LDA aby,TSX imp,---,LDY abx,LDA abx,LDX aby,BBS3 zpr',
  'CPY imm,CMP izx,---,---,CPY zp,CMP zp,DEC zp,SMB4 zp,INY imp,CMP imm,DEX imp,WAI imp,CPY abs,CMP abs,DEC abs,BBS4 zpr',
  'BNE rel,CMP izy,CMP izp,---,---,CMP zpx,DEC zpx,SMB5 zp,CLD imp,CMP aby,PHX stk,STP imp,---,CMP abx,DEC abx,BBS5 zpr',
  'CPX imm,SBC izx,---,---,CPX zp,SBC zp,INC zp,SMB6 zp,INX imp,SBC imm,NOP imp,---,CPX abs,SBC abs,INC abs,BBS6 zpr',
  'BEQ rel,SBC izy,SBC izp,---,---,SBC zpx,INC zpx,SMB7 zp,SED imp,SBC aby,PLX stk,---,---,SBC abx,INC abx,BBS7 zpr',
];

const OPS = [];
OP_ROWS.forEach((row, hi) => row.split(',').forEach((entry, lo) => {
  const [mn, mode] = entry.trim().split(' ');
  OPS[hi * 16 + lo] = mn === '---' ? { mn: '---', mode: 'imp', undef: true } : { mn, mode };
}));

const MODE_INFO = {
  imp: ['i', 'Implied'],
  acc: ['A', 'Accumulator'],
  imm: ['#', 'Immediate'],
  zp: ['zp', 'Zero page'],
  zpx: ['zp,x', 'Zero page indexed with X'],
  zpy: ['zp,y', 'Zero page indexed with Y'],
  izx: ['(zp,x)', 'Zero page indexed indirect'],
  izy: ['(zp),y', 'Zero page indirect indexed with Y'],
  izp: ['(zp)', 'Zero page indirect'],
  abs: ['a', 'Absolute'],
  abx: ['a,x', 'Absolute indexed with X'],
  aby: ['a,y', 'Absolute indexed with Y'],
  ind: ['(a)', 'Absolute indirect'],
  iax: ['(a,x)', 'Absolute indexed indirect'],
  rel: ['r', 'Program counter relative'],
  zpr: ['zp,r', 'Zero page, then relative branch'],
  stk: ['s', 'Stack'],
};

const MNEMONIC_INFO = {
  NOP: 'No operation: the processor does nothing and moves on to the next byte.',
  BRK: 'Software interrupt: pushes the program counter and status, then jumps through the vector at $FFFE/$FFFF.',
  JMP: 'Jump: load a new address into the program counter.',
  JSR: 'Jump to subroutine: push the return address, then jump.',
  RTS: 'Return from subroutine.',
  RTI: 'Return from interrupt.',
  LDA: 'Load the accumulator.', LDX: 'Load the X register.', LDY: 'Load the Y register.',
  STA: 'Store the accumulator.', STX: 'Store the X register.', STY: 'Store the Y register.', STZ: 'Store zero.',
  WAI: 'Wait for an interrupt (WDC 65C02 only).',
  STP: 'Stop the processor until the next reset (WDC 65C02 only).',
};
