"""Author a standalone Classic wagon and seal its independent Python-host outputs."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import shutil
import struct

from check_basic_diesel_import98 import real, sections
from check_classic_initial_product_queue98 import text, write_asset
from check_classic_vehicle_source_cli98 import write_stored_cdp
from check_local_passive_track_objects98 import chunk
from import_local_kuid98 import label, package_sources, source_folder
from make_local_kuid_fixture98 import USER, png
from probe_classic_direct_product_queue98 import integer, ku, soup


HERE = Path(__file__).resolve().parent
CAR, BOGEY, ENGINE = [(USER, content, 2) for content in (196461, 196462, 196463)]
DECOY_BOGEY = (*BOGEY[:2], 1)
VIOLET = (USER, 193002, 2)
TITLE = "Fixture Ochre Survey Wagon"
MASS = 23680
BODY_POINTS = {
    "a.bog0": (0, -2.875, .375), "a.bog1": (0, 3.125, .4375),
    "a.limfront": (0, -4.875, .75), "a.limback": (0, 4.5, .75),
}
BOGEY_POINTS = {"a.ground0": (0, -.75, 0), "a.ground1": (0, .625, 0)}
ENGINE_MOTOR = {"maxspeed": 22., "max-accel": 12500., "max-decel": 23000., "axle-count": 4.,
                "moving-friction-coefficient": .0390625, "air-drag-coefficient": .001953125}


def digest(data):
    return sha256(data).hexdigest()


def members(root):
    return {p.relative_to(root).as_posix(): digest(p.read_bytes())
            for p in sorted(root.rglob("*")) if p.is_file()}


def mesh_material(path, height=0.):
    mesh = bytearray(path.read_bytes())
    assert mesh[28:32] == b"MATL"
    material = 36
    name_size, = struct.unpack_from("<I", mesh, material + 4)
    bindings = material + 8 + name_size + struct.calcsize("<IIf13f")
    count, role = struct.unpack_from("<II", mesh, bindings)
    assert (count, role) == (1, 0)
    struct.pack_into("<I", mesh, bindings + 4, 1)
    geometry = 36 + struct.unpack_from("<I", mesh, 32)[0]
    assert mesh[geometry:geometry + 4] == b"GEOM"
    begin = geometry + 8
    version, _, _, vertex_count, _, _, _ = struct.unpack_from("<IIfIIII", mesh, begin)
    assert version == 101 and vertex_count == 20
    for index in range(vertex_count):
        elevation = begin + 28 + index * 20 + 8
        z, = struct.unpack_from("<f", mesh, elevation)
        struct.pack_into("<f", mesh, elevation, z + height)
    path.write_bytes(mesh)


def carriage(root):
    bogey = chunk("bogey", 13, ku(BOGEY))
    mounts = sections({"0": bogey, "1": bogey + integer("reversed", 0)})
    dependencies = chunk("enginespec", 13, ku(ENGINE)) + chunk("truck", 13, ku(BOGEY))
    fields = integer("engine", 0) + integer("mass", MASS) + chunk("enginespec", 13, ku(ENGINE))
    fields += chunk("bogeys", 0, mounts) + chunk("kuid-table", 0, dependencies)
    car = write_asset(root, CAR, "traincar", TITLE, (1.22, 4.375, 1.75), BODY_POINTS, fields)
    mesh_material(car / "local.im", .9375)
    png(car / "local.png", 32, 32, ((245, 128, 26), (251, 221, 42)))
    truck = write_asset(root, BOGEY, "bogey", "Fixture Turquoise Double Axle Truck", (.925, 1.0625, .375),
                        BOGEY_POINTS, b"")
    mesh_material(truck / "local.im")
    png(truck / "local.png", 32, 32, ((12, 203, 176), (22, 158, 205)))
    engine = root / source_folder(ENGINE)
    engine.mkdir(parents=True)
    engine_config = chunk("kuid", 13, ku(ENGINE)) + text("kind", "engine")
    engine_config += text("username", "Fixture Passive Survey Wagon Enginespec") + real("trainz-build", 3.5)
    engine_config += sections({"motor": b"".join(real(name, value) for name, value in ENGINE_MOTOR.items())})
    (engine / "config.chump").write_bytes(soup(engine_config))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("assets", type=Path)
    args = parser.parse_args()
    root = args.out.resolve()
    root.mkdir()
    source = root / "wagon-owners"
    carriage(source)
    raw = root / "wagon.cdp2"
    write_stored_cdp(source, raw)

    negative = root / "missing-engine"
    for owner in (CAR, BOGEY):
        shutil.copytree(source / source_folder(owner), negative / source_folder(owner))
    shutil.copytree(HERE / "raw-static-scenery-fixture98-r2/scenery-cdp2-owners" / source_folder(VIOLET),
                    negative / source_folder(VIOLET))
    write_stored_cdp(negative, root / "missing-engine.cdp2")

    wrong_revision = root / "older-bogey"
    for owner in (CAR, ENGINE):
        shutil.copytree(source / source_folder(owner), wrong_revision / source_folder(owner))
    truck = wrong_revision / source_folder(DECOY_BOGEY)
    shutil.copytree(source / source_folder(BOGEY), truck)
    config = truck / "config.chump"
    original = config.read_bytes()
    assert original.count(ku(BOGEY)) == 1
    config.write_bytes(original.replace(ku(BOGEY), ku(DECOY_BOGEY)))
    write_stored_cdp(wrong_revision, root / "older-bogey.cdp2")

    host = root / "host-folder"
    host_archive = root / "host-from-cdp"
    package_sources([source], args.assets, host, directory=True)
    package_sources([raw], args.assets, host_archive, directory=True)
    package = json.loads((host / "package.json").read_bytes())
    archive_package = json.loads((host_archive / "package.json").read_bytes())
    owner, = package["assets"]
    assert owner == archive_package["assets"][0] and (owner["user"], owner["content"], owner["version"]) == CAR
    folder = owner["folder"]
    prepared_files, archive_files = members(host / folder), members(host_archive / folder)
    assert prepared_files.keys() == archive_files.keys()
    assert all(prepared_files[k] == archive_files[k] for k in prepared_files if k != "vehicle.json")
    manifest = json.loads((host / folder / "vehicle.json").read_bytes())
    assert manifest["kuid"] == list(CAR) and manifest["engineProvider"] == list(ENGINE)
    assert manifest["nativePlacement"] == "queue-free/1" and not manifest.get("powered") and "donor" not in manifest
    assert len(manifest["bogeys"]) == 2

    oracle = dict(schema="trainzlab-authored-passive-wagon/1", wagon=label(CAR), bogey=label(BOGEY),
                  engine=label(ENGINE), oldBogey=label(DECOY_BOGEY), mixedScenery=label(VIOLET), name=TITLE,
                  mass=MASS, bodyPoints=BODY_POINTS, bogeyPoints=BOGEY_POINTS, engineMotor=ENGINE_MOTOR,
                  archives={p.name: digest(p.read_bytes()) for p in sorted(root.glob("*.cdp2"))},
                  sourceTrees={p.name: members(p) for p in (source, negative, wrong_revision)},
                  hostVehicle=folder, hostFiles=prepared_files, hostArchiveFiles=archive_files)
    (root / "fixture.json").write_text(json.dumps(oracle, indent=2) + "\n", encoding="utf-8")
    print(root / "fixture.json")


if __name__ == "__main__":
    main()
