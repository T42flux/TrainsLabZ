"""Prepare synthetic controls or an exact two-signal Swiss fixture."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import struct

from prepare_classic_signal_font_fixture98 import field


HERE = Path(__file__).resolve().parent
SEED = HERE / "authored-classic-signal-font-fixture98-r2"
OWNER = "hash-FB/kuid2 8123456 197173 2"
FACE = "trainzlab-block"
COLOR = (241, 70, 193)
SIZE = .625
ANCHORS = (("a.name0", (.25, -.625, 1.15), (-1,0,0, 0,0,-1, 0,-1,0)),
           ("a.name1", (-.65, .3125, 1.18), (0,1,0, 0,0,-1, -1,0,0)))


def prepare(root):
    root.mkdir()
    peers = HERE / "raw-classic-trackside-fixture98-r3"
    signal = root / "fixed-plate-signal" / OWNER
    shutil.copytree(peers / "binary", root / "fixed-plate-signal")
    shutil.copytree(SEED / "fixed-plate", signal, dirs_exist_ok=True)
    shutil.copytree(SEED / "fixed-plate", root / "dormant")
    shutil.copytree(SEED / "unrelated-anchor", root / "unrelated-anchor")
    source = (signal / "config.chump").read_bytes()[16:]
    size = field("fontsize", 2, struct.pack("<f", .125))
    color = field("fontcolor", 2, struct.pack("<3f", 128, 191, 249))
    assert source.count(size) == source.count(color) == 1
    source = source.replace(size, field("fontsize", 2, struct.pack("<f", SIZE)))
    source = source.replace(color, field("fontcolor", 2, struct.pack("<3f", *COLOR)))

    def config(owner, alias):
        data = source + (field("font", 3, alias.encode() + b"\0") if alias else b"")
        (owner / "config.chump").write_bytes(struct.pack("<4sIII", b"ACS$", 1, 0, len(data)) + data)

    def anchors(owner, rows):
        path = owner / "parts/railfixture.im"
        body = bytearray(path.read_bytes())
        at = body.index(b"ATCH")
        combined = b""
        for name, pos, axes in rows:
            tag = name.encode() + b"\0"
            combined += struct.pack("<I", len(tag)) + tag + struct.pack("<12f", *axes, *pos)
        struct.pack_into("<I", body, at + 4, len(body) - at - 8 + len(combined))
        struct.pack_into("<I", body, at + 12, struct.unpack_from("<I", body, at + 12)[0] + len(rows))
        struct.pack_into("<I", body, 4, len(body) - 8 + len(combined))
        path.write_bytes(body + combined)

    for case, alias, points in (("no-alias", None, ANCHORS), ("unknown-face", "custom-historic", ANCHORS),
                                ("duplicate", FACE, (ANCHORS[0], ANCHORS[0])),
                                ("noncontiguous", FACE, (ANCHORS[1],)),
                                ("mirrored", FACE, (("a.name0", ANCHORS[0][1], (1,0,0, 0,0,-1, 0,-1,0)),))):
        folder = root / case
        shutil.copytree(signal, folder)
        config(folder, alias)
        anchors(folder, points)
    config(signal, FACE)
    anchors(signal, tuple(reversed(ANCHORS)))  # Lexical binding is independent of wire order.

    oracle = json.loads((peers / "oracle.json").read_bytes())
    plate = json.loads((SEED / "fixture.json").read_bytes())
    oracle["fixedPlate"] = {field: plate[field] for field in ("width", "height", "rgbaSha256")}
    oracle["worldName"] = dict(font=FACE, binding="name", size=SIZE, color=COLOR,
        anchors=[dict(name=name, position=(x,z,-y), orientation=axes) for name,(x,y,z),axes in ANCHORS],
        initial="P42", updated="R17", glyphQuads=[43, 39],
        originals={file.relative_to(signal).as_posix(): hashlib.sha256(file.read_bytes()).hexdigest()
                   for file in sorted(signal.rglob("*")) if file.is_file()})
    (root / "oracle.json").write_text(json.dumps(oracle, indent=2) + "\n", encoding="utf-8")


def prepare_real(root, cache):
    import sys
    sys.path.insert(0, str(HERE.parent / "TrainsLabZ/artifacts/build92-fix2-20261105"))
    from cdp_source import cdp_assets, extract_asset
    from mesh_read import parse_jirf

    root.mkdir()
    cohort = []
    for content, archive_name, name, display in (
        (816, "5vin8y332023.cdp", "East 02", "east_02"),
        (830, "6d68jtsf3704.cdp", "West \u201905", "west_\u201905"),
    ):
        archive = cache / archive_name
        asset, = (asset for asset in cdp_assets(archive) if asset["key"] == (-25, content, 0))
        config = asset["config"]
        assert config["kuid"] == {"kuid": f"-25:{content}", "version": 127}
        assert "font" not in config and config["kind"] == "mosignal"
        folder = f"kuid -25 {content}"
        owner = root / "fixed-plate-signal" / folder
        members = extract_asset(asset, owner)
        (owner / "config.json").unlink()  # This is an extraction diagnostic, not an authored member.
        models = [owner / row["path"] for row in members if row["path"].lower().endswith((".im", ".pm"))]
        model, = models
        anchors = sorted(
            (part for part in parse_jirf(model.read_bytes())["attachments"] if part["name"].startswith("a.name")),
            key=lambda part: part["name"],
        )
        assert [part["name"] for part in anchors] == [f"a.name{i}" for i in range(len(anchors))] and anchors
        cohort.append(dict(
            folder=folder, content=content, kuid=f"-25:{content}:127",
            source=archive_name, archiveSha256=hashlib.sha256(archive.read_bytes()).hexdigest(),
            name=name, display=display, font="classic-swiss", size=config["fontsize"][0], color=config["fontcolor"],
            anchors=[dict(name=part["name"], position=(x, z, -y), orientation=part["orientation"])
                     for part in anchors for x, y, z in [part["position"]]],
            originals={path.relative_to(owner).as_posix(): hashlib.sha256(path.read_bytes()).hexdigest()
                       for path in sorted(owner.rglob("*")) if path.is_file()},
        ))
    (root / "oracle.json").write_text(json.dumps(dict(swissSignals=cohort), indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("--real-cache", type=Path, help="Folder with the two exact CDP sources")
    args = parser.parse_args()
    (prepare_real(args.output, args.real_cache) if args.real_cache else prepare(args.output))
