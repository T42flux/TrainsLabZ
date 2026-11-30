"""Prepare the verified OBS8 editor bank for Northbay County TS10."""

import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import struct
import sys

from normalize_local_route_obs98 import normalized_body, packed_kuid, read_stub_capture, stub_resources
from read_legacy_route_obs98 import HEADER, TRAILER, read_legacy_obs


HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE / "oracle-deps"), str(HERE / "oracle_native")]
from native81 import BINARY, IMPORTS, Native, REGS


SCHEMA = "trainzlab-northbay-obs8-editor-bank/1"
ROUTE = "44700:829045:1"
OBS_SHA = "4d5aa9dd2606abc394391ba6cb852644ec02beceab4ea76349037fa00b38f7eb"
TYPED_SHA = "5e5f13d90e485848083232716e1937c0dff4a34a37d6325549000c6a7427c654"
ELF_SHA = "c4f0d3215ef3c10fd2ee817b425ff8403793fe24b59e8b764091ba8d14527a66"
COMPACT_READER = 0x1a6930
STUB_VTABLE = 0xdce768
SOURCE_VERSION = 0xe3b270
MEMCPY_SLOT = 0xe13cbc
RECORD = struct.Struct("<I4sIII")


def digest(data):
    return sha256(data).hexdigest()


def require(condition, message):
    if not condition:
        raise ValueError(message)


def editor_bank(source_rows):
    output = bytearray(HEADER)
    for row in source_rows:
        # Global OBS8 omits the compact spec suffix independently of Actor1.
        # The source Actor0 constructor layer is zero; the pose words are unchanged.
        body = (b"\x01" + row.actor_wire[1:] + b"\0"
                if row.tag == b"sbom" else normalized_body(row, {}))
        output.extend(RECORD.pack(row.id, row.tag, row.content, row.packed_user, len(body)))
        output.extend(body)
    output.extend(TRAILER)
    return bytes(output)


def compare_frames(bank, source_rows):
    require(bank.startswith(HEADER), "Unexpected editor OBS8 header")
    typed = sha256()
    classes = Counter()
    compact_rows = {}
    offset = len(HEADER)
    for source in source_rows:
        body_at = offset + RECORD.size
        actor_id, tag, content, packed, size = RECORD.unpack_from(bank, offset)
        require((actor_id, tag, content, packed) == (source.id, source.tag, source.content, source.packed_user),
                f"Actor framing lost the exact original key or ordering at {source.id}")
        body = bank[body_at:body_at + size]
        classes[tag.decode("ascii")] += 1
        if tag == b"sbom":
            require(len(body) == 30 and body[0] == 1 and body[1:29] == source.body[1:] and body[29] == 0,
                    f"Compact actor {actor_id} lost its exact pose or gained unsupported metadata")
            compact_rows[actor_id] = body
        else:
            name_at = source.base_offset + len(source.actor_wire)
            require(body[:4] == b"\x04\0\0\0" and body[4:8] == source.body[4:8] and body[8:10] == b"\0\x01"
                    and body[10:38] == source.actor_wire[1:] and body[38] == 0 and body[39:] == source.body[name_at:],
                    f"Typed actor {actor_id} changed source data")
            typed.update(body)
        offset = body_at + size
    require(bank[offset:] == TRAILER, "Unexpected editor OBS8 trailer or extra rows")
    require(typed.hexdigest() == TYPED_SHA, "Typed editor rows differ from the original writer comparison")
    return compact_rows, dict(sorted(classes.items()))


