#!/bin/sh
# Downloads the CPU reference tests into tests/data (git-ignored).
#   - Tom Harte's WDC 65C02 single-step tests: the first ~250 KB of each opcode file
#     (about 600 tests per opcode; the full set is ~1 GB). Pass "full" to get everything.
#   - Klaus Dormann's prebuilt 6502 and 65C02 functional test images.
set -e
cd "$(dirname "$0")"
mkdir -p data/harte data/klaus
range="-r 0-250000"
[ "$1" = "full" ] && range=""
for i in $(seq 0 255); do printf '%02x\n' "$i"; done |
  xargs -P 16 -I{} curl -sf $range -o data/harte/{}.json \
    https://raw.githubusercontent.com/SingleStepTests/65x02/main/wdc65c02/v1/{}.json || true
for f in 6502_functional_test.bin 65C02_extended_opcodes_test.bin; do
  curl -sf -o "data/klaus/$f" "https://raw.githubusercontent.com/Klaus2m5/6502_65C02_functional_tests/master/bin_files/$f"
done
echo "Done. Run:"
echo "  node tests/harte.js tests/data/harte"
echo "  node tests/klaus.js tests/data/klaus/6502_functional_test.bin 3469"
echo "  node tests/klaus.js tests/data/klaus/65C02_extended_opcodes_test.bin 24f1"
