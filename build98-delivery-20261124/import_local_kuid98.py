"""Install local KUID folders, CDPs, or compatible JAs into a TrainzLab state directory."""

import argparse
from contextlib import ExitStack, contextmanager, nullcontext
from collections.abc import Callable
from dataclasses import dataclass
from functools import cache
import hashlib
import io
import json
import math
import os
from pathlib import Path, PurePosixPath
import posixpath
import re
import shutil
import struct
import sys
import tempfile
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

ROOT = Path(__file__).resolve().parents[1]
LAB = ROOT / "TrainsLabZ"
sys.path[:0] = [str(LAB / relative) for relative in (
    "tools/content", "tools/research/scripts", "artifacts/build92-fix2-20261105",
)]

from cdp_source import cdp_assets, chunks, extract_asset, files_in, key as cdp_key
from chump_read import ChumpError, decode_kuid, parse_chump
from ja_format import JaArchive, JaError
from kuid_hash import bucket_for
from mesh_read import MeshParseError, flatten_mesh, parse_jirf
from spline_semantics import spline_class

SCHEMA = "trainzlab-local-addons/1"
KUID_FOLDER = re.compile(r"kuid(2?)\s+([-_]?\d+)\s+(\d+)(?:\s+(\d+))?$", re.I)
KUID_TAG = re.compile(r"<kuid(2?):(-?\d+):(\d+)(?::(\d+))?>$", re.I)
TOKEN = re.compile(r'//[^\r\n]*|"(?:\\.|[^"\\])*"|<[^>\r\n]+>|[{}]|[^\s{}"]+')
OPTIONAL_TEXT_FIELDS = {"author", "contact-email", "contact-website", "description", "license", "organisation"}
SOURCE_ERRORS = (ValueError, OSError, KeyError, IndexError, TypeError, UnicodeError,
                 struct.error, AssertionError, ChumpError, JaError, MeshParseError, StopIteration)
MIB = 1024 * 1024


def checked_key(user, content, version):
    if not (-16777216 <= user <= 16777215 and 0 <= content <= 4294967295 and 0 <= version <= 127):
        raise ValueError("KUID outside native bounds")
    if user == -1 and content == 4294967295 and version == 127:
        raise ValueError("Reserved null KUID")
    return user, content, 127 if user < 0 and version == 0 else version


def folder_key(name):
    match = KUID_FOLDER.fullmatch(name)
    if not match or bool(match[1]) != bool(match[4]):
        return None
    return checked_key(int(match[2].replace("_", "-")), int(match[3]), int(match[4] or 0))


def config_key(value):
    if isinstance(value, dict) and "kuid" in value:
        user, content = map(int, value["kuid"].split(":"))
        return checked_key(user, content, int(value.get("version", 0)))
    match = KUID_TAG.fullmatch(value) if isinstance(value, str) else None
    if match and bool(match[1]) == bool(match[4]):
        return checked_key(int(match[2]), int(match[3]), int(match[4] or 0))
    if isinstance(value, str) and (bare := re.fullmatch(r"(-?[0-9]+):([0-9]+)", value)):
        return checked_key(int(bare[1]), int(bare[2]), 0)
    if isinstance(value, list) and len(value) == 2:
        user, content, revision = decode_kuid(struct.pack("<II", value[1] & 0xFFFFFFFF, value[0] & 0xFFFFFFFF))
        return checked_key(user, content, revision)
    raise ValueError("Missing or invalid config KUID")


def source_folder(key):
    user, content, revision = key
    if revision == 0 or (user < 0 and revision == 127):
        return Path(bucket_for(content, user), f"kuid {user} {content}")
    return Path(bucket_for(content, user), f"kuid2 {user} {content} {revision}")


def label(key):
    return ":".join(map(str, key))


def parse_text_config(blob):
    if blob.startswith((b"\xff\xfe", b"\xfe\xff")):
        text = blob.decode("utf-16")
    else:
        try:
            text = blob.decode("utf-8-sig")
        except UnicodeDecodeError:
            text = blob.decode("cp1252")
    tokens = []
    end = 0
    for match in TOKEN.finditer(text):
        if text[end:match.start()].strip():
            raise ValueError("Invalid config.txt token")
        end = match.end()
        if not match[0].startswith("//"):
            tokens.append(match)
    if text[end:].strip():
        raise ValueError("Invalid config.txt tail")
    cursor = 0

    def read(depth):
        nonlocal cursor
        if depth > 40:
            raise ValueError("Config nesting exceeds supported depth")
        output = {}
        while cursor < len(tokens):
            field = tokens[cursor]
            raw = field[0]
            cursor += 1
            if raw == "}" and depth:
                return output
            if raw in ("{", "}"):
                raise ValueError("Unbalanced config.txt container")
            name = raw.strip('"').lower()
            next_token = tokens[cursor] if cursor < len(tokens) else None
            value = next_token[0] if next_token is not None else None
            # Trainz can emit empty, unquoted metadata fields on their own line.
            if name in OPTIONAL_TEXT_FIELDS:
                if next_token is None or value == "}":
                    value = ""
                elif re.search(r"[\r\n]", text[field.end():next_token.start()]):
                    following_field = re.fullmatch(r"[a-zA-Z][a-zA-Z0-9_-]*", value)
                    if following_field:
                        value = ""
            if value is not None and value != "":
                cursor += 1
            if name in output or value in (None, "}"):
                raise ValueError(f"Duplicate or incomplete config.txt tag {name}")
            if value == "{":
                value = read(depth + 1)
            elif value.startswith('"'):
                value = re.sub(r'\\(["\\])', r'\1', value[1:-1])
            elif not depth and name in ("trackoffsets", "trackdirections", "chunky_info", "rgb"):
                previous = next_token
                while cursor < len(tokens) and (value.endswith(",") or tokens[cursor][0].startswith(",")):
                    following = tokens[cursor]
                    if following[0] in ("{", "}") or re.search(r"[\r\n]", text[previous.end():following.start()]):
                        break
                    if len(value) + len(following[0]) > 8192:
                        raise ValueError(f"Classic {name} declaration exceeds 8192 characters")
                    value += following[0]
                    previous = following
                    cursor += 1
            output[name] = value
        if depth:
            raise ValueError("Unclosed config.txt container")
        return output
    return read(0)


def scalar(cfg, name, default=None):
    value = cfg.get(name, default)
    if isinstance(value, list):
        if len(value) != 1:
            raise ValueError(f"Expected one value for {name}")
        return value[0]
    return value


def decode_chump_license(raw):
    if not raw or raw[-1] != 0 or 0 in raw[:-1]:
        raise ValueError("Classic license needs one trailing NUL")
    text = bytes(raw[:-1])
    try:
        return text.decode("utf-8")
    except UnicodeDecodeError:
        # The authored single-byte licences use the printable range shared by Latin-1 and Windows-1252.
        if text.startswith(b"\xef\xbb\xbf") or any(
                value not in (9, 10, 13) and not 0x20 <= value <= 0x7e and value < 0xa0 for value in text):
            raise ValueError("Invalid single-byte Classic license metadata")
        return text.decode("latin-1")


def read_config(name, blob):
    if name == "config.txt":
        return parse_text_config(blob)
    if len(blob) < 16 or blob[:4] != b"ACS$" or struct.unpack_from("<I", blob, 12)[0] != len(blob) - 16:
        raise ValueError("Invalid config.chump header")
    config = parse_chump(blob)
    license_text = config.get("license")
    replaced_license = isinstance(license_text, str) and "\ufffd" in license_text
    if replaced_license or "organisation" in config:
        fields = list(cdp_chunk_views(memoryview(blob)[16:]))
        if replaced_license:
            # Consult the original framed value where the general research decoder used replacement.
            licenses = [(kind, raw) for name, kind, raw, _ in fields if name == "license"]
            if len(licenses) != 1 or licenses[0][0] != 3:
                raise ValueError("Invalid or repeated Classic license metadata")
            config["license"] = decode_chump_license(licenses[0][1])
        organisation = [(kind, len(raw)) for name, kind, raw, _ in fields if name == "organisation"]
        if organisation == [(3, 0)]:
            config["organisation"] = ""
    if any(name.casefold() in RIGHTS_FLAGS for name in config):
        fields = cdp_chunk_views(memoryview(blob)[16:])
        rights = checked_rights_chunks(row for row in fields if row[0].casefold() in RIGHTS_FLAGS)
        kind, raw = rights.get("privileges", (None, None))
        if kind == 0:
            checked_rights_chunks(cdp_chunk_views(raw))
    return config


def is_tzarc_name(name):
    return re.search(r"\.tzarc(?:_[0-9]+)?\Z", name, re.IGNORECASE) is not None


def safe_member(name):
    raw = name.replace("\\", "/")
    parts = raw.split("/")
    for part in parts:
        if (not part or part in (".", "..") or part.endswith((".", " ")) or
                re.search(r'[<>:"|?*\x00-\x1f\x7f-\x9f]', part) or
                re.fullmatch(r'(?i:con|prn|aux|nul|(?:com|lpt)[1-9¹²³])', part.split(".")[0].rstrip()) or
                is_tzarc_name(part)):
            raise ValueError(f"Unsupported source member {name}")
    return PurePosixPath(*parts)


def put_members(target, members):
    target.mkdir()
    seen = set()
    for name, read in members:
        logical = safe_member(name)
        folded = logical.as_posix().casefold()
        if folded in seen:
            raise ValueError(f"Duplicate archive member {name}")
        seen.add(folded)
        path = target.joinpath(*logical.parts)
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(read())


@dataclass
class Source:
    origin: str
    key: tuple
    config: dict
    extract: object
    download_station_id: str | None = None
    archive_path: Path | None = None
    archive_directory: str | None = None
    config_bytes: bytes | None = None
    config_member: str | None = None
    config_crc: int | None = None
    archive_digest: Callable[[], str] | None = None

    @property
    def name(self):
        return str(scalar(self.config, "username") or scalar(self.config, "asset-filename") or label(self.key))

    @property
    def kind(self):
        return str(scalar(self.config, "kind", "")).lower()

    def dependencies(self):
        for container in ("kuid-table", "optional-kuid-table"):
            values = self.config.get(container, {})
            if not isinstance(values, dict):
                raise ValueError(f"Invalid {container}")
            text_consist = self.kind == "consist" and (self.config_member or "").casefold().endswith("config.txt")
            read_key = text_consist_kuid if text_consist else config_key
            keys = {read_key(value) for value in values.values()}
            if container == "kuid-table" and self.kind == "consist":
                keys.update(key for key, _ in consist_cars(self.config, text=text_consist))
            if container == "kuid-table" and self.kind == "drivercharacter":
                keys.add(config_key(self.config.get("mesh")))
            if container == "kuid-table" and self.kind == "bridge":
                carried, bridge = classic_bridge_metadata(self, keys)
                if any(bridge["trackoffsets"]):
                    keys.add(carried)
                if "alias" in bridge:
                    keys.add(config_key(self.config["alias"]))
            yield container, sorted(keys)


def make_source(origin, expected, config, extract):
    value = config.get("kuid")
    content_only = expected is not None and (
        isinstance(value, list) and value == [expected[1]] or
        expected[0] == -1 and isinstance(value, str) and value == str(expected[1]))
    if content_only:
        # The legacy CDP adapter validates content-only configs against the
        # typed package member identity. The containing KUID supplies its author.
        key = expected
    else:
        key = config_key(value)
    if expected is not None and expected != key:
        raise ValueError(f"Config KUID {label(key)} differs from folder/package {label(expected)}")
    return Source(origin, key, config, extract)


def reparse(path):
    return bool(getattr(path.lstat(), "st_file_attributes", 0) & 0x400) or path.is_symlink()


def scan_folder(path, *, skip_directory=None):
    files = {}
    for leaf in path.iterdir():
        if not leaf.is_file() or reparse(leaf):
            continue
        name = leaf.name.casefold()
        if name in files:
            raise ValueError(f"Ambiguous case-insensitive asset member: {leaf.name}")
        files[name] = leaf
    cfg = next((name for name in ("config.chump", "config.txt") if name in files), None)
    if cfg is None:
        raise ValueError("KUID folder has no config.chump or config.txt")
    def extract(dest):
        excluded = {skip_directory, Path(os.path.abspath(dest))}

        def members():
            for root, dirs, names in os.walk(path):
                root = Path(root)
                dirs[:] = [d for d in dirs if Path(os.path.abspath(root / d)) not in excluded and not reparse(root / d)]
                for name in names:
                    file = root / name
                    if not reparse(file) and not is_tzarc_name(file.name):
                        yield file.relative_to(path).as_posix(), file.read_bytes
        put_members(dest, members())
    raw = files[cfg].read_bytes()
    config = read_config(cfg, raw)
    expected = folder_key(path.name)
    content = config.get("kuid")
    if expected is None and cfg == "config.txt" and isinstance(content, str) and content.isascii() and content.isdecimal():
        # Open for Edit appends the asset name after the built-in KUID directory prefix.
        legacy = re.fullmatch(r"kuid\s+(-1)\s+(\d+)\s+\S.*", path.name, re.I)
        if legacy and int(legacy[2]) == int(content):
            expected = checked_key(-1, int(content), 127)
    source = make_source(str(path), expected, config, extract)
    source.config_bytes = raw
    source.config_member = files[cfg].name
    return source


def cdp_chunk_views(data):
    """Read CHUMP framing without copying complete asset and file containers."""
    pos = 0
    while pos < len(data):
        if len(data) - pos < 6:
            raise ValueError("Truncated chump tag")
        end = pos + 4 + struct.unpack_from("<I", data, pos)[0]
        name_size = data[pos + 4]
        kind_offset = pos + 5 + name_size
        if not name_size or end > len(data) or kind_offset >= end:
            raise ValueError("Invalid chump tag bounds")
        if data[kind_offset - 1] != 0:
            raise ValueError("Unterminated chump tag name")
        name = bytes(data[pos + 5:kind_offset - 1]).decode("utf-8")
        yield name, data[kind_offset], data[kind_offset + 1:end], data[pos:end]
        pos = end


def cdp_obsolete_keys(frames):
    tables = [(kind, raw) for name, kind, raw, _ in frames if name == "obsolete-table"]
    if not tables:
        return set()
    if len(tables) != 1 or tables[0][0] != 0 or len(tables[0][1]) > 4096 * 20:
        raise ValueError("Invalid or oversized Classic CDP obsolete-table")
    keys = set()
    for index, (name, kind, raw, _) in enumerate(cdp_chunk_views(tables[0][1])):
        if index >= 4096 or name != str(index) or kind != 13 or len(raw) != 8:
            raise ValueError("Invalid indexed KUID in Classic CDP obsolete-table")
        key = checked_key(*decode_kuid(raw))
        if key == (-1, 0xFFFFFFFF, 127) or key in keys:
            raise ValueError("Null or repeated KUID in Classic CDP obsolete-table")
        keys.add(key)
    return keys


def scan_cdp(path, errors):
    data = path.read_bytes()
    if len(data) < 16 or data[:4] != b"ACS$" or struct.unpack_from("<I", data, 12)[0] != len(data) - 16:
        raise ValueError("Invalid CDP header or body size")
    outer = list(cdp_chunk_views(memoryview(data)[16:]))
    containers = [raw for name, kind, raw, _ in outer if name == "assets" and kind == 0]
    if len(containers) != 1:
        raise ValueError("Expected one CDP assets container")
    owners = list(cdp_chunk_views(containers[0]))
    if obsolete := cdp_obsolete_keys(outer):
        declared = set()
        for _, kind, raw, _ in owners:
            if kind == 0:
                declared.update(cdp_obsolete_keys(cdp_chunk_views(raw)))
        if not obsolete <= declared:
            raise ValueError("The Classic CDP requests unsupported asset obsolescence")
    @cache
    def archive_digest():
        return hashlib.sha256(data).hexdigest()

    # Check all outer record extents before exposing the first asset. This
    # retains the previous all-or-nothing handling of a broken package table.
    for name, kind, raw, _ in owners:
        try:
            if kind != 0:
                raise ValueError("CDP asset is not a container")
            nodes = list(cdp_chunk_views(raw))
            body = b"".join(row[3] for row in nodes if row[0] not in ("files", "compression", "dsid"))
            config = b"ACS$" + struct.pack("<III", 1, 0, len(body)) + body
            parsed = read_config("config.chump", config)

            def extract(dest, raw=raw, config=config, parsed=parsed):
                # The legacy extractor accepts bytes. Materialise only the
                # selected owner, after discovery and dependency selection.
                asset = {"nodes": chunks(bytes(raw)), "configBytes": config, "config": parsed}
                files = [row[2] for row in asset["nodes"] if row[0] == "files"]
                if len(files) > 1:
                    raise ValueError("CDP contains more than one asset files container")
                names = [safe_member(member).as_posix().casefold()
                         for member, _ in files_in(chunks(files[0]))] if files else []
                if len(names) != len(set(names)) or "config.chump" in names or "config.json" in names:
                    raise ValueError("CDP contains conflicting asset member names")
                extract_asset(asset, dest)
                (dest / "config.json").unlink()

            source = make_source(str(path), checked_key(*cdp_key(name)), parsed, extract)
            source.config_bytes = config
            source.config_member = name + "/config.chump"
            source.archive_digest = archive_digest
            ids = [value for field, field_kind, value, _ in nodes if field == "dsid" and field_kind == 3]
            if len(ids) == 1 and re.fullmatch(rb"[0-9]{1,10}:-?[0-9]{1,10}\x00", ids[0]):
                source.download_station_id = bytes(ids[0][:-1]).decode("ascii")
            yield source
        except SOURCE_ERRORS as error:
            errors.append({"source": f"{path} [{name}]", "status": "unreadable",
                           "reason": str(error) or type(error).__name__})


