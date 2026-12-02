"""Build working editor banks for verified omissions in Classic source pairs."""

import json
import struct

from classic_profile_track98 import layer_flags


def empty_records(kind):
    return struct.pack("<8I", 5, kind, 0xFFFFFFFF, 16, 0xFEEDCEEB, 5, kind, 0xFFFFFFFF)


def default_layer(stock, *, session, route_layers=None):
    # ANG1 0x12dfdc allocates route slot 0 or session slot 128 with flags 1.
    # Its writer at 0x12f51c emits the current route visibility flags before
    # the session rows. Absent session LYR clears only the session slots.
    scope = "session" if session else "route"
    token = f"$grps_layers_default_{scope}"
    catalogue = json.loads((stock / "backend/script-global-strings-v1.json").read_bytes())["tables"]
    desktop, handheld = (catalogue[table][token] for table in ("InterfaceText.txt", "InterfaceTextHandheld.txt"))
    if desktop != handheld or not desktop or "\0" in desktop:
        raise ValueError(f"Original default {scope} layer name differs between stock interfaces")
    name = desktop.encode("utf-8") + b"\0"
    wire = struct.pack("<I", 2)
    if session:
        flags = layer_flags(route_layers, session=False)
        wire += bytes([len(flags)])
        wire += b"".join(bytes((slot, flag & 4)) for slot, flag in sorted(flags.items()))
    return wire + struct.pack("<BBI", 1, 128 if session else 0, len(name)) + name + b"\x01"


def route_working_banks(source, stock):
    supplements = {}
    if "mapfile.trc" not in source:
        supplements["mapfile.trc"] = empty_records(9)
    if "mapfile.lyr" not in source:
        supplements["mapfile.lyr"] = default_layer(stock, session=False)
    return supplements


def profile_working_banks(source, route, stock):
    supplements = {}
    if "profile.obs" not in source:
        supplements["profile.obs"] = struct.pack("<I", 9) + empty_records(9)
    if "profile.trk" not in source:
        supplements["profile.trk"] = struct.pack("<I", 2) + empty_records(2) * 2
    if "profile.lyr" not in source:
        supplements["profile.lyr"] = default_layer(stock, session=True, route_layers=route["mapfile.lyr"])
    return supplements
