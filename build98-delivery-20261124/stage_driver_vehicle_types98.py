"""Install a verified Runaround catalogue into independently staged resources."""

import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
from tempfile import NamedTemporaryFile

MEMBER = Path('catalog/driver_vehicle_types83.json')


def install(asset_root, generated):
    target = asset_root / MEMBER
    controls_raw = (asset_root / 'catalog/railyard_vehicle_controls78.json').read_bytes()
    controls = {row['kuid']: row['configSource']['sha256'] for row in json.loads(controls_raw)['vehicles']}
    data = generated.read_bytes()
    types = json.loads(data)
    rows = types['vehicles']
    actual = {row['kuid']: row['source']['sha256'] for row in rows}
    if (types['schema'] != 'trainzlab-original-driver-vehicle-types/1' or
            types['sourceCatalogSha256'] != sha256(controls_raw).hexdigest() or
            actual != controls or len(actual) != len(rows)):
        raise ValueError('Vehicle types do not match this stage’s original Railyard source rows.')
    if not target.is_file() or target.read_bytes() != data:
        # Write through a new inode so an inherited candidate hardlink remains untouched.
        with NamedTemporaryFile(dir=target.parent, prefix=f'.{target.stem}-', delete=False) as stream:
            staging = Path(stream.name)
            stream.write(data)
        try:
            staging.replace(target)
        finally:
            staging.unlink(missing_ok=True)
    return {'path': MEMBER.as_posix(), 'bytes': len(data), 'sha256': sha256(data).hexdigest(),
            'sourceCatalogSha256': types['sourceCatalogSha256'], 'vehicles': len(rows)}


def stage_private(base, target, generated):
    from stage_inherited_candidate98 import walk_stage

    target.mkdir()
    for owner in ('TrainzResources', 'gameplay'):
        for source, relative, _, files in walk_stage(base / owner):
            destination = target / owner / relative
            destination.mkdir()
            for name in files:
                os.link(source / name, destination / name)
    result = install(target / 'TrainzResources', generated)
    print(json.dumps(result))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('base', type=Path)
    parser.add_argument('target', type=Path)
    parser.add_argument('generated', type=Path)
    args = parser.parse_args()
    stage_private(args.base, args.target, args.generated)
