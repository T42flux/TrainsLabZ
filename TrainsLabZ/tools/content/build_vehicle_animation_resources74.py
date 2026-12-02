"""Stage immutable source SKEL/ATCH/KIN identities for actual PC model admission.

Does not change mesh/material/template IDs. Source occurrence matches come from
the retained CRC-checked exporter, then every original entry is read again.
"""
from pathlib import Path
import argparse,hashlib,json,re,struct,sys
H=Path(__file__).resolve().parent;R=H.parents[1]
sys.path[:0]=[str(H),str(R/'tools/research/scripts')]
from build58_australia import ResolvedCorpus
from chump_read import parse_chump
from mesh_read import parse_jirf

def sha(data):return hashlib.sha256(data).hexdigest()
def scalar(value):
 if isinstance(value,list):
  assert len(value)==1,value
  return value[0]
 return value
def skeleton(data):
 rows=[]
 def bone(start,end,parent):
  p=start;version,length=struct.unpack_from('<II',data,p);p+=8
  assert version==100 and length>0 and p+length+32<=end
  name=data[p:p+length].rstrip(b'\0').decode();p+=length
  values=struct.unpack_from('<7f',data,p);p+=28;count=struct.unpack_from('<I',data,p)[0];p+=4
  assert name not in {r['name']for r in rows}
  index=len(rows);rows.append(dict(name=name,parent=parent,translation=list(values[:3]),quaternion=list(values[3:])))
  for _ in range(count):
   tag,size=struct.unpack_from('<4sI',data,p);p+=8;assert tag==b'BONE'and p+size<=end
   bone(p,p+size,index);p+=size
  assert p==end
 p=12 if data[8:12]==b'IDXM'else 8
 while p+8<=len(data):
  tag,size=struct.unpack_from('<4sI',data,p);start=p+8;end=start+size;assert end<=len(data)
  if tag==b'SKEL':
   assert not rows and struct.unpack_from('<I',data,start)[0]==100
   btag,bsize=struct.unpack_from('<4sI',data,start+4);assert btag==b'BONE'and start+12+bsize==end
   bone(start+12,end,-1)
  p=end
 assert p==len(data)
 return rows

def main():
 ap=argparse.ArgumentParser();ap.add_argument('--stage',required=True);ap.add_argument('--source',required=True);ap.add_argument('--out',required=True);a=ap.parse_args()
 stage=Path(a.stage).resolve();out=Path(a.out).resolve();out.mkdir(exist_ok=False);(out/'kin').mkdir()
 d=json.loads((stage/'vehicle_animations.json').read_text());sources={};models={};animations={};vehicles=[]
 corpus=ResolvedCorpus(a.source)
 def read(archive,entry):
  raw=corpus.read(archive,entry);_,row=corpus._ja(archive).find(entry);assert corpus._ja(archive).check(row,raw)
  key=archive+'|'+entry;sources[key]=dict(archive=archive,entry=entry,sha256=sha(raw),crc=row['chk'],bytes=len(raw));return raw
 try:
  for ak,asset in d['assets'].items():
   for kin in asset['animations']:
    key=asset['archive']+'|'+kin['file'];raw=read(asset['archive'],kin['file']);assert sha(raw)==kin['sha256']
    filename='kin/'+sha(raw)+'.kin';(out/filename).write_bytes(raw)
    animations[key]=dict(source=key,file=filename,sha256=sha(raw),frames=kin['info']['frames'],fps=kin['info']['fps'])
  for car in d['vehicles']:
   parts=[];groups={}
   for ordinal,part in enumerate(car['parts']):
    matches=part['matches'];assert matches
    # Equivalent unparented geometry may occur in multiple files; parented
    # geometry must retain the exporter's exact original occurrence.
    parents={m['parent']for m in matches};assert len(parents)==1
    if next(iter(parents)):assert len(matches)==1
    match=sorted(matches,key=lambda m:(m['asset'],m['file']))[0];asset=d['assets'][match['asset']]
    key=asset['archive']+'|'+match['file']
    if key not in models:
     raw=read(asset['archive'],match['file']);mesh=next(m for m in asset['meshes']if m['file']==match['file'])
     assert sha(raw)==mesh['sha256'];parsed=parse_jirf(raw)
     models[key]=dict(source=key,sha256=sha(raw),bones=skeleton(raw),attachments=parsed['attachments'])
    parent=match['parent'];assert parent is None or parent in {b['name']for b in models[key]['bones']}
    group=-1
    if part['bogey']:
     # build_v1_assets.extract_vehicle writes this prefix from the actual
     # sorted a.bog attachment ordinal. Store it now, never infer at runtime.
     m=re.fullmatch(r'bogey(\d+)_(\d+)',part['name']);assert m,part['name'];group=int(m[1])
     if group not in groups:
      cfgkey=asset['archive']+'|'+asset['directory']+'/config.chump';cfg=parse_chump(read(asset['archive'],asset['directory']+'/config.chump'))
      animation=asset['archive']+'|'+asset['directory']+'/anim.kin'
      groups[group]=dict(ordinal=group,sourceAsset=match['asset'],config=cfgkey,animation=animation if animation in animations else None,
       directDrive=int(scalar(cfg.get('direct-drive',0))),animationDistance=scalar(cfg.get('animdist')),parts=[])
     assert groups[group]['sourceAsset']==match['asset'];groups[group]['parts'].append(ordinal)
    parts.append(dict(ordinal=ordinal,name=part['name'],meshId=part['meshId'],bogey=part['bogey'],bogieOrdinal=group,
     model=key,parent=parent,sourceGeometrySha256=match['geometrySha256']))
   vehicles.append(dict(kuid=car['kuid'],parts=parts,bogies=list(sorted(groups.values(),key=lambda g:g['ordinal']))))
  assert len(vehicles)==102 and len(animations)==22
  result=dict(schema='trainzlab-original-vehicle-animation-resources/1',vehicles=vehicles,models=models,animations=animations,sources=sources,
   boundary='Exact source CRC/SHA SKEL/ATCH/KIN and per-exported-occurrence identities. GPU admission is a desktop resource adapter; this metadata does not claim original970248 task completion or native IM resource ownership.')
  target=out/'vehicle_animation_resources.json';target.write_text(json.dumps(result,indent=2)+'\n')
  receipt=dict(vehicles=len(vehicles),models=len(models),animations=len(animations),bogies=sum(len(v['bogies'])for v in vehicles),parts=sum(len(v['parts'])for v in vehicles),
   boneParts=sum(bool(p['parent'])for v in vehicles for p in v['parts']),sources=len(sources),sha256=sha(target.read_bytes()),kinBytes=sum((out/v['file']).stat().st_size for v in animations.values()),boundary=result['boundary'])
  (out/'receipt.json').write_text(json.dumps(receipt,indent=2)+'\n');print(json.dumps(receipt))
 finally:corpus.close()
if __name__=='__main__':main()
