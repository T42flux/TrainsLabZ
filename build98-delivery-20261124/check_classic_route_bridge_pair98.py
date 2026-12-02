"""Replay an installed bridge and author independent wet and dry Classic bridge routes."""

import argparse
import json
from pathlib import Path
import struct
from tempfile import TemporaryDirectory
from types import SimpleNamespace

from build_external_route_splines98 import export_geometry, track_members
from check_classic_route_pair98 import SECOND, author_second, paint_folder
from check_classic_route_water98 import add_water
from classic_route_bridge_lanes98 import bind_bridge_lanes, verify_bridge_projection, wire_key
from normalize_local_route_track98 import ABSENT, HEADER, KNOT_TRAILERS, LINK_TRAILER
from prepare_authored_miniature_session98 import native_config, route_words, words
from prepare_classic_route_pair98 import prepare, read, sha, spline_roles, write_json


ROUTES = (
    dict(map="alder-bridge-water", route="978076:195991:1", profile="978076:195992:2",
         title="Alder Bridge Water", bridge="-1:100293:127", flags=0, height=-28,
         offsets=(2.5,), reversed=(True,), wet=True, start=(83.25, 149, 3.25), end=(142.75, 149, 3.25)),
    dict(map="birch-bridge-cut", route="978076:196001:4", profile="978076:196002:1",
         title="Birch Bridge Cut", bridge="-1:101159:127", flags=256, height=-6.5,
         offsets=(-2.5, 2.5), reversed=(False, False), wet=False, start=(176, 250, 4.5), end=(251, 250, 4.5)),
)
CARRIED = "-1:100395:127"
ROAD = "-1:100614:127"


def retained_bridge_replay(stock, route, scratch):
    bank = route / "authored_route.trk"
    source = bank.read_bytes()
    links, carried = track_members(source)
    roles, missing = spline_roles(stock, links)
    assert not missing, missing
    lanes, specs = bind_bridge_lanes(stock, source, links, carried, roles)
    out = scratch / "retained-projection"
    export_geometry(route / "native-source/route", bank, out, roles, bridge_lanes=lanes)
    handles, curves = read(out / "link_handles.json"), read(out / "curve_geometry.json")
    verify_bridge_projection(source, links, roles, lanes, handles, curves)
    reference = read(route / "source_bridge_specs.json")["specs"]
    assert specs == reference
    exact = {}
    for file in ("track.bin", "track_styles.bin", "bridges2.bin", "link_handles.json", "curve_geometry.json"):
        assert (out / file).read_bytes() == (route / file).read_bytes(), file
        exact[file] = sha(out / file)
    return dict(sourceSha256=sha(bank), parents=len(carried), lanes=len(lanes), specs=len(specs), handles=len(links), exact=exact)


def native_track(case, *, wrong_lane=False):
    links, knots = [], []

    def frame(identity, name, content, owner, payload):
        return struct.pack("<I4sIII", identity, name, content, owner, len(payload)) + payload

    def point(identity, link, side, coordinates):
        data = struct.pack("<Ihh3f", 3, 0, 0, *coordinates)
        data += struct.pack("<IB", link, side) + struct.pack("<IB", ABSENT, 0) * 3 + bytes(1)
        knots.append(frame(identity, b"xVkt", 0, 0, data))

    def stretch(identity, directed, start, end, style=CARRIED):
        author, content = route_words(style)
        links.append(frame(identity, b"tSkt", content, author, words(6, *directed, content, author, 272) + bytes(5)))
        point(directed[0], identity, 0, start)
        point(directed[1], identity, 1, end)

    parent, start_id, end_id = 70, 901, 904
    point(start_id, parent, 0, case["start"])
    point(end_id, parent, 1, case["end"])
    children = []
    for i, (offset, reverse) in enumerate(zip(case["offsets"], case["reversed"], strict=True)):
        near, far, child = 908 + 10 * i, 913 + 10 * i, 83 + i * 11
        start, end = tuple((x, y + offset, z) for x, y, z in (case["start"], case["end"]))
        if reverse:
            stretch(child, (far, near), end, start)
        else:
            stretch(child, (near, far), start, end)
        children.append((near, far, child))
    # A separate ordinary stretch with the same style is not owned by the deck.
    start, end = tuple((x, y + case["offsets"][-1] + .5, z) for x, y, z in (case["start"], case["end"]))
    stretch(139, (935, 940), start, end)
    if not case["wet"]:
        stretch(150, (945, 949), (159, 274, 0), (254, 274, 0), ROAD)
    saved = [(935, far, child) if wrong_lane and i == 0 else (near, far, child)
             for i, (near, far, child) in enumerate(children)]
    author, content = route_words(case["bridge"])
    body = words(3, 6, start_id, end_id, content, author, case["flags"]) + bytes(5) + bytes([len(saved)])
    body += b"".join(words(*lane) for lane in saved)
    links.insert(0, frame(parent, b"rBkt", content, author, body))
    data = HEADER + b"".join(links) + LINK_TRAILER + b"".join(knots) + KNOT_TRAILERS[True]
    return data, parent, children


