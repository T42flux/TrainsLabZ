"""Author and exercise two unrelated local map/profile inputs for the route-pair command."""

import argparse
from collections import Counter
import json
from pathlib import Path
import shutil
import struct
import subprocess
import sys

from PIL import Image

from normalize_local_route_track98 import ABSENT, HEADER, KNOT_TRAILERS, LINK_TRAILER
from prepare_authored_miniature_session98 import (
    END, PROFILE_ID, native_config, route_layer, route_words, typed_empty, words,
)
from prepare_runtime_scene_miniature98 import GROUND_ENTRY, TILE_BYTES
from read_legacy_route_obs98 import HEADER as OBS8, TRAILER as OBS8_TAIL
from stage_prepared_classic_playtest98 import sha

FIRST = dict(map="miniature-import-yard", route="971234:200001:0", profile="971234:200002:0",
             paint="971234:200003:0", color=(91, 133, 83, 255), boards=1, links=1)
SECOND = dict(map="mill-cut-and-depot", route="973015:330191:4", profile="973022:403227:2",
              paint="973015:330201:3", color=(143, 104, 71, 255), boards=2, links=2)


def write(path, data):
    path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")


def paint_folder(root, pair):
    root.mkdir()
    (root / "config.chump").write_bytes(native_config(
        "groundtexture", pair["paint"], "Independent Route Paint", "One flat authored diffuse channel."))
    (root / "base.texture.txt").write_text("Primary=paint.png\nTile=st\n", encoding="ascii")
    Image.new("RGBA", (128, 128), pair["color"]).save(root / "paint.png", format="PNG")


