"""Resolve OBS attachments for any exported route, by source handle and KUID.

Usage: build57_attachments.py --source SOURCE_DIR --map EXPORTED_MAP_DIR
  --resources TRAINZ_RESOURCES --inventory asset_inventory.json [--apply]

Emits source_attachments.json. --apply upgrades existing TLSP v2 special
placements without touching meshes, textures, ordinary scenery or archives.
"""
import argparse,json,struct,math
from pathlib import Path
from native_attachments import records,special_scenery,track_coordinate,TRACKSIDE_TAGS,SPECIAL_SCENERY_TAGS
from ja_format import JaArchive
from chump_read import parse_chump
from kuid_resolver import Resolver

def inventory_kuid(a):
    k=a.get('kuid')
    if isinstance(k,dict):return k.get('kuid')
    tail=a.get('dir','').rsplit('/kuid ',1)[-1].split()
    if len(tail)>=2:return tail[0].replace('_','-')+':'+tail[1]
    tail=a.get('dir','').rsplit('/kuid2 ',1)[-1].split()
    if len(tail)>=3:return tail[0].replace('_','-')+':'+tail[1]

def scalar(v,default=0):
    return float(v[0] if isinstance(v,list) else v) if v is not None else default

def read_tlsp(blob):
    assert blob[:4]==b'TLSP' and struct.unpack_from('<I',blob,4)[0]==2
    n=struct.unpack_from('<I',blob,8)[0]
    rows=[list(struct.unpack_from('<I5fI',blob,12+28*i)) for i in range(n)]
    p=12+28*n;ns=struct.unpack_from('<I',blob,p)[0];p+=4;strings=[]
    for _ in range(ns):
        ln=struct.unpack_from('<I',blob,p)[0];p+=4
        strings.append(blob[p:p+ln].decode('utf-8','replace'));p+=ln
    return rows,strings

def sample(verts,path,link,distance,forward):
    import numpy as np

    p=verts[path].astype(float)
    if np.linalg.norm(p[0]-link['a'])>.01:p=p[::-1]
    lengths=np.linalg.norm(np.diff(p,axis=0),axis=1);cum=np.r_[0,np.cumsum(lengths)]
    s=distance if forward else cum[-1]-distance
    i=max(0,min(len(lengths)-1,int(np.searchsorted(cum,s)-1)))
    u=np.clip((s-cum[i])/max(lengths[i],1e-9),0,1)
    point=p[i]+(p[i+1]-p[i])*u
    direction=p[i+1]-p[i]
    if not forward:direction=-direction
    direction/=max(np.linalg.norm(direction),1e-9)
    return point,direction,float(cum[-1])

