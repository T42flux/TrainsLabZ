"""texture_decode.py - Trainz .texture (JIRF) container decoder.

Container (reverse-engineered from the mobile dump; see reports/02 and 07):
    "JIRF" + u32 bodyLen
    "MMTFINFO" + u32 size + payload (96 bytes):
        +0x00 u32 struct size (96)
        +0x04 u32 flags (0x108)
        +0x08 u32 0
        +0x0C u32 mip count
        +0x10 u32 alpha flag (1) / 0
        +0x14 u32 format: 1 = BGRA8, 3 = BGRA8, 28 = ETC1
        +0x18 u32 width
        +0x1C u32 height
        +0x54 3f average colour
    repeated: "MMAP" + u32 size + payload, mips from 1x1 up to width x height.

Codec detection: the MMTFINFO format field is authoritative
(1 = BGRA8, 3 = BGRA8, 28 = ETC1).  DXT1 and ETC1 share identical mip sizes
(8 bytes per 4x4 block) so size alone cannot distinguish them; a size-based
fallback is kept for unknown hints.

Channel order: the uncompressed 32-bpp formats (hints 1 and 3) store bytes in
BGRA order, not RGBA.  Proof: for 794 sampled hint-1 textures the MMTFINFO
average colour at +0x54 equals the decoded mean only when the byte order is
read as BGRA (max error 0.000; reading RGBA is off by up to 0.081), while 135
sampled ETC1 textures match RGBA (max 0.016).  Interpreting hint-1 as RGBA
turns skin red-dominant into blue - the "blue people" bug.  Hint 3 textures
(6 in the corpus) are also 32-bpp and likewise match only as BGRA.  The
decoders normalise to true RGBA output for the PNG writer.

Decoders: BGRA8, RGBA8, ETC1 (numpy), DXT1, DXT3, DXT5 (numpy).
TGA/JPEG passthrough: decode with Pillow directly.

Exports PNG via Pillow.
"""
import io
import struct

try:
    import numpy as np
except ImportError:  # pragma: no cover
    np = None
from PIL import Image

FMT_NAMES = {1: "BGRA8", 3: "BGRA8", 28: "ETC1"}


class TextureError(Exception):
    pass


def parse_container(blob):
    """Return dict(width, height, fmt_hint, alpha, mips=[(w,h,bytes)...])."""
    if blob[:4] != b"JIRF":
        raise TextureError("not a JIRF texture")
    body_len = struct.unpack_from("<I", blob, 4)[0]
    p = 8
    end = min(len(blob), 8 + body_len)
    info = None
    mips = []
    while p + 8 <= end:
        tag = blob[p:p + 8] if blob[p:p + 8] == b"MMTFINFO" else blob[p:p + 4]
        if p + len(tag) + 4 > end:
            break
        size = struct.unpack_from("<I", blob, p + len(tag))[0]
        payload = blob[p + len(tag) + 4:p + len(tag) + 4 + size]
        if tag == b"MMTFINFO":
            if len(payload) < 32:
                raise TextureError("short MMTFINFO")
            vals = struct.unpack_from("<8I", payload, 0)
            info = {"flags": vals[0], "mip_count": vals[2], "alpha": vals[3],
                    "fmt_hint": vals[4], "width": vals[5], "height": vals[6],
                    "vals": list(vals)}
            if len(payload) >= 0x5C:
                info["avg_color"] = struct.unpack_from("<3f", payload, 0x50)
        elif tag == b"MMAP":
            mips.append(payload)
        else:
            raise TextureError("unknown chunk %r at %#x" % (tag, p))
        p += len(tag) + 4 + size
    if info is None:
        raise TextureError("no MMTFINFO")
    if not mips and info["width"] * info["height"]:
        mips = [b""] * max(1, info["mip_count"])
    info["mips"] = mips
    return info