def scan_ja(path, scope, *, requested=None, errors=None, include_named=True, named_only=False, opened=None):
    archive = opened if opened is not None else scope.enter_context(JaArchive(path))
    # JA members are read lazily. Hash the same open file once, only if a
    # vehicle manifest needs it, and reject an archive modified during import.
    stream = archive._f
    def stamp():
        info = os.fstat(stream.fileno())
        return info.st_size, info.st_mtime_ns, info.st_ctime_ns

    initial_stamp = stamp()
    cached_digest = None
    def archive_digest():
        nonlocal cached_digest
        if stamp() != initial_stamp:
            raise ValueError(f"Source archive changed during import: {path}")
        if cached_digest is None:
            position = stream.tell()
            digest = hashlib.sha256()
            try:
                stream.seek(0)
                for block in iter(lambda: stream.read(MIB), b""):
                    digest.update(block)
            finally:
                stream.seek(position)
            if stamp() != initial_stamp:
                raise ValueError(f"Source archive changed during import: {path}")
            cached_digest = digest.hexdigest()
        return cached_digest

    groups = {}
    ungrouped = []
    invalid_roots = set()
    for row in archive.records:
        parts = row["name"].replace("\\", "/").split("/")
        for i, part in enumerate(parts[:-1]):
            try:
                key = folder_key(part)
            except ValueError as error:
                if requested is None:
                    if errors is None:
                        raise
                    root = "/".join(parts[:i + 1])
                    if root not in invalid_roots:
                        invalid_roots.add(root)
                        errors.append({"source": f"{path}/{root}", "status": "unreadable", "reason": str(error)})
                break
            if key is not None:
                if not named_only and (requested is None or key in requested):
                    root = "/".join(parts[:i + 1])
                    groups.setdefault(root, []).append(("/".join(parts[i + 1:]), row))
                break
        else:
            if len(parts) > 1 and include_named:
                ungrouped.append((parts, row))

    # Classic Base.ja and Data.ja also contain asset directories named for
    # their purpose. A config in the directory supplies its actual KUID.
    named_roots = {"/".join(parts[:-1]) for parts, _ in ungrouped
                   if parts[-1].casefold() in ("config.chump", "config.txt")}
    if named_roots:
        for parts, row in ungrouped:
            for i in range(len(parts) - 1, 0, -1):
                root = "/".join(parts[:i])
                if root in named_roots:
                    groups.setdefault(root, []).append(("/".join(parts[i:]), row))
                    break

    def read(row):
        raw, complete, _ = archive.get_data(row)
        if not complete or archive.check(row, raw) is not True:
            raise ValueError(f"Incomplete JA entry or failed CRC: {row['name']}")
        return raw

    for root, rows in groups.items():
        table = {name.casefold(): row for name, row in rows}
        cfg = next((name for name in ("config.chump", "config.txt") if name in table), None)
        if cfg is None:
            if errors is not None:
                errors.append({"source": f"{path}/{root}", "status": "unreadable",
                               "reason": "KUID folder has no config.chump or config.txt"})
            continue

        def extract(dest, rows=rows):
            put_members(dest, ((name, lambda row=row: read(row)) for name, row in rows
                               if not is_tzarc_name(name)))
        try:
            raw = read(table[cfg])
            source = make_source(f"{path}/{root}", folder_key(root.rsplit("/", 1)[-1]), read_config(cfg, raw), extract)
            if requested is not None and source.key not in requested:
                continue
            source.archive_path = path
            source.archive_directory = root
            source.archive_digest = archive_digest
            source.config_bytes = raw
            source.config_member = table[cfg]["name"]
            source.config_crc = table[cfg]["chk"]
            yield source
        except SOURCE_ERRORS as error:
            if errors is None:
                raise
            errors.append({"source": f"{path}/{root}", "status": "unreadable",
                           "reason": str(error) or type(error).__name__})


def scan_inputs(paths, scope, errors, *, archive_limit=None, skip_directory=None):
    for path in paths:
        if skip_directory is not None and Path(os.path.abspath(path)) == skip_directory:
            continue
        if is_tzarc_name(path.name):
            errors.append({"source": str(path), "status": "excluded", "kind": "unknown",
                           "reason": "TZARC is outside the local import formats"})
            continue
        try:
            if reparse(path):
                raise ValueError("Local import source uses a filesystem link")
            if path.is_dir():
                children = sorted(path.iterdir(), key=lambda child: (child.name.casefold(), child.name))
                if folder_key(path.name) is not None or any(child.name.casefold() in ("config.chump", "config.txt")
                                                          for child in children):
                    yield scan_folder(path, skip_directory=skip_directory)
                else:
                    inputs = (child for child in children if not reparse(child) and (child.is_dir() or
                              child.suffix.lower() in (".cdp", ".cdp2", ".ja") or is_tzarc_name(child.name)))
                    yield from scan_inputs(inputs, scope, errors, archive_limit=archive_limit, skip_directory=skip_directory)
            elif (archive_limit is not None and path.suffix.lower() in (".cdp", ".cdp2", ".ja") and
                  not 0 < path.stat().st_size <= archive_limit):
                raise ValueError(f"Expected a nonempty archive at most {archive_limit // MIB} MiB")
            elif path.suffix.lower() in (".cdp", ".cdp2"):
                yield from scan_cdp(path, errors)
            elif path.suffix.lower() == ".ja":
                yield from scan_ja(path, scope, errors=errors)
            else:
                raise ValueError("Expected a KUID folder, CDP or compatible JA")
        except SOURCE_ERRORS as error:
            errors.append({"source": str(path), "status": "unreadable", "reason": str(error) or type(error).__name__})


def single_mesh_track(cfg):
    track = cfg.get("track")
    table = cfg.get("mesh-table")
    required = {"mesh-length", "track-lod-tree"}
    cross_section = "adjust-cross-section-to-ground"
    if (not isinstance(track, dict) or not isinstance(table, dict) or
            not required <= track.keys() <= required | {cross_section} or
            track.get(cross_section, 0) not in (0, [0], "0")):
        return None
    tree = track["track-lod-tree"]
    if not isinstance(tree, dict) or tree.keys() != {"mesh"} or not isinstance(tree["mesh"], str):
        return None
    owner = tree["mesh"]
    if not isinstance(mesh := table.get(owner), dict):
        return None
    if mesh.keys() - {"mesh", "auto-create"} or not isinstance(mesh.get("mesh"), str):
        return None
    others = table.keys() - {owner}
    if others and (others != {"preview-mesh"} or table["preview-mesh"] != mesh):
        return None
    return mesh["mesh"], scalar(track, "mesh-length")


def rigid_spline_references(cfg):
    slots = {"default": "body", "initiator": "initiator", "divider": "divider", "terminator": "terminator"}
    roles = {role: scalar(cfg, "asset-filename" if role == "body" else role) for role in slots.values()}
    if "mesh-table" not in cfg:
        return roles
    table = cfg["mesh-table"]
    if not isinstance(table, dict) or not table:
        raise ValueError("Classic rigid spline needs a passive mesh table")
    for slot, entry in table.items():
        if (slot not in slots or not isinstance(entry, dict) or entry.keys() - {"mesh", "auto-create"} or
                not isinstance(entry.get("mesh"), str) or not entry["mesh"].strip()):
            raise ValueError(f"Classic rigid spline mesh-table role requires its own runtime support: {slot}")
        if scalar(entry, "auto-create", 1) not in (0, 1, "0", "1"):
            raise ValueError("Invalid Classic rigid spline mesh-table auto-create flag")
        role = slots[slot]
        reference = Conversion.relative(entry["mesh"])
        if roles[role] and Conversion.relative(roles[role]).casefold() != reference.casefold():
            raise ValueError(f"Classic rigid spline has conflicting references for role: {role}")
        roles[role] = reference
    return roles


RIGHTS_TERM = re.compile(r"\bpayware\b|\bpaid content\b|\brequires purchase\b", re.I)
# Claude, 2 Dec 2026: DLS freeware licences routinely name payware to forbid it ("Inclusion of any asset in any
# payware is strictly prohibited"). The original game never reads licence text, so only a sentence that states a
# payment or payware claim counts; one with a prohibition, negation, permission or freeware cue does not. The
# explicit fields below use the same rule as the game's ClassicRightsText98.
RIGHTS_CUE = re.compile(r"\b(?:not|no|never|without|nor|unless|cannot|can't|don't|doesn't|isn't|aren't|mustn't|"
                        r"prohibit\w*|forbid\w*|forbidden|strictly|permission|permitted|allowed|freeware|"
                        r"any payware|referenc\w*)\b", re.I)
RIGHTS_SENTENCE = re.compile(r"(?<=[.!?;])\s+|[\r\n]+")


def claims_restricted(text):
    """True when a sentence of authored text claims paid or payware content."""
    return any(RIGHTS_TERM.search(sentence) and not RIGHTS_CUE.search(sentence)
               for sentence in RIGHTS_SENTENCE.split(str(text)))


RIGHTS_FLAGS = frozenset({"payware", "is-payware", "is-payware-content", "payware-status", "privileges", "drm"})
CLASSIC_PERMITS = frozenset({"permit-edit", "permit-commit", "permit-listing"})


def checked_rights_chunks(chunks):
    # The generic chump decoder collapses duplicate names and truncates malformed integer payloads.
    fields = {}
    for field, kind, raw, _ in chunks:
        name = field.casefold()
        if name in fields or (kind == 1 and len(raw) != 4) or (
                kind == 3 and (not raw or raw[-1] != 0 or 0 in raw[:-1])):
            raise ValueError("Invalid or repeated Classic rights field: " + name)
        fields[name] = kind, raw
    return fields


def rights_scalar(value):
    # Binary chump integers are arrays. A rights flag takes exactly one value.
    if isinstance(value, list) and len(value) == 1:
        return value[0]
    return value


def clear_rights_flag(value):
    value = rights_scalar(value)
    return (type(value) is int and value == 0 or
            isinstance(value, str) and value.casefold() in ("", "0", "false"))


def privileges_restricted(value):
    if value is None:
        return False
    if not isinstance(value, dict):
        return not clear_rights_flag(value)
    # The Classic DLS configs declare these three permissions as 0 or 1.
    for name, field in value.items():
        flag = rights_scalar(field)
        if name.casefold() not in CLASSIC_PERMITS or not (
                type(flag) is int and flag in (0, 1) or isinstance(flag, str) and flag in ("0", "1")):
            return True
    return not value


def rights_flag_restricted(name, value):
    return privileges_restricted(value) if name == "privileges" else not clear_rights_flag(value)


def rights_restricted(cfg):
    for field, value in cfg.items():
        name = field.casefold()
        if name in RIGHTS_FLAGS and rights_flag_restricted(name, value):
            return True
        if (name in ("license", "description", "username") or
                re.fullmatch(r"(?:username|description|name)-[a-z]{2,3}", name)):
            if not isinstance(value, str) or claims_restricted(value):
                return True
    return False


def classic_road_traffic(source):
    cfg = source.config
    rate = float(scalar(cfg, "carrate", 0))
    speed = float(scalar(cfg, "traffic-speed", 10))
    if rate == 0 and "traffic-speed" not in cfg:
        return None
    if (not int(scalar(cfg, "isroad", 0)) or int(scalar(cfg, "istrack", 0)) or
            int(scalar(cfg, "isfreeway", 0)) or int(scalar(cfg, "numlanes", 0)) or
            not math.isfinite(rate) or not math.isfinite(speed) or speed <= 0 or
            3 * max(3., rate) > 3.4028234663852886e38 or 1.1 * speed > 3.4028234663852886e38):
        raise ValueError("Classic road traffic requires an authored two-way road and a finite positive driving speed")
    return dict(sourceSha256=hashlib.sha256(source.config_bytes).hexdigest(), rateSeconds=rate,
                speedMetersPerSecond=speed)


def unsupported(source, *, scenery_smoke_runtime=True):
    cfg = source.config
    if rights_restricted(cfg):
        return "Payware or rights-restricted metadata"
    if source.kind in ("map", "profile"):
        return "Supply the matching map and profile together with --route-track-materials and an authored environment if needed"
    if source.kind == "traincar" and str(scalar(cfg, "engine", 0)) == "1" and cfg.get("pantograph"):
        return "For a supported powered traincar, use --powered-vehicle with its original binary-config sources"
    if any(scalar(cfg, name, "") for name in ("script", "class")):
        return "Authored script or runtime class requires its own port"
    if source.kind == "html-asset":
        try:
            validate_classic_html(source)
        except ValueError as error:
            return str(error)
        return None
    if source.kind == "drivercharacter":
        try:
            classic_driver_fields(source)
        except ValueError as error:
            return str(error)
        return None
    if source.kind == "mesh":
        try:
            classic_driver_mesh_fields(source)
        except ValueError as error:
            return str(error)
        return None
    if source.kind == "mosignal":
        if "script" in cfg or "class" in cfg:
            return "An authored MOSignal selector requires its own port"
        if "trackside" not in cfg or ("buffer-speed" not in cfg and not {"signals", "lights"} <= cfg.keys()):
            return "Standalone signals require an authored trackside offset and explicit signals and lights tables"
        if "buffer-speed" in cfg and {"signals", "lights"}.intersection(cfg):
            return "A Classic buffer with authored signal lamps needs its own combined runtime support"
    if source.kind == "mospeedboard" and "trackside" not in cfg:
        return "Speedboards require an authored trackside number"
    if conversion_kind(source) == "trackside":
        # Claude, 2 Dec 2026: the same metadata the game's RawTrackside reader accepts, plus `extensions`, which holds
        # data only scripts read (e.g. VSR signalling targets); the original config is retained either way.
        fields = {"kuid", "kind", "username", "name", "asset-filename", "description", "author", "contact-email",
                  "contact-website", "license", "organisation", "trainz-build", "category-class", "category-era",
                  "category-region", "category-keyword", "region", "type", "dsid", "folder-icon", "thumbnail",
                  "thumbnails", "trackside", "mesh-table", "kuid-table", "optional-kuid-table", "obsolete-table",
                  "extensions", "__chump_version", "__declared_len"}
        if source.kind == "mojunction":
            fields.update({"mode0", "mode1", "soundscript"})
            try:
                legacy_junction_modes(cfg)
                legacy_junction_sound(source)
            except (ValueError, TypeError, AttributeError) as error:
                return str(error)
        elif source.kind != "mosignal":
            # The original MOTrackside spec sets the restriction flag on tag presence (RawTrackside.Read).
            fields.update({"speedlimit", "surveyor-only"})
        if source.kind == "mosignal":
            fields.update({"signals", "lights", "buffer-speed", "overlap", *SIGNAL_FLAGS})
            if "buffer-speed" in cfg:
                fields.add("surveyor-only")
        active = sorted(field for field in cfg if field not in fields and field.casefold() not in RIGHTS_FLAGS and
                        not re.fullmatch(r"(?:(?:username|description|name)-[a-z]{2,3}|category-(?:era|region)-[0-9]+)",
                                         field) and
                        field != "light" and
                        not (field == "___" and passive_speedboard_separator(source)) and
                        not (source.kind == "mosignal" and field == "function" and
                             str(scalar(cfg, "function", "")).casefold() == "tracksignal"))
        if active:
            return "Track Object fields require their own runtime support: " + ", ".join(active)
    if source.kind == "traincar":
        return ("Use prepare_local_vehicle98.py for a supported prepared vehicle, or import_local_stock98.py "
                "for an exact native donor when its model is already installed")
    if source.kind in ("map", "profile"):
        return "Use import_local_route98.py with a complete TrainzLab New Route export, including its paired profile"
    if source.kind not in ("groundtexture", "scenery", "track", "bridge", "consist", "mospeedboard", "mosignal", "mojunction"):
        return f"Kind {source.kind or '(unspecified)'} needs a dedicated importer"
    if source.kind == "track":
        try:
            classic_road_traffic(source)
        except (TypeError, ValueError, OverflowError) as error:
            return str(error)
    fields = ("track", "track-lod-tree", "bridgetrack", "nightmode", "attached-track",
              "snapgrid", "snapmode", "rotate-yz", "animation-loop-speed", "soundscript")
    simple_track = single_mesh_track(cfg) if source.kind == "track" else None
    active = [name for name in fields if name in cfg and (name != "track" or simple_track is None)
              and (name != "bridgetrack" or source.kind != "bridge")
              and (name != "nightmode" or source.kind != "scenery" or not supported_scenery_night(cfg))
              and (name != "soundscript" or source.kind != "mojunction" and
                   (source.kind != "scenery" or not supported_scenery_sound(source)))]
    if source.kind == "scenery" and (not scenery_smoke_runtime or "trackside" in cfg):
        active.extend(sorted(name for name in cfg if SCENERY_SMOKE_FIELD.fullmatch(name)))
    elif source.kind == "scenery":
        try:
            scenery_smoke(cfg)
        except ValueError:
            active.extend(sorted(name for name in cfg if SCENERY_SMOKE_FIELD.fullmatch(name)))
    if active:
        return "Authored fields require their own runtime support: " + ", ".join(active)
    return None


def conversion_kind(source):
    if source.kind in ("mospeedboard", "mosignal", "mojunction") or (source.kind == "scenery" and "trackside" in source.config):
        return "trackside"
    if source.kind == "bridge":
        return "track"
    return source.kind


