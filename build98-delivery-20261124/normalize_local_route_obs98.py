"""Prepare supported OBS7 and OBS8 source banks for the OBS9 authoring reader."""

import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import struct

from read_legacy_route_obs98 import read_legacy_obs


HEADER9 = struct.pack("<3I", 9, 5, 9)
TRAILER9 = struct.pack("<6I", 0xffffffff, 16, 0xfeedceeb, 5, 9, 0xffffffff)


def packed_kuid(content, packed_user):
    author = packed_user & 0x1ffffff
    if author & 0x1000000:
        author -= 0x2000000
    return f"{author}:{content}:{packed_user >> 25}"


def stub_resources(actors):
    return Counter(packed_kuid(actor.content, actor.packed_user)
                   for actor in actors if actor.tag == b"sbom")


def read_stub_capture(path, source_sha, required):
    # These bytes belong to the original resolved spec and writer. OBS8
    # omitted them. Never derive them solely from a shared KUID base or a tag.
    capture = json.loads(path.read_bytes())
    if capture["schema"] != "trainzlab-original-stub-metadata/1":
        raise ValueError("Unknown original stub metadata capture")
    if capture["sourceSha256"] != source_sha:
        raise ValueError("The original stub metadata capture belongs to a different OBS8 bank")
    assets, missing = capture["assets"], capture["missing"]
    if assets.keys() & missing.keys() or assets.keys() | missing.keys() != required.keys():
        raise ValueError("The stub capture does not cover this source's exact compact-object inventory")
    for key, row in assets.items():
        evidence = row["evidence"]
        extent = bytes.fromhex(row["writerSuffix"])
        if (len(extent) != 11 or extent[0] != 1 or not isinstance(evidence, str)
                or not evidence.strip() or row["sourceOccurrences"] != required[key]):
            raise ValueError(f"Missing original spec evidence for compact actor {key}")
    if any(count != required[key] for key, count in missing.items()):
        raise ValueError("The stub capture's missing actor occurrences do not match this source")
    return {key: bytes.fromhex(row["writerSuffix"]) for key, row in assets.items()}


def normalized_body(actor, stub_metadata):
    # Actor constructor 0x181da8 writes layer 0. Actor0 reader 0x181ff8
    # leaves it there for OBS8. Actor writer 0x182548 emits Actor1 with layer.
    upgraded_actor = b"\x01" + actor.actor_wire[1:] + b"\0"
    if actor.tag == b"sbom":
        key = packed_kuid(actor.content, actor.packed_user)
        return upgraded_actor + stub_metadata[key]
    # MapObject3 reader 0x4ddbf0 loads the tint and skips script acquisition.
    # MapObject4 writer 0x4dc558 adds the false script-presence byte.
    # Names and every tracked/camera/compound subclass byte keep source order.
    name_at = actor.actor_end
    return struct.pack("<I", 4) + actor.body[4:8] + b"\0" + upgraded_actor + actor.body[name_at:]


def normalize_obs(source, stub_metadata):
    actors = list(read_legacy_obs(source))
    missing = stub_resources(actors).keys() - stub_metadata.keys()
    if missing:
        raise ValueError(f"Missing original MapObjectStub metadata for {len(missing)} exact KUIDs")
    yield HEADER9
    for actor in actors:
        body = normalized_body(actor, stub_metadata)
        yield struct.pack("<I4sIII", actor.id, actor.tag, actor.content, actor.packed_user, len(body))
        yield body
    yield TRAILER9


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("--stub-capture", type=Path)
    parser.add_argument("--destination", type=Path)
    args = parser.parse_args()
    if args.source.suffix.lower() != ".obs" or any(".tzarc" in p.lower() for p in args.source.parts):
        parser.error("Supply a compatible extracted .obs member")
    raw = args.source.read_bytes()
    source_sha = sha256(raw).hexdigest()
    actors = list(read_legacy_obs(raw))
    required = stub_resources(actors)
    if args.destination is not None and required and args.stub_capture is None:
        parser.error("An original exact-KUID stub capture is required to write an OBS9 bank with compact actors")
    metadata = read_stub_capture(args.stub_capture, source_sha, required) if args.stub_capture else {}
    missing = {key: required[key] for key in sorted(required.keys() - metadata.keys())}
    receipt = dict(sourceSha256=source_sha, actors=len(actors),
                   requiredStubMetadata=dict(sorted(required.items())),
                   missingStubMetadata=list(missing), missingStubOccurrences=missing)
    if args.destination is not None:
        cooked = b"".join(normalize_obs(raw, metadata))
        with args.destination.open("xb") as output:
            output.write(cooked)
        receipt["normalizedSha256"] = sha256(cooked).hexdigest()
    print(json.dumps(receipt, indent=2))


if __name__ == "__main__":
    main()