def detect_codec(info):
    """Return codec name from the MMTFINFO format hint, size fallback.

    The format field is authoritative: 1 = RGBA8, 28 = ETC1.  DXT1 and ETC1
    share the same mip sizes, so the hint must win for both.  Unknown hints
    fall back to size matching (RGBA8 / DXT1 / DXT3 / DXT5).
    """
    hint = FMT_NAMES.get(info["fmt_hint"])
    if hint:
        return hint
    # unknown hint: fall through to size heuristics (RGBA8/DXT); note that the
    # known 32-bpp hints (1, 3) are BGRA and never reach this path
    w, h, mips = info["width"], info["height"], info["mips"]
    if not mips:
        return "unknown"
    big = max(len(m) for m in mips)
    cands = []
    if big == w * h * 4:
        cands.append("RGBA8")
    if big == max(1, w // 4) * max(1, h // 4) * 8:
        cands.append("DXT1")
    if big == max(1, w // 4) * max(1, h // 4) * 16:
        cands.append("DXT3")
        cands.append("DXT5")
    if big == w * h:
        cands.append("DXT3")
        cands.append("DXT5")
    if cands:
        return cands[0]
    return "unknown"


def decode_rgba8(info):
    w, h = info["width"], info["height"]
    data = info["mips"][-1]
    need = w * h * 4
    if len(data) < need:
        raise TextureError("RGBA8 mip too short")
    arr = np.frombuffer(data[:need], dtype=np.uint8).reshape(h, w, 4)
    return arr.copy()


def decode_bgra8(info):
    """32-bpp uncompressed texture; bytes are B,G,R,A (MMTFINFO hints 1 and 3).

    Output is normalised to RGBA (alpha untouched).
    """
    w, h = info["width"], info["height"]
    data = info["mips"][-1]
    need = w * h * 4
    if len(data) < need:
        raise TextureError("BGRA8 mip too short")
    arr = np.frombuffer(data[:need], dtype=np.uint8).reshape(h, w, 4)
    return arr[:, :, [2, 1, 0, 3]].copy()


def _rgb565(v):
    r = (v >> 11) & 0x1F
    g = (v >> 5) & 0x3F
    b = v & 0x1F
    return np.array([
        (r << 3) | (r >> 2),
        (g << 2) | (g >> 4),
        (b << 3) | (b >> 2),
    ], dtype=np.uint16)


def _dxt_color_block(block, out, bx, by, w, h):
    c0 = block[0] | (block[1] << 8)
    c1 = block[2] | (block[3] << 8)
    bits = int.from_bytes(block[4:8], "little")
    e0, e1 = _rgb565(c0), _rgb565(c1)
    colors = np.zeros((4, 3), dtype=np.uint8)
    colors[0] = e0
    colors[1] = e1
    if c0 > c1:
        colors[2] = (2 * e0 + e1) // 3
        colors[3] = (e0 + 2 * e1) // 3
    else:
        colors[2] = (e0 + e1) // 2
        colors[3] = 0
    for j in range(4):
        for i in range(4):
            code = (bits >> (2 * (4 * j + i))) & 3
            x, y = bx * 4 + i, by * 4 + j
            if x < w and y < h:
                out[y, x, :3] = colors[code]
    if c0 <= c1:
        for j in range(4):
            for i in range(4):
                code = (bits >> (2 * (4 * j + i))) & 3
                x, y = bx * 4 + i, by * 4 + j
                if x < w and y < h and code == 3:
                    out[y, x, 3] = 0


def decode_dxt1(info, alpha=False):
    w, h, data = info["width"], info["height"], info["mips"][-1]
    bw, bh = (w + 3) // 4, (h + 3) // 4
    out = np.zeros((h, w, 4), dtype=np.uint8)
    out[:, :, 3] = 255
    need = bw * bh * 8
    if len(data) < need:
        raise TextureError("DXT1 data too short")
    for by in range(bh):
        for bx in range(bw):
            off = (by * bw + bx) * 8
            _dxt_color_block(data[off:off + 8], out, bx, by, w, h)
    return out


def decode_dxt3(info):
    w, h, data = info["width"], info["height"], info["mips"][-1]
    bw, bh = (w + 3) // 4, (h + 3) // 4
    out = np.zeros((h, w, 4), dtype=np.uint8)
    need = bw * bh * 16
    if len(data) < need:
        raise TextureError("DXT3 data too short")
    for by in range(bh):
        for bx in range(bw):
            off = (by * bw + bx) * 16
            alpha = data[off:off + 8]
            for j in range(4):
                for i in range(4):
                    x, y = bx * 4 + i, by * 4 + j
                    if x < w and y < h:
                        byte = alpha[j * 2 + i // 2]
                        nib = (byte >> (4 * (i % 2))) & 0xF
                        out[y, x, 3] = nib * 17
            _dxt_color_block(data[off + 8:off + 16], out, bx, by, w, h)
    return out


def decode_dxt5(info):
    w, h, data = info["width"], info["height"], info["mips"][-1]
    bw, bh = (w + 3) // 4, (h + 3) // 4
    out = np.zeros((h, w, 4), dtype=np.uint8)
    need = bw * bh * 16
    if len(data) < need:
        raise TextureError("DXT5 data too short")
    for by in range(bh):
        for bx in range(bw):
            off = (by * bw + bx) * 16
            a0, a1 = data[off], data[off + 1]
            abits = int.from_bytes(data[off + 2:off + 8], "little")
            if a0 > a1:
                av = [a0, a1] + [
                    ((7 - i) * a0 + i * a1) // 7 for i in range(2, 8)]
            else:
                av = [a0, a1] + [
                    ((5 - i) * a0 + i * a1) // 5 for i in range(2, 6)]
                av += [0, 255]
            for j in range(4):
                for i in range(4):
                    x, y = bx * 4 + i, by * 4 + j
                    if x < w and y < h:
                        idx = (abits >> (3 * (4 * j + i))) & 7
                        out[y, x, 3] = av[idx]
            _dxt_color_block(data[off + 8:off + 16], out, bx, by, w, h)
    return out


ETC1_MODIFIERS = np.array(
    [[2, 8], [5, 17], [9, 29], [13, 42], [18, 60], [24, 80], [33, 106],
     [47, 183]], dtype=np.int16)
ETC1_SUBBLOCK = np.array(
    [[0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1],
     [0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1]], dtype=np.int16)
ETC1_WRITE_ORDER = np.array(
    [0, 4, 8, 12, 1, 5, 9, 13, 2, 6, 10, 14, 3, 7, 11, 15], dtype=np.int64)


def decode_etc1(info):
    """ETC1 RGB8 decoder (individual + differential modes).

    Exact port of the reference C++ decoder (Perfare/Texture2DDecoder
    etc.cpp, decode_etc1_block): byte-oriented bit fields, uint8 truncation
    semantics, modifier selected by low bits (j) and sign by high bits (k),
    pixels enumerated column-major (i = x*4 + y) via the write-order table.
    ETC1 has no alpha channel; output alpha is 255.
    """
    w, h, data = info["width"], info["height"], info["mips"][-1]
    nbx, nby = (w + 3) // 4, (h + 3) // 4
    need = nbx * nby * 8
    if len(data) < need:
        raise TextureError("ETC1 data too short")
    blk = np.frombuffer(data[:need], dtype=np.uint8).reshape(nby, nbx, 8)
    b0 = blk[:, :, 0].astype(np.int32)
    b1 = blk[:, :, 1].astype(np.int32)
    b2 = blk[:, :, 2].astype(np.int32)
    b3 = blk[:, :, 3].astype(np.int32)
    b4 = blk[:, :, 4].astype(np.int32)
    b5 = blk[:, :, 5].astype(np.int32)
    b6 = blk[:, :, 6].astype(np.int32)
    b7 = blk[:, :, 7].astype(np.int32)

    flip = b3 & 1
    diff = (b3 >> 1) & 1
    code1 = (b3 >> 5) & 7
    code2 = (b3 >> 2) & 7

    # individual mode: two 4-bit colours per byte, expanded nibble|nibble<<4
    ind0 = [(b0 & 0xF0) | (b0 >> 4), (b1 & 0xF0) | (b1 >> 4),
            (b2 & 0xF0) | (b2 >> 4)]
    ind1 = [((b0 & 0x0F) | (b0 << 4)) & 0xFF,
            ((b1 & 0x0F) | (b1 << 4)) & 0xFF,
            ((b2 & 0x0F) | (b2 << 4)) & 0xFF]

    # differential mode: 5-bit base + signed 3-bit delta, uint8 wrap, then
    # replicate the 5 bits into 8 (v | v >> 5)
    dif0, dif1 = [], []
    for b in (b0, b1, b2):
        base = b & 0xF8
        delta = ((b << 3) & 0x18) - ((b << 3) & 0x20)
        d1 = (base + delta) & 0xFF
        dif0.append(base | (base >> 5))
        dif1.append(d1 | (d1 >> 5))

    c0 = [np.where(diff == 1, dif0[i], ind0[i]).astype(np.int32)
          for i in range(3)]
    c1 = [np.where(diff == 1, dif1[i], ind1[i]).astype(np.int32)
          for i in range(3)]

    j = (b6 << 8) | b7   # modifier lsb stream
    k = (b4 << 8) | b5   # sign bit stream

    blockbuf = np.zeros((nby, nbx, 16, 3), dtype=np.uint8)
    for i in range(16):
        part = ETC1_SUBBLOCK[flip.ravel(), i].reshape(nby, nbx)
        code = np.where(part == 0, code1, code2)
        m = ETC1_MODIFIERS[code, ((j >> i) & 1)]
        sign = (k >> i) & 1
        for ch in range(3):
            base = np.where(part == 0, c0[ch], c1[ch])
            val = np.where(sign == 1, base - m, base + m)
            blockbuf[:, :, ETC1_WRITE_ORDER[i], ch] = np.clip(val, 0, 255)

    img = blockbuf.reshape(nby, nbx, 4, 4, 3).transpose(0, 2, 1, 3, 4)
    img = img.reshape(nby * 4, nbx * 4, 3)[:h, :w]
    out = np.full((h, w, 4), 255, dtype=np.uint8)
    out[:, :, :3] = img
    return out


DECODERS = {
    "BGRA8": decode_bgra8,
    "RGBA8": decode_rgba8,
    "DXT1": decode_dxt1,
    "DXT3": decode_dxt3,
    "DXT5": decode_dxt5,
    "ETC1": decode_etc1,
}


def decode_texture(blob):
    """Return (RGBA ndarray HxWx4, codec, width, height)."""
    info = parse_container(blob)
    codec = detect_codec(info)
    fn = DECODERS.get(codec)
    if fn is None:
        raise TextureError("unsupported codec %r (fmt hint %d)"
                           % (codec, info.get("fmt_hint", -1)))
    rgba = fn(info)
    return rgba, codec, info["width"], info["height"]


def decode_image_file(blob):
    """TGA/JPEG/PNG passthrough via Pillow. Returns RGBA ndarray."""
    img = Image.open(io.BytesIO(blob))
    return np.array(img.convert("RGBA"))


def png_bytes(rgba):
    img = Image.fromarray(rgba, "RGBA")
    buf = io.BytesIO()
    img.save(buf, format="PNG", optimize=False)
    return buf.getvalue()


def main():
    import sys
    path = sys.argv[1]
    out = sys.argv[2] if len(sys.argv) > 2 else None
    blob = open(path, "rb").read()
    try:
        rgba, codec, w, h = decode_texture(blob)
    except TextureError as e:
        print("texture decode failed:", e)
        return 1
    print("%s: %dx%d codec=%s" % (path, w, h, codec))
    if out:
        open(out, "wb").write(png_bytes(rgba))
        print("wrote", out)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