def classic_bridge_metadata(source, declared_dependencies):
    cfg, raw = source.config, source.config_bytes
    if not raw or len(raw) > MIB:
        raise ValueError("Classic bridge needs its original config within 1 MiB")
    allowed = {"kuid", "kind", "username", "description", "author", "contact-email", "contact-website",
               "license", "organisation", "trainz-build", "category-class", "category-era", "category-region",
               "category-keyword", "thumbnails", "thumbnail", "region", "name", "dsid", "rgb", "folder-icon",
               "kuid-table", "optional-kuid-table", "obsolete-table", "asset-filename", "type", "istrack", "isroad",
               "height", "length", "bridgetrack", "trackoffsets", "trackdirections", "istunnel", "endlength",
               "upright", "grounded", "is_silent", "initiator", "divider", "terminator", "bendy", "repeats",
               "carrate", "light", "casts_shadows", "uncached_alphas", "script", "class", "width", "mesh-table", "alias",
               "__chump_version", "__declared_len", *RIGHTS_FLAGS}
    for name, value in cfg.items():
        localized = re.fullmatch(r"(?:name|username|description)-[a-z]{2,3}", name)
        if localized and re.search(r"\b(?:payware|paid content|requires purchase)\b", str(value), re.I):
            raise ValueError("Payware or rights-restricted Classic bridge metadata")
        if name not in allowed and not localized and not re.fullmatch(r"category-(?:era|region)-[0-9]+", name):
            raise ValueError(f"Classic bridge field requires its own runtime support: {name}")
    binary_fields = {}
    if raw.startswith(b"ACS$"):
        for name, kind, data, _ in chunks(raw[16:]):
            name = name.lower()
            if name in binary_fields:
                raise ValueError(f"Repeated original Classic bridge field: {name}")
            binary_fields[name] = kind, data

    def words(field):
        if field not in cfg:
            return []
        if binary_fields:
            kind, payload = binary_fields[field]
            if kind not in (1, 2) or len(payload) % 4 or len(payload) > 4 * 255:
                raise ValueError(f"Invalid Classic bridge lane words: {field}")
            values = [value for value, in struct.iter_unpack("<i" if kind == 1 else "<f", payload)]
        else:
            fields = cfg[field].split(",", 255)
            if len(fields) > 255:
                raise ValueError(f"Too many Classic bridge lane words: {field}")
            values = [float(value) for value in fields]
        try:
            values = [struct.unpack("<f", struct.pack("<f", value))[0] for value in values]
        except OverflowError as error:
            raise ValueError(f"Classic bridge lane word exceeds binary32: {field}") from error
        if not all(map(math.isfinite, values)):
            raise ValueError(f"Nonfinite Classic bridge lane word: {field}")
        return values

    def number(field, default=None):
        values = words(field)
        if not values and field not in cfg and default is not None:
            return default
        if len(values) != 1:
            raise ValueError(f"Classic bridge requires one authored number for {field}")
        return values[0]

    def flag(field):
        if field not in cfg:
            return None
        value = number(field)
        if value != int(value) or not -(2**31) <= value < (2**31):
            raise ValueError(f"Classic bridge requires one authored integer for {field}")
        return bool(value)

    end_length = number("endlength", 0)
    if end_length < 0:
        raise ValueError("Classic bridge endlength cannot be negative")
    roles = rigid_spline_references(cfg)
    if end_length > 0 and (not roles["initiator"] or not roles["terminator"] or roles["divider"]):
        raise ValueError("Classic bridge endlength needs both authored end roles and no divider")
    casts_shadows = None
    if "casts_shadows" in cfg:
        shadow_flag = number("casts_shadows")
        if shadow_flag not in (0, 1):
            raise ValueError("Classic bridge casts_shadows must be 0 or 1")
        casts_shadows = bool(shadow_flag)
    for name, default in (("repeats", 1), ("carrate", 0), ("light", 1)):
        if number(name, default) != default:
            raise ValueError(f"Classic bridge field requires its own runtime support: {name}")
    if number("width", 0) < 0 or number("uncached_alphas", 0) not in (0, 1):
        raise ValueError("Invalid Classic bridge width or alpha-cache flag")
    length = number("length")
    if length <= 0:
        raise ValueError("Classic bridge needs a positive authored segment length")
    offsets = words("trackoffsets")
    directions = words("trackdirections")
    height = number("height", 0)
    bendy = number("bendy", 1)
    if bendy not in (0, 1) or bendy == 0 and (
            flag("istrack") is not True or flag("isroad") is True or flag("istunnel") or
            height >= 0 or end_length <= 0 or length < 0.1 or sum(offset != 0 for offset in offsets) != 1 or
            "alias" in cfg or number("upright", 0) != 0 or
            str(scalar(cfg, "type", "")).strip().casefold() not in ("bridge", "bridges")):
        raise ValueError("Classic bridge field requires its own runtime support: bendy")
    carried = cfg.get("bridgetrack")
    if carried is None:
        carried = checked_key(-1, 15, 127)
    elif ((isinstance(carried, list) and len(carried) == 1 and type(carried[0]) is int) or
          (isinstance(carried, str) and re.fullmatch(r"[+-]?[0-9]+", carried))):
        content = int(carried[0] if isinstance(carried, list) else carried)
        if not 0 < content <= 0x7fffffff:
            raise ValueError("Invalid Classic bridge carried resource")
        carried = checked_key(-1, content, 127)
        if declared_dependencies and carried not in declared_dependencies:
            raise ValueError("Classic bridge built-in carried resource disagrees with its KUID table")
    else:
        carried = config_key(carried)
    if any(offsets) and carried == source.key:
        raise ValueError("Classic bridge cannot carry its own deck")
    descriptor = dict(sourceSha256=hashlib.sha256(raw).hexdigest(), height=height,
                      endLength=end_length, castsShadows=casts_shadows, carried=label(carried),
                      trackoffsets=offsets, trackdirections=directions,
                      istrack=flag("istrack"), isroad=flag("isroad"), istunnel=bool(flag("istunnel")))
    if "alias" in cfg:
        alias = config_key(cfg["alias"])
        if alias == source.key:
            raise ValueError("Classic bridge cannot alias its own geometry")
        if casts_shadows is False or roles["divider"]:
            raise ValueError("Classic bridge alias has unsupported shadow or divider overrides")
        descriptor["alias"] = label(alias)
    return carried, descriptor


def project_classic_materials(parsed):
    """Project v103 lighting the way ANG1 LoadChunk_MATL does (0x2c0dc8)."""
    for chunk in parsed["meshes"]:
        terms = chunk["material"]
        if terms["version"] == 103:
            if not math.isfinite(terms["shininess"]) or not all(map(math.isfinite, terms["emissive"])):
                raise ValueError(f"Nonfinite authored MATL lighting for {terms['name']}")
            terms["emissive"] = struct.unpack("<3f", struct.pack("<3f", *(value * 0.5 for value in terms["emissive"])))
            terms["shininess"] = max(terms["shininess"], 10.0)
    return parsed


def authored_scenery_lighting(terms, name, material_type):
    if material_type not in ("onetex", "notex") or terms["version"] not in (102, 103):
        return None
    ambient, diffuse, specular, emissive = (terms[key] for key in ("ambient", "diffuse", "specular", "emissive"))
    shininess = terms["shininess"]
    if ambient == diffuse and specular == emissive == (0, 0, 0) and shininess == 0:
        return None

    bindings = terms["textures"]
    if material_type == "onetex":
        correct_binding = (len(bindings) == 1 and bindings[0]["type"] == 1 and
                           bindings[0]["amount"] == 1 and bool(bindings[0]["path"].strip()))
    else:
        correct_binding = not bindings
    colors = (ambient, diffuse, specular, emissive)
    if (not correct_binding or terms["props"] or terms["two_sided"] not in (0, 1) or
            not 0 <= terms["opacity"] <= 1 or not math.isfinite(shininess) or shininess < 0 or
            any(not math.isfinite(value) or value < 0 for color in colors for value in color)):
        raise ValueError(f"Unsupported authored rigid scenery lighting contract for {name}")
    return dict(ambient=ambient, specular=specular, emissive=emissive, shininess=shininess)


class MissingClassicTexture(ValueError):
    def __init__(self, member, message):
        super().__init__(message)
        self.member = member


class Conversion:
    def __init__(self, payload):
        self.payload = payload
        self.files = {path.relative_to(payload).as_posix().lower(): path for path in payload.rglob("*") if path.is_file()}
        self.materials = []
        self.meshes = []
        self.missing_textures = set()
        self.images = {}

    @staticmethod
    def relative(name, parent=""):
        value = str(name).replace("\\", "/").casefold()
        norm = posixpath.normpath(posixpath.join(parent, value))
        return safe_member(norm).as_posix()

    def read_image(self, filename, *, ground=False):
        from PIL import Image
        from classic_bmp_bounds98 import validate_classic_bmp
        from texture_decode import decode_texture

        @contextmanager
        def open_image(member):
            path = self.files.get(member)
            if path is None:
                raise MissingClassicTexture(member, f"Missing declared image: {member}")
            with path.open("rb") as stream:
                validate_classic_bmp(stream, member, extent_limit=4096 if ground else None)
                with Image.open(stream) as image:
                    yield image

        if filename.endswith(".texture.txt"):
            entries = re.findall(r"^[ \t]*([A-Za-z-]+)[ \t]*=([^\r\n]*)",
                                 self.files[filename].read_text(encoding="utf-8-sig"), re.M)
            settings = {key.casefold(): value.strip().strip('"') for key, value in entries}
            if sum(key.casefold() == "alphahint" for key, _ in entries) > 1:
                raise ValueError("Duplicate Classic texture AlphaHint")
            hint = settings.get("alphahint")
            expected_hint = "semitransparent" if "alpha" in settings else "opaque"
            masked = hint is not None and hint.casefold() == "masked"
            if hint is not None and not masked and hint.casefold() != expected_hint:
                raise ValueError(f"Unsupported Classic texture AlphaHint: {hint}")
            parent = posixpath.dirname(filename)
            primary = self.relative(settings["primary"], parent)
            with open_image(primary) as source:
                rgba = source.convert("RGBA")
            if "alpha" in settings:
                alpha = self.relative(settings["alpha"], parent)
                with open_image(alpha) as source:
                    mask = source.getchannel("A") if "A" in source.getbands() else source.convert("L")
                if mask.size != rgba.size:
                    raise ValueError("Ground or mesh texture's declared alpha dimensions disagree")
                if masked:
                    mask = mask.point(lambda alpha: 255 if alpha >= 128 else 0)
                rgba.putalpha(mask)
            else:
                rgba.putalpha(255)
            return rgba
        if filename.endswith(".texture"):
            blob = self.files[filename].read_bytes()
            from pc_baked_texture98 import decode_jirf_baked_texture, decode_pc_baked_texture, is_jirf_baked_texture
            if blob.startswith(b"FT2E"):
                rgba = decode_pc_baked_texture(blob)
            elif is_jirf_baked_texture(blob):
                rgba = decode_jirf_baked_texture(blob)
            else:
                rgba, _, _, _ = decode_texture(blob)
            return Image.fromarray(rgba)
        with open_image(filename) as image:
            return image.convert("RGBA")

    def texture_path(self, requested, parent=""):
        raw = str(requested).replace("\\", "/").casefold()
        if re.match(r"^(?:[a-z]:)?/", raw):
            # Native IM materials can store the author's absolute working path.
            # Resolve its packaged tail without opening anything outside the asset.
            authored_base = raw.removesuffix(".txt")
            basename = self.relative(posixpath.basename(authored_base))
            matches = {key.removesuffix(".txt") for key in self.files
                       if posixpath.basename(key) in (basename, basename + ".txt")}
            if len(matches) > 1:
                tails = [base for base in matches if authored_base.endswith("/" + base) and ("/" in base or not parent)]
                most_specific = max((base.count("/") for base in tails), default=-1)
                if tails:
                    matches = {base for base in tails if base.count("/") == most_specific}
            if len(matches) > 1:
                # Some authored start/end modules retain absolute paths from a
                # previous project name. A duplicate is interchangeable only
                # if the packaged declarations and decoded RGBA both match.
                def member(base):
                    return base if base in self.files else base + ".txt"

                ordered = sorted(matches)
                first = member(ordered[0])
                declaration = self.files[first].read_bytes()
                image = self.read_image(first)
                if all(self.files[member(base)].read_bytes() == declaration and
                       (other := self.read_image(member(base))).size == image.size and
                       other.tobytes() == image.tobytes() for base in ordered[1:]):
                    matches = {ordered[0]}
            if not matches:
                raise MissingClassicTexture(basename, f"No packaged texture for authored reference {requested}")
            if len(matches) != 1:
                raise ValueError(f"No unique packaged texture for authored reference {requested}")
            bases = matches
        else:
            bases = [self.relative(raw, parent)]
            if parent and not raw.startswith("../"):
                bases.append(self.relative(raw))
        path = next((path for base in bases for path in (base, base + ".txt") if path in self.files), None)
        if path is None:
            raise MissingClassicTexture(bases[0], f"Missing declared texture {requested}")
        return path

    def texture(self, requested, parent="", *, ground=False):
        from PIL import Image
        if requested is None:
            image = Image.new("RGBA", (1, 1), (255, 255, 255, 255))
        else:
            member = self.texture_path(requested, parent)
            image = self.read_image(member, ground=True) if ground else self.read_image(member)
        stream = io.BytesIO()
        image.save(stream, format="PNG")
        png = stream.getvalue()
        name = hashlib.sha256(png).hexdigest() + ".png"
        self.images.setdefault(name, png)
        return "addons/textures/" + name

    def add_material(self, name, texture, color, double_sided=False, finish=None, *, lighting=None):
        material = {"name": name, "texture": texture, "baseColor": color, "doubleSided": double_sided}
        if finish is not None:
            material["classicFinish"] = finish
        if lighting is not None:
            material["classicLighting"] = lighting
        for prior in self.materials:
            if prior == dict(material, id=prior["id"]):
                return prior["id"]
        index = len(self.materials)
        self.materials.append(dict(material, id=index))
        return index

    def resolve_mesh(self, reference):
        return self.resolve_mesh_member(reference, self.files)

    @staticmethod
    def resolve_mesh_member(reference, files):
        path = Conversion.relative(reference)
        if path in files and path.endswith((".im", ".pm")):
            return path
        filenames = {path + suffix for suffix in (".im", ".pm")}
        filenames.update(path + "/" + posixpath.basename(path) + suffix for suffix in (".im", ".pm"))
        matches = sorted(filenames.intersection(files))
        if len(matches) == 1:
            return matches[0]
        raise ValueError(f"Expected one authored IM/PM mesh at {reference}")

    def add_classic_finish(self, material, terms, parent):
        bindings = terms["textures"]
        roles = {entry["type"]: entry for entry in bindings}
        specular = terms.get("specular", ())
        shininess = terms.get("shininess", -1)
        if (len(bindings) != 2 or roles.keys() != {1, 9} or roles[1]["amount"] != 1 or
                not 0 <= roles[9]["amount"] <= 1 or len(specular) != 3 or not all(0 <= value <= 1 for value in specular) or
                not math.isfinite(shininess) or shininess < 0 or terms.get("props") or terms.get("opacity") != 1 or
                terms.get("ambient") != terms.get("diffuse") or tuple(terms.get("emissive", ())) != (0, 0, 0)):
            raise ValueError(f"Unsupported authored diffuse/finish contract for {material['name']}")
        routed = [dict(type=entry["type"], source=entry["path"], amount=entry["amount"],
                       texture=self.texture(entry["path"], parent)) for entry in bindings]
        diffuse, = (entry["texture"] for entry in routed if entry["type"] == 1)
        return self.add_material(material["name"], diffuse, material["color"], material["doubleSided"],
                                 dict(textures=routed, specular=specular, shininess=shininess))

    def add_mesh(self, reference, name, *, shared_texture_binding=False, typed_bumps=None, rigid_root=None,
                 plain_trackside=False, signal_lamps=None, typed_finishes=False, typed_scenery_lighting=False,
                 smoke_anchors=None, allow_missing_texture=False):
        path = self.resolve_mesh(reference)
        blob = self.files[path].read_bytes()
        if len(blob) < 8 or struct.unpack_from("<I", blob, 4)[0] != len(blob) - 8:
            raise ValueError(f"Invalid native mesh extent: {path}")
        parsed = project_classic_materials(parse_jirf(blob))
        # Claude, 2 Dec 2026: the original GEOM loader (TrainzIndexedMeshDefinition::LoadChunk_GEOM, native 0x2b675c)
        # selects the primitive from flags & 0x1f; only 0 and 4 are the triangle lists flatten_mesh builds (every
        # original built-in mesh uses 4). The game's ClassicStaticIm98 reader applies the same rule.
        if any((raw["geom"]["flags"] & 0x1F) not in (0, 4) for raw in parsed["meshes"]):
            raise ValueError(f"Mesh primitive type requires its own reader: {path}")
        if not plain_trackside and typed_scenery_lighting and any(
                re.fullmatch(r"a\.name[0-9]+", attachment["name"], re.IGNORECASE)
                for attachment in parsed["attachments"]):
            raise ValueError(f"Scenery name plates require their own world text renderer: {path}")
        if plain_trackside and signal_lamps is None and parsed["attachments"]:
            raise ValueError(f"Track Object mesh attachments require their own runtime owner: {path}")
        if signal_lamps is not None:
            signal_lamps.extend(parsed["attachments"])
        if smoke_anchors is not None:
            smoke_anchors.extend(parsed["attachments"])
        if any(raw["geom"].get("weights") or raw["geom"].get("influences") or
               (raw["geom"].get("parent") or None) not in (None, rigid_root) for raw in parsed["meshes"]):
            raise ValueError(f"Mesh hierarchy or skinning requires runtime support: {path}")
        pieces = []
        for chunk, mesh in zip(parsed["meshes"], flatten_mesh(parsed, name), strict=True):
            material = mesh["material"]
            textures = material["textures"]
            if shared_texture_binding:
                textures = list(dict.fromkeys(textures))
            material_type = material["name"].lower().rsplit("m.", 1)[-1]
            if plain_trackside and material_type != "onetex":
                raise ValueError(f"Track Object material requires its own renderer contract: {material['name']}")
            bump = typed_bumps is not None and material_type == "tbumptex"
            finish = typed_finishes and material_type in ("reflect", "gloss") and len(chunk["material"]["textures"]) > 1
            if not (bump or finish) and (len(textures) > 1 or material_type not in ("onetex", "notex", "reflect", "gloss")):
                raise ValueError(f"Material requires its own renderer contract: {material['name']}")
            if material_type == "onetex" and not textures:
                raise ValueError(f"Missing authored texture binding for {material['name']} in {path}")
            parent = posixpath.dirname(path)
            if bump:
                terms = chunk["material"]
                roles = {entry["type"]: entry for entry in terms["textures"]}
                tangents = chunk["geom"].get("tangents") or []
                if (roles.keys() != {1, 8} or len(terms["textures"]) != 2 or len(tangents) != len(mesh["verts"]) or
                        not all(math.isfinite(number) for tangent in tangents for number in tangent)):
                    raise ValueError(f"Missing authored diffuse/normal pair or tangents for {material['name']}")
                routed = [{"type": entry["type"], "source": entry["path"], "amount": entry["amount"],
                           "texture": self.texture(entry["path"], parent)} for entry in terms["textures"]]
                texture = next(entry["texture"] for entry in routed if entry["type"] == 1)
                mid = len(self.materials)
                self.materials.append(dict(id=mid, name=material["name"], texture=texture,
                                           baseColor=material["color"], doubleSided=material["doubleSided"]))
                typed_bumps.append(dict(meshId=len(self.meshes), materialId=mid, material=material["name"],
                                        roles=routed, sourceMesh=path,
                                        tangents=[(x, z, -y) for x, y, z in tangents],
                                        terms={field: terms[field] for field in ("ambient", "diffuse", "specular",
                                                                                "emissive", "opacity", "shininess")}))
            elif finish:
                mid = self.add_classic_finish(material, chunk["material"], parent)
            else:
                lighting = (authored_scenery_lighting(chunk["material"], material["name"], material_type)
                            if typed_scenery_lighting else None)
                color = material["color"]
                try:
                    texture = self.texture(textures[0] if textures else None, parent)
                except MissingClassicTexture as error:
                    if not allow_missing_texture or not textures:
                        raise
                    self.missing_textures.add((path, textures[0], error.member))
                    texture = self.texture(None)
                    color = [1, 1, 1, color[3]]
                    lighting = None
                mid = self.add_material(material["name"], texture, color, material["doubleSided"], lighting=lighting)
            verts = [(x, z, -y, nx, nz, -ny, u, v) for x, y, z, nx, ny, nz, u, v in mesh["verts"]]
            indices = mesh["indices"]
            if not verts or not indices or len(indices) % 3 or not all(0 <= i < len(verts) for i in indices):
                raise ValueError(f"Invalid source mesh geometry: {path}")
            if not all(math.isfinite(value) for vertex in verts for value in vertex):
                raise ValueError(f"Nonfinite source mesh geometry: {path}")
            length = max(vertex[2] for vertex in verts) - min(vertex[2] for vertex in verts)
            pieces.append({"id": len(self.meshes), "file": path, "length": length})
            if chunk["geom"].get("parent"):
                pieces[-1]["rigidBone"] = rigid_root
            self.meshes.append((mesh["name"], verts, indices, mid))
        if not pieces:
            raise ValueError(f"No drawable source geometry: {path}")
        return pieces

    def mesh_file(self, target):
        with target.open("wb") as stream:
            stream.write(struct.pack("<4sII", b"TLCM", 1, len(self.meshes)))
            for i, (_, verts, indices, material) in enumerate(self.meshes):
                stream.write(struct.pack("<III", len(verts), len(indices), material))
                for vertex in verts:
                    stream.write(struct.pack("<8f", *vertex))
                stream.write(struct.pack(f"<{len(indices)}I", *indices))
                stream.write(struct.pack("<I", i))
            stream.write(struct.pack("<I", len(self.meshes)))
            for name, _, _, _ in self.meshes:
                data = name.encode()
                stream.write(struct.pack("<I", len(data)))
                stream.write(data)


