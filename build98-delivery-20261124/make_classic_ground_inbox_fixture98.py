"""Author distinctive Classic ground textures for inbox and Surveyor acceptance."""

import hashlib
import json
from pathlib import Path
import shutil
import sys

from PIL import Image

from check_classic_source_ground_textures98 import (
    REVISION, USER, archive, envelope, field, native_key, native_text, source_folder,
)


def sha(data):
    return hashlib.sha256(data).hexdigest()


def make_ground(parent, content, name, size, colors, dependency=None, *, binary=True):
    folder = parent / source_folder((USER, content, REVISION))
    folder.mkdir(parents=True)
    if binary:
        table = b"" if dependency is None else field("kuid-table", 0, native_key("paint-base", dependency))
        config = (native_key("kuid", content) + native_text("kind", "groundtexture") + native_text("username", name)
                  + native_text("texture", "swatch.texture") + table)
        (folder / "config.chump").write_bytes(envelope(config))
    else:
        (folder / "config.txt").write_text(f'''kuid <kuid2:{USER}:{content}:{REVISION}>
kind "groundtexture"
username "{name}"
texture "swatch.texture"
''', encoding="utf-8")
    (folder / "swatch.texture.txt").write_text('Primary="swatch.png"\nTile=st\n', encoding="utf-8")
    width, height = size
    image = Image.new("RGBA", size)
    image.putdata([colors[((x // 12) + (y // 9)) % len(colors)] + (255,) for y in range(height) for x in range(width)])
    image.save(folder / "swatch.png")
    track = {p.relative_to(folder).as_posix(): sha(p.read_bytes()) for p in sorted(folder.iterdir())}
    return dict(content=content, kuid=f"{USER}:{content}:{REVISION}", name=name, width=width, height=height,
                rgbaSha256=sha(image.tobytes()), folder=folder.relative_to(root).as_posix(), originalMembers=track)


root = Path(sys.argv[1]).resolve()
root.mkdir()
sources = root / "hash-owners"
first = make_ground(sources, 195201, "Porcelain Cyan Test Ground", (64, 32),
                    ((10, 242, 237), (14, 115, 172), (37, 174, 251)))
second = make_ground(sources, 195202, "Mosaic Rose Test Ground", (32, 64),
                     ((245, 22, 138), (145, 18, 90), (237, 98, 204)), dependency=195203)
provider = make_ground(root / "provider", 195203, "Amber Test Ground Provider", (32, 32),
                       ((209, 174, 63), (106, 74, 27)), binary=False)
(root / "paint-pair.cdp2").write_bytes(archive(sources, 2))

mixed = root / "mixed-hash-owners"
shutil.copytree(sources, mixed)
invalid = mixed / source_folder((USER, 195204, REVISION))
invalid.mkdir(parents=True)
(invalid / "config.chump").write_bytes(envelope(native_key("kuid", 195204) + native_text("kind", "scenery") +
                                                native_text("username", "Test Unsupported Scenery")))
(root / "mixed-unsupported.cdp2").write_bytes(archive(mixed, 2))
(root / "truncated.cdp2").write_bytes((root / "paint-pair.cdp2").read_bytes()[:-14])

if len(sys.argv) > 2:
    shared = root / "supported-ground-and-consist"
    shutil.copytree(sources, shared)
    consist = shared / source_folder((USER, 410081, REVISION))
    consist.mkdir(parents=True)
    shutil.copyfile(Path(sys.argv[2]) / "standalone.chump", consist / "config.chump")
    (root / "supported-ground-and-consist.cdp2").write_bytes(archive(shared, 2))

config = {"assets": [first, second, provider], "archives": {path.name: sha(path.read_bytes()) for path in sorted(root.glob("*.cdp2"))}}
(root / "fixture.json").write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
