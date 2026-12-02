"""Read supported legacy OBS poses and rail coordinates from the source bank."""

from collections import Counter
from dataclasses import dataclass
from hashlib import sha256
import math
import struct


HEADER = struct.pack("<3I", 8, 5, 8)
TRAILER = struct.pack("<6I", 0xffffffff, 16, 0xfeedceeb, 5, 8, 0xffffffff)
HEADER7 = struct.pack("<2I", 7, 4)
TRAILER7 = struct.pack("<5I", 0xffffffff, 12, 0xfeedceeb, 1, 0xffffffff)
ATTACHED = {b"bOnj", b"bOgs", b"2Ost"}
COMPOUND = {b"DNIm", b"IUBm", b"bOtt", b"rCbo"}
MAP_OBJECTS = ATTACHED | COMPOUND | {b"bOmc", b"JBOm"}


@dataclass(frozen=True)
class LegacyTrackside:
    handle: int
    distance: float
    forward: bool
    primary_window: tuple[float, float] | None
    state: tuple[int, int]


@dataclass(frozen=True)
class LegacyCamera:
    target: bytes
    kind: int


@dataclass(frozen=True)
class LegacyCompound:
    vertices: tuple[int, ...]
    stretches: tuple[int, ...]
    knot_uses: tuple[tuple[int, int], ...]
    industry: bytes


@dataclass(frozen=True)
class LegacyActor:
    id: int
    tag: bytes
    content: int
    packed_user: int
    body: bytes
    base_offset: int
    name: str
    subclass_offset: int
    serialized_actor_version: bool = True

    @property
    def actor_end(self):
        return self.base_offset + 28 + self.serialized_actor_version

    @property
    def serialized_actor_wire(self):
        return self.body[self.base_offset:self.actor_end]

    @property
    def actor_wire(self):
        # ANG1 0x181ff8 reads the version byte for global OBS versions above 7.
        # Callers consume a uniform Actor0 view, whose marker is zero.
        wire = self.serialized_actor_wire
        return wire if self.serialized_actor_version else b"\0" + wire

    @property
    def subclass(self):
        suffix = self.body[self.subclass_offset:]
        if self.tag in ATTACHED:
            return read_trackside(suffix, self.id)
        if self.tag == b"bOmc":
            # ANG1 0x4e218c calls MapObject then reads Camera0, its SectorPosition and type.
            if ((self.content, self.packed_user) != (6130, 0xffffffff) or len(suffix) != 24
                    or struct.unpack_from("<I", suffix)[0] != 0):
                raise ValueError(f"Unsupported camera subclass for actor {self.id}")
            target = suffix[4:20]
            kind, = struct.unpack_from("<I", suffix, 20)
            if kind not in (0, 1) or not all(map(math.isfinite, struct.unpack_from("<3f", target, 4))):
                raise ValueError(f"Invalid camera target for actor {self.id}")
            return LegacyCamera(target, kind)
        if self.tag in COMPOUND:
            return read_compound(suffix, self.id, self.tag)
        if suffix:
            raise ValueError(f"Unowned subclass bytes for actor {self.id}")
        return None

    @property
    def track_coordinate(self):
        attached = self.subclass
        if isinstance(attached, LegacyTrackside):
            return attached.handle, attached.distance, attached.forward
        return None


def read_trackside(suffix, identity):
    # ANG1 0x4bd9fc/0x4bd058. The final two bytes belong to
    # MOTrackside2; some Northbay signals have nonzero values.
    if len(suffix) not in (23, 31):
        raise ValueError(f"Truncated or extended trackside actor {identity}")
    version, primary = struct.unpack_from("<IB", suffix)
    if version != 2 or primary not in (0, 1) or len(suffix) != 23 + 8 * primary:
        raise ValueError(f"Unsupported trackside layout for actor {identity}")
    window = struct.unpack_from("<2f", suffix, 5) if primary else None
    if window and not all(map(math.isfinite, window)):
        raise ValueError(f"Nonfinite primary window for actor {identity}")
    version, handle, distance, facing = struct.unpack_from("<IIfI", suffix, 5 + 8 * primary)
    if version != 0 or not math.isfinite(distance) or distance < 0 or facing not in (0, 1):
        raise ValueError(f"Unsupported track coordinate for actor {identity}")
    return LegacyTrackside(handle, distance, bool(facing), window, tuple(suffix[-2:]))


