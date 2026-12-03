"""Fix 11 copy of fix10-delivery-20261123/regression.py (live-viewer preview checks); same 15 groups."""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile
from uuid import uuid4

here = Path(__file__).absolute().parent
root = here.parent / 'TrainsLabZ'
art = root / 'artifacts'
lane = art / 'build97-fix10-20261123'
jobs = []
for route in ['black-forest', 'british-midlands', 'usa-city-and-country', 'outback-australia']:
    for name, source in [('obj', 'Objects97.cs'), ('ts', 'Trackside97.cs')]:
        jobs.append((f'{name}-{route}', art/'build97-20261111'/source, 600, [f'OBJ97_ROUTE={route}']))
jobs += [(name, art / subdir / source, timeout, options) for name, subdir, source, timeout, options in [
    ('sv96', 'build97-fix4-20261112', 'Surveyor96Check97f4.cs', 600, []),
    ('sessions', 'build94-20261110', 'SessionsProbe94.cs', 900, []),
    ('derail', 'build97-20261111', 'Derail97.cs', 600, []),
    ('smoke', 'build97-20261111', 'Smoke97.cs', 600, []),
    ('newroute', 'build97-fix1-20261112', 'NewRoute97f1.cs', 700, []),
    ('boards', 'build97-fix1-20261112', 'Boards97f1.cs', 700, []),
    ('svfix4', 'build97-fix4-20261112', 'SvFix4.cs', 600,
        ['SVT_NOUNLOCK=1', 'TRAINZLAB_MOBILE_DISPLAY_TEST=1'])]]
jobs.sort(key=lambda job: {'sv96':0,'sessions':1}.get(job[0],2))
group_names = [job[0] for job in jobs]
parser = argparse.ArgumentParser(
    description='Run the serial desktop regression gate or an explicit Build 98 selection.',
    epilog='Groups: ' + ', '.join(group_names))
parser.add_argument('prefix', help='Evidence label')
parser.add_argument('stage', help='Stage name under build93-validation-20261109, or an absolute path')
parser.add_argument('retries', nargs='*', metavar='GROUP[:rN]',
                    help='Retry named groups and fill missing groups for the complete gate')
parser.add_argument('--only', nargs='+', action='extend', metavar='GROUP',
                    help='Start fresh runs for only these Build 98 groups and write a targeted receipt')
args = parser.parse_args()
stage = args.stage
stage_name = Path(stage).name
payload = Path(stage) if Path(stage).is_absolute() else art / 'build93-validation-20261109' / stage
canonical_assets = (payload / 'TrainzResources' / 'manifest.json').is_file()
build98 = stage_name.startswith('stage-r98-')
prefix = args.prefix
selected = args.only
retry_groups = {}
if selected:
    if not build98 or args.retries:
        parser.error('--only requires a Build 98 stage and cannot be combined with positional retries')
    if len(set(selected)) != len(selected) or set(selected) - set(group_names):
        parser.error('Unknown or repeated regression group in --only')
    if not prefix or re.search(r'[<>:"/\\|?*\x00-\x1f]', prefix):
        parser.error('The targeted prefix must be a valid file name component')
    prefix += '-selected-' + uuid4().hex[:12]
    jobs = [job for job in jobs if job[0] in selected]
    selected = [job[0] for job in jobs]
else:
    for request in args.retries:
        name, _, revision = request.partition(':')
        if revision and (not revision.startswith('r') or not revision[1:].isdigit()):
            parser.error('Expected a retry like sv96:r2')
        retry_groups[name] = '-retry' + ('-' + revision if revision else '')
    if set(retry_groups) - set(group_names) or len(retry_groups) != len(args.retries):
        parser.error('Unknown or repeated regression group')
summary = prefix if not args.retries else prefix + '-retry-' + '-'.join(
    request.replace(':', '-') for request in args.retries)
summary_path = here / (summary + '.json')


