"""Convert an exact original JA pantograph and the traincar's authored mount frames."""

import argparse
from contextlib import ExitStack
from pathlib import Path, PurePosixPath
import math
import re
import struct
import sys
import tempfile

sys.dont_write_bytecode = True
from import_local_kuid98 import (JaArchive, checked_key, config_key, folder_key, label, make_source,
                                 parse_jirf, read_config, safe_member, same_tree, scalar, write_json)
from import_local_stock98 import reject_link
from prepare_local_vehicle98 import Asset, WagonConversion, digest, levels
from build55_crossing_anim import Kin
from build_vehicle_animation_resources74 import skeleton


def select_asset(scope, path, key):
    archive = scope.enter_context(JaArchive(str(path)))
    grouped = {}
    for row in archive.idx:
        name = row['name'].replace('\\', '/')
        parts = name.split('/', 2)
        if len(parts) == 3 and folder_key(parts[1]) == key:
            grouped.setdefault('/'.join(parts[:2]), []).append(row)
    groups = {root: rows for root, rows in grouped.items()
              if any(row['name'].casefold().endswith('/config.chump') for row in rows)}
    if len(groups) != 1:
        raise ValueError(f'Expected one exact original KUID {label(key)} in {path.name}, found {len(groups)}')
    root, rows = next(iter(groups.items()))
    asset = Asset(path, archive, root, rows)
    raw = asset.read('config.chump')
    cfg = read_config('config.chump', raw)
    source = make_source(f'{path.name}/{root}', key, cfg, None)
    if any(str(scalar(cfg, field, '0')).lower() not in ('0', '', 'false')
           for field in ('payware', 'is-payware', 'payware-status', 'privileges', 'drm')) or any(
               re.search(r'\bpayware\b|\bpaid content\b|\brequires purchase\b', str(cfg.get(name, '')), re.I)
               for name in ('license', 'description')):
        raise ValueError(f'Rights-restricted source: {label(key)}')
    return asset, source


def file_name(value, suffixes):
    if not isinstance(value, str):
        raise ValueError('Missing authored model or animation filename')
    name = safe_member(value).as_posix()
    if not name.casefold().endswith(suffixes):
        raise ValueError(f'Unsupported original model or animation path: {name}')
    return name


def pantograph_files(cfg):
    if any(name in cfg for name in ('script', 'class', 'mesh-asset', 'soundscript', 'light')):
        raise ValueError('Pantograph uses an unsupported external owner')
    if any(cfg.get(name) for name in ('kuid-table', 'optional-kuid-table')):
        raise ValueError('Pantograph has another authored KUID dependency')
    if 'mesh-table' not in cfg:
        stem = scalar(cfg, 'asset-filename')
        if not isinstance(stem, str) or not stem or '.' in stem or '/' in stem or '\\' in stem:
            raise ValueError('Legacy pantograph requires its exact asset-filename')
        return stem + '.pm', 'anim.kin', 'PantographSpec/0x5bdc2c'
    table = cfg['mesh-table']
    if set(table) != {'default'} or not isinstance(table['default'], dict):
        raise ValueError('Pantograph requires one direct authored default mesh slot')
    slot = table['default']
    if set(slot) != {'mesh', 'anim', 'auto-create'} or str(scalar(slot, 'auto-create')) != '1':
        raise ValueError('Pantograph default slot uses unsupported flags or effects')
    return file_name(slot['mesh'], ('.im', '.pm')), file_name(slot['anim'], ('.kin',)), 'authored mesh-table/default'


def traincar_reference(cfg):
    value = cfg.get('pantograph')
    if not isinstance(value, list) or len(value) != 1:
        return config_key(value), 'full pantograph tag'
    # A compact legacy field supplies only the content word. Require a unique
    # authored full dependency in this car's table to supply the original owner.
    dependencies = {config_key(entry) for entry in cfg.get('kuid-table', {}).values()}
    same_content = {key for key in dependencies if key[1] == value[0]}
    if len(same_content) != 1:
        raise ValueError('Compact pantograph tag has no unique full authored KUID-table join')
    return next(iter(same_content)), 'compact pantograph plus full KUID-table row'


