"""Versioned special-record and session inventories; no invented native behaviour."""
import hashlib
import math
import struct
from pathlib import Path
from chump_read import parse_chump
from native_attachments import records, special_scenery, track_coordinate


def _base(body):
    if len(body)<9 or struct.unpack_from('<I',body)[0]!=4:
        raise ValueError('Unsupported MOScenery special-record version')
    q=9; chump={}
    if body[8]:
        if body[q:q+4]!=b'ACS$' or q+16>len(body):
            raise ValueError('Invalid special-record chump')
        size=struct.unpack_from('<I',body,q+12)[0]
        chump=parse_chump(body[q:q+16+size]);q+=16+size
    if q+34>len(body) or body[q]!=1:
        raise ValueError('Unsupported special-record placement')
    h,v=struct.unpack_from('<hh',body,q+1)
    x,y,z,rot=struct.unpack_from('<4f',body,q+5)
    n=struct.unpack_from('<I',body,q+30)[0]
    if n<1 or q+34+n>len(body):raise ValueError('Truncated special-record name')
    name=body[q+34:q+34+n].rstrip(b'\0').decode('utf-8','strict')
    return dict(name=name,position=[h*720+x,z,-(v*720+y)],
                rotationRad=rot,yawDeg=math.degrees(rot) % 360,
                chump=chump),q+34+n


def _array(body,q,width=1):
    if q+4>len(body):raise ValueError('Truncated special-record array')
    n=struct.unpack_from('<I',body,q)[0];q+=4
    if n>65536 or q+n*4*width>len(body):raise ValueError('Invalid special-record array size')
    values=list(struct.unpack_from('<'+'I'*n*width,body,q))
    return (values if width==1 else [values[i:i+width] for i in range(0,len(values),width)]),q+n*4*width


def decode_special(data,p,tag,end,links):
    body=data[p+16:end]
    if tag==b'bOmc':
        if len(body)!=68 or struct.unpack_from('<I',body)[0]!=4:
            raise ValueError('Unsupported camera record layout')
        def point(o):
            h,v=struct.unpack_from('<hh',body,o);x,y,z=struct.unpack_from('<3f',body,o+4)
            return [h*720+x,z,-(v*720+y)]
        return dict(classification='presentation-only',point1=point(10),point2=point(48),
                    trailer=struct.unpack_from('<I',body,64)[0],
                    pointRoles='unproved; no camera/look-at assumption',rendered=False)
    row,q=_base(body)
    if tag==b'bOtt':
        if q+4>len(body) or struct.unpack_from('<I',body,q)[0]!=0:
            raise ValueError('Unsupported turntable reserved field')
        indices,q=_array(body,q+4);handles,q=_array(body,q);knots,q=_array(body,q,2)
        if q!=len(body) or len(indices)!=2*len(handles):raise ValueError('Turntable array accounting mismatch')
        outlets=[]
        for i,h in enumerate(handles):
            a,b=indices[2*i:2*i+2]
            if max(a,b)>=len(knots) or h not in links:raise ValueError('Unbound turntable outlet')
            link=links[h];pair=[knots[a][0],knots[b][0]]
            if pair != [link['knotA'],link['knotB']]:raise ValueError('Turntable source knot mismatch')
            outlets.append(dict(handle=h,knots=pair))
        return dict(row,classification='turntable',outlets=outlets,knotStates=knots,
                    runtimeSupported=False,reason='deck motion/locking/native bridge-owner semantics unproved')
    if tag==b'DNIm':
        if q+4>len(body) or struct.unpack_from('<I',body,q)[0]!=0:
            raise ValueError('Unsupported industry reserved field')
        indices,q=_array(body,q+4);handles,q=_array(body,q);knots,q=_array(body,q,2)
        # DNIm stores an ordered chain, unlike bOtt's independent pairs.
        if len(indices)!=len(handles)+1:raise ValueError('Industry chain index count mismatch')
        for i,h in enumerate(handles):
            a,b=indices[i:i+2]
            if max(a,b)>=len(knots) or h not in links:raise ValueError('Unbound industry source handle')
            if {knots[a][0],knots[b][0]} != {links[h]['knotA'],links[h]['knotB']}:
                raise ValueError('Industry source knot mismatch')
        portal=any(str(k).rstrip('/')=='portalinfo' for k in row['chump'])
        return dict(row,classification='portal' if portal else 'industry',
                    handles=handles,knotStates=knots,outletIndices=indices,
                    stateTrailerHex=body[q:].hex(),stateTrailerSemantics='unproved',
                    runtimeSupported=False,reason='consume/produce binding requires engine support' if portal else 'industry interactions not executed')
    raise ValueError(f'Unknown special record {tag!r}')


