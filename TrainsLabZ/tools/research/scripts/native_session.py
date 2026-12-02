"""Decode bounded Classic DAT envelopes, retaining their original frame offsets."""
import bisect
import hashlib
import math
import re
import struct
from dataclasses import dataclass
from pathlib import Path

from chump_read import decode_kuid, parse_chump
from native_attachments import track_coordinate

BLOCK = bytes.fromhex('ebceedfeadfbcade')
END = 0xffffffff


@dataclass(frozen=True)
class ProfileLayout:
    packet_count: int
    train_packet: int
    clock_packet: int | None = None
    extension_packet: int | None = None


PROFILE_LAYOUTS = {
    # Retained Classic DAT1 has an older train bank and no duplicated clock.
    1: ProfileLayout(4, 1),
    3: ProfileLayout(6, 2, 5),
    # Trainz 12 has one further length-delimited packet before the clock copy.
    4: ProfileLayout(7, 2, 5, 6),
}


def bounds(offset, width, end):
    if width < 0 or offset < 0 or offset > end - width:
        raise ValueError(f'Truncated native profile field at {offset}')


def word(data, offset):
    return struct.unpack_from('<I', data, offset)[0]


def profile_layout(data):
    version = word(data, 0) if len(data) >= 4 else None
    if version not in PROFILE_LAYOUTS:
        raise ValueError('Unsupported session profile container version')
    return version, PROFILE_LAYOUTS[version]


def profile_packets(data, count):
    version, layout = profile_layout(data)
    if not 0 <= count <= layout.packet_count:
        raise ValueError(f'Invalid packet count for native profile DAT version {version}')
    offset = 4
    for _ in range(count):
        bounds(offset, 4, len(data))
        length = word(data, offset)
        offset += 4
        bounds(offset, length, len(data))
        yield offset, offset + length
        offset += length


def profile_envelope(data):
    """Walk each source extent. Keep optional bytes in their original locations."""
    version, layout = profile_layout(data)
    packets = tuple(profile_packets(data, layout.packet_count))
    tail = packets[-1][1]
    if layout.clock_packet is None:
        if tail != len(data):
            raise ValueError(f'Unrecognized trailing data in native profile DAT version {version}')
    else:
        start, end = packets[layout.clock_packet]
        raw = memoryview(data)
        if raw[start:end] != raw[tail:]:
            raise ValueError('Profile does not retain the matching native clock suffix')
    return version, layout, packets


def editable_profile_envelope(data):
    version, layout, packets = profile_envelope(data)
    if layout.clock_packet is None:
        raise ValueError(f'Native profile DAT version {version} has no supported editable clock layout')
    if layout.extension_packet is not None:
        start, end = packets[layout.clock_packet]
        if end - start != 20:
            raise ValueError('Unsupported native profile DAT clock extent')
        start, end = packets[layout.extension_packet]
        if data[start:end] != struct.pack('<III', 1, 0, 0):
            raise ValueError('Unsupported extension in editable native profile DAT')
    return version, layout, packets


def records(data, start, end):
    bounds(start, 12, end)
    if struct.unpack_from('<2I', data, start) != (5, 9):
        raise ValueError('Unsupported train-bank container')
    offset = start + 8
    ids = set()
    while True:
        bounds(offset, 4, end)
        identity = word(data, offset)
        if identity == END:
            break
        bounds(offset, 20, end)
        size = word(data, offset + 16)
        if identity in ids or data[offset + 4:offset + 8] != b'tCrt':
            raise ValueError(f'Foreign or duplicate train record at {offset}')
        ids.add(identity)
        payload = offset + 20
        bounds(payload, size, end)
        yield offset + 4, payload, payload + size
        offset = payload + size
    bounds(offset, 12, end)
    length, marker = struct.unpack_from('<2I', data, offset + 4)
    if length < 4 or marker != 0xfeedceeb or offset + 8 + length != end:
        raise ValueError('Unsupported train-bank tail')


