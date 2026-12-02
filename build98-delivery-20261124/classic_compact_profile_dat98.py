"""Inspect DAT1 train managers without projecting their legacy vehicle state."""

from hashlib import sha256
import math
import struct

from native_session import END, bounds, profile_envelope, word


def inspect_compact_trains(data):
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

    if data[offset:end] != struct.pack("<5I", END, 12, 0xFEEDCEEB, 1, END):
        raise ValueError("Unsupported compact train-bank trailer")
    return list(groups.values())
