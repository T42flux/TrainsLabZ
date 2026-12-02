"""Author rigid truck meshes and KIN100 clips independently of game assets."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import shutil
import struct

from check_classic_initial_product_queue98 import text, write_asset
from check_local_passive_track_objects98 import chunk
from import_local_kuid98 import label, package_sources, source_folder
from make_local_kuid_fixture98 import png
from make_classic_passive_vehicle_intake_fixture98 import mesh_material, write_stored_cdp
from make_classic_raw_basic_diesel_fixture98 import BODY_POINTS, ENGINE, GROUND
from make_classic_raw_resource_queue_fixture98 import sections
from probe_classic_direct_product_queue98 import integer, ku


WAGON = (8123456, 196511, 2)
TRUCKS = ((8123456, 196512, 2), (8123456, 196513, 3))
IDENTITY = (0., 0., 0., 1.)
REVERSED = (-1., 0., 0., 0., -1., 0., 0., 0., 1.)


def tag(name, body):
    return name + struct.pack('<I', len(body)) + body


def string(name):
    data = name.encode('ascii') + b'\0'
    return struct.pack('<I', len(data)) + data


def chunks(data):
    at = 0
    while at < len(data):
        name, size = struct.unpack_from('<4sI', data, at)
        yield name, data[at + 8:at + 8 + size]
        at += 8 + size
    assert at == len(data)


def rig(mesh, parent, translation):
    def bone(name, position, children=()):
        return tag(b'BONE', struct.pack('<I', 100) + string(name) + struct.pack('<7fI', *position, *IDENTITY, len(children)) + b''.join(children))

    source = mesh.read_bytes()
    body = b'IDXM' if source[8:12] == b'IDXM' else b''
    for name, section in chunks(source[8 + len(body):]):
        if name == b'CHNK':
            def part(kind, data):
                if kind == b'GEOM':
                    assert struct.unpack_from('<I', data)[0] == 101
                    data = struct.pack('<I', 200) + data[4:28] + struct.pack('<I', 0) + string(parent) + data[28:]
                return tag(kind, data)
            section = section[:8] + b''.join(part(kind, data) for kind, data in chunks(section[8:]))
        body += tag(name, section)
    skeleton = bone('b.root', (0., 0., 0.), [bone(parent, translation)])
    mesh.write_bytes(tag(b'JIRF', body + tag(b'SKEL', struct.pack('<I', 100) + skeleton)))


def kin(parent, translation, travel):
    def bone(name, children=()):
        return tag(b'BONE', struct.pack('<I', 100) + string(name) + struct.pack('<I', len(children)) + b''.join(children))

    poses = []
    for i, displacement in enumerate((0., travel, -travel / 2, 0.)):
        pivot = (translation[0], translation[1], translation[2] + displacement)
        values = (0., 0., 0., *IDENTITY, *pivot, *IDENTITY)
        poses.append(tag(b'FRAM', struct.pack('<II14f', 100, i, *values)))
    header = struct.pack('<I', 100) + string('fixture travel cycle') + struct.pack('<II', len(poses), 12)
    skeleton = struct.pack('<I', 100) + bone('b.root', [bone(parent)])
    return tag(b'JIRF', tag(b'ANIMINFO', header) + tag(b'SKEL', skeleton) + tag(b'EVNT', struct.pack('<II', 100, 0)) + b''.join(poses))


def make(base, output, assets, powered_live=False):
    output.mkdir()
    cases = {}
    scenarios = ('powered-and-declared-reverse',) if powered_live else (
        'forward-and-turned', 'declared-reverse', 'missing-kin', 'unbound-channel', 'corrupt-kin')
    for name in scenarios:
        case = output / name
        source = case / 'owners'
        engine = source_folder(ENGINE)
        shutil.copytree(base / 'plain-static' / 'owners' / engine, source / engine)
        facts = []
        for ordinal, identity in enumerate(TRUCKS):
            distance = (3.125, 4.25)[ordinal]
            translation = ((.125, -.25, .375), (-.1875, .125, .25))[ordinal]
            parent = ('b.truck_front', 'b.truck_rear')[ordinal]
            config = chunk('animdist', 2, struct.pack('<f', distance))
            truck = write_asset(source, identity, 'bogey', f'Fixture animated truck {ordinal}', (1., .875, .25), GROUND[ordinal], config)
            mesh_material(truck / 'local.im')
            rig(truck / 'local.im', parent, translation)
            if powered_live:
                colors = ((169, 64, 33), (130, 45, 29)) if ordinal else ((25, 171, 179), (23, 116, 132))
                png(truck / 'local.png', 32, 32, colors)
            member = kin('b.other' if name == 'unbound-channel' and ordinal else parent, translation, (.5, .75)[ordinal])
            if name == 'corrupt-kin' and ordinal:
                member = member[:-7]
            if not (name == 'missing-kin' and ordinal):
                (truck / 'anim.kin').write_bytes(member)
            facts.append(dict(kuid=label(identity), parent=parent, translation=translation, distance=distance, frames=4, fps=12,
                              kinSha256=sha256(member).hexdigest(), displacement=(.5, .75)[ordinal]))
        declared_reverse = name.endswith('declared-reverse')
        mounts = sections({str(i): chunk('bogey', 13, ku(key)) + (integer('reversed', 1) if i and declared_reverse else b'')
                          for i, key in enumerate(TRUCKS)})
        mass = 36100 if powered_live else 23950
        fields = integer('engine', int(powered_live)) + integer('mass', mass) + chunk('enginespec', 13, ku(ENGINE)) + chunk('bogeys', 0, mounts)
        rotations = {} if declared_reverse else {'a.bog1': REVERSED}
        title = 'Fixture powered animated truck wagon' if powered_live else 'Fixture animated truck wagon'
        body = write_asset(source, WAGON, 'traincar', title, (1.125, 4.5, 1.5), BODY_POINTS, fields, rotations)
        mesh_material(body / 'local.im')
        archive = case / 'owners.cdp2'
        write_stored_cdp(source, archive)
        row = cases[name] = dict(archiveSha256=sha256(archive.read_bytes()).hexdigest(), trucks=facts, title=title, massKg=mass)
        if name == 'forward-and-turned':
            host = case / 'host'
            package_sources([source], assets, host, directory=True)
            row['host'] = host.relative_to(output).as_posix()
    (output / 'fixture.json').write_text(json.dumps(dict(wagon=label(WAGON), cases=cases), indent=2) + '\n', encoding='utf-8')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('base', type=Path)
    parser.add_argument('output', type=Path)
    parser.add_argument('assets', type=Path)
    parser.add_argument('--powered-live', action='store_true')
    args = parser.parse_args()
    make(args.base, args.output, args.assets, args.powered_live)
