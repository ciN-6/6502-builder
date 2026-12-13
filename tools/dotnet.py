#!/usr/bin/env python3
"""Runs the pinned .NET SDK of .tools/ with its caches kept in .tools/.

    .\\tools\\dotnet.ps1 test                         (Windows)
    bash tools/dotnet.sh run --project src/RetroComputer.View   (Linux)

Every argument goes to `dotnet` unchanged. The SDK is the one tools/install.py put in .tools/,
so a system .NET is never picked up silently. Standard library only.
"""

from __future__ import annotations

import os
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from toolchain import INSTALL_HINT, dotnet_environment, platform_key, project_root, sdk_path  # noqa: E402


def main() -> None:
    root = project_root()
    key = platform_key()
    if key is None:
        sys.exit("No pinned SDK for this platform: Linux x86_64 and Windows x64 only.")
    sdk = sdk_path(root, key)
    if not os.path.isfile(sdk):
        sys.exit(f"The pinned .NET SDK is missing from .tools/. Run {INSTALL_HINT[key]} first.")
    os.environ.update(dotnet_environment(root))
    args = [sdk, *sys.argv[1:]]
    if os.name == "nt":
        sys.exit(subprocess.call(args))  # os.execv does not pass the exit code on Windows
    os.execv(sdk, args)


if __name__ == "__main__":
    main()
