#!/usr/bin/env python3
"""Installs the pinned .NET SDK under .tools/dotnet/.

Nothing global: no package manager, no PATH change, nothing in %APPDATA% or ~/.local. Run the SDK
through tools/dotnet.ps1 / tools/dotnet.sh, which put it first and keep its caches in .tools/.

The pin (URL, hash, version) is read from Docs/DEPENDENCIES.md, the one source of truth. The
archive is cached in .tools/ and checked against its hash, downloaded or cached; a mismatching
download is discarded. An existing SDK is never overwritten, so a second run only verifies.

Linux x86_64 and Windows x64. Entry points: tools/install.ps1 and tools/install.sh (thin
wrappers). Standard library only.
"""

from __future__ import annotations

import os
import stat
import subprocess
import sys
import tarfile
import zipfile
from typing import Optional, Sequence

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from pinned_download import InstallError, entry_target, fetch_verified  # noqa: E402
from toolchain import (  # noqa: E402
    INSTALL_HINT, archive_name, dotnet_environment, load_pins, platform_key, project_root, sdk_path,
    tools_dir,
)


def fetch(pin: dict, base: str) -> str:
    archive = os.path.join(base, archive_name(pin))
    if not os.path.exists(archive):
        print(f"Downloading {pin['url']} ...", flush=True)
    return fetch_verified(pin["url"], archive, pin["algorithm"], pin["hash"], base)


def write_member(zipped: zipfile.ZipFile, entry: zipfile.ZipInfo, target: str) -> None:
    """Writes one zip member unless target exists (like `unzip -n`); keeps the executable bit."""
    if os.path.exists(target):
        return
    os.makedirs(os.path.dirname(target), exist_ok=True)
    with zipped.open(entry) as source, open(target, "wb") as out:
        while True:
            block = source.read(1 << 20)
            if not block:
                break
            out.write(block)
    if (entry.external_attr >> 16) & stat.S_IXUSR:
        os.chmod(target, os.stat(target).st_mode | stat.S_IXUSR | stat.S_IXGRP | stat.S_IXOTH)


def extract_zip(archive: str, destination: str) -> None:
    with zipfile.ZipFile(archive) as zipped:
        for entry in zipped.infolist():
            target = entry_target(destination, entry.filename)
            if entry.is_dir():
                os.makedirs(target, exist_ok=True)
            else:
                write_member(zipped, entry, target)


def extract_tar(archive: str, destination: str) -> None:
    with tarfile.open(archive) as tarred:
        for member in tarred.getmembers():
            entry_target(destination, member.name)
            if member.issym() or member.islnk():
                link = member.linkname if member.islnk() else os.path.join(os.path.dirname(member.name), member.linkname)
                entry_target(destination, link)
        tarred.extractall(destination)


def install_sdk(root: str, pins: dict, key: str) -> str:
    sdk_exe = sdk_path(root, key)
    sdk_dir = os.path.dirname(sdk_exe)
    archive = fetch(pins["sdk"], tools_dir(root))
    if not os.path.isfile(sdk_exe):  # never extract over an existing SDK
        os.makedirs(sdk_dir, exist_ok=True)
        if archive.endswith(".zip"):
            extract_zip(archive, sdk_dir)
        else:
            extract_tar(archive, sdk_dir)
    return sdk_exe


def run_version(argv: list, env: Optional[dict] = None) -> str:
    result = subprocess.run(argv, capture_output=True, text=True, env=env)
    if result.returncode != 0:
        raise InstallError(f"{os.path.basename(argv[0])} --version failed: {result.stderr.strip()}")
    return result.stdout.strip().splitlines()[-1] if result.stdout.strip() else ""


def install(root: str) -> int:
    key = platform_key()
    if key is None:
        raise InstallError("This installer supports Linux x86_64 and Windows x64 only.")
    pins = load_pins(root, key)
    os.makedirs(tools_dir(root), exist_ok=True)

    sdk_exe = install_sdk(root, pins, key)

    env = dict(os.environ, **dotnet_environment(root))
    sdk_version = run_version([sdk_exe, "--version"], env)
    if sdk_version != pins["sdk"]["version"]:
        raise InstallError(f"Expected .NET SDK {pins['sdk']['version']}, got {sdk_version!r}")

    print(f"Installed .NET SDK {sdk_version} at {sdk_exe}")
    launcher = "tools\\dotnet.ps1" if key == "windows" else "bash tools/dotnet.sh"
    print(f"Next: {launcher} test runs the tests with the local SDK (see Docs/DEPENDENCIES.md).")
    print(f"(Run {INSTALL_HINT[key]} again any time: it only verifies what is already there.)")
    return 0


def main(args: Sequence[str]) -> int:
    if list(args) in (["-h"], ["--help"]):
        print(__doc__)
        return 0
    if args:
        print("install takes no arguments (see --help).", file=sys.stderr)
        return 2
    try:
        return install(project_root())
    except (InstallError, OSError, zipfile.BadZipFile, tarfile.TarError) as error:
        print(str(error), file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