def author_second(map_dir, session, light, *, foreign_track=False):
    ids, profiles = SECOND, (0, 1)
    author, content = route_words(ids["paint"])
    board = struct.pack("<IfIII", 1, 76 * 76, content, author, 0) + b"\xfe\0\0" * (76 * 76)
    board_tail = b"\x09\x04" * (TILE_BYTES // 2)
    base = 8 + GROUND_ENTRY.size * len(profiles)
    directory = []
    for i, sector in enumerate(profiles):
        start = base + i * (len(board) + len(board_tail))
        directory.append(GROUND_ENTRY.pack(sector, 0, b"sceS", start, start + len(board)))
    ground = b"GND\x0e" + words(len(profiles)) + b"".join(directory) + (board + board_tail) * len(profiles)

    def frame(identity, tag, content, owner, payload):
        return struct.pack("<I4sIII", identity, tag, content, owner, len(payload)) + payload

    links, knots = [], []
    for handle, first, last, sector, start, stop in ((82, 90, 94, 0, 80.0, 610.0), (112, 115, 118, 1, 95.0, 615.0)):
        owner, style = route_words("973099:522911:4" if foreign_track else "-1:15:127")
        links.append(frame(handle, b"tSkt", style, owner, words(6, first, last, 0, 0, 0) + bytes(5)))
        for kind, key, x in ((0, first, start), (1, last, stop)):
            payload = struct.pack("<Ihh3f", 3, sector, 0, x, 420., .35)
            payload += struct.pack("<IB", handle, kind) + struct.pack("<IB", ABSENT, 0) * 3 + bytes(1)
            knots.append(frame(key, b"xVkt", 0, 0, payload))
    track = HEADER + b"".join(links) + LINK_TRAILER + b"".join(knots) + KNOT_TRAILERS[True]
    map_dir.mkdir()
    for name, bytes_ in {
        "config.chump": native_config("map", ids["route"], "Mill Cut and Depot", "Two adjacent independently authored boards."),
        "mapfile.gnd": ground, "mapfile.obs": OBS8 + OBS8_TAIL, "mapfile.trk": track,
        "mapfile.bmk": words(7, END, END) + struct.pack("<2h6f", 0, 0, 270, 420, .35, 110, 1.8, 0) + bytes(290),
        "mapfile.lyr": route_layer("Mill route", False), "mapfile.rlr": words(14) + typed_empty(14),
        "mapfile.trc": typed_empty(9),
    }.items():
        (map_dir / name).write_bytes(bytes_)
    clock = struct.pack("<3I2f", 0, 0, 0, .43, 2000.0)
    packets = [typed_empty(0), words(12, 0xFEEDCEEB, 1, END), b"", words(16, 0xFEEDCEEB, 5, 9, END), typed_empty(0), clock]
    session.mkdir()
    for name, bytes_ in {
        "config.chump": native_config("profile", ids["profile"], "Morning at Mill Cut", "Independent inspection.",
                                      ids["route"]),
        "profile.dat": words(3) + b"".join(words(len(packet)) + packet for packet in packets) + clock,
        "profile.obs": words(9) + typed_empty(9), "profile.trk": words(2) + typed_empty(2) * 2,
        "profile.lyr": route_layer("Morning inspection", True), "profile.rlr": words(14) + typed_empty(14),
    }.items():
        (session / name).write_bytes(bytes_)
    values = [0., .92, .81, .77, 1., .28, .30, .31, 1.,
              0., 0., 0., 0., 0., .94, .86, .77, 1.,
              .53, .60, .82, 1., .62, .70, .81, 1.]
    words_ = list(struct.unpack("<26I", struct.pack("<26f", *values)))
    write(light, {"schema": "trainzlab-route-world-environment/1", "map": ids["map"],
                  "latitude": -18.125, "lightingKeyWords": [words_]})


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("assets", "retained", "output"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    args.output.mkdir()
    materials = args.output / "track-materials.json"
    renderer = json.loads((args.assets / "maps/usa-city-and-country/manifest.json").read_bytes())
    write(materials, renderer["trackMaterials"])
    first_source = args.retained / "source/maps" / FIRST["map"]
    first_config = first_source / "native-source/route"
    first_profile = first_source / "surveyor/bundles" / PROFILE_ID / "session"
    second, second_profile, second_env = (args.output / name for name in ("mill-route", "mill-profile", "mill-light.json"))
    author_second(second, second_profile, second_env)
    cases = [
        (FIRST, first_config, first_profile, args.retained / "world-environment.json"),
        (SECOND, second, second_profile, second_env),
    ]
    results = {}
    script = Path(__file__).with_name("prepare_classic_route_pair98.py")
    for pair, route, profile, environment in cases:
        name = pair["map"]
        paint = args.output / (name + "-paint")
        result = args.output / name
        paint_folder(paint, pair)
        command = [sys.executable, "-B", script, route, profile, result, "--map-id", name, "--assets", args.assets,
                   "--environment", environment, "--track-materials", materials, "--paint-source", paint]
        before = {root: {path.name: sha(path) for path in root.iterdir() if path.is_file()} for root in (route, profile, paint)}
        run = subprocess.run(command, check=False, capture_output=True, text=True, timeout=120)
        (args.output / (name + ".log")).write_text(run.stdout + run.stderr, encoding="utf-8")
        if run.returncode:
            raise ValueError(run.stderr)
        actual = json.loads((result / "result.json").read_bytes())
        assert (actual["map"], actual["routeKuid"], actual["profileKuid"], actual["boards"], actual["sourceLinks"]) == (
            name, pair["route"], pair["profile"], pair["boards"], pair["links"])
        assert actual["nativeMap"] == {key: before[route][key] for key in actual["nativeMap"]}
        assert actual["nativeProfile"] == before[profile]
        scene = result / "scene"
        receipt = json.loads((scene / "scene.json").read_bytes())
        assert sha(scene / "scene.json") == actual["sceneSha256"]
        assert all(sha(scene / member) == identity for member, identity in receipt["files"].items())
        assert all(sha(root / member) == identity for root, files in before.items() for member, identity in files.items())
        expected_pixels = Counter({pair["color"]: 128 * 128})
        route_root = scene / "maps" / name
        paint_root = route_root / "external-ground-catalogue"
        assert json.loads((paint_root / "manifest.json").read_bytes())["entries"][0]["wireKuid"] == pair["paint"]
        with Image.open(next((paint_root / "textures").glob("*.png"))) as image:
            pixels = image.convert("RGBA").tobytes()
            assert Counter(tuple(pixels[offset:offset + 4]) for offset in range(0, len(pixels), 4)) == expected_pixels
        assert sha(route_root / "native-source/route/mapfile.trk") == before[route]["mapfile.trk"]
        assert sha(route_root / "native-source/route/mapfile.obs") == before[route]["mapfile.obs"]
        results[name] = actual
    unbound, unbound_profile, unbound_env = [
        args.output / name for name in ("unbound-route", "unbound-profile", "unbound-light.json")]
    author_second(unbound, unbound_profile, unbound_env, foreign_track=True)
    refused = {}
    for case in ("missing-providers", "other-route"):
        destination = args.output / case
        selected = unbound_profile if case == "missing-providers" else first_profile
        run = subprocess.run([sys.executable, "-B", script, unbound, selected, destination, "--map-id", SECOND["map"],
                              "--assets", args.assets, "--environment", unbound_env, "--track-materials", materials],
                             capture_output=True, text=True, timeout=30)
        (args.output / (case + ".log")).write_text(run.stdout + run.stderr, encoding="utf-8")
        assert run.returncode != 0 and not destination.exists()
        if case == "missing-providers":
            assert "973099:522911:4" in run.stderr and SECOND["paint"] in run.stderr
        else:
            assert "link to this exact map revision" in run.stderr
        refused[case] = run.stderr.strip()
    write(args.output / "proof.json", {"passed": True, "cases": results, "refusals": refused})


if __name__ == "__main__":
    main()
