"""Where the pinned toolchain lives under .tools/, shared by tools/install.py and tools/godot.py.

The pins (URL, hash, version) are read from the table of Docs/DEPENDENCIES.md, the one source
of truth: editing a pin there is enough. Linux x86_64 and Windows x64. Standard library only.
"""

from __future__ import annotations

import os
import platform
import re
from typing import Dict, Optional
from urllib.parse import urlparse

from pinned_download import InstallError, pin_of, table_rows

# Per platform: the labels of its rows in Docs/DEPENDENCIES.md and the name of the dotnet binary.
PLATFORMS = {
    "linux": {
        "engine_label": "Godot engine, .NET edition (Linux x86_64",
        "sdk_label": ".NET SDK (Linux x64",
        "sdk_exe": "dotnet",
        "template_prefix": "linux_",
    },
    "windows": {
        "engine_label": "Godot engine, .NET edition (Windows x64",
        "sdk_label": ".NET SDK (Windows x64",
        "sdk_exe": "dotnet.exe",
        "template_prefix": "windows_",
    },
}
TEMPLATES_LABEL = "Godot export templates, .NET edition"
INSTALL_HINT = {"linux": "bash tools/install.sh", "windows": "tools\\install.ps1"}


def project_root() -> str:
    return os.environ.get("SIX502_ROOT") or os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def tools_dir(root: str) -> str:
    return os.path.join(root, ".tools")


def dependencies_path(root: str) -> str:
    return os.environ.get("SIX502_DEPENDENCIES") or os.path.join(root, "Docs", "DEPENDENCIES.md")


def platform_key() -> Optional[str]:
    """'linux' or 'windows' on x86_64 / AMD64, else None."""
    if platform.machine().lower() not in ("x86_64", "amd64"):
        return None
    return {"Linux": "linux", "Windows": "windows"}.get(platform.system())


def read_pins(text: str, key: str) -> Dict[str, dict]:
    """{'engine', 'templates', 'sdk'} -> {'url', 'algorithm', 'hash', 'version'} for one platform."""
    layout = PLATFORMS[key]
    labels = {"engine": layout["engine_label"], "templates": TEMPLATES_LABEL, "sdk": layout["sdk_label"]}
    pins: Dict[str, dict] = {}
    for cells, line in table_rows(text):
        for name, label in labels.items():
            if not cells[0].startswith(label):
                continue
            pin = pin_of(cells)
            version = re.match(r"\d+(?:\.\d+)+", cells[1])
            if not (pin and version):
                raise InstallError(f"The {name} row of Docs/DEPENDENCIES.md is malformed: {line}")
            pins[name] = dict(pin, version=version.group(0))
    for name in labels:
        if name not in pins:
            raise InstallError(f"No {name} row for {key} in Docs/DEPENDENCIES.md.")
    return pins


def load_pins(root: str, key: str) -> Dict[str, dict]:
    with open(dependencies_path(root), encoding="utf-8") as handle:
        return read_pins(handle.read(), key)


def archive_name(pin: dict) -> str:
    return os.path.basename(urlparse(pin["url"]).path)


def engine_dir(root: str, pins: dict) -> str:
    """The folder the engine zip extracts to: the archive name without .zip."""
    return os.path.join(tools_dir(root), archive_name(pins["engine"])[: -len(".zip")])


def engine_path(root: str, pins: dict, key: str) -> str:
    """The engine executable: the _console exe on Windows, so output and exit codes reach the
    calling terminal."""
    folder = engine_dir(root, pins)
    stem = os.path.basename(folder)
    if key == "windows":
        return os.path.join(folder, stem + "_console.exe")
    return os.path.join(folder, stem.replace("_linux_x86_64", "_linux.x86_64"))


def dotnet_environment(root: str) -> Dict[str, str]:
    """The local .NET environment: the SDK and its caches stay under .tools/, so a system .NET is
    never picked up silently, by the editor, a C# build or an export."""
    base = tools_dir(root)
    dotnet_root = os.path.join(base, "dotnet")
    return {
        "DOTNET_ROOT": dotnet_root,
        "PATH": dotnet_root + os.pathsep + os.environ.get("PATH", ""),
        "NUGET_PACKAGES": os.path.join(base, "nuget", "packages"),
        "DOTNET_CLI_HOME": os.path.join(base, "dotnet-home"),
        "DOTNET_NOLOGO": "1",
        "DOTNET_CLI_TELEMETRY_OPTOUT": "1",
        "DOTNET_SKIP_FIRST_TIME_EXPERIENCE": "1",
    }
