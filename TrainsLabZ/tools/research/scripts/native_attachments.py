"""Versioned OBS scenery and MOTrackside attachment fields (ARM 0x4bd9fc).

Positions in the scenery base are board/local coordinates; TrackCoordinate
distance starts at A when forward is true and B when false. No route bounds,
nearest-track scan, asset-name facing rule, or world-location correction.
"""
import struct

TRACKSIDE_TAGS = {b'bOgs', b'2Ost', b'bOnj'}
SPECIAL_SCENERY_TAGS = TRACKSIDE_TAGS | {b'rCbo'}

def records(data):
    p = 16
    while p + 16 <= len(data):
        tag = data[p:p+4]
        if tag == b'\x10\0\0\0':
            return
        size = struct.unpack_from('<I', data, p+12)[0]
        end = p + 16 + size
        if end + 4 > len(data):
            raise ValueError(f'Truncated OBS record at {p}')
        yield p, tag, end
        p = end + 4

def special_scenery(data, p, tag, end):
    if tag not in SPECIAL_SCENERY_TAGS:
        raise ValueError(f'Unsupported scenery base {tag!r}')
    if p+75>end:
        raise ValueError(f'Truncated scenery base at {p}')
    # MOScenery base: coordinate follows serialized versions/flags/asset fields.
    h, v = struct.unpack_from('<hh', data, p+42)
    x, y, z, rot = struct.unpack_from('<4f', data, p+46)
    cid, user = struct.unpack_from('<Ii', data, p+4)
    name_len = struct.unpack_from('<I', data, p+71)[0]
    q = p + 75 + name_len
    if q > end:
        raise ValueError(f'Invalid scenery name at {p}')
    return {'kuid':f'{user}:{cid}', 'recordOffset':p, 'tag':tag.decode(),
            'position':[h*720+x,z,-(v*720+y)], 'rotation':rot,
            'name':data[p+75:q].rstrip(b'\0').decode('utf-8','replace'),
            'tracksideOffset':q}

def track_coordinate(data, row, end):
    q = row['tracksideOffset']
    if q+5>end:
        raise ValueError(f'Truncated MOTrackside at {q}')
    version = struct.unpack_from('<I', data, q)[0]
    if version != 2:
        raise ValueError(f'Unsupported MOTrackside version {version} at {q}')
    legacy = data[q+4]
    q += 5
    ranges={}
    if legacy:
        if q+8>end:raise ValueError(f'Truncated legacy MOTrackside ranges at {q}')
        ranges=dict(legacyRangeFloats=list(struct.unpack_from('<2f',data,q)),
                    legacyRangeWords=list(struct.unpack_from('<2I',data,q)))
        q += 8  # two legacy trigger-range floats, not TrackCoordinate fields
    if q+16>end:
        raise ValueError(f'Truncated TrackCoordinate at {q}')
    marker, handle, distance, forward = struct.unpack_from('<IIfI', data, q)
    if marker != 0 or forward not in (0,1) or q+16 > end:
        raise ValueError(f'Invalid TrackCoordinate at {q}')
    return {'handle':handle,'distance':distance,'forward':bool(forward),
            'sourceOffset':q, 'legacy':bool(legacy),**ranges}
