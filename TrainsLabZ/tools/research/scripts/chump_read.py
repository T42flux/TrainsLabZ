"""chump_read.py - Trainz "Chump" (ACS$) serialized config parser.

Container (from reports/02-ja-format.md §7.1, cross-checked with the engine's
N3Jet10ConfigData6Writer and ChumpLib):
    "ACS$" u32 version=1 u32 pad u32 dataLen
    then chunks until dataLen consumed:
        u32 pairLength          # length of everything AFTER this field
        u8  nameLength          # includes NUL (name may lack NUL in odd files)
        char name[nameLength]
        u8  chunkType           # 0 Soup, 1 Integer, 2 Float, 3 Text, 4 Raw,
                                # 5 Null, 12 RawAligned, 13 KUID
        data                    # pairLength - nameLength - 1 bytes

KUID binary: 8 bytes; first u32 = (version<<25)|(user_id & 0x1FFFFFF),
second u32 = content id.

Usage (CLI):
    python chump_read.py <config.chump> [--json out.json] [--max-depth N]
"""
import json
import os
import struct
import sys

TYPE_NAMES = {0: "Soup", 1: "Integer", 2: "Float", 3: "Text", 4: "Raw",
              5: "Null", 12: "RawAligned", 13: "KUID"}


class ChumpError(Exception):
    pass


def decode_kuid(b):
    (v, cid) = struct.unpack("<II", b[:8])
    user = v & 0x1FFFFFF
    if user & 0x1000000:
        user -= 0x2000000
    version = (v >> 25) & 0x7F
    return user, cid, version


def _read_header(d, pos):
    if d[pos:pos + 4] != b"ACS$":
        raise ChumpError("not an ACS$ chump")
    version, pad, length = struct.unpack_from("<III", d, pos + 4)
    return version, length, pos + 16


def _parse_chunk(d, pos, end):
    if pos + 5 > end:
        raise ChumpError("chunk header past end")
    (pair_len,) = struct.unpack_from("<I", d, pos)
    body = pos + 4
    if body + pair_len > end + 4:
        raise ChumpError("chunk body past end")
    name_len = d[body]
    name = d[body + 1: body + 1 + name_len].split(b"\x00")[0].decode(
        "utf-8", "replace")
    ctype = d[body + 1 + name_len]
    data_at = body + 2 + name_len
    data_len = pair_len - name_len - 1
    raw = d[data_at: data_at + data_len]
    return pos + 4 + pair_len, name, ctype, raw


def _decode_value(ctype, raw, depth, max_depth):
    if ctype == 0:
        return parse_chunks_buf(raw, depth + 1, max_depth)
    if ctype == 1:
        n = len(raw) // 4
        return list(struct.unpack("<%di" % n, raw[:n * 4]))
    if ctype == 2:
        n = len(raw) // 4
        return [round(x, 6) for x in struct.unpack("<%df" % n, raw[:n * 4])]
    if ctype == 3:
        return raw.split(b"\x00")[0].decode("utf-8", "replace")
    if ctype == 13 and len(raw) >= 8:
        user, cid, ver = decode_kuid(raw)
        return {"kuid": "%d:%d" % (user, cid), "version": ver}
    return raw.hex()


def parse_chunks_buf(buf, depth=0, max_depth=40):
    """Parse a buffer of consecutive chunks (no ACS header)."""
    out = {}
    pos, end = 0, len(buf)
    while pos + 4 <= end:
        try:
            npos, name, ctype, raw = _parse_chunk(buf, pos, end)
        except ChumpError:
            break
        if npos <= pos:
            break
        out[name] = _decode_value(ctype, raw, depth, max_depth) \
            if depth < max_depth else "<max-depth>"
        pos = npos
    return out


def parse_chump(data, max_depth=40):
    if data[:4] != b"ACS$":
        # Some chumps appear with junk before/after; search for the magic.
        i = data.find(b"ACS$")
        if i < 0:
            raise ChumpError("no ACS$ magic")
        data = data[i:]
    version, length, start = _read_header(data, 0)
    body = data[start:start + length]
    tree = parse_chunks_buf(body, 0, max_depth)
    tree["__chump_version"] = version
    tree["__declared_len"] = length
    return tree


def flatten(tree, prefix=""):
    """Yield (path, value) for scalar leaves."""
    for k, v in tree.items():
        if k.startswith("__"):
            continue
        p = "%s/%s" % (prefix, k) if prefix else k
        if isinstance(v, dict) and "kuid" not in v:
            yield from flatten(v, p)
        else:
            yield p, v


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    path = sys.argv[1]
    data = open(path, "rb").read()
    tree = parse_chump(data)
    out = None
    if "--json" in sys.argv:
        out = sys.argv[sys.argv.index("--json") + 1]
    text = json.dumps(tree, indent=1, ensure_ascii=False)
    if out:
        with open(out, "w", encoding="utf-8") as f:
            f.write(text)
        print("wrote %s (%d bytes)" % (out, len(text)))
    else:
        print(text[:8000])
    return 0


if __name__ == "__main__":
    sys.exit(main())
