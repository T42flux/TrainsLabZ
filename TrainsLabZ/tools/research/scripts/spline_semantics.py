"""Source-driven spline roles shared by importers and coverage gates (round 62)."""

def scalar(value, default=0):
    return value[0] if isinstance(value, list) and value else (default if value is None else value)


def spline_class(cfg, legacy=None):
    """Return (class, evidence). A bridge is classified by its carried asset."""
    if scalar(cfg.get('istrack')):
        return 'rail', 'istrack'
    typ = str(scalar(cfg.get('type'), '')).strip().casefold()
    if scalar(cfg.get('isroad')) or typ in ('road', 'roads'):
        return 'road', 'isroad/type'
    if typ in ('fence', 'fences'):
        return 'fence', 'type'
    if typ in ('foliage', 'tree', 'trees'):
        return 'trees', 'type'
    if legacy:
        return legacy, 'legacy-config-role-table'
    if typ in ('trackside', 'tracksides'):
        return 'other', 'type'
    if any(isinstance(cfg.get(k), str) and cfg[k] for k in ('initiator','divider','terminator')):
        return 'other', 'authored-mesh-roles'
    return 'other', None


def validate_trk(data):
    """Known container/class versions only; return records without byte scans."""
    import struct
    if len(data) < 20:
        raise ValueError('Truncated TRK header')
    # The fourth word prefixes the first object; it is not a format version.
    # Report52 independently proves every record identity is at tagOffset-4.
    header = struct.unpack_from('<4I', data)
    if header[:3] != (2,5,2):
        raise ValueError(f'Unsupported/unproved TRK header {header}')
    versions = {b'xVkt':3, b'tSkt':6, b'rBkt':3}
    rows=[]; p=16
    while p+4 <= len(data):
        tag=data[p:p+4]
        if tag == b'\x10\0\0\0':
            if p+4 == len(data):
                return header,rows
            if data[p:] == bytes.fromhex('10000000ebceedfe0500000002000000ffffffff'):
                return header,rows
            # The vertex store follows the link store in its own FEEDCEEB
            # section: marker, version/type, sentinel, version/type, first ID.
            if (p+32 <= len(data) and data[p+4:p+8] == bytes.fromhex('ebceedfe')
                    and struct.unpack_from('<5I',data,p+8) == (5,2,0xffffffff,5,2)):
                p+=32
                continue
            raise ValueError(f'Unsupported TRK section trailer at {p}')
        if tag not in versions or p+20 > len(data):
            raise ValueError(f'Unsupported/truncated TRK record {tag!r} at {p}')
        size,version=struct.unpack_from('<II',data,p+12)
        if version != versions[tag]:
            raise ValueError(f'Unsupported {tag.decode()} classData {version} at {p}')
        end=p+16+size
        if end+4>len(data) or size<4:
            raise ValueError(f'Truncated TRK body at {p}')
        rows.append((tag.decode(),p,struct.unpack_from('<I',data,p-4)[0]))
        p=end+4
    raise ValueError('TRK terminator absent')