def write_json(path, value):
    with path.open("w", encoding="utf-8", newline="\n") as stream:
        json.dump(value, stream, indent=2, ensure_ascii=False, allow_nan=False)
        stream.write("\n")


def authored_ground(conversion, cfg):
    names = [name for name in conversion.files if "/" not in name and name.endswith((".texture", ".texture.txt"))]
    bases = sorted({name.removesuffix(".txt") for name in names})
    chosen = scalar(cfg, "texture")
    if "texture-variants" in cfg:
        if chosen is not None:
            raise ValueError("Ground texture declares both a root texture and texture-variants")
        variants = cfg["texture-variants"]
        if not isinstance(variants, dict) or set(variants) != {"0"} or not isinstance(variants["0"], dict):
            raise ValueError("Ground format requires one authored diffuse texture variant")
        additional = sorted(set(variants["0"]) - {"diffuse-texture"})
        if additional:
            raise ValueError("Unsupported authored ground texture channels: " + ", ".join(additional))
        chosen = scalar(variants["0"], "diffuse-texture")
        if not isinstance(chosen, str) or not chosen.strip():
            raise ValueError("Ground texture variant has no authored diffuse binding")
    if chosen is None:
        filename = scalar(cfg, "asset-filename")
        matched = conversion.relative(filename) if filename else None
        valid = {matched, matched + ".texture"} if matched else set()
        preferred = [name for name in bases if name in valid]
        if len(preferred) == 1:
            chosen = preferred[0]
        elif len(bases) == 1:
            chosen = bases[0]
        else:
            raise ValueError("Ground texture has no unambiguous authored primary texture")
    return conversion.texture(chosen, ground=True)


def scenery_meshes(cfg):
    table = cfg.get("mesh-table")
    if table is None:
        return [scalar(cfg, "asset-filename")]
    entries = []
    for kind, entry in table.items():
        if not isinstance(entry, dict):
            raise ValueError("Unsupported mesh-table entry")
        auto = int(scalar(entry, "auto-create", int(kind == "default")))
        if not auto:
            continue
        if set(entry).intersection({"anim", "animation-loop-speed", "att", "att-parent", "mesh-asset", "effects"}):
            raise ValueError("Scenery attachment or animation requires its own runtime owner")
        entries.append(scalar(entry, "mesh"))
    return entries


# Claude, 2 Dec 2026 (IMPORTER-GENERAL98.md row 3): ANG1's case-sensitive nightmode reader 0x5103b4
# (northbay-native-night-modes-r1.json) gives "home" mode 1 and "lamp", "Home" and "HOME" mode 0. "constant" (2) and
# "car" (3) have no port renderer yet. Night meshes are the legacy `night` folder or mesh and the mesh-table slots
# naming a `night-mesh-base`, as the stock scenery assembly marks them (scenery_assembly62.mark_night_meshes). The
# port draws modes 0 and 1 alike, as it does for stock, Highland and Northbay night scenery.
SCENERY_NIGHT_MODES = {"none", "lamp", "home", "Home", "HOME"}


def scenery_night(cfg):
    """(authored night mode, night mesh references) for ordinary scenery, or ValueError naming the gap."""
    mode = scalar(cfg, "nightmode", "none")
    if mode not in SCENERY_NIGHT_MODES:
        raise ValueError(f"Scenery night mode {mode} requires its own runtime support")
    if mode == "none":
        # Mode 255 never shows a night mesh; the day slots convert as before.
        return mode, []
    table = cfg.get("mesh-table") or {}
    if not isinstance(table, dict):
        raise ValueError("Unsupported mesh-table")
    legacy = cfg.get("night")
    references = []
    if legacy is not None:
        if not isinstance(legacy, str) or not legacy.strip():
            raise ValueError("Legacy scenery night mesh needs an authored path")
        references.append(legacy)
    for slot, entry in table.items():
        if not isinstance(entry, dict) or "night-mesh-base" not in entry:
            continue
        if legacy is not None:
            raise ValueError("Scenery declares both a legacy night mesh and a mesh-table night slot")
        extra = sorted(set(entry) - {"mesh", "night-mesh-base"})
        if extra:
            raise ValueError(f"Scenery night slot {slot} fields require their own runtime owner: " + ", ".join(extra))
        name = scalar(entry, "night-mesh-base")
        base = table.get(name)
        if (slot == "default" or not isinstance(base, dict) or "night-mesh-base" in base or
                not int(scalar(base, "auto-create", int(name == "default")))):
            raise ValueError(f"Scenery night slot {slot} does not bind to an auto-created day slot")
        references.append(scalar(entry, "mesh"))
    if not references:
        raise ValueError("Scenery night mode has no authored night mesh")
    return mode, references


def supported_scenery_night(cfg):
    try:
        scenery_night(cfg)
    except ValueError:
        return False
    return True


def scenery_sound(source, payload=None):
    """Claude, 2 Dec 2026 (IMPORTER-GENERAL98.md row 4): the scenery SoundScript in the route sound catalogue's asset
    form, built by classic_scenery_sounds98.sound_definition (ANG1GS 0x1e3a70 sample selection; groups on a mesh
    attachment stay refused). Each file row names its `member` in the retained original folder, from which the game
    reads the sample (LocalScenerySounds98), so no audio is copied. Without a payload only the config is checked."""
    from classic_scenery_sounds98 import SoundProvider, sound_definition
    members = {}
    if payload is not None:
        for path in sorted(payload.rglob("*")):
            if path.is_file():
                relative = path.relative_to(payload).as_posix()
                members[relative] = (path.read_bytes, {"member": relative})
    provider = SoundProvider(label(source.key), b"", {}, members)
    return sound_definition(label(source.key), source.config, provider, {})


def legacy_junction_modes(cfg):
    if "mesh-table" in cfg:
        raise ValueError("A Classic junction mesh table needs its own mode reader")
    modes = []
    for field in ("mode0", "mode1"):
        directory = scalar(cfg, field)
        if not isinstance(directory, str) or not directory.strip() or "/" in directory or "\\" in directory:
            raise ValueError(f"Classic legacy junction needs an authored mode directory: {field}")
        modes.append(safe_member(f"{directory}/{directory}.im").as_posix())
    if modes[0].casefold() == modes[1].casefold():
        raise ValueError("Classic junction modes must have distinct authored members")
    return modes


def legacy_junction_sound(source, payload=None):
    if "soundscript" not in source.config:
        return None
    definition = scenery_sound(source, payload)
    group = definition["groups"].get("toggle")
    if group is None or len(definition["groups"]) != 1:
        raise ValueError("Classic junction needs one authored positional toggle WAV group")
    parameters = group["parameters"]
    samples = group["samples"]
    if (parameters.get("trigger") != "toggle" or len(samples) != 1 or not samples[0].endswith(".wav") or
            set(parameters) - {"trigger", "distance", "nostartdelay", "repeat-delay", "sound"}):
        raise ValueError("Classic junction needs one authored positional toggle WAV group")
    if payload is not None and definition["missingSamples"]:
        raise ValueError("Classic junction is missing its authored toggle recording")
    return definition


def supported_scenery_sound(source):
    try:
        scenery_sound(source)
    except (ValueError, TypeError, AttributeError):
        return False
    return True


SCENERY_SMOKE_FIELD = re.compile(r"smoke[0-9]+")
SCENERY_SMOKE_KEYS = {"attachment", "mode", "color", "accel", "start", "period", "rate", "velocity",
                      "lifetime", "minsize", "maxsize", "enabled"}


def scenery_smoke(cfg):
    """Read the rigid ordinary/timeofday subset of ANG1 FXSteamEmitterSpec (0x27389c)."""
    definitions = []
    for name, fields in cfg.items():
        if not SCENERY_SMOKE_FIELD.fullmatch(name):
            continue
        suffix = name[5:]
        if len(suffix) > 2 or suffix != str(int(suffix)) or int(suffix) >= 64 or not isinstance(fields, dict):
            raise ValueError(f"{name}: invalid numbered smoke identity or container")
        extra = fields.keys() - SCENERY_SMOKE_KEYS
        if extra:
            raise ValueError(f"{name}: unsupported smoke parameter {sorted(extra)[0]}")

        def values(field, count, default=None, maximum=0):
            value = fields.get(field, default)
            items = value.split(",") if isinstance(value, str) else value if isinstance(value, list) else [value]
            if not count <= len(items) <= max(count, maximum):
                if maximum > count:
                    raise ValueError(f"{name}: invalid authored schedule extent in {field}")
                raise ValueError(f"{name}: smoke {field} requires {count} value(s)")
            try:
                nums = [struct.unpack("<f", struct.pack("<f", float(item)))[0] for item in items]
            except (TypeError, ValueError, OverflowError, struct.error) as error:
                raise ValueError(f"{name}: invalid smoke number in {field}") from error
            if not all(map(math.isfinite, nums)):
                raise ValueError(f"{name}: invalid smoke number in {field}")
            return nums

        attachment = fields.get("attachment")
        mode = fields.get("mode")
        if (not isinstance(attachment, str) or not 2 < len(attachment) <= 63 or
                not attachment.casefold().startswith("a.") or mode not in ("time", "timeofday")):
            raise ValueError(f"{name}: smoke needs a rigid attachment and time or timeofday mode")
        timed = mode == "time"
        window_limit = 1 if timed else 64
        starts = values("start", 1, [0], window_limit)
        periods = values("period", 1, [-1], window_limit)
        if len(starts) != len(periods):
            raise ValueError(f"{name}: unsupported schedule pairing")
        for index, (start, period) in enumerate(zip(starts, periods)):
            if (start < 0 or not timed and (start >= 1 or period > 1) or
                    period < 0 and period != -1 or timed and period == 0 or
                    index > 0 and (start <= starts[index - 1] or periods[index - 1] < 0 or
                                   start < starts[index - 1] + periods[index - 1])):
                raise ValueError(f"{name}: expected ordered, disjoint authored schedule windows")
        rate, = values("rate", 1)
        velocity, = values("velocity", 1)
        lifetime, = values("lifetime", 1)
        minimum, = values("minsize", 1)
        maximum, = values("maxsize", 1)
        enabled, = values("enabled", 1, [1])
        # ANG1 uses opaque white below three channels and opaque alpha for RGB.
        color = values("color", 2, maximum=4)
        if len(color) == 2:
            color = [255, 255, 255, 255]
        elif len(color) == 3:
            color.append(255)
        accel = values("accel", 3, [0, 0, 0])
        if (min(rate, velocity) < 0 or min(lifetime, minimum, maximum) <= 0 or enabled not in (0, 1) or
                any(not 0 <= channel <= 255 for channel in color) or accel[0] ** 2 + accel[1] ** 2 > 3.4028234663852886e38):
            raise ValueError(f"{name}: unsupported ordinary timed smoke data")
        definitions.append(dict(index=int(suffix), attachment=attachment, mode=mode, color=color, accel=accel,
                                start=starts[0] if len(starts) == 1 else starts,
                                period=periods[0] if len(periods) == 1 else periods,
                                rate=rate, velocity=velocity, lifetime=lifetime,
                                minimum=minimum, maximum=maximum, enabled=bool(enabled)))
    definitions.sort(key=lambda row: row["index"])
    if any(row["index"] != i for i, row in enumerate(definitions)):
        raise ValueError("smoke: noncontiguous numbered emitters")
    return definitions


def bind_scenery_smoke(definitions, anchors):
    requested = {row["attachment"].casefold() for row in definitions}
    if any(anchor["name"].casefold() not in requested and
           not re.fullmatch(r"a\.smoke[0-9]+|a\.steam\.[a-z0-9]+|point[0-9]+", anchor["name"], re.IGNORECASE)
           for anchor in anchors):
        raise ValueError("smoke: the source mesh declares an attachment with another runtime owner")
    for row in definitions:
        matched = [anchor for anchor in anchors if anchor["name"].casefold() == row["attachment"].casefold()]
        if len(matched) != 1:
            raise ValueError(f"smoke{row['index']}: requires one exact rigid attachment frame")
        anchor, = matched
        orient, (x, y, z) = anchor["orientation"], anchor["position"]
        a, b, c, d, e, f, g, h, i = orient
        determinant = a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g)
        if not all(map(math.isfinite, (*orient, x, y, z, determinant))) or abs(determinant) < 1e-6:
            raise ValueError(f"smoke{row['index']}: degenerate rigid attachment frame")
        row.update(orientation=orient, renderOffset=(x, z, -y))
    return definitions


def passive_speedboard_separator(source):
    raw = source.config_bytes
    if source.kind != "mospeedboard" or "speedlimit" in source.config or not raw or not raw.startswith(b"ACS$"):
        return False
    fields = [(kind, data) for name, kind, data, _ in chunks(raw[16:]) if name == "___"]
    return fields == [(5, b"")]


