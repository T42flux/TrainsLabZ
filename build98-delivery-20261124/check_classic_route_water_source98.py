"""Verify independently authored local water2 material owners and retained exporter parity."""

import argparse
from hashlib import sha256
import io
import json
from pathlib import Path
import struct
from tempfile import TemporaryDirectory

from PIL import Image
from check_classic_source_ground_textures98 import coded_member, envelope, field, native_text
from classic_route_water_source98 import MATERIAL_MEMBERS, local_water_material
from export_water import decode_water_material, export_water, read_water_geometry
from ja_format import JaArchive
from kuid_resolver import DUMP, Resolver


USER = 8123456
CONTENT = 195987
CONFIG = b"""// Independent water2 test material
WaterManager("WaterManagerGeneric")
{
    materialColor = (.29, .41, .67, .83);
    opacityTex = "WaterOpacity.texture";
    opacityAmount = .625;
}
UVScrollVelocity = -.0625, .03125;
TileUVScale = 1.375, .875;
MaxAmp = 0;
"""
ANIMATION = b"""AnimName = WaterAnimationPN;
AnimPeriod = 7.25;
AnimWorldSize = 311;
AnimPerlinFreq = 8.125;
AnimPerlinSpeed = -.875;
AnimPerlinOctaves = 4;
AnimScaleNormXY = 2.125;
"""
SETTINGS = dict(materialColor=[.29, .41, .67, .83], opacityAmount=.625, scroll=[-.0625, .03125],
                uvScale=[1.375, .875], maxAmplitude=0, period=7.25, worldSize=311,
                frequency=8.125, speed=-.875, octaves=4, normalScale=2.125)
RGBA = ((3, 23, 83, 29), (8, 38, 41, 71), (1, 171, 51, 131), (7, 43, 212, 211),
        (99, 37, 24, 228), (111, 16, 149, 61))


def opacity_texture(width=3, height=2):
    bgra = bytes(value for rgba in RGBA for value in (rgba[2], rgba[1], rgba[0], rgba[3]))
    metadata = struct.pack("<8I", 0, 0, 1, 1, 1, width, height, 0)
    body = b"MMTFINFO" + struct.pack("<I", len(metadata)) + metadata
    body += b"MMAP" + struct.pack("<I", len(bgra)) + bgra
    return b"JIRF" + struct.pack("<I", len(body)) + body


def binary_config(key, *, kind="water2", extras=b""):
    user, content, revision = key
    words = (user & 0x1ffffff) | (revision << 25), content
    return envelope(field("kuid", 13, struct.pack("<II", *words)) + native_text("kind", kind) +
                    native_text("username", "Independent alder pond material") + extras)


def folder(parent, key, *, text=False, kind="water2", extra="", changes=None):
    parent.mkdir()
    user, content, revision = key
    if text:
        tag = f"<kuid2:{user}:{content}:{revision}>" if revision else f"<kuid:{user}:{content}>"
        config = f'kuid {tag}\nkind "{kind}"\nusername "Independent pond"\n{extra}'.encode()
    else:
        config = binary_config(key, kind=kind)
    (parent / ("config.txt" if text else "config.chump")).write_bytes(config)
    members = dict(zip(MATERIAL_MEMBERS, (CONFIG, ANIMATION, opacity_texture())))
    members.update(changes or {})
    for name, contents in members.items():
        if contents is not None:
            actual = "WaterOpacity.texture" if name == "wateropacity.texture" else name
            (parent / actual).write_bytes(contents)
    return parent