def attachment_frames(parsed):
    names = ('a.pant0', 'a.pant1')
    result = {}
    for row in parsed['attachments']:
        name = row['name']
        if name not in names:
            continue
        position, orientation = row['position'], row['orientation']
        if name in result or len(position) != 3 or len(orientation) != 9 or not all(
                math.isfinite(value) for value in (*position, *orientation)):
            raise ValueError(f'Invalid or duplicate original ATCH {name}')
        result[name] = {'name': name, 'position': list(position), 'orientation': list(orientation),
                        'wireWords': struct.pack('<12f', *position, *orientation).hex()}
    if 'a.pant0' not in result:
        raise ValueError('Original traincar requires a contiguous a.pant0/a.pant1 sequence')
    return [result[name] for name in names if name in result]


def car_mount_plan(car, source, pant_key):
    cfg = source.config
    if source.kind != 'traincar':
        raise ValueError('Pantograph mount owner must be kind traincar')
    reference, reference_evidence = traincar_reference(cfg)
    if reference != pant_key:
        raise ValueError(f'Traincar requests {label(reference)}, not the supplied {label(pant_key)}')
    table = cfg.get('mesh-table')
    if table is None:
        stem = scalar(cfg, 'asset-filename')
        if not isinstance(stem, str):
            raise ValueError('Legacy traincar has no asset-filename to resolve its body')
        body = f'{stem}_body/{stem}_body.pm'
    else:
        default = table['default']
        if str(scalar(default, 'auto-create')) != '1' or any(name in default for name in ('att', 'att-parent', 'mesh-asset', 'anim')):
            raise ValueError('Traincar has no supported root body for a pantograph frame')
        body = default['mesh']
    body = file_name(body, ('.im', '.pm', '.lm'))
    body_levels, _ = levels(car, body)
    bodies = []
    frames = None
    for threshold, name in body_levels:
        raw = car.read(file_name(name, ('.im', '.pm')))
        current = attachment_frames(parse_jirf(raw))
        if frames is not None and frames != current:
            raise ValueError('The body LODs disagree on exact pantograph ATCH frames')
        frames = current
        bodies.append({'sourceFile': name, 'sha256': digest(raw), 'threshold': threshold})
    return {'kuid': list(source.key), 'name': source.name, 'powered': str(scalar(cfg, 'engine', '0')) == '1',
            'reference': list(reference), 'referenceEvidence': reference_evidence,
            'bodyModels': bodies, 'pantographCount': len(frames), 'attachments': frames,
            'source': provenance(car)}


def provenance(asset):
    return {'archive': asset.path.name, 'directory': asset.root, 'members': {
        name: dict(pin, crc32=asset.members()[name]['chk']) for name, pin in asset.pins.items()}}


def prepare(pant_archive, pant_key, output, car_archive=None, car_key=None):
    reject_link(output.parent)
    reject_link(output)
    output.parent.mkdir(parents=True, exist_ok=True)
    with ExitStack() as scope, tempfile.TemporaryDirectory(dir=output.parent, prefix='.prepare-pantograph-') as tmp:
        dependency, source = select_asset(scope, pant_archive, pant_key)
        if source.kind != 'pantograph':
            raise ValueError('Requested dependency is not kind pantograph')
        path, clip_path, recipe = pantograph_files(source.config)
        original = dependency.read(path)
        animation = dependency.read(clip_path)
        kin = Kin(animation)
        if kin.info['version'] != 100 or not 1 < len(kin.frames) == kin.info['frames'] or kin.info['fps'] <= 0:
            raise ValueError('Pantograph requires a supported timed native KIN 100 animation')
        stage = Path(tmp) / 'prepared'
        raw = Path(tmp) / 'sources'
        asset_root = raw / 'pantograph'
        # Preserve exact source textures and relative descriptor paths while converting.
        # Meshes, KIN, screenshots and unrelated records need no temporary extraction.
        for name in dependency.members():
            if name.endswith(('.texture', '.texture.txt', '.tga', '.png', '.jpg', '.bmp')) and not name.endswith('thumbnail.jpg'):
                target = asset_root / name
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes(dependency.read(name))
        conversion = WagonConversion(raw)
        parts, parsed, sha = conversion.mesh(dependency, PurePosixPath('pantograph'), path, f'{label(pant_key)}/pantograph', True)
        bones = skeleton(original)
        parents = {part['parent'] for part in parts if part['parent'] is not None}
        if not parents or not parents <= {bone['name'] for bone in bones} or any(not parents <= frame.keys() for frame in kin.frames):
            raise ValueError('A pantograph rigid parent is missing from its exact skeleton or KIN')
        for part, (_, vertices, indices, _) in zip(parts, conversion.meshes, strict=True):
            raw_vertices = b''.join(struct.pack('<8f', *vertex) for vertex in vertices)
            part['sourceGeometrySha256'] = digest(raw_vertices + struct.pack(f'<{len(indices)}I', *indices))
        stage.mkdir()
        conversion.mesh_file(stage / 'meshes.bin')
        if conversion.images:
            (stage / 'textures').mkdir()
            for name, image in conversion.images.items():
                (stage / 'textures' / name).write_bytes(image)
        (stage / 'kin').mkdir()
        clip_sha = digest(animation)
        (stage / 'kin' / (clip_sha + '.kin')).write_bytes(animation)
        car_plan = None
        if car_archive is not None:
            car, owner = select_asset(scope, car_archive, car_key)
            car_plan = car_mount_plan(car, owner, pant_key)
        pack = {'schema': 'trainzlab-local-pantograph-preparation/1', 'kind': 'pantograph',
                'kuid': list(pant_key), 'name': source.name, 'recipe': recipe,
                'model': {'source': path, 'sha256': sha, 'bones': bones, 'attachments': parsed['attachments']},
                'animation': {'sourceFile': clip_path, 'file': f'kin/{clip_sha}.kin', 'sha256': clip_sha,
                              'frames': kin.info['frames'], 'fps': kin.info['fps']},
                'parts': parts, 'materials': conversion.materials, 'meshesSha256': digest((stage / 'meshes.bin').read_bytes()),
                'textures': {name: digest(image) for name, image in conversion.images.items()},
                'source': provenance(dependency), 'traincar': car_plan}
        write_json(stage / 'pantograph.json', pack)
        if output.exists():
            if not same_tree(stage, output):
                raise ValueError('A different pantograph preparation already owns the destination')
        else:
            stage.rename(output)
        return pack


