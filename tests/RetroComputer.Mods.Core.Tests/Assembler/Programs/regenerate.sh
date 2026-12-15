#!/bin/sh
# Regenerates the expected binaries of the assembler tests with vasm, the reference the built-in
# assembler matches byte for byte. vasm is a development tool only: its licence forbids shipping it,
# so it is never committed, and the tests read only the binaries this script writes.
#
# Needs vasm6502_oldstyle on the PATH (http://sun.hasenbraten.de/vasm/, built with CPU=6502
# SYNTAX=oldstyle). Run from anywhere:
#   sh tests/RetroComputer.Mods.Core.Tests/Assembler/Programs/regenerate.sh
set -eu
cd "$(dirname "$0")"

# The game's assembler: -Fbin, -dotdir and -c02 are always on.
for source in *.s; do
    vasm6502_oldstyle -Fbin -dotdir -c02 -quiet -o "${source%.s}.bin" "$source"
done

# The WDC instructions (RMB, SMB, BBR, BBS, WAI, STP), which vasm only accepts with -wdc02;
# the game accepts them since the W65C02S's opcode table has them.
for source in wdc02/*.s; do
    vasm6502_oldstyle -Fbin -dotdir -wdc02 -quiet -o "${source%.s}.bin" "$source"
done