def authored_pair(root, stock, paint, materials, case):
    root.mkdir()
    route, session, environment = (root / name for name in ("route", "profile", "environment.json"))
    author_second(route, session, environment)
    route_title = case["title"]
    (route / "config.chump").write_bytes(native_config("map", case["route"], route_title, "Independent bridge route."))
    (session / "config.chump").write_bytes(native_config(
        "profile", case["profile"], f"{route_title} Inspection", "Independently authored route session.", case["route"]))
    lights = read(environment)
    lights["map"] = case["map"]
    write_json(environment, lights)
    x, y, z = ((start + end) * .5 for start, end in zip(case["start"], case["end"], strict=True))
    bookmark = (route / "mapfile.bmk").read_bytes()
    (route / "mapfile.bmk").write_bytes(bookmark[:12] + struct.pack("<2h6f", 0, 0, x, y, z, 75, 1.8, 0) + bookmark[40:])
    colour, cells = add_water(route, "-1:6342:127", dry=not case["wet"])
    clean, parent, children = native_track(case)
    track = route / "mapfile.trk"
    options = SimpleNamespace(output=root / "converted", map_source=route, profile_source=session,
                              environment=environment, map_id=case["map"], assets=stock,
                              track_materials=materials, paint_source=[paint], config_source=[])
    bad, _, _ = native_track(case, wrong_lane=True)
    track.write_bytes(bad)
    try:
        prepare(options)
    except ValueError as error:
        assert "mismatched lane" in str(error) and not options.output.exists(), str(error)
    else:
        raise AssertionError("Malformed saved lane was admitted")

    track.write_bytes(clean)
    package = prepare(options)
    bank = options.output / "scene" / "maps" / case["map"]
    assert (bank / "native-source/route/mapfile.trk").read_bytes() == clean
    assert (bank / "authored_route.trk").read_bytes() == clean
    manifest = read(bank / "manifest.json")
    assert (manifest.get("roads") == "roads.bin") == (not case["wet"])
    assert all(name not in manifest for name in ("structures", "fences", "wires", "trees", "other"))
    spec_file = bank / "source_bridge_specs.json"
    assert manifest["externalBridgeSpecs98"]["manifestSha256"] == sha(spec_file)
    specs = read(spec_file)
    packed = wire_key(case["bridge"])
    assert specs["routes"] == {case["map"]: sha(track)} and set(specs["specs"]) == {packed}
    height_word, = struct.unpack("<I", struct.pack("<f", case["height"]))
    assert specs["specs"][packed]["heightBits"] == height_word
    curves = read(bank / "curve_geometry.json")
    matches = curves["bridgeMatches"]
    assert [row["rail"] for row in matches] == [child for _, _, child in children]
    assert all(row["bridge"] == parent for row in matches)
    for row, offset in zip(matches, case["offsets"], strict=True):
        assert row["offsetA"] == row["offsetB"] == [0, 0, -offset]
    assert 139 not in {row["rail"] for row in matches}
    assert read(bank / "water.json")["cells"] == cells
    assert read(bank / "water.json")["color"] == colour
    lane_oracle = [dict(handle=child, offset=offset, reversed=reverse, start=near, end=far)
                   for (near, far, child), offset, reverse in zip(children, case["offsets"], case["reversed"], strict=True)]
    expected = dict(map=case["map"], parent=parent, kuid=packed, height=case["height"],
                    carried=wire_key(CARRIED), lanes=lane_oracle, start=case["start"], stop=case["end"],
                    authoredTrack=sha(track), bridgeFile=sha(bank / "bridges2.bin"), waterCells=len(cells),
                    roadStyle=None if case["wet"] else wire_key(ROAD),
                    scene=package["sceneSha256"])
    write_json(root / "bridge-proof.json", expected)
    return expected


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("stock", "retained", "output"):
        parser.add_argument(name, type=Path)
    options = parser.parse_args()
    options.output.mkdir()
    with TemporaryDirectory(dir=options.output) as directory:
        original = retained_bridge_replay(options.stock, options.retained, Path(directory))
    materials = options.output / "track-materials.json"
    write_json(materials, read(options.stock / "maps/usa-city-and-country/manifest.json")["trackMaterials"])
    paint = options.output / "paint"
    paint_folder(paint, SECOND)
    author = [authored_pair(options.output / case["map"], options.stock, paint, materials, case) for case in ROUTES]
    write_json(options.output / "result.json", dict(retained=original, authored=author))
    print(json.dumps(dict(retained=original, authored=author), indent=2))


if __name__ == "__main__":
    main()
