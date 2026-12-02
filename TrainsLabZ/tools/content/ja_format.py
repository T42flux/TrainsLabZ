"""ja_format.py - Trainz "JA" (Auran JET) archive reader.

Format summary (reverse-engineered from Trainz mobile resources; see reports/02-ja-format.md):

ARCHINFO header (44 bytes at 0x00):
    +0x00  char[9]  "ARCHINFO "         (note trailing space)
    +0x09  u8[3]    zero padding
    +0x0C  u32      tag, bytes "0CRA" (a byte-swapped "ARC0" 4CC)
    +0x10  u32      version (0x00000102 observed)
    +0x14  u32      entry count (N)
    +0x18  u32      offset of the IDX table == end of FIL area
    +0x1C  u32      unknown (per-file constant ~52000)
    +0x20  u32      constant 2
    +0x24  u64      zero / reserved
Then N variable-length FIL records back to back, then the IDX table.

FIL record (variable, psize bytes payload after an 8-byte header):
    +0x00  char[4]  "FIL "
    +0x04  u32      payload size psize; next record starts at record_start + 8 + psize
    +0x08  name     NUL-terminated original-case path (max 268 bytes), then
           ...      288 bytes total header area; most bytes are uninitialised
                    writer memory. Fixed fields near the end of the header:
    +0x08+268 u32   uncompressed size
    +0x08+272 u32   stored size (psize - 288)
    +0x08+276 u32   checksum = CRC-32/BZIP2 of the uncompressed bytes
    +0x08+292 u32   flags: 0x80 = compressed (CFIL), 0x00 = stored raw
    +0x08+288 data  stored data (stored size bytes)

IDX table at ARCHINFO+0x18:
    +0x00  char[4]  "IDX "
    +0x04  u32      area size = 296 * N
    then N 296-byte records:
    +0x000 u32      absolute file offset of the entry's stored data
    +0x004 u32      stored size
    +0x008 name     NUL-terminated ASCII, lower-cased
    +0x10C u32      uncompressed size
    +0x110 u32      stored size (duplicate)
    +0x114 u32      checksum (CRC-32/BZIP2 of uncompressed data)
    +0x124 u32      flags (0x80 compressed)

CFIL compressed payload (when flags == 0x80):
    +0x00  char[4]  "CFIL"
    +0x04  u32      0x00000101 (format version)
    +0x08  u32      uncompressed size
    +0x0C  u16      chunk-1 stored length (high bit 0x8000 = stored raw)
    +0x0E  chunk 1: [table][u16 BE code count][codes] *decoded* data, or raw
    +...   chunk 2..N: u16 LE stored length (0x8000 = raw), then chunk data

Multi-chunk decoding (segment-2 fix, verified against the engine writer at
libtrainz_ang1gs.so 0x00AE21E0 + full-archive CRC verification): the payload is
a concatenation of chunks.  Chunk 1's stored length is the u16 in the header;
every later chunk is prefixed by its own u16 stored length.  Each compressed
chunk is again a sequence of grammar blocks (fresh dictionary table + codes)
that expands to at most 0x4000 output bytes; a length with the 0x8000 bit set
means the chunk is stored raw (e.g. 0xC000 = raw 0x4000 block).  Concatenated
chunk output is the entry's data.

Block layout inside a segment:
    table      self-delimiting dictionary table (see parse_table)
    u16 BE     number of code bytes that follow
    codes      code bytes expanded recursively through the table
Expansion: code c -> if Keys[c] == c emit c, else emit expand(Keys[c]) + expand(Values[c]).
"""

import struct

ARCHINFO_MAGIC = b"ARCHINFO"


class JaError(Exception):
    pass


def crc32_bzip2(data):
    """CRC-32/BZIP2: poly 0x04C11DB7, init 0xFFFFFFFF, xorout 0xFFFFFFFF, no reflection."""
    crc = 0xFFFFFFFF
    for b in data:
        crc ^= b << 24
        for _ in range(8):
            if crc & 0x80000000:
                crc = ((crc << 1) ^ 0x04C11DB7) & 0xFFFFFFFF
            else:
                crc = (crc << 1) & 0xFFFFFFFF
    return crc ^ 0xFFFFFFFF


