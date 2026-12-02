"""Author exact powered and passive Classic vehicles with two independently authored static bogeys."""

import argparse
from hashlib import sha256
import json
from pathlib import Path

from check_basic_diesel_import98 import ENGINE as ENGINE_TEMPLATE, authored_engine, real, sections
from check_classic_initial_product_queue98 import write_asset
from check_classic_vehicle_source_cli98 import write_stored_cdp
from check_local_passive_track_objects98 import chunk
from import_local_kuid98 import label, package_sources, source_folder
from make_classic_passive_vehicle_intake_fixture98 import mesh_material
from make_local_kuid_fixture98 import USER, png
from probe_classic_direct_product_queue98 import integer, ku


DIESEL, WAGON, ENGINE, FRONT, REAR = ((USER, content, 2) for content in range(196475, 196480))
BODY_POINTS = {"a.bog0": (0., -3.125, .5), "a.bog1": (0., 2.75, .625),
               "a.limfront": (0., -5.25, .75), "a.limback": (0., 4.75, .75)}
GROUND = ({"a.ground0": (0., -.875, 0.), "a.ground1": (0., .625, 0.)},
          {"a.ground0": (0., -.5625, 0.), "a.ground1": (0., .9375, 0.)})


def generate(output, assets):
    output.mkdir()
    cases = (("plain-static", (WAGON,), False, 9),
             ("tagged-static", (WAGON,), True, 9),
             ("powered", (DIESEL,), False, 9),
             ("shared-providers", (WAGON, DIESEL), True, 9),
             ("missing-notch", (WAGON, DIESEL), False, 8),
             ("bad-engine-flag", (DIESEL,), False, 9),
             ("unsupported-animation", (WAGON,), False, 9))
    facts = {}
    for name, owners, tagged, notches in cases:
        case = output / name
        source = case / "owners"
        engine = source / source_folder(ENGINE)
        authored_engine(engine, notches=notches)
        cfg = engine / "config.chump"
        raw = cfg.read_bytes()
        assert raw.count(ku(ENGINE_TEMPLATE)) == 1
        cfg.write_bytes(raw.replace(ku(ENGINE_TEMPLATE), ku(ENGINE)))
        for i, owner in enumerate((FRONT, REAR)):
            metadata = integer("direct-drive", 1) + real("animdist", 3.375) if tagged and i else b""
            bogey = write_asset(source, owner, "bogey", "Authored front truck" if not i else "Authored rear truck",
                                (1.0 - .125 * i, 1.125 + .125 * i, .375), GROUND[i], metadata)
            mesh_material(bogey / "local.im")
            png(bogey / "local.png", 32, 32, ((25, 171, 179), (23, 116, 132)) if not i else ((169, 64, 33), (130, 45, 29)))
            if name == "unsupported-animation" and i:
                (bogey / "anim.kin").write_bytes(b"Unadmitted authored test animation member.\n")
        mounts = sections({"0": chunk("bogey", 13, ku(FRONT)), "1": chunk("bogey", 13, ku(REAR))})
        for owner in owners:
            powered = owner == DIESEL
            flags = integer("engine", 2 if name == "bad-engine-flag" else int(powered))
            if powered and tagged:
                flags += integer("real-engine", 1)
            fields = flags + integer("mass", 48000 if powered else 23680)
            fields += chunk("enginespec", 13, ku(ENGINE)) + chunk("bogeys", 0, mounts)
            car = write_asset(source, owner, "traincar", "Fixture copper yard diesel" if powered else "Fixture distinct-bogey wagon",
                              (1.25, 4.375, 1.875), BODY_POINTS, fields)
            mesh_material(car / "local.im", .9375)
            png(car / "local.png", 32, 32, ((217, 132, 35), (235, 162, 76)) if powered else ((140, 166, 191), (98, 121, 162)))
        archive = case / "owners.cdp2"
        write_stored_cdp(source, archive)
        facts[name] = {"archiveSha256": sha256(archive.read_bytes()).hexdigest(),
                       "owners": {label(key): {"powered": key == DIESEL, "mass": 48000 if key == DIESEL else 23680}
                                  for key in owners},
                       "tagged": tagged}
        if name in ("plain-static", "tagged-static", "powered", "shared-providers"):
            oracle = case / "host"
            package_sources([source], assets, oracle, directory=True)
            facts[name]["host"] = oracle.relative_to(output).as_posix()

    (output / "fixture.json").write_text(json.dumps({
        "engine": label(ENGINE), "bogeys": [label(FRONT), label(REAR)], "cases": facts,
        "engineFields": {"MaxSpeedMps": 20, "RawMaxAccelLbf": 12000, "RawMaxDecelLbf": 24000,
                         "FuelMassKg": 1600, "MotorResistance": 2, "MaximumVoltage": 480,
                         "ThrottleNotches": 8, "AxleCount": 4, "Notch8Midpoint": 48, "DynamicBrakeMidpoint": 35},
    }, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("assets", type=Path)
    args = parser.parse_args()
    generate(args.output, args.assets)
