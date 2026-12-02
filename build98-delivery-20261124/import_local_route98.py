"""Stage a Surveyor export, original profile capture or supported loose Classic map."""

import argparse
import hashlib
import json
import os
from pathlib import Path
import tempfile
from time import time_ns
from zipfile import BadZipFile

from import_local_kuid98 import SOURCE_ERRORS, data_root, is_tzarc_name, legacy_root, lock_store, reparse, safe_member

MIB = 1024 * 1024


def hash_file(path, limit, target=None):
    if reparse(path) or not path.is_file() or path.stat().st_size > limit:
        raise ValueError(f"Invalid or oversized input file: {path}")
    digest = hashlib.sha256()
    size = 0
    with path.open("rb") as source:
        while block := source.read(MIB):
            size += len(block)
            if size > limit:
                raise ValueError(f"Source file changed or exceeded its size limit: {path}")
            digest.update(block)
            if target is not None:
                target.write(block)
    return digest.hexdigest(), size


def copy_member(source, target, expected, limit):
    target.parent.mkdir(parents=True, exist_ok=True)
    with target.open("xb") as output:
        digest, size = hash_file(source, limit, output)
    if digest != expected:
        raise ValueError(f"Export checksum differs: {source}")
    return size


def member(root, relative):
    path = root
    for part in safe_member(relative).parts:
        path /= part
        try:
            if reparse(path):
                raise ValueError(f"Export member uses a link: {relative}")
        except FileNotFoundError:
            pass
    return path


def stage(source, state, retry=False):
    if is_tzarc_name(source.name):
        raise ValueError("Unknown TZARC format")
    if source.is_file() and source.suffix.lower() == ".zip":
        return stage_profile_capture(source, state)
    if not source.is_dir() or reparse(source):
        raise ValueError("Expected a local Surveyor export directory")
    if not (source / "surveyor93.json").is_file():
        if ((source / "capture-receipt.json").is_file() or
                (source / "config.txt").is_file() and (source / "profile.dat").is_file()):
            return stage_profile_capture(source, state)
        if any((source / name).is_file() for name in ("mapfile.gnd", "mapfile.trk", "mapfile.obs")):
            from prepare_legacy_route_import98 import stage as stage_native_map

            return stage_native_map(source, state)
    manifest = member(source, "surveyor93.json")
    digest, _ = hash_file(manifest, 8 * MIB)
    payload = json.loads(manifest.read_bytes())
    members = payload["NativeHashes"]
    required = {"route/config.chump", "session/config.chump", "route/mapfile.gnd", "route/mapfile.trk",
                "route/mapfile.obs", "session/profile.dat"}
    if (payload["Schema"] != "trainslabz-surveyor-envelope/1" or not isinstance(members, dict)
            or not required.issubset(members) or len(members) > 4096):
        raise ValueError("Export is missing its Surveyor manifest or linked native route/profile members")

    editing = data_root(state) / "editing"
    inbox = editing / "route-inbox"
    inbox.mkdir(parents=True, exist_ok=True)
    with lock_store(editing):
        old_root = legacy_root(state)
        legacy = old_root / "addons" / "route-inbox" / digest if old_root else None
        current = inbox / digest
        inbox_migrated = (editing.parent / ".migration98" / "addons-route-inbox.json").is_file()
        use_legacy = not current.exists() and not inbox_migrated and legacy is not None and legacy.is_dir()
        destination = member(legacy.parent if use_legacy else inbox, digest)
        if destination.exists():
            receipt = member(destination, "receipt.json")
            if receipt.is_file():
                previous = json.loads(receipt.read_bytes())
                if not retry:
                    return previous
                if previous.get("status") == "installed" and previous.get("digest") == digest:
                    with member(destination, "reimport.request").open("ab"):
                        pass
                elif previous.get("status") == "refused":
                    receipt.rename(destination / f"receipt-refused-{time_ns()}.json")
                else:
                    return previous
            return {"status": "queued", "digest": digest, "path": str(destination)}
        with tempfile.TemporaryDirectory(dir=inbox, prefix=".stage-") as workspace:
            temporary = Path(workspace) / digest
            envelope = temporary / "envelope"
            copy_member(manifest, envelope / "surveyor93.json", digest, 8 * MIB)
            copy_member(member(source, "authoring.json"), envelope / "authoring.json", payload["AuthoringSha256"], 8 * MIB)
            budget = 512 * MIB
            for relative, expected in members.items():
                source_file = member(source / "native", relative)
                target = envelope / "native" / safe_member(relative)
                budget -= copy_member(source_file, target, expected, min(budget, 128 * MIB))
            temporary.rename(destination)
    return {"status": "queued", "digest": digest, "path": str(destination),
            "next": "Open Routes in TrainzLab using that state directory."}


def stage_profile_capture(source, state):
    """Copy the original capture into the bounded game-owned intake queue."""
    from native_profile_envelope98 import open_capture, queue

    with open_capture(source) as (capture, paths):
        result = queue(capture, paths, state)
    return {**result, "next": "Open Sessions on the exact installed base route."}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--state-dir", type=Path, default=Path(os.environ.get("LOCALAPPDATA", Path.home())) / "TrainzLab")
    parser.add_argument("--retry", action="store_true", help="Retry a refused export or reimport a retired route")
    parser.add_argument("export", type=Path, help="A Surveyor export, original profile folder or ZIP, or loose Classic map folder")
    args = parser.parse_args()
    try:
        result = stage(args.export.absolute(), args.state_dir.absolute(), args.retry)
    except SOURCE_ERRORS + (BadZipFile,) as error:
        parser.exit(2, f"Route export could not be queued: {error}\n")
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
