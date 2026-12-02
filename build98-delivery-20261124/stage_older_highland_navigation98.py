"""Prepare the original Classic Trackside direction policy for older Highland."""

import argparse
from collections import Counter, defaultdict
from hashlib import sha256
import math
from pathlib import Path
import struct
from tempfile import TemporaryDirectory

from import_local_kuid98 import label, scalar
from normalize_local_route_track98 import validate_trk
from prepare_legacy_highland_ground_r62298 import KUID, MAP, TRACK_SHA
from prepare_older_highland_scenery_r62498 import OBS_SHA, actor_rows, compact
from stage_highland_scene_preparation98 import digest, link, read, write
from stage_northbay_navigation98 import authored_policy, verify_native
from stage_older_highland_speedboards98 import CLASSIC, source_configs


FILE = "backend/track-direction-assets-older-highland-trainz12.json"
HERE = Path(__file__).resolve().parent
ELF = HERE.parent / "TrainsLabZ/research/references/apk-libs/libtrainz_ang1gs.so"
LEDGER = ("source_attachments.json", "source_scenery.json", "external-map-names.json",
          "trackside_scripts.json", "speedboards.json")
POPULATION = {"speedboard": 86, "trigger": 18, "trackmark": 2, "decoration": 2}


def classify(config):
    kind = scalar(config, "kind")
    script = scalar(config, "script")
    script_class = scalar(config, "class")
    if kind == "scenery" and script_class in ("TrackMark", "Trigger"):
        role = script_class.lower()
    elif script_class is None and kind in ("scenery", "mospeedboard"):
        role = "speedboard" if kind == "mospeedboard" else "decoration"
    else:
        raise ValueError("Unreviewed original Trackside kind or class")
    word, limit = authored_policy(config)
    fields = dict(kind=kind)
    if script is not None:
        fields["script"] = script
    if script_class is not None:
        fields["class"] = script_class
    if word is not None:
        fields["search-limit"] = word
    return dict(config=fields, navigationRole=role, authoredSearchLimitWord=word,
                searchLimit=limit, initializedSearchLimitMask=0x08000000 if limit else 0)


