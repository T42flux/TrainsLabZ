"""Author MATL bytes and image companions for the native scenery and Python host comparison."""

import argparse
import hashlib
import io
import json
from pathlib import Path
import struct

from PIL import Image

from import_local_kuid98 import Conversion
from im_read import Reader, parse_matl
from mesh_read import mesh_material_color


def digest(data):
    return hashlib.sha256(data).hexdigest()


def material(name, *, version=102, reference=None, role=1, amount=1, opacity=1, double=0, wide=False,
             color=(.375, .625, .875), ambient=None, specular=(0, 0, 0), emissive=(0, 0, 0), props=(), extra_binding=None):
    def text(value):
        binary = (value + '\0').encode('utf-16-le' if wide else 'utf-8')
        return struct.pack('<I', len(binary) | (0x40000000 if wide else 0)) + binary

    result = struct.pack('<I', version) + text(name) + struct.pack('<I', len(props))
    for key, value in props:
        result += text(key) + text(value)
    result += struct.pack('<I14f', double, opacity, *(color if ambient is None else ambient), *color, *specular, *emissive, 0)
    bindings = [] if reference is None else [(role, reference, amount)]
    if extra_binding is not None:
        bindings.append(extra_binding)
    result += struct.pack('<I', len(bindings))
    for kind, path, strength in bindings:
        result += struct.pack('<I', kind) + text(path) + struct.pack('<f', strength)
    return result