def read_compound(suffix, identity, tag):
    # MOTurntable0 0x4c6178/0x4c9e94 reads counted vertex, stretch,
    # and (knot, use count) arrays. DNIm and IUBm share the industry
    # extension reader/writer 0x4fd550/0x4fcf64.
    if len(suffix) < 16 or struct.unpack_from("<I", suffix)[0] != 0:
        raise ValueError(f"Unknown compound field version for actor {identity}")

    def array(at, width):
        if at + 4 > len(suffix):
            raise ValueError(f"Truncated compound array for actor {identity}")
        count, = struct.unpack_from("<I", suffix, at)
        end = at + 4 + count * width
        if end > len(suffix):
            raise ValueError(f"Invalid compound array extent for actor {identity}")
        return struct.unpack_from(f"<{count * (width // 4)}I", suffix, at + 4), end

    vertices, at = array(4, 4)
    stretches, at = array(at, 4)
    references, at = array(at, 8)
    extension = suffix[at:]
    if tag == b"rCbo":
        if extension != b"\xff" * 4 or any(state != 1 for state in references[1::2]):
            raise ValueError(f"Unexpected crossing trigger words for actor {identity}")
    elif tag in {b"DNIm", b"IUBm"}:
        size_by_version = {0: 12, 1: 19}
        if len(extension) < 4 or size_by_version.get(struct.unpack_from("<I", extension)[0]) != len(extension):
            raise ValueError(f"Unknown industry field version for actor {identity}")
        if not math.isfinite(struct.unpack_from("<f", extension, 4)[0]):
            raise ValueError(f"Nonfinite industry field for actor {identity}")
        if len(extension) == 19 and (not math.isfinite(struct.unpack_from("<f", extension, 12)[0])
                                      or any(flag > 1 for flag in extension[-3:])):
            raise ValueError(f"Unknown Industry1 fields for actor {identity}")
    elif extension:
        raise ValueError(f"Unowned turntable bytes for actor {identity}")
    industry = extension if tag in {b"DNIm", b"IUBm"} else b""
    return LegacyCompound(vertices, stretches, tuple(zip(references[::2], references[1::2])), industry)


def read_legacy_obs(data):
    if data.startswith(HEADER):
        header, trailer, version = HEADER, TRAILER, 8
    elif data.startswith(HEADER7):
        header, trailer, version = HEADER7, TRAILER7, 7
    else:
        raise ValueError("Expected an OBS7/version-4 or OBS8/version-5 route bank")
    serialized_actor_version = version >= 8
    actor_length = 28 + serialized_actor_version
    ids = set()
    offset = len(header)
    while offset + 4 <= len(data):
        if data[offset:offset + 4] == b"\xff" * 4:
            if data[offset:] != trailer:
                raise ValueError(f"Unexpected OBS{version} tail container")
            return
        if offset + 20 > len(data):
            raise ValueError(f"Truncated OBS{version} record at {offset}")
        identity, tag, content, packed, length = struct.unpack_from("<I4sIII", data, offset)
        end = offset + 20 + length
        if identity in ids or end > len(data):
            raise ValueError(f"Duplicate or truncated OBS{version} actor {identity}")
        ids.add(identity)
        body = data[offset + 20:end]
        if version == 8 and tag == b"sbom" and length == actor_length:
            actor_at, name, subclass_at = 0, "", length
        elif tag in MAP_OBJECTS and length >= 13 + actor_length and struct.unpack_from("<I", body)[0] == 3:
            # ANG1 0x4ddbf0, MapObject v3, reads tint, skips the script flag,
            # then reads Actor and the length-prefixed terminated string.
            actor_at = 8
            name_length, = struct.unpack_from("<I", body, actor_at + actor_length)
            name_at = actor_at + actor_length + 4
            subclass_at = name_at + name_length
            if not name_length or subclass_at > length or body[subclass_at - 1] != 0:
                raise ValueError(f"Invalid MapObject3 name for actor {identity}")
            name = body[name_at:subclass_at - 1].decode("utf-8")
        else:
            raise ValueError(f"Unsupported OBS{version} actor {identity} class {tag!r}")
        pose_at = actor_at + 4 + serialized_actor_version
        if ((serialized_actor_version and body[actor_at] != 0) or
                not all(map(math.isfinite, struct.unpack_from("<6f", body, pose_at)))):
            raise ValueError(f"Invalid Actor0 pose for actor {identity}")
        actor = LegacyActor(identity, tag, content, packed, body, actor_at, name, subclass_at,
                            serialized_actor_version)
        _ = actor.subclass
        yield actor
        offset = end
    raise ValueError(f"OBS{version} bank has no complete tail container")


def summarize(data, actors):
    return dict(sourceSha256=sha256(data).hexdigest(),
                actors=len(actors),
                classes=dict(sorted(Counter(actor.tag.decode("ascii") for actor in actors).items())),
                actorWireSha256=sha256(b"".join(actor.serialized_actor_wire for actor in actors)).hexdigest())
