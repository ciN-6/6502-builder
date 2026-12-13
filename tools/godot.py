#!/usr/bin/env python3
"""Runs the pinned Godot .NET editor of .tools/ with the local .NET SDK first on PATH.

    .\\tools\\godot.ps1 -e --path game-godot          (open the editor, Windows)
    bash tools/godot.sh --headless --version          (Linux)

Every argument goes to Godot unchanged. The engine is the one tools/install.py put in .tools/,
found from the pins of Docs/DEPENDENCIES.md; SIX502_GODOT overrides it. Standard library only.
"""

from __future__ import annotations

import os
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from pinned_download import InstallError  # noqa: E402
from toolchain import INSTALL_HINT, dotnet_environment, engine_path, load_pins, platform_key, project_root  # noqa: E402


def find_engine(root: str) -> str:
    override = os.environ.get("SIX502_GODOT")
    if override:
        if not os.path.isfile(override):
            sys.exit(f"SIX502_GODOT does not point to a file: {override}")
        return override
    key = platform_key()
    if key is None:
        sys.exit("No pinned engine for this platform: set SIX502_GODOT to a Godot .NET executable.")
    try:
        engine = engine_path(root, load_pins(root, key), key)
    except (InstallError, OSError) as error:
        sys.exit(str(error))
    if not os.path.isfile(engine):
        sys.exit(f"The pinned Godot is missing from .tools/. Run {INSTALL_HINT[key]} first.")
    return engine


def main() -> None:
    root = project_root()
    os.environ.update(dotnet_environment(root))
    engine = find_engine(root)
    args = [engine, *sys.argv[1:]]
    if os.name == "nt":
        sys.exit(subprocess.call(args))  # os.execv does not pass the exit code on Windows
    os.execv(engine, args)


if __name__ == "__main__":
    main()
