"""Build independent binary Classic consist fixtures and compare the Python reference outputs."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
from shutil import copyfile
from zipfile import ZipFile

from check_classic_vehicle_source_cli98 import write_stored_cdp
from check_classic_initial_product_queue98 import text
from check_local_passive_track_objects98 import chunk
from import_local_kuid98 import label, package_sources, source_folder
from pack_prepared_traincar98 import describe_vehicle, write_package
from probe_classic_direct_product_queue98 import integer, ku, soup


USER = 8123456
DIESEL = (USER, 403171, 2)
WAGON = (USER, 403174, 2)
FIRST = (USER, 410081, 2)
SECOND = (USER, 410082, 3)
ORDINARY = (USER, 410083, 2)
MALFORMED = (USER, 410084, 2)

CONSISTS = (
    (FIRST, "Citrus Yard Light Engines", ((DIESEL, 1), (DIESEL, 0))),
    (SECOND, "Citrus Yard Through Freight", ((DIESEL, 1), (WAGON, 0), (WAGON, 1), (DIESEL, 0))),
)


def digest(data):
    return sha256(data).hexdigest()


def leaf(key):
    return label(key).replace(":", "-")


def config(key, name, kind="consist", cars=()):
    fields = chunk("kuid", 13, ku(key)) + text("username", name) + text("kind", kind)
    if kind == "consist":
        fields += chunk("consist-list", 0, b"".join(
            chunk(f"car{i}", 0, chunk("car-kuid", 13, ku(car)) + integer("car-dir", facing))
            for i, (car, facing) in enumerate(cars)))
        fields += chunk("kuid-table", 0, b"".join(
            chunk(f"source{i}", 13, ku(car)) for i, car in enumerate(dict.fromkeys(car for car, _ in cars))))
    return soup(fields)


def put(root, key, original):
    path = root / source_folder(key) / "config.chump"
    path.parent.mkdir(parents=True)
    path.write_bytes(original)
    return path


def manifest(path):
    with ZipFile(path) as archive:
        manifest_data = json.loads(archive.read("package.json"))
        return manifest_data, {name: archive.read(name) for name in archive.namelist() if name != "package.json"}


def generate(output, assets, vehicle_state):
    output.mkdir()
    positive = output / "loose"
    originals = {}
    for key, title, cars in CONSISTS:
        data = config(key, title, cars=cars)
        originals[key] = data
        put(positive, key, data)
    config_single = output / "standalone.chump"
    config_single.write_bytes(originals[FIRST])
    two_cdp = output / "two-consists.cdp2"
    write_stored_cdp(positive, two_cdp)

    mixed = output / "mixed-loose"
    put(mixed, FIRST, originals[FIRST])
    put(mixed, ORDINARY, config(ORDINARY, "Unsupported source control", kind="scenery"))
    write_stored_cdp(mixed, output / "mixed-unsupported.cdp2")

    invalid = output / "invalid-loose"
    put(invalid, FIRST, originals[FIRST])
    put(invalid, MALFORMED, config(MALFORMED, "Invalid direction control", cars=((DIESEL, 2),)))
    write_stored_cdp(invalid, output / "malformed-car.cdp2")
    (output / "truncated.cdp2").write_bytes(two_cdp.read_bytes()[:-9])

    # The dependency stock was independently authored in the prior host fixture.
    for key in (DIESEL, WAGON):
        prepared = vehicle_state / "UserData" / "local" / "vehicles" / leaf(key)
        descriptor, files = describe_vehicle(prepared)
        write_package(output / (leaf(key) + ".tlkuid"), descriptor, files)

    stocks = output / "reference-state" / "UserData" / "local" / "vehicles"
    stocks.mkdir(parents=True)
    for key in (DIESEL, WAGON):
        author = vehicle_state / "UserData" / "local" / "vehicles" / leaf(key)
        target = stocks / leaf(key)
        target.mkdir()
        for name in ("vehicle.json", "meshes.bin"):
            copyfile(author / name, target / name)
    state = output / "reference-state"
    loose_zip = output / "python-loose.tlkuid"
    cdp_zip = output / "python-cdp2.tlkuid"
    for source, target in ((positive, loose_zip), (two_cdp, cdp_zip)):
        rows = package_sources([source], assets, target, dependency_state=state)
        if len(rows) != 2 or any(row["status"] != "prepared" for row in rows):
            raise ValueError(f"Python could not prepare {source.name}: {rows}")
    # A CDP may carry storage-only metadata in the original config header.
    # Compare each exact receipt and decoded source plus the independently authored wire order.
    expectation = []
    source_descriptors = {}
    for form, package in (("loose", loose_zip), ("cdp2", cdp_zip)):
        index, files = manifest(package)
        source_descriptors[form] = {"assets": index["assets"], "members": {
            path: digest(data) for path, data in files.items()}}
        for key, title, cars in CONSISTS:
            raw = files[source_folder(key).as_posix() + "/config.chump"]
            row = json.loads(files[f"converted/{leaf(key)}/consist.json"])
            assert row == {"schema": "trainzlab-local-consist/1", "kuid": label(key), "name": title,
                           "sourceSha256": digest(raw),
                           "vehicles": [{"kuid": label(car), "facing": bool(facing)} for car, facing in cars]}, row
            if form == "loose":
                assert raw == originals[key]
                expectation.append(row)
    receipt = {"expected": expectation, "python": source_descriptors,
               "rawSha256": {path.name: digest(path.read_bytes()) for path in sorted(output.glob("*.cdp2"))},
               "providerKeys": [label(DIESEL), label(WAGON)]}
    (output / "fixture.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"fixture": str(output), "consists": [row["kuid"] for row in expectation]}))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--assets", type=Path, required=True)
    parser.add_argument("--vehicles", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    generate(args.out, args.assets, args.vehicles)
