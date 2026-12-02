"""Stage the original Classic restriction bank for older Highland."""

import argparse
from collections import Counter
import gzip
from hashlib import sha256
import json
import math
from pathlib import Path
import struct
from tempfile import TemporaryDirectory

from import_local_kuid98 import JaArchive, chunks, folder_key, label, make_source, read_config, scalar
from prepare_legacy_highland_ground_r62298 import KUID, MAP, TRACK_SHA
from prepare_older_highland_scenery_r62498 import OBS_SHA, actor_rows, compact
from stage_highland_scene_preparation98 import digest, link, read, write
from normalize_local_route_track98 import validate_trk


CLASSIC = Path(__file__).resolve().parents[1] / "TrainsLabZ/research/harness/v65/proof/archives-20261005T145124.138766Z"


def source_configs(classic, wanted, read_extra=None):
    configs = {}
    archives = {}
    for name in ("Base.ja", "mobile-1.ja"):
        path = classic / name
        archives[name] = digest(path)
        with JaArchive(path) as archive:
            for row in archive.idx:
                parts = row["name"].replace("\\", "/").split("/")
                if len(parts) < 2 or parts[-1].casefold() != "config.chump":
                    continue
                key = folder_key(parts[-2])
                if key not in wanted:
                    continue
                if key in configs:
                    raise ValueError(f"Ambiguous Classic config {label(key)}")
                raw, complete, _ = archive.get_data(row)
                if not complete or archive.check(row, raw) is not True:
                    raise ValueError(f"Original config failed full CRC read: {row['name']}")
                cfg = read_config("config.chump", raw)
                model = make_source(row["name"], key, cfg, None)
                tag = scalar(cfg, "kind")
                limits = [(kind, body) for member, kind, body, _ in chunks(raw[16:]) if member == "speedlimit"]
                if tag == "mospeedboard":
                    if len(limits) != 1 or limits[0][0] != 2 or len(limits[0][1]) != 4:
                        raise ValueError(f"Original speedboard has no exact binary32 limit: {label(key)}")
                    word, = struct.unpack("<I", limits[0][1])
                    speed, = struct.unpack("<f", limits[0][1])
                    if not math.isfinite(speed) or speed <= 0:
                        raise ValueError(f"Original restriction outside the numeric contract: {label(key)}")
                    role = "speedboard"
                else:
                    if tag != "scenery" or limits:
                        raise ValueError(f"Unreviewed non-restriction object kind: {label(key)}")
                    word, speed = None, None
                    role = "trackmark" if scalar(cfg, "trackmark") == 1 else "trackside"
                    if key == (-1, 6132, 127):
                        role = "trigger"
                configs[key] = dict(archive=name, path=row["name"], configSha256=sha256(raw).hexdigest(),
                                    username=model.name, configKind=tag, role=role,
                                    speedMps=speed, speedWord=word)
                if read_extra is not None:
                    configs[key].update(read_extra(cfg))
    if configs.keys() != wanted:
        raise ValueError("No exact Classic config for " + ", ".join(map(label, sorted(wanted - configs.keys()))))
    return configs, archives


def stock_comparison(stock, configs):
    stock_map = stock / "maps/usa-city-and-country/speedboards.json"
    supplement = stock / "catalog/track-speedboards98/entries.json.gz"
    rows = read(stock_map)["objects"]
    rows += [item["speedboard"] for item in json.loads(gzip.decompress(supplement.read_bytes()))["entries"]
             if item.get("speedboard")]
    keys = {f"{user}:{content}": row for (user, content, _), row in configs.items() if row["speedWord"] is not None}
    matches = set()
    for item in rows:
        name = item["asset"]["kuid"]
        if name not in keys:
            continue
        word, = struct.unpack("<I", struct.pack("<f", item["speedMps"]))
        if word != keys[name]["speedWord"]:
            raise ValueError(f"Installed restriction for {name} differs from the original Classic bytes")
        matches.add(name)
    if matches != keys.keys():
        raise ValueError("Installed restriction peers do not cover all original speed configurations")
    return {"members": {file.relative_to(stock).as_posix(): digest(file) for file in (stock_map, supplement)},
            "speedLimitWordsCompared": len(matches)}


