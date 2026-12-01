"""Expose exact Highland HPT1 track fields and source-addressed junction edits."""

import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import struct

from normalize_local_route_obs98 import packed_kuid
from prepare_highland_partition_track98 import NATIVE_KEYS, prepare as prepare_hpt
from prepare_highland_scene_metadata98 import ATTACHED, ROUTE, TRACK_SHA, map_object, prepare as prepare_obs
from read_partitioned_route_banks98 import ABSENT, MEMBER, read_members


COMPOUND_PIN = "62a9f51c97cf1523dac05228a44174ef12aaeee84c742f218ed2c439774915a4"
HPT_HEADER = struct.Struct("<4sII")
MEMBER_HEADER = struct.Struct("<II")
TRACK_SCHEMA = "trainzlab-highland-surveyor-track/1"
DELTA_SCHEMA = "trainzlab-highland-route-junction-delta/1"


def digest(data):
    return sha256(data).hexdigest()


def require(condition, message):
    if not condition:
        raise ValueError(message)


def hpt_members(raw):
    require(len(raw) >= HPT_HEADER.size and HPT_HEADER.unpack_from(raw) == (b"HPT1", 1, len(NATIVE_KEYS)),
            "Unknown Highland track wrapper")
    members, cursor = {}, HPT_HEADER.size
    for _ in range(len(NATIVE_KEYS)):
        require(cursor + MEMBER_HEADER.size <= len(raw), "Truncated Highland member header")
        name_size, extent = MEMBER_HEADER.unpack_from(raw, cursor)
        name_at = cursor + MEMBER_HEADER.size
        start = name_at + name_size
        cursor = start + extent
        require(0 < name_size <= 32 and extent >= 4 and cursor <= len(raw), "Invalid Highland member extent")
        name = raw[name_at:start].decode("ascii")
        require(name in NATIVE_KEYS and name not in members, "Unknown or repeated Highland member")
        members[name] = (start, cursor)
    require(cursor == len(raw), "Unowned Highland wrapper suffix")
    return members


def locator(row, members, raw):
    header = members[row.member][0] + row.offset
    payload = header + MEMBER.size
    record = raw[header:payload + len(row.body)]
    require(len(record) == MEMBER.size + len(row.body) and record[MEMBER.size:] == row.body,
            f"HPT1 record differs from {row.member}:{row.offset}")
    return dict(member=row.member, memberOffset=row.offset, hptOffset=header, bytes=len(record),
                sha256=digest(record))


