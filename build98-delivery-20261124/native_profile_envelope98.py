"""Verify and transport an exact original partitioned profile capture privately."""

import argparse
from contextlib import contextmanager
from dataclasses import dataclass
from hashlib import sha256
import json
import os
from pathlib import Path
import re
import stat
import struct
from tempfile import TemporaryDirectory
from zipfile import ZIP_DEFLATED, BadZipFile, ZipFile, ZipInfo

from import_local_kuid98 import KUID_TAG, checked_key, data_root, lock_store, parse_text_config, reparse
from import_local_route98 import MIB, copy_member, hash_file, member


RECEIPT = "capture-receipt.json"
CORE_SCHEMA = "trainzlab-user-original-profile-capture/1"
AUX_SCHEMA = "trainzlab-user-original-profile-auxiliary-capture/1"
BANKS = ("obs", "trk", "vtx", "rlr")
EMPTY_VTX_PARTITION = bytes.fromhex("0800000002000000ffffffffffffffffffffffffffffffff00000000")
REQUIRED = {"config.txt", "profile.dat", "profile.lyr", *(f"profile_index.{bank}" for bank in BANKS)}
CORE_OPTIONAL = {"profile.amd", "profile.not"}
AUXILIARY = {"living_railroad.dat", "thumbnail.jpg"}
PARTITION = re.compile(r"profile_(?:0|-?[1-9][0-9]{0,4})_(?:0|-?[1-9][0-9]{0,4})\.(?:obs|trk|vtx|rlr)\Z")
HASH = re.compile(r"[0-9a-f]{64}\Z")
LIMIT = 512 * MIB


@dataclass(frozen=True)
class Capture:
    route: str
    profile: str
    digest: str
    core: dict
    auxiliary: dict
    observed: bool

    @property
    def members(self):
        return self.core | self.auxiliary


def exact_kuid(value):
    if not isinstance(value, str) or not re.fullmatch(r"-?[0-9]+:[0-9]+:[0-9]+", value):
        raise ValueError("Invalid exact native KUID")
    key = tuple(map(int, value.split(":")))
    checked_key(*key)
    if ":".join(map(str, key)) != value:
        raise ValueError("Invalid exact native KUID spelling")
    return value


def config_kuid(value):
    match = KUID_TAG.fullmatch(value) if isinstance(value, str) else None
    if match and bool(match[1]) == bool(match[4]):
        return exact_kuid(f"{match[2]}:{match[3]}:{match[4] or '0'}")
    return exact_kuid(value)


def declared(raw, schema):
    if not 1 <= len(raw) <= MIB:
        raise ValueError("Native capture receipt extent is invalid")
    row = json.loads(raw)
    if not isinstance(row, dict) or row.get("schema") != schema or not isinstance(row.get("members"), list):
        raise ValueError("Unsupported native profile capture receipt")
    route = exact_kuid(row.get("routeKuid"))
    profile = exact_kuid(row.get("profileKuid"))
    if route == profile:
        raise ValueError("Native route and profile identities are identical")
    members = {}
    for item in row["members"]:
        name, size, digest = item["file"], item["bytes"], item["sha256"]
        if not isinstance(name, str) or name in members or type(size) is not int or not 1 <= size <= 128 * MIB or (
                not isinstance(digest, str) or not HASH.fullmatch(digest)):
            raise ValueError("Invalid native profile member declaration")
        members[name] = (size, digest)
    return row, route, profile, members