def main():
    import numpy as np

    root=Path(__file__).resolve().parents[2]
    ap=argparse.ArgumentParser()
    ap.add_argument('--source',type=Path,required=True)
    ap.add_argument('--map',type=Path,required=True)
    ap.add_argument('--resources',type=Path,required=True)
    ap.add_argument('--inventory',type=Path,default=root/'ja-lab/out/asset_inventory.json')
    ap.add_argument('--apply',action='store_true');args=ap.parse_args()
    obs=(args.source/'mapfile.obs').read_bytes()
    links={x['handle']:x for x in json.loads((args.map/'link_handles.json').read_text())['links']}
    paths=json.loads((args.map/'curve_geometry.json').read_text())['paths']
    blob=(args.map/'track.bin').read_bytes();n=struct.unpack_from('<I',blob,8)[0]
    verts=np.frombuffer(blob,dtype='<f4',count=n*3,offset=12).reshape(-1,3)
    resolver=Resolver(resources=str(args.resources),verbose=False)
    cfgs={};identities={}
    def config(kuid):
        if kuid in cfgs:return cfgs[kuid]
        entity=resolver.resolve(kuid,referrer='native scenery attachment')
        if entity is None:raise ValueError(f'Missing source asset {kuid}')
        identities[kuid]=entity
        cfgs[kuid]=resolver.config(entity);return cfgs[kuid]
    scenery_file=args.map/'scenery.bin';scenery=bytearray(scenery_file.read_bytes())
    placements,strings=read_tlsp(scenery)
    previous_file=args.map/'source_attachments.json'
    previous={r['recordOffset']:r for r in json.loads(previous_file.read_text())['instances']} if previous_file.exists() else {}
    ledger_file=args.map/'source_scenery.json'
    ledger={r['recordOffset']:r for r in json.loads(ledger_file.read_text())['records']} if ledger_file.exists() else None
    result=[];unresolved=[];claimed=set();null_records=0
    for p,tag,end in records(obs):
        if tag not in SPECIAL_SCENERY_TAGS:continue
        cid,user=struct.unpack_from('<Ii',obs,p+4)
        if cid==0xFFFFFFFF:
            # erased/null placement marker: no asset identity to resolve
            null_records+=1
            continue
        row=special_scenery(obs,p,tag,end);cfg=config(row['kuid'])
        name=cfg.get('username') or cfg.get('name')
        if isinstance(name,list):name=str(name[0]) if name else None
        if not name:name=identities[row['kuid']].dir.rsplit('/',1)[-1]
        row['resolvedAsset']=identities[row['kuid']].as_dict()
        row['assetName']=name
        row['positionSource']='serialized-scenery-base'
        resolved=np.array(row['position'],float);yaw=math.degrees(row['rotation'])
        if tag in TRACKSIDE_TAGS:
            tc=track_coordinate(obs,row,end);row.update(tc)
            h=tc['handle']
            if h not in links or str(h) not in paths:
                unresolved.append({'recordOffset':p,'handle':h,'reason':'host curve missing'});continue
            distance=tc['distance'];forward=tc['forward']
            if not math.isfinite(distance) or distance<0:
                raise ValueError(f'Invalid attachment distance at {p}')
            for _ in range(32):
                center,direction,total=sample(verts,paths[str(h)],links[h],distance,forward)
                # Same 1 cm reconstruction tolerance the authored-session walker
                # already uses (build60_session line 45): the saved native length
                # and the exported float32 path differ by micrometres..millimetres
                # at section ends. A coordinate inside the tolerance sits on the
                # knot itself; choosing a branch is only needed beyond it.
                if distance<=total+.01:
                    if distance>total:
                        row['sectionEndClampM']=round(distance-total,6)
                        center,direction,_=sample(verts,paths[str(h)],links[h],total,forward)
                    break
                # Normalize a saved coordinate that crosses a section end,
                # retaining its connected route. A branch needs saved switch
                # state; never resolve an ambiguous branch by nearest rail.
                knot=links[h]['knotB' if forward else 'knotA']
                following=[l for l in links.values() if l['handle']!=h and l['class_']=='rail' and knot in (l['knotA'],l['knotB']) and str(l['handle']) in paths]
                if len(following)!=1:
                    raise ValueError(f'Ambiguous attachment continuation {p}, handle {h}')
                distance-=total;link=following[0];h=link['handle'];forward=link['knotA']==knot
            else:raise ValueError(f'Attachment walk exceeded 32 sections at {p}')
            row.update(resolvedHandle=h,resolvedDistance=distance,resolvedForward=forward)
            # TrackCoordinate follows traffic; the model's local +Z faces
            # back toward the approaching driver. trackside is model-local X.
            right=np.array([-direction[2],0,direction[0]])
            right/=max(np.linalg.norm(right),1e-9)
            offset=scalar(cfg.get('trackside'))
            resolved=center+right*offset
            yaw=math.degrees(math.atan2(-direction[0],-direction[2]))
            row.update(center=center.tolist(),trackside=offset,
                       positionSource='saved-track-coordinate-and-asset-offset')
        row.update(resolvedPosition=resolved.tolist(),yaw=yaw)
        # Upgrade old exports: identify their original cached placement among
        # the board/local byte interpretations, then replace it with the
        # explicit versioned record. Never choose a new host by proximity.
        candidates=[row['position']]
        for q in range(p+16,min(end-16,p+140)):
            h,v=struct.unpack_from('<hh',obs,q);x,y,z=struct.unpack_from('<3f',obs,q+4)
            if all(math.isfinite(w) for w in (x,y,z)) and 0<=x<=720 and 0<=y<=720 and -80<=z<=90:
                candidates.append([h*720+x,z,-(v*720+y)])
        if ledger is not None:
            identity=ledger.get(p)
            if identity is None or identity['kuid']!=row['kuid'] or identity['tag']!=row['tag']:
                raise ValueError(f'Scenery source identity mismatch at {p}')
            matches=list(identity['placementIndices'])
            if not matches:raise ValueError(f'Unrendered source attachment at {p}')
        else:
            matches=list(previous.get(row['recordOffset'],{}).get('placementIndices',[]))
        for i in matches:
            if i in claimed or i>=len(placements) or strings[placements[i][6]]!=row['assetName']:
                raise ValueError(f'Stale source placement identity at record {p}')
        if not matches:
            for i,pl in enumerate(placements):
                if i in claimed or strings[pl[6]]!=row['assetName']:continue
                if any(np.linalg.norm(np.array(pl[1:4])-c)<.002 for c in candidates):matches.append(i)
        # A second invocation matches the already upgraded position too.
        if not matches:
            matches=[i for i,pl in enumerate(placements) if i not in claimed and strings[pl[6]]==row['assetName'] and np.linalg.norm(np.array(pl[1:4])-resolved)<.002]
        row['placementIndices']=matches
        for i in matches:
            claimed.add(i)
            struct.pack_into('<4f',scenery,12+28*i+4,*resolved,yaw)
        result.append(row)
    out={'schema':'native-source-attachments/1','source':str(args.source),
         'instances':result,'unresolved':unresolved,'placedPieces':len(claimed),
         'nullRecords':null_records}
    (args.map/'source_attachments.json').write_text(json.dumps(out,indent=2)+'\n')
    resolver.write_report(str(args.map/'attachment_asset_resolution.json'))
    if args.apply:scenery_file.write_bytes(scenery)
    print('Native attachments:',len(result),'pieces:',len(claimed),'unresolved:',unresolved)
    for row in result:
        if not row['placementIndices']:print('Unplaced:',row['recordOffset'],row['assetName'])

if __name__=='__main__':main()
