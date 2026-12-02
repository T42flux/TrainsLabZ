"""Inspect DAT1 train managers without projecting their legacy vehicle state."""

from hashlib import sha256
import math
import struct

from native_session import END, bounds, profile_envelope, word
from read_legacy_route_obs98 import read_trackside


def inspect_vehicle1_placement(data, member, limit):
    """Read the resource and common Trackside prefix of a DAT1/OBS7 Vehicle1."""
    vehicle = member + 13
    bounds(member, 57, limit)
    number, author, direction, member_word = struct.unpack_from("<iiBI", data, member)
    if direction not in (0, 1) or word(data, vehicle) != 1 or word(data, vehicle + 4) != 3:
        raise ValueError(f"Invalid compact Vehicle1 resource or MapObject3 at {member}")
    actor = vehicle + 12
    if not all(map(math.isfinite, struct.unpack_from("<6f", data, actor + 4))):
        raise ValueError(f"Invalid compact Vehicle1 actor pose at {actor}")
    name_size = word(data, actor + 28)
    name_start = actor + 32
    bounds(name_start, name_size + 5, limit)
    name = data[name_start:name_start + name_size]
    if not name or name[-1] or b"\0" in name[:-1]:
        raise ValueError(f"Invalid compact Vehicle1 name at {name_start}")
    trackside = name_start + name_size
    primary = data[trackside + 4]
    if primary not in (0, 1):
        raise ValueError(f"Invalid compact Vehicle1 primary window at {trackside}")
    placement_end = trackside + 23 + primary * 8
    bounds(trackside, placement_end - trackside, limit)
    pose = read_trackside(data[trackside:placement_end], member)
    return dict(resource=[author, number, 127], resourceDirection=bool(direction), memberWord=member_word,
                name=name[:-1].decode("utf-8"), vehicleVersion=1, vehicleOffset=vehicle,
                placementEnd=placement_end, coordinate=dict(handle=pose.handle, distance=pose.distance,
                forward=pose.forward), primaryWindow=pose.primary_window, tracksideState=list(pose.state),
                actorWireSha256=sha256(data[actor:actor + 28]).hexdigest())


def inspect_compact_trains(data, *, objects_version=None):
    version, layout, packets = profile_envelope(data)
    if version != 1:
        raise ValueError("Expected a Classic DAT1 profile")
    start, end = packets[layout.train_packet]
    bounds(start, 4, end)
    if word(data, start) != 4:
        raise ValueError("Unsupported compact train-bank header")

    groups = {}
    offset = start + 4
    while True:
        bounds(offset, 4, end)
        identity = word(data, offset)
        if identity == END:
            break
        bounds(offset, 20, end)
        tag, content, owner, size = struct.unpack_from("<4sIII", data, offset + 4)
        if tag != b"tCrt" or (content, owner) != (END - 1, END) or identity in groups:
            raise ValueError(f"Invalid or duplicate compact train manager at {offset}")
        body = offset + 20
        bounds(body, size, end)
        offset = body + size
        bounds(body, 4, offset)
        count = word(data, body)
        if count > 1_000_000:
            raise ValueError(f"Unsupported compact TrainControls count at {body}")
        head = None
        if count:
            # ANG1 TrainControls reader 0x571e48 uses the first word as count
            # when its version marker is absent. Each unsized member starts
            # with KUID8, direction byte and a four-byte value.
            bounds(body + 4, 16 + 13 * count, offset)
            marker, handle, distance, forward = struct.unpack_from("<IIfI", data, body + 4)
            if marker or not math.isfinite(distance) or distance < 0 or forward not in (0, 1):
                raise ValueError(f"Invalid compact TrainControls head at {body + 4}")
            head = dict(handle=handle, distance=distance, forward=bool(forward))
        groups[identity] = dict(manager=identity, bodyOffset=body, bodyLength=size, declaredVehicles=count,
                                head=head, bodySha256=sha256(data[body:offset]).hexdigest())
        # OBS7 supplies the Actor0 layout without its explicit marker. The first
        # member always starts after the top-level head coordinate. Subsequent
        # member offsets depend on the class and engine state readers.
        if count and objects_version == 7 and body + 37 <= offset and word(data, body + 33) == 1:
            groups[identity]["leadPlacement"] = inspect_vehicle1_placement(data, body + 20, offset)

    if data[offset:end] != struct.pack("<5I", END, 12, 0xFEEDCEEB, 1, END):
        raise ValueError("Unsupported compact train-bank trailer")
    return list(groups.values())
