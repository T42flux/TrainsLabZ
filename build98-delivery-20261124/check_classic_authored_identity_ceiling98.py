"""Check the native source high-water mark and prepare an authored Driver fixture."""

import argparse
import json
from pathlib import Path
import shutil
import struct
from types import SimpleNamespace

from check_classic_profile_rule_binding98 import with_clock
from check_classic_route_pair98 import SECOND, author_second, paint_folder
from native_session import profile_packets
from normalize_local_route_obs98 import HEADER9, TRAILER9
from normalize_local_route_track98 import normalize_track, validate_trk
from prepare_classic_route_pair98 import prepare, profile_inputs, read, source_identity_ceiling, write_json


RULE_RECORD = 47057


def check_domains(frames, route_obs, profile_dat, profile, semantics):
    managers = [struct.unpack_from("<I", profile_dat, train["sourceTrainOffset"] - 4)[0]
                for train in profile["trains"]]
    assert managers == [340, 341]
    assert source_identity_ceiling(frames, route_obs, profile_dat, profile, semantics) == 341

    # Exercise the OBS9 header's identity independently of an actor's resource words.
    actor = struct.pack("<I4sIII", 1927, b"JBOm", 88901, 331, 1) + b"\0"
    assert source_identity_ceiling(frames, HEADER9 + actor + TRAILER9, profile_dat, profile, semantics) == 1927
    exhausted = struct.pack("<I", 0xfffffffe) + actor[4:]
    try:
        source_identity_ceiling(frames, HEADER9 + exhausted + TRAILER9, profile_dat, profile, semantics)
    except ValueError as error:
        assert "no room for runtime allocation" in str(error)
    else:
        raise AssertionError("An exhausted object identity bank was accepted")
    return managers


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("stock", "vehicle_fixture", "output"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    out = args.output.resolve()
    out.mkdir()
    route, profile, paint = (out / name for name in ("route", "profile", "paint"))
    environment, materials = out / "environment.json", out / "track-materials.json"
    author_second(route, out / "empty-profile", environment)
    paint_folder(paint, SECOND)
    write_json(materials, read(args.stock / "maps/usa-city-and-country/manifest.json")["trackMaterials"])
    shutil.copytree(args.vehicle_fixture / "new-profile", profile)
    bank = profile / "profile.dat"
    raw = bank.read_bytes()
    route_obs = (route / "mapfile.obs").read_bytes()
    _, frames = validate_trk(normalize_track((route / "mapfile.trk").read_bytes())[0])
    unmodified, unmodified_semantics = profile_inputs(profile)
    managers = check_domains(frames, route_obs, raw, unmodified, unmodified_semantics)

    high = bytearray(with_clock(raw, "-3:10113:0"))
    (start, _), = profile_packets(high, 1)
    assert high[start + 12:start + 16] == b"RVHB"
    struct.pack_into("<I", high, start + 8, RULE_RECORD)
    bank.write_bytes(high)
    authored, semantics = profile_inputs(profile)
    rule, = semantics["rules"]
    assert rule["recordId"] == RULE_RECORD and rule["serializedId"] == 47 and rule["nativeManagerIndex"] == 0
    assert source_identity_ceiling(frames, route_obs, high, authored, semantics) == RULE_RECORD
    prepared = out / "converted"
    proof = prepare(SimpleNamespace(output=prepared, map_source=route, profile_source=profile, environment=environment,
                  map_id=SECOND["map"], assets=args.stock, track_materials=materials, paint_source=[paint], config_source=[],
                  vehicle_package=[args.vehicle_fixture / "wagon.tlkuid"]))
    target = prepared / "scene" / "maps" / SECOND["map"]
    original = target / "surveyor" / "bundles" / proof["session"] / "session" / "profile.dat"
    assert original.read_bytes() == high
    placements, = read(target / "authored" / "placements.json")["profiles"]
    assert placements["identityCeiling"] == RULE_RECORD
    report = dict(scene=proof["sceneSha256"], profileDat=proof["datSha256"], hour=5, minute=37,
                  authoredCeiling=RULE_RECORD, firstFree=RULE_RECORD + 1, profileRuleSerializedId=47, profileRuleManagerIndex=0,
                  authoredManagers=managers, railOnlyCeiling=max(frame[2] for frame in frames), trainCount=2)
    write_json(out / "identity-proof.json", report)
    print(json.dumps(report))


if __name__ == "__main__":
    main()