def make(root):
    source = root / 'source'
    bodies = root / 'matl'
    bodies.mkdir(parents=True)

    def write(path, value):
        path = source / path
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(value)

    def image(path, mode, size, seed):
        pixels = Image.new(mode, size)
        for y in range(size[1]):
            for x in range(size[0]):
                pixels.putpixel((x, y), tuple((seed + 41 * x + 25 * y + 49 * channel) % 256
                                              for channel in range(len(pixels.getbands()))))
        destination = source / path
        destination.parent.mkdir(parents=True, exist_ok=True)
        pixels.save(destination)

    image('parts/maps/body.tga', 'RGBA', (4, 3), 17)
    image('parts/maps/mask.png', 'RGBA', (4, 3), 40)
    image('parts/maps/gray.bmp', 'RGB', (4, 3), 81)
    image('parts/maps/small.png', 'RGB', (2, 2), 103)
    image('root.png', 'RGBA', (5, 3), 115)
    write('parts/maps/window.texture.txt', b'Primary="body.tga"\nAlpha=mask.png\nTile=st\n')
    write('parts/maps/gray.texture.txt', b'Primary=body.tga\nAlpha=gray.bmp\n')
    write('parts/maps/opaque.texture.txt', b'Primary=body.tga\n')
    write('parts/maps/invalid.texture.txt', b'Primary=body.tga\nPrimary=small.png\n')
    write('parts/maps/wrong_size.texture.txt', b'Primary=body.tga\nAlpha=small.png\n')
    write('parts/maps/refuse.tile.texture.txt', b'Primary=body.tga\nTile=s\n')
    write('parts/maps/refuse.extra.texture.txt', b'Primary=body.tga\nFoo=bar\n')
    write('other/window.texture.txt', b'Primary=../root.png\n')
    write('parts/maps/baked.texture', b'unsupported synthetic container')

    positives = [
        ('untextured', material('plain*m.notex', opacity=.625, double=1)),
        ('masked-relative', material('Málaga*m.onetex', reference='MAPS\\window.texture', wide=True)),
        ('masked-duplicate', material('Málaga*m.onetex', reference='MAPS\\window.texture', wide=True)),
        ('relative-grayscale', material('gray*m.onetex', reference='maps/gray.texture')),
        ('opaque-companion', material('opaque*m.onetex', reference='maps/opaque.texture.txt')),
        ('direct-root-fallback', material('direct*m.onetex', reference='root.png', opacity=.75)),
        ('parent-relative', material('parent*m.onetex', reference='../root.png')),
        ('absolute-specific-packaged-tail', material('absolute*m.onetex', reference='X:/Exporter/source/parts/maps/window.texture')),
    ]
    def one(**changes):
        return material('check*m.onetex', **({'reference': 'maps/window.texture'} | changes))

    negatives = [
        ('unsupported-type', material('reflect*m.reflect'), 'unsupported MATL type'),
        ('unsupported-version', one(version=101), 'unsupported MATL version'),
        ('extra-property', one(props=(('alpha-mode', 'blend'),)), 'unsupported authored MATL property alpha-mode'),
        ('ambient', one(ambient=(1, 1, 1)), 'independent ambient'),
        ('specular', one(specular=(.5, 0, 0)), 'independent ambient'),
        ('emissive', one(emissive=(0, .25, 0)), 'independent ambient'),
        ('role-zero', one(role=0), 'requires one full-strength diffuse texture'),
        ('normal-role', one(role=8), 'requires one full-strength diffuse texture'),
        ('second-binding', one(extra_binding=(9, 'root.png', .4)), 'authored diffuse binding count'),
        ('no-binding', one(reference=None), 'authored diffuse binding count'),
        ('notex-binding', material('wrong*m.notex', reference='root.png'), 'authored diffuse binding count'),
        ('weakened-binding', one(amount=.5), 'requires one full-strength diffuse texture'),
        ('nonfinite-opacity', one(opacity=float('nan')), 'nonfinite MATL value'),
        ('invalid-sides', one(double=2), 'invalid MATL sidedness'),
        ('trailing-storage', one() + b'EXTRA', 'unexpected trailing MATL bytes'),
        ('truncated', one()[:-3], 'truncated MATL body'),
        ('outside-source', one(reference='../../remote.png'), 'Unsupported Classic member name: ..'),
        ('unbound-image', one(reference='maps/no.png'), 'Missing authored scenery texture'),
        ('ambiguous-absolute', one(reference='X:/unknown/window.texture'), 'Ambiguous packaged members'),
        ('baked', one(reference='maps/baked.texture'), 'Baked Classic .texture'),
        ('repeated-setting', one(reference='maps/invalid.texture'), 'duplicate Classic texture declaration'),
        ('wrong-size-mask', one(reference='maps/wrong_size.texture'), 'declared alpha dimensions disagree'),
        ('unsupported-clamp', one(reference='maps/refuse.tile.texture'), 'repeating primary image'),
        ('unsupported-declaration-setting', one(reference='maps/refuse.extra.texture'), 'Unsupported Classic texture settings: Foo'),
    ]
    output = []
    conversion = Conversion(source)
    for name, body in positives:
        mat = parse_matl(Reader(body))
        binding = mat['textures'][0]['path'] if mat['textures'] else None
        texture = conversion.texture(binding, 'parts')
        base_color = mesh_material_color(mat)
        index = conversion.add_material(mat['name'], texture, base_color, bool(mat['two_sided']))
        png = conversion.images[texture.removeprefix('addons/textures/')]
        with Image.open(io.BytesIO(png)) as decoded:
            rgba = decoded.convert('RGBA')
            output.append(dict(label=name, index=index, name=mat['name'], baseColor=base_color, doubleSided=bool(mat['two_sided']),
                               rgbaSha256=digest(rgba.tobytes()), dimensions=list(rgba.size), hostPngSha256=digest(png)))
        (bodies / (name + '.matl')).write_bytes(body)
    for name, body, error in negatives:
        output.append(dict(label=name, error=error))
        (bodies / (name + '.matl')).write_bytes(body)

    members = {path.relative_to(source).as_posix(): digest(path.read_bytes()) for path in sorted(source.rglob('*')) if path.is_file()}
    (root / 'oracle.json').write_text(json.dumps(dict(checks=output, members=members), indent=2) + '\n', encoding='utf-8')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('output', type=Path)
    make(parser.parse_args().output)