def trackside_number(source, field):
    raw = source.config_bytes
    if raw and raw.startswith(b"ACS$"):
        # The display decoder rounds floats to six decimal places. Mounts and
        # speed restrictions use the exact word from the authored binary tag.
        fields = [(kind, data) for name, kind, data, _ in chunks(raw[16:]) if name == field]
        if len(fields) != 1 or fields[0][0] not in (1, 2) or len(fields[0][1]) != 4:
            raise ValueError(f"Track Object needs one authored binary {field} number")
        kind, data = fields[0]
        value, = struct.unpack("<f" if kind == 2 else "<i", data)
    else:
        value = float(scalar(source.config, field))
    message = f"Track Object needs a finite binary32 {field} number"
    try:
        number, = struct.unpack("<f", struct.pack("<f", value))
    except OverflowError as error:
        raise ValueError(message) from error
    if not math.isfinite(number):
        raise ValueError(message)
    return number


SIGNAL_FLAGS = ("overlap-track-circuited", "double-blocking", "always-controlled")


def binary_signal_aspects(raw):
    tables = [(kind, data) for name, kind, data, _ in chunks(raw[16:]) if name == "signals"]
    if len(tables) != 1 or tables[0][0] != 0:
        raise ValueError("Expected one authored Chump signals table")
    result = {}
    for state, kind, data, _ in chunks(tables[0][1]):
        fields = list(chunks(data)) if kind == 0 else []
        if state in result or len(fields) != 1:
            raise ValueError("Expected one authored Chump light mask per signal aspect")
        name, storage, mask, _ = fields[0]
        if name != "light" or storage not in (1, 2) or len(mask) % 4 or not 4 <= len(mask) <= 256:
            raise ValueError("Unsupported Chump signal light mask")
        numbers = struct.unpack(f"<{len(mask) // 4}{'i' if storage == 1 else 'f'}", mask)
        result[state] = {"light": list(numbers)}
    return result


def signal_lighting(source, conversion, attachments):
    cfg = source.config
    authored, signals = cfg["lights"], cfg["signals"]
    if source.config_bytes and source.config_bytes.startswith(b"ACS$"):
        signals = binary_signal_aspects(source.config_bytes)
    if not isinstance(authored, dict) or not 1 <= len(authored) <= 64:
        raise ValueError("Standalone signal needs 1–64 authored lights")
    if not isinstance(signals, dict) or not 1 <= len(signals) <= 16:
        raise ValueError("Standalone signal needs 1–16 authored aspects")

    points = {}
    for attachment in attachments:
        match = re.fullmatch(r"a\.light(0|[1-9][0-9]?)", attachment["name"], re.I)
        if not match or int(match[1]) >= 64 or match[1] in points:
            raise ValueError("Expected one mesh attachment per a.light index")
        points[match[1]] = attachment

    lamps = []
    for index, entry in authored.items():
        if index not in points or not isinstance(entry, dict) or entry.keys() != {"corona"}:
            raise ValueError("Standalone signal needs a matching a.light attachment and steady corona for each light")
        corona = scalar(entry, "corona")
        if not isinstance(corona, str) or not corona.strip():
            raise ValueError("Standalone signal has no authored corona image")
        relative = conversion.relative(corona)
        stem, extension = posixpath.splitext(relative)
        if extension not in (".tga", ".bmp", ".png", ".texture"):
            raise ValueError("Unsupported standalone signal corona image type")
        packed = stem + ".texture"
        members = {name for name in (relative, packed, packed + ".txt") if name in conversion.files}
        if len(members) != 1:
            raise ValueError(f"Expected one packaged source for signal corona {corona}")
        image = conversion.texture(members.pop())
        position, rotation = points[index]["position"], points[index]["orientation"]
        if not all(math.isfinite(value) for value in (*position, *rotation)):
            raise ValueError("Nonfinite authored signal lamp attachment")
        x, y, z = position
        lamps.append(dict(index=int(index), position=[x, z, -y], orientation=rotation, texture=image))

    aspects = {}
    for state, entry in signals.items():
        if not re.fullmatch(r"0|[1-9]|1[0-5]", state) or not isinstance(entry, dict) or entry.keys() != {"light"}:
            raise ValueError("Unsupported authored standalone signal aspect")
        mask = entry["light"]
        if isinstance(mask, str) and re.fullmatch(r"[0-9]{1,2}(?:\s*,\s*[0-9]{1,2})*", mask.strip()):
            mask = [int(part) for part in mask.split(",")]
        if (not isinstance(mask, list) or not mask or
                any(type(index) not in (int, float) or not 0 <= index < 64 or
                    index != int(index) or str(int(index)) not in authored for index in mask)):
            raise ValueError("Standalone signal aspect needs authored light indices 0–63")
        indices = [int(index) for index in mask]
        if len(set(indices)) != len(indices):
            raise ValueError("Standalone signal aspect repeats a light index")
        aspects[state] = indices

    return dict(lights=lamps, aspects=aspects, options=trackside_signal_options(source))


def trackside_signal_options(source):
    options = {field: trackside_number(source, field) for field in ("overlap", *SIGNAL_FLAGS) if field in source.config}
    if options.get("overlap", 0) < 0 or any(options.get(field, 0) not in (0, 1) for field in SIGNAL_FLAGS):
        raise ValueError("Invalid authored signal overlap or flag")
    return options


def text_consist_kuid(value):
    if not isinstance(value, str) or value.startswith("<") != value.endswith(">"):
        raise ValueError("Missing or invalid text consist KUID")
    tag = value if value.startswith("<") else f"<{value}>"
    if not re.fullmatch(r"<kuid2?:-?[0-9]+:[0-9]+(?::[0-9]+)?>", tag, re.I):
        raise ValueError("Missing or invalid text consist KUID")
    return config_key(tag)


def consist_cars(config, *, text=False):
    entries = config.get("consist-list")
    if not isinstance(entries, dict) or not 1 <= len(entries) <= 4096:
        raise ValueError("Original consist needs 1–4096 ordered car records")
    cars = []
    for i, (name, row) in enumerate(entries.items()):
        if name != f"car{i}" or not isinstance(row, dict) or row.keys() != {"car-kuid", "car-dir"}:
            raise ValueError("Original consist has an unsupported car record")
        direction = scalar(row, "car-dir")
        if text:
            if direction not in ("0", "1"):
                raise ValueError("Original text consist car-dir must be authored as 0 or 1")
            cars.append((text_consist_kuid(row["car-kuid"]), direction == "1"))
        else:
            if type(direction) is not int or direction not in (0, 1):
                raise ValueError("Original consist car-dir must be authored as 0 or 1")
            cars.append((config_key(row["car-kuid"]), bool(direction)))
    return cars


def validate_text_consist(config, payload, config_name, cars, key):
    text_tags = {"kind", "license", "username", "description", "author", "asset-filename", "category-class",
                 "category-era", "category-region", "organisation", "contact-email", "contact-website"}
    thumbnail_paths = set()
    for field, value in config.items():
        localized = re.fullmatch(r"(?:username|description)-[a-z]{2,3}", field)
        if field in text_tags or localized:
            if not isinstance(value, str) or "\0" in value:
                raise ValueError(f"Invalid Classic text metadata {field}")
            if (field in ("license", "username", "description") or localized) and claims_restricted(value):
                raise ValueError("The Classic consist is payware or rights-restricted")
        elif field in RIGHTS_FLAGS:
            if rights_flag_restricted(field, value):
                raise ValueError("The Classic consist is payware or rights-restricted")
        elif field == "trainz-build":
            if not isinstance(value, str) or not re.fullmatch(
                    r"\s*[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?\s*", value):
                raise ValueError("Invalid Classic trainz-build value")
            number = float(value)
            if not math.isfinite(number) or abs(number) > 3.4028235e38:
                raise ValueError("Invalid Classic trainz-build value")
        elif field == "optional-kuid-table":
            if value != {}:
                raise ValueError("Classic consist optional-kuid-table requires optional resources")
        elif field == "thumbnails":
            if not isinstance(value, dict) or len(value) > 256:
                raise ValueError("Invalid Classic consist thumbnail table")
            for slot, row in value.items():
                if (not isinstance(row, dict) or not isinstance(row.get("image"), str) or
                        row.keys() - {"image", "width", "height"} or any(
                            not isinstance(number, str) or not re.fullmatch(r"[0-9]+", number) or int(number) > 0xffffffff
                            for tag, number in row.items() if tag != "image")):
                    raise ValueError(f"Invalid authored Classic consist thumbnail {slot}")
                path = safe_member(row["image"])
                if path.suffix.casefold() not in (".png", ".jpg", ".jpeg"):
                    raise ValueError("Invalid authored Classic consist thumbnail path")
                thumbnail_paths.add(path.as_posix().casefold())
        elif field not in {"kuid", "kuid-table", "consist-list"}:
            raise ValueError(f"Unsupported Classic consist field {field}")
    table = config.get("kuid-table", {})
    if not isinstance(table, dict) or len(table) > 4096:
        raise ValueError("The original consist has an invalid KUID table")
    dependencies = {text_consist_kuid(value) for value in table.values()} | {vehicle for vehicle, _ in cars}
    if key in dependencies or len(dependencies) > 4096:
        raise ValueError("Invalid Classic consist dependency declaration")
    for member in payload.rglob("*"):
        if not member.is_file():
            continue
        relative = member.relative_to(payload).as_posix().casefold()
        if relative == config_name:
            continue
        if relative not in thumbnail_paths:
            raise ValueError(f"Unsupported Classic consist companion {relative}")
        if not 8 <= member.stat().st_size <= 8 * MIB:
            raise ValueError(f"Invalid Classic consist thumbnail {relative}")
        with member.open("rb") as stream:
            signature = stream.read(8)
        if signature != b"\x89PNG\r\n\x1a\n" and not signature.startswith(b"\xff\xd8\xff"):
            raise ValueError(f"Invalid Classic consist thumbnail {relative}")


def convert_consist(source, payload, output):
    config_paths = [path for path in payload.iterdir() if path.is_file()]
    configs = [path for path in config_paths if path.name.casefold() == "config.chump"]
    if not configs:
        configs = [path for path in config_paths if path.name.casefold() == "config.txt"]
    if len(configs) != 1 or not 0 < configs[0].stat().st_size <= MIB:
        raise ValueError("Consist preparation requires one original config.chump or config.txt within 1 MiB")
    config = configs[0]
    config_name = config.name.casefold()
    text = config_name == "config.txt"
    raw = config.read_bytes()
    authored = read_config(config_name, raw)
    parse_key = text_consist_kuid if text else config_key
    if (parse_key(authored["kuid"]) != source.key or scalar(authored, "kind") != "consist" or
            scalar(authored, "username") != source.name or not 1 <= len(source.name) <= 512):
        raise ValueError("Original consist config identity differs from the imported asset")
    cars = consist_cars(authored, text=text)
    if text:
        validate_text_consist(authored, payload, config_name, cars, source.key)
    output.mkdir()
    row = {"schema": "trainzlab-local-consist/1", "kuid": label(source.key), "name": source.name,
           "sourceSha256": hashlib.sha256(raw).hexdigest(),
           "vehicles": [{"kuid": label(key), "facing": facing} for key, facing in cars]}
    write_json(output / "consist.json", row)
    return {}, row


def authored_chunky_track(source, conversion, spline, ordinary_legacy_rail):
    config = source.config
    if not {"chunky_mesh", "chunky_info"} & config.keys():
        return
    profile = config.get("chunky_info")
    atlas = scalar(config, "chunky_mesh")
    if not ordinary_legacy_rail or set(spline["roles"]) != {"body"} or not isinstance(atlas, str) or not atlas:
        raise ValueError("Classic ChunkyTrack requires a legacy rail, a preview body and its authored atlas")
    original = source.config_bytes
    if not original or not source.config_member:
        raise ValueError("Classic ChunkyTrack requires its original config member")
    if original.startswith(b"ACS$"):
        fields = [(kind, payload) for name, kind, payload, _ in chunks(original[16:]) if name.lower() == "chunky_info"]
        if len(fields) != 1 or fields[0][0] != 2 or len(fields[0][1]) != 28:
            raise ValueError("Classic ChunkyTrack needs seven authored binary32 profile words")
        profile = struct.unpack("<7f", fields[0][1])
    elif isinstance(profile, str):
        profile = [float(word) for word in profile.split(",", 7)]
    else:
        raise ValueError("Classic ChunkyTrack needs seven comma-separated profile numbers")
    if len(profile) != 7 or any(not math.isfinite(word) for word in profile):
        raise ValueError("Classic ChunkyTrack must use seven finite profile numbers")
    try:
        words = struct.unpack("<7f", struct.pack("<7f", *profile))
        width = 2 * words[1]
        rise, run = words[3] - words[0], words[1] - words[2]
        if not width:
            raise ValueError("Classic ChunkyTrack cannot have a zero width")
        struct.pack("<4f", width, rise * rise + run * run, words[2] ** 2, words[2] / width)
    except OverflowError as error:
        raise ValueError("Classic ChunkyTrack profile cannot produce finite authored section vertices") from error
    atlas = safe_member(atlas.replace("\\", "/")).as_posix()
    texture = f"{atlas}/{posixpath.basename(atlas)}.texture"
    member = conversion.texture_path(texture)
    if member.casefold() not in (texture.casefold(), texture.casefold() + ".txt"):
        raise ValueError("Classic ChunkyTrack atlas must be present at its authored source path")
    prepared = conversion.texture(member)
    ballast = conversion.add_material(source.name + "/ballast", prepared, [1, 1, 1, 1])
    rail = conversion.add_material(source.name + "/rails", prepared, [1, 1, 1, 1])
    source_atlas = conversion.files[member].relative_to(conversion.payload).as_posix()
    config_leaf = posixpath.basename(source.config_member.replace("\\", "/"))
    spline["chunkyTrack"] = dict(config=config_leaf, configSha256=hashlib.sha256(original).hexdigest(),
                                atlas=source_atlas, ballastMaterialId=ballast, railMaterialId=rail)


CLASSIC_HTML_SUFFIXES = frozenset({".html", ".htm", ".wav", ".jpg", ".jpeg", ".png", ".bmp", ".tga", ".gif", ".txt", ".css"})


def validate_classic_html(source):
    try:
        build = float(scalar(source.config, "trainz-build", 0))
    except (TypeError, ValueError):
        build = 0
    if not (0 < build <= 3.8):
        raise ValueError("Classic HTML source must declare a build through Trainz 12.")
    if not source.config_bytes or len(source.config_bytes) > MIB:
        raise ValueError("Classic HTML needs an original config within 1 MiB.")
    if not 1 <= len(source.name) <= 512 or "\0" in source.name:
        raise ValueError("Invalid Classic HTML asset name.")
    table = source.config.get("string-table", {})
    if not isinstance(table, dict) or not all(isinstance(value, str) for value in table.values()):
        raise ValueError("Classic HTML requires text values in its string table.")


def convert_classic_html(source, payload, output):
    validate_classic_html(source)
    for member in payload.rglob("*"):
        if member.is_file() and not (member.relative_to(payload).as_posix().casefold() == "config.chump" or
                                     member.suffix.casefold() in CLASSIC_HTML_SUFFIXES):
            raise ValueError("Unsupported Classic HTML member: " + member.relative_to(payload).as_posix())
    row = {"kind": source.kind, "name": source.name}
    if source.download_station_id:
        row["downloadStationId"] = source.download_station_id
    output.mkdir()
    (output / "asset.json").write_text(json.dumps(row, ensure_ascii=False, separators=(",", ":")) + "\n", encoding="utf-8")
    return {}, row


CLASSIC_DRIVER_SUFFIXES = frozenset({".tga", ".jpg", ".jpeg", ".bmp", ".png", ".texture", ".txt"})


def classic_driver_fields(source):
    try:
        build = float(scalar(source.config, "trainz-build", 0))
    except (TypeError, ValueError):
        build = 0
    if not (0 < build <= 3.8):
        raise ValueError("Classic driver character must declare a build through Trainz 12.")
    if not source.config_bytes or len(source.config_bytes) > MIB:
        raise ValueError("Classic driver character needs an original config within 1 MiB.")
    if not 1 <= len(source.name) <= 256 or any(ord(char) < 32 or 127 <= ord(char) <= 159 for char in source.name):
        raise ValueError("Invalid Classic driver character name.")
    face = scalar(source.config, "face-texture")
    if not isinstance(face, str) or not face:
        raise ValueError("Missing authored face-texture.")
    return safe_member(face.replace("\\", "/")).as_posix(), config_key(source.config.get("mesh"))


def convert_classic_driver(source, payload, output):
    face, mesh = classic_driver_fields(source)
    conversion = Conversion(payload)
    for member in conversion.files:
        if member != "config.chump" and posixpath.splitext(member)[1] not in CLASSIC_DRIVER_SUFFIXES:
            raise ValueError("Unsupported Classic driver character member: " + member)
    member = face.casefold()
    if member not in conversion.files:
        member += ".txt"
    if member not in conversion.files:
        raise ValueError("Missing authored driver face texture: " + face)
    portrait = conversion.read_image(member)
    if not all(1 <= extent <= 4096 for extent in portrait.size):
        raise ValueError("Classic driver portrait exceeds the prepared texture limit.")
    output.mkdir()
    image = output / "driver.png"
    portrait.save(image, format="PNG")
    row = {"kind": source.kind, "name": source.name, "mesh": label(mesh), "face": face,
           "portraitSha256": hashlib.sha256(image.read_bytes()).hexdigest()}
    if source.download_station_id:
        row["downloadStationId"] = source.download_station_id
    (output / "asset.json").write_text(json.dumps(row, ensure_ascii=False, separators=(",", ":")) + "\n", encoding="utf-8")
    return {}, row