def project(live, compound_path):
    source = live / "highland-trs22-map-source"
    raw, track_proof = prepare_hpt(source)
    reference = (live / "highland-trs22-track-graph-r1/authored_route.trk").read_bytes()
    require(raw == reference and digest(raw) == TRACK_SHA, "Retained Highland HPT1 differs from original members")
    views = hpt_members(raw)
    members = {name: dict(hptPayloadOffset=start, bytes=end - start, sha256=digest(raw[start:end]))
               for name, (start, end) in views.items()}
    require(all(raw[start:end] == (source / name).read_bytes() for name, (start, end) in views.items()),
            "Highland member changed during readback")

    obs_manifest, positions, _ = prepare_obs(live)
    actors, _ = read_members(source, "obs", 12)
    links, _ = read_members(source, "trk", 2)
    knots, _ = read_members(source, "vtx", 2)
    compound_bytes = compound_path.read_bytes()
    require(digest(compound_bytes) == COMPOUND_PIN, "Wrong Highland retained compound proof")
    compound = json.loads(compound_bytes)
    require((compound["graphSha256"], compound["originalObsSha256"], compound["routeKuid"]) ==
            (TRACK_SHA, obs_manifest["sourceObsSha256"], ROUTE), "Compound proof belongs to another route")
    compound_owners = {row["id"]: set(row["handles"]) for row in compound["industries"] + compound["turntables"] if row["handles"]}

    spans, parents, bound = {}, {}, {}
    for handle, link in links.items():
        skip = 4 if link.tag == "rBkt" else 0
        body = link.body[skip:]
        first, last = struct.unpack_from("<2I", body, 4)
        flags, = struct.unpack_from("<I", body, 20)
        length, = struct.unpack_from("<I", body, 114)
        sector, = struct.unpack_from("<I", body, 122)
        owner, size = struct.unpack_from("<II", body, 154)
        name = body[162:162 + size - 1].decode("utf-8")
        require((owner != ABSENT) == bool(name) and (owner == ABSENT or handle in compound_owners.get(owner, ())),
                f"Unresolved named Highland span {handle}")
        if owner != ABSENT:
            bound.setdefault(owner, set()).add(handle)
        pos = locator(link, views, raw)
        span = dict(id=handle, tag=link.tag, kuid=packed_kuid(*link.kuid), **pos,
                    v13Offset=pos["hptOffset"] + MEMBER.size + skip, routeBank=True,
                    endpoints=[first, last], flags=flags, savedDirectionWords=struct.unpack_from("<6I", body, 42),
                    curveSector=sector, coefficientWords=struct.unpack_from("<12I", body, 66), lengthBits=length,
                    name=name, compoundActor=owner if owner != ABSENT else None)
        if link.tag == "rBkt":
            children = []
            for a, b, child in struct.iter_unpack("<III", body[171 + size:]):
                a_raw, b_raw = struct.unpack_from("<II", links[child].body, 4)
                reverse = (a, b) != (a_raw, b_raw)
                require(child not in parents and (a, b) == ((b_raw, a_raw) if reverse else (a_raw, b_raw)),
                        f"Inconsistent Highland carried stretch {child}")
                parents[child] = handle
                children.append(dict(id=child, start=a, end=b, reversed=reverse))
            span["children"] = children
        spans[handle] = span
    require(bound == compound_owners and sum(map(len, bound.values())) == 23,
            "Incomplete original compound actor/span join")

    points, junctions = {}, []
    for identity, knot in knots.items():
        body = knot.body
        source_pos = locator(knot, views, raw)
        payload = source_pos["hptOffset"] + MEMBER.size
        slots = [struct.unpack_from("<IBB", body, 20 + index * 34) for index in range(4)]
        occupied = [span for span, _, _ in slots if span != ABSENT]
        owner = None
        if len(body) == 178:
            owner, linked_owner = struct.unpack_from("<II", body, 166)
            require(owner == linked_owner and owner in compound_owners and set(occupied) & bound[owner],
                    f"Unresolved compound reference on original knot {identity}")
        point = dict(id=identity, **source_pos, v7Offset=payload, routeBank=True,
                     coordinateWords=struct.unpack_from("<4I", body, 4), ports=slots,
                     branchOffset=payload + 156, branch=body[156], compoundActor=owner)
        if len(occupied) == 3:
            require(owner is None and sorted(Counter(group for span, group, _ in slots if span != ABSENT).values()) == [1, 2],
                    f"Unknown original junction structure at {identity}")
            junctions.append(identity)
        points[identity] = point
    require(len(junctions) == track_proof["junctions"] == 76, "Incomplete original junction selection domain")

    trackside = []
    for position in positions:
        identity, handle = position["id"], position["handle"]
        actor, span = actors[identity], spans[handle]
        name, _, frame = map_object(identity, actor)
        coordinate = 47 + frame[42] * 8
        member_offset = actor.offset + MEMBER.size + len(actor.body) - len(frame) + coordinate
        words = struct.unpack_from("<IIB", frame, coordinate)
        require((actor.member, actor.offset, digest(frame), words) == (position["member"], position["offset"],
                position["frameSha256"], (handle, position["distanceWord"], position["facing"])) and actor.tag in ATTACHED,
                f"Original Trackside5 placement differs at {identity}")
        trackside.append(dict(actor=identity, tag=actor.tag, kuid=packed_kuid(*actor.kuid), name=name,
                              obsMember=actor.member, obsRecordOffset=actor.offset, obsCoordinateOffset=member_offset,
                              tracksideSha256=position["frameSha256"], span=handle, spanSha256=span["sha256"],
                              distanceBits=words[1], facing=words[2], bridgeParent=parents.get(handle)))
    require(len(trackside) == 392, "Incomplete original Trackside5 placement domain")

    return dict(schema=TRACK_SCHEMA, routeKuid=ROUTE, sourceTrackSha256=TRACK_SHA, sourceTrackBytes=len(raw),
                sourceObsSha256=obs_manifest["sourceObsSha256"], sourceObsMembers=obs_manifest["sourceObsMembers"],
                sourceCompoundSha256=COMPOUND_PIN, members=members, stretches=list(spans.values()),
                knots=list(points.values()), junctionIds=junctions, attachedActors=trackside)


def branch_delta(source, track, changes):
    require(track["schema"] == TRACK_SCHEMA and track["routeKuid"] == ROUTE and
            digest(source) == track["sourceTrackSha256"] == TRACK_SHA, "Junction delta belongs to another track bank")
    knots = {point["id"]: point for point in track["knots"]}
    junctions = set(track["junctionIds"])
    rows = []
    for identity, branch in sorted(changes.items()):
        require(identity in junctions and type(branch) is int and branch in (0, 1), "Unsupported Highland junction edit")
        point = knots[identity]
        start, end = point["hptOffset"], point["hptOffset"] + point["bytes"]
        branch_at = start + MEMBER.size + 156
        require(0 <= start < end <= len(source) and end - start == MEMBER.size + 170 and branch_at == point["branchOffset"],
                "Invalid Highland junction record extent")
        record = source[start:end]
        header = MEMBER.unpack_from(record)
        ports = [struct.unpack_from("<IB", record, MEMBER.size + 20 + index * 34) for index in range(4)]
        group_sizes = sorted(Counter(group for span, group in ports if span != ABSENT).values())
        old = source[branch_at]
        require(header == (identity, b"xVkt", ABSENT, ABSENT, 170) and record[MEMBER.size:MEMBER.size + 4] == b"\x07\0\0\0" and
                group_sizes == [1, 2] and old == point["branch"] and digest(record) == point["sha256"],
                "Junction source record changed")
        if branch != old:
            rows.append(dict(knot=identity, before=old, after=branch, sourceRecordSha256=point["sha256"]))
    return dict(schema=DELTA_SCHEMA, routeKuid=ROUTE, sourceTrackSha256=TRACK_SHA, junctions=rows)


def apply_branch_delta(source, track, delta):
    changes = {row["knot"]: row["after"] for row in delta["junctions"]}
    require(delta == branch_delta(source, track, changes), "Unrecognized or noncanonical Highland junction delta")
    projected = {point["id"]: point["branch"] for point in track["knots"]}
    projected.update(changes)
    return projected


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("sources", "compound_proof", "output"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    result = project(args.sources, args.compound_proof)
    with args.output.open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(result, stream, separators=(",", ":"), ensure_ascii=False)
        stream.write("\n")
    print(f"Indexed {len(result['stretches'])} stretches, {len(result['knots'])} knots and {len(result['attachedActors'])} Trackside5 actors.")


if __name__ == "__main__":
    main()