def archive(path, keys, *, mode, body_name=None, changes=None):
    members = dict(zip(MATERIAL_MEMBERS, (CONFIG, ANIMATION, opacity_texture())))
    members.update(changes or {})
    files = b"".join(field(name, 4, struct.pack("<I", len(raw)) + coded_member(raw, mode))
                     for name, raw in members.items())
    owners = b"".join(field(body_name or "kuid2:" + ":".join(map(str, key)), 0,
                            binary_config(key)[16:] + native_text("compression", "LZSS") + field("files", 0, files))
                      for key in keys)
    path.write_bytes(envelope(field("assets", 0, owners)))
    return path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("--original-route", type=Path)
    parser.add_argument("--original-geometry-sha")
    parser.add_argument("--original-export", type=Path)
    options = parser.parse_args()
    options.out.mkdir()
    observed = {}

    def check(name, condition):
        if not condition:
            raise AssertionError(name)
        observed[name] = True

    def reject(name, inputs, key, diagnostic):
        try:
            local_water_material(inputs, key, scratch)
        except ValueError as error:
            check(name, diagnostic in str(error))
        else:
            raise AssertionError("Accepted " + name)

    key = (USER, CONTENT, 2)
    desired = ":".join(map(str, key))
    scratch = options.out / "scratch"
    scratch.mkdir()
    loose = folder(options.out / "binary", key)
    text = folder(options.out / "text", key, text=True)
    cdp = archive(options.out / "pond.cdp", (key,), mode=0)
    cdp2 = archive(options.out / "pond.cdp2", (key, (USER, CONTENT + 1, 2)), mode=2)
    for path in (loose, text, cdp, cdp2):
        source, settings, png = local_water_material([path], key, scratch)
        check(path.name + " exact source", source["providerKuid"] == desired and source["codec"] == "BGRA8")
        check(path.name + " authored settings", settings == SETTINGS)
        check(path.name + " authored source members", source["sourceMembers"] == {
            name: sha256(blob).hexdigest() for name, blob in zip(MATERIAL_MEMBERS, (CONFIG, ANIMATION, opacity_texture()))})
        with Image.open(io.BytesIO(png)) as image:
            check(path.name + " exact independent RGBA", image.mode == "RGBA" and image.size == (3, 2)
                  and image.tobytes() == bytes(channel for pixel in RGBA for channel in pixel)
                  and (source["width"], source["height"]) == image.size)
        if path.is_file():
            check(path.name + " archive and config hash", source["archiveSha256"] == sha256(path.read_bytes()).hexdigest()
                  and source["configSha256"] == sha256(binary_config(key)).hexdigest())
        else:
            config_path = path / ("config.txt" if path == text else "config.chump")
            check(path.name + " loose config hash", source["archive"] is None
                  and source["configSha256"] == sha256(config_path.read_bytes()).hexdigest())
    check("absent material", local_water_material([], key, scratch) is None)
    check("exact revision has no substitution", local_water_material([loose], key[:2] + (3,), scratch) is None)
    check("exact family has no substitution", local_water_material([loose], (USER, CONTENT + 100, 2), scratch) is None)
    zero = folder(options.out / "zero", key[:2] + (0,), text=True)
    high = folder(options.out / "high", key[:2] + (6,))
    erased = key[:2] + (127,)
    check("erased route revision prefers physical zero", local_water_material([high, zero], erased, scratch)[0]["providerKuid"].endswith(":0"))
    check("erased route revision uses highest in family if zero absent",
          local_water_material([loose, high], erased, scratch)[0]["providerKuid"].endswith(":6"))
    negative = (-72145, CONTENT, 0)
    base = folder(options.out / f"kuid {negative[0]} {CONTENT}", negative, text=True)
    check("builtin-style folder retains physical zero rather than rewritten reference revision",
          local_water_material([base], negative[:2] + (127,), scratch)[0]["providerKuid"] == f"{negative[0]}:{CONTENT}:0")
    reject("duplicate exact sources", [loose, cdp], key, "Ambiguous local water material")
    reject("duplicate asset records in one archive", [archive(options.out / "ambiguous.cdp", (key, key), mode=0)],
           key, "Ambiguous local water material")
    reject("malformed asset identity in archive", [archive(options.out / "bad-key.cdp2", (key,), mode=0,
            body_name=f"kuid2:{USER}:{CONTENT + 1}:2")], key, "differs from folder/package")
    reject("equal identity wrong kind", [folder(options.out / "wrong-kind", key, kind="scenery")],
           key, "unrestricted water2")
    reject("restricted owner metadata", [folder(options.out / "restricted", key, text=True, extra='license "Payware"\n')],
           key, "unrestricted water2")
    reject("later incompatible build", [folder(options.out / "later-build", key, text=True, extra='trainz-build 4.5\n')],
           key, "Unsupported authored Trainz build")
    reject("unported script", [folder(options.out / "scripted", key, text=True, extra='script "other"\n')],
           key, "Unsupported scripted or dependent")
    for name, changes, diagnostic in (
        ("missing-opacity", {"wateropacity.texture": None}, "wateropacity.texture"),
        ("different-opacity", {"water.config.txt": CONFIG.replace(b"WaterOpacity.texture", b"other.texture")}, "authored local"),
        ("duplicate-setting", {"water.config.txt": CONFIG + b"opacityAmount = .125;\n"}, "duplicate water setting"),
        ("malformed-number", {"water.config.txt": CONFIG.replace(b".625", b"someVariable625")}, "duplicate water setting"),
        ("unsupported-wave", {"water.config.txt": CONFIG.replace(b"MaxAmp = 0", b"MaxAmp = 1")}, "displacement"),
        ("foreign-generator", {"water.anim.txt": ANIMATION.replace(b"WaterAnimationPN", b"WaterAnimationFFT")}, "normal generator"),
        ("invalid-octaves", {"water.anim.txt": ANIMATION.replace(b"Octaves = 4", b"Octaves = 9")}, "material settings"),
        ("invalid-extent", {"wateropacity.texture": opacity_texture(width=65536)}, "texture extent"),
        ("truncated-texture", {"wateropacity.texture": opacity_texture()[:-1]}, "texture header"),
    ):
        reject(name, [folder(options.out / name, key, changes=changes)], key, diagnostic)
    invalid_archive = options.out / "invalid.cdp"
    invalid_archive.write_bytes(b"Not an archive")
    reject("invalid archive framing", [invalid_archive], key, "Invalid CDP header")
    excluded = options.out / "unknown.tzarc.1.cdp"
    excluded.write_bytes(cdp.read_bytes())
    reject("TZARC-like suffix stays excluded", [excluded], key, "Expected a loose water2 folder")
    check("private scratch contains no extracted archive members after positive and negative cases", not list(scratch.iterdir()))

    retained = {}
    resolver = Resolver(resources=DUMP, archives=["Base.ja"], verbose=False)
    with JaArchive(Path(DUMP) / "Base.ja") as ja:
        for native_key in ((-1, 6342, 0), (-1, 6353, 0)):
            owner = resolver.resolve(native_key, required=True)
            contents = {}
            for item in ja.records:
                name = item["name"].replace("\\", "/")
                if not name.casefold().startswith(owner.dir.casefold() + "/"):
                    continue
                leaf = name.rsplit("/", 1)[-1].casefold()
                if leaf in MATERIAL_MEMBERS:
                    raw, complete, _ = ja.get_data(item, allow_partial=False)
                    check(f"{native_key} {leaf} original CRC", complete and ja.check(item, raw))
                    contents[leaf] = raw
            ordinary = decode_water_material(contents)
            strict = decode_water_material(contents, strict=True)
            check(f"{native_key} strict decoder preserves retained settings and PNG", ordinary == strict)
            settings, png, codec, width, height = strict
            retained[":".join(map(str, native_key))] = dict(configSha256=owner.config_sha256, codec=codec, width=width,
                height=height, opacitySha256=sha256(png).hexdigest(), settings=settings)
    if options.original_route:
        expected = json.loads((options.original_export / "water.json").read_bytes())
        claimed = read_water_geometry(options.original_route, classic_pc_source_sha256=options.original_geometry_sha)
        check("retained original geometry payload matches previous export",
              all(expected.get(field) == value for field, value in claimed.items()))
        with TemporaryDirectory(dir=scratch) as temporary:
            staged = Path(temporary)
            export_water(options.original_route, staged, resolver=resolver,
                         classic_pc_source_sha256=options.original_geometry_sha)
            check("retained water JSON is byte-exact after extraction",
                  (staged / "water.json").read_bytes() == (options.original_export / "water.json").read_bytes())
            check("retained water opacity is byte-exact after extraction",
                  (staged / "water_opacity.png").read_bytes() == (options.original_export / "water_opacity.png").read_bytes())
    (options.out / "result.json").write_text(json.dumps(dict(checks=observed, retained=retained), indent=2) + "\n")
    print(f"PASS {len(observed)} local Classic water material checks")


if __name__ == "__main__":
    main()