def classic_driver_mesh_fields(source):
    cfg = source.config
    if "trainz-build" in cfg:
        try:
            build = float(scalar(cfg, "trainz-build", 0))
        except (TypeError, ValueError):
            build = 0
        if not (0 < build <= 3.8):
            raise ValueError("Classic character mesh must declare a build through Trainz 12.")
    if not source.config_bytes or len(source.config_bytes) > MIB:
        raise ValueError("Classic character mesh needs an original config within 1 MiB.")
    if not 1 <= len(source.name) <= 256 or any(ord(char) < 32 or 127 <= ord(char) <= 159 for char in source.name):
        raise ValueError("Invalid Classic character mesh name.")
    poses = cfg.get("mesh-table")
    if not isinstance(poses, dict) or "sitting" not in poses or poses.keys() - {"standing", "sitting"}:
        raise ValueError("Standalone Classic mesh requires authored driver sitting and optional standing poses.")
    members = set()
    for row in poses.values():
        pose = row.get("mesh") if isinstance(row, dict) else None
        if not isinstance(pose, str) or not pose.casefold().endswith(".im") or row.keys() - {"mesh", "auto-create"}:
            raise ValueError("Classic character mesh requires passive indexed pose meshes.")
        members.add(safe_member(pose.replace("\\", "/")).as_posix().casefold())
    return members


def convert_classic_driver_mesh(source, payload, output):
    members = classic_driver_mesh_fields(source)
    files = Conversion(payload).files
    for member in files:
        if member != "config.chump" and posixpath.splitext(member)[1] not in CLASSIC_DRIVER_SUFFIXES | {".im"}:
            raise ValueError("Unsupported Classic character mesh member: " + member)
    for member in sorted(members):
        if member not in files:
            raise ValueError("Missing authored Classic character pose mesh: " + member)
        with files[member].open("rb") as stream:
            header = stream.read(12)
            size = os.fstat(stream.fileno()).st_size
        if (len(header) < 12 or header[:4] != b"JIRF" or header[8:] != b"IDXM" or
                struct.unpack_from("<I", header, 4)[0] != size - 8):
            raise ValueError("Invalid authored Classic character mesh extent or type: " + member)
    row = {"kind": source.kind, "name": source.name}
    if source.download_station_id:
        row["downloadStationId"] = source.download_station_id
    output.mkdir()
    (output / "asset.json").write_text(json.dumps(row, ensure_ascii=False, separators=(",", ":")) + "\n", encoding="utf-8")
    return {}, row


def classic_bridge_alias_members(config, files):
    table = config.get("thumbnails", {})
    if not isinstance(table, dict) or any(not isinstance(slot, dict) or not isinstance(slot.get("image"), str)
                                          for slot in table.values()):
        raise ValueError("Invalid Classic bridge alias thumbnail table")
    images = [slot["image"] for slot in table.values()]
    if thumbnail := scalar(config, "thumbnail"):
        images.append(thumbnail)
    allowed = {"config.txt", "config.chump"}
    for image in images:
        name = Conversion.relative(image)
        if posixpath.splitext(name)[1] not in (".jpg", ".jpeg", ".png"):
            raise ValueError(f"Unsupported Classic bridge alias thumbnail: {image}")
        allowed.add(name)
    if replacements := files.keys() - allowed:
        raise ValueError("Classic bridge alias member requires its own override support: " +
                         ", ".join(sorted(replacements)))


def classic_bridge_alias_roles(assets, config, alias):
    user, content, revision = alias
    packed = (user & 0x1ffffff) | (revision << 25)
    wire = f"{packed if packed < 2**31 else packed - 2**32}:{content}"
    catalogue = assets / "catalog" / "spline_assets.json"
    if catalogue.stat().st_size > 16 * MIB:
        raise ValueError("Stock spline catalogue exceeds its Classic alias limit")
    provider = json.loads(catalogue.read_bytes()).get(wire, {})
    summary = provider.get("configSummary", {})
    if provider.get("class") != "bridge" or summary.get("kind") != "bridge":
        raise ValueError(f"Classic bridge alias has no exact installed stock bridge geometry: {label(alias)}")
    files = {Conversion.relative(part["file"]) for part in provider["meshes"]}
    roles = rigid_spline_references(config)
    roles["body"] = roles["body"] or scalar(summary, "asset-filename")
    if not roles["body"]:
        raise ValueError("Classic bridge alias source has no authored default body")
    return {role: Conversion.resolve_mesh_member(reference, files) for role, reference in roles.items() if reference}


def classic_ground_metadata(config):
    metadata = {}
    if "region" in config:
        region = config["region"]
        if (not isinstance(region, str) or not region.strip() or len(region.encode("utf-8")) > 512
                or any(ord(char) < 32 or 127 <= ord(char) <= 159 for char in region)):
            raise ValueError("Invalid Classic ground texture region")
        metadata["region"] = region
    if "rgb" in config:
        value = config["rgb"]
        if isinstance(value, str):
            value = [part.strip() for part in value.split(",")]
            if not all(re.fullmatch(r"[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?", part)
                       for part in value):
                raise ValueError("Classic ground texture rgb needs three components in 0–255")
            value = [float(part) for part in value]
        if (not isinstance(value, list) or len(value) != 3
                or not all(type(part) in (int, float) and 0 <= part <= 255 for part in value)):
            raise ValueError("Classic ground texture rgb needs three components in 0–255")
        metadata["minimapRgb"] = list(struct.unpack("<3f", struct.pack("<3f", *value)))
    return metadata


def convert(source, payload, output):
    if source.kind == "consist":
        return convert_consist(source, payload, output)
    if source.kind == "html-asset":
        return convert_classic_html(source, payload, output)
    if source.kind == "drivercharacter":
        return convert_classic_driver(source, payload, output)
    if source.kind == "mesh":
        return convert_classic_driver_mesh(source, payload, output)
    from PIL import Image
    from texture_decode import TextureError
    cfg = source.config
    c = Conversion(payload)
    kind = conversion_kind(source)
    row = {"kind": kind, "name": source.name, "materials": c.materials}
    if source.download_station_id:
        row["downloadStationId"] = source.download_station_id
    try:
        if source.kind == "groundtexture":
            if metadata := classic_ground_metadata(cfg):
                row["classicGround"] = metadata
            texture = authored_ground(c, cfg)
            with Image.open(io.BytesIO(c.images[texture.rsplit("/", 1)[-1]])) as image:
                if not all(1 <= extent <= 4096 for extent in image.size):
                    raise ValueError(f"Ground texture {image.width}x{image.height} exceeds the prepared texture limit")
                row["dimensions"] = list(image.size)
            c.add_material(source.name, texture, [1, 1, 1, 1])
        elif kind in ("scenery", "trackside"):
            trackside = kind == "trackside"
            table = cfg.get("mesh-table")
            if trackside and table is not None and (not isinstance(table, dict) or any(
                    not isinstance(entry, dict) or entry.keys() - {"mesh", "auto-create"} for entry in table.values())):
                raise ValueError("Track Object mesh-table needs passive mesh slots")
            junction = source.kind == "mojunction"
            refs = legacy_junction_modes(cfg) if junction else scenery_meshes(cfg)
            if not refs or any(not ref for ref in refs):
                raise ValueError("No authored scenery mesh reference")
            buffer = source.kind == "mosignal" and "buffer-speed" in cfg
            lamps = [] if source.kind == "mosignal" and not buffer else None
            smoke = [] if trackside else scenery_smoke(cfg)
            smoke_anchors = [] if smoke else None
            mesh_groups = [c.add_mesh(ref, source.name, plain_trackside=trackside, signal_lamps=lamps,
                                      typed_finishes=not trackside, typed_scenery_lighting=True,
                                      smoke_anchors=smoke_anchors, allow_missing_texture=not trackside)
                           for ref in refs]
            parts = [part for group in mesh_groups for part in group]
            if trackside:
                row["trackside"] = {"offset": trackside_number(source, "trackside"),
                                    "meshFiles": [part["file"] for part in parts]}
                if junction:
                    mode_width = len(mesh_groups[0])
                    if not 1 <= mode_width <= 256 or len(mesh_groups[1]) != mode_width:
                        raise ValueError("Classic junction needs equal draw-part counts in both authored modes")
                    row["trackside"]["junctionPartsPerMode"] = mode_width
                    sound = legacy_junction_sound(source, payload)
                    if sound is not None:
                        row["sound"] = sound
                if "light" in cfg:
                    light = trackside_number(source, "light")
                    if light not in (0, 1):
                        raise ValueError("Track Object light must be 0 or 1")
                    if light == 0:
                        row["trackside"]["ambientOnly"] = True
                if source.kind != "mosignal" and "speedlimit" in cfg:
                    speed = trackside_number(source, "speedlimit")
                    if speed <= 0:
                        raise ValueError("Speedboard needs a positive authored speedlimit in metres per second")
                    row["trackside"]["speedMps"] = speed
                if (source.kind != "mosignal" or buffer) and "surveyor-only" in cfg:
                    # ANG1 0x4da7d8 reads an independent Boolean, false by default (RawTrackside.Read).
                    hidden = trackside_number(source, "surveyor-only")
                    if hidden not in (0, 1):
                        raise ValueError("Track Object surveyor-only must be 0 or 1")
                    row["trackside"]["surveyorOnly"] = hidden == 1
                if lamps is not None:
                    if any(posixpath.basename(part["file"]).startswith("rail_end") for part in parts):
                        raise ValueError("A local rail-end signal requires its own buffer runtime support")
                    row["trackside"]["signal"] = signal_lighting(source, c, lamps)
                if buffer:
                    if {"lights", "signals"}.intersection(cfg):
                        raise ValueError("A Classic buffer with authored signal lamps needs its own combined runtime support")
                    threshold = trackside_number(source, "buffer-speed")
                    if threshold <= 0:
                        raise ValueError("A Classic rail buffer needs a positive authored buffer-speed in metres per second")
                    row["trackside"]["bufferSpeedMps"] = threshold
                    row["trackside"]["signal"] = dict(lights=[], aspects={}, options=trackside_signal_options(source))
            else:
                row["rotationRadians"] = math.radians(float(scalar(cfg, "rotstep", 1)))
                if not math.isfinite(row["rotationRadians"]) or row["rotationRadians"] < 0:
                    raise ValueError("Invalid authored rotation increment")
                # Claude, 2 Dec 2026: night parts follow the day parts in meshes.bin; the game's installed-scenery
                # night owner shows them only at night (LocalKuidAddons98 -> NightScenery98).
                night_mode, night_refs = scenery_night(cfg)
                if night_refs:
                    row["nightMode"] = night_mode
                    row["nightMeshes"] = [part["id"] for ref in night_refs for part in c.add_mesh(
                        ref, source.name, typed_finishes=True, typed_scenery_lighting=True, allow_missing_texture=True)]
                if "soundscript" in cfg:
                    row["sound"] = scenery_sound(source, payload)
                if smoke_anchors is not None:
                    row["smoke"] = bind_scenery_smoke(smoke, smoke_anchors)
                if c.missing_textures:
                    row["missingTextures"] = [dict(mesh=mesh, binding=binding, member=member)
                                              for mesh, binding, member in sorted(c.missing_textures)]
        else:
            classification = dict(cfg, istrack=int(scalar(cfg, "istrack", 0)), isroad=int(scalar(cfg, "isroad", 0)))
            bridge = None
            if source.kind == "bridge":
                declared = {config_key(value) for value in cfg.get("kuid-table", {}).values()}
                _, bridge = classic_bridge_metadata(source, declared)
                clazz, reason = "bridge", "bridge"
            else:
                clazz, reason = spline_class(classification)
            simple_track = single_mesh_track(cfg) if bridge is None else None
            # Modern decorative splines can use the same single-leaf schema as track.
            # An explicit istrack=0 and the absence of road or legacy type behaviour
            # leave this authored shape in the ordinary non-rail class.
            simple_decoration = (simple_track is not None and "istrack" in cfg and
                                 classification["istrack"] == 0 and classification["isroad"] == 0 and
                                 not scalar(cfg, "type", ""))
            river = (str(scalar(cfg, "type", "")).strip().casefold() == "river" and "istrack" in cfg and
                     classification["istrack"] == 0 and classification["isroad"] == 0)
            if reason is None and not (simple_decoration or river):
                raise ValueError("Legacy spline class is not present in its source config")
            length = float(simple_track[1] if simple_track is not None else scalar(cfg, "length"))
            if not math.isfinite(length) or length <= 0:
                raise ValueError("Legacy spline segment length needs a positive authored value")
            references = {"body": simple_track[0]} if simple_track is not None else rigid_spline_references(cfg)
            invisible = int(scalar(cfg, "invisible", 0)) if bridge is None else 0
            if invisible not in (0, 1) or invisible and (clazz != "rail" or simple_track is not None or any(
                    references.get(role) for role in ("initiator", "divider", "terminator"))):
                raise ValueError("Classic spline invisible flag requires a legacy rail without end roles")
            if invisible and int(scalar(cfg, "repeats", 1)) not in (0, 1):
                raise ValueError("Classic spline field requires its own runtime support: repeats")
            if invisible and not references["body"]:
                if "default.im" not in c.files:
                    raise ValueError("Classic invisible rail requires its root default.im")
                references["body"] = "default.im"
            if bridge is not None and "alias" in bridge:
                classic_bridge_alias_members(cfg, c.files)
                roles = {}
            else:
                roles = {role: c.add_mesh(ref, source.name, typed_finishes=not river,
                                          typed_scenery_lighting=not river)
                         for role, ref in references.items() if ref}
                if "body" not in roles:
                    raise ValueError("Legacy spline has no authored body mesh reference")
            if river and scalar(cfg, "light", 1) in (0, "0"):
                for material in c.materials:
                    material["unlitAlphaSurface"] = True
            # The original legacy spline reader supplies binary32 +0 when
            # grounded is absent (GROUNDED-DEFAULT114.json).
            raw_grounded = cfg.get("grounded")
            grounded = 0.0 if clazz == "road" else None
            if raw_grounded not in (None, "", []):
                grounded = float(scalar(cfg, "grounded"))
            if grounded is not None and not math.isfinite(grounded):
                raise ValueError("Legacy spline has a nonfinite grounded offset")
            row["spline"] = {"class": clazz, "type": str(scalar(cfg, "type", "")), "length": length,
                             "upright": int(scalar(cfg, "upright", 0)), "silent": bool(int(scalar(cfg, "is_silent", 0))),
                             "grounded": grounded, "roles": roles}
            if (bridge is None and clazz == "road" and row["spline"]["type"].strip().casefold() == "catenary" and
                    "bendy" in cfg and float(scalar(cfg, "bendy")) == 0):
                if ("track" in cfg or {"chunky_mesh", "chunky_info"} & cfg.keys() or length < 0.1 or
                        set(roles) != {"body"} or grounded != 0 or row["spline"]["upright"] != 0 or
                        float(scalar(cfg, "repeats", 1)) not in (0, 1)):
                    raise ValueError("Classic rigid catenary requires one body, neutral grounded and upright, and one repeat")
                if not source.config_member or not source.config_bytes:
                    raise ValueError("Classic rigid catenary requires its original config member")
                config_leaf = posixpath.basename(source.config_member.replace("\\", "/"))
                row["spline"]["legacyRigidRoad"] = dict(
                    config=config_leaf, configSha256=hashlib.sha256(source.config_bytes).hexdigest())
            if bridge is None and (traffic := classic_road_traffic(source)) is not None:
                row["spline"]["roadTraffic"] = traffic
            if invisible:
                row["spline"]["invisibleInDriver"] = True
            if bridge is None and "visible-on-minimap" in cfg:
                visibility = int(scalar(cfg, "visible-on-minimap"))
                if visibility not in (0, 1) or visibility and clazz != "rail":
                    raise ValueError("Invalid Classic spline minimap visibility")
                row["spline"]["visibleOnMinimap"] = bool(visibility)
            authored_chunky_track(source, c, row["spline"],
                                  bridge is None and simple_track is None and clazz == "rail" and not invisible)
            if bridge is not None:
                row["spline"]["bridge"] = bridge
    except TextureError as error:
        raise ValueError(f"Unrenderable source texture: {error}") from error
    output.mkdir()
    if c.meshes or row.get("spline", {}).get("bridge", {}).get("alias"):
        c.mesh_file(output / "meshes.bin")
    write_json(output / "asset.json", row)
    return c.images, row


def installed_keys(assets):
    sources = read_builtin_sources(assets)
    index = assets / "prebuilt" / "assets-index.json"
    if index.is_file():
        try:
            document = json.loads(index.read_bytes())
            if isinstance(document, dict) and document.get("schema") == BUILTIN_SCHEMA and document.get("sourceSha256") == source_hashes(sources):
                keys = [checked_key(*row[:3]) for row in document["assets"]]
                if len(keys) == len(set(keys)):
                    return set(keys)
        except SOURCE_ERRORS:
            pass
    return {checked_key(*row[:3]) for row in build_builtin_index(sources)["assets"]}


BUILTIN_SCHEMA = "trainzlab-prebuilt-kuid-index/1"
BUILTIN_DATABASE = "backend/assetdb.json"
BUILTIN_SPLINES = "catalog/spline_assets.json"
BUILTIN_GROUND = "maps/new-route/manifest.json"
BUILTIN_ROSWORTH = "catalog/surveyor-rosworth-scenery98/identities.json"
BUILTIN_PAINT = "catalog/surveyor-paint98/manifest.json"


