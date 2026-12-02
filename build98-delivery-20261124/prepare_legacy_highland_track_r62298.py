"""Project the older Highland track bank using its installed Classic styles."""

import argparse
from collections import Counter
from pathlib import Path
import struct
from tempfile import TemporaryDirectory

from build_external_route_splines98 import export_geometry, track_members, validate_trk
from prepare_legacy_highland_ground_r62298 import GROUND_SHA, KUID, MAP, TRACK_SHA
from stage_highland_scene_preparation98 import digest, read, write


CLASS_FILES = {"rail": "track", "road": "roads", "fence": "fences", "wire": "wires", "trees": "trees", "other": "other"}


def installed_roles(assets, links, carried):
    catalogue = assets / "catalog"
    sources, specs, roles = {}, {}, {}
    for root in (catalogue, catalogue / "surveyor-splines98"):
        styles = read(root / "spline_assets.json")
        archive = read(root / "source_bridge_specs.json")["specs"]
        for key, entry in styles.items():
            sources.setdefault(key, (root, entry, archive.get(key)))

    for wire, count in Counter(key for _, key in links.values()).items():
        key, revision = wire.rsplit(":", 1)
        if revision != "127" or not key.startswith("-") or key not in sources:
            raise ValueError(f"No installed Classic spline owner for {wire}")
        root, entry, spec = sources[key]
        cfg = entry["configSummary"]
        kind = entry["class"]
        if not entry["meshes"] or kind not in (*CLASS_FILES, "bridge"):
            raise ValueError(f"The spline owner lacks supported renderer meshes for {wire}")
        evidence = "installed original mesh and authored config"
        if kind == "bridge":
            if spec is None or spec["kind"] != "bridge":
                raise ValueError(f"No admitted physical BridgeSpec for {wire}")
            specs[key] = {**spec, "wireKuid": wire, "bindingKuid": wire}
            evidence = "original saved bridge ownership with installed BridgeSpec"
        roles[wire] = dict(bindingKuid=wire, spanCount=count, status="readable-config",
                           role=kind, roleEvidence=evidence, config=cfg, bridgeChildIds=[],
                           source=(root / "spline_assets.json").relative_to(assets).as_posix())

    for parent, children in carried.items():
        wire = links[parent][1]
        owner = roles[wire]
        if owner["role"] != "bridge" or not children:
            raise ValueError(f"Unadmitted physical bridge {parent}")
        owner["bridgeChildIds"].append(dict(parent=parent, children=children,
                                          childResources=[links[child][1] for child in children]))
    return roles, specs


def saved_bridge_lanes(raw, carried):
    _, frames = validate_trk(raw)
    stretches = {identity: struct.unpack_from("<II", raw, offset + 20)
                 for tag, offset, identity in frames if tag == "tSkt"}
    lanes = {}
    for tag, offset, parent in frames:
        if tag != "rBkt":
            continue
        name_length, = struct.unpack_from("<I", raw, offset + 45)
        at = offset + 49 + name_length
        children = []
        for index in range(raw[at]):
            start, finish, child = struct.unpack_from("<III", raw, at + 1 + index * 12)
            own_start, own_finish = stretches[child]
            if child in lanes or {start, finish} != {own_start, own_finish}:
                raise ValueError(f"Bridge {parent} has a repeated or mismatched lane {child}")
            lanes[child] = (parent, (start, finish) == (own_finish, own_start))
            children.append(child)
        if children != carried[parent]:
            raise ValueError(f"Bridge {parent} child order changed")
    return lanes