def manifest(core, auxiliary=None):
    row, route, profile, files = declared(core, CORE_SCHEMA)
    if (type(row.get("profileVersion")) is not int or row["profileVersion"] != 4 or
            not 7 <= len(files) <= 4096 or not REQUIRED <= files.keys() or
            any(name not in REQUIRED | CORE_OPTIONAL and not PARTITION.fullmatch(name) for name in files)):
        raise ValueError("Expected complete v4 DAT, layers, config, and partition indexes")
    if row.get("profileSha256") != files["profile.dat"][1] or files["config.txt"][0] > MIB:
        raise ValueError("Native DAT or config differs from its capture receipt")
    digest = sha256(core).hexdigest()
    files[RECEIPT] = (len(core), digest)
    sidecars = {}
    if auxiliary is not None:
        _, aux_route, aux_profile, extras = declared(auxiliary, AUX_SCHEMA)
        if (aux_route, aux_profile) != (route, profile) or not extras or not extras.keys() <= AUXILIARY:
            raise ValueError("Auxiliary receipt does not belong to this exact native profile")
        sidecars = {f"auxiliary/{name}": pin for name, pin in extras.items()}
        sidecars[f"auxiliary/{RECEIPT}"] = (len(auxiliary), sha256(auxiliary).hexdigest())
    if sum(size for size, _ in (files | sidecars).values()) > LIMIT + 2 * MIB:
        raise ValueError("Native capture exceeds its byte budget")
    if sum(size for name, (size, _) in files.items() if name != RECEIPT) > LIMIT:
        raise ValueError("Native core capture exceeds its byte budget")
    return Capture(route, profile, digest, files, sidecars, row.get("authority") == "local-observation")


def verify_files(capture, paths):
    if paths.keys() != capture.members.keys():
        raise ValueError("Missing or undeclared native capture members")
    for name, (size, digest) in capture.members.items():
        if hash_file(paths[name], size) != (digest, size):
            raise ValueError(f"Native profile checksum or extent differs for {name}")
    config = read_profile_config(paths["config.txt"])
    if (config.get("kind") != "profile" or not config.get("username") or
            config_kuid(config.get("kuid")) != capture.profile or config_kuid(config.get("map-kuid")) != capture.route):
        raise ValueError("Native config and capture route/profile identities differ")

    def version(name, expected):
        with paths[name].open("rb") as source:
            if source.read(4) != struct.pack("<I", expected):
                raise ValueError(f"Unsupported native version in {name}")

    version("profile.dat", 4)
    indexes = {}
    for bank in BANKS:
        name = f"profile_index.{bank}"
        if not 16 <= capture.core[name][0] <= 16 + 4096 * 5:
            raise ValueError(f"Invalid native partition index extent: {name}")
        raw = paths[name].read_bytes()
        index_version, count = struct.unpack_from("<II", raw)
        if index_version != 2 or count > 4096 or len(raw) != 16 + count * 5:
            raise ValueError(f"Invalid native partition index framing: {name}")
        rows = list(struct.iter_unpack("<hhB", raw[8:-8]))
        points = {(x, y) for x, y, _ in rows}
        if len(points) != count or any(flags for _, _, flags in rows):
            raise ValueError(f"Unsupported or duplicate native partition index row: {name}")
        indexes[bank] = points
    if not indexes["trk"] <= indexes["vtx"] or indexes["rlr"]:
        raise ValueError("This native profile family needs paired TRK/VTX and an empty RLR index")
    expected = {f"profile_{x}_{y}.{bank}" for bank, points in indexes.items() for x, y in points}
    if expected != {name for name in capture.core if PARTITION.fullmatch(name)}:
        raise ValueError("Native partition indexes and declared bank files differ")
    for x, y in sorted(indexes["vtx"] - indexes["trk"]):
        name = f"profile_{x}_{y}.vtx"
        with paths[name].open("rb") as source:
            if source.read(len(EMPTY_VTX_PARTITION) + 1) != EMPTY_VTX_PARTITION:
                raise ValueError(f"Unpaired VTX is not an exact empty native partition: {name}")
    for name in expected:
        version(name, 8)


def receipt_bytes(path):
    if reparse(path) or not path.is_file():
        raise ValueError(f"Expected a bounded native capture receipt or config: {path}")
    with path.open("rb") as source:
        raw = source.read(MIB + 1)
    if not 1 <= len(raw) <= MIB:
        raise ValueError(f"Native capture receipt or config extent differs: {path}")
    return raw


def read_profile_config(path):
    raw = receipt_bytes(path)
    raw.decode("utf-8-sig")
    return parse_text_config(raw)