def read_builtin_sources(assets):
    if not (assets / "manifest.json").is_file():
        raise ValueError(f"Expected the game's asset root with manifest.json: {assets}")
    return {relative: (assets / relative).read_bytes()
            for relative in (BUILTIN_DATABASE, BUILTIN_SPLINES, BUILTIN_GROUND, BUILTIN_ROSWORTH, BUILTIN_PAINT)
            if (assets / relative).is_file()}


def source_hashes(sources):
    return {relative: hashlib.sha256(data).hexdigest() for relative, data in sources.items()}


def build_builtin_index(sources):
    archive_members = {}
    entries = {}
    if BUILTIN_DATABASE in sources:
        for item in json.loads(sources[BUILTIN_DATABASE])["entries"]:
            if item.get("user") is None or item.get("content") is None:
                continue
            key = checked_key(item["user"], item["content"], item.get("version") or 0)
            location = (item["archive"], item["name"])
            if key not in archive_members or location[1].endswith("/config.chump") and not archive_members[key][1].endswith("/config.chump"):
                archive_members[key] = location
        for key, (archive, member) in archive_members.items():
            entries[key] = [BUILTIN_DATABASE, archive, member]
    if BUILTIN_SPLINES in sources:
        for value in json.loads(sources[BUILTIN_SPLINES]):
            wire, content = map(int, value.split(":"))
            key = checked_key(*decode_kuid(struct.pack("<II", wire & 0xFFFFFFFF, content)))
            entries[key] = [BUILTIN_SPLINES, value]
    if BUILTIN_GROUND in sources:
        ground = json.loads(sources[BUILTIN_GROUND]).get("ground", {}).get("availablePalette97f1", [])
        for i, item in enumerate(ground):
            key = checked_key(*decode_kuid(struct.pack("<II", item["packed"], item["content"])))
            entries[key] = [BUILTIN_GROUND, i]
    if BUILTIN_ROSWORTH in sources:
        addon = json.loads(sources[BUILTIN_ROSWORTH])
        if addon["schema"] != "trainzlab-rosworth-surveyor-identities/1":
            raise ValueError("Unsupported packaged Rosworth asset identities")
        for i, row in enumerate(addon["assets"]):
            entries.setdefault(checked_key(*row), [BUILTIN_ROSWORTH, i])
    if BUILTIN_PAINT in sources:
        addon = json.loads(sources[BUILTIN_PAINT])
        if addon["schema"] != "trainzlab-installed-surveyor-paint/1":
            raise ValueError("Unsupported packaged Surveyor paint identities")
        for i, row in enumerate(addon["entries"]):
            if "texture" not in row:
                continue
            keys = decode_kuid(struct.pack("<II", row["packed"], row["content"]))
            entries.setdefault(checked_key(*keys), [BUILTIN_PAINT, i])
    return {"schema": BUILTIN_SCHEMA, "sourceSha256": source_hashes(sources),
            "assets": [[*key, *selector] for key, selector in sorted(entries.items())]}


def stage_builtin_index(assets):
    index = build_builtin_index(read_builtin_sources(assets))
    target = assets / "prebuilt" / "assets-index.json"
    target.parent.mkdir(exist_ok=True)
    with target.open("x", encoding="utf-8") as output:
        json.dump(index, output, separators=(",", ":"), ensure_ascii=True)
        output.write("\n")
    return len(index["assets"]), target.stat().st_size


@contextmanager
def lock_store(addons):
    with (addons / "import.lock").open("a+b") as lock:
        if os.name == "nt":
            import msvcrt
            lock.seek(0)
            msvcrt.locking(lock.fileno(), msvcrt.LK_NBLCK, 1)
        else:
            import fcntl
            fcntl.flock(lock.fileno(), fcntl.LOCK_EX | fcntl.LOCK_NB)
        yield


def same_tree(left, right):
    files = sorted(path.relative_to(left) for path in left.rglob("*") if path.is_file())
    if files != sorted(path.relative_to(right) for path in right.rglob("*") if path.is_file()):
        return False
    for name in files:
        if (left / name).read_bytes() != (right / name).read_bytes():
            return False
    return True


def check_install_tree(staging, target):
    if target.is_symlink() or (target.exists() and (reparse(target) or not target.is_dir() or not same_tree(staging, target))):
        raise ValueError(f"Existing unindexed payload differs at {target}")


def install_tree(staging, target):
    check_install_tree(staging, target)
    target.parent.mkdir(parents=True, exist_ok=True)
    if not target.exists():
        staging.rename(target)


def data_root(state):
    return state if state.name.casefold() == "userdata" else state / "UserData"


def legacy_root(state):
    configured = os.environ.get("TRAINZLAB_LEGACY_STATE")
    return Path(configured).absolute() if configured else state if state != data_root(state) else None


def selected_sources(paths, scope, records, *, skip_directory):
    for path in paths:
        before = len(records)
        yield from scan_inputs([path], scope, records, skip_directory=skip_directory)
        if len(records) == before:
            records.append({"source": str(path), "status": "unreadable",
                            "reason": "No KUID asset folders or supported package files found"})


def dependency_keys(known, incoming):
    keys = known.union(incoming)
    # The original resolves unversioned (revision zero) references to an installed revision.
    return keys.union((user, content, 0) for user, content, _ in keys)


def has_bridge_road_alias(assets, installed):
    # mobile-1.ja config of -1:9100614 declares -1:100614:127 obsolete.
    # The typed original spline supplement binds the authored bridge child at that exact key.
    if (-1, 9100614, 127) not in installed:
        return False
    catalog = assets / "catalog" / "surveyor-splines98"
    path = catalog / "spline_assets.json"
    meshes = catalog / "meshes.bin"
    try:
        if (not (catalog / "manifest.json").is_file() or not path.is_file() or not meshes.is_file() or
                reparse(path) or reparse(meshes) or path.stat().st_size > 2 * MIB):
            return False
        road = json.loads(path.read_bytes())["-1:100614"]
        return road["class"] == "road" and any(mesh["file"] == "road_bridge.im" for mesh in road["meshes"])
    except SOURCE_ERRORS:
        return False


def stored_addon_rows(index):
    if index.get("schema") != SCHEMA or not isinstance(index.get("assets"), list):
        raise ValueError("Invalid or incompatible local add-on index")
    return index["assets"]


def stored_addon_keys(index, *, include_traincars=True):
    return {addon_key(record) for record in stored_addon_rows(index)
            if include_traincars or record.get("kind") != "traincar"}


def addon_key(record):
    return checked_key(record["user"], record["content"], record["version"])


def legacy_index_paths(state, user_data, *, include_legacy):
    old_root = legacy_root(state) if include_legacy else None
    paths = [user_data / "local" / "addons" / "index.json"]
    if old_root is not None:
        paths.append(old_root / "addons" / "index.json")
    return paths


def read_prepared_vehicle(directory):
    if directory.name.startswith(".") or not directory.is_dir() or reparse(directory):
        raise ValueError("Expected an exact prepared vehicle directory")
    manifest = directory / "vehicle.json"
    meshes = directory / "meshes.bin"
    if (not manifest.is_file() or not meshes.is_file() or reparse(manifest) or reparse(meshes) or
            not 0 < manifest.stat().st_size <= MIB or not 0 < meshes.stat().st_size <= 64 * MIB):
        raise ValueError("Prepared vehicle manifest or mesh extent is invalid")
    raw = manifest.read_bytes()
    row = json.loads(raw)
    schema = row["schema"]
    if schema not in ("trainzlab-local-vehicle-preparation/2", "trainzlab-local-vehicle-preparation/3",
                      "trainzlab-local-vehicle-preparation/4"):
        raise ValueError("Unknown prepared vehicle format")
    key = tuple(row["kuid"])
    if len(key) != 3 or any(type(word) is not int for word in key):
        raise ValueError("Invalid prepared vehicle KUID")
    checked_key(*key)
    if directory.name != "-".join(map(str, key)):
        raise ValueError("Prepared vehicle directory differs from its exact resource KUID")
    # The existing native /4 reader admits only the pinned Garratt manifest.
    if schema == "trainzlab-local-vehicle-preparation/4" and (
            key != (44700, 8442, 7) or hashlib.sha256(raw).hexdigest() !=
            "f56b651b55cf60c23501ca115f8b401b543f2394eeee3faf248ff5bf6f3204d3"):
        raise ValueError("The Garratt requires its exact local QuickDrive preparation")
    return key, row


def indexed_vehicle_directories(user_data, index):
    directories = {}
    for record in stored_addon_rows(index):
        if record.get("kind") != "traincar":
            continue
        key = addon_key(record)
        relative = "vehicles/.portable/" + "-".join(map(str, key))
        if record.get("folder") != relative or record.get("converted") != relative or record.get("dependencies") != []:
            raise ValueError(f"Invalid indexed traincar paths or dependencies for {label(key)}.")
        directories[key] = user_data / "local" / relative
    return directories


def prepared_vehicle_dependency_keys(user_data, index=None):
    store = user_data / "local" / "vehicles"
    if not store.is_dir() or reparse(store):
        return set()
    keys = set()
    for directory in store.iterdir():
        try:
            key, _ = read_prepared_vehicle(directory)
            keys.add(key)
        except SOURCE_ERRORS:
            continue
    portable = store / ".portable"
    if not portable.is_dir() or reparse(portable):
        return keys
    try:
        if index is None:
            index = json.loads((user_data / "assets-index.json").read_bytes())
        registered = indexed_vehicle_directories(user_data, index)
    except SOURCE_ERRORS:
        return keys
    for expected, directory in registered.items():
        try:
            resource, _ = read_prepared_vehicle(directory)
            if resource == expected:
                keys.add(resource)
        except SOURCE_ERRORS:
            continue
    return keys


def installed_kuid_families(builtin, indexes, prepared):
    families = {}

    def claim(key, traincar):
        families.setdefault(key[:2], set()).add((key, traincar))

    for key in builtin:
        claim(key, False)
    for index in indexes:
        for record in stored_addon_rows(index):
            claim(addon_key(record), record.get("kind") == "traincar")
    for key in prepared:
        claim(key, True)
    return families


def vehicle_store_names(local):
    store = local / "vehicles"
    if not store.is_dir() or reparse(store):
        return set()
    return {path.name for path in store.iterdir()}


def installed_family_conflict(key, traincar, families, vehicle_names):
    for owner, owner_is_car in sorted(families.get(key[:2], ())):
        if traincar and (key != owner or not owner_is_car):
            return f"The prepared traincar {label(key)} conflicts with installed KUID {label(owner)}."
        if not traincar and owner_is_car:
            return f"The prepared asset {label(key)} conflicts with installed traincar {label(owner)}."
    if traincar:
        prefix = f"{key[0]}-{key[1]}-"
        leaf = prefix + str(key[2])
        if any(name.startswith(prefix) and name != leaf for name in vehicle_names):
            return f"Another prepared revision owns traincar {key[0]}:{key[1]}."
    return None


def exclude_traincar_family_conflicts(vehicles, ordinary):
    groups = {}
    for source, record in vehicles:
        groups.setdefault(source.key[:2], []).append((source.key, True, record))
    for key, options in ordinary.items():
        if key[:2] in groups:
            groups[key[:2]].extend((key, False, record) for _, _, record in options)
    conflicted = {family for family, group in groups.items() if len({(key, car) for key, car, _ in group}) > 1}
    for family in conflicted:
        for _, _, record in groups[family]:
            record.update(status="family-conflict", reason=f"Several source rows claim the traincar family {family[0]}:{family[1]}.")
    kept_vehicles = [(source, record) for source, record in vehicles if source.key[:2] not in conflicted]
    kept_ordinary = {key: options for key, options in ordinary.items() if key[:2] not in conflicted}
    return kept_vehicles, kept_ordinary


def prepare_imported_traincars(candidates, sources, reports, assets, local, temporary):
    """Convert traincars with their supplied dependencies, sharing one source lookup per batch."""
    if not candidates:
        return set()
    from collections import ChainMap
    from check_vehicle_import98 import SuppliedVehicleSources
    from pack_prepared_traincar98 import describe_vehicle
    from prepare_powered_vehicle98 import prepare

    locator = SuppliedVehicleSources(sources)
    vehicles = local / "vehicles"
    vehicles.mkdir(exist_ok=True)
    installed = set()
    for source, record in candidates:
        key = source.key
        leaf = "-".join(map(str, key))
        target = vehicles / leaf
        if key in installed:
            record.update(status="duplicate", reason="This traincar was already prepared in the import")
            continue
        try:
            lookup = sources if sources[key] is source else ChainMap({key: source}, sources)
            with tempfile.TemporaryDirectory(dir=temporary) as scratch:
                stage = Path(scratch) / leaf
                manifest = prepare([], key, stage, allow_passive=True, assets=assets, source_records=lookup,
                                   source_locator=locator if lookup is sources else None)
                describe_vehicle(stage)
                used_keys = {tuple(owner["kuid"]) for owner in manifest["sources"].values()} - {key}
                provider_reports = [reports[id(lookup[item])] for item in sorted(used_keys) if item in lookup]
                if target.exists():
                    if reparse(target) or not same_tree(stage, target):
                        raise ValueError("A different prepared vehicle already owns the destination")
                    record.update(status="duplicate", reason="This prepared traincar is already present")
                else:
                    stage.rename(target)
                    record.update(status="installed", converted="vehicles/" + leaf)
                installed.add(key)
                for provider in provider_reports:
                    used_by = provider.setdefault("includedInVehicles", [])
                    if record["kuid"] not in used_by:
                        used_by.append(record["kuid"])
                    if provider.get("status") == "unsupported":
                        provider.pop("reason", None)
                        provider["status"] = "included-with-vehicle"
        except SOURCE_ERRORS as error:
            record.update(status="conversion-failed", reason=str(error) or type(error).__name__)
    return installed


def add_sources(paths, state, assets, *, include_legacy=True, dependency_state=None, fixed_track_proofs=None):
    fixed_track_proofs = fixed_track_proofs or {}
    builtin = installed_keys(assets)
    aliases = {(-1, 100614, 127)} if has_bridge_road_alias(assets, builtin) else set()
    user_data = data_root(state)
    provided = set()
    if dependency_state is not None:
        reference_data = data_root(dependency_state)
        provided.update(prepared_vehicle_dependency_keys(reference_data))
        for path in [reference_data / "assets-index.json",
                     *legacy_index_paths(dependency_state, reference_data, include_legacy=True)]:
            if path.is_file():
                provided.update(stored_addon_keys(json.loads(path.read_bytes()), include_traincars=False))
    addons = user_data / "local"
    addons.mkdir(parents=True, exist_ok=True)
    result = []
    with lock_store(addons), ExitStack() as scope:
        index_path = user_data / "assets-index.json"
        previous = index_path.read_bytes() if index_path.is_file() else None
        index = json.loads(previous) if previous else {"schema": SCHEMA, "assets": []}
        indexes = [index]
        for legacy_path in legacy_index_paths(state, user_data, include_legacy=include_legacy):
            if legacy_path.is_file():
                indexes.append(json.loads(legacy_path.read_bytes()))
        known = set(builtin)
        known_dependencies = set(builtin)
        for document in indexes:
            known.update(stored_addon_keys(document))
            known_dependencies.update(stored_addon_keys(document, include_traincars=False))
        prepared = prepared_vehicle_dependency_keys(user_data, index)
        provided.update(prepared)
        families = installed_kuid_families(builtin, indexes, prepared)
        vehicle_names = vehicle_store_names(addons)
        batch = {}
        sources = {}
        reports = {}
        vehicles = []
        for source in selected_sources(paths, scope, result, skip_directory=Path(os.path.abspath(user_data))):
            sources.setdefault(source.key, source)
            record = {"source": source.origin, "kuid": label(source.key)}
            reports[id(source)] = record
            result.append(record)
            try:
                record.update(name=source.name, kind=conversion_kind(source))
                fixed_track = fixed_track_proofs.get(source.key) if source.kind == "fixedtrack" else None
                if fixed_track is not None:
                    record["kind"] = "fixedtrack"
                traincar = (source.kind == "traincar" and source.config_member and
                            source.config_member.casefold().endswith("config.chump") and not rights_restricted(source.config))
                blocked = None if traincar or fixed_track is not None else unsupported(source)
                conflict = (installed_family_conflict(source.key, bool(traincar), families, vehicle_names)
                            if not blocked else None)
                if conflict:
                    record.update(status="family-conflict", reason=conflict)
                elif source.key in known:
                    record.update(status="duplicate", reason="This KUID is already present")
                elif traincar:
                    vehicles.append((source, record))
                elif blocked:
                    record.update(status="unsupported", reason=blocked)
                else:
                    deps = dict(source.dependencies())
                    if fixed_track is not None:
                        carried = fixed_track.carried(source)
                        carried_families = {key[:2] for key in carried}
                        deps["fixed-track-exact"] = set(carried)
                        deps["kuid-table"] = list(dict.fromkeys(
                            [key for key in deps["kuid-table"] if key[:2] not in carried_families] + carried))
                    record.update(dependencies=[label(key) for key in deps["kuid-table"]])
                    batch.setdefault(source.key, []).append((source, deps, record))
            except SOURCE_ERRORS as error:
                record.update(status="unreadable", reason=str(error) or type(error).__name__)

        vehicles, batch = exclude_traincar_family_conflicts(vehicles, batch)

        def exclude_missing(candidates):
            while True:
                changed = False
                available = dependency_keys(known_dependencies | provided, candidates) | aliases
                exact = known_dependencies | provided | candidates.keys()
                for key, options in list(candidates.items()):
                    viable = []
                    for option in options:
                        _, deps, record = option
                        if (any(dep not in available for dep in deps["kuid-table"]) or
                                any(dep not in exact for dep in deps.get("fixed-track-exact", ()))):
                            record["status"] = "missing-dependencies"
                            changed = True
                        else:
                            viable.append(option)
                    if viable:
                        candidates[key] = viable
                    else:
                        del candidates[key]
                if not changed:
                    return candidates

        temporary = Path(scope.enter_context(tempfile.TemporaryDirectory(dir=user_data, prefix="import-")))
        provided.update(prepare_imported_traincars(vehicles, sources, reports, assets, addons, temporary))
        selected = exclude_missing(batch.copy())
        converted = {}
        texture_dir = addons / "textures"
        texture_dir.mkdir(exist_ok=True)
        pending_textures = temporary / "textures"
        pending_textures.mkdir()
        valid = {}
        for key, options in sorted(selected.items()):
            for ordinal, option in enumerate(options):
                source, _, record = option
                folder = "-".join(map(str, key))
                option_path = temporary / f"{folder}-{ordinal}"
                option_path.mkdir()
                original = option_path / "original"
                output = option_path / folder
                try:
                    source.extract(original)
                    fixed_track = fixed_track_proofs.get(key) if source.kind == "fixedtrack" else None
                    if fixed_track is not None:
                        from classic_fixed_track_placement98 import convert_fixed_track
                        images, data = convert_fixed_track(source, original, output, fixed_track)
                    else:
                        images, data = convert(source, original, output)
                    if "alias" in data.get("spline", {}).get("bridge", {}):
                        classic_bridge_alias_roles(assets, source.config, config_key(source.config["alias"]))
                    check_install_tree(original, addons / source_folder(key))
                    check_install_tree(output, addons / "converted" / output.name)
                    for texture, png in images.items():
                        dest = texture_dir / texture
                        scratch = pending_textures / texture
                        if dest.exists():
                            if dest.read_bytes() != png:
                                raise ValueError(f"Existing converted texture does not match its hash: {texture}")
                        elif not scratch.exists():
                            scratch.write_bytes(png)
                    converted[id(option)] = (original, output, data, tuple(images))
                    valid.setdefault(key, []).append(option)
                except SOURCE_ERRORS as error:
                    record.update(status="conversion-failed", reason=str(error) or type(error).__name__)

        selected = exclude_missing(valid)
        available = dependency_keys(known_dependencies | provided, selected) | aliases
        exact = known_dependencies | provided | selected.keys()
        for options in batch.values():
            for _, deps, record in options:
                if record.get("status") == "missing-dependencies":
                    required = deps.get("fixed-track-exact", ())
                    record["missing"] = [label(dep) for dep in deps["kuid-table"]
                                         if dep not in (exact if dep in required else available)]
        for key in sorted(selected):
            first, *duplicates = selected[key]
            for _, _, record in duplicates:
                record.update(status="duplicate", reason="This KUID is already present in the import")
            original, output, data, seen_textures = converted[id(first)]
            source, deps, record = first
            for texture in seen_textures:
                scratch = pending_textures / texture
                if scratch.exists():
                    scratch.replace(texture_dir / texture)
            target = source_folder(key)
            install_tree(original, addons / target)
            install_tree(output, addons / "converted" / output.name)
            user, content, version = key
            index["assets"].append({"user": user, "content": content, "version": version,
                                    "name": source.name, "kind": record["kind"], "source": source.origin,
                                    "folder": target.as_posix(), "converted": f"converted/{output.name}",
                                    "dependencies": [label(dep) for dep in deps["kuid-table"]]})
            record.update(status="installed", original=target.as_posix(), converted=f"converted/{output.name}",
                          missingOptional=[label(dep) for dep in deps["optional-kuid-table"]
                                           if dep not in available])
            if "dimensions" in data:
                record["dimensions"] = data["dimensions"]
        if selected:
            if previous is not None:
                backup = temporary / "assets-index.bku"
                backup.write_bytes(previous)
                backup.replace(user_data / "assets-index.bku")
            scratch_index = temporary / "index.json"
            write_json(scratch_index, index)
            scratch_index.replace(index_path)
    return result


