#!/usr/bin/env python3
"""Installs the pinned Godot .NET editor, its export templates and the .NET SDK under .tools/.

Nothing global: no package manager, no PATH change, nothing in %APPDATA% or ~/.local. The editor
runs in self-contained mode (a `._sc_` file beside it), so its settings and the export templates
live in `.tools/<engine>/editor_data/`. Launch it through tools/godot.ps1 / tools/godot.sh, which
put the local SDK first.

The pins (URL, hash, version) are read from Docs/DEPENDENCIES.md, the one source of truth. Every
archive is cached in .tools/ and checked against its hash, downloaded or cached; a mismatching
download is discarded. Existing files are never overwritten, so a second run only verifies.
Only the x86_64 export templates of the host platform are extracted (the archive holds every
platform).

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
    INSTALL_HINT, PLATFORMS, archive_name, dotnet_environment, engine_dir, engine_path,
    load_pins, platform_key, project_root, tools_dir,
)

TEMPLATES_ROOT = "templates/"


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


def install_engine(root: str, pins: dict, key: str) -> str:
    archive = fetch(pins["engine"], tools_dir(root))
    extract_zip(archive, tools_dir(root))
    engine = engine_path(root, pins, key)
    if not os.path.isfile(engine):
        raise InstallError(f"The engine was not found at {engine} after extraction.")
    # Self-contained mode: settings, cache and export templates stay beside the editor.
    open(os.path.join(engine_dir(root, pins), "._sc_"), "a").close()
    return engine


def install_sdk(root: str, pins: dict, key: str) -> str:
    sdk_dir = os.path.join(tools_dir(root), "dotnet")
    sdk_exe = os.path.join(sdk_dir, PLATFORMS[key]["sdk_exe"])
    archive = fetch(pins["sdk"], tools_dir(root))
    if not os.path.isfile(sdk_exe):  # never extract over an existing SDK
        os.makedirs(sdk_dir, exist_ok=True)
        if archive.endswith(".zip"):
            extract_zip(archive, sdk_dir)
        else:
            extract_tar(archive, sdk_dir)
    return sdk_exe


def install_templates(root: str, pins: dict, key: str) -> str:
    """Extracts version.txt and the host platform's x86_64 templates into
    editor_data/export_templates/<version.txt>/. Returns that folder."""
    archive = fetch(pins["templates"], tools_dir(root))
    prefix = TEMPLATES_ROOT + PLATFORMS[key]["template_prefix"]
    with zipfile.ZipFile(archive) as zipped:
        try:
            version = zipped.read(TEMPLATES_ROOT + "version.txt").decode("utf-8").strip()
        except KeyError as error:
            raise InstallError(f"{archive} has no {TEMPLATES_ROOT}version.txt.") from error
        destination = os.path.join(engine_dir(root, pins), "editor_data", "export_templates", version)
        wanted = [entry for entry in zipped.infolist()
                  if entry.filename == TEMPLATES_ROOT + "version.txt"
                  or (entry.filename.startswith(prefix) and "x86_64" in entry.filename
                      and not entry.is_dir())]
        if len(wanted) < 2:
            raise InstallError(f"{archive} has no {prefix}* templates.")
        for entry in wanted:
            relative = entry.filename[len(TEMPLATES_ROOT):]
            write_member(zipped, entry, entry_target(destination, relative))
    return destination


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

    engine = install_engine(root, pins, key)
    sdk_exe = install_sdk(root, pins, key)
    templates = install_templates(root, pins, key)

    env = dict(os.environ, **dotnet_environment(root))
    version = run_version([engine, "--headless", "--version"], env)
    if not (version.startswith(pins["engine"]["version"]) and "mono" in version):
        raise InstallError(f"Expected Godot {pins['engine']['version']} .NET, got {version!r}")
    sdk_version = run_version([sdk_exe, "--version"], env)
    if sdk_version != pins["sdk"]["version"]:
        raise InstallError(f"Expected .NET SDK {pins['sdk']['version']}, got {sdk_version!r}")

    print(f"Installed Godot {version} at {engine}")
    print(f"Installed .NET SDK {sdk_version} at {sdk_exe}")
    print(f"Installed export templates at {templates}")
    launcher = "tools\\godot.ps1" if key == "windows" else "bash tools/godot.sh"
    print(f"Next: {launcher} -e opens the editor with the local SDK (see Docs/DEPENDENCIES.md).")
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
