"""Exercise the regression CLI with a disposable fake launcher. No game runs.

Use --r446 to compare prepared inputs and merge the retained r446 receipts.
"""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile


REPO = Path(__file__).absolute().parents[1]
WRAPPER = Path('build98-delivery-20261124/regression98.py')
WINDOW_HELPERS = tuple(WRAPPER.with_name(name) for name in (
    'trackside_fixture_view98.py', 'regression_window_layout98.py', 'Build98RouteGeometryFramesR558.generated.cs',
))
RECIPE = Path('fix11-delivery-20261123/regression_fix13.py')
ART = Path('TrainsLabZ/artifacts')
LANE = ART / 'build97-fix10-20261123'
SOURCES = {
    'build97-20261111': ['Objects97.cs', 'Trackside97.cs', 'Derail97.cs', 'Smoke97.cs'],
    'build97-fix4-20261112': ['Surveyor96Check97f4.cs', 'SvFix4.cs'],
    'build97-fix1-20261112': ['NewRoute97f1.cs', 'Boards97f1.cs'],
    'build94-20261110': ['SessionsProbe94.cs'],
}
DUMMY = r'''
from hashlib import sha256
import json, os, sys
from pathlib import Path

source, tag, candidate, *options = sys.argv[1:]
candidate = Path(candidate).resolve()
mode = os.environ['REGRESSION_FIXTURE_MODE']
lane = Path(__file__).parent
code = Path(source).read_text(encoding='utf-8-sig')
fixture_focus = 'GLFW.PollEvents();if(Get(window,"_shellFocus") is false)Call(window,"ShellFocusChanged",true,false);' in code
launch = dict(tag=tag, source=Path(source).name, options=options, timeout=os.environ['RUN94_TIMEOUT'],
              fixtureFocus=fixture_focus, nativeFocus='window.Focus();' in code,
              surveyorFixture='FunctionalWindowLayout98.RunSurveyorInput(window' in code,
              surveyorGuard='new FunctionalWindowLayout98.SurveyorActivationGuard()' in code,
              stockGuard='new FunctionalWindowLayout98.StockActivationGuard()' in code,
              tracksideNamesArg=code.count('"TracksidePositions97",false)'),
              currentTopology='Topology remains available without an Advanced drawer' in code)
with (lane / 'launches.jsonl').open('a', encoding='utf-8') as log:
    log.write(json.dumps(launch) + '\n')
run = lane / 'runs' / tag
run.mkdir(parents=True)
source_hash = sha256(Path(source).read_bytes()).hexdigest()
dll_hash = sha256((candidate / 'TrainzLab.dll').read_bytes()).hexdigest()
execution = dict(candidate=str(candidate), sourceSha256=source_hash, assemblies={'TrainzLab.dll': dll_hash})
if mode == 'source':
    execution['sourceSha256'] = 'wrong'
if mode == 'dll':
    execution['assemblies']['TrainzLab.dll'] = 'wrong'
if mode == 'path':
    execution['candidate'] = str(candidate.with_name('stage-r98-other'))
(run / 'execution.json').write_text(json.dumps(execution), encoding='utf-8')
if mode == 'no-result':
    raise SystemExit(17)
(run / 'result.json').write_text(json.dumps(dict(passed=True, checks=[dict(ok=True)])), encoding='utf-8')
if mode == 'bad-exit':
    raise SystemExit(23)
'''


