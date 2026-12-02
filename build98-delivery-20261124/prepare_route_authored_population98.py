"""Build route-owned placement and contact sidecars from an exact profile and prepared vehicles."""
from hashlib import sha256
import json
import math
from pathlib import Path
import struct
import sys

import numpy as np

TOOLS = Path(__file__).resolve().parents[1] / "TrainsLabZ" / "tools"
sys.path[:0] = [str(TOOLS / "content"), str(TOOLS / "research" / "scripts")]
from build57_attachments import sample
from mesh_read import parse_jirf
from native_session import check_editor_trailer, decode_session, records, vehicle, word


def digest(data):
    return sha256(data).hexdigest()


def encoded(doc):
    return json.dumps(doc, ensure_ascii=True, separators=(",", ":")).encode()


def bits(value):
    return struct.unpack("<I", struct.pack("<f", value))[0]


def prepared_contacts(directory, kuid):
    """Resolve exact loaded mesh names to immutable original contact attachments."""
    directory = Path(directory)
    manifest = json.loads((directory / "vehicle.json").read_bytes())
    source = manifest["sources"]["body"]
    if tuple(manifest["kuid"]) != kuid or tuple(source["kuid"]) != kuid:
        raise ValueError(f"Prepared traincar source does not match exact profile KUID {kuid}")
    body = (directory / "original" / "body").resolve()

    def member(name):
        path = (body / name).resolve()
        if not path.is_relative_to(body):
            raise ValueError(f"Prepared vehicle source path escapes body folder: {name}")
        data = path.read_bytes()
        evidence = source["members"][name]
        if (len(data), digest(data)) != (evidence["bytes"], evidence["sha256"]):
            raise ValueError(f"Prepared vehicle source member was changed: {path}")
        return data

    config_sha = digest(member("config.chump"))
    level = manifest["bodyLevels"][-1]
    model = member(level["source"])
    model_sha = digest(model)
    if model_sha != level["sourceMeshSha256"]:
        raise ValueError(f"Prepared vehicle body source does not match model {kuid}")
    attachments = {row["name"]: [bits(value) for value in row["position"]]
                   for row in parse_jirf(model)["attachments"]}
    if not {"a.limfront", "a.limback", "a.bog0", "a.bog1"} <= attachments.keys():
        raise ValueError(f"Prepared vehicle lacks source body contacts {kuid}")
    proof = dict(path=f"original/body/{level['source']}", sha256=model_sha, configSha256=config_sha,
                 kuid=":".join(map(str, kuid[:2])), attachmentBits=attachments)
    return {part["mesh"]: proof for part in level["parts"]}


def project(row, vertices, paths, links):
    handle, distance, forward = row["handle"], row["distance"], row["forward"]
    for _ in range(32):
        if handle not in links or str(handle) not in paths or links[handle]["class_"] != "rail":
            raise ValueError(f"Missing original rail handle {handle} for {row['name']}")
        link = links[handle]
        point, direction, length = sample(vertices, paths[str(handle)], link, distance, forward)
        if distance <= length + .01:
            break
        knot = link["knotB" if forward else "knotA"]
        following = [other for other in links.values() if other["handle"] != handle and
                     other["class_"] == "rail" and str(other["handle"]) in paths and
                     knot in (other["knotA"], other["knotB"])]
        if len(following) != 1:
            raise ValueError(f"Ambiguous original continuation for {row['name']}")
        distance -= length
        handle, forward = following[0]["handle"], following[0]["knotA"] == knot
    else:
        raise ValueError(f"Source coordinate exceeds 32 sections for {row['name']}")
    delta = point - np.array(row["position"])
    error = float(np.linalg.norm(delta))
    if not math.isfinite(error):
        raise ValueError(f"Nonfinite serialized position for {row['name']}")
    row.update(resolvedHandle=handle, resolvedDistance=distance, resolvedForward=bool(forward),
               resolvedPosition=point.tolist(), worldYawDeg=math.degrees(math.atan2(-direction[0], direction[2])),
               positionErrorM=error, positionDelta=delta.tolist())


