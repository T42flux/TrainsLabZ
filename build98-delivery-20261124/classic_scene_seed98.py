"""Derive missing Classic scene ownership ledgers from the original map and prepared rails."""

from hashlib import sha256
import json
import struct

from build57_attachments import read_tlsp
from prepare_northbay_trackside_scripts98 import rail_index


def seed_classic_scene(directory, actors):
    def read(name):
        return json.loads((directory / name).read_bytes())

    source, mounts, registry = "source_scenery.json", "source_attachments.json", "trackside_scripts.json"
    missing = {name for name in (source, mounts, registry) if not (directory / name).is_file()}
    if not missing:
        return {}, {}
    changes = {}
    report = {}
    if source in missing:
        bank = directory / "scenery.bin"
        if bank.is_file() and read_tlsp(bank.read_bytes())[0]:
            raise ValueError("A populated scenery bank requires its original actor placement ledger")
        changes[source] = dict(schema="source-scenery/1", extractionSkipped=[], records=[
            {k: row[k] for k in ("recordId", "recordOffset", "tag", "name", "sourcePoseWords", "sourceBodySha256")} |
            dict(kuid=row["kuid"].rsplit(":", 1)[0], sourceKuid=row["kuid"], placementIndices=[])
            for row in actors])
        report["actors"] = len(actors)
        if not bank.is_file():
            changes["scenery.bin"] = struct.pack("<4sIIII", b"TLSP", 2, 0, 1, 0)
        if not (directory / "scenery_assembly.json").is_file():
            changes["scenery_assembly.json"] = dict(schema="source-scenery-assembly/1", assets={}, instances=[], unresolved=[])
    if mounts in missing:
        ledger = changes[source] if source in changes else read(source)
        indices = {row["recordOffset"]: row["placementIndices"] for row in ledger["records"]}
        rows, unsupported = [], []
        for actor in actors:
            if actor["tag"] == "rCbo":
                offset = actor["recordOffset"]
                if indices[offset]:
                    raise ValueError(f"Existing crossing placement {offset} requires its original attachment ledger")
                rows.append(dict(recordOffset=offset, tag=actor["tag"], sourceKuid=actor["kuid"],
                    kuid=actor["kuid"].rsplit(":", 1)[0], name=actor["name"], position=actor["position"],
                    resolvedPosition=actor["position"], yaw=actor["yaw"], tracksideOffset=actor["subclassOffset"],
                    placementIndices=[], positionSource="original crossing pose"))
                continue
            if not (coordinate := actor["coordinate"]):
                continue
            offset, handle, distance, forward = (actor["recordOffset"], coordinate["handle"],
                                                  coordinate["distance"], coordinate["forward"])
            if indices[offset]:
                raise ValueError(f"Existing mounted placement {offset} requires its original attachment ledger")
            # The stored pose is preserved even when no mesh provider is available.
            rows.append(dict(recordOffset=offset, tag=actor["tag"], sourceKuid=actor["kuid"],
                kuid=actor["kuid"].rsplit(":", 1)[0], name=actor["name"], position=actor["position"],
                rotation=struct.unpack("<f", struct.pack("<I", actor["sourcePoseWords"][4]))[0],
                yaw=actor["yaw"], **coordinate, resolvedHandle=handle, resolvedDistance=distance,
                resolvedForward=forward, placementIndices=[], positionSource="original saved pose and coordinate"))
            unsupported.append(dict(recordOffset=offset, handle=handle))
        changes[mounts] = dict(schema="native-source-attachments/1", instances=rows, unresolved=unsupported,
                               placedPieces=0, nullRecords=0)
        report["attachments"] = len(rows)
    if registry in missing:
        rows, ignored = rail_index(directory, expected=None, excluded_kinds={"road", "other", "trees", "water"})
        track = (directory / "track.bin").read_bytes()
        changes[registry] = dict(schema="gsl-trackside-scripts/v1", track_sha256=sha256(track).hexdigest(), objects=rows)
        report.update(railJunctions=len(rows), nonrailBranchKnots=ignored)
    return changes, report
