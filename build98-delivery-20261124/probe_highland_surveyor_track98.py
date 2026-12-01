"""Read back the Highland Surveyor projection and replay source-pinned junction edits."""

import argparse
from collections import Counter
from copy import deepcopy
import json
from pathlib import Path
import struct

from prepare_highland_surveyor_track98 import apply_branch_delta, branch_delta, digest, hpt_members, project, require


def verify(live, compound, retained_owners, manifest):
    checks = []

    def check(label, condition):
        require(condition, label)
        checks.append(label)

    def refusal(label, read):
        try:
            read()
        except ValueError as error:
            errors[label] = str(error)
            checks.append(label)
        else:
            raise ValueError(f"Accepted {label}")

    errors = {}
    raw_manifest = manifest.read_bytes()
    track = json.loads(raw_manifest)
    check("repeatable source projection", track == json.loads(json.dumps(project(live, compound))))
    source = live / "highland-trs22-map-source"
    original = (live / "highland-trs22-track-graph-r1/authored_route.trk").read_bytes()
    source_members = {name: (source / name).read_bytes() for name in track["members"]}
    replay = bytearray(original[:12])
    for name, member in source_members.items():
        ascii_name = name.encode("ascii")
        replay.extend(struct.pack("<II", len(ascii_name), len(member)) + ascii_name + member)
    check("all ten original partitions and indexes reconstruct HPT1 byte for byte", replay == original)

    def row_bytes(row):
        start = row["memberOffset"]
        data = source_members[row["member"]][start:start + row["bytes"]]
        at = row["hptOffset"]
        require(data == original[at:at + len(data)] and struct.unpack_from("<I", data)[0] == row["id"] and
                digest(data) == row["sha256"] and len(data) == struct.unpack_from("<I", data, 16)[0] + 20,
                "A source record has the wrong domain, extent or bytes")
        return data

    links = {row["id"]: row for row in track["stretches"]}
    points = {row["id"]: row for row in track["knots"]}
    cross_sector = 0
    child_counts = Counter()
    for row in links.values():
        data = row_bytes(row)
        bridge = row["tag"] == "rBkt"
        at = 24 if bridge else 20
        body = data[at:]
        first, last = struct.unpack_from("<II", body, 4)
        require(data[4:8] == row["tag"].encode("ascii") and struct.unpack_from("<I", body)[0] == 13 and
                row["v13Offset"] == row["hptOffset"] + at and [first, last] == row["endpoints"] and
                list(struct.unpack_from("<6I", body, 42)) == row["savedDirectionWords"] and
                list(struct.unpack_from("<12I", body, 66)) == row["coefficientWords"] and
                struct.unpack_from("<I", body, 114)[0] == row["lengthBits"] and
                row["curveSector"] == points[first]["coordinateWords"][0], "A v13 curve field differs")
        cross_sector += row["curveSector"] != points[last]["coordinateWords"][0]
        owner, name_len = struct.unpack_from("<II", body, 154)
        require(row["name"].encode("utf-8") + b"\0" == body[162:162 + name_len] and
                owner == (0xFFFFFFFF if row["compoundActor"] is None else row["compoundActor"]), "A v13 named owner differs")
        if bridge:
            require(struct.unpack_from("<I", data, 20)[0] == 3, "Bridge wrapper differs")
            packed = body[171 + name_len:]
            children = row["children"]
            require(len(children) == body[170 + name_len] and
                    b"".join(struct.pack("<III", child["start"], child["end"], child["id"]) for child in children) == packed,
                    "Carried link source order or raw endpoint direction differs")
            for child in children:
                endpoints = links[child["id"]]["endpoints"]
                require(links[child["id"]]["tag"] == "tSkt" and endpoints[::(-1 if child["reversed"] else 1)] ==
                        [child["start"], child["end"]], "A typed child does not join its preserved curve")
                child_counts["reversed" if child["reversed"] else "forward"] += 1
    check("1,067 exact v13 cubic, direction and length fields across 49 cross-sector spans", len(links) == 1067 and cross_sector == 49)
    check("78 typed bridges retain 94 forward and 43 reversed child joins", sum("children" in row for row in links.values()) == 78 and
          child_counts == {"forward": 94, "reversed": 43})

    for row in points.values():
        data = row_bytes(row)
        body = data[20:]
        require(data[4:8] == b"xVkt" and struct.unpack_from("<I", body)[0] == 7 and
                row["v7Offset"] + 156 == row["branchOffset"] == row["hptOffset"] + 176 and body[156] == row["branch"] and
                row["coordinateWords"] == list(struct.unpack_from("<4I", body, 4)) and
                row["ports"] == [list(struct.unpack_from("<IBB", body, 20 + index * 34)) for index in range(4)],
                "A v7 knot coordinate, slot or branch differs")
    check("1,149 exact knots retain 4,596 ordered port slots and 512 overlapping track IDs", len(points) == 1149 and
          len(points.keys() & links.keys()) == 512 and sum(len(row["ports"]) for row in points.values()) == 4596)
    check("odd numbered authored route stretches retain route ownership", sum(row["id"] & 1 for row in links.values()) == 527 and
          all(row["routeBank"] for row in list(links.values()) + list(points.values())))
    check("23 named stretches and 32 extended knots bind five compound actors", Counter(row["compoundActor"] for row in links.values()
          if row["compoundActor"] is not None) == {40: 6, 135: 8, 136: 3, 2194: 3, 3876: 3} and
          Counter(row["compoundActor"] for row in points.values() if row["compoundActor"] is not None) ==
          {40: 8, 135: 10, 136: 4, 2194: 5, 3876: 5})

    saved = json.loads(retained_owners.read_bytes())["instances"]
    attachments = {row["actor"]: row for row in track["attachedActors"]}
    obs = {name: (source / name).read_bytes() for name in track["sourceObsMembers"]}
    for row in saved:
        actor = attachments[row["recordId"]]
        actual_point = struct.unpack_from("<IIB", obs[actor["obsMember"]], actor["obsCoordinateOffset"])
        expected = (row["resolvedHandle"], row["distanceWord"], row["facingByte"])
        require(actual_point == expected == (actor["span"], actor["distanceBits"], actor["facing"]) and
                actor["obsRecordOffset"] == row["sourceOffset"] and actor["obsMember"] == row["native_source_member"][6:] and
                actor["tracksideSha256"] == row["frameSha256"] and links[actor["span"]]["sha256"] == actor["spanSha256"],
                "A physical Trackside5 coordinate differs from its exact span owner")
    check("392 physical trackside frame joins across 234 original spans", len(saved) == len(attachments) == 392 and
          len({row["span"] for row in attachments.values()}) == 234)

    profile_points = json.loads((live / "highland-steaming-chips-points-r518.json").read_bytes())["points"]
    check("all 76 independently retained profile branch references match route source", set(map(int, profile_points)) ==
          set(track["junctionIds"]) and all(row["profile"] == row["route"] == points[int(key)]["branch"]
          for key, row in profile_points.items()))
    selected = {}
    for key in track["junctionIds"]:
        selected.setdefault(points[key]["member"], key)
    edits = {key: 1 - points[key]["branch"] for key in selected.values()}
    delta = branch_delta(original, track, edits)
    reopened = apply_branch_delta(original, track, json.loads(json.dumps(delta)))
    original_branches = {key: row["branch"] for key, row in points.items()}
    check("edit and reopen one junction in each sector", len(edits) == 4 and reopened == original_branches | edits and
          all(reopened[key] != original_branches[key] for key in edits))
    check("undo returns exact source branches and all HPT1 bytes", apply_branch_delta(original, track, branch_delta(original, track, {})) ==
          original_branches and original == replay and digest(original) == track["sourceTrackSha256"])
    refusal("truncated HPT1 member", lambda: hpt_members(original[:-1]))
    refusal("delta based on foreign source", lambda: apply_branch_delta(original[:-1], track, delta))
    refusal("branch edit at a terminal", lambda: branch_delta(original, track, {next(iter(points.keys() - set(track["junctionIds"]))): 1}))
    refusal("invalid branch value", lambda: branch_delta(original, track, {next(iter(edits)): 2}))
    damaged = deepcopy(delta)
    damaged["junctions"][0]["sourceRecordSha256"] = "0" * 64
    refusal("altered delta provenance", lambda: apply_branch_delta(original, track, damaged))
    return dict(passed=True, checks=checks, refusals=errors, manifestSha256=digest(raw_manifest),
                routeTrackSha256=track["sourceTrackSha256"], authoredMembers=len(source_members),
                stretches=len(links), knots=len(points), actors=len(attachments), junctionEdits=delta["junctions"])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("sources", "compound_proof", "retained_owners", "projection", "receipt"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    result = verify(args.sources, args.compound_proof, args.retained_owners, args.projection)
    with args.receipt.open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(result, stream, indent=2)
        stream.write("\n")
    print(f"Passed {len(result['checks'])} Highland source-track checks.")


if __name__ == "__main__":
    main()
