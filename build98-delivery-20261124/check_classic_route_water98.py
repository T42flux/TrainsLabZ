"""Compare known route water and convert a separate authored wet map and profile."""

import argparse
import json
from pathlib import Path
import struct
from tempfile import TemporaryDirectory
from types import SimpleNamespace

from check_classic_route_pair98 import SECOND, author_second, paint_folder
from prepare_authored_miniature_session98 import route_words, words
from prepare_classic_route_pair98 import prepare, prepare_water, read, read_config, sha, write_json
from prepare_runtime_scene_miniature98 import GROUND_ENTRY


def add_water(route, key, *, duplicate=False, dry=False):
    path = route / "mapfile.gnd"
    old = path.read_bytes()
    count, = struct.unpack_from("<I", old, 4)
    colour = [.125, .625, .375, .75]
    header = words(0xffffffff, 1, 1) + bytes(16 + 104 + 16) + struct.pack("<4f", *colour)
    owner, content = route_words(key)
    header += words(content, owner)
    index = bytearray(old[:8])
    blocks = bytearray()
    expected = []
    for i in range(count):
        h, v, tag, start, mini = GROUND_ENTRY.unpack_from(old, 8 + GROUND_ENTRY.size * i)
        end = GROUND_ENTRY.unpack_from(old, 8 + GROUND_ENTRY.size * (i + 1))[3] if i + 1 < count else len(old)
        assert old[start+16:start+20] == words(0)
        cells = [(4, 7, .375 + i), (5, 7, .375 + i)]
        if duplicate:
            cells[1] = cells[0]
        if dry:
            cells = []
        water = words(len(cells)) + b"".join(struct.pack("<hhf", *row) for row in cells)
        body = old[start:start+16] + water + old[start+20:end]
        offset = 8 + count * GROUND_ENTRY.size + len(header) + len(blocks)
        index += GROUND_ENTRY.pack(h, v, tag, offset, offset + mini-start + len(water)-4)
        blocks += body
        expected.extend(dict(boardH=h, boardV=v, h=x, v=y, height=z) for x,y,z in cells)
    path.write_bytes(index + header + blocks)
    return colour, expected


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stock", type=Path)
    parser.add_argument("installed", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    out = args.output
    out.mkdir()
    cases = []
    with TemporaryDirectory(dir=out) as temp:
        scratch = Path(temp)
        for name in ("highland-valley-industries-legacy", "northbay-county-ts10"):
            original = args.installed / "maps" / name
            source = original / "native-source/route"
            target = scratch / name
            target.mkdir()
            cfg = read_config("config.chump", (source / "config.chump").read_bytes())
            prepare_water(source, cfg, args.stock, target, [], scratch)
            actual, prior = read(target/"water.json"), read(original/"water.json")
            assert all(actual[key] == prior[key] for key in actual)
            assert sha(target/"water_opacity.png") == sha(original/"water_opacity.png")
            cases.append(dict(route=name, fields=list(actual), cells=actual["cellCount"],
                              source=actual["sourceSha256"], opacity=sha(target/"water_opacity.png")))
    route, profile, environment = out/"wet-route", out/"wet-profile", out/"environment.json"
    author_second(route, profile, environment)
    dry = (route/"mapfile.gnd").read_bytes()
    materials, paint = out/"track-materials.json", out/"paint"
    write_json(materials, read(args.stock/"maps/usa-city-and-country/manifest.json")["trackMaterials"])
    paint_folder(paint, SECOND)
    options = SimpleNamespace(output=out/"converted", map_source=route, profile_source=profile,
                              environment=environment, map_id=SECOND["map"], assets=args.stock,
                              track_materials=materials, paint_source=[paint], config_source=[])
    for key, duplicate, reason in (("987654:123456:1", False, "Missing exact water material"),
                                   ("-1:6342:127", True, "Duplicate native water cell")):
        (route/"mapfile.gnd").write_bytes(dry)
        add_water(route, key, duplicate=duplicate)
        try:
            prepare(options)
        except ValueError as error:
            assert reason in str(error) and not options.output.exists(), str(error)
            cases.append(dict(refusal=str(error), published=False))
        else:
            raise AssertionError("Invalid water route admitted")
    (route/"mapfile.gnd").write_bytes(dry)
    colour, cells = add_water(route, "-1:6342:127")
    result = prepare(options)
    scene = options.output/"scene"/"maps"/SECOND["map"]
    water = read(scene/"water.json")
    assert water["color"] == colour and water["cells"] == cells
    assert water["sourceSha256"] == sha(route/"mapfile.gnd") == sha(scene/"native-source/route/mapfile.gnd")
    assert read(scene/"manifest.json")["water"]["cellCount"] == len(cells)
    cases.append(dict(route=SECOND["map"], count=len(cells), cells=cells, colour=colour,
                      opacity=sha(scene/"water_opacity.png"), source=water["sourceSha256"], scene=result["sceneSha256"]))
    from check_classic_route_water_source98 import SETTINGS, folder
    local_key = (8123456, 197305, 1)
    provider = folder(out/"independent-water", local_key)
    options.config_source = [provider]
    for mode in ("supplied-wet", "supplied-dry"):
        options.output = out/mode
        (route/"mapfile.gnd").write_bytes(dry)
        local_colour, local_cells = add_water(route, ":".join(map(str, local_key)), dry=mode == "supplied-dry")
        result = prepare(options)
        rendered = options.output/"scene"/"maps"/SECOND["map"]
        data = read(rendered/"water.json")
        assert data["cells"] == local_cells and data["color"] == local_colour
        assert data["asset"]["providerKuid"] == ":".join(map(str, local_key)) and data["settings"] == SETTINGS
        assert read(rendered/"manifest.json")["water"]["cellCount"] == len(local_cells)
        proof = dict(route=SECOND["map"], count=len(local_cells), cells=local_cells, colour=local_colour,
                     width=3, height=2, opacityAmount=SETTINGS["opacityAmount"],
                     opacity=sha(rendered/"water_opacity.png"), source=data["sourceSha256"], scene=result["sceneSha256"])
        write_json(out/(mode+"-water-proof.json"), dict(cases=[proof]))
        cases.append(dict(variant=mode, providerKuid=data["asset"]["providerKuid"], cells=len(local_cells)))
    write_json(out/"water-proof.json", dict(passed=True, cases=cases))
    print(json.dumps([case.get("route", case.get("refusal")) for case in cases]))


if __name__ == "__main__":
    main()