def check_package_target(target, directory):
    if target.exists() or target.is_symlink() or not directory and target.suffix.casefold() != ".tlkuid":
        raise ValueError("Choose a new prepared folder destination" if directory else "Choose a new .tlkuid destination")


def publish_package(local, records, scratch, target, directory, *, expected_members=None):
    if len(records) > 256:
        raise ValueError("Prepared package exceeds 256 KUIDs")
    families = {}
    keys = set()
    for record in records:
        key = addon_key(record)
        family = key[:2]
        traincar = record["kind"] == "traincar"
        if family in families and (traincar or families[family]):
            raise ValueError(f"Several package rows claim the traincar family {family[0]}:{family[1]}.")
        if key in keys:
            raise ValueError(f"Several package rows claim KUID {label(key)}.")
        families[family] = traincar
        keys.add(key)
    if any(len(record["dependencies"]) > 4096 for record in records):
        raise ValueError("A prepared KUID exceeds 4096 required dependencies")
    texture_roots = ["textures/"]
    for record in records:
        if record["kind"] == "traincar":
            texture_roots.extend(record["folder"] + suffix for suffix in ("/textures/", "/cab-sidecar/textures/"))
    texture_roots = tuple(texture_roots)
    members = {}
    total = 0
    decoded = 0
    archive = scratch / "archive.zip"
    with (nullcontext() if directory else ZipFile(archive, "w", compression=ZIP_DEFLATED)) as output:
        for path in sorted(local.rglob("*")):
            if not path.is_file() or path.name == "import.lock" and path.parent == local:
                continue
            name = path.relative_to(local).as_posix()
            safe_member(name)
            size = path.stat().st_size
            total += size
            if (size > 64 * MIB or total > 256 * MIB or len(members) >= 8192 or
                    len(name) > 450 or any(len(part) > 255 for part in name.split("/"))):
                raise ValueError("Prepared package exceeds its member or unpacked size limit")
            raw = path.read_bytes()
            digest = hashlib.sha256(raw).hexdigest()
            if name.startswith(texture_roots):
                if path.name != digest + ".png" or raw[:8] != b"\x89PNG\r\n\x1a\n" or raw[12:16] != b"IHDR":
                    raise ValueError(f"Prepared texture differs from its content-addressed PNG: {name}")
                width, height = struct.unpack_from(">II", raw, 16)
                decoded += width * height * 4
                if not (1 <= width <= 4096 and 1 <= height <= 4096) or decoded > 128 * MIB:
                    raise ValueError("Prepared package exceeds its decoded texture size limit")
            members[name] = {"size": len(raw), "sha256": digest}
            if output is not None:
                output.writestr(ZipInfo(name), raw, compress_type=ZIP_DEFLATED)
        if expected_members is not None and members != expected_members:
            raise ValueError("A prepared traincar member changed during packaging")
        descriptor = json.dumps({"schema": "trainzlab-prepared-kuid/1", "assets": records, "members": members},
                                ensure_ascii=True, separators=(",", ":")).encode()
        if len(descriptor) > 4 * MIB:
            raise ValueError("Prepared package manifest exceeds its size limit")
        if output is not None:
            output.writestr(ZipInfo("package.json"), descriptor, compress_type=ZIP_DEFLATED)
    if target.exists() or target.is_symlink():
        raise ValueError("The prepared package destination already exists")
    if directory:
        (local / "import.lock").unlink(missing_ok=True)
        (local / "package.json").write_bytes(descriptor)
        local.rename(target)
    else:
        if archive.stat().st_size > 256 * MIB:
            raise ValueError("Prepared package exceeds its archive size limit")
        archive.rename(target)


def package_sources(paths, assets, target, *, directory=False, dependency_state=None, fixed_track_proofs=None):
    check_package_target(target, directory)
    with tempfile.TemporaryDirectory(dir=target.parent, prefix=".prepare-kuid-") as scratch:
        work = Path(scratch)
        rows = add_sources(paths, work, assets, include_legacy=False, dependency_state=dependency_state,
                           fixed_track_proofs=fixed_track_proofs)
        userdata = data_root(work)
        index = userdata / "assets-index.json"
        records = json.loads(index.read_bytes())["assets"] if index.is_file() else []
        for row in rows:
            if row.get("status") == "installed" and row.get("kind") == "traincar":
                from pack_prepared_traincar98 import describe_vehicle
                descriptor, _ = describe_vehicle(userdata / "local" / row["converted"])
                records.extend(descriptor["assets"])
        if not records:
            return rows
        for record in records:
            record.pop("source", None)  # The portable package does not need the converter's local path.
        publish_package(userdata / "local", records, work, target, directory)
        for row in rows:
            if row["status"] == "installed":
                row["status"] = "prepared"
    return rows


def publish_traincar_package(descriptor, local, work, target, directory):
    record, = descriptor["assets"]
    publish_package(local, [record], work, target, directory, expected_members=descriptor["members"])
    key = (record["user"], record["content"], record["version"])
    return {"kuid": label(key), "name": record["name"], "kind": record["kind"], "status": "prepared", "package": str(target)}


def file_sha256(path):
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(MIB), b""):
            digest.update(block)
    return digest.hexdigest()


def package_powered_sources(paths, key, target, red_archive=None, *, directory=False, allow_passive=False, assets=None):
    from pack_prepared_traincar98 import describe_vehicle
    from prepare_powered_vehicle98 import install

    check_package_target(target, directory)
    with tempfile.TemporaryDirectory(dir=target.parent, prefix=".prepare-kuid-") as scratch:
        work = Path(scratch)
        _, path = install(paths, key, work, red_archive, allow_passive=allow_passive, assets=assets)
        descriptor, _ = describe_vehicle(path)
        return publish_traincar_package(descriptor, data_root(work) / "local", work, target, directory)


def package_prepared_traincar(source, target, *, directory=False):
    from pack_prepared_traincar98 import describe_vehicle

    check_package_target(target, directory)
    key, row = read_prepared_vehicle(source)
    if file_sha256(source / "meshes.bin") != row["meshesSha256"]:
        raise ValueError("Prepared traincar mesh bank differs from its manifest")
    original = source / "original" / "body" / "config.chump"
    if reparse(original) or not 0 < original.stat().st_size <= MIB:
        raise ValueError("Prepared traincar requires its original binary config")
    raw = original.read_bytes()
    body = row["sources"]["body"]["members"]["config.chump"]
    if len(raw) != body["bytes"] or hashlib.sha256(raw).hexdigest() != body["sha256"]:
        raise ValueError("Prepared traincar original config differs from its manifest digest")
    config = read_config("config.chump", raw)
    # The exact licensed Garratt preparation is already approved for private local use.
    if row["schema"] != "trainzlab-local-vehicle-preparation/4" and rights_restricted(config):
        raise ValueError("Payware or rights-restricted metadata")
    if str(scalar(config, "kind")) != "traincar" or config_key(config["kuid"]) != key:
        raise ValueError("Prepared traincar original config differs from its manifest KUID")
    if row["schema"] == "trainzlab-local-vehicle-preparation/2":
        if "donor" in row:
            donor = source / "donor.trc"
            if not donor.is_file() or reparse(donor) or not 0 < donor.stat().st_size <= 8 * MIB:
                raise ValueError("Prepared traincar requires its native donor bank")
            if file_sha256(donor) != row["donor"]["bankSha256"]:
                raise ValueError("Prepared traincar donor differs from its manifest")
        elif row.get("nativePlacement") != "queue-free/1":
            raise ValueError("Prepared traincar requires its native donor or supported fresh placement")

    descriptor, files = describe_vehicle(source)
    with tempfile.TemporaryDirectory(dir=target.parent, prefix=".prepare-kuid-") as scratch:
        work = Path(scratch)
        local = work / "local"
        vehicles = local / "vehicles"
        vehicles.mkdir(parents=True)
        staged = vehicles / source.name
        put_members(staged, ((item.relative_to(source).as_posix(), item.read_bytes) for item in files.values()))
        return publish_traincar_package(descriptor, local, work, target, directory)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--state-dir", type=Path,
                        help="Game state directory. With package export, read installed dependencies from this state.")
    parser.add_argument("--assets", type=Path, default=LAB / "assets",
                        help="Installed game asset root used to check KUID conflicts and dependencies")
    portable = parser.add_mutually_exclusive_group()
    portable.add_argument("--package", type=Path,
                          help="Prepare a new .tlkuid archive, or a .zip for a paired Classic route")
    portable.add_argument("--package-folder", type=Path,
                          help="Prepare a new folder for transfer, with package.json or scene.json at its root")
    vehicle = parser.add_mutually_exclusive_group()
    vehicle.add_argument("--powered-vehicle", help="Prepare a supported powered traincar's exact user:content:revision")
    vehicle.add_argument("--vehicle", help="Prepare a supported locomotive or unpowered traincar by exact user:content:revision")
    vehicle.add_argument("--prepared-traincar", action="store_true", help="Package one existing native prepared traincar directory")
    parser.add_argument("--red-corona-archive", type=Path, help="Local original ts12h.ja for the legacy red corona")
    parser.add_argument("--route-environment", type=Path,
                        help="Use an explicit Classic route environment JSON and map ID instead of the native source")
    parser.add_argument("--route-track-materials", type=Path, help="Installed renderer material assignments for that Classic route")
    parser.add_argument("--vehicle-package", type=Path, action="append", default=[], metavar="FILE.tlkuid",
                        help="Exact prepared traincar package for a Classic route's authored profile; repeat as needed")
    parser.add_argument("--spline-package", type=Path, action="append", default=[], metavar="FILE.tlkuid",
                        help="Exact prepared ordinary spline package for a Classic route or profile; repeat as needed")
    parser.add_argument("--rule-provider", type=Path, action="append", default=[], metavar="MANIFEST.json",
                        help="Check local compiled sources for Classic authored rules during preparation; repeat as needed")
    parser.add_argument("--fixed-track-placement-proof", type=Path, action="append", default=[], metavar="RECEIPT.json",
                        help="Use completed original Add and Save replay for a standalone fixed-track source; repeat as needed")
    parser.add_argument("sources", nargs="+", type=Path, help="Local folders, .cdp/.cdp2 files or .ja archives")
    args = parser.parse_args()
    destination = args.package or args.package_folder
    if args.prepared_traincar and (destination is None or len(args.sources) != 1):
        parser.error("--prepared-traincar requires one vehicle directory and --package or --package-folder")
    selected_vehicle = args.vehicle or args.powered_vehicle
    route_requested = args.route_environment is not None or args.route_track_materials is not None
    if args.vehicle_package and not route_requested:
        parser.error("--vehicle-package requires a Classic route import")
    if args.spline_package and not route_requested:
        parser.error("--spline-package requires a Classic route import")
    if args.rule_provider and not route_requested:
        parser.error("--rule-provider requires a Classic route import")
    if args.fixed_track_placement_proof and (route_requested or selected_vehicle or args.prepared_traincar):
        parser.error("--fixed-track-placement-proof requires ordinary standalone asset import")
    if route_requested:
        if args.route_track_materials is None:
            parser.error("Classic route import requires --route-track-materials")
        if selected_vehicle or args.prepared_traincar:
            parser.error("Classic route import accepts a map and profile pair")
        if args.package and args.package.suffix.casefold() != ".zip":
            parser.error("Classic routes require a .zip destination with --package")
    if args.red_corona_archive and not selected_vehicle:
        parser.error("--red-corona-archive requires a selected vehicle")
    if not args.prepared_traincar:
        try:
            import numpy
            from PIL import Image
        except ImportError as error:
            parser.exit(2, f"Local import needs the existing converter dependencies numpy and Pillow. {error}\n")
    try:
        paths = [path.absolute() for path in args.sources]
        assets = args.assets.resolve()
        state = (args.state_dir or Path(os.environ.get("LOCALAPPDATA", Path.home())) / "TrainzLab").resolve()
        if route_requested:
            from import_classic_route_pair98 import import_pair
            rows = [import_pair(paths, state, assets, args.route_environment, args.route_track_materials,
                                destination.absolute() if destination else None, archive=args.package is not None,
                                vehicle_package=args.vehicle_package, spline_package=args.spline_package,
                                rule_provider=args.rule_provider)]
        elif args.prepared_traincar:
            rows = [package_prepared_traincar(paths[0], destination.absolute(), directory=args.package_folder is not None)]
        elif selected_vehicle:
            key = checked_key(*map(int, selected_vehicle.split(":")))
            if destination:
                rows = [package_powered_sources(paths, key, destination.absolute(), args.red_corona_archive,
                                                directory=args.package_folder is not None,
                                                allow_passive=args.vehicle is not None, assets=assets)]
            else:
                from prepare_powered_vehicle98 import install
                row, path = install(paths, key, state, args.red_corona_archive,
                                    allow_passive=args.vehicle is not None, assets=assets)
                rows = [{"kuid": label(key), "name": row["name"], "kind": "traincar",
                         "status": "installed", "manifest": str(path / "vehicle.json")}]
        else:
            fixed_track_proofs = None
            if args.fixed_track_placement_proof:
                from classic_fixed_track_placement98 import load_fixed_track_proofs
                fixed_track_proofs = load_fixed_track_proofs(args.fixed_track_placement_proof)
            rows = (package_sources(paths, assets, destination.absolute(), directory=args.package_folder is not None,
                                    dependency_state=state if args.state_dir else None, fixed_track_proofs=fixed_track_proofs)
                    if destination else add_sources(paths, state, assets, fixed_track_proofs=fixed_track_proofs))
    except SOURCE_ERRORS as error:
        parser.exit(2, f"Local import failed: {error}\n")
    print(json.dumps({"assets": rows}, indent=2, ensure_ascii=True))


if __name__ == "__main__":
    main()
