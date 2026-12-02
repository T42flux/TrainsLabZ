"""Build the route-local names and cameras ledger from Classic OBS and prepared TRK."""

from hashlib import sha256
import math
from pathlib import Path
import struct
import sys

from normalize_local_route_obs98 import HEADER9, TRAILER9
from normalize_local_route_track98 import validate_trk
from read_legacy_route_obs98 import HEADER as HEADER8, LegacyCamera, LegacyTrackside, read_legacy_obs

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "TrainsLabZ/tools/research/scripts"))
from native_attachments import TRACKSIDE_TAGS, records, track_coordinate  # noqa: E402
from source_semantics62 import _base  # noqa: E402


ACTOR_TAGS = TRACKSIDE_TAGS | {b"JBOm", b"sbom", b"bOmc", b"bOtt", b"DNIm", b"IUBm", b"rCbo"}
CAMERA_KUID = (6130, 0xffffffff)


def track_row(actor, handle, distance_bits, handles):
    distance, = struct.unpack("<f", struct.pack("<I", distance_bits))
    if handle not in handles or not math.isfinite(distance) or distance < 0:
        raise ValueError(f"Original attachment {actor} has no valid TrackCoordinate owner")
    return handle, distance_bits


def map_names8(obs, handles):
    rows, cameras = [], []
    for actor in read_legacy_obs(obs):
        row = [actor.id, actor.tag.decode("ascii"), actor.content, actor.packed_user, actor.name]
        if actor.tag in TRACKSIDE_TAGS:
            attached = actor.subclass
            if not isinstance(attached, LegacyTrackside):
                raise ValueError(f"Expected original trackside attachment for actor {actor.id}")
            bits, = struct.unpack("<I", struct.pack("<f", attached.distance))
            row.extend(track_row(actor.id, attached.handle, bits, handles))
        elif actor.tag == b"bOmc":
            camera = actor.subclass
            if not isinstance(camera, LegacyCamera):
                raise ValueError(f"Expected original camera body for actor {actor.id}")
            cameras.append([actor.id, camera.kind, list(struct.unpack_from("<4I", actor.actor_wire, 1)),
                            list(struct.unpack("<4I", camera.target))])
        rows.append(row)
    return rows, cameras


def map_names9(obs, handles):
    if not obs.endswith(TRAILER9):
        raise ValueError("Expected a complete original OBS9 v5 bank")
    actors, rows, cameras = set(), [], []
    end = len(HEADER9)
    bank_end = len(obs) - len(TRAILER9)
    for offset, tag, end in records(obs):
        actor, = struct.unpack_from("<I", obs, offset - 4)
        if tag not in ACTOR_TAGS or actor in actors or end > bank_end:
            raise ValueError(f"Unsupported or duplicate original OBS9 actor {actor}: {tag!r}")
        actors.add(actor)
        content, packed = struct.unpack_from("<II", obs, offset + 4)
        body_at = offset + 16
        body = obs[body_at:end]
        if tag == b"sbom":
            if len(body) != 41 or body[0] != 1 or body[30] != 1:
                raise ValueError(f"Unknown compact original actor {actor}")
            name, tail = "", len(body)
        else:
            common, tail = _base(body)
            name = common["name"]
        row = [actor, tag.decode("ascii"), content, packed, name]
        if tag in TRACKSIDE_TAGS:
            attached = track_coordinate(obs, {"tracksideOffset": body_at + tail}, end)
            distance_bits, = struct.unpack_from("<I", obs, attached["sourceOffset"] + 8)
            row.extend(track_row(actor, attached["handle"], distance_bits, handles))
        elif tag == b"bOmc":
            if (content, packed) != CAMERA_KUID or len(body) != tail + 24 or struct.unpack_from("<I", body, tail)[0] != 0:
                raise ValueError(f"Unknown original camera body for actor {actor}")
            eye_offset = 10 + (16 + struct.unpack_from("<I", body, 21)[0] if body[8] else 0)
            mode, = struct.unpack_from("<I", body, tail + 20)
            if mode not in (0, 1) or not all(map(math.isfinite, struct.unpack_from("<3f", body, eye_offset + 4) +
                                  struct.unpack_from("<3f", body, tail + 8))):
                raise ValueError(f"Invalid original camera coordinates or mode for actor {actor}")
            cameras.append([actor, mode, list(struct.unpack_from("<4I", body, eye_offset)),
                            list(struct.unpack_from("<4I", body, tail + 4))])
        rows.append(row)
    if end != bank_end:
        raise ValueError("Original OBS9 records do not reach the exact bank trailer")
    return rows, cameras


def build_map_names(obs: bytes, track: bytes, route_kuid: str) -> dict:
    """Return the native external map names schema, without touching source files."""
    _, frames = validate_trk(track)
    handles = {identity for tag, _, identity in frames if tag in ("tSkt", "rBkt")}
    if obs.startswith(HEADER9):
        rows, cameras = map_names9(obs, handles)
    elif obs.startswith(HEADER8):
        rows, cameras = map_names8(obs, handles)
    else:
        raise ValueError("Expected an original Classic OBS8 or OBS9 v5 bank")
    if not 1 <= len(rows) <= 150000 or any(len(row[4]) > 4096 for row in rows):
        raise ValueError("Original actor names exceed the external Map catalogue bounds")
    return dict(schema="trainzlab-external-map-names/1", routeKuid=route_kuid, trackSha256=sha256(track).hexdigest(),
                sourceObsSha256=sha256(obs).hexdigest(), actors=rows, cameras=cameras)