def focused_surveyor_source():
    # The desktop runner creates a real window. Windows can leave it unfocused after
    # startup, in which case the game intentionally suppresses all camera motion.
    focus_check = (art/'build97-fix4-20261112/Surveyor96Check97f4.cs').read_text(encoding='utf-8-sig')
    old = 'Pump(5);var start=(Vector3)Get(camera,"Position")!;'
    assert focus_check.count(old) == 1
    focus_check = focus_check.replace(old, '''window.Focus();
    Until(()=>window.IsFocused,180); Check("editor window focused for camera input",window.IsFocused);
    Pump(5);var start=(Vector3)Get(camera,"Position")!;''')
    # Fix 11: the Surveyor viewer is live (SurveyorPreview97f11.cs); the retired static cache stays empty, so the three
    # "preview rendered" checks look at the live viewer's loaded asset kind, image and failure flag instead.
    old_preview = 'foreach(System.Collections.DictionaryEntry e in cache)if(((string)e.Key).StartsWith("sv96p:"+kind+":")&&e.Value is not null)return true;return false;}'
    assert focus_check.count(old_preview) == 1
    focus_check = focus_check.replace(old_preview, 'var loaded97f11=Get(window,"_svLiveLoaded97f11");return loaded97f11 is System.Runtime.CompilerServices.ITuple t97f11&&(char)t97f11[0]! ==kind[0]&&Get(window,"_svLiveFailed97f11") is false&&Get(window,"_svLiveImage97f11") is not null;}')
    if '97f12' in stage_name or '97f13' in stage_name or build98:
        old_parts = 'var kuid=Get(Get(stock[0],"Vehicle")!,"Resource")!;var parts=(System.Collections.IEnumerable?)typeof(TrainzLabWindow).GetMethod("SurveyorPreviewParts96",F)!.Invoke(null,new object[]{editor,\'t\',kuid});'
        assert focus_check.count(old_parts) == 1
        focus_check = focus_check.replace(old_parts, '''var parts=((System.Collections.IEnumerable)Get(window,"_svLiveMeshes97f11")!).Cast<System.Runtime.CompilerServices.ITuple>().Select(row=>row[1]!);''')
    if build98:
        stale_preview = 'var loaded97f11=Get(window,"_svLiveLoaded97f11");return loaded97f11 is System.Runtime.CompilerServices.ITuple t97f11&&(char)t97f11[0]! ==kind[0]&&Get(window,"_svLiveFailed97f11") is false&&Get(window,"_svLiveImage97f11") is not null;}'
        assert focus_check.count(stale_preview) == 1
        # An allocated target or a previous selection of the same kind is not
        # proof that the live viewer rendered the currently requested asset.
        focus_check = focus_check.replace(stale_preview, '''var loaded=Get(window,"_svLiveLoaded97f11");
     var wanted=Get(window,"_svLiveWanted97f11");
     return loaded is System.Runtime.CompilerServices.ITuple tuple&&Equals(tuple[0],kind[0])&&Equals(loaded,wanted)&&
      Get(window,"_svLiveLoadedValid97f11") is true&&Get(window,"_svLiveFailed97f11") is false&&
      Get(window,"_svLiveImage97f11") is not null&&
      Get(window,"_svLiveMeshes97f11") is System.Collections.ICollection {Count:>0};}''')
    return focus_check


def bind_probe_paths(code, canonical_assets):
    if canonical_assets:
        old = 'Path.Combine(payload,"assets")'
        if code.count(old) != 1:
            raise ValueError('Expected one explicit asset directory in the desktop probe')
        code = code.replace(old, 'Path.Combine(payload,"TrainzResources")')
    # Older candidates write to the original copies directory. New candidates
    # publish under UserData even when they use a legacy assets installation.
    old = 'string copies=Path.Combine(output,"state","surveyor","copies");'
    code = code.replace(old, '''string copies=Path.Combine(output,"state","UserData","local","routes","surveyor");
   if(!Directory.Exists(copies))copies=Path.Combine(output,"state","surveyor","copies");''')
    return code


