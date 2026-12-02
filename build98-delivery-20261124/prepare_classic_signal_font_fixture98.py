"""Author a fixed signal plate and a separate unsupported dynamic name anchor."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import struct
import zlib


HERE = Path(__file__).resolve().parent
WIDTH, HEIGHT = 17, 13
TEXT = ("100100111", "100100001", "111100111", "000100100", "000100111")


def field(name, kind, payload):
    tag = name.encode() + b"\0"
    return struct.pack("<IB", len(tag) + len(payload) + 2, len(tag)) + tag + bytes((kind,)) + payload


def image():
    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data))
    raw = bytearray()
    rgba = bytearray()
    for y in range(HEIGHT):
        raw.append(0)
        for x in range(WIDTH):
            ink = 3 <= x < 12 and 4 <= y < 9 and TEXT[y - 4][x - 3] == "1"
            pixel = b"\xff\xdc\x73" if ink else b"\x27\x38\x52"
            raw.extend(pixel)
            rgba.extend(pixel + b"\xff")
    png = (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", WIDTH, HEIGHT, 8, 2, 0, 0, 0))
           + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b""))
    return png, hashlib.sha256(rgba).hexdigest()


def prepare(output):
    output.mkdir()
    source = next(path.parent for path in (HERE / "raw-classic-trackside-fixture98-r3/binary").rglob("config.chump")
                  if "197173" in path.parent.name)
    color = field("fontcolor", 2, struct.pack("<3f", 128, 191, 249))
    size = field("fontsize", 2, struct.pack("<f", .125))
    original = (source / "config.chump").read_bytes()[16:]
    plate, rgba = image()
    rows = {}
    for branch in ("fixed-plate", "active-name", "unrelated-anchor", "invalid-style"):
        path = output / branch
        shutil.copytree(source, path)
        fields = original + size + (color if branch != "invalid-style" else field("fontcolor", 2, struct.pack("<3f", 128, 256, 249)))
        (path / "config.chump").write_bytes(struct.pack("<4sIII", b"ACS$", 1, 0, len(fields)) + fields)
        (path / "parts/body.png").write_bytes(plate)
        if branch in ("active-name", "unrelated-anchor"):
            model = path / "parts/railfixture.im"
            raw = bytearray(model.read_bytes())
            at = raw.index(b"ATCH")
            name = b"a.name0\0" if branch == "active-name" else b"a.nameplate\0"
            new_point = struct.pack("<I", len(name)) + name + struct.pack("<12f", 1, 0, 0, 0, 0, 1, 0, -1, 0, .5, .125, 1.25)
            struct.pack_into("<I", raw, at + 4, len(raw) - at - 8 + len(new_point))
            struct.pack_into("<I", raw, at + 12, struct.unpack_from("<I", raw, at + 12)[0] + 1)
            struct.pack_into("<I", raw, 4, len(raw) - 8 + len(new_point))
            model.write_bytes(raw + new_point)
        rows[branch] = {str(file.relative_to(path)).replace("\\", "/"): hashlib.sha256(file.read_bytes()).hexdigest()
                        for file in sorted(path.rglob("*")) if file.is_file()}
    (output / "fixture.json").write_text(json.dumps(dict(width=WIDTH, height=HEIGHT, rgbaSha256=rgba, originals=rows),
                                                indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    prepare(parser.parse_args().output)