def read_json(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def exercise(base, use_r446):
    for path in [WRAPPER, RECIPE, *WINDOW_HELPERS, *(ART / folder / name for folder, names in SOURCES.items() for name in names)]:
        target = base / path
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(REPO / path, target)
    fake_lane = base / LANE
    fake_lane.mkdir(parents=True)
    (fake_lane / 'run97f10.py').write_text(DUMMY, encoding='utf-8')
    launches_path = fake_lane / 'launches.jsonl'
    stage = base / 'stage-r98-446'
    if use_r446:
        stage = REPO / ART / 'build93-validation-20261109' / stage.name
    else:
        (stage / 'TrainzResources').mkdir(parents=True)
        (stage / 'TrainzResources' / 'manifest.json').write_bytes(b'{}')
        (stage / 'TrainzLab.dll').write_bytes(b'dummy DLL')
    candidate_sha = sha256((stage / 'TrainzLab.dll').read_bytes()).hexdigest()

    def invoke(prefix, *options, exit_code=0, mode='', candidate=stage, window_slot=''):
        launches_path.write_text('', encoding='utf-8')
        process = subprocess.run([sys.executable, '-B', str(base / WRAPPER), prefix, str(candidate), *options],
            env=dict(os.environ, REGRESSION_FIXTURE_MODE=mode, B98_FUNCTIONAL_WINDOW_SLOT=window_slot),
            capture_output=True, text=True, timeout=20, cwd=base)
        assert process.returncode == exit_code, (process.returncode, process.stdout, process.stderr)
        record_line = next((line for line in process.stdout.splitlines()
                            if line.startswith('Targeted regression receipt: ')), '')
        return (Path(record_line.removeprefix('Targeted regression receipt: ')) if record_line else None,
                [json.loads(line) for line in launches_path.read_text(encoding='utf-8').splitlines()])

    selected = ['sv96', 'sessions', 'ts-british-midlands', 'svfix4']
    first_path, launches = invoke('fixture', '--only', *reversed(selected))
    first = read_json(first_path)
    assert first['mode'] == 'targeted' and first['passed'] is True
    assert first['fullGateGroupCount'] == 15 and len(first['unselectedGroups']) == 11
    assert first['selectedGroups'] == [row['name'] for row in first['results']] == selected
    assert first['candidateSha256'] == candidate_sha and Path(first['candidate']) == stage.resolve()
    assert [row['timeout'] for row in launches] == ['600', '900', '600', '600']
    assert [row['source'] for row in launches] == ['Surveyor96Focused.cs', 'SessionsProbe94.cs', 'Trackside97.cs',
                                                  'Build98FocusedTouchProbe.cs']
    assert launches[2]['options'] == ['OBJ97_ROUTE=british-midlands']
    assert launches[3]['options'] == ['SVT_NOUNLOCK=1', 'TRAINZLAB_MOBILE_DISPLAY_TEST=1']
    assert [row['source'] for row in launches if row['nativeFocus']] == [
        'Surveyor96Focused.cs', 'Build98FocusedTouchProbe.cs']
    assert not any(row['surveyorFixture'] or row['surveyorGuard'] or row['stockGuard'] for row in launches)
    assert all(row['sourceSha256'] == row['executedSourceSha256'] for row in first['results'])
    assert not (base / RECIPE.parent / 'Surveyor96Focused.cs').exists()
    assert not (base / WRAPPER.parent / 'Build98FocusedTouchProbe.cs').exists()

    again_path, launches = invoke('fixture', '--only', 'sv96')
    assert again_path != first_path and len(launches) == 1 and read_json(first_path) == first
    assert read_json(again_path)['results'][0]['result'] != first['results'][0]['result']
    for mode, reason in [('source', 'probe source'), ('dll', 'stage and DLL'), ('path', 'stage and DLL'),
                         ('bad-exit', 'despite a passing'), ('no-result', 'without a result')]:
        groups = ['sv96', 'smoke'] if mode == 'no-result' else ['sv96']
        path, launches = invoke('failure', '--only', *groups, exit_code=1, mode=mode)
        failure = read_json(path)
        assert failure['passed'] is False and reason in failure['results'][0]['error'] and len(launches) == 1
    for options in [('--only', 'unknown'), ('--only', 'sv96', 'sv96'), ('sv96:r2', '--only', 'svfix4'), ('--only',)]:
        assert invoke('invalid', *options, exit_code=2) == (None, [])
    assert invoke('invalid', '--only', 'sv96', candidate='stage-r97f13-5', exit_code=2) == (None, [])
    path, launches = invoke('placed', '--only', 'ts-black-forest', 'derail', 'smoke', window_slot='right')
    assert read_json(path)['passed'] is True and len(launches) == 3
    assert [row['source'] for row in launches if row['fixtureFocus']] == ['Derail97.cs']
    assert all(row['stockGuard'] and not row['surveyorFixture'] for row in launches)
    _, launches = invoke('unplaced', '--only', 'derail')
    assert len(launches) == 1 and not launches[0]['fixtureFocus'] and not launches[0]['stockGuard']
    path, launches = invoke('placed-surveyor', '--only', 'sv96', 'svfix4', window_slot='right')
    assert read_json(path)['passed'] is True and len(launches) == 2
    assert all(row['surveyorFixture'] and row['surveyorGuard'] and not row['nativeFocus'] for row in launches)
    print('PASS selected scope, fresh evidence, probe deadlines, validation, failure receipts and window reservation')
    if not use_r446:
        side = stage.with_name(stage.name + 't1')
        shutil.copytree(stage, side)
        path, launches = invoke('side-stage', '--only', 'ts-british-midlands', 'sv96', candidate=side)
        assert read_json(path)['passed'] is True
        assert {row['source']: (row['tracksideNamesArg'], row['currentTopology']) for row in launches} == {
            'Trackside97.cs': (4, False),
            'Surveyor96Focused.cs': (0, True),
        }
        print('PASS side stages use the numbered base revision for both compatibility bindings')

    prefix = 'fixture-full'
    _, launches = invoke(prefix, 'ts-black-forest:r2')
    assert len(launches) == 15
    report = base / RECIPE.parent / (prefix + '-retry-ts-black-forest-r2.json')
    original = read_json(report)
    assert len(original) == 15 and all(row['passed'] for row in original)
    _, launches = invoke(prefix, 'ts-black-forest:r3')
    assert len(launches) == 1 and launches[0]['tag'].endswith('-ts-black-forest-retry-r3')
    print('PASS positional retries complete a new gate and continue to merge existing groups')

    if use_r446:
        prefix = 'b98-r446-reg'
        history = read_json(REPO / RECIPE.parent / (prefix + '.json'))
        for row in first['results']:
            execution = read_json(REPO / LANE / 'runs' / (prefix + '-' + row['name']) / 'execution.json')
            assert row['sourceSha256'] == execution['sourceSha256'], (row['name'], row, execution['sourceSha256'])
            assert candidate_sha == execution['assemblies']['TrainzLab.dll']
        for row in history:
            run = LANE / 'runs' / (prefix + '-' + row['name'])
            (base / run).mkdir()
            for filename in ['result.json', 'execution.json']:
                shutil.copyfile(REPO / run / filename, base / run / filename)
        assert invoke(prefix) == (None, [])
        replay = read_json(base / RECIPE.parent / (prefix + '.json'))
        assert len(replay) == 15 and all(row['passed'] for row in replay)
        checks = sum(row['checks'] for row in replay)
        assert checks == sum(row['checks'] for row in history)
        print(f'PASS four exact r446 probe source pins and retained default gate ({len(replay)} groups, {checks} checks)')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--r446', action='store_true')
    with tempfile.TemporaryDirectory(prefix='build98-regression-test-') as temporary:
        exercise(Path(temporary), parser.parse_args().r446)