def prepare(source, classic, elf):
    track = source / "authored_route.trk"
    obs = source / "native-source/route/mapfile.obs"
    if digest(track) != TRACK_SHA or digest(obs) != OBS_SHA:
        raise ValueError("Expected the original older Highland route banks")
    raw = obs.read_bytes()
    records = {row["recordOffset"]: row for row in actor_rows(raw) if row["tag"] == "2Ost"}
    mounts = [row for row in read(source / LEDGER[0])["instances"] if row["tag"] == "2Ost"]
    if len(mounts) != len(records) or records.keys() != {row["recordOffset"] for row in mounts}:
        raise ValueError("Original OBS9 and mounted Trackside populations differ")
    wanted = {tuple(map(int, row["kuid"].split(":"))) for row in records.values()}
    configs, archives = source_configs(classic, wanted, classify)
    assets = {label(key): item for key, item in sorted(configs.items())}
    _, frames = validate_trk(track.read_bytes())
    links = {handle for tag, _, handle in frames if tag in ("tSkt", "rBkt")}
    instances = []
    same_coordinate = defaultdict(list)
    for mount in mounts:
        offset = mount["recordOffset"]
        record = records[offset]
        native = record["coordinate"]
        wire = record["kuid"]
        cfg = assets[wire]
        actor = record["recordId"]
        handle, distance, forward = (native[field] for field in ("handle", "distance", "forward"))
        if (mount["sourceKuid"] != wire or mount["name"] != record["name"] or
                handle not in links or not math.isfinite(distance) or distance < 0 or any(
                    mount[field] != native[field] for field in ("handle", "distance", "forward", "sourceOffset"))):
            raise ValueError(f"Trackside cannot join its original placement and rail: {actor}")
        coordinate_offset = native["sourceOffset"]
        end = offset + 16 + struct.unpack_from("<I", raw, offset + 12)[0]
        subclass = raw[coordinate_offset - (13 if native["legacy"] else 5):end]
        distance_bits, = struct.unpack_from("<I", raw, coordinate_offset + 8)
        same_coordinate[(wire, handle, distance_bits)].append(dict(actor=actor, forward=forward))
        instances.append(dict(
            actor=actor, key=f"native:route:{actor}", tag=record["tag"], recordOffset=offset,
            wireKuid=wire, approvedKuid=wire, kind=cfg["config"]["kind"], scriptClass=cfg["config"].get("class"),
            role=cfg["navigationRole"], name=record["name"], handle=handle, distanceBits=distance_bits,
            forward=forward, sourcePoseWords=record["sourcePoseWords"], worldPosition=record["position"],
            rawCoordinateOffset=coordinate_offset, primaryWindowWords=native.get("legacyRangeWords"),
            subclassHex=subclass.hex(), subclassSha256=sha256(subclass).hexdigest(),
            specSearchLimitMask=cfg["initializedSearchLimitMask"]))
    roles = Counter(row["role"] for row in instances)
    if roles != POPULATION or len(assets) != 11:
        raise ValueError("Original older Highland Trackside class population differs")
    ledger = {name: digest(source / name) for name in LEDGER}
    colocated = [dict(wireKuid=wire, handle=handle, distanceBits=distance, actors=owners)
                 for (wire, handle, distance), owners in sorted(same_coordinate.items()) if len(owners) > 1]
    route = dict(routeKuid=KUID, originalObsSha256=OBS_SHA, originalTrackSha256=TRACK_SHA,
                 attachmentSha256=ledger[LEDGER[0]], ledger=ledger, records=len(instances),
                 concreteRecords=len(instances), searchLimitedRecords=sum(bool(x["specSearchLimitMask"]) for x in instances),
                 roles=roles, colocatedCoordinates=colocated, instances=instances)
    return dict(schema="original-track-direction-assets/1", nativeContract=verify_native(elf),
                maps={MAP: route}, assets=assets, sourceProofs=dict(classicArchives=archives))


def stage(preview, classic, elf, output):
    if output.exists():
        raise FileExistsError("Choose a fresh private navigation fixture")
    prior = read(preview / "receipt.json")
    if prior["mapKuid"] != KUID or prior["privateOnly"] is not True:
        raise ValueError("Expected an exact older Highland private scene")
    assets = preview / "TrainzResources"
    doc = prepare(assets / "maps" / MAP, classic, elf)
    route = doc["maps"][MAP]
    with TemporaryDirectory(dir=output.parent, prefix=".older-highland-navigation-") as scratch:
        result = Path(scratch) / "preview"
        target = result / "TrainzResources"
        files = dict(prior["members"])
        if FILE in files:
            raise ValueError("Input scene already has a navigation policy")
        for name, expected in files.items():
            link(assets / name, target / name, expected)
        compact(target / FILE, doc)
        policy_sha = digest(target / FILE)
        files[FILE] = policy_sha
        proof = dict(file=FILE, sha256=policy_sha, records=route["records"], roles=POPULATION,
                     forwardRecords=sum(x["forward"] for x in route["instances"]),
                     searchLimitedRecords=route["searchLimitedRecords"],
                     colocatedCoordinates=route["colocatedCoordinates"],
                     inputReceiptSha256=digest(preview / "receipt.json"))
        write(result / "receipt.json", {**prior, "members": files, "navigationSource": proof})
        result.rename(output)
    print(f"Staged {route['records']} original Trackside directions, policy {policy_sha}.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("preview", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--classic", type=Path, default=CLASSIC)
    parser.add_argument("--elf", type=Path, default=ELF)
    args = parser.parse_args()
    stage(args.preview.absolute(), args.classic.absolute(), args.elf.absolute(), args.output.absolute())
