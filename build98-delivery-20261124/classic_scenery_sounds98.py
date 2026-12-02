"""Build route-local scenery SoundScripts from Classic actors and original assets."""

from contextlib import ExitStack, contextmanager
from dataclasses import dataclass
from functools import partial
from hashlib import sha256
import json
import math
from mmap import ACCESS_READ, mmap
import os
from pathlib import Path, PurePosixPath
import struct

from import_local_kuid98 import (JaArchive, cdp_key, checked_key, config_key, folder_key, is_tzarc_name, label,
                                read_config, reparse, safe_member, scan_folder)
from cdp_compression import decode_bitstream
from native_attachments import records
from normalize_local_route_obs98 import HEADER9, TRAILER9, packed_kuid
from read_legacy_route_obs98 import HEADER as HEADER8, read_legacy_obs
from source_semantics62 import _base


SCHEMA = "original-placed-sound-scripts/1"
FORMATS = {".wav", ".ogg", ".mp3"}
NULL_RESOURCE = "-1:4294967295:127"


@dataclass(frozen=True)
class SoundProvider:
    """One selected physical asset. Member callbacks return verified original bytes."""

    source_kuid: str
    config: bytes
    config_source: dict
    members: dict  # asset-relative original file name -> (read_bytes callback, provenance)


def f32(value):
    return struct.unpack("<f", struct.pack("<f", value))[0]


def sample_names(sounds, build):
    """Follow ANG1GS MOSoundScript's key/value choice at 0x1e3a70."""
    if not isinstance(sounds, dict):
        raise ValueError("Original SoundScript sample list must be a container")
    by_key = int(f32(f32(build) * 100.0)) < 250
    result = []
    for key, value in sounds.items():
        chosen = key if by_key or value is None or value == "" else value
        if not isinstance(chosen, str) or not chosen:
            raise ValueError("Original SoundScript sample selector must be a filename")
        result.append(safe_member(chosen).as_posix().lower())
    return result


def parse_provider(wire, provider):
    requested = tuple(map(int, wire.split(":")))
    selected = tuple(map(int, provider.source_kuid.split(":")))
    builtin = requested[0] < 0 and requested[2] == 127 and selected[2] == 0
    if selected[:2] != requested[:2] or (selected[2] < requested[2] and not builtin):
        raise ValueError(f"Selected SoundScript provider has a different source KUID: {wire}")
    raw = provider.config
    proof = provider.config_source
    if sha256(raw).hexdigest() != proof["sha256"] or len(raw) != proof.get("bytes", len(raw)):
        raise ValueError(f"SoundScript config bytes differ from their provenance: {wire}")
    cfg = read_config("config.chump" if raw.startswith(b"ACS$") else "config.txt", raw)
    identity = cfg.get("kuid")
    if identity != [selected[1]] and config_key(identity) != selected:
        raise ValueError(f"SoundScript config has a different physical KUID: {wire}")
    return cfg


def source_proof(path, entry, raw):
    return dict(archive=str(path), entry=entry, sha256=sha256(raw).hexdigest(), bytes=len(raw))


def read_ja_member(archive, entry):
    raw, complete, _ = archive.get_data(entry)
    if not complete or archive.check(entry, raw) is not True:
        raise ValueError(f"Original SoundScript JA CRC mismatch: {entry['name']}")
    return raw


def ja_providers(path, scope, wanted):
    archive = scope.enter_context(JaArchive(path))
    folders = {}
    for entry in archive.records:
        parts = entry["name"].replace("\\", "/").split("/")
        for i, part in enumerate(parts[:-1]):
            key = folder_key(part)
            if key not in wanted:
                continue
            folder = "/".join(parts[:i + 1])
            name = "/".join(parts[i + 1:])
            table = folders.setdefault((key, folder), {})
            folded = name.lower()
            if folded in table:
                raise ValueError(f"Ambiguous SoundScript JA member: {entry['name']}")
            table[folded] = entry
            break
    for (key, _), entries in folders.items():
        config = entries.get("config.chump", entries.get("config.txt"))
        if config is None:
            continue
        raw = read_ja_member(archive, config)
        proof = dict(source_proof(path, config["name"], raw), crc=config["chk"], crcVerified=True)
        members = {name: (partial(read_ja_member, archive, entry),
                          dict(archive=str(path), entry=entry["name"], crc=entry["chk"], crcVerified=True))
                   for name, entry in entries.items() if PurePosixPath(name).suffix.lower() in FORMATS}
        yield key, SoundProvider(label(key), raw, proof, members)


