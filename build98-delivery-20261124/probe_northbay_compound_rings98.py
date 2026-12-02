"""Compare original TS10 compound vertex rings to their exact attached TRK spans."""

import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import struct

from read_legacy_route_obs98 import COMPOUND, read_legacy_obs
from verify_usa_fresh_junction_block98 import bank


HERE = Path(__file__).resolve().parent
OBS = "4d5aa9dd2606abc394391ba6cb852644ec02beceab4ea76349037fa00b38f7eb"
EDIT_OBS = "79ee52f83d25a04f9a8dcb196e0b3931f9e9c01d03415d8eba95f0f05d5c7df5"
TRACK = "627a1e2a12f018e6dd2662f384cfb4731426e56cdec805ba357f1e9f3e55b7c5"


def digest(data):
    return sha256(data).hexdigest()


def verify(condition, detail):
    if not condition:
        raise ValueError(detail)


def read(path, expected):
    data = path.read_bytes()
    verify(digest(data) == expected, f"Source changed: {path}")
    return data


def compare():
    raw = read(HERE / "trainz22-route-native98/xv5kjrq51482/mapfile.obs", OBS)
    editor = read(HERE / "r553-northbay-editor-scene-r2/route/mapfile.obs", EDIT_OBS)
    graph = read(HERE / "northbay-native-geometry98/authored_route.trk", TRACK)
    editor_rows = {}
    at = 12
    while struct.unpack_from("<I", editor, at)[0] != 0xffffffff:
        actor, tag, content, user, length = struct.unpack_from("<I4sIII", editor, at)
        body = editor[at + 20:at + 20 + length]
        if tag in COMPOUND:
            name_length, = struct.unpack_from("<I", body, 39)
            editor_rows[actor] = tag, content, user, body[43 + name_length:]
        at += 20 + length
    spans, _ = bank(graph, 12)
    rows = []
    for actor in read_legacy_obs(raw):
        if actor.tag not in COMPOUND:
            continue
        suffix = actor.body[actor.subclass_offset:]
        verify(editor_rows.pop(actor.id) == (actor.tag, actor.content, actor.packed_user, suffix),
               f"Editor compound suffix differs: {actor.id}")
        data = actor.subclass
        actual = dict(data.knot_uses)
        verify(len(actual) == len(data.knot_uses) and len(set(data.stretches)) == len(data.stretches),
               f"Duplicate knot or stretch owner: {actor.id}")
        links = [(link, *struct.unpack_from("<II", spans[link][3], {b"tSkt": 4, b"rBkt": 8}[spans[link][0]]))
                 for link in data.stretches]
        incidence = Counter(knot for _, first, last in links for knot in (first, last))
        verify(dict(incidence) == actual, f"Vertex use is not exact TRK endpoint incidence: {actor.id}")
        node_slots = Counter(data.vertices)
        matches_nodes = all(node_slots[slot] == uses for slot, (_, uses) in enumerate(data.knot_uses))
        rows.append(dict(actor=actor.id, tag=actor.tag.decode(), content=actor.content, packedUser=actor.packed_user,
                         suffixSha256=digest(suffix), linkedSpanEndpoints=links, vertexUses=data.knot_uses,
                         matchesNodeCounts=matches_nodes))
    verify(not editor_rows and len(rows) == 40 and len([row for row in rows if not row["matchesNodeCounts"]]) == 7,
           "Unexpected native compound census")
    return dict(schema="trainzlab-northbay-native-compound-ring/1", originalObsSha256=OBS,
                editorObsSha256=EDIT_OBS, trackSha256=TRACK, compared=len(rows), records=rows)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    result = compare()
    with args.output.open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(result, stream, indent=2)
        stream.write("\n")
    for row in result["records"]:
        if not row["matchesNodeCounts"]:
            print(row["actor"], row["content"], row["packedUser"], row["suffixSha256"])
