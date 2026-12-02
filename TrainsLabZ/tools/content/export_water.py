"""Map-parametric source water export for classic GND v13/v14.

Keep cell IDs, board origins, f32 heights, route colour and resolved KUID.
20 m water tiles occupy the 36x36 water lattice of each 720 m board;
terrain depth testing provides the shoreline without modifying source tiles.
Unsupported section/header/material formats fail instead of substituting water.
"""
import hashlib
import json
import math
import re
import struct
from pathlib import Path

from gnd_read import parse_gnd
from kuid_resolver import Resolver
from ja_format import JaArchive
from texture_decode import decode_texture, png_bytes
from chump_read import decode_kuid, parse_chump


def read_water_geometry(route, *, classic_pc_source_sha256=None, allow_classic_pc=False):
    source = Path(route) / 'mapfile.gnd'
    blob = source.read_bytes()
    version, sections, _ = parse_gnd(source)
    if version not in (13, 14) or any(s.stype != b'sceS' for s in sections):
        raise ValueError('Water export requires validated classic GND v13/v14')
    p = 8 + len(sections) * 20
    sentinel, table_version, keys = struct.unpack_from('<III', blob, p)
    first_board = min(s.vertex_offset for s in sections)
    source_hash = hashlib.sha256(blob).hexdigest()
    if sentinel == 0xffffffff and table_version == 1 and keys <= 1024:
        # Mobile classic keyframe stride is 104 bytes in both tested versions.
        # The native date, wind and snow fields take 16 bytes after the keys.
        color_offset = p + 28 + keys * 104 + 16
    elif version == 13 and first_board >= p + 56 and (
            source_hash == classic_pc_source_sha256 or
            allow_classic_pc and sentinel <= 1024 and first_board == p + 20 + sentinel * 104 + 56):
        # Northbay TS10's PC form ends in the same colour and KUID words, then
        # the enclosing classic records' version words and terminal marker.
        if struct.unpack_from('<8I', blob, first_board - 32) != (5, 13, 0xffffffff, 16, 0xfeedceeb, 5, 13, 0xffffffff):
            raise ValueError('Unsupported source PC water trailer')
        color_offset = first_board - 56
        config = parse_chump((Path(route) / 'config.chump').read_bytes())
        content, packed = struct.unpack_from('<II', blob, color_offset + 16)
        key = decode_kuid(struct.pack('<II', packed, content))
        if config.get('water') != {'kuid': f'{key[0]}:{key[1]}', 'version': key[2]}:
            raise ValueError('The PC water KUID differs from the declared source config')
    else:
        raise ValueError('Unsupported source diurnal header')
    if color_offset + 24 > first_board:
        raise ValueError('Water header overlaps section data')
    color = list(struct.unpack_from('<4f', blob, color_offset))
    low, high = struct.unpack_from('<II',blob,color_offset + 16)
    kuid = decode_kuid(struct.pack('<II',high,low))
    if not all(math.isfinite(c) and 0 <= c <= 1 for c in color):
        raise ValueError('Invalid source water colour')
    cells = []
    seen = set()
    for s in sections:
        for w in s.water:
            if not (0 <= w['h'] < 36 and 0 <= w['v'] < 36 and math.isfinite(w['height'])):
                raise ValueError('Invalid native water cell')
            key = (s.origin_h * 36 + w['h'], s.origin_v * 36 + w['v'])
            if key in seen:
                raise ValueError('Duplicate native water cell')
            seen.add(key)
            cells.append(dict(boardH=s.origin_h, boardV=s.origin_v, **w))
    out = dict(schema='source-water/1', sourceSha256=source_hash,
               gndVersion=version, colorOffset=color_offset, color=color,
               kuid=list(kuid), tileMetres=20, boardMetres=720,
               cellCount=len(cells), cells=cells)
    return out


