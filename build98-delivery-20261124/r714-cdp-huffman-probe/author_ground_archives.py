"""Write complete authored groundtexture CDPs using each adaptive member mode."""

import argparse
import hashlib
import json
from pathlib import Path
import struct

from author_cases import Member, StrictBits, lzss


def field(name, kind, data):
    encoded_name = name.encode('ascii') + b'\0'
    return struct.pack('<IB', len(encoded_name) + len(data) + 2, len(encoded_name)) + encoded_name + bytes([kind]) + data


def text(name, value):
    return field(name, 3, value.encode('ascii') + b'\0')


def envelope(data):
    return struct.pack('<4sIII', b'ACS$', 1, 0, len(data)) + data


def encode(raw, mode, level):
    member = Member(mode, level)
    offset = 0
    while offset < len(raw):
        distance = 4
        length = 0
        while offset >= distance and length < min(259, len(raw) - offset):
            if raw[offset + length] != raw[offset + length - distance]:
                break
            length += 1
        if length < 3:
            member.literal(raw[offset])
            offset += 1
        else:
            for index, (base, extra) in enumerate(lzss.LENGTH_TABLE):
                delta = length - base - 3
                if 0 <= delta < 1 << extra:
                    member.match(index, delta, distance)
                    break
            else:
                raise AssertionError(length)
            offset += length
    assert member.raw == raw
    member.emit(member.tokens, 272)
    return member.bytes()


def main(output):
    output.mkdir(exist_ok=False)
    lzss.BitReader = StrictBits
    content, user, version = 194151, 8123456, 2
    identity = f'{user}:{content}:{version}'
    packed_key = struct.pack('<II', user | version << 25, content)
    config = (field('kuid', 13, packed_key) + text('kind', 'groundtexture') +
              text('username', 'Authored Adaptive Gravel') + text('texture', 'gravel.tga'))
    width, height = 29, 23
    pixels = b''.join(bytes((31 + row * 6, 227 - row * 9, 41 + row * 8, 255)) * width for row in range(height))
    texture = struct.pack('<BBBHHBHHHHBB', 0, 0, 2, 0, 0, 0, 0, 0, width, height, 32, 0x28) + pixels
    loose = output / 'loose'
    loose.mkdir()
    (loose / 'config.chump').write_bytes(envelope(config))
    (loose / 'gravel.tga').write_bytes(texture)

    def archive(texture_member):
        files = field('files', 0, field('gravel.tga', 4, struct.pack('<I', len(texture)) + texture_member))
        asset = field(f'kuid2:{identity}', 0, config + text('compression', 'LZSS') + files)
        wrapper = (field('assets', 0, asset) + field('contents-table', 0, field('0', 13, packed_key)) +
                   field('kuid-table', 0, b'') + field('obsolete-table', 0, b'') + text('kind', 'archive') +
                   field('package-version', 1, struct.pack('<I', 1)))
        return envelope(wrapper)

    fixtures = {}
    for mode, level in ((0, 7), (1, 9), (2, 15)):
        encoded = encode(texture, mode, level)
        assert lzss.decompress_lzss(encoded, len(texture)) == texture and len(encoded) < len(texture)
        name = f'ground-mode-{mode}.cdp'
        data = archive(encoded)
        (output / name).write_bytes(data)
        fixtures[name] = dict(sha256=hashlib.sha256(data).hexdigest(), compressedLength=len(encoded), level=level)
        if mode == 2:
            (output / 'ground-truncated.cdp').write_bytes(archive(encoded[:len(encoded) // 2]))

    manifest = dict(kuid=identity, width=width, height=height, decodedTextureBytes=len(texture), fixtures=fixtures,
                    sourceTextureSha256=hashlib.sha256(texture).hexdigest(), sourceConfigSha256=hashlib.sha256(envelope(config)).hexdigest())
    (output / 'ground-expected.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('output', type=Path)
    main(parser.parse_args().output)
