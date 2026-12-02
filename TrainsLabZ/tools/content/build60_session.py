"""Export authored session trains to an existing route/catalog, never respawn templates."""
import argparse
import json
import math
import struct
from pathlib import Path
import numpy as np
import build58_australia as base
from build57_attachments import sample
from native_session import decode_session


def build_session(source, map_dir, appender, corpus):
    map_dir = Path(map_dir)
    report = decode_session(Path(source)/'profile.dat')
    from source_semantics62 import session_inventory
    report['semantics']=session_inventory(source,corpus.resolver)
    links = {x['handle']: x for x in json.loads((map_dir/'link_handles.json').read_text())['links']}
    paths = json.loads((map_dir/'curve_geometry.json').read_text())['paths']
    data = (map_dir/'track.bin').read_bytes()
    count = struct.unpack_from('<I',data,8)[0]
    vertices = np.frombuffer(data,dtype='<f4',count=count*3,offset=12).reshape(-1,3)
    extractor = base.AppendExtractor(appender,corpus)
    templates = {}; consists = []
    for group in report['trains']:
        vehicles = []
        for row in group['vehicles']:
            key = tuple(row['kuid'])
            entity = corpus.resolver.resolve(key,referrer='session '+row['name'])
            if not entity or corpus.resolver.config(entity).get('kind') != 'traincar':
                raise ValueError(f'Unresolved traincar {key}: {row["name"]}')
            if key not in templates:
                v = base.extract_vehicle(extractor,corpus,key[0],key[1],revision=key[2])
                if not v or not any(not p['isBogey'] for p in v['parts']):
                    raise ValueError(f'Unrenderable session vehicle {key}')
                for part in v['parts']:
                    if part['isBogey']:
                        x,y,z = part['offset']; part['offset'] = (x,z,-y)
                templates[key] = v
            h = row['handle']; distance = row['distance']; forward = row['forward']
            for _ in range(32):
                if h not in links or str(h) not in paths or links[h]['class_'] != 'rail':
                    raise ValueError(f'Missing saved rail handle {h}: {row["name"]}')
                point,direction,total = sample(vertices,paths[str(h)],links[h],distance,forward)
                if distance <= total + .01: break
                knot = links[h]['knotB' if forward else 'knotA']
                following = [l for l in links.values() if l['handle']!=h and l['class_']=='rail' and knot in (l['knotA'],l['knotB']) and str(l['handle']) in paths]
                if len(following) != 1:
                    raise ValueError(f'Ambiguous saved vehicle continuation {h}: {row["name"]}')
                distance -= total; link=following[0]; h=link['handle']; forward=link['knotA']==knot
            else: raise ValueError('Saved vehicle exceeds 32 source sections')
            error = float(np.linalg.norm(point-np.array(row['position'])))
            delta=point-np.array(row['position'])
            row.update(positionDelta=delta.tolist(),
                       horizontalErrorM=float(np.linalg.norm(delta[[0,2]])),
                       verticalErrorM=float(delta[1]),
                       # Preserve the observed serialized basis-height field;
                       # it is not permission to subtract from the gate.
                       verticalResidualFromObservedBasisM=float(delta[1]+.300))
            # Independent serialized board/world position checks the handle
            # interpretation. A mismatch is not repaired by nearest rail.
            if error > 1:
                raise ValueError(f'Saved coordinate mismatch {row["name"]}: {error:.3f} m')
            v = dict(templates[key]); v['parts']=[dict(p) for p in v['parts']]
            v['name']=row['name']; v['worldPos']=point.tolist()
            # TrackCoordinate.forward is the vehicle's facing direction.
            # TLCP's data yaw points from nose toward tail (renderer negates
            # it to aim the mesh's +Z nose), hence the opposite tangent.
            v['worldYawDeg']=math.degrees(math.atan2(-direction[0],direction[2]))
            vehicles.append(v)
            row.update(resolvedHandle=h,resolvedDistance=distance,resolvedForward=bool(forward),
                       resolvedPosition=point.tolist(),worldYawDeg=v['worldYawDeg'],positionErrorM=error,
                       resolvedAsset=entity.key)
        first=vehicles[0]
        consists.append(dict(name=first['name'],vehicles=vehicles,
                             worldPos=first['worldPos'],worldYawDeg=first['worldYawDeg']))
    return consists,report


def main():
    ap=argparse.ArgumentParser(); ap.add_argument('--session',type=Path,required=True)
    ap.add_argument('--map',type=Path,required=True); ap.add_argument('--assets',type=Path,required=True)
    ap.add_argument('--resources',default=base.DUMP); ap.add_argument('--audit',type=Path,required=True)
    args=ap.parse_args(); corpus=base.ResolvedCorpus(args.resources); base.CURRENT_CORPUS=corpus
    appender=base.CatalogAppender(args.assets/'catalog')
    consists,report=build_session(args.session,args.map,appender,corpus)
    base.write_consists(args.map/'consists.bin',appender,consists)
    report['catalog']=appender.save()
    if not report['catalog']['appendOnly']: raise ValueError('Catalog append contract violated')
    (args.map/'source_session.json').write_text(json.dumps(report,indent=1)+'\n',encoding='utf-8')
    manifest=json.loads((args.map/'manifest.json').read_text())
    cfg=json.loads((args.session/'config.json').read_text(encoding='utf-8'))
    from kuid_resolver import parse_kuid
    user,content,_revision=parse_kuid(cfg['kuid'])
    manifest['sourceSession']=f'{user}:{content}'
    manifest['sessionPlacementModel']='authored-profile-v3-track-coordinate-v2'
    manifest['sourceSessionFile']='source_session.json'
    (args.map/'manifest.json').write_text(json.dumps(manifest,indent=1)+'\n')
    args.audit.parent.mkdir(parents=True,exist_ok=True)
    args.audit.write_text(json.dumps(report,indent=1)+'\n')
    corpus.resolver.write_report(args.audit.with_name('session_asset_resolution.json'))
    print('Authored session:',len(consists),'trains,',report['vehicles'],'vehicles;',report['catalog'])


if __name__=='__main__': main()