def observe_folder(source, scratch, auxiliary_receipt):
    """Describe source bytes locally. Managed typed admission remains independent."""
    if reparse(source):
        raise ValueError("Native profile source uses a link")
    config = read_profile_config(member(source, "config.txt"))
    if config.get("kind") != "profile" or not config.get("username"):
        raise ValueError("The original capture has no named native profile config")
    route = config_kuid(config.get("map-kuid"))
    profile = config_kuid(config.get("kuid"))
    core_names = {path.name for path in source.iterdir()} - {"auxiliary"} - AUXILIARY

    def pins(root, names):
        rows = []
        remaining = LIMIT
        for name in sorted(names):
            digest, size = hash_file(member(root, name), min(128 * MIB, remaining))
            remaining -= size
            rows.append({"file": name, "bytes": size, "sha256": digest})
        return rows

    if len(core_names) > 4096 or not REQUIRED <= core_names or any(
            name not in REQUIRED | CORE_OPTIONAL and not PARTITION.fullmatch(name) for name in core_names):
        raise ValueError("Missing or undeclared files beside the original profile banks")
    datum = pins(source, core_names)
    capture = {"schema": CORE_SCHEMA, "routeKuid": route, "profileKuid": profile, "profileVersion": 4,
               "profileSha256": next(row["sha256"] for row in datum if row["file"] == "profile.dat"),
               "authority": "local-observation", "members": datum}
    core = scratch / RECEIPT
    core.write_text(json.dumps(capture, ensure_ascii=True, indent=2) + "\n", encoding="utf-8", newline="\n")

    nested = member(source, "auxiliary")
    if auxiliary_receipt is None and not (nested / RECEIPT).is_file():
        if nested.is_dir():
            aux_root = nested
            aux_names = {path.name for path in nested.iterdir()}
        else:
            aux_root = source
            aux_names = {path.name for path in source.iterdir()} & AUXILIARY
        if not aux_names <= AUXILIARY:
            raise ValueError("Unknown native auxiliary files")
        if aux_names:
            auxiliary_receipt = scratch / "observed-auxiliary.json"
            sidecars = {"schema": AUX_SCHEMA, "routeKuid": route, "profileKuid": profile,
                        "authority": "local-observation", "members": pins(aux_root, aux_names)}
            auxiliary_receipt.write_text(json.dumps(sidecars, ensure_ascii=True, indent=2) + "\n",
                                         encoding="utf-8", newline="\n")
    return core, auxiliary_receipt


def read_folder(source, receipt=None, auxiliary_receipt=None):
    if not source.is_dir() or reparse(source):
        raise ValueError("Expected an original profile folder with its exact capture receipt")
    primary = member(source, RECEIPT)
    nested = member(source, "auxiliary")
    local_aux = member(nested, RECEIPT)
    core = receipt_bytes(receipt if receipt is not None else primary)
    if primary.exists() and core != receipt_bytes(primary):
        raise ValueError("External and in-folder native capture receipts differ")
    if nested.exists() and not nested.is_dir():
        raise ValueError("The native auxiliary tier must be a folder")
    aux = (receipt_bytes(auxiliary_receipt) if auxiliary_receipt is not None else
           receipt_bytes(local_aux) if nested.is_dir() else None)
    if local_aux.exists() and aux != receipt_bytes(local_aux):
        raise ValueError("External and in-folder auxiliary receipts differ")
    capture = manifest(core, aux)
    primary_path = receipt if receipt is not None else primary
    paths = {name: member(source, name) for name in capture.core if name != RECEIPT}
    paths[RECEIPT] = primary_path
    expected = set(capture.core) - ({RECEIPT} if not primary.exists() else set())
    if aux is not None:
        aux_root = nested if nested.is_dir() else source
        aux_names = {name.split("/", 1)[1] for name in capture.auxiliary}
        aux_path = auxiliary_receipt if auxiliary_receipt is not None else local_aux
        paths.update({f"auxiliary/{name}": member(aux_root, name) for name in aux_names if name != RECEIPT})
        paths[f"auxiliary/{RECEIPT}"] = aux_path
        if nested.is_dir():
            expected.add("auxiliary")
            if {path.name for path in nested.iterdir()} != aux_names - ({RECEIPT} if not local_aux.exists() else set()):
                raise ValueError("Missing or undeclared auxiliary files")
        else:
            expected.update(aux_names - {RECEIPT})
    if {path.name for path in source.iterdir()} != expected:
        raise ValueError("Missing or undeclared files beside the native capture")
    verify_files(capture, paths)
    return capture, paths


