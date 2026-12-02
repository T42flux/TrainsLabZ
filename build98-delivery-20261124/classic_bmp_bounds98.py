"""Validate ordinary BI_RGB BMP storage before passing images to Pillow."""

import struct


def validate_classic_bmp(stream, path, *, extent_limit=None):
    header_size = 54
    try:
        data = stream.read(header_size)
        if len(data) != header_size or data[:2] != b"BM" or struct.unpack_from("<I", data, 14)[0] != 40:
            return
        width, signed_height, planes, bits, compression = struct.unpack_from("<iiHHI", data, 18)
        if bits not in (8, 32) or compression != 0:
            return
        if planes != 1:
            raise ValueError(f"Unsupported Classic ground BMP encoding: {path}")
        height = abs(signed_height)
        if width < 1 or not height or signed_height == -0x80000000 or (
                extent_limit is not None and max(width, height) > extent_limit):
            raise ValueError(f"Ground image exceeds the portable decoded texture limits: {path}")

        length = stream.seek(0, 2)
        declared_size, _, _, offset = struct.unpack_from("<IHHI", data, 2)
        palette_count = struct.unpack_from("<I", data, 46)[0]
        if bits == 8 and not palette_count:
            palette_count = 256
        table_end = header_size + 4 * palette_count
        if bits == 8 and (palette_count > 256 or table_end > min(offset, length)):
            raise ValueError(f"Invalid Classic ground BMP palette extent: {path}")
        stride = (width * (bits // 8) + 3) & ~3
        pixel_end = offset + stride * height
        if offset < table_end or pixel_end > length or declared_size and not pixel_end <= declared_size <= length:
            raise ValueError(f"Invalid Classic ground BMP pixel extent: {path}")

        if bits == 8:
            stream.seek(offset)
            for _ in range(height):
                row = stream.read(stride)
                if len(row) != stride:
                    raise ValueError(f"Invalid Classic ground BMP pixel extent: {path}")
                if max(row[:width]) >= palette_count:
                    raise ValueError(f"Invalid Classic ground BMP palette index: {path}")
    finally:
        stream.seek(0)
