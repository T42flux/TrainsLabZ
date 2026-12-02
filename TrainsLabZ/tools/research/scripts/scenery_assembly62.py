"""Source mesh-table inventory and absolute model-space bone poses.

Crossings keep their separately validated stroke/controller. On-demand meshes
are retained without instantiating them. Unsupported attachments are reported.
"""
import json
from pathlib import Path
import numpy as np
from build55_crossing_anim import Kin, quat_matrix, im_bind_poses, C, CINV
from chump_read import parse_chump


def scalar(v):
    return v[0] if isinstance(v,list) and v else v


def mark_night_meshes(asset,cfg):
    """Retain original night meshes; tag visibility using source paths only."""
    mode=cfg.get('nightmode','none');legacy=str(cfg.get('night','')).replace('\\','/').lower().strip('/')
    asset['nightMode']=mode
    mt=cfg.get('mesh-table') or {}
    paths={str(e.get('mesh','')).replace('\\','/').lower() for k,e in mt.items()
           if isinstance(e,dict) and (e.get('night-mesh-base') or k=='default-night')}
    for mesh in asset['meshes']:
        path=mesh['file'].replace('\\','/').lower()
        mesh['nightMesh']=bool(path in paths or legacy and path.startswith(legacy+'/'))


def write_assembly(map_dir,appender,corpus,ledger):
    assets={}; instances=[]; gaps=[]
    for kuid,asset in getattr(appender,'scenery_assembly',{}).items():
        directory=asset['directory']; archive=asset['archive']
        cfg=parse_chump(corpus.read(archive,directory+'/config.chump'))
        mark_night_meshes(asset,cfg)
        mt=cfg.get('mesh-table')
        asset['onDemand']=[key for key,entry in (mt or {}).items()
                           if isinstance(entry,dict) and not scalar(entry.get('auto-create',0))
                           and not (scalar(cfg.get('collate-meshes',0)) and key=='collate')]
        asset['attachmentEntries']=[key for key,entry in (mt or {}).items()
                                    if isinstance(entry,dict) and entry.get('att')]
        if asset['attachmentEntries']:
            gaps.append({'kuid':kuid,'reason':'mesh-table ATCH assembly not executed',
                         'entries':asset['attachmentEntries']})
        assets[kuid]=asset
        if cfg.get('kind')=='mocrossing':continue
        for mesh in asset['meshes']:
            bone=mesh['parent']
            if not bone:continue
            mesh_path=directory+'/'+mesh['file']
            entries=[entry for entry in (mt or {}).values() if isinstance(entry,dict)
                     and str(entry.get('mesh','')).replace('\\','/').lower()==mesh['file'].lower()]
            kin_paths=[directory+'/'+str(e['anim']).replace('\\','/') for e in entries if e.get('anim')]
            if not kin_paths and not mt:
                candidates=[f for f in corpus.files_under(archive,directory) if f.lower().endswith('.kin')]
                if len(candidates)==1:kin_paths=candidates
            poses=[];fps=0;loop=False
            try:
                bind=im_bind_poses(corpus.read(archive,mesh_path))
                if bone not in bind:raise ValueError('GEOM parent absent from bind skeleton')
                if len(set(kin_paths))>1:raise ValueError('Ambiguous animation for mesh')
                if kin_paths:
                    kin=Kin(corpus.read(archive,kin_paths[0]))
                    if not kin.frames or bone not in kin.frames[0]:raise ValueError('KIN bone absent')
                    bt,br=bind[bone];kt,kq=kin.frames[0][bone]
                    error=max(float(np.linalg.norm(bt-np.array(kt))),float(np.max(abs(br-quat_matrix(kq)))))
                    # A moving animation may start away from the IM bind pose.
                    # Keep the independent comparison; KIN already stores the
                    # absolute model-space pose, not a delta from bind.
                    loop=bool(scalar(cfg.get('autoanimation',0))) or any(bool(scalar(e.get('animation-loop-speed',0))) for e in entries)
                    raw=[(np.array(f[bone][0]),quat_matrix(f[bone][1])) for f in (kin.frames if loop else kin.frames[:1])]
                    fps=float(kin.info['fps'])
                    mesh['bindComparisonMaxError']=error
                else:raw=[bind[bone]]
                for t,r in raw:
                    poses.append([*(C@t).tolist(),*(C@r@CINV).reshape(-1).tolist()])
            except (ValueError,KeyError,AssertionError) as exc:
                gaps.append({'kuid':kuid,'meshId':mesh['meshId'],'reason':str(exc)});continue
            mesh.update(frames=poses,fps=fps,loop=loop)
        for row in ledger:
            if row['kuid']!=kuid:continue
            for index in row['placementIndices']:
                # Placement order equals the automatically instantiated mesh order.
                mid=appender._assembly_placement_meshes[index]
                candidates=[m for m in asset['meshes'] if m['meshId']==mid and m.get('frames')]
                if len(candidates)==1:
                    m=candidates[0]
                    instances.append({'placementIndex':index,'meshId':mid,'kuid':kuid,
                                      'frames':m['frames'],'fps':m['fps'],'loop':m['loop']})
    out={'schema':'source-scenery-assembly/1','assets':assets,'instances':instances,
         'unresolved':gaps,'animationPhase':'local preview clock; native startup phase unproved'}
    Path(map_dir,'scenery_assembly.json').write_text(json.dumps(out,indent=1)+'\n',encoding='utf-8')
    print('Source assembly:',len(instances),'bone pieces;',sum(len(a['onDemand']) for a in assets.values()),'on-demand entries retained;',len(gaps),'unresolved')
    return out