def parse_table(blob, pos):
    """Parse a dictionary table. Returns (new_pos, code_count, Keys, Values)."""
    Keys = list(range(256))
    Values = [0] * 256
    Head = 0
    n = len(blob)
    while Head < 256:
        if pos >= n:
            raise JaError("table runs past end of data")
        t = blob[pos]; pos += 1
        if t > 0x7F:
            Head += t - 0x7F
        else:
            for _ in range(t + 1):
                if Head >= 256:
                    break
                if pos >= n:
                    raise JaError("table entry runs past end of data")
                Keys[Head] = blob[pos]; pos += 1
                if Head != Keys[Head]:
                    if pos >= n:
                        raise JaError("table value runs past end of data")
                    Values[Head] = blob[pos]; pos += 1
                Head += 1
    if pos + 2 > n:
        raise JaError("missing code count")
    count = (blob[pos] << 8) | blob[pos + 1]
    return pos + 2, count, Keys, Values


def decode_codes(blob, pos, count, Keys, Values, out, max_steps=None):
    """Expand `count` code bytes into `out` (bytearray). Returns new position."""
    if max_steps is None:
        max_steps = 200 * count + 10_000_000
    stack = []
    remaining = count
    steps = 0
    n = len(blob)
    while True:
        steps += 1
        if steps > max_steps:
            raise JaError("code expansion did not terminate (cyclic table?)")
        if stack:
            H = stack.pop()
        else:
            if remaining == 0:
                return pos
            remaining -= 1
            if pos >= n:
                raise JaError("codes run past end of data")
            H = blob[pos]; pos += 1
        tc = Keys[H]
        if H == tc:
            out.append(H)
        else:
            stack.append(Values[H])
            stack.append(tc)


def decompress_cfil(blob, allow_partial=False):
    """Decode a CFIL payload (multi-chunk, segment-2 capable).

    Returns dict:
      data      - decoded bytes (complete if complete=True)
      complete  - True if the whole entry was decoded
      unc       - declared uncompressed size
      seg1_len  - declared chunk-1 stored length (header u16)
      chunks    - number of chunks consumed
      detail    - human readable status
    """
    if blob[:4] != b"CFIL":
        raise JaError("not a CFIL payload")
    version = struct.unpack_from("<I", blob, 4)[0]
    unc = struct.unpack_from("<I", blob, 8)[0]
    seg1_len = struct.unpack_from("<H", blob, 12)[0]

    def raw_mode(note):
        avail = len(blob) - 14
        data = blob[14:14 + min(unc, avail)]
        complete = avail >= unc
        detail = note
        if not complete:
            detail += f"; truncated ({avail} of {unc} bytes)"
        return dict(data=data, complete=complete, unc=unc, seg1_len=seg1_len,
                    version=version, chunks=0, detail=detail)

    # Some entries are raw data behind a CFIL-looking header with an implausible
    # first-chunk length; keep the old fallback behaviour.
    if seg1_len != 0xC000 and seg1_len > len(blob) - 14:
        return raw_mode("raw-mode (implausible chunk length)")

    out = bytearray()
    pos = 14
    chunks = 0
    truncated = False
    while True:
        if chunks == 0:
            slen = seg1_len
        else:
            if pos + 2 > len(blob):
                break
            slen = struct.unpack_from("<H", blob, pos)[0]
            pos += 2
        raw = bool(slen & 0x8000)
        slen &= 0x7FFF
        if pos + slen > len(blob):
            truncated = True
            break
        end = pos + slen
        if raw:
            out += blob[pos:end]
            pos = end
        else:
            try:
                while pos < end:
                    pos, count, Keys, Values = parse_table(blob, pos)
                    pos = decode_codes(blob, pos, count, Keys, Values, out)
                    if len(out) > unc:
                        raise JaError("decoded more data than declared uncompressed size")
                if pos > end:
                    raise JaError("block overran chunk boundary")
            except JaError:
                if chunks == 0:
                    avail = len(blob) - 14
                    if unc - 64 <= avail <= unc + 4096:
                        # Looks like stored/uncompressed data despite the wrapper.
                        return raw_mode("raw-mode (fallback)")
                if allow_partial:
                    truncated = True
                    break
                raise
            pos = end
        chunks += 1
        if len(out) >= unc or pos >= len(blob):
            break

    complete = len(out) == unc and not truncated
    if not complete and not allow_partial:
        raise JaError(
            f"incomplete CFIL decode: {len(out)} of {unc} bytes "
            f"({chunks} chunk(s), pos={pos:#x}/{len(blob):#x})")
    detail = "ok" if complete else f"partial: {len(out)} of {unc} bytes ({chunks} chunks)"
    return dict(data=bytes(out), complete=complete, unc=unc, seg1_len=seg1_len,
                version=version, chunks=chunks, detail=detail)



