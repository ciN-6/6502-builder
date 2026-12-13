#!/usr/bin/env bash
# Thin wrapper: the logic lives in tools/install.py. PowerShell twin: tools/install.ps1.
# shellcheck disable=SC2086
here="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
for python in python3 python "py -3"; do
  if $python -c 'import sys; sys.exit(sys.version_info < (3, 9))' > /dev/null 2>&1; then
    exec $python "$here/install.py" "$@"
  fi
done
echo "install.sh: Python 3.9 or newer is required (python3, python or py -3 on PATH). Install it from https://www.python.org/downloads/" >&2
exit 1