def _check_water_opacity_container(blob):
    if (len(blob) < 52 or blob[:4] != b'JIRF' or blob[8:16] != b'MMTFINFO' or
            struct.unpack_from('<I', blob, 4)[0] != len(blob) - 8):
        raise ValueError('Invalid baked water opacity texture header')
    info_size = struct.unpack_from('<I', blob, 16)[0]
    mip_count, width, height = struct.unpack_from('<I8xII', blob, 28)
    pos = 20 + info_size
    if (info_size < 32 or pos > len(blob) or not 1 <= mip_count <= 16 or
            not 1 <= width <= 4096 or not 1 <= height <= 4096):
        raise ValueError('Invalid baked water opacity texture extent')
    for _ in range(mip_count):
        if pos + 8 > len(blob) or blob[pos:pos + 4] != b'MMAP':
            raise ValueError('Missing baked water opacity mip')
        extent = struct.unpack_from('<I', blob, pos + 4)[0]
        pos += 8 + extent
        if not extent or pos > len(blob):
            raise ValueError('Invalid baked water opacity mip extent')
    if pos != len(blob):
        raise ValueError('Unexpected baked water opacity texture data')


def decode_water_material(contents, *, strict=False):
    """Read the Classic water2 settings and baked opacity image."""
    texts = {name: re.sub(r'//[^\n]*', '', contents[name].decode('utf-8-sig'))
             for name in ('water.config.txt', 'water.anim.txt')}

    def numbers(filename, key, count=1):
        text = texts[filename]
        matches = re.findall(r'\b' + key + r'\s*=\s*([^;\r\n]+)', text)
        if not matches:
            raise ValueError('Missing water setting ' + key)
        raw = matches[0].strip()
        if strict:
            if raw.startswith('(') and raw.endswith(')'):
                raw = raw[1:-1]
            fields = [field.strip() for field in raw.split(',')]
            number = r'[-+]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][-+]?\d+)?'
            if len(matches) != 1 or not all(re.fullmatch(number, field) for field in fields):
                raise ValueError('Invalid or duplicate water setting ' + key)
        else:
            fields = re.findall(r'[-+]?\d*\.?\d+(?:[eE][-+]?\d+)?', raw)
        values = [float(field) for field in fields]
        if len(values) != count or not all(math.isfinite(v) for v in values):
            raise ValueError('Invalid water setting ' + key)
        return values if count != 1 else values[0]

    settings = dict(materialColor=numbers('water.config.txt','materialColor',4),
                    opacityAmount=numbers('water.config.txt','opacityAmount'),
                    scroll=numbers('water.config.txt','UVScrollVelocity',2),
                    uvScale=numbers('water.config.txt','TileUVScale',2),
                    maxAmplitude=numbers('water.config.txt','MaxAmp'),
                    period=numbers('water.anim.txt','AnimPeriod'),
                    worldSize=numbers('water.anim.txt','AnimWorldSize'),
                    frequency=numbers('water.anim.txt','AnimPerlinFreq'),
                    speed=numbers('water.anim.txt','AnimPerlinSpeed'),
                    octaves=numbers('water.anim.txt','AnimPerlinOctaves'),
                    normalScale=numbers('water.anim.txt','AnimScaleNormXY'))
    if settings['maxAmplitude'] != 0 or settings['period'] <= 0 or settings['worldSize'] <= 0:
        raise ValueError('Unsupported water displacement or animation size')
    if strict:
        opacity = re.findall(r'\bopacityTex\s*=\s*([^;\r\n]+)', texts['water.config.txt'], re.I)
        if len(opacity) != 1 or not re.fullmatch(r'(?:WaterOpacity\.texture|"WaterOpacity\.texture")',
                                                opacity[0].strip(), re.I):
            raise ValueError('Expected the authored local WaterOpacity.texture reference')
        manager = re.findall(r'\bWaterManager\b[^\r\n{]*', texts['water.config.txt'])
        animation = re.findall(r'\bAnimName\b[^;\r\n]*', texts['water.anim.txt'])
        if (manager and (len(manager) != 1 or not re.fullmatch(
                r'WaterManager\s*\(\s*"WaterManagerGeneric"\s*\)', manager[0].strip())) or
                animation and (len(animation) != 1 or not re.fullmatch(
                    r'AnimName\s*=\s*WaterAnimationPN', animation[0].strip()))):
            raise ValueError('Unsupported water manager or normal generator')
        octaves = settings['octaves']
        if (not 0 <= settings['opacityAmount'] <= 1 or not 1 <= octaves <= 8 or not octaves.is_integer() or
                any(not 0 <= value <= 1 for value in settings['materialColor'])):
            raise ValueError('Unsupported source water material settings')
        try:
            for value in settings.values():
                words = value if isinstance(value, list) else [value]
                struct.pack('<' + 'f' * len(words), *words)
        except OverflowError as error:
            raise ValueError('Water setting is outside the float32 range') from error
        for key in ('period', 'worldSize'):
            if struct.unpack('<f', struct.pack('<f', settings[key]))[0] <= 0:
                raise ValueError('Water setting must remain positive as float32: ' + key)
        _check_water_opacity_container(contents['wateropacity.texture'])
    rgba, codec, width, height = decode_texture(contents['wateropacity.texture'])
    return settings, png_bytes(rgba), codec, width, height