class JaArchive:
    """Read-only access to a .ja (Auran JET) archive."""

    def __init__(self, path, lazy=True):
        self.path = path
        self._f = open(path, "rb")
        self._f.seek(0, 2)
        self.size = self._f.tell()
        self._f.seek(0)
        hdr = self._f.read(36)
        if hdr[:9] != b"ARCHINFO ":
            raise JaError("not a JA archive (missing ARCHINFO magic)")
        self.tag = hdr[12:16]
        self.version, self.count, self.idx_offset, self.field1c, self.field20 = \
            struct.unpack_from("<IIIII", hdr, 0x10)
        if self.count * 296 + 8 > self.size:
            raise JaError("implausible entry count")
        self.idx_start = self.idx_offset
        self._records = None
        if not lazy:
            self.records

    # -- FIL table -------------------------------------------------------
    def _walk_fil(self):
        f = self._f
        recs = []
        pos = 0x2C
        for i in range(self.count):
            f.seek(pos)
            head = f.read(8)
            if head[:4] != b"FIL ":
                raise JaError(f"FIL record {i} not found at {pos:#x} (got {head[:4]!r})")
            psize = struct.unpack_from("<I", head, 4)[0]
            hdr = f.read(288)
            nul = hdr.find(b"\x00")
            name = hdr[:nul].decode("latin1") if nul >= 0 else hdr.decode("latin1")
            unc, stored, chk = struct.unpack_from("<III", hdr, 260)
            flags = struct.unpack_from("<I", hdr, 284)[0]
            recs.append(dict(name=name, psize=psize, header_offset=pos,
                             data_offset=pos + 8 + 288,
                             unc=unc, stored=stored, chk=chk, flags=flags))
            pos += 8 + psize
        self.fil_end = pos
        return recs

    # -- IDX table -------------------------------------------------------
    def _parse_idx(self):
        f = self._f
        f.seek(self.idx_start)
        magic = f.read(4); area = struct.unpack("<I", f.read(4))[0]
        if magic != b"IDX ":
            raise JaError("IDX table not found at offset from ARCHINFO")
        if area != self.count * 296:
            raise JaError(f"IDX area size mismatch: {area} != 296*{self.count}")
        out = []
        for i in range(self.count):
            rec = f.read(296)
            if len(rec) != 296:
                raise JaError("truncated IDX table")
            nul = rec.find(b"\x00", 8)
            data_off, stored = struct.unpack_from("<II", rec, 0)
            unc, stored2, chk, _z1, _z2, _z3, flags = struct.unpack_from("<IIIIIII", rec, 0x10C)
            out.append(dict(idx=i, name=rec[8:nul].decode("latin1"),
                            data_offset=data_off, stored=stored, unc=unc,
                            chk=chk, flags=flags))
        return out

    @property
    def records(self):
        if self._records is None:
            self._records = self._walk_fil()
        return self._records

    @property
    def idx(self):
        if not hasattr(self, "_idx"):
            self._idx = self._parse_idx()
        return self._idx

    def close(self):
        self._f.close()

    def __enter__(self):
        return self

    def __exit__(self, *exc):
        self.close()

    # -- data access -----------------------------------------------------
    def read_stored(self, rec):
        self._f.seek(rec["data_offset"])
        return self._f.read(rec["stored"])

    def get_data(self, rec, allow_partial=False):
        """Return (bytes, complete, detail)."""
        blob = self.read_stored(rec)
        if rec["flags"] == 0x80:
            info = decompress_cfil(blob, allow_partial=allow_partial)
            return info["data"], info["complete"], info["detail"]
        return blob, True, "raw"

    def check(self, rec, data):
        if rec["flags"] == 0x80 or rec["stored"] == rec["unc"]:
            return crc32_bzip2(data) == rec["chk"] if len(data) == rec["unc"] else None
        return None

    def find(self, name):
        lname = name.lower().replace("\\", "/")
        for i, r in enumerate(self.records):
            if r["name"].lower().replace("\\", "/") == lname:
                return i, r
        for i, r in enumerate(self.idx):
            if r["name"].lower().replace("\\", "/") == lname:
                return i, self.records[i]
        raise KeyError(name)