def cdp_ranges(data, start, stop):
    """The shared CDP CHUMP framing with payload ranges instead of copied bytes."""
    while start < stop:
        if start + 6 > stop:
            raise ValueError("Truncated SoundScript CDP tag")
        length, size = struct.unpack_from("<IB", data, start)
        end = start + 4 + length
        payload = start + 6 + size
        if not size or payload > end or end > stop or data[payload - 2] != 0:
            raise ValueError("Invalid SoundScript CDP tag range")
        name = data[start + 5:payload - 2].decode("utf-8")
        yield name, data[payload - 1], payload, end, start
        start = end


def read_cdp_member(data, start, end, compression):
    if end - start < 4:
        raise ValueError("Missing SoundScript CDP member size")
    expected, = struct.unpack_from("<I", data, start)
    if expected > 256 * 1024 * 1024:
        raise ValueError("SoundScript CDP member exceeds the original importer size budget")
    if not compression:
        raw = data[start:end]
    else:
        if start + 4 == end:
            raise ValueError("Missing compressed SoundScript CDP member")
        header = data[start + 4]
        level = header & 15
        if level == 0:
            raw = data[start + 5:min(end, start + 5 + expected)]
        else:
            from cdpunpack import lzss

            distance, symbols, extra = lzss.mode_params((header >> 4) & 3)
            stream = data[start + 5:end]
            if level < 7:
                raw = decode_bitstream(stream, expected, distance, extra)
            else:
                from cdpunpack import huffman

                class StrictBits(huffman.BitReader):
                    def read_bit(self):
                        if self.position >= self.num_bits:
                            raise ValueError("Truncated SoundScript CDP bitstream")
                        return super().read_bit()

                    def read_bits(self, n):
                        if self.position + n > self.num_bits:
                            raise ValueError("Truncated SoundScript CDP bitstream")
                        return super().read_bits(n)

                original = lzss.BitReader
                try:
                    lzss.BitReader = StrictBits
                    raw = lzss.decompress_huffman(stream, expected, distance, symbols, extra)
                finally:
                    lzss.BitReader = original
    if len(raw) != expected:
        raise ValueError("SoundScript CDP member size differs from original header")
    return raw


def cdp_sound_members(data, start, end, compression, path, owner, directory=""):
    for name, kind, first, last, _ in cdp_ranges(data, start, end):
        relative = safe_member(directory + name).as_posix()
        if is_tzarc_name(relative):
            raise ValueError(f"Unsupported archive inside SoundScript CDP: {relative}")
        if kind == 0:
            yield from cdp_sound_members(data, first, last, compression, path, owner, relative + "/")
        elif kind != 4:
            raise ValueError(f"Unsupported SoundScript CDP file node: {relative}")
        elif PurePosixPath(relative).suffix.lower() in FORMATS:
            yield relative, (partial(read_cdp_member, data, first, last, compression),
                             dict(archive=str(path), entry=f"{owner}/{relative}"))