def catalogue_rows(pack, traincar_key, body_model, body_model_key, first_mesh, first_part):
    """Build existing animation and mesh-slot schema rows for an independently admitted traincar."""
    owner = pack['traincar']
    if owner is None or owner['kuid'] != list(traincar_key) or min(first_mesh, first_part) < 0:
        raise ValueError('Pantograph package does not bind this exact car KUID')
    body = next((row for row in owner['bodyModels'] if row['sha256'] == body_model['sha256']), None)
    if body is None:
        raise ValueError('Admitted car body bytes differ from the original pantograph mount owner')
    measured = attachment_frames(body_model)
    if measured != owner['attachments']:
        raise ValueError('Admitted car ATCH words differ from their original source')
    model_key = 'pantograph:' + label(pack['kuid'])
    model = pack['model']
    parts = [{'ordinal': first_part + index, 'meshId': first_mesh + part['meshId'],
              'name': part['mesh'], 'model': model_key, 'bogey': False, 'bogieOrdinal': -1,
              'parent': part['parent'], 'sourceGeometrySha256': part['sourceGeometrySha256']}
             for index, part in enumerate(pack['parts'])]
    slots = [{'name': f"pantograph:{frame['name']}", 'model': model_key, 'animation': model_key,
              'parts': [part['ordinal'] for part in parts], 'autoCreate': 1, 'animationLoopSpeed': None,
              'attachmentName': frame['name'], 'attachment': {'model': body_model_key, 'modelSha256': body['sha256'],
                                                               'position': frame['position'], 'orientation': frame['orientation']},
              'queues': []}
             for frame in measured]
    return {'models': {model_key: model}, 'animations': {model_key: pack['animation']}, 'parts': parts, 'slots': slots}


def parse_key(text):
    try:
        return checked_key(*map(int, text.split(':')))
    except (TypeError, ValueError) as error:
        raise argparse.ArgumentTypeError('Expected an exact user:content:revision KUID') from error


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--pantograph-archive', type=Path, required=True)
    parser.add_argument('--pantograph', type=parse_key, required=True)
    parser.add_argument('--traincar-archive', type=Path)
    parser.add_argument('--traincar', type=parse_key)
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()
    if (args.traincar_archive is None) != (args.traincar is None):
        parser.error('--traincar-archive and --traincar are required together')
    pack = prepare(args.pantograph_archive, args.pantograph, args.out, args.traincar_archive, args.traincar)
    count = pack['traincar']['pantographCount'] if pack['traincar'] else 0
    print(f"Prepared {label(pack['kuid'])}, {len(pack['parts'])} parts, {pack['animation']['frames']} KIN frames, {count} original slots")


if __name__ == '__main__':
    main()