def original_compact_replay(source_rows, compact_rows, metadata):
    require(digest(BINARY.read_bytes()) == ELF_SHA, "The original ANG1 ELF differs")
    require(IMPORTS[MEMCPY_SLOT] == "memcpy", "Original actor replay needs the traced memcpy import")
    native = Native()
    actor, stream, copy = native.alloc(0x98), native.alloc(0x1014), native.alloc(4)
    require((native.read(STUB_VTABLE + 8), native.read(STUB_VTABLE + 0x80)) == (COMPACT_READER, 0x181810),
            "The compact actor reader or layer setter differs")

    def copy_bytes(machine):
        dest, source, length = (machine.uc.reg_read(reg) for reg in REGS[:3])
        machine.uc.mem_write(dest, bytes(machine.uc.mem_read(source, length)))
        machine.uc.reg_write(REGS[0], dest)

    native.hooks[copy] = copy_bytes
    native.write(MEMCPY_SLOT, copy)
    native.narrow_service_dispatch()
    empty_actor = struct.pack("<I", STUB_VTABLE) + bytes(0x94)
    untouched_spec = 0x000000002a2a2a2a

    def decode(wire, global_version, consumed, layer):
        native.uc.mem_write(actor, empty_actor)
        native.write(actor + 0x18, untouched_spec, "Q")
        native.write(SOURCE_VERSION, global_version)
        native.uc.mem_write(stream, struct.pack("<3I", 0, len(wire), 0) + wire)
        native.call(COMPACT_READER, [actor, stream], count=1000)
        position = bytes(native.uc.mem_read(actor + 0x68, 16))
        rotation = bytes(native.uc.mem_read(actor + 0x7c, 12))
        actor_layer = native.read(actor + 0x88, "B")
        require((native.read(stream + 4), native.read(stream + 8)) == (len(wire) - consumed, consumed),
                "Original compact reader consumed a different number of bytes")
        require(position + rotation == wire[1:29] and actor_layer == layer,
                "Original compact reader decoded a different pose or layer")
        if global_version == 8:
            require(native.read(actor + 0x18, "Q") & ~(1 << 32) == untouched_spec,
                    "Original OBS8 reader changed unsaved compact spec fields")
        return position + rotation + bytes([actor_layer])

    decoded = sha256()
    compact_source = [row for row in source_rows if row.tag == b"sbom"]
    for row in compact_source:
        old = decode(row.body, 8, 29, 0)
        new = decode(compact_rows[row.id], 8, 30, 0)
        require(old == new, f"Original reader changed the decoded data for actor {row.id}")
        decoded.update(new)

    changed = []
    unresolved = Counter()
    for row in compact_source:
        key = packed_kuid(row.content, row.packed_user)
        if key not in metadata:
            unresolved[key] += 1
    for (key, _), layer in zip(unresolved.most_common(3), (1, 63, 128)):
        row = next(row for row in compact_source if packed_kuid(row.content, row.packed_user) == key)
        edited = bytearray(compact_rows[row.id])
        x, y, z = struct.unpack_from("<3f", edited, 5)
        struct.pack_into("<3f", edited, 5, x + 0.5, y - 0.5, z + 0.25)
        edited[29] = layer
        observed = decode(bytes(edited), 8, 30, layer)
        changed.append(dict(actorId=row.id, key=key, original=compact_rows[row.id].hex(),
                            edited=edited.hex(), decoded=observed.hex(), layer=layer))

    control = next(row for row in compact_source if packed_kuid(row.content, row.packed_user) in metadata)
    control_key = packed_kuid(control.content, control.packed_user)
    with_suffix = compact_rows[control.id] + metadata[control_key]
    decode(with_suffix, 8, 30, 0)
    decode(with_suffix, 9, 41, 0)
    return dict(elfSha256=ELF_SHA, compactReader=hex(COMPACT_READER), actorReader="0x181ff8",
                layerSetter="0x181810", matchedOriginalActor0=len(compact_source),
                matchedEditorActor1=len(compact_source), decodedPoseAndLayerSha256=decoded.hexdigest(),
                changedCases=changed,
                suffixControl=dict(actorId=control.id, key=control_key, body=with_suffix.hex(),
                                   obs8Consumed=30, obs9Consumed=41))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, help="Exact extracted TS10 mapfile.obs")
    parser.add_argument("stub_capture", type=Path, help="Source-bound known/missing OBS9 stub inventory")
    parser.add_argument("output", type=Path, help="Fresh directory outside the extracted source")
    args = parser.parse_args()
    source, output = args.source.resolve(), args.output.resolve()
    require(source.name == "mapfile.obs" and source.parent not in (output, *output.parents) and not output.exists(),
            "Use the exact extracted OBS8 source and a fresh output outside its directory")
    raw = source.read_bytes()
    require(digest(raw) == OBS_SHA, "Expected the exact Northbay TS10 source OBS8")
    actors = list(read_legacy_obs(raw))
    resources = stub_resources(actors)
    metadata = read_stub_capture(args.stub_capture, OBS_SHA, resources)
    bank = editor_bank(actors)
    compact, classes = compare_frames(bank, actors)
    replay = original_compact_replay(actors, compact, metadata)
    missing = {key: resources[key] for key in sorted(resources.keys() - metadata.keys())}
    member = "derived/route/mapfile.obs"
    receipt = dict(schema=SCHEMA, route=ROUTE, sourceObs=str(source), sourceObsSha256=OBS_SHA,
                   sourceBytes=len(raw), actorClasses=classes, editorObs=member, editorObsSha256=digest(bank),
                   editorBytes=len(bank), typedWriterBodySha256=TYPED_SHA,
                   missingObs9Metadata=missing, originalCompactReplay=replay)
    destination = output / member
    destination.parent.mkdir(parents=True)
    with destination.open("xb") as stream:
        stream.write(bank)
    with (output / "receipt.json").open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(receipt, stream, indent=2)
        stream.write("\n")
    print(f"Compared {len(actors)} editor actor records and replayed {len(compact)} compact rows in both forms.")


if __name__ == "__main__":
    main()
