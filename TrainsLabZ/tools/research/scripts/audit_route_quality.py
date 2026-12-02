"""Reusable route quality gate; mechanical closure is distinct from native parity.

Usage: python audit_route_quality.py --map <mapdir> --out <audit.json>
--require-native-parity fails while owner controls remain unproved.
"""
import argparse
import hashlib
import json
import struct
from pathlib import Path
import numpy as np


def audit(map_dir):
    p=Path(map_dir)
    manifest=json.loads((p/'manifest.json').read_text(encoding='utf-8-sig'))
    curves=json.loads((p/'curve_geometry.json').read_text(encoding='utf-8-sig'))
    links=json.loads((p/'link_handles.json').read_text(encoding='utf-8-sig'))['links']
    errors=[]; measurements=[]; binaries={}
    for clazz,stem in [('rail','track'),('road','roads'),('fence','fences'),('wire','wires'),('trees','trees'),('other','other')]:
        b=(p/(stem+'.bin')).read_bytes()
        if b[:4]!=b'TLTR': raise ValueError('Invalid '+stem+' binary')
        n=struct.unpack_from('<I',b,8)[0]
        v=np.frombuffer(b,'<f4',n*3,12).reshape(-1,3)
        ecount=struct.unpack_from('<I',b,12+n*12)[0]
        edges=np.frombuffer(b,'<u4',ecount*2,16+n*12).reshape(-1,2)
        pairs={tuple(sorted(e)) for e in edges}
        binaries[clazz]=(v,pairs)
    for link in links:
        h=str(link['handle']); clazz=link['class_']
        path=curves['paths'].get(h)
        if path is None or len(path)<2:
            errors.append(dict(handle=h,reason='missing source path'));continue
        v,pairs=binaries[clazz]
        if min(path)<0 or max(path)>=len(v):
            errors.append(dict(handle=h,reason='out of range path'));continue
        points=v[path].astype(np.float64)
        a,b=np.array(link['a']),np.array(link['b'])
        if np.linalg.norm(points[0]-b)+np.linalg.norm(points[-1]-a) < np.linalg.norm(points[0]-a)+np.linalg.norm(points[-1]-b):
            points=points[::-1];path=path[::-1]
        endpoint=float(max(np.linalg.norm(points[0]-a),np.linalg.norm(points[-1]-b)))
        # Compare endpoints within source float32 quantisation, not a fixed
        # route-scale tolerance or a visual nearest-track snap.
        ulp=float(np.linalg.norm(np.maximum(abs(np.spacing(a.astype('f4'))),abs(np.spacing(b.astype('f4'))))))
        if endpoint>max(1e-6,ulp*1.1):errors.append(dict(handle=h,reason='authored endpoint moved',metres=endpoint,ulp=ulp))
        missing=[(int(x),int(y)) for x,y in zip(path,path[1:]) if x!=y and tuple(sorted((x,y))) not in pairs]
        if missing:errors.append(dict(handle=h,reason='disconnected source path',edges=missing))
        if not np.all(np.isfinite(points)):errors.append(dict(handle=h,reason='non-finite geometry'))
        delta=np.diff(points,axis=0);length=np.linalg.norm(delta,axis=1)
        delta=delta[length>1e-6]; length=length[length>1e-6]
        if len(delta)>1:
            unit=delta/length[:,None]
            angles=np.degrees(np.arccos(np.clip(np.sum(unit[:-1]*unit[1:],axis=1),-1,1)))
            grade=np.degrees(np.arctan2(delta[:,1],np.linalg.norm(delta[:,[0,2]],axis=1)))
            measurements.append(dict(handle=h,clazz=clazz,kuid=link['kuid'],endpointErrorM=endpoint,
                maxHeadingStepDeg=float(max(angles)),maxGradeStepDeg=float(max(abs(np.diff(grade))))))
    water=None
    if 'water' in manifest:
        w=json.loads((p/manifest['water']['file']).read_text())
        cells=w['cells'];keys={(c['boardH'],c['boardV'],c['h'],c['v']) for c in cells}
        if len(keys)!=len(cells) or len(cells)!=manifest['water']['cellCount'] or len(cells)!=w['cellCount']:
            errors.append(dict(reason='water cells missing or duplicated'))
        water=dict(cells=len(cells),levels=sorted({c['height'] for c in cells}),sourceSha256=w['sourceSha256'])
    else:errors.append(dict(reason='source water coverage contract missing'))
    rail=[r for r in measurements if r['clazz']=='rail']
    return dict(schema='route-quality/1',mapId=manifest['id'],mechanicalPassed=not errors,
        linksChecked=len(links),errors=errors,water=water,
        worstRailHeading=sorted(rail,key=lambda r:r['maxHeadingStepDeg'],reverse=True)[:20],
        worstRailGrade=sorted(rail,key=lambda r:r['maxGradeStepDeg'],reverse=True)[:20],
        geometrySha256=hashlib.sha256((p/'curve_geometry.json').read_bytes()).hexdigest(),
        nativeParityVerified=False,
        remaining=['Native owner registry/bridge coefficients remain unproved; smoothness is not native equality.',
                   'Runtime float32 world coordinates quantise sub-millimetre positions; micrometre equality is not certified.',
                   'Source water coverage/colour are retained; animation generator and reflections are approximate.'])


if __name__=='__main__':
    ap=argparse.ArgumentParser();ap.add_argument('--map',required=True);ap.add_argument('--out',required=True)
    ap.add_argument('--require-native-parity',action='store_true');args=ap.parse_args()
    result=audit(args.map)
    Path(args.out).write_text(json.dumps(result,indent=1)+'\n',encoding='utf-8')
    print(json.dumps({k:result[k] for k in ('mapId','mechanicalPassed','linksChecked','nativeParityVerified','errors')}))
    raise SystemExit(0 if result['mechanicalPassed'] and (not args.require_native_parity or result['nativeParityVerified']) else 1)
