"""Add the exact Northbay first-save editor descriptor to a private route fixture."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import struct

from import_local_kuid98 import config_key, label, parse_chump, read_config
from prepare_fresh_session_bundles98 import route_words
from prepare_northbay_first_save98 import CONFIG_SHA, DAT_SHA, PROFILE, ROUTE
from stage_northbay_route_editor98 import BUNDLE as ROUTE_ONLY, DESCRIPTOR as ROUTE_DESCRIPTOR, EDITOR, ROUTE_MEMBERS


HERE = Path(__file__).resolve().parent
RUNTIME = "partitioned-profile:ddb4174be105995b502b6ce08adcc01ee146f88a300e9230078e7307b2881f12"
DESCRIPTOR = EDITOR / "first-save.json"
BUNDLE = EDITOR / "bundles/first-save-962128-100007"
LEDGER = EDITOR / "evidence/first-save-state-r5.json"
LEDGER_SHA = "3e50703c0d44c9b43b5fdc3709ac30e08c35b533aefcd004139d924e595935e1"


def require(ok, message):
    if not ok:
        raise ValueError(message)


def digest(data):
    return sha256(data).hexdigest()


def checked(path, sha):
    data = path.read_bytes()
    require(digest(data) == sha, f"Editor input changed: {path}")
    return data


def editor_config(source):
    def field(key, kind, payload):
        name = key.encode("utf-8") + b"\0"
        row = bytes([len(name)]) + name + bytes([kind]) + payload
        return struct.pack("<I", len(row)) + row

    def kuid(value):
        author, key = route_words(label(config_key(value)))
        return struct.pack("<II", author, key)

    def string(name):
        return field(name, 3, source[name].encode("utf-8") + b"\0")

    table = b"".join(field(number, 13, kuid(key)) for number, key in source["kuid-table"].items())
    fields = (field("kuid", 13, kuid(source["kuid"])) + field("map-kuid", 13, kuid(source["map-kuid"])) +
              string("kind") + string("username") + string("description") + field("kuid-table", 0, table))
    return b"ACS$" + struct.pack("<III", 1, 0, len(fields)) + fields


def stage(assets, snapshot):
    require(assets.name == "TrainzResources", "Supply a private Northbay fixture's TrainzResources")
    require(not any((assets / new).exists() for new in (DESCRIPTOR, BUNDLE, LEDGER)), "Preserve existing editor inputs")
    base = json.loads((assets / ROUTE_DESCRIPTOR).read_bytes())
    require(base["mapId"] == "northbay-county-ts10" and base["routeOnly98"] is True and
            base["profiles"][0]["bundle"] == ROUTE_ONLY.as_posix(), "Exact route editor descriptor is required")
    base_pins = {Path(row["path"]): row["sha256"] for row in base["files"]}
    ledger_data = checked(HERE / "northbay-first-save-state-r5.json", LEDGER_SHA)
    ledger = json.loads(ledger_data)
    source = read_config("config.txt", checked(snapshot / "config.txt", CONFIG_SHA))
    require(label(config_key(source["kuid"])) == PROFILE and label(config_key(source["map-kuid"])) == ROUTE and
            ledger["profileKuid"] == PROFILE and ledger["trackEdits"] == 0 and
            ledger["profileDat"]["blocks"][2]["bytes"] == 0, "First-save working-bank inputs differ")
    config = editor_config(source)
    decoded = parse_chump(config)
    def keys(table):
        return {index: label(config_key(key)) for index, key in table.items()}

    require((decoded["kind"], decoded["username"], decoded["description"], label(config_key(decoded["kuid"])),
             label(config_key(decoded["map-kuid"])), keys(decoded["kuid-table"])) ==
            ("profile", source["username"], source["description"], PROFILE, ROUTE, keys(source["kuid-table"])),
            "Working profile did not round trip")
    members = {LEDGER: ledger_data, BUNDLE / "session/config.chump": config,
               BUNDLE / "session/profile.dat": checked(snapshot / "profile.dat", DAT_SHA),
               BUNDLE / "session/profile.lyr": checked(snapshot / "profile.lyr", ledger["sourceMembers"]["profile.lyr"]["sha256"])}
    for name in (*ROUTE_MEMBERS, "session/profile.obs", "session/profile.trk"):
        original = ROUTE_ONLY / name
        members[BUNDLE / name] = checked(assets / original, base_pins[original])
    pins = dict(base_pins)
    for name, data in members.items():
        path = assets / name
        path.parent.mkdir(parents=True, exist_ok=True)
        with path.open("xb") as stream:
            stream.write(data)
        pins[name] = digest(data)
    descriptor = {key: value for key, value in base.items()
                  if key not in ("routeOnly98", "routeOnlyEvidence98", "routeOnlyPoints98", "files", "profiles")}
    descriptor["profiles"] = [dict(bundle=BUNDLE.as_posix(), sourceIdentity=PROFILE,
                                   profileSha256=DAT_SHA, runtimeSessionId=RUNTIME)]
    descriptor["northbayFirstSaveState98"] = LEDGER.as_posix()
    descriptor["files"] = [dict(path=path.as_posix(), sha256=sha) for path, sha in sorted(pins.items())]
    for path, sha in pins.items():
        checked(assets / path, sha)
    with (assets / DESCRIPTOR).open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(descriptor, stream, indent=2)
        stream.write("\n")
    return dict(descriptor=DESCRIPTOR.as_posix(), pins=len(pins), ledger=LEDGER_SHA, dat=DAT_SHA)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("assets", type=Path)
    parser.add_argument("snapshot", type=Path)
    args = parser.parse_args()
    print(stage(args.assets, args.snapshot))
