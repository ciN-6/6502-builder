"""Pinned, verified downloads for tools/install.py (adapted from retro_harbor).

The pin table of Docs/DEPENDENCIES.md (URL and hash per row), a download with retries, hash
checks (a mismatching download is discarded, a mismatching cached archive stops the install) and
the one rule for where an archive entry may land. Standard library only.
"""

from __future__ import annotations

import hashlib
import os
import re
import shutil
import tempfile
import time
import urllib.request
from typing import Dict, Iterator, List, Optional, Tuple

DOWNLOAD_ATTEMPTS = 4  # one try and three retries, 2 s apart
DOWNLOAD_TIMEOUT = 300  # seconds, per request


class InstallError(Exception):
    """A failure with a message meant for the user (stderr, exit code 1)."""


def table_rows(text: str) -> Iterator[Tuple[List[str], str]]:
    """(cells, line) of every markdown table row with at least four cells."""
    for line in text.splitlines():
        cells = [cell.strip() for cell in line.strip().strip("|").split("|")]
        if line.lstrip().startswith("|") and len(cells) >= 4:
            yield cells, line


def pin_of(cells: List[str]) -> Optional[Dict[str, str]]:
    """{'url', 'algorithm' ('sha256', 'sha512'), 'hash'} of a Component | Pin | URL | hash row,
    or None when the row has no link and hash. The hash cell is `hex` or SHA-512 `hex`."""
    link = re.search(r"\]\(((?:https?|file):[^)\s]+)\)", cells[2])
    hashed = re.search(r"(?:(SHA-\d+)\s+)?`([0-9a-fA-F]{64,128})`", cells[3])
    if not (link and hashed):
        return None
    algorithm = (hashed.group(1) or "SHA-256").replace("-", "").lower()
    return {"url": link.group(1), "algorithm": algorithm, "hash": hashed.group(2).lower()}


def file_digest(path: str, algorithm: str = "sha256") -> str:
    digest = hashlib.new(algorithm)
    with open(path, "rb") as handle:
        for block in iter(lambda: handle.read(1 << 20), b""):
            digest.update(block)
    return digest.hexdigest()


def download(url: str, destination: str) -> None:
    """Fetches url into destination, retrying like curl --retry 3 --retry-delay 2."""
    for attempt in range(1, DOWNLOAD_ATTEMPTS + 1):
        try:
            with urllib.request.urlopen(url, timeout=DOWNLOAD_TIMEOUT) as response, \
                    open(destination, "wb") as out:
                shutil.copyfileobj(response, out)
            return
        except OSError as error:
            if attempt == DOWNLOAD_ATTEMPTS:
                raise InstallError(f"Download failed for {url}: {error}") from error
            time.sleep(2)


def fetch_verified(url: str, archive: str, algorithm: str, expected: str, tools_dir: str) -> str:
    """Downloads archive once, verified before it is kept (a mismatching download is discarded),
    then verifies the cached file too. Returns the archive path."""
    if os.path.exists(archive):
        if not os.path.isfile(archive):
            raise InstallError(f"Archive path is not a file: {archive}")
    else:
        handle, partial = tempfile.mkstemp(prefix=".download.", dir=tools_dir)
        os.close(handle)
        try:
            download(url, partial)
            actual = file_digest(partial, algorithm)
            if actual != expected:
                raise InstallError(f"{algorithm.upper()} mismatch for downloaded {archive} "
                                   f"(expected {expected}, got {actual}). The download was discarded.")
            os.replace(partial, archive)
        finally:
            if os.path.exists(partial):
                os.remove(partial)
    actual = file_digest(archive, algorithm)
    if actual != expected:
        raise InstallError(f"{algorithm.upper()} mismatch for cached {archive} "
                           f"(expected {expected}, got {actual}).")
    return archive


def entry_target(destination: str, name: str) -> str:
    """Path of an archive entry under destination, refusing entries that escape it."""
    root = os.path.abspath(destination)
    target = os.path.abspath(os.path.join(root, *name.split("/")))
    if target != root and not target.startswith(root + os.sep):
        raise InstallError(f"Archive entry escapes destination: {name}")
    return target