@contextmanager
def open_capture(source, receipt=None, auxiliary_receipt=None):
    if not source.is_file() or source.suffix.lower() != ".zip":
        if source.is_dir() and receipt is None and not member(source, RECEIPT).exists():
            with TemporaryDirectory(prefix=".profile-observed-") as scratch:
                receipt, auxiliary_receipt = observe_folder(source, Path(scratch), auxiliary_receipt)
                yield read_folder(source, receipt, auxiliary_receipt)
        else:
            yield read_folder(source, receipt, auxiliary_receipt)
        return
    if receipt is not None or auxiliary_receipt is not None or reparse(source) or source.stat().st_size > LIMIT + 8 * MIB:
        raise ValueError("Expected a bounded native profile ZIP containing its original receipts")
    with ZipFile(source) as archive, TemporaryDirectory(prefix=".profile-open-") as temporary:
        entries = archive.infolist()
        if len(entries) > 4102 or len({item.filename.casefold() for item in entries}) != len(entries) or any(
                (item.is_dir() and item.filename != "auxiliary/") or stat.S_ISLNK(item.external_attr >> 16)
                for item in entries):
            raise ValueError("Invalid or duplicate native profile ZIP entries")

        def raw(name):
            item = archive.getinfo(name)
            if not 1 <= item.file_size <= MIB:
                raise ValueError("Native capture receipt extent is invalid")
            return archive.read(item)

        names = {item.filename for item in entries}
        aux_name = f"auxiliary/{RECEIPT}"
        capture = manifest(raw(RECEIPT), raw(aux_name) if aux_name in names else None)
        if names - ({"auxiliary/"} if capture.auxiliary else set()) != capture.members.keys():
            raise ValueError("Missing or undeclared native profile ZIP members")
        root = Path(temporary)
        paths = {}
        for name, (size, expected) in capture.members.items():
            if archive.getinfo(name).file_size != size:
                raise ValueError(f"Native profile ZIP extent differs for {name}")
            target = member(root, name)
            target.parent.mkdir(parents=True, exist_ok=True)
            checksum = sha256()
            remaining = size
            with archive.open(name) as input_file, target.open("xb") as output:
                while remaining:
                    chunk = input_file.read(min(MIB, remaining))
                    if not chunk:
                        raise ValueError(f"Native profile ZIP member truncated: {name}")
                    checksum.update(chunk)
                    output.write(chunk)
                    remaining -= len(chunk)
                if input_file.read(1) or checksum.hexdigest() != expected:
                    raise ValueError(f"Native profile ZIP checksum differs for {name}")
            paths[name] = target
        verify_files(capture, paths)
        yield capture, paths


def copy_tree(pins, sources, destination):
    for name, (size, digest) in pins.items():
        if copy_member(sources[name], member(destination, name), digest, size) != size:
            raise ValueError(f"Native profile member extent differs for {name}")


def package(capture, paths, target, directory):
    if target.exists() or target.is_symlink() or not directory and target.suffix.lower() != ".zip":
        raise ValueError("Choose a new prepared profile folder or ZIP destination")
    with TemporaryDirectory(dir=target.parent, prefix=".profile-package-") as temporary:
        scratch = Path(temporary) / ("capture" if directory else "capture.zip")
        if directory:
            copy_tree(capture.members, paths, scratch)
        else:
            with ZipFile(scratch, "w") as archive:
                for name, (size, digest) in capture.members.items():
                    info = ZipInfo(name)
                    info.compress_type = ZIP_DEFLATED
                    with archive.open(info, "w") as output:
                        if hash_file(paths[name], size, output) != (digest, size):
                            raise ValueError(f"Native profile changed during ZIP preparation: {name}")
        if target.exists() or target.is_symlink():
            raise ValueError("Prepared profile destination already exists")
        if directory or os.name == "nt":
            scratch.rename(target)
        else:
            os.link(scratch, target)
    return report(capture, target, "prepared")


