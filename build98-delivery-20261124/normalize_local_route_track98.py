"""Normalize the validated legacy Rail and Bridge class layouts in a TRK2 bank."""

import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import struct
import sys


SCRIPTS = Path(__file__).resolve().parents[1] / "TrainsLabZ/tools/research/scripts"
sys.path.insert(0, str(SCRIPTS))
from spline_semantics import validate_trk


HEADER = struct.pack("<3I", 2, 5, 2)
LINK_TRAILER = struct.pack("<8I", 0xffffffff, 16, 0xfeedceeb, 5, 2, 0xffffffff, 5, 2)
KNOT_TRAILERS = (struct.pack("<2I", 0xffffffff, 16),
                 struct.pack("<6I", 0xffffffff, 16, 0xfeedceeb, 5, 2, 0xffffffff))
HEADER4 = struct.pack("<2I", 2, 4)
KNOT_TRAILER4 = struct.pack("<5I", 0xffffffff, 12, 0xfeedceeb, 1, 0xffffffff)
LINK_TRAILER4 = KNOT_TRAILER4 + struct.pack("<I", 4)
ABSENT = 0xffffffff


def normalize_track(source):
    if source.startswith(HEADER):
        header, link_trailer, knot_trailers = HEADER, LINK_TRAILER, KNOT_TRAILERS
    elif source.startswith(HEADER4):
        header, link_trailer, knot_trailers = HEADER4, LINK_TRAILER4, (KNOT_TRAILER4,)
    else:
        raise ValueError("Expected a TRK2/version-4 or TRK2/version-5 route bank")
    offset = len(header)
    output = bytearray(HEADER)
    links = {}
    knots = {}
    bridges = []
    identities = []
    knot_bank = False
    converted = Counter()
    while offset + 8 <= len(source):
        record_id, tag = struct.unpack_from("<I4s", source, offset)
        if record_id == ABSENT:
            if not knot_bank and source.startswith(link_trailer, offset):
                output.extend(LINK_TRAILER)
                offset += len(link_trailer)
                knot_bank = True
                continue
            source_tail = source[offset:]
            if knot_bank and source_tail in knot_trailers:
                output.extend(KNOT_TRAILERS[0] if source_tail == KNOT_TRAILER4 else source_tail)
                offset = len(source)
                break
            raise ValueError(f"Unrecognized TRK bank trailer at byte {offset}")

        if offset + 24 > len(source):
            raise ValueError(f"Truncated TRK member {record_id}")
        length, version = struct.unpack_from("<II", source, offset + 16)
        end = offset + 20 + length
        if length < 4 or end > len(source):
            raise ValueError(f"Incorrect TRK member extent for {record_id}")
        header = source[offset:offset + 16]
        payload = source[offset + 20:end]
        identities.append((tag.decode("ascii"), record_id))

        if knot_bank and (tag, version, length) == (b"xVkt", 3, 41) and record_id not in knots:
            knots[record_id] = {struct.unpack_from("<I", payload, 20 + port * 5)[0] for port in range(4)} - {ABSENT}
        elif not knot_bank and record_id not in links:
            if (tag, version, length) == (b"tSkt", 4, 24):
                # The Rosworth v4 -> v6 conversion proved the raw flags, both endpoint IDs, and
                # asset identity occupy the same words. The appended fields are empty legacy data.
                payload = struct.pack("<I", 6) + payload[4:] + b"\0" * 5
                converted["stretch4"] += 1
            elif (tag, version, length) == (b"rBkt", 2, 88) and struct.unpack_from("<I", payload, 4)[0] == 4:
                child_ids, starts, ends = (struct.unpack_from("<5I", payload, field) for field in (28, 48, 68))
                children = []
                for child_id, start, stop in zip(child_ids, starts, ends, strict=True):
                    if (child_id, start, stop) == (ABSENT, ABSENT, ABSENT):
                        continue
                    if ABSENT in (child_id, start, stop):
                        raise ValueError(f"Incomplete legacy bridge {record_id} child frame")
                    children.append((start, stop, child_id))
                if len({child for _, _, child in children}) != len(children):
                    raise ValueError(f"Duplicate child in legacy bridge {record_id}")
                bridges.append((record_id, children))
                payload = struct.pack("<II", 3, 6) + payload[8:28] + b"\0" * 5 + bytes([len(children)])
                payload += b"".join(struct.pack("<III", *child) for child in children)
                converted["bridge2"] += 1
            elif not ((tag == b"tSkt" and version == 6 and length >= 29) or
                      (tag == b"rBkt" and version == 3 and length >= 34)):
                raise ValueError(f"Unsupported TRK link {tag!r}, version {version}, length {length}")
            link_offset = 4 if tag == b"tSkt" else 8
            links[record_id] = (tag, *struct.unpack_from("<2I", payload, link_offset))
        else:
            raise ValueError(f"Unrecognized or repeated TRK member {tag!r}, identity {record_id}")
        output.extend(header)
        output.extend(struct.pack("<I", len(payload)))
        output.extend(payload)
        offset = end

    if not knot_bank or offset != len(source) or not output.endswith(KNOT_TRAILERS):
        raise ValueError("Incomplete TRK bank framing")
    for link, (_, start, end) in links.items():
        if any(link not in knots.get(knot, ()) for knot in (start, end)):
            raise ValueError(f"Nonreciprocal endpoints for TRK link {link}")
    for knot, ports in knots.items():
        for port in ports:
            if port not in links or knot not in links[port][1:]:
                raise ValueError(f"Unresolved TRK port {knot}:{port}")
    for bridge, children in bridges:
        for start, end, child in children:
            if child == bridge or links.get(child, (None,))[0] != b"tSkt" or {start, end} != set(links[child][1:]):
                raise ValueError(f"Legacy bridge {bridge} has nonmatching child {child}")

    normalized = bytes(output)
    _, decoded = validate_trk(normalized)
    if [(tag, identity) for tag, _, identity in decoded] != identities:
        raise ValueError("TRK member identities or order changed in the normalized route")
    result = dict(links=len(links), knots=len(knots), legacyStretches=converted["stretch4"],
                  legacyBridges=converted["bridge2"], bridgeChildren=sum(len(children) for _, children in bridges))
    return normalized, result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    if args.source.suffix.lower() != ".trk" or any(".tzarc" in item.lower() for item in args.source.parts):
        parser.error("Supply a compatible extracted .trk member")
    raw = args.source.read_bytes()
    normalized, counts = normalize_track(raw)
    with args.destination.open("xb") as stream:
        stream.write(normalized)
    print(json.dumps(dict(source=str(args.source), destination=str(args.destination),
                          sourceSha256=sha256(raw).hexdigest(), normalizedSha256=sha256(normalized).hexdigest(),
                          bytesChanged=raw != normalized, **counts), indent=2))


if __name__ == "__main__":
    main()
