"""Read the source members of a Trainz 22 partitioned route without rewriting them."""

import argparse
from collections import Counter
from dataclasses import dataclass
from hashlib import sha256
import json
from pathlib import Path
import struct

from read_partitioned_classic_ground98 import read_partitions
from chump_read import decode_kuid, parse_chump


MEMBER = struct.Struct("<I4sIII")
ABSENT = 0xFFFFFFFF
END_MARKER = b"\xff" * 16
RULE_BANK_TRAILER = struct.pack("<6I", ABSENT, 16, 0xFEEDCEEB, 8, 0, ABSENT)
PROFILE_ACTOR = struct.Struct("<I4sI")
PROFILE_ACTOR_END = b"\xff" * 12


@dataclass(frozen=True)
class Row:
    tag: str
    kuid: tuple
    body: bytes
    member: str
    offset: int


def read_members(source, kind, domain):
    members = {}
    rows = {}
    for member in sorted(source.glob(f"mapfile_*.{kind}")):
        if member.stem == "mapfile_index":
            continue
        raw = member.read_bytes()
        if raw[:8] != struct.pack("<II", 8, domain):
            raise ValueError(f"Unsupported partition bank version or domain in {member.name}")
        offset = 8
        count = 0
        while not raw.startswith(END_MARKER, offset):
            identity, encoded_tag, low, high, extent = MEMBER.unpack_from(raw, offset)
            end = offset + MEMBER.size + extent
            if identity == ABSENT or identity in rows or not encoded_tag.isalnum() or extent < 4 or end > len(raw):
                raise ValueError(f"Invalid or repeated member at {member.name}:{offset}")
            rows[identity] = Row(encoded_tag.decode("ascii"), (low, high),
                                 raw[offset + MEMBER.size:end], member.name, offset)
            offset = end
            count += 1
        end_data = raw[offset + len(END_MARKER):]
        count_in_tail, = struct.unpack_from("<I", end_data)
        if len(end_data) != 4 + 12 * count_in_tail:
            raise ValueError(f"Unsupported partition resource trailer in {member.name}")
        members[member.name] = {"sha256": sha256(raw).hexdigest(), "count": count,
                                "resourceTrailerCount": count_in_tail}
    if not members or not rows:
        raise ValueError(f"No partition data for {kind}")
    return rows, members