def prepare(source, classic, stock):
    obs = source / "native-source/route/mapfile.obs"
    track = source / "authored_route.trk"
    attachments = source / "source_attachments.json"
    if digest(obs) != OBS_SHA or digest(track) != TRACK_SHA:
        raise ValueError("Expected the exact older Highland OBS9 and TRK")
    records = {row["recordOffset"]: row for row in actor_rows(obs.read_bytes()) if row["tag"] == "2Ost"}
    placed = {row["recordOffset"]: row for row in read(attachments)["instances"] if row["tag"] == "2Ost"}
    if len(records) != 108 or records.keys() != placed.keys():
        raise ValueError("Original trackside object census changed")
    wanted = {tuple(map(int, row["kuid"].split(":"))) for row in records.values()}
    configs, archives = source_configs(classic, wanted)
    stock_check = stock_comparison(stock, configs)
    _, frames = validate_trk(track.read_bytes())
    links = {handle for tag, _, handle in frames if tag in ("tSkt", "rBkt")}
    objects, coordinates = [], []
    for offset, record in records.items():
        mount = placed[offset]
        native = record["coordinate"]
        handle, distance, forward = (native[field] for field in ("handle", "distance", "forward"))
        wire = record["kuid"]
        if mount["sourceKuid"] != wire or handle not in links or any(
                mount[field] != native[field] for field in ("handle", "distance", "forward", "sourceOffset")):
            raise ValueError(f"Trackside record differs from its exact OBS9 tuple: {record['recordId']}")
        source_key = tuple(map(int, wire.split(":")))
        cfg = configs[source_key]
        speed = cfg["speedMps"]
        identity = f"speedboard:{offset}"
        objects.append(dict(id=identity, kind=cfg["role"], asset=dict(kuid=mount["kuid"], username=cfg["username"]),
                            recordOffset=offset, host=handle, position=record["position"],
                            rotation=struct.unpack("<f", struct.pack("<I", record["sourcePoseWords"][4]))[0],
                            speedLimitKmh=None if speed is None else 3.6 * speed, speedMps=speed))
        distance_word, = struct.unpack("<I", struct.pack("<f", distance))
        coordinates.append(dict(id=identity, actor=record["recordId"], recordOffset=offset, sourceKuid=wire,
                                rawCoordinateOffset=native["sourceOffset"], handle=handle,
                                distanceWord=distance_word, forward=forward, speedWord=cfg["speedWord"]))
    counts = Counter(item["kind"] for item in objects)
    if counts != {"speedboard": 86, "trackmark": 2, "trigger": 18, "trackside": 2}:
        raise ValueError("Expected the verified source restriction and no-limit classes")
    data = dict(schema="authored-speedboards/1", routeKuid=KUID,
                source=dict(attachments=digest(attachments), originalObsSha256=OBS_SHA, originalTrackSha256=TRACK_SHA),
                objects=objects)
    authority = dict(classCounts=counts, archives=archives, configs={label(key): row for key, row in configs.items()},
                     compiledStockInputs=stock_check, originalCoordinates=coordinates)
    return data, authority


def stage(preview, classic, output):
    if output.exists():
        raise FileExistsError("Choose a fresh private restriction fixture")
    prior = read(preview / "receipt.json")
    if prior["mapKuid"] != KUID or prior["privateOnly"] is not True:
        raise ValueError("Expected the exact older Highland private point fixture")
    assets = preview / "TrainzResources"
    relative = Path("maps") / MAP
    stock = Path(read(assets / "manifest.json")["catalog"]).resolve().parent.parent
    payload, authority = prepare(assets / relative, classic, stock)
    with TemporaryDirectory(dir=output.parent, prefix=".older-highland-restrictions-") as scratch:
        result = Path(scratch) / "preview"
        target = result / "TrainzResources"
        files = dict(prior["members"])
        for name, expected in files.items():
            link(assets / name, target / name, expected)
        name = (relative / "speedboards.json").as_posix()
        compact(target / name, payload)
        files[name] = digest(target / name)
        write(result / "speedboard-source-proof.json", authority)
        write(result / "receipt.json", {**prior, "members": files, "speedboardSource": authority["classCounts"]})
        result.rename(output)
    print("Staged 86 original restrictions and retained all 22 non-restriction trackside records.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("preview", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--classic", type=Path, default=CLASSIC)
    options = parser.parse_args()
    stage(options.preview.absolute(), options.classic.absolute(), options.output.absolute())