def export_water(route, target, resources=None, resolver=None, *, classic_pc_source_sha256=None):
    out = read_water_geometry(route, classic_pc_source_sha256=classic_pc_source_sha256)
    cells, kuid, source_hash = out['cells'], tuple(out['kuid']), out['sourceSha256']
    target = Path(target)
    target.mkdir(parents=True, exist_ok=True)
    if cells:
        resolver = resolver or Resolver(**({'resources':resources} if resources else {}), verbose=False)
        # Revision 127 is the classic erased revision, not a concrete asset.
        requested = (kuid[0],kuid[1],0) if kuid[2] == 127 else kuid
        entity = resolver.resolve(requested, referrer='GND water', required=True)
        if entity is None:
            raise ValueError('Missing source water KUID ' + str(kuid))
        cfg = resolver.config(entity)
        if cfg.get('kind') != 'water2':
            raise ValueError('Unsupported water asset kind: ' + str(cfg.get('kind')))
        contents = {}
        with JaArchive(str(Path(resolver.resources) / entity.archive)) as archive:
            for r in archive.records:
                name = r['name'].replace('\\','/')
                if name.lower().startswith(entity.dir.lower() + '/'):
                    data, complete, _ = archive.get_data(r, allow_partial=False)
                    if not complete:
                        raise ValueError('Incomplete water asset')
                    contents[name.rsplit('/',1)[-1].lower()] = data
        settings, opacity, codec, width, height = decode_water_material(contents)
        (target/'water_opacity.png').write_bytes(opacity)
        out.update(settings=settings, opacityFile='water_opacity.png',
                   asset=dict(archive=entity.archive,directory=entity.dir,
                              configSha256=entity.config_sha256,codec=codec,width=width,height=height),
                   appearanceModel='source colour/opacity; periodic gradient-noise normals (native generator parity unproved)')
    (target/'water.json').write_text(json.dumps(out,indent=1)+'\n',encoding='utf-8')
    return dict(file='water.json', schema=out['schema'],cellCount=len(cells),sourceSha256=out['sourceSha256'])


if __name__ == '__main__':
    import argparse
    ap=argparse.ArgumentParser()
    ap.add_argument('--route',required=True); ap.add_argument('--map',required=True)
    args=ap.parse_args()
    contract=export_water(args.route,args.map)
    manifest=Path(args.map)/'manifest.json'
    data=json.loads(manifest.read_text(encoding='utf-8-sig'));data['water']=contract
    manifest.write_text(json.dumps(data,indent=1)+'\n',encoding='utf-8')
    print(json.dumps(contract))
