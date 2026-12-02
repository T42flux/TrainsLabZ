"""Decode verified FT2E v8 and Trainz 12 JIRF texture layouts."""

import io
import struct

from texture_decode import decode_bgra8, decode_dxt1


STANDARD_HEADER_MODE = b"\0\x01\x03\x03\x01"


def baked_dxt1_mips(blob, *, header_mode=STANDARD_HEADER_MODE):
    return baked_mips(blob, b"1txd", 1, 8, header_mode=header_mode)


def baked_mips(blob, codec, mode, block_size, *, header_mode=STANDARD_HEADER_MODE):
    if len(blob) < 40 or blob[:8] != b"FT2E\x08\0\0\0" or blob[28:32] != codec:
        raise ValueError("Unsupported baked texture version or codec")
    width, height = struct.unpack_from("<2I", blob, 8)
    if any(size < 1 or size > 4096 or size & (size - 1) for size in (width, height)):
        raise ValueError("Unsupported baked texture dimensions")
    # The checked export stores all mip levels, largest first, after an
    # explicit length table. Keep untraced header fields constrained to the
    # observed texture mode. The four swatch bytes are outside the block data.
    levels = blob[17]
    if (levels != max(width, height).bit_length() or blob[16] != 0 or
            blob[18] != mode or blob[19:24] != header_mode or
            struct.unpack_from("<I", blob, 24)[0] not in (0, 1)):
        raise ValueError("Unsupported baked texture mip or header mode")
    cursor = 36 + 4 * levels
    if cursor > len(blob):
        raise ValueError("Truncated baked texture mip length table")
    mips = []
    for index, size in enumerate(struct.unpack_from(f"<{levels}I", blob, 36)):
        mip_width = max(1, width >> index)
        mip_height = max(1, height >> index)
        expected = ((mip_width + 3) // 4) * ((mip_height + 3) // 4) * block_size
        if size != expected or cursor + size > len(blob):
            raise ValueError(f"Invalid baked texture mip {index} extent")
        mips.append((mip_width, mip_height, blob[cursor:cursor + size]))
        cursor += size
    if cursor != len(blob):
        raise ValueError("Unexpected baked texture tail")
    return mips


def decode_bc3(width, height, blocks):
    import numpy as np
    from PIL import Image

    # A DDS header provides the same BC3 blocks to the standard decoder.
    # DXT5 always has four RGB palette entries, independent of endpoint order.
    fields = [0] * 31
    fields[:5] = [124, 0x81007, height, width, len(blocks)]
    fields[18:21] = [32, 4, int.from_bytes(b"DXT5", "little")]
    fields[26] = 0x1000
    with Image.open(io.BytesIO(b"DDS " + struct.pack("<31I", *fields) + blocks)) as image:
        return np.asarray(image.convert("RGBA")).copy()


def decode_pc_baked_texture(blob, *, header_mode=STANDARD_HEADER_MODE):
    if blob[28:32] == b"5txd":
        width, height, blocks = baked_mips(blob, b"5txd", 3, 16, header_mode=header_mode)[0]
        return decode_bc3(width, height, blocks)
    width, height, blocks = baked_dxt1_mips(blob, header_mode=header_mode)[0]
    return decode_dxt1({"width": width, "height": height, "mips": [blocks]})


def is_jirf_baked_texture(blob):
    if len(blob) < 40 or blob[:4] != b"JIRF" or blob[8:16] != b"MMTFINFO":
        return False
    hint = struct.unpack_from("<I", blob, 36)[0]
    if hint in (1, 3):
        # Other uncompressed container layouts already use the legacy host decoder.
        return len(blob) >= 116 and struct.unpack_from("<3I", blob, 16) == (96, 0x108, 0)
    return hint in (10, 12)


def decode_jirf_baked_texture(blob):
    if (len(blob) < 116 or not is_jirf_baked_texture(blob)
            or struct.unpack_from("<I", blob, 4)[0] != len(blob) - 8
            or struct.unpack_from("<I", blob, 16)[0] != 96):
        raise ValueError("Invalid JIRF baked texture frame")
    flags, reserved, levels, alpha, codec, width, height = struct.unpack_from("<7I", blob, 20)
    if flags != 0x108 or reserved != 0 or alpha > 1:
        raise ValueError("Unsupported JIRF baked texture header mode")
    if any(size < 1 or size > 4096 or size & (size - 1) for size in (width, height)):
        raise ValueError("Unsupported JIRF baked texture dimensions")
    if levels != max(width, height).bit_length():
        raise ValueError("Unsupported JIRF baked texture mip count")
    cursor = 116
    bgra = codec in (1, 3)
    block_size = 16 if codec == 12 else 8
    for level in range(levels - 1, -1, -1):
        if len(blob) - cursor < 8 or blob[cursor:cursor + 4] != b"MMAP":
            raise ValueError(f"Missing JIRF baked texture mip {level}")
        size = struct.unpack_from("<I", blob, cursor + 4)[0]
        cursor += 8
        w, h = max(1, width >> level), max(1, height >> level)
        extent = w * h * 4 if bgra else ((w + 3) // 4) * ((h + 3) // 4) * block_size
        if size != extent or extent > len(blob) - cursor:
            raise ValueError(f"Invalid JIRF baked texture mip {level} extent")
        if level == 0:
            blocks = blob[cursor:cursor + extent]
        cursor += extent
    if cursor != len(blob):
        raise ValueError("Unexpected JIRF baked texture tail")
    info = {"width": width, "height": height, "mips": [blocks]}
    if bgra:
        return decode_bgra8(info)
    if codec == 12:
        return decode_bc3(width, height, blocks)
    return decode_dxt1(info)
