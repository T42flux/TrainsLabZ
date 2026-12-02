"""Check public Classic preparation with missing editor companions."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import subprocess
import sys
from zipfile import ZipFile

from check_classic_route_pair98 import SECOND, author_second, paint_folder
from classic_editor_working_banks98 import default_layer
from classic_profile_track98 import layer_flags
from prepare_classic_route_pair98 import PROFILE_FILES, ROUTE_OPTIONAL_FILES, write_json


def digest(data):
    return sha256(data).hexdigest()


def files(root):
    return {path.name: digest(path.read_bytes()) for path in root.iterdir() if path.is_file()}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stock", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    out, stock = args.output.resolve(), args.stock.resolve()
    out.mkdir()
    route, profile, paint = (out / name for name in ("map", "profile", "paint"))
    environment, materials = out / "environment.json", out / "materials.json"
    author_second(route, profile, environment)
    paint_folder(paint, SECOND)
    slot_materials = json.loads((stock / "maps/usa-city-and-country/manifest.json").read_bytes())["trackMaterials"]
    write_json(materials, slot_materials)
    for name in ROUTE_OPTIONAL_FILES:
        (route / name).unlink()
    absent_profiles = sorted(set(PROFILE_FILES) - {"config.chump", "profile.dat"})
    for name in absent_profiles:
        (profile / name).unlink()
    before_route, before_profile = files(route), files(profile)
    package = out / "paired.zip"
    entry = Path(__file__).with_name("import_local_kuid98.py")
    command = [sys.executable, "-B", str(entry), "--assets", str(stock), "--package", str(package),
               "--route-environment", str(environment), "--route-track-materials", str(materials),
               str(route), str(profile), str(paint)]
    run = subprocess.run(command, text=True, capture_output=True, timeout=120)
    (out / "prepare.log").write_text(run.stdout + run.stderr, encoding="utf-8")
    assert run.returncode == 0, run.stderr
    assert (files(route), files(profile)) == (before_route, before_profile)
    scene = f"maps/{SECOND['map']}"
    session_id = SECOND["profile"].rsplit(":", 1)[0].replace(":", "-")
    bundle = f"{scene}/surveyor/bundles/{session_id}"
    stock_reference = {
        "route/mapfile.lyr": "a4d45c81d95d12be53fec0ec597759af9fd114a626cfd8f369a58e74210bd493",
        "route/mapfile.trc": "cd48c7eb4101a76df0ecb5719adc9de5f35485ac04dcca3185b09c8c1f274028",
        "session/profile.lyr": "defafa86a3adeab72152c1737100e9671cc21248ad1d74c44686e6c80d42aeaa",
        "session/profile.obs": "d8c4daf405ac605bec724afa937820363b3b2c146a6fde6369b470d28a9b53b9",
        "session/profile.trk": "4c9ae78837116f31db12ac3a15dfdbc195b90ef3365746787c398f443c897d7b",
    }
    with ZipFile(package) as archive:
        names = set(archive.namelist())
        coverage = json.loads(archive.read(scene + "/import_coverage.json"))
        assert coverage["sourceHashes"] == before_route
        assert coverage["absentOriginalBanks"] == {"route": sorted(ROUTE_OPTIONAL_FILES),
                                                   "profiles": {SECOND["profile"]: absent_profiles}}
        assert all(f"{scene}/native-source/route/{name}" not in names for name in ROUTE_OPTIONAL_FILES)
        assert all(f"{bundle}/{name}" not in names for name in ("route/mapfile.rlr", "session/profile.rlr"))
        for name, expected in stock_reference.items():
            assert digest(archive.read(f"{bundle}/{name}")) == expected, name
        for name, expected in before_profile.items():
            assert digest(archive.read(f"{bundle}/session/{name}")) == expected
        flags = bytearray(archive.read(f"{bundle}/route/mapfile.lyr"))
    assert layer_flags(flags, session=False) == {0: 1}
    flags[-1] = 5
    layered = default_layer(stock, session=True, route_layers=bytes(flags))
    assert layered[4:8] == bytes((1, 0, 4, 1)) and layer_flags(layered, session=True) == {128: 1}
    write_json(out / "proof.json", dict(coverage=coverage, dat=before_profile["profile.dat"],
                                       workingByteComparison=stock_reference, hiddenRouteLayerOverride=4))


if __name__ == "__main__":
    main()