stage_path = payload.resolve() if build98 else None
stage_dll = sha256((stage_path / 'TrainzLab.dll').read_bytes()).hexdigest() if build98 else None
results = []
if selected:
    selection_receipt = dict(schema='trainzlab-build98-regression-selection/1', mode='targeted',
        candidate=str(stage_path), candidateSha256=stage_dll, selectedGroups=selected,
        unselectedGroups=[name for name in group_names if name not in selected],
        fullGateGroupCount=len(group_names), passed=None, results=results)
    with summary_path.open('x', encoding='utf-8') as report:
        json.dump(selection_receipt, report, indent=2)
        report.write('\n')
    print('Targeted regression receipt:', summary_path, flush=True)
for name, source, timeout, options in jobs:
    tag = prefix + '-' + name + retry_groups.get(name, '')
    run = lane / 'runs' / tag
    run_exists = run.exists()
    if selected and run_exists:
        raise SystemExit('Targeted run already exists: ' + str(run))
    if not run_exists:
        print('Starting', name, flush=True)
        generated = name == 'sv96'
        if generated:
            original = focused_surveyor_source()
            source = source.with_name('Surveyor96Focused.cs')
        else:
            original = source.read_text(encoding='utf-8-sig')
        code = bind_probe_paths(original, canonical_assets)
        with tempfile.TemporaryDirectory(prefix='build98-regression-') as temporary:
            if generated or code != original:
                source = Path(temporary) / source.name
                source.write_text(code, encoding='utf-8')
            if selected:
                expected_source = sha256(source.read_bytes()).hexdigest()
            cmd = [sys.executable, '-I', str(lane/'run97f10.py'), str(source), tag, stage, *options]
            runner_exit = subprocess.run(cmd, cwd=lane, env=dict(os.environ, RUN94_TIMEOUT=str(timeout)),
                                         check=False).returncode
    receipt = json.loads((run/'result.json').read_text('utf-8-sig')) if (run/'result.json').exists() else {}
    failed = [c for c in receipt.get('checks', []) if c.get('ok') is False]
    passed = receipt.get('passed') is True and not failed
    error = receipt.get('error')
    execution_path = run / 'execution.json'
    execution = {}
    if (selected or (build98 and receipt)) and execution_path.is_file():
        execution = json.loads(execution_path.read_text(encoding='utf-8-sig'))
    if build98 and receipt:
        actual_dll = execution.get('assemblies', {}).get('TrainzLab.dll')
        candidate = execution.get('candidate')
        if actual_dll != stage_dll or not candidate or Path(candidate).resolve() != stage_path:
            passed = False
            error = 'Execution receipt does not identify the requested Build 98 stage and DLL.'
        elif selected and execution.get('sourceSha256') != expected_source:
            passed = False
            error = 'Execution receipt does not identify the selected probe source.'
    if selected and not receipt:
        error = f'Runner exited {runner_exit} without a result receipt.'
    elif selected and passed and runner_exit != 0:
        passed = False
        error = f'Runner returned exit code {runner_exit} despite a passing result receipt.'
    result = dict(name=name, passed=passed, checks=len(receipt.get('checks', [])), failed=failed, error=error,
                  candidateSha256=stage_dll, result=str(run/'result.json'))
    results.append(result)
    if selected:
        result.update(sourceSha256=expected_source, executedSourceSha256=execution.get('sourceSha256'),
                      execution=str(execution_path), timeoutSeconds=timeout)
        if not receipt or len(results) == len(jobs):
            selection_receipt['passed'] = len(results) == len(jobs) and all(r['passed'] for r in results)
        pending_summary = summary_path.with_suffix('.tmp')
        pending_summary.write_text(json.dumps(selection_receipt, indent=2)+'\n', encoding='utf-8')
        pending_summary.replace(summary_path)
    else:
        summary_path.write_text(json.dumps(results, indent=2)+'\n', encoding='utf-8')
    print(name, 'PASS' if passed else 'FAIL', flush=True)
    if not receipt:
        break  # infrastructure failure: fix the runner before repeating across all routes
sys.exit(0 if len(results)==len(jobs) and all(r['passed'] for r in results) else 1)