def installed_alias(capture, store):
    alias = member(store, f"capture-aliases/{capture.digest}")
    if not alias.exists():
        return None
    core = receipt_bytes(member(alias, RECEIPT))
    auxiliary_path = member(alias, "auxiliary-capture-receipt.json")
    auxiliary = receipt_bytes(auxiliary_path) if auxiliary_path.exists() else None
    pinned = manifest(core, auxiliary)
    if pinned.core != capture.core:
        raise ValueError("Native profile alias receipt differs from the requested capture")
    stored_digest = receipt_bytes(member(alias, "stored-capture.txt")).decode("ascii")
    if not HASH.fullmatch(stored_digest) or stored_digest == capture.digest:
        raise ValueError("Invalid installed native profile alias pointer")
    destination = member(store, stored_digest)
    previous, _ = read_folder(destination)

    def payload(pins, receipt):
        return {name: pin for name, pin in pins.items() if name != receipt}

    if previous.digest != stored_digest or (previous.route, previous.profile) != (pinned.route, pinned.profile) or (
            payload(previous.core, RECEIPT) != payload(pinned.core, RECEIPT)):
        raise ValueError("Native profile alias points to a different installed capture")
    auxiliary_receipt = f"auxiliary/{RECEIPT}"
    if any(previous.auxiliary.get(name) != pin
           for name, pin in payload(pinned.auxiliary, auxiliary_receipt).items()):
        raise ValueError("Native profile alias auxiliary differs from the installed capture")
    if capture.auxiliary and pinned.auxiliary != capture.auxiliary:
        if pinned.auxiliary:
            raise ValueError("A different auxiliary receipt already owns this native profile alias")
        return None
    return destination, pinned


def queue(capture, paths, state):
    userdata = data_root(state)
    editing = userdata / "editing"
    inbox = member(editing, "partitioned-profile-inbox")
    destination = member(inbox, capture.digest)
    store = member(userdata, "local/sessions/partitioned-native")
    installed = member(store, capture.digest)
    inbox.mkdir(parents=True, exist_ok=True)
    with lock_store(editing), TemporaryDirectory(dir=inbox, prefix=".profile-stage-") as temporary:
        scratch = Path(temporary)
        if not installed.exists():
            alias = installed_alias(capture, store)
            if alias is not None:
                return report(alias[1], alias[0], "installed")
        existing = installed if installed.exists() else destination
        if existing.exists():
            previous, _ = read_folder(existing)
            if previous.core != capture.core:
                raise ValueError("Existing native profile differs from the exact core capture")
            if capture.auxiliary:
                if previous.auxiliary and previous.auxiliary != capture.auxiliary:
                    raise ValueError("Existing native profile has a different auxiliary capture")
                if not previous.auxiliary:
                    copy_tree(capture.auxiliary, paths, scratch)
                    (scratch / "auxiliary").rename(existing / "auxiliary")
            else:
                capture = previous
            destination = existing
        else:
            stage = scratch / capture.digest
            copy_tree(capture.members, paths, stage)
            stage.rename(destination)
    return report(capture, destination, "installed" if destination == installed else "queued")


def report(capture, destination, status):
    return {"status": status, "digest": capture.digest, "routeKuid": capture.route,
            "profileKuid": capture.profile, "coreMembers": len(capture.core) - 1,
            "authority": "local-observation" if capture.observed else "supplied-receipt",
            "auxiliaryMembers": max(0, len(capture.auxiliary) - 1), "path": str(destination)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--package", type=Path, help="Write a new private ZIP")
    mode.add_argument("--package-folder", type=Path, help="Write a folder for the original profile picker")
    mode.add_argument("--state-dir", type=Path, help="Queue into the exact running game state")
    parser.add_argument("--capture-receipt", type=Path, help="Existing original capture receipt for a raw folder")
    parser.add_argument("--auxiliary-receipt", type=Path, help="Existing auxiliary capture receipt for a raw folder")
    parser.add_argument("source", type=Path)
    args = parser.parse_args()
    try:
        with open_capture(args.source.absolute(), args.capture_receipt, args.auxiliary_receipt) as (capture, paths):
            if args.state_dir is not None:
                result = queue(capture, paths, args.state_dir.absolute())
            else:
                target = args.package or args.package_folder
                result = package(capture, paths, target.absolute(), args.package_folder is not None)
    except (OSError, ValueError, KeyError, TypeError, BadZipFile) as error:
        parser.exit(2, f"Native profile could not be prepared: {error}\n")
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