def special_inventory(source,links):
    data=(Path(source)/'mapfile.obs').read_bytes();out=[]
    by_handle={l['handle']:l for l in links}
    for p,tag,end in records(data):
        if tag not in (b'bOtt',b'bOmc',b'DNIm'):continue
        cid,user=struct.unpack_from('<Ii',data,p+4)
        row=dict(offset=p,recordId=struct.unpack_from('<I',data,p-4)[0],tag=tag.decode(),kuid=f'{user}:{cid}')
        try:row.update(decode_special(data,p,tag,end,by_handle))
        except (ValueError,struct.error,UnicodeError) as exc:
            row.update(classification='unsupported-layout',reason=str(exc),runtimeSupported=False)
        out.append(row)
    return out


SIZED_RULE_MANAGER_OFFSET = {5: 9, 6: 11}


def session_inventory(source,resolver=None,*,rule_extent=None):
    source=Path(source);data=(source/'profile.dat').read_bytes();p=20;rules=[]
    limit=len(data)
    trailer=bytes.fromhex('ffffffff10000000ebceedfe0500000000000000ffffffff')
    if rule_extent is not None:
        start,limit=rule_extent
        if (start!=8 or limit>len(data) or start+8+len(trailer)>limit or
                data[start:start+8]!=struct.pack('<II',5,0)):
            raise ValueError('Unsupported native authored rule-bank header')
    while p+4<=limit and data[p:p+4]==b'RVHB':
        if p+16>limit:raise ValueError('Truncated RVHB header')
        cid,author_word,size=struct.unpack_from('<III',data,p+4);end=p+16+size
        # RVHB stores the same packed KUID author/revision word as type-13
        # Chump references, with the content word first. The top seven bits
        # are revision, not author ID (e.g. 0x0200edb2 is 60850, revision 1).
        from chump_read import decode_kuid
        user,cid,revision=decode_kuid(struct.pack('<II',author_word,cid))
        if end+4>limit:raise ValueError('Truncated RVHB rule')
        body=data[p+16:end]
        version=struct.unpack_from('<I',body)[0] if len(body)>=4 else None
        if (manager:=SIZED_RULE_MANAGER_OFFSET.get(version)) is not None:
            name_at=manager+13
            if len(body)<name_at:
                raise ValueError(f'Truncated ScenarioBehavior{version} body framing')
            i=name_at+4+struct.unpack_from('<I',body,name_at-4)[0]
            if i>len(body)-16 or body[i:i+4]!=b'ACS$':
                raise ValueError(f'Invalid ScenarioBehavior{version} property boundary')
        else:
            i=body.find(b'ACS$')
        if i<0:raise ValueError('RVHB instance chump absent')
        prefix=body[:i]
        if len(prefix)<21:raise ValueError('Truncated ScenarioBehavior prefix')
        version,serialized_id=struct.unpack_from('<II',prefix)
        # Version 3 is the layout used by the outback/USA built-in sessions; version 4 (the
        # British Midlands sessions) inserts one extra serialized word before the flag byte and
        # shifts the name length/name by four bytes. Both keep the same trailing indent word.
        if version==3:
            if len(prefix)<21:raise ValueError('Truncated ScenarioBehavior prefix')
            prefix_flags=struct.unpack_from('<I',prefix,8)[0];prefix_byte12=prefix[12]
            length=struct.unpack_from('<I',prefix,13)[0];name_at=17;q=17+length
        elif version==4:
            if len(prefix)<26:raise ValueError('Truncated ScenarioBehavior prefix')
            prefix_flags=struct.unpack_from('<I',prefix,8)[0];prefix_byte12=prefix[16]
            prefix_extra=struct.unpack_from('<I',prefix,12)[0]
            length=struct.unpack_from('<I',prefix,17)[0];name_at=21;q=21+length
        elif manager is not None:
            # TS12 monolithic DAT4 uses a sized rule body. Its root-only
            # layout stores the manager index independently from record ID.
            if (len(prefix)<name_at+5 or serialized_id!=len(body)-8 or
                    prefix[8:manager-1]!=bytes(manager-9) or prefix[manager-1]!=1 or prefix[manager+8]!=0 or
                    i+16>len(body) or i+16+struct.unpack_from('<I',body,i+12)[0]!=len(body)):
                raise ValueError(f'Unsupported ScenarioBehavior{version} body framing')
            serialized_id=None
            prefix_flags,prefix_extra=struct.unpack_from('<II',prefix,manager)
            prefix_byte12=prefix[manager+8]
            length=struct.unpack_from('<I',prefix,name_at-4)[0];q=name_at+length
        else:
            raise ValueError('Unsupported ScenarioBehavior serialization')
        if len(prefix)!=q+4 or length<1 or prefix[q-1]!=0:
            raise ValueError('Unsupported ScenarioBehavior serialization')
        authored_name=prefix[name_at:q-1].decode('utf-8')
        indent=struct.unpack_from('<I',prefix,q)[0]
        if manager is not None and indent:
            raise ValueError(f'Nested ScenarioBehavior{version} requires a verified native rule hierarchy')
        # A record's ID is the word preceding its tag, not the following ID.
        record_id=struct.unpack_from('<I',data,p-4)[0]
        tree=parse_chump(body[i:]);entity=resolver.resolve((user,cid,revision),referrer=f'RVHB {p}') if resolver else None
        cfg=resolver.config(entity) if entity and entity.has_config else {}
        rules.append(dict(offset=p,kuid=f'{user}:{cid}',name=cfg.get('username') or cfg.get('name'),
                          kind=cfg.get('kind'),script=cfg.get('script'),keys=list(tree),
                          revision=revision,serializedAuthorWord=author_word,
                          instance=tree,executed=False,resolved=entity.as_dict() if entity else None,
                          recordId=record_id,serializedId=serialized_id,authoredName=authored_name,
                          indent=indent,prefixFlags=prefix_flags,
                          prefixByte12=prefix_byte12,
                          serializationVersion=version,
                          serializedExtra=prefix_extra if version>=4 else 0,
                          nativeManagerIndex=prefix_flags if version>=4 else len(rules),
                          prefixHex=prefix.hex()))
        p=end+4
    if rule_extent is not None and data[p-4:limit]!=trailer:
        raise ValueError('Unrecognized authored rule-bank trailer')
    ids=set()
    tree_version=max((r['serializationVersion'] for r in rules),default=3)
    # Native version4 loader2f1f9c stores prefixword8 in+b0; version3
    # calls841c1c's registered nonnull count at2f1ed8, then stores+b0.
    # Fresh v3 profile loads therefore use ordinal indices, NOT serialized
    # record IDs (AU/USA FreeDrive preserve gaps in those IDs). Both
    # versions read the final prefixword into+ac at2f201c. Parent42dfd8
    # follows predecessor MANAGER INDICES, which can differ from file order
    # after editing. Original721-rule native comparison retains40 cases that
    # disprove a naive previous-row/indent stack on version4 profiles.
    manager_indices={r['nativeManagerIndex']:i for i,r in enumerate(rules)}
    if len(manager_indices)!=len(rules):raise ValueError('Duplicate native behavior manager index')
    for index,rule in enumerate(rules):
        if rule['recordId'] in ids:raise ValueError('Duplicate scenario record identity')
        ids.add(rule['recordId'])
        rule['parent']=None;rule['children']=[]
        previous=rule['nativeManagerIndex']-1
        if rule['indent']:
            while previous>=0:
                candidate=manager_indices.get(previous)
                if candidate is None:break
                if rules[candidate]['indent']<rule['indent']:
                    rule['parent']=candidate;break
                previous-=1
    for index,rule in enumerate(rules):
        if rule['parent'] is not None:rules[rule['parent']]['children'].append(index)
    # Native43cd0c enumerates roots/direct children by manager index, which
    # differs from serialization order in edited v4 profiles.
    for rule in rules:rule['children'].sort(key=lambda index:rules[index]['nativeManagerIndex'])
    objects=[];obsfile=source/'profile.obs'
    if obsfile.exists():
        obs=obsfile.read_bytes()
        if len(obs)<12 or struct.unpack_from('<3I',obs)!=(9,5,9):
            raise ValueError('Unsupported profile.obs version')
        q=12
        while q+4<=len(obs) and obs[q:q+4]!=b'\xff\xff\xff\xff':
            if q+20>len(obs):raise ValueError('Truncated session object')
            pid=struct.unpack_from('<I',obs,q)[0];tag=obs[q+4:q+8]
            cid,user,size=struct.unpack_from('<IiI',obs,q+8);end=q+20+size
            if end>len(obs):raise ValueError('Truncated session object body')
            row=dict(recordId=pid,offset=q,tag=tag.decode('latin1'),kuid=f'{user}:{cid}',
                     imported=False,executed=False)
            try:
                placement=special_scenery(obs,q+4,tag,end)
                row.update(placement=placement)
                if tag in (b'2Ost',b'bOgs',b'bOnj',b'rCbo'):
                    row['trackCoordinate']=track_coordinate(obs,placement,end)
            except ValueError as exc:row['decodeError']=str(exc)
            i=obs.find(b'ACS$',q+20,end)
            if i>=0:row['instance']=parse_chump(obs[i:end])
            objects.append(row);q=end
        if q+8>len(obs) or obs[q:q+8]!=bytes.fromhex('ffffffff10000000'):
            raise ValueError('Session object terminator absent')
    return dict(rules=rules,rulesExecuted=False,
                roots=sorted((i for i,r in enumerate(rules) if r['parent'] is None),key=lambda i:rules[i]['nativeManagerIndex']),
                scenarioTreeVersion=tree_version,
                scenarioTreeSupported=tree_version in (3,4,5,6),objects=objects,
                profileObsSha256=hashlib.sha256(obsfile.read_bytes()).hexdigest() if obsfile.exists() else None)