def decode_map_population(data):
    """Read the original TRC records without treating them as part of the profile DAT."""
    result = []
    for offset, payload, end in records(data, 0, len(data)):
        manager, version, count = word(data, offset - 4), word(data, payload + 4), word(data, payload + 8)
        if word(data, payload) != 0xcaffa1da or version not in (7, 9) or not 0 < count <= (end - payload - 28) // 17:
            raise ValueError(f"Unsupported map TrainControls header for manager {manager}")
        prefix = payload + 28
        cars = []
        for _ in range(count):
            start = prefix + 17
            member, prefix, evidence = vehicle(data, prefix, end)
            member.update(bodySha256=digest(data[start:prefix]), profileEvidence=evidence)
            cars.append(member)
        if version == 9:
            check_editor_trailer(data, prefix, end, count, manager)
        result.append(dict(sourceMember="route/mapfile.trc", sourceRecordId=manager, sourceTrainOffset=offset,
                           sourceRecordSha256=digest(data[offset - 4:end]), declaredVehicles=count, vehicles=cars))
    return result


def prepare_population(route, map_id, profile_path, profile_kuid, semantics, contacts, *, map_trc=None):
    """Return canonical sidecar bytes and counts for route catalogue admission."""
    route = Path(route)
    raw = Path(profile_path).read_bytes()
    report = decode_session(profile_path, include_evidence=True)
    if report["sourceSha256"] != digest(raw):
        raise ValueError("Profile bytes changed while preparing its sidecars")
    report.update(source="original-profile:" + profile_kuid, semantics=semantics)
    if map_trc is not None:
        trains = decode_map_population(map_trc)
        report.update(mapTrainRoster=dict(sourceSha256=digest(map_trc), trainCount=len(trains)),
                      trains=trains + report["trains"],
                      vehicles=report["vehicles"] + sum(row["declaredVehicles"] for row in trains))
    track = (route / "track.bin").read_bytes()
    count = struct.unpack_from("<I", track, 8)[0]
    vertices = np.frombuffer(track, dtype="<f4", count=count * 3, offset=12).reshape(-1, 3)
    paths = json.loads((route / "curve_geometry.json").read_bytes())["paths"]
    links = {row["handle"]: row for row in json.loads((route / "link_handles.json").read_bytes())["links"]}
    train_evidence, vehicles, meshes = [], [], {}
    for ci, group in enumerate(report["trains"]):
        header = group["sourceTrainOffset"]
        member = map_trc if group.get("sourceMember") == "route/mapfile.trc" else raw
        train_evidence.append(dict(offset=header, count=group["declaredVehicles"], headerHex=member[header:header + 28].hex()))
        for vi, row in enumerate(group["vehicles"]):
            project(row, vertices, paths, links)
            for mesh, proof in contacts(tuple(row["kuid"])).items():
                if meshes.setdefault(mesh, proof) != proof:
                    raise ValueError(f"Conflicting source contacts for loaded mesh {mesh}")
            evidence = row.pop("profileEvidence")
            version = int.from_bytes(bytes.fromhex(evidence["version"]), "little")
            direction = int.from_bytes(bytes.fromhex(evidence["direction"]), "little")
            hoses = bytes.fromhex(evidence["hoses"])
            vehicles.append(dict(consist=ci, vehicle=vi, name=row["name"], profileEvidence=evidence,
                source=[row["sourceOffset"], row["nameOffset"], version, direction,
                        row["handle"], bits(row["distance"]), int(row["forward"]),
                        row["resolvedHandle"], bits(row["resolvedDistance"]), int(row["resolvedForward"]),
                        int(row["legacy"]), *hoses]))
    placement = encoded(report)
    payload = encoded(dict(evidenceKind="source-extraction", mapId=map_id, sessionSha256=digest(placement),
                           profileSha256=digest(raw), contactCatalogSha256=digest(encoded(meshes)),
                           trains=train_evidence, vehicles=vehicles, meshes=meshes))
    inputs = b'{"schema":"native-vehicle-initial-inputs/1","payloadSha256":"' + digest(payload).encode() + b'","payload":' + payload + b"}"
    return placement, inputs, len(train_evidence), len(vehicles)
