"""Author rigid JIRF geometry and produce byte-exact goldens with the existing host decoder and writer."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import struct
import sys
from types import SimpleNamespace

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from import_local_kuid98 import Conversion, flatten_mesh, parse_jirf


def frame(name, data):
    return name.encode() + struct.pack('<I', len(data)) + data


def jet(text):
    data = text.encode() + b'\0'
    return struct.pack('<I', len(data)) + data


def material(name):
    terms = struct.pack('<IIf13fI', 0, 0, 1, *([1.0] * 6), *([0.0] * 7), 0)
    return frame('MATL', struct.pack('<I', 102) + jet(name) + terms)


def geom(version, *, offset=0, flags=0, tangents=0, indices=(0, 2, 1, 1, 2, 3), triangles=2, texcoords=1,
         influences=0, parent='', nonfinite=False, extra=b''):
    points = [(-2.25, 1.125, 3.75, -0.0, 0.0), (6.0, -3.25, 1.5, 0.625, 0.25),
              (1.0, -0.0, -3.0, 0.75, 1.5), (2.0, 4.0, -5.0, -0.25, 0.75)]
    normals = [(0.0, -0.0, 1.0), (0.0, 1.0, 0.0), (-1.0, 0.0, 0.0), (0.5, -0.25, 0.75)]
    extent = len(points) if version == 100 else 2
    body = struct.pack('<II', version, flags)
    if version >= 201:
        body += struct.pack('<I', tangents)
    body += struct.pack('<fII', 4.5, len(points), triangles)
    if version >= 101:
        body += struct.pack('<II', len(indices), extent)
    if version in (103, 104):
        body += struct.pack('<I', texcoords)
    if version >= 102:
        body += struct.pack('<I', influences)
    if version >= 200:
        body += jet(parent) if parent else struct.pack('<I', 0)
    for i, (x, y, z, u, v) in enumerate(points):
        authored_z = float('nan') if nonfinite and i == 1 else z
        body += struct.pack('<5f', x + offset, y, authored_z, u, v)
    body += struct.pack('<' + 'H' * len(indices), *indices)
    body += b''.join(struct.pack('<3f', *normal) for normal in normals)
    body += struct.pack('<3f', 0, 1, 0) * extent
    if version == 104:
        body += bytes.fromhex('aabbccdd') * len(points)
    if tangents:
        body += struct.pack('<3f', 1, 0, 0) * len(points)
    return frame('GEOM', body + extra)


def part(identity, wire, mat, *, version=1, repeat=b''):
    return frame('CHNK', struct.pack('<II', version, identity) + mat + wire + repeat)


def model(*chunks, marker=True):
    return frame('JIRF', (b'IDXM' if marker else b'') + b''.join(chunks))


def author(output, independent):
    output.mkdir(exist_ok=False)
    rows = []
    front = material('Author A*m.notex')
    rear = material('Author B*m.notex')
    info = frame('INFO', struct.pack('<I7fIII6f', 104, 2, 3, 4, 0, 0, 0, 1, 0, 0, 0, -2, -3, -4, 5, 6, 7))

    def add(case, native, reason=None, host_rejects=False):
        (output / f'{case}.im').write_bytes(native)
        row = dict(case=case, reason=reason, hostRejects=host_rejects)
        if host_rejects:
            try:
                parse_jirf(native)
            except (ValueError, struct.error, IndexError):
                pass
            else:
                raise AssertionError('Host unexpectedly accepted ' + case)
        if reason is None:
            parsed = parse_jirf(native)
            flat = list(flatten_mesh(parsed, 'Fixture'))
            meshes = []
            for i, item in enumerate(flat):
                vertices = [(x, z, -y, nx, nz, -ny, u, v) for x, y, z, nx, ny, nz, u, v in item['verts']]
                # Reverse material ordinals to prove the packer takes the caller's local indexes.
                meshes.append((item['name'], vertices, item['indices'], len(flat) - i - 1))
            Conversion.mesh_file(SimpleNamespace(meshes=meshes), output / f'{case}.tlcm')
            mats = walk_matl(native)
            row.update(parts=[dict(id=source['id'], name=mesh[0], materialId=mesh[3],
                                   matlSha256=sha256(mats[i]).hexdigest())
                              for i, (source, mesh) in enumerate(zip(parsed['meshes'], meshes, strict=True))])
        rows.append(row)

    add('two-asymmetric-parts-v101', model(info, part(57, geom(101), front), part(12, geom(101, offset=19), rear)))
    for version in (100, 102, 103, 200, 201):
        add(f'rigid-v{version}', model(part(21, geom(version), front), marker=version != 100))
    if independent:
        add('independent-scenery', independent.read_bytes())
    add('index-outside-source', model(part(3, geom(101, indices=(0, 2, 1, 1, 2, 4)), front)), 'index out of range', True)
    add('nonfinite-vertex', model(part(3, geom(101, nonfinite=True), front)), 'Nonfinite IM number')
    add('broken-index-count', model(part(3, geom(101, triangles=3), front)), 'Inconsistent GEOM')
    add('bad-frame-length', model(part(3, geom(101), front))[:-1], 'JIRF header or extent')
    add('truncated-inner-header', model(part(3, geom(101), front), b'TAIL'), 'Truncated IM section header')
    add('duplicate-material', model(part(3, geom(101), front, repeat=rear)), 'repeated CHNK section MATL')
    add('missing-material', model(part(3, geom(101), b'')), 'one MATL and one GEOM')
    add('trailing-geom-data', model(part(3, geom(101, extra=b'\x00'), front)), 'Inconsistent GEOM')
    add('colors', model(part(3, geom(104), front)), 'vertex colors')
    add('tangents', model(part(3, geom(201, tangents=1), front)), 'vertex tangents')
    add('influences', model(part(3, geom(102, influences=1), front)), 'vertex influences')
    add('parent', model(part(3, geom(200, parent='authored-node'), front)), 'hierarchy receiver')
    add('texture-coordinates', model(part(3, geom(103, texcoords=2), front)), 'texture-coordinate bank')
    add('unknown-geometry-version', model(part(3, geom(105), front)), 'Unsupported GEOM version')
    add('unknown-geometry-flags', model(part(3, geom(101, flags=1), front)), 'Unsupported GEOM flags')
    for section in ('ATCH', 'SKEL', 'INFL'):
        add(section, model(part(3, geom(101), front), frame(section, b'')), 'separate attachment or skeletal receiver')
    add('empty', model(), 'No drawable IM parts')
    (output / 'fixture.json').write_text(json.dumps(rows, indent=2) + '\n', encoding='utf-8')


def walk_matl(native):
    result = []

    def walk(first, last):
        while first < last:
            tag, size = struct.unpack_from('<4sI', native, first)
            end = first + 8 + size
            if tag == b'CHNK':
                walk(first + 16, end)
            elif tag == b'MATL':
                result.append(native[first + 8:end])
            first = end

    walk(12 if native[8:12] == b'IDXM' else 8, len(native))
    return result


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('output', type=Path)
    parser.add_argument('--independent', type=Path)
    args = parser.parse_args()
    author(args.output, args.independent)