def verify_projection(target, raw, links, carried, lanes):
    _, frames = validate_trk(raw)
    handles = read(target / "link_handles.json")
    geometry = read(target / "curve_geometry.json")
    if handles["source_sha256_16"].lower() != TRACK_SHA[:16] or handles["unbound"]:
        raise ValueError("Projected handles do not identify the exact source bank")
    rows = {row["handle"]: row for row in handles["links"]}
    if set(rows) != set(links) or set(geometry["paths"]) != set(map(str, links)):
        raise ValueError("Projection lost an authored handle")
    for tag, offset, identity in frames:
        if tag == "xVkt":
            continue
        row = rows[identity]
        a, b = struct.unpack_from("<II", raw, offset + (20 if tag == "tSkt" else 24))
        wire = links[identity][1]
        if (row["kind"], row["kuid"], row["record_off"], row["knotA"], row["knotB"]) != (
                tag, wire.rsplit(":", 1)[0], offset, a, b):
            raise ValueError(f"Projected link identity differs for {identity}")
    matched = {row["rail"]: row["bridge"] for row in geometry["bridgeMatches"]}
    if {child: parent for child, (parent, _) in lanes.items()} != matched or len(geometry["bridgeMatches"]) != len(lanes):
        raise ValueError("Port projection selected a bridge lane outside the exact original child records")
    for match in geometry["bridgeMatches"]:
        parent, reverse = lanes[match["rail"]]
        first, last = ("b", "a") if reverse else ("a", "b")
        deck, rail = rows[parent], rows[match["rail"]]
        offset_a = [a - b for a, b in zip(rail["a"], deck[first], strict=True)]
        offset_b = [a - b for a, b in zip(rail["b"], deck[last], strict=True)]
        if match["offsetA"] != offset_a or match["offsetB"] != offset_b:
            raise ValueError(f"Bridge {parent} has a reversed or misplaced projected lane")
    if len(rows) != 1117 or len(carried) != 78 or len(lanes) != 137:
        raise ValueError("Unexpected Highland source topology")
    return Counter(row["class_"] for row in rows.values())


def prepare(ground, assets, output):
    if output.exists():
        raise FileExistsError("Choose a new track component destination")
    source = ground / "native-source" / "route"
    track = ground / "authored_route.trk"
    if digest(track) != TRACK_SHA or digest(source / "mapfile.gnd") != GROUND_SHA:
        raise ValueError("Track and terrain must come from the exact older Highland bank")
    raw = track.read_bytes()
    links, carried = track_members(raw)
    roles, specs = installed_roles(assets, links, carried)
    lanes = saved_bridge_lanes(raw, carried)

    with TemporaryDirectory(dir=output.parent, prefix=".legacy-highland-track-") as scratch:
        target = Path(scratch) / MAP
        export_geometry(source, track, target, roles, bridge_lanes=lanes)
        counts = verify_projection(target, raw, links, carried, lanes)
        write(target / "source_bridge_specs.json",
              dict(schema="source-bridge-specs/1", routes={MAP: TRACK_SHA}, specs=specs))
        classes = {role: {"file": name + ".bin", "stylesFile": name + "_styles.bin"}
                   for role, name in CLASS_FILES.items()}
        fields = dict(id=MAP, sourceRoute={"kuid": KUID, "config": "native-source/route"},
                      connectorPolicy="explicit", linkVerdicts=[], splineIdentityModel="record-prefix",
                      bridges2="bridges2.bin", linkHandles="link_handles.json", splineClasses=classes,
                      externalBridgeSpecs98={"manifestSha256": digest(target / "source_bridge_specs.json")})
        fields.update({name: classes[role]["file"] for role, name in CLASS_FILES.items()})
        write(target / "track_scene_fragment.json", fields)
        files = {file.name: digest(file) for file in sorted(target.iterdir())}
        write(target / "track_scene_receipt.json", dict(
            schema="trainzlab-classic-scene-track/1", route=MAP, mapKuid=KUID,
            authoredTrackSha256=TRACK_SHA, handles=sum(counts.values()), classes=counts,
            styleCount=len(roles), bridgeSpans=len(carried), bridgeChildrenCompared=len(lanes),
            reversedBridgeChildren=sum(reverse for _, reverse in lanes.values()),
            bridgeSpecs=len(specs), members=files,
        ))
        target.rename(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("ground", type=Path)
    parser.add_argument("assets", type=Path)
    parser.add_argument("output", type=Path)
    options = parser.parse_args()
    prepare(options.ground, options.assets, options.output)