def cdp_providers(path, scope, wanted):
    file = scope.enter_context(path.open("rb"))
    data = scope.enter_context(mmap(file.fileno(), 0, access=ACCESS_READ))
    if len(data) < 16 or data[:4] != b"ACS$" or struct.unpack_from("<I", data, 12)[0] != len(data) - 16:
        raise ValueError(f"Invalid SoundScript CDP header: {path}")
    containers = [row for row in cdp_ranges(data, 16, len(data)) if row[:2] == ("assets", 0)]
    if len(containers) != 1:
        raise ValueError(f"Expected one SoundScript CDP assets container: {path}")
    for name, kind, start, end, _ in cdp_ranges(data, *containers[0][2:4]):
        key = checked_key(*cdp_key(name))
        if key not in wanted:
            continue
        if kind != 0:
            raise ValueError(f"SoundScript CDP asset is not a container: {name}")
        nodes = list(cdp_ranges(data, start, end))
        body = b"".join(data[first:last] for tag, _, _, last, first in nodes if tag not in ("files", "compression", "dsid"))
        raw = b"ACS$" + struct.pack("<III", 1, 0, len(body)) + body
        proof = source_proof(path, f"{name}/config.chump", raw)
        files = [node for node in nodes if node[0] == "files"]
        compression = [data[node[2]:node[3]].rstrip(b"\0") for node in nodes if node[0] == "compression"]
        if len(files) > 1 or compression not in ([], [b"LZSS"]):
            raise ValueError(f"Unsupported SoundScript CDP file containers: {name}")
        members = {}
        if files:
            for relative, member in cdp_sound_members(data, *files[0][2:4], bool(compression), path, name):
                if relative.lower() in members:
                    raise ValueError(f"Ambiguous SoundScript CDP sample: {name}/{relative}")
                members[relative.lower()] = member
        yield key, SoundProvider(label(key), raw, proof, members)


def loose_provider(path):
    source = scan_folder(path)
    raw = source.config_bytes
    proof = source_proof(path, source.config_member, raw)
    members = {}
    for root, directories, names in os.walk(path):
        root = Path(root)
        directories[:] = [leaf for leaf in directories if not reparse(root / leaf)]
        for name in names:
            leaf = root / name
            if leaf.suffix.lower() in FORMATS and not reparse(leaf):
                relative = leaf.relative_to(path).as_posix()
                members[relative] = (leaf.read_bytes, dict(archive=str(path), entry=relative))
    return source.key, SoundProvider(label(source.key), raw, proof, members)


def source_paths(paths):
    for path in map(Path, paths):
        if not path.exists() or is_tzarc_name(path.name) or reparse(path):
            continue
        if path.is_dir() and folder_key(path.name) is None:
            entries = sorted(path.iterdir(), key=lambda leaf: leaf.name.casefold())
            if not any(leaf.name.lower() in ("config.chump", "config.txt") for leaf in entries):
                yield from source_paths(leaf for leaf in entries if leaf.is_dir() or leaf.suffix.lower() in (".ja", ".cdp", ".cdp2"))
                continue
        yield path


@contextmanager
def load_sound_providers(paths, obs, scenery, *, provider_choices=None):
    """Load exact configured KUIDs in path order and keep selected samples lazy."""
    by_offset = {row[0]: row[3] for row in actor_bodies(obs)}
    wires = {by_offset[row["recordOffset"]] for row in json.loads(scenery)["records"] if row["placementIndices"]
             and row.get("bank") != "session" and row.get("native_source_member") != "session/profile.obs"}
    wires.discard(NULL_RESOURCE)
    selected = {wire: checked_key(*map(int, (provider_choices or {}).get(wire, wire).split(":"))) for wire in wires}
    wanted = set(selected.values())
    found = {}
    with ExitStack() as scope:
        for path in source_paths(paths):
            if not wanted:
                break
            if path.is_dir():
                key = folder_key(path.name)
                rows = () if key is not None and key not in wanted else (loose_provider(path),)
            elif path.suffix.lower() == ".ja":
                rows = ja_providers(path, scope, wanted)
            elif path.suffix.lower() in (".cdp", ".cdp2"):
                rows = cdp_providers(path, scope, wanted)
            else:
                raise ValueError(f"Unsupported original SoundScript source: {path}")
            local = {}
            for key, provider in rows:
                if key in local:
                    raise ValueError(f"Ambiguous SoundScript provider {label(key)} in {path}")
                if key in wanted:
                    local[key] = provider
            found.update(local)
            wanted.difference_update(local)
        yield {wire: found[key] for wire, key in sorted(selected.items()) if key in found}


