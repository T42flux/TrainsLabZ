"""Create an original single-board scene for the prepared runtime admission checks."""

import argparse
import json
from pathlib import Path
import struct

from build_route_catalogues98 import main as build_catalogues
from normalize_local_route_track98 import ABSENT, HEADER, KNOT_TRAILERS, LINK_TRAILER
from prepare_external_route_geometry98 import native_inputs
from prepare_partitioned_surveyor_ground98 import GROUND_ENTRY, TILE_BYTES
from prepare_runtime_scene_package98 import prepare
from read_legacy_route_obs98 import HEADER as OBS_HEADER, TRAILER as OBS_TRAILER
from stage_prepared_classic_playtest98 import sha


def write(path, value):
    path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")


def write_native_banks(route, full_track_trailer=False, paint=None, track_user=(1 << 25) - 1):
    source = route / "native-source" / "route"
    source.mkdir(parents=True)
    obs = source / "mapfile.obs"
    obs.write_bytes(OBS_HEADER + OBS_TRAILER)
    ground = source / "mapfile.gnd"
    # A flat 76 x 76 ground grid with no water. Its minimap is flat green.
    if paint is None:
        ground_vertices = bytes(8) + b"\xff\0\0\0\0" * (76 * 76)
    else:
        user, content = paint
        ground_vertices = struct.pack("<IfIII", 1, 76 * 76, content, user, 0)
        ground_vertices += b"\xfe\0\0" * (76 * 76)
    start = 8 + GROUND_ENTRY.size
    directory = b"GND\x0e" + struct.pack("<I", 1) + GROUND_ENTRY.pack(0, 0, b"sceS", start, start + len(ground_vertices))
    ground.write_bytes(directory + ground_vertices + b"\x80\x03" * (TILE_BYTES // 2))
    write(route / "import_coverage.json", {"sourceHashes": {
        "mapfile.obs": sha(obs), "mapfile.gnd": sha(ground)
    }})

    handle, a, b = 1, 2, 3
    link = struct.pack("<6I", 6, a, b, 0, 0, 0) + bytes(5)
    def frame(identity, tag, content, packed_user, payload):
        return struct.pack("<I4sIII", identity, tag, content, packed_user, len(payload)) + payload
    def knot(identity, x, port_type):
        position = struct.pack("<Ihh3f", 3, 0, 0, x, 310., 0.2)
        ports = struct.pack("<IB", handle, port_type) + struct.pack("<IB", ABSENT, 0) * 3
        return frame(identity, b"xVkt", 0, 0, position + ports + bytes(1))

    track = HEADER + frame(handle, b"tSkt", 15, track_user, link) + LINK_TRAILER
    track += knot(a, 150., 0) + knot(b, 450., 1) + KNOT_TRAILERS[full_track_trailer]
    (source / "mapfile.trk").write_bytes(track)
    (route_descriptor, route_bytes), (ground_descriptor, ground_bytes) = native_inputs(source)
    for stem, descriptor, payload in (("authored_route", route_descriptor, route_bytes),
                                      ("authored_terrain", ground_descriptor, ground_bytes)):
        del descriptor["originalSource"]
        (route / descriptor["file"]).write_bytes(payload)
        write(route / f"{stem}.json", descriptor)
    track_digest = route_descriptor["sha256"]
    write(route / "curve_geometry.json", {"paths": {str(handle): [0, 1]}})
    write(route / "link_handles.json", dict(format="TLK1", source_sha256_16=track_digest[:16], links=[
        dict(handle=handle, class_="rail", kind="tSkt", knotA=a, knotB=b, kuid="-1:15",
             a=[150., 0.2, -310.], b=[450., 0.2, -310.], lengthM=300.)
    ]))


def make(root, stock, full_track_trailer=False, paint=None, track_user=(1 << 25) - 1):
    stock_map = stock / "maps" / "usa-city-and-country" / "manifest.json"
    material_ids = json.loads(stock_map.read_bytes())["trackMaterials"]
    map_id = "miniature-import-yard"
    kuid = "971234:200001:0"
    route = root / "source" / "maps" / map_id
    route.mkdir(parents=True)
    manifest = route / "manifest.json"
    write(manifest, dict(id=map_id, name="Miniature Import Yard", sourceRoute=dict(kuid=kuid, revision=0),
                         routePreparationOnly98=True, terrain="terrain.bin", track="track.bin",
                         scenery="scenery.bin", consists="consists.bin", trackMaterials=material_ids,
                         splineClasses={"rail": {"stylesFile": "track_styles.bin"}}))
    light_key = [0.0, 0.82, 0.85, 0.94, 1.0, 0.25, 0.29, 0.37, 1.0,
                 0.0, 0.0, 0.0, 0.0, 0.0, 0.85, 0.91, 0.97, 1.0,
                 0.36, 0.58, 0.81, 1.0, 0.57, 0.66, 0.77, 1.0]
    light_words = list(struct.unpack("<26I", struct.pack("<26f", *light_key)))
    environment = root / "world-environment.json"
    write(environment, dict(schema="trainzlab-route-world-environment/1", map=map_id,
                            latitude=32.5, lightingKeyWords=[light_words]))
    with (route / "terrain.bin").open("xb") as terrain:
        for z in range(73):
            for x in range(73):
                terrain.write(struct.pack("<9f", x * 10, 0, -z * 10, 0, 1, 0, 0.35, 0.52, 0.36))
        for z in range(72):
            for x in range(72):
                corner = z * 73 + x
                terrain.write(struct.pack("<6I", corner, corner + 1, corner + 73,
                                          corner + 1, corner + 74, corner + 73))
    (route / "track.bin").write_bytes(b"TLTR" + struct.pack("<2I6f4I", 4, 2, 150, 0.2, -310,
                                                            450, 0.2, -310, 1, 0, 1, 0))
    (route / "track_styles.bin").write_bytes(b"HLST" + struct.pack("<4Ii", 1, 0, 2, 15, -1))
    (route / "consists.bin").write_bytes(b"TLCP" + struct.pack("<4I", 2, 0, 0, 0))
    write_native_banks(route, full_track_trailer, paint, track_user)
    empty_configs = root / "authored-configs"
    empty_configs.mkdir()
    build_catalogues(["--assets", str(root / "source"), "--map", map_id,
                      "--configs", str(empty_configs), "--world-environment", str(environment)])
    catalogues = route / "route-catalogues.json"
    declaration = json.loads(catalogues.read_bytes())
    for kind in ("trackDirection", "trackTriggerRanges", "junctionTriggerRanges", "signalAdmission", "worldEnvironment"):
        if kind not in declaration["catalogues"]:
            raise ValueError(f"The production builder did not publish {kind}")
    if declaration["pending"]:
        raise ValueError(f"The miniature has unadmitted catalogue rows: {declaration['pending']}")
    def read(relative):
        return json.loads((route / relative).read_bytes())

    scripts = read("trackside_scripts.json")
    if scripts["objects"] != [] or scripts["track_sha256"] != sha(route / "track.bin"):
        raise ValueError("The generated script bank does not pin the miniature's empty script membership")
    track_direction = read("catalogues/track-direction.json")["maps"][map_id]
    if track_direction["records"] != 0 or track_direction["instances"] != [] or any(
            sha(route / name) != digest for name, digest in track_direction["ledger"].items()):
        raise ValueError("The generated Trackside bank does not pin the miniature's empty membership")
    for name in ("track-trigger-ranges", "junction-trigger-ranges"):
        triggers = read(f"catalogues/{name}.json")["maps"][map_id]
        if triggers["rows"] != [] or any(sha(route / leaf) != digest for leaf, digest in triggers["inputs"].items()):
            raise ValueError(f"The generated {name} bank does not pin the miniature's empty membership")
    signals = read("catalogues/signal-admission.json")
    if signals["instances"][map_id] != {} or read("speedboards.json")["objects"] != []:
        raise ValueError("An empty native source produced signal or restriction rows")
    plan = root / "plan.json"
    write(plan, dict(schema="trainzlab-classic-playtest-input/1", assets="source", map=map_id, kuid=kuid,
                     mapSha256=sha(manifest), cataloguesSha256=sha(catalogues), sidecars={}, localFreeDrive=True))
    inbox = root / "state" / "UserData" / "editing" / "kuid-inbox" / "prepared-scenes"
    inbox.mkdir(parents=True)
    return prepare(plan, inbox / "miniature")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    parser.add_argument("--stock", type=Path, required=True, help="Verified stock TrainzResources for rail material IDs")
    args = parser.parse_args()
    print(json.dumps(make(args.root, args.stock)))