def read_route(source, omitted=()):
    _, _, ground = read_partitions(source)
    links, trk = read_members(source, "trk", 2)
    knots, vtx = read_members(source, "vtx", 2)
    actors, obs = read_members(source, "obs", 12)

    endpoints = {}
    bridge_children = {}
    for identity, row in links.items():
        version, = struct.unpack_from("<I", row.body)
        if row.tag == "tSkt" and version == 13:
            bridge_prefix = 0
        elif row.tag == "rBkt" and version == 3 and row.body[4:8] == struct.pack("<I", 13):
            bridge_prefix = 4
        else:
            raise ValueError(f"Unsupported link {identity} in {row.member}")
        endpoints[identity] = struct.unpack_from("<II", row.body, bridge_prefix + 4)
        name_size, = struct.unpack_from("<I", row.body, bridge_prefix + 158)
        name_end = bridge_prefix + 162 + name_size
        fields_end = name_end + 8
        if name_size < 1 or fields_end > len(row.body) or row.body[name_end - 1] != 0:
            raise ValueError(f"Invalid spline name or trailing fields for link {identity}")
        if bridge_prefix:
            if fields_end == len(row.body):
                raise ValueError(f"Missing child table for bridge {identity}")
            child_count = row.body[fields_end]
            if fields_end + 1 + 12 * child_count != len(row.body):
                raise ValueError(f"Invalid child table extent for bridge {identity}")
            bridge_children[identity] = [struct.unpack_from("<III", row.body, fields_end + 1 + 12 * index)
                                         for index in range(child_count)]
        elif fields_end != len(row.body):
            raise ValueError(f"Invalid track extent for link {identity}")

    ports = {}
    for identity, row in knots.items():
        if row.tag != "xVkt" or row.body[:4] != struct.pack("<I", 7) or len(row.body) < 170:
            raise ValueError(f"Unsupported knot {identity} in {row.member}")
        ports[identity] = set(struct.unpack_from("<I", row.body, 20 + 34 * slot)[0]
                              for slot in range(4)) - {ABSENT}

    for identity, pair in endpoints.items():
        if any(identity not in ports.get(knot, ()) for knot in pair):
            raise ValueError(f"Link {identity} has no matching port on one of its endpoints")
    for identity, connected in ports.items():
        if any(identity not in endpoints.get(link, ()) for link in connected):
            raise ValueError(f"Knot {identity} has an unmatched link")
    reversed_children = 0
    for identity, children in bridge_children.items():
        if len({child for _, _, child in children}) != len(children):
            raise ValueError(f"Bridge {identity} repeats a child link")
        for first, last, child in children:
            if child not in links or links[child].tag != "tSkt" or {first, last} != set(endpoints[child]):
                raise ValueError(f"Bridge {identity} has an unmatched child link {child}")
            reversed_children += (first, last) != endpoints[child]

    indexes = {}
    for kind in ("trk", "vtx", "obs"):
        member = f"mapfile_index.{kind}"
        raw = (source / member).read_bytes()
        if raw[:4] != struct.pack("<I", 2):
            raise ValueError(f"Unsupported partition lookup table in {member}")
        indexes[member] = sha256(raw).hexdigest()

    omitted_actors = {}
    for key in omitted:
        if key in omitted_actors:
            raise ValueError(f"Repeated omission {key}")
        matching = []
        for identity, row in actors.items():
            low, high = row.kuid
            actual = ":".join(map(str, decode_kuid(struct.pack("<II", high, low))))
            if actual == key:
                matching.append({"identity": identity, "class": row.tag, "member": row.member,
                                 "offset": row.offset, "originalBodySha256": sha256(row.body).hexdigest()})
        if not matching:
            raise ValueError(f"Omission {key} has no placement in the supplied route")
        omitted_actors[key] = matching

    return {
        "groundPartitions": len(ground),
        "track": {"links": len(links), "knots": len(knots), "endpointReferences": 2 * len(links),
                  "bridgeChildren": sum(len(children) for children in bridge_children.values()),
                  "reversedBridgeChildren": reversed_children,
                  "linkClasses": dict(Counter(row.tag for row in links.values()))},
        "actors": {"count": len(actors), "classes": dict(Counter(row.tag for row in actors.values()))},
        "authorisedOmissions": omitted_actors,
        "members": trk | vtx | obs,
        "indices": indexes,
    }


def read_profile_rules(source):
    config = parse_chump((source / "config.chump").read_bytes())
    profile = (source / "profile.dat").read_bytes()
    envelope_version, extent, domain, reserved = struct.unpack_from("<4I", profile)
    end = 8 + extent
    if (envelope_version, domain, reserved) != (4, 8, 0) or not 20 <= end <= len(profile):
        raise ValueError("Expected a bounded rule bank in an authored profile4 envelope")
    rules = []
    offset = 16
    while not profile.startswith(RULE_BANK_TRAILER, offset):
        identity, marker, content, author, length = MEMBER.unpack_from(profile, offset)
        start = offset + MEMBER.size
        stop = start + length
        if marker != b"RVHB" or length < 24 or stop > end:
            raise ValueError(f"Invalid rule frame at profile offset {offset}")
        version, body_length = struct.unpack_from("<II", profile, start)
        if version != 6 or body_length != length - 8:
            raise ValueError(f"Unsupported rule version or size for identity {identity}")
        ruled = profile[start:stop]
        chump_at = ruled.find(b"ACS$", 8)
        if chump_at < 0 or chump_at + 16 > length:
            raise ValueError(f"Rule {identity} has no complete authored property envelope")
        extent, = struct.unpack_from("<I", ruled, chump_at + 12)
        properties = ruled[chump_at:chump_at + 16 + extent]
        if len(properties) != 16 + extent:
            raise ValueError(f"Rule {identity} properties extend past its owner")
        authored = parse_chump(properties)
        if not isinstance(authored, dict):
            raise ValueError(f"Invalid native rule properties for identity {identity}")
        rules.append({
            "id": identity,
            "kuid": decode_kuid(struct.pack("<II", author, content)),
            "offset": offset,
            "recordSha256": sha256(profile[offset:stop]).hexdigest(),
            "propertiesSha256": sha256(properties).hexdigest(),
            "propertyKeys": sorted(key for key in authored if not key.startswith("__")),
        })
        offset = stop
    if offset + len(RULE_BANK_TRAILER) != end or len({row["id"] for row in rules}) != len(rules):
        raise ValueError("Invalid authored profile rule-bank boundary or repeated identity")
    return {
        "kuid": config["kuid"],
        "mapKuid": config["map-kuid"],
        "profileSha256": sha256(profile).hexdigest(),
        "ruleBankSha256": sha256(profile[8:end]).hexdigest(),
        "remainingProfileBytes": len(profile) - end,
        "rules": rules,
    }


