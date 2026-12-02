"""Read the authored diurnal table and world-origin latitude of a Classic route."""

import math
import struct

from import_local_kuid98 import read_config
from build_route_catalogues98 import WORLD_ENVIRONMENT_SCHEMA, validate_world_environment
from source_chump98 import exact_properties
from classic_legacy_ground98 import HEADER as GND11, read_layout as legacy_layout


ROW = struct.Struct("<26I")
PC_TRAILER = struct.pack("<8I", 5, 13, 0xffffffff, 16, 0xfeedceeb, 5, 13, 0xffffffff)


def diurnal_bank(ground):
    if ground.startswith(GND11):
        layout = legacy_layout(ground)
        rows = ground[layout.lighting_start:layout.lighting_end]
        if not 1 <= len(rows) // ROW.size <= 32:
            raise ValueError("Classic GND11 needs one to 32 authored diurnal rows")
        return layout.lighting_start, rows
    if len(ground) < 8 or ground[:4] not in (b"GND\x0d", b"GND\x0e"):
        raise ValueError("Automatic route environment requires GND11, GND13 or GND14")
    version = ground[3]
    boards, = struct.unpack_from("<I", ground, 4)
    head = 8 + 20 * boards
    if not boards or head > len(ground):
        raise ValueError("Invalid Classic ground board directory")
    first_board = min(struct.unpack_from("<I", ground, 20 + 20 * i)[0] for i in range(boards))
    if not head <= first_board < len(ground):
        raise ValueError("Invalid Classic ground board offset")
    if first_board == head:
        raise ValueError("Classic ground has no authored diurnal table")
    if first_board < head + 20:
        raise ValueError("Incomplete Classic diurnal table header")
    lead, table_version, wrapped_count, _, wrapped_sentinel = struct.unpack_from("<5I", ground, head)
    if lead == 0xffffffff and table_version == 1 and wrapped_sentinel == 0xffffffff:
        start, count = head + 28, wrapped_count
        # The wrapped format has date/wind/snow and water words after the lighting keys.
        end = first_board - (72 if version == 13 else 40)
    elif version == 13 and wrapped_count == 0xffffffff:
        # Northbay's PC format lacks the leading wrapper and the date/wind/snow words.
        start, count = head + 20, lead
        end = first_board - 56
    else:
        raise ValueError("Unsupported Classic diurnal table header")
    if end != start + count * ROW.size or (version == 13 and ground[first_board - 32:first_board] != PC_TRAILER):
        raise ValueError("Invalid Classic diurnal table extent or trailer")
    if not count:
        raise ValueError("Classic ground has no authored diurnal rows")
    if count > 32:
        raise ValueError("Classic diurnal table exceeds 32 authored rows")
    return start, ground[start:end]


def source_latitude(config):
    origin = config.get("world-origin")
    value = origin.get("latitude") if isinstance(origin, dict) else None
    if value is None:
        raise ValueError("Classic map config has no authored world-origin latitude")
    if not isinstance(value, list) or len(value) != 3 or any(
            type(field) not in (int, float) or not math.isfinite(field) for field in value):
        raise ValueError("Invalid authored world-origin latitude")
    degrees, minutes, hemisphere = value
    if not 0 <= degrees <= 90 or not 0 <= minutes < 60 or hemisphere not in (-1, 1):
        raise ValueError("Invalid authored world-origin latitude")
    return (degrees + minutes / 60) * hemisphere


def derive_environment(route, map_id, *, ground_path=None):
    _, bank = diurnal_bank((ground_path or route / "mapfile.gnd").read_bytes())
    config = (route / "config.chump").read_bytes()
    read_config("config.chump", config)
    from chump_read import ChumpError
    try:
        config = exact_properties(config)
    except (AssertionError, ChumpError, IndexError, struct.error) as error:
        raise ValueError("Invalid authored world-origin config") from error
    return validate_world_environment(dict(schema=WORLD_ENVIRONMENT_SCHEMA, map=map_id,
                                           latitude=source_latitude(config),
                                           lightingKeyWords=[list(row) for row in ROW.iter_unpack(bank)]), map_id)
