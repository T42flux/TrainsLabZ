"""Compare complete raw route imports to the same vehicles prepared in a separate CLI step."""

import argparse
from hashlib import sha256
from io import BytesIO
import json
from pathlib import Path
import shutil
import subprocess
import sys
from zipfile import ZipFile

from check_classic_vehicle_source_cli98 import write_stored_cdp
from import_local_kuid98 import config_key, read_config, source_folder
from prepare_authored_miniature_session98 import native_config


def archive_members(source):
    with ZipFile(source) as archive:
        return {name: sha256(archive.read(name)).hexdigest() for name in archive.namelist()}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ('assets', 'route_fixture', 'profile', 'wagon_fixture', 'out'):
        parser.add_argument(arg, type=Path)
    args = parser.parse_args()
    out = args.out.resolve()
    out.mkdir()
    route = args.route_fixture.resolve()
    wagon = args.wagon_fixture.resolve()
    key = json.loads((wagon / 'fixture.json').read_bytes())['wagon']
    inputs = [route/'second-map', args.profile.resolve(), route/'second-paint']
    route_options = ['--route-environment', route/'second-environment.json',
                     '--route-track-materials', route/'track-materials.json']
    commands = {}

    def invoke(name, target, arguments, failure=False):
        state = out/('state-' + name)
        cmd = [sys.executable, '-B', Path(__file__).with_name('import_local_kuid98.py'),
               '--assets', args.assets.resolve(), '--state-dir', state, '--package', target, *arguments]
        result = subprocess.run(list(map(str, cmd)), capture_output=True, timeout=150)
        (out/(name + '.log')).write_bytes(result.stdout + result.stderr)
        commands[name] = dict(exit=result.returncode, output=target.name)
        assert (result.returncode != 0) == failure and target.exists() != failure and not state.exists(), name

    combined = out / 'combined.cdp2'
    for folder in [*inputs, *(p.parent for p in (wagon/'wagon-owners').rglob('config.chump'))]:
        kuid = config_key(read_config('config.chump', (folder/'config.chump').read_bytes())['kuid'])
        shutil.copytree(folder, out/'combined-owners'/source_folder(kuid))
    write_stored_cdp(out/'combined-owners', combined)
    for mode, source in [('loose', wagon/'wagon-owners'), ('cdp2', wagon/'wagon.cdp2'),
                         ('single-archive', combined), ('older-provider', wagon/'older-bogey')]:
        separate = out/(mode + '.tlkuid')
        invoke(mode + '-vehicle', separate, ['--vehicle', key, source])
        reference = out/(mode + '-reference.zip')
        invoke(mode + '-reference', reference, [*route_options, '--vehicle-package', separate, *inputs])
        direct = out/(mode + '-direct.zip')
        direct_inputs = [source] if mode == 'single-archive' else [*inputs, source]
        invoke(mode + '-direct', direct, [*route_options, *direct_inputs])
        with ZipFile(direct) as packed, ZipFile(reference) as control:
            scene = json.loads(packed.read('scene.json'))
            expected = json.loads(control.read('scene.json'))
            companion, = scene['companionPackages']
            old, = expected['companionPackages']
            assert archive_members(BytesIO(packed.read(companion))) == archive_members(separate), mode
            assert {k:v for k,v in scene['files'].items() if k != companion} == {
                k:v for k,v in expected['files'].items() if k != old}, mode
            assert direct.read_bytes() == reference.read_bytes(), mode
            commands[mode + '-direct'].update(companion=companion, exactOuterArchive=True,
                                               archiveSha256=sha256(direct.read_bytes()).hexdigest())
    unrelated = out/'unrelated-engine'
    unrelated.mkdir()
    (unrelated/'config.chump').write_bytes(native_config('engine', '8123456:399441:1', 'Unused Engine', 'Fixture.'))
    for name, extra in [('missing-engine', [wagon/'missing-engine']), ('missing-all', []),
                        ('unreferenced-provider', [wagon/'wagon-owners', unrelated]),
                        ('conflicting-companion', ['--vehicle-package', out/'cdp2.tlkuid', wagon/'wagon-owners']),
                        ('duplicate-source', [wagon/'wagon-owners', wagon/'wagon.cdp2'])]:
        invoke(name, out/(name + '.zip'), [*route_options, *inputs, *extra], failure=True)
    same = out/'identical-explicit.zip'
    invoke('identical-explicit', same, [*route_options, '--vehicle-package', out/'loose.tlkuid', *inputs, wagon/'wagon-owners'])
    assert same.read_bytes() == (out/'loose-direct.zip').read_bytes()
    (out/'result.json').write_text(json.dumps(dict(passed=True, commands=commands), indent=2)+'\n')
    print(f'{len(commands)} public CLI calls checked')


if __name__ == '__main__':
    main()