def read_profile_actor_overrides(source, route_actors):
    """Read profile OBS12 reference frames against the original route actor bank."""
    overrides, members = {}, {}
    for member in sorted(source.glob("profile_*.obs")):
        if member.stem == "profile_index":
            continue
        raw = member.read_bytes()
        if raw[:8] != struct.pack("<II", 8, 12) or raw[8:12] != b"\xff" * 4:
            raise ValueError(f"Unsupported profile OBS reference bank: {member.name}")
        cursor = 12
        count = 0
        while not raw.startswith(PROFILE_ACTOR_END, cursor):
            if cursor + PROFILE_ACTOR.size > len(raw):
                raise ValueError(f"Truncated profile actor header in {member.name}:{cursor}")
            identity, tag, length = PROFILE_ACTOR.unpack_from(raw, cursor)
            body_start = cursor + PROFILE_ACTOR.size
            body_end = body_start + length
            next_record = body_end + 4
            route = route_actors.get(identity)
            if (next_record > len(raw) or length == 0 or identity in overrides or route is None or
                    tag != route.tag.encode("ascii")):
                raise ValueError(f"Profile actor does not own an exact route reference: {member.name}:{cursor}")
            overrides[identity] = {
                "tag": route.tag, "member": member.name, "offset": cursor,
                "routeMember": route.member, "routeOffset": route.offset,
                "bodySha256": sha256(raw[body_start:body_end]).hexdigest(),
                "tailWord": struct.unpack_from("<I", raw, body_end)[0],
                "recordSha256": sha256(raw[cursor:next_record]).hexdigest(),
            }
            cursor = next_record
            count += 1
        trailer = raw[cursor + len(PROFILE_ACTOR_END):]
        if len(trailer) < 4 or len(trailer) != 4 + 12 * struct.unpack_from("<I", trailer)[0]:
            raise ValueError(f"Unsupported profile OBS resource trailer in {member.name}")
        members[member.name] = {"sha256": sha256(raw).hexdigest(), "count": count}
    if not members:
        raise ValueError("No profile OBS reference banks")
    return overrides, members


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("receipt", type=Path)
    parser.add_argument("--profile", type=Path)
    parser.add_argument("--profile-overrides", action="store_true",
                        help="Verify the session partition's original route-actor reference frames")
    parser.add_argument("--omit-missing", action="append", default=[], metavar="USER:CONTENT:REVISION",
                        help="Record an explicitly authorised omission, without altering the source placement")
    options = parser.parse_args()
    if options.profile_overrides and options.profile is None:
        parser.error("--profile-overrides requires --profile")
    receipt = read_route(options.source, options.omit_missing)
    if options.profile:
        receipt["profile"] = read_profile_rules(options.profile)
        config = parse_chump((options.source / "config.chump").read_bytes())
        if receipt["profile"]["mapKuid"] != config["kuid"]:
            raise ValueError("Profile comes from a different original route")
        if options.profile_overrides:
            actors, _ = read_members(options.source, "obs", 12)
            overrides, members = read_profile_actor_overrides(options.profile, actors)
            receipt["profile"]["actorOverrides"] = overrides
            receipt["profile"]["actorOverrideMembers"] = members
    with options.receipt.open("x", encoding="utf-8") as output:
        json.dump(receipt, output, indent=2)
        output.write("\n")
    print(json.dumps({key: receipt[key] for key in ("groundPartitions", "track", "actors")}))


if __name__ == "__main__":
    main()