def sound_definition(wire, cfg, provider, samples):
    block = cfg["soundscript"]
    if not isinstance(block, dict):
        raise ValueError(f"Invalid original SoundScript container: {wire}")
    build = cfg.get("trainz-build", 0)
    if isinstance(build, list):
        build = build[0] if build else 0
    if type(build) not in (int, float) or not math.isfinite(build) or not 0 <= build <= 100:
        raise ValueError(f"Invalid SoundScript trainz-build: {wire}")
    groups, files, missing = {}, {}, []
    for name, tags in block.items():
        if not isinstance(tags, dict):
            raise ValueError(f"Invalid original SoundScript group: {wire}/{name}")
        if tags.get("attachment"):
            raise ValueError(f"SoundScript requires an original mesh attachment frame: {wire}/{name}")
        groups[name] = dict(samples=sample_names(tags.get("sound", {}), build), parameters=tags)
    for member, (read, source) in provider.members.items():
        relative = safe_member(member).as_posix().lower()
        suffix = PurePosixPath(relative).suffix
        if suffix not in FORMATS:
            continue
        if relative in files:
            raise ValueError(f"Ambiguous original SoundScript member: {wire}/{relative}")
        raw = read()
        digest = sha256(raw).hexdigest()
        if digest != source.get("sha256", digest) or len(raw) != source.get("bytes", len(raw)):
            raise ValueError(f"SoundScript sample bytes differ from their provenance: {wire}/{relative}")
        filename = digest + suffix
        if samples.setdefault(filename, raw) != raw:
            raise ValueError(f"SoundScript content address collision: {filename}")
        files[relative] = dict(file=filename, source=dict(source, sha256=digest), bytes=len(raw))
    for group, row in groups.items():
        missing.extend(dict(group=group, sample=name) for name in row["samples"] if name not in files)
    return dict(name=cfg.get("username", cfg.get("name", "")), kind=cfg.get("kind", ""),
                trainzBuild=build, soundscript=block, groups=groups, missingSamples=missing,
                configSource=provider.config_source, files=files)


def actor_bodies(obs):
    if obs.startswith(HEADER8):
        offset = len(HEADER8) + 4
        for actor in read_legacy_obs(obs):
            yield offset, actor.id, actor.tag, packed_kuid(actor.content, actor.packed_user), actor.body, actor.base_offset
            offset += 20 + len(actor.body)
        return
    if not obs.startswith(HEADER9) or not obs.endswith(TRAILER9):
        raise ValueError("Expected a complete Classic OBS8 or OBS9 scenery bank")
    seen = set()
    end = len(HEADER9)
    stop = len(obs) - len(TRAILER9)
    for offset, tag, end in records(obs):
        identity, = struct.unpack_from("<I", obs, offset - 4)
        if identity in seen or end > stop:
            raise ValueError(f"Duplicate or truncated Classic OBS9 actor {identity}")
        seen.add(identity)
        wire = packed_kuid(*struct.unpack_from("<II", obs, offset + 4))
        yield offset, identity, tag, wire, obs[offset + 16:end], None
    if end != stop:
        raise ValueError("Classic OBS9 scenery records do not reach their exact trailer")


def serialized_pose(body, tag, start):
    if start is None:
        if tag == b"sbom":
            if len(body) != 41 or body[0] != 1 or body[30] != 1:
                raise ValueError("Invalid compact Classic SoundScript actor")
            start = 0
        else:
            _base(body)
            start = 9 + (16 + struct.unpack_from("<I", body, 21)[0] if body[8] else 0)
    h, v, x, y, z, yaw, pitch, roll = struct.unpack_from("<hh6f", body, start + 1)
    if not all(map(math.isfinite, (x, y, z, yaw, pitch, roll))):
        raise ValueError("Nonfinite placed SoundScript position")
    return [h * 720.0 + x, z, -(v * 720.0 + y)], yaw, list(struct.unpack_from("<7I", body, start + 1))