def vehicle(data, prefix, end):
    bounds(prefix, 17, end)
    content, author_word, following_word = struct.unpack_from('<3I', data, prefix)
    if data[prefix + 8] > 1 or word(data, prefix + 9) != 0:
        raise ValueError(f'Unsupported train member prefix at {prefix}')
    body = prefix + 17
    length = word(data, prefix + 13)
    bounds(body, length, end)
    body_end = body + length
    bounds(body, 13, body_end)
    if word(data, body) not in (9, 10, 11) or word(data, body + 4) != 4:
        raise ValueError(f'Unsupported Vehicle/MapObject layout at {body}')
    actor = body + 13
    if data[body + 12] == 1:
        bounds(actor, 16, body_end)
        script_size = 16 + word(data, actor + 12)
        bounds(actor, script_size, body_end)
        parse_chump(data[actor:actor + script_size])
        actor += script_size
    elif data[body + 12] != 0:
        raise ValueError(f'Unsupported vehicle script presence at {body}')
    bounds(actor, 34, body_end)
    if data[actor] != 1:
        raise ValueError(f'Unsupported vehicle Actor layout at {actor}')
    name_offset = actor + 34
    name_size = word(data, actor + 30)
    bounds(name_offset, name_size, body_end)
    if not 1 < name_size <= 1024 * 1024 or data[name_offset + name_size - 1] != 0:
        raise ValueError(f'Invalid vehicle name at {name_offset}')
    trackside = name_offset + name_size
    bounds(trackside, 5, body_end)
    if data[trackside + 4] > 1:
        raise ValueError(f'Unsupported Trackside legacy flag at {trackside}')
    coordinate = track_coordinate(data, {'tracksideOffset': trackside}, body_end)
    bounds(coordinate['sourceOffset'], 36, body_end)
    h, v, x, north, height = struct.unpack_from('<hh3f', data, actor + 1)
    if not all(math.isfinite(value) for value in (x, north, height, coordinate['distance'])) or coordinate['distance'] < 0:
        raise ValueError(f'Invalid vehicle position at {name_offset}')
    user, content, revision = decode_kuid(struct.pack('<2I', author_word, content))
    return dict(name=data[name_offset:trackside - 1].decode('utf-8'), nameOffset=name_offset,
                kuid=[user, content, revision], serializedKuidWords=[content, author_word, following_word],
                position=[h * 720 + x, height, -(v * 720 + north)], **coordinate), body_end, {
        'direction': data[prefix + 8:prefix + 12].hex(), 'version': data[body:body + 4].hex(),
        'coordinate': data[coordinate['sourceOffset']:coordinate['sourceOffset'] + 16].hex(),
        'hoses': data[coordinate['sourceOffset'] + 34:coordinate['sourceOffset'] + 36].hex(),
    }


def check_editor_trailer(data, trailer, end, count, train):
    # TrainControls9 writes 112 manager bytes, the two marker words, a vehicle
    # state pass, then the 9 final manager bytes. Mirror NativeTrainTrailer93.
    if end - trailer < 112 + len(BLOCK) + 9:
        raise ValueError(f'Truncated TrainControls9 trailer for train {train} at {trailer}')
    if data[trailer + 112:trailer + 112 + len(BLOCK)] != BLOCK:
        raise ValueError(f'Invalid TrainControls9 marker for train {train} at {trailer + 112}')
    selected = word(data, end - 4)
    if selected != END and selected >= count:
        raise ValueError(f'Invalid TrainControls9 selected vehicle {selected} for train {train}')


def decode_session(path, *, include_evidence=False, require_editor_trailer=False):
    data = Path(path).read_bytes()
    version, layout = profile_layout(data)
    start, end = list(profile_packets(data, layout.train_packet + 1))[layout.train_packet]
    blocks = [match.start() for match in re.finditer(re.escape(BLOCK), data)]
    trains = []
    if start != end:
        if end - start < 8 or data[start:start + 8] != struct.pack('<II', 5, 9):
            raise ValueError(f'Unsupported train-bank container in native profile DAT version {version}')
        for offset, payload, payload_end in records(data, start, end):
            bounds(payload, 12, payload_end)
            version = word(data, payload + 4)
            if word(data, payload) != 0xcaffa1da or version not in (7, 9):
                raise ValueError(f'Unsupported TrainControls layout at {payload}')
            count = word(data, payload + 8)
            if not count or count > 1000000:
                raise ValueError(f'Unsupported train member count at {payload}')
            bounds(payload, 28, payload_end)
            prefix = payload + 28
            vehicles = []
            for _ in range(count):
                member, prefix, evidence = vehicle(data, prefix, payload_end)
                if include_evidence:
                    member['profileEvidence'] = evidence
                vehicles.append(member)
            if require_editor_trailer and version == 9:
                check_editor_trailer(data, prefix, payload_end, count, word(data, offset - 4))
            predecessor = bisect.bisect_left(blocks, vehicles[0]['nameOffset'])
            trains.append(dict(sourceBlock=blocks[predecessor - 1] if predecessor else -1,
                               sourceTrainOffset=offset, declaredVehicles=count, vehicles=vehicles))
    return dict(schema='native-session/1', source=str(path), sourceSha256=hashlib.sha256(data).hexdigest(),
                trains=trains, vehicles=sum(group['declaredVehicles'] for group in trains))
