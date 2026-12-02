"""Install a vehicle donor from a local original train bank, profile.dat or JA member."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import struct
import tempfile

from import_local_kuid98 import (JaArchive, JaError, check_package_target, checked_key, data_root, lock_store,
                                 publish_package, reparse, safe_member)

MIB = 1024 * 1024
SENTINEL = struct.pack("<6I", 0xFFFFFFFF, 16, 0xFEEDCEEB, 5, 9, 0xFFFFFFFF)
HEADER = struct.pack("<II", 5, 9)


def reject_link(path):
    try:
        if reparse(path):
            raise ValueError(f"Local stock cannot follow a linked path: {path}")
    except FileNotFoundError:
        pass


def extent(data, start):
    size, = struct.unpack_from("<I", data, start)
    end = start + 4 + size
    if end > len(data):
        raise ValueError("A declared original block exceeds its owning file")
    return start + 4, end


def source_record(data, is_profile, train):
    bank = data
    if is_profile:
        if struct.unpack_from("<I", data)[0] not in (3, 4):
            raise ValueError("Expected an original profile3 or profile4 container")
        end = 4
        for _ in range(3):
            start, end = extent(data, end)
        bank = data[start:end]
    if not bank.startswith(HEADER) or not bank.endswith(SENTINEL):
        raise ValueError("Expected the original class-9 train bank header and footer")
    cursor = len(HEADER)
    stop = len(bank) - len(SENTINEL)
    found = None
    while cursor < stop:
        if cursor + 20 > stop or bank[cursor + 4:cursor + 8] != b"tCrt":
            raise ValueError("Invalid train record framing")
        _, end = extent(bank, cursor + 16)
        if end > stop:
            raise ValueError("A train record extends into the terminating bank fields")
        if struct.unpack_from("<I", bank, cursor)[0] == train:
            if found is not None:
                raise ValueError("Duplicate original train ID")
            found = bank[cursor:end]
        cursor = end
    if found is None:
        raise ValueError("No original record has the selected train ID")
    return found


def vehicle_key(record, ordinal):
    marker, version, count = struct.unpack_from("<III", record, 20)
    if marker != 0xCAFFA1DA or version != 9 or not 0 <= ordinal < count:
        raise ValueError("Expected the original TrainControls9 record and a valid vehicle ordinal")
    cursor = 48
    chosen = None
    for index in range(count):
        if cursor + 17 > len(record):
            raise ValueError("Truncated original vehicle prefix")
        content, packed = struct.unpack_from("<II", record, cursor)
        if index == ordinal:
            chosen = content, packed
        _, cursor = extent(record, cursor + 13)
    minimum_trailer = 112 + 8 + 9
    if len(record) - cursor < minimum_trailer or struct.unpack_from("<II", record, cursor + 112) != (0xFEEDCEEB, 0xDECAFBAD):
        raise ValueError("The complete original manager and vehicle state passes are required")
    return chosen


def read_source(source, member):
    if reparse(source) or not source.is_file():
        raise ValueError("The stock input must be a regular file")
    suffix = source.suffix.casefold()
    if suffix == ".ja":
        if not member:
            raise ValueError("Select the exact JA donor member with --entry")
        logical = safe_member(member).as_posix().casefold()
        suffix = Path(logical).suffix
        with JaArchive(source) as archive:
            matches = [row for row in archive.idx if row["name"].replace("\\", "/").casefold() == logical]
            if len(matches) != 1 or not 0 < matches[0]["unc"] <= 64 * MIB:
                raise ValueError("Expected one exact JA member of at most 64 MiB")
            record = matches[0]
            data, complete, _ = archive.get_data(record)
            if not complete or len(data) != record["unc"] or archive.check(record, data) is not True:
                raise ValueError("The selected JA member failed its complete read or CRC")
    else:
        if member:
            raise ValueError("--entry selects a member inside a JA archive")
        if source.stat().st_size > 64 * MIB:
            raise ValueError("Expected a donor file of at most 64 MiB")
        data = source.read_bytes()
    if suffix not in (".trc", ".dat"):
        raise ValueError("The donor must be an original train bank or profile.dat")
    return data, suffix == ".dat"


def install(source, assets, state, key, train, ordinal, member=None):
    user, content, revision = checked_key(*key)
    packed = (revision << 25) | (user & 0x1ffffff)
    model_key = f"{user}:{content}"
    authored, is_profile = read_source(source, member)
    record = source_record(authored, is_profile, train)
    if vehicle_key(record, ordinal) != (content, packed):
        raise ValueError("Original vehicle revision differs from the selected KUID")
    shapes = json.loads((assets / "physics/traincar-shape-v1.json").read_bytes())["profiles"]
    if shapes.get(model_key, {}).get("nativeAssetId") not in ([user, content, revision], [user & 0xffffffff, content, revision]):
        raise ValueError("The exact vehicle revision has no installed native shape")
    templates = json.loads((assets / "catalog/quickdrive_vehicle_templates.json").read_bytes())["templates"]
    if not any(row["kuid"] == model_key and row["parts"] for row in templates):
        raise ValueError("Install the exact vehicle model and its dependencies before importing its donor")
    bank = HEADER + record + SENTINEL
    if len(bank) > 8 * MIB:
        raise ValueError("The retained native record exceeds the local stock slot limit")
    digest = sha256(bank).hexdigest()
    receipt = {
        "schema": "trainzlab-local-native-stock/1",
        "bankSha256": digest, "recordSha256": sha256(record).hexdigest(),
        "sourceSha256": sha256(authored).hexdigest(), "sourceName": source.name,
        "train": train, "ordinal": ordinal, "content": content, "packedUser": packed,
        "kuid": f"{user}:{content}:{revision}", "bytes": len(bank),
    }
    if member is not None:
        receipt["sourceMember"] = member
    user_data = data_root(state)
    root = user_data / "local" / "stock"
    reject_link(state)
    state.mkdir(parents=True, exist_ok=True)
    for folder in (user_data, user_data / "local", root, root / "banks"):
        reject_link(folder)
        folder.mkdir(exist_ok=True)
    with lock_store(root), tempfile.TemporaryDirectory(dir=root, prefix=".stage-") as scratch:
        bank_file = root / "banks" / f"{digest}.trc"
        receipt_file = root / f"{digest}-{train}-{ordinal}.json"
        reject_link(bank_file)
        reject_link(receipt_file)
        if bank_file.exists():
            if bank_file.read_bytes() != bank:
                raise ValueError("The previously installed donor has different bytes")
        else:
            path = Path(scratch) / bank_file.name
            path.write_bytes(bank)
            path.rename(bank_file)
        if receipt_file.exists():
            previous = json.loads(receipt_file.read_bytes())
            if any(previous.get(field) != receipt[field] for field in ("schema", "bankSha256", "train", "ordinal", "content", "packedUser")):
                raise ValueError("The installed selection differs from the requested stock receipt")
            return previous
        path = Path(scratch) / receipt_file.name
        path.write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
        path.rename(receipt_file)
    return receipt


def package_donor(source, assets, target, key, train, ordinal, member=None, *, directory=False):
    check_package_target(target, directory)
    user, content, revision = checked_key(*key)
    with tempfile.TemporaryDirectory(dir=target.parent, prefix=".prepare-stock-") as temporary:
        work = Path(temporary)
        receipt = install(source, assets, work, (user, content, revision), train, ordinal, member)
        local = data_root(work) / "local"
        (local / "stock" / "import.lock").unlink()
        templates = json.loads((assets / "catalog/quickdrive_vehicle_templates.json").read_bytes())["templates"]
        model = next(row for row in templates if row["kuid"] == f"{user}:{content}" and row["parts"])
        asset = {"user": user, "content": content, "version": revision, "name": model["name"], "kind": "stockdonor",
                 "folder": "stock", "converted": "stock", "dependencies": []}
        publish_package(local, [asset], work, target, directory)
    return {**receipt, "status": "prepared", "package": str(target)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--assets", type=Path, required=True)
    output = parser.add_mutually_exclusive_group(required=True)
    output.add_argument("--state-dir", type=Path)
    output.add_argument("--package", type=Path, help="Prepare a native stock donor .tlkuid")
    output.add_argument("--package-folder", type=Path, help="Prepare a native stock donor folder")
    parser.add_argument("--vehicle", required=True, help="Exact user:content:revision")
    parser.add_argument("--train", type=int, required=True)
    parser.add_argument("--ordinal", type=int, required=True, help="Zero-based inside the original train")
    parser.add_argument("--entry", help="Exact member path for a JA archive")
    parser.add_argument("source", type=Path)
    args = parser.parse_args()
    try:
        key = tuple(map(int, args.vehicle.split(":")))
        if args.state_dir is not None:
            receipt = install(args.source, args.assets, args.state_dir, key, args.train, args.ordinal, args.entry)
        else:
            target = args.package or args.package_folder
            receipt = package_donor(args.source, args.assets, target, key, args.train, args.ordinal, args.entry,
                                    directory=args.package_folder is not None)
    except (ValueError, OSError, KeyError, TypeError, struct.error, JaError) as error:
        parser.exit(2, f"Local stock could not be imported: {error}\n")
    print(json.dumps(receipt, indent=2))


if __name__ == "__main__":
    main()
