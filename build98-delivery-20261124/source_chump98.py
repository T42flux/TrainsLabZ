"""Read property records without the report parser's float rounding."""

import struct


def exact_properties(data):
    from chump_read import _decode_value, _parse_chunk, _read_header

    def read_group(raw, depth):
        assert depth < 40, "Original property nesting exceeds the reader limit"
        result = {}
        offset = 0
        while offset + 4 <= len(raw):
            next_offset, name, kind, value = _parse_chunk(raw, offset, len(raw))
            assert next_offset > offset, "Original property does not advance the record cursor"
            if kind == 0:
                result[name] = read_group(value, depth + 1)
            elif kind == 2:
                result[name] = [word[0] for word in struct.iter_unpack("<f", value[:len(value) // 4 * 4])]
            else:
                result[name] = _decode_value(kind, value, depth, 40)
            offset = next_offset
        return result

    version, size, offset = _read_header(data, 0)
    result = read_group(data[offset:offset + size], 0)
    result.update(__chump_version=version, __declared_len=size)
    return result
