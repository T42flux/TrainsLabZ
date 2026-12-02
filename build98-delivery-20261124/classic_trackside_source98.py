"""Read Classic Trackside configuration, native policy evidence and saved rail topology."""

from collections import defaultdict
from hashlib import sha256
import json
import struct

from normalize_local_route_track98 import validate_trk


NATIVE = "c4f0d3215ef3c10fd2ee817b425ff8403793fe24b59e8b764091ba8d14527a66"
SEARCH_LIMIT_WORDS = {
    0x4bcd14: 0xe3a02000,  # original Boolean-reader fallback 0
    0x4bcd24: 0xe3500000,
    0x4bcd30: 0x13a00302,  # encode the positive 0x08000000 bit
    0x4bcd38: 0x03e00302,  # clear that same bit on false
    0x4bcd40: 0x11882000,
    0x4bcd48: 0x00082000,
}


def authored_policy(config):
    saved = config.get("search-limit")
    if saved is None:
        return None, False
    if type(saved) is not list or len(saved) != 1 or type(saved[0]) is not int or saved[0] not in (0, 1):
        raise ValueError("Trackside config contains an unreviewed search-limit encoding")
    return saved[0], bool(saved[0])


def native_contract():
    """Publish the retained native proof metadata, without opening the reference ELF."""
    return dict(elfSha256=NATIVE, loader="0x4bcb64", decision="0x4bcd24", mask=0x08000000,
                missingValue=False, tagString="0xc8e520", instructionWords={hex(at): word for at, word in SEARCH_LIMIT_WORDS.items()})


def verify_native(elf):
    raw = elf.read_bytes()
    if (sha256(raw).hexdigest() != NATIVE or raw[0xc8e520:0xc8e52d] != b"search-limit\0" or
            any(struct.unpack_from("<I", raw, offset)[0] != word for offset, word in SEARCH_LIMIT_WORDS.items())):
        raise ValueError("Original native search-limit tag or typed Boolean branch differs")
    return native_contract()


def read_tltr(raw):
    magic, version, count = struct.unpack_from("<4sII", raw)
    if (magic, version) != (b"TLTR", 4):
        raise ValueError("Expected the original exported TLTR4 rail bin")
    vertices = [row for row in struct.iter_unpack("<3f", raw[12:12 + count * 12])]
    at = 12 + count * 12
    edge_count, = struct.unpack_from("<I", raw, at)
    edges = list(struct.iter_unpack("<2I", raw[at + 4:at + 4 + edge_count * 8]))
    at += 4 + edge_count * 8
    junction_count, = struct.unpack_from("<I", raw, at)
    if at + 4 + junction_count * 4 != len(raw):
        raise ValueError("Unexpected TLTR4 rail extent")
    junctions = set(struct.unpack_from(f"<{junction_count}I", raw, at + 4))
    return vertices, edges, junctions


def f32(value):
    return struct.unpack("<f", struct.pack("<f", value))[0]


def knot_world(raw, offset):
    h, v, x, y, z = struct.unpack_from("<hh3f", raw, offset + 20)
    return f32(h * 720 + x), z, f32(-y - v * 720)


def rail_index(directory, *, expected=None, excluded_kinds=frozenset({"road"})):
    raw = (directory / "authored_route.trk").read_bytes()
    vertices, edges, junction_nodes = read_tltr((directory / "track.bin").read_bytes())
    def edge_key(a, b):
        return min(a, b), max(a, b)

    edge_ids = {edge_key(*pair): i for i, pair in enumerate(edges)}
    paths = {int(handle): indices for handle, indices in json.loads((directory / "curve_geometry.json").read_bytes())["paths"].items()}
    links = {row["handle"]: row for row in json.loads((directory / "link_handles.json").read_bytes())["links"]}
    _, frames = validate_trk(raw)
    knots = {}
    endpoints = {}
    for tag, offset, identity in frames:
        if tag == "xVkt":
            ports = [struct.unpack_from("<IB", raw, offset + delta) for delta in (36, 41, 46, 51)]
            knots[identity] = (knot_world(raw, offset), [row for row in ports if row[0] != 0xffffffff])
        elif tag in ("tSkt", "rBkt"):
            endpoints[identity] = struct.unpack_from("<2I", raw, offset + (20 if tag == "tSkt" else 24))

    incident = defaultdict(dict)
    vertex_owners = {}
    for handle, link in links.items():
        if link["class_"] != "rail":
            continue
        a, b = endpoints[handle]
        if (a, b) != (link["knotA"], link["knotB"]):
            raise ValueError(f"Original source endpoints differ for {handle}")
        indices = paths[handle]
        pa, pb = knots[a][0], knots[b][0]
        if len(indices) < 2 or pa == pb:
            raise ValueError(f"Unexpected collapsed Classic rail path {handle}")
        observed = (vertices[indices[0]], vertices[indices[-1]])
        if observed == (pb, pa):
            indices = indices[::-1]
        elif observed != (pa, pb):
            raise ValueError(f"Projected rail endpoints differ from its original knot words for {handle}")
        for knot, run in ((a, indices), (b, indices[::-1])):
            vertex = run[0]
            if vertex_owners.setdefault(vertex, knot) != knot:
                raise ValueError("A fitted endpoint joins two distinct original knots")
            first = next((i for target in run[1:] if (i := edge_ids.get(edge_key(vertex, target))) is not None), None)
            if first is None:
                raise ValueError(f"No incident edge on the exact original path {handle}:{knot}")
            incident[knot][handle] = (vertex, first)

    rows = []
    excluded = []
    for knot, (position, ports) in knots.items():
        if len(ports) < 3:
            continue
        if len(incident[knot]) != len(ports):
            kinds = {links[handle]["class_"] for handle, _ in ports}
            if incident[knot] or len(kinds) != 1 or not kinds <= excluded_kinds:
                raise ValueError(f"Unexpected mixed-class original junction {knot}")
            excluded.append(dict(knot=knot, kind=next(iter(kinds)), orderedPorts=ports))
            continue
        logical_nodes = [incident[knot][handle][0] for handle, _ in ports]
        selected = min(logical_nodes)
        if set(logical_nodes) & junction_nodes != {selected}:
            raise ValueError(f"Projected junction node does not identify its original knot {knot}")
        rows.append(dict(id=f"junction:knot:{knot}", kind="junction", **{"class": "JunctionBase"},
            asset=dict(username=None, kuid=None, asset_kind="track-node"), world_pos=position,
            host=dict(knot=knot, junction_node=selected,
                      incident_edges=[incident[knot][handle][1] for handle, _ in ports]),
            sourceOrderedPorts=ports))
    if (expected is not None and (len(rows), len(excluded)) != expected or
            {row["host"]["junction_node"] for row in rows} != junction_nodes):
        raise ValueError("Original Classic branching topology is incomplete")
    return rows, excluded