def build_scenery_sounds(map_id, obs, scenery, providers, *, source_path="mapfile.obs", previous_placements=()):
    """Return catalogue data and content-addressed sample bytes without writing files.

    `scenery` is the final source-scenery/1 ledger bytes. `providers` is keyed by
    full OBS KUID and holds SoundProvider values. The caller resolves selected
    source archives or approved replacements. Missing providers stay explicit.
    Pass the verified prior same-map placement rows to retain observer ordering.
    """
    doc = json.loads(scenery)
    if doc["schema"] != "source-scenery/1":
        raise ValueError("Unsupported Classic scenery ledger for SoundScripts")
    actors = {row[0]: row[1:] for row in actor_bodies(obs)}
    assets, placements, samples, missing, configs = {}, [], {}, {}, {}
    selected_bases, owner_ids, placement_indices = {}, set(), set()
    for row in doc["records"]:
        if row.get("bank") == "session" or row.get("native_source_member") == "session/profile.obs":
            continue
        offset = row["recordOffset"]
        identity, tag, wire, body, pose_start = actors[offset]
        base = wire.rsplit(":", 1)[0]
        if row["recordId"] != identity or row["tag"] != tag.decode("ascii") or row.get("kuid", base) != base or row.get("sourceKuid", wire) != wire:
            raise ValueError(f"Scenery ledger does not name original SoundScript actor at offset {offset}")
        indices = row["placementIndices"]
        if wire == NULL_RESOURCE or not indices:
            continue
        if wire not in providers:
            missing[wire] = missing.get(wire, 0) + 1
            continue
        provider = providers[wire]
        if wire not in configs:
            cfg = parse_provider(wire, provider)
            configs[wire] = cfg
        cfg = configs[wire]
        if cfg.get("soundscript") is None:
            continue
        if selected_bases.setdefault(base, provider.source_kuid) != provider.source_kuid:
            raise ValueError(f"SoundScript catalogue cannot key two physical revisions of {base}")
        if identity in owner_ids or any(type(i) is not int or i < 0 for i in indices) or len(set(indices)) != len(indices) or placement_indices.intersection(indices):
            raise ValueError(f"Duplicate or invalid placement on original SoundScript actor {identity}")
        owner_ids.add(identity)
        placement_indices.update(indices)
        if base not in assets:
            assets[base] = sound_definition(wire, cfg, provider, samples)
        position, yaw, words = serialized_pose(body, tag, pose_start)
        if (row.get("sourcePoseWords", words) != words or
                "sourceBodySha256" in row and row["sourceBodySha256"] != sha256(body).hexdigest()):
            raise ValueError(f"Scenery ledger changes original SoundScript actor pose {identity}")
        placements.append(dict(row, kuid=base, position=position, rotation=yaw))
    if previous_placements:
        order = {row["recordId"]: i for i, row in enumerate(previous_placements)}
        current = {row["recordId"]: row for row in placements}
        owner_fields = ("recordId", "recordOffset", "tag", "kuid", "placementIndices")
        if len(order) != len(previous_placements):
            raise ValueError("Retained SoundScript placement names an actor twice")
        for old in previous_placements:
            row = current.get(old["recordId"], {})
            for name in owner_fields:
                if old[name] != row.get(name):
                    raise ValueError(f"Retained SoundScript actor {old['recordId']} differs in {name}: {old[name]} versus {row.get(name)}")
        placements.sort(key=lambda row: order.get(row["recordId"], len(order)))
    catalogue = dict(schema=SCHEMA, assets=assets, placements={map_id: placements},
                     mapSources={map_id: dict(path=source_path, sha256=sha256(obs).hexdigest(),
                                              scenerySha256=sha256(scenery).hexdigest(), placed=len(placements))},
                     missingAssets=[dict(wireKuid=wire, placements=count, reason="No selected original asset provider")
                                    for wire, count in sorted(missing.items())])
    return catalogue, samples
