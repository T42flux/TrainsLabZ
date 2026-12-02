"""Decode FT2E v8 block textures present in official local Trainz exports."""

import io
import struct

from texture_decode import decode_dxt1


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


def decode_pc_baked_texture(blob, *, header_mode=STANDARD_HEADER_MODE):
    if blob[28:32] == b"5txd":
        import numpy as np
        from PIL import Image

        width, height, blocks = baked_mips(blob, b"5txd", 3, 16, header_mode=header_mode)[0]
        # A DDS header provides the same BC3 blocks to the standard decoder.
        # DXT5 always has four opaque RGB palette entries, independent of the
        # endpoint order. Its alpha table is separate from these colors.
        fields = [0] * 31
        fields[:5] = [124, 0x81007, height, width, len(blocks)]
        fields[18:21] = [32, 4, int.from_bytes(b"DXT5", "little")]
        fields[26] = 0x1000
        with Image.open(io.BytesIO(b"DDS " + struct.pack("<31I", *fields) + blocks)) as image:
            return np.asarray(image.convert("RGBA")).copy()
    width, height, blocks = baked_dxt1_mips(blob, header_mode=header_mode)[0]
    return decode_dxt1({"width": width, "height": height, "mips": [blocks]})
