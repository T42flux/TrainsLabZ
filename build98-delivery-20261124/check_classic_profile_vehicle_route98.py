"""Exercise empty and freshly authored Classic profile populations and companion refusals."""

import argparse
import json
from pathlib import Path
import shutil
import struct
from types import SimpleNamespace
from zipfile import ZipFile

from check_classic_route_pair98 import SECOND, write
from pack_prepared_traincar98 import describe_vehicle, write_package
from prepare_authored_miniature_session98 import native_config
from prepare_classic_route_pair98 import prepare
from prepare_fresh_session_bundles98 import route_words
from stage_prepared_classic_playtest98 import sha
from native_session import decode_session, profile_packets, records


PROFILE = "973022:403289:3"
TITLE = "Mill Cut Wagon Reposition"
WAGON = "8123456:196461:2"


def author_profile(original, stock_frame, destination, wanted):
    """Author two trains on separate rail handles using the independent native frame grammar."""
    shutil.copytree(original, destination)
    raw = (original / "profile.dat").read_bytes()
    packets = list(profile_packets(raw, 6))
    old = stock_frame.read_bytes()
    start, end = list(profile_packets(old, 3))[2]
    _, train, finish = next(records(old, start, end))
    seed = decode_session(stock_frame)["trains"][0]["vehicles"][0]
    vehicle = train + 28
    body = vehicle + 17
    vehicle_end = body + struct.unpack_from("<I", old, vehicle + 13)[0]
    trailer = old[vehicle_end:finish]
    assert old[body + 12] == 0 and len(trailer) >= 129
    assert struct.unpack_from("<II", trailer, 112) == (0xfeedceeb, 0xdecafbad)
    name = seed["nameOffset"]
    cursor = seed["sourceOffset"]
    author, content = route_words(wanted)
    bank = bytearray(old[start:start + 8])
    placements = (
        (340, 82, 0, 217.25, 137.25, True, "Mill East Local"),
        (341, 112, 1, 410.0, 205.0, False, "Depot West Transfer"),
    )
    for identity, handle, sector, x, distance, forward, title in placements:
        label = title.encode("utf-8") + b"\0"
        actor = bytearray(old[body:name])
        struct.pack_into("<hh3f", actor, 14, sector, 0, x, 420.0, .35)
        struct.pack_into("<I", actor, len(actor) - 4, len(label))
        coordinate = bytearray(old[cursor:vehicle_end])
        struct.pack_into("<IIfI", coordinate, 0, 0, handle, distance, int(forward))
        member = actor + label + old[name + len(seed["name"].encode("utf-8")) + 1:cursor] + coordinate
        prefix = struct.pack("<IIBII", content, author, int(not forward), 0, len(member))
        train_body = old[train:vehicle] + prefix + member + trailer
        bank.extend(struct.pack("<I4sIII", identity, b"tCrt", 0, 0, len(train_body)) + train_body)
    bank.extend(old[finish:end])
    updated = [raw[first:last] for first, last in packets]
    updated[2] = bank
    dat = struct.pack("<I", 3) + b"".join(struct.pack("<I", len(packet)) + packet for packet in updated) + raw[packets[-1][1]:]
    converted_start, converted_end = list(profile_packets(dat, 3))[2]
    converted = list(records(dat, converted_start, converted_end))
    assert len(converted) == len(placements)
    for _, train_start, train_end in converted:
        serialized_vehicle = train_start + 28
        serialized_end = serialized_vehicle + 17 + struct.unpack_from("<I", dat, serialized_vehicle + 13)[0]
        assert dat[serialized_end:train_end] == trailer
    (destination / "profile.dat").write_bytes(dat)
    (destination / "config.chump").write_bytes(native_config(
        "profile", PROFILE, TITLE, "Two independently positioned wagon trains.", SECOND["route"], (wanted,)))
    decoded = decode_session(destination / "profile.dat", include_evidence=True)
    cars = [car for train in decoded["trains"] for car in train["vehicles"]]
    assert len(cars) == 2 and all(":".join(map(str, car["kuid"])) == wanted for car in cars)
    assert [(row["handle"], row["distance"], row["forward"]) for row in cars] == [
        (handle, distance, forward) for _, handle, _, _, distance, forward, _ in placements]
    return placements


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("assets", "prior", "vehicle", "authored_frame", "output"):
        parser.add_argument(name, type=Path)
    options = parser.parse_args()
    out = options.output.resolve()
    out.mkdir()
    package = out / "wagon.tlkuid"
    description, members = describe_vehicle(options.vehicle)
    write_package(package, description, members)
    digest = sha(package)
    duplicate = out / "wagon-duplicate.tlkuid"
    write_package(duplicate, description, members)
    assert sha(duplicate) == digest
    with ZipFile(package) as archive:
        assert all(entry.date_time == (1980, 1, 1, 0, 0, 0) for entry in archive.infolist())
    prior = options.prior.resolve()
    baseline = prior / "second-profile"
    profile = out / "new-profile"
    wrong = out / "new-profile-wrong-revision"
    placements = author_profile(baseline, options.authored_frame, profile, WAGON)
    author_profile(baseline, options.authored_frame, wrong, WAGON[:-1] + "3")
    original = {file: sha(file) for folder in (prior / "second-map", baseline, profile)
                for file in folder.iterdir() if file.is_file()}
    inputs = dict(assets=options.assets.resolve(), map_id=SECOND["map"], map_source=prior / "second-map",
                  environment=prior / "second-environment.json", track_materials=prior / "track-materials.json",
                  paint_source=[prior / "second-paint"], config_source=[])

    def build(name, profile_source, packages):
        return prepare(SimpleNamespace(**inputs, profile_source=profile_source, vehicle_package=packages, output=out / name))

    empty = build("empty", baseline, [])
    assert empty["datSha256"] == sha(baseline / "profile.dat")
    assert "kuidPackages" not in json.loads((out / "empty/plan.json").read_bytes())
    populated = build("populated", profile, [package, duplicate])
    assert populated["datSha256"] == sha(profile / "profile.dat") and populated["profileKuid"] == PROFILE
    base = out / "populated"
    plan = json.loads((base / "plan.json").read_bytes())
    relative, = plan["kuidPackages"]
    assert plan["kuidPackages"][relative] == digest == sha(base / relative)
    scene = base / "scene"
    receipt = json.loads((scene / "scene.json").read_bytes())
    member = f'maps/{SECOND["map"]}/companion-packages/{digest}.tlkuid'
    assert sha(scene / member) == receipt["files"][member] == digest
    data = scene / "maps" / SECOND["map"] / "authored"
    placement = json.loads((data / "placement.json").read_bytes())
    sidecar = json.loads((data / "vehicle-inputs.json").read_bytes())["payload"]
    assert len(placement["trains"]) == len(sidecar["trains"]) == len(sidecar["vehicles"]) == 2
    assert [train["vehicles"][0]["name"] for train in placement["trains"]] == [row[-1] for row in placements]
    assert sidecar["profileSha256"] == populated["datSha256"] and sidecar["sessionSha256"] == sha(data / "placement.json")
    assert sidecar["meshes"] and all({"a.limfront", "a.limback", "a.bog0", "a.bog1"} <= proof["attachmentBits"].keys()
                                    for proof in sidecar["meshes"].values())
    refusals = {}
    for name, source, providers, key in (
        ("missing", profile, [], WAGON), ("wrong-revision", wrong, [package], WAGON[:-1] + "3"),
    ):
        try:
            build(name, source, providers)
        except ValueError as error:
            assert "missing exact prepared profile traincar KUIDs" in str(error) and key in str(error)
            assert not (out / name).exists()
            refusals[name] = str(error)
        else:
            raise AssertionError(name + " published a route")
    tampered = out / "tampered.tlkuid"
    with ZipFile(package) as good, ZipFile(tampered, "x") as bad:
        for name in good.namelist():
            data = good.read(name)
            if name.endswith("/original/body/config.chump"):
                data = data[:-1] + bytes([data[-1] ^ 1])
            bad.writestr(name, data)
    try:
        build("bad-contact-member", profile, [tampered])
    except ValueError as error:
        assert "Prepared vehicle member differs from its digest" in str(error)
        assert not (out / "bad-contact-member").exists()
        refusals["changed-member"] = str(error)
    else:
        raise AssertionError("A package with changed source contact data published a route")
    assert all(sha(path) == expected for path, expected in original.items()) and sha(package) == digest
    write(out / "result.json", dict(passed=True, empty=empty, populated=populated, companionSha256=digest,
                                    deterministicCompanion=True, duplicateCompanionDeduped=True,
                                    trains=2, vehicles=2, contacts=sorted(sidecar["meshes"]), refusals=refusals))


if __name__ == "__main__":
    main()
