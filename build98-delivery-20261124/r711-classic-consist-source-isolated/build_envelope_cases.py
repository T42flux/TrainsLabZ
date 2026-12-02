"""Wrap the independent authored source configs in the measured Classic CDP document layout."""

import argparse
import base64
import json
from pathlib import Path
import shutil
import struct


def chunk(name, mode, body):
    name = name.encode() + b'\0'
    return struct.pack('<IB', len(name) + len(body) + 2, len(name)) + name + bytes([mode]) + body


def signal(name, text):
    return chunk(name, 3, text.encode() + b'\0')


def envelope(body, version):
    return b'ACS$' + struct.pack('<III', version, 0, len(body)) + body


def table(name, keys):
    def row(index, key):
        user, content, version = map(int, key.split(':'))
        return chunk(str(index), 13, struct.pack('<II', user | version << 25, content))

    return chunk(name, 0, b''.join(row(index, key) for index, key in enumerate(keys)))


def main(source, output):
    output.mkdir(exist_ok=False)
    fixture = json.loads((source / 'fixture.json').read_text())
    expected = fixture['expected']
    keys = [row['kuid'] for row in expected]
    dependencies = list(dict.fromkeys(car['kuid'] for row in expected for car in row['vehicles']))
    config_paths = [source / 'loose' / row['folder'] / 'config.chump' for row in fixture['python']['loose']['assets']]
    asset_configs = [path.read_bytes()[16:] for path in config_paths]
    png = base64.b64decode('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aB9kAAAAASUVORK5CYII=')

    def make(name, *, version=1, contents=keys, refs=dependencies, obsolete=(), license='Original author permits local use.',
             extra=b'', docs=b'', legacy_compression=False):
        compression = b'LZSS\0\0' if legacy_compression else b'LZSS\0'
        assets = chunk('assets', 0, b''.join(
            chunk('<KUID2:' + key + '>', 0, data + chunk('files', 0, docs) + chunk('compression', 3, compression))
            for key, data in zip(keys, asset_configs, strict=True)))
        metadata = table('contents-table', contents) + table('kuid-table', refs) + table('obsolete-table', obsolete)
        document = signal('kind', 'archive') + chunk('package-version', 1, struct.pack('<i', 1))
        descr = signal('username', 'Authored consist package') + signal('description', 'Two synthetic consists.') + signal('license', license)
        descr += signal('author', 'Fixture author') + signal('organisation', 'Fixture group') + signal('contact-email', '')
        descr += signal('contact-website', '') + chunk('thumbnail', 4, png)
        data = assets + metadata + document if version else document + assets + metadata + descr
        (output / name).write_bytes(envelope(data + extra, version))

    make('ordinary.cdp')
    make('legacy-description.cdp2', version=0, legacy_compression=True)
    make('mismatched-contents.cdp', contents=keys[:1])
    make('unknown-dependency.cdp', refs=dependencies + ['8123456:410099:2'])
    make('obsolete-action.cdp', obsolete=dependencies[:1])
    make('restricted-package.cdp', version=0, license='Payware, all rights reserved.')
    make('asset-document.cdp', docs=chunk('Readme.txt', 4, b'Fixture payload'))
    make('unknown-document-field.cdp', extra=chunk('extra-files', 0, b''))
    (output / 'asset-rights.chump').write_bytes(envelope(asset_configs[0] + signal('license', 'Payware'), 1))
    (output / 'not-classic.cdp').write_bytes(b'Unrecognized input')
    selected = output / 'loose-document' / config_paths[0].parent.name
    selected.mkdir(parents=True)
    shutil.copyfile(config_paths[0], selected / 'config.chump')
    (selected / 'Readme.txt').write_text('Synthetic source documentation', encoding='utf-8')


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('source', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    main(args.source, args.output)
