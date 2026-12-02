"""Join imported Classic TrackMarks to their pinned legacy trigger owners."""

from hashlib import sha256
import json
import math
import struct


INPUTS = ("source_attachments.json", "trackside_scripts.json", "authored_route.trk")


def load_pinned_trackmark_ranges(catalogue_path, legacy_map_id, legacy_map_directory):
    """Verify the retained stock inputs before using their old ID/offset joins."""
    catalogue = json.loads(catalogue_path.read_bytes())
    if catalogue.get("schema") != "original-map-track-trigger-ranges/1":
        raise ValueError("Unsupported legacy map trigger-range catalogue")
    row = catalogue["maps"][legacy_map_id]
    for name in INPUTS:
        if sha256((legacy_map_directory / name).read_bytes()).hexdigest() != row["inputs"].get(name):
            raise ValueError(f"Legacy trigger owner pin differs: {legacy_map_id}/{name}")
    return row["rows"]


def distance_bits(value):
    if type(value) not in (float, int) or not math.isfinite(value) or value < 0:
        raise ValueError("Invalid original TrackMark distance")
    return struct.unpack("<I", struct.pack("<f", value))[0]


def unique_index(rows, key, label):
    result = {}
    for row in rows:
        value = row[key]
        if value in result:
            raise ValueError(f"Ambiguous {label}: {value}")
        result[value] = row
    return result


def match_legacy_trackmark_owners(registry, instances, attachments, legacy_rows):
    """Return proven legacy IDs/facings by native actor; keep all inputs intact.

    Pass only the legacy table for the same original route, verified with
    load_pinned_trackmark_ranges. Instances are the builder's raw OBS rows.
    The stock range ledger proves the old ID-to-offset pairing. Never fall
    back to nearest scenery, registry order or a coordinate-only match.
    """
    if not legacy_rows:
        return {}
    registry_ids = unique_index(registry["objects"], "id", "script registry ID")
    original = unique_index((row for row in instances if row["role"] == "trackmark"),
                            "recordOffset", "native TrackMark offset")
    mounts = unique_index((row for row in attachments if row["tag"] == "2Ost"),
                          "recordOffset", "native Trackside attachment offset")
    # Some stock range catalogues also carry Trigger rows. They have a
    # different registration path and must keep that ownership.
    pairs = [row for row in legacy_rows if row["recordOffset"] in original or
             registry_ids.get(row["routeId"], {}).get("kind") == "trackmark"]
    unique_index(pairs, "routeId", "legacy TrackMark ID")
    unique_index(pairs, "recordOffset", "legacy TrackMark offset")
    owners, used_contacts = {}, set()
    for proof in pairs:
        offset = proof["recordOffset"]
        route_id = proof["routeId"]
        saved = original.get(offset)
        mount = mounts.get(offset)
        entry = registry_ids.get(route_id)
        if saved is None or mount is None or entry is None or entry.get("kind") != "trackmark":
            raise ValueError(f"Legacy TrackMark owner {route_id} has no exact source offset {offset}")
        host = entry["host"]
        expected = (proof["kuid"], proof["sourceHandle"], proof["sourceDistanceBits"])
        registry_contact = (entry["asset"]["kuid"], host["source_handle"], distance_bits(host["source_distance"]))
        mounted_contact = (mount["kuid"], mount["resolvedHandle"], distance_bits(mount["resolvedDistance"]))
        raw_contact = (saved["wireKuid"].rsplit(":", 1)[0], saved["handle"], saved["distanceBits"])
        raw_pose = (saved["wireKuid"], saved["name"], saved["handle"], saved["distanceBits"], saved["forward"])
        mounted_pose = (mount["sourceKuid"], mount["name"], mount["handle"], distance_bits(mount["distance"]), mount["forward"])
        facing = proof["facing"]
        words = proof["rangeWords"]
        if (expected != registry_contact or expected != mounted_contact or expected != raw_contact or
                mounted_pose != raw_pose or saved["forward"] != mount["resolvedForward"] or
                not isinstance(words, list) or len(words) != 2 or words != saved["primaryWindowWords"] or
                host["facing"] != facing or type(facing) is not int or facing not in (-1, 1)):
            raise ValueError(f"Legacy TrackMark owner {route_id} differs from saved source at offset {offset}")
        if expected in used_contacts:
            raise ValueError(f"Legacy TrackMark owner {route_id} repeats a source contact")
        used_contacts.add(expected)
        actor = saved["actor"]
        if actor in owners or (saved["key"] != route_id and saved["key"] in registry_ids):
            raise ValueError(f"TrackMark actor {actor} has multiple script owners")
        if "native_source_id" in entry or "native_source_member" in entry:
            if (entry.get("native_source_member"), entry.get("native_source_id")) != ("route/mapfile.obs", actor):
                raise ValueError(f"Legacy TrackMark owner {route_id} has a different native actor")
        owners[actor] = dict(routeId=route_id, facing=facing, recordOffset=offset)
    return owners
