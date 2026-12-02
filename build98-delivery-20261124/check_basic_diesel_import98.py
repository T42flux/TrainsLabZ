"""Generate a small independently authored Classic diesel and unchanged passive control for runtime tests."""

import argparse
from contextlib import ExitStack
from hashlib import sha256
import json
from pathlib import Path
import struct
from unittest.mock import patch

from check_classic_initial_product_queue98 import FixtureLocator, text, write_asset
from check_local_passive_track_objects98 import chunk
from check_vehicle_import98 import inspect
from import_local_kuid98 import label, source_folder
from make_local_kuid_fixture98 import USER
from pack_prepared_traincar98 import describe_vehicle, write_package
from prepare_fresh_vehicle98 import prepare
from probe_classic_direct_product_queue98 import integer, ku, soup


DIESEL = (USER, 193171, 2)
ENGINE = (USER, 193172, 2)
BOGEY = (USER, 193173, 2)
PASSIVE = (USER, 193174, 2)


def real(name, value):
    return chunk(name, 2, struct.pack("<f", value))


def sections(fields):
    return b"".join(chunk(name, 0, body) for name, body in fields.items())


def authored_engine(folder, *, notches=9):
    # Source values for this fixture's own 48 tonne yard locomotive.
    fields = chunk("kuid", 13, ku(ENGINE)) + text("kind", "engine") + real("trainz-build", 3.5)
    motor = b"".join(real(key, value) for key, value in {
        "maxspeed": 20, "max-accel": 12000, "max-decel": 24000, "adhesion": .3,
        "axle-count": 4, "resistance": 2, "maxvoltage": 480,
    }.items())
    curves = {
        str(notch): real("0", 10 * notch) + real("20", 2 * notch)
        for notch in range(notches)
    }
    brake = {"8": real("0", 0) + real("20", 70)}
    fields += sections({"motor": motor, "mass": real("fuel", 800) + real("scale", 2),
                        "throttle-power": sections(curves), "dynamic-brake": sections(brake)})
    folder.mkdir(parents=True, exist_ok=True)
    (folder / "config.chump").write_bytes(soup(fields))


def generate(output):
    output.mkdir()
    root = output / "source"
    engine = root / source_folder(ENGINE)
    authored_engine(engine)
    bogey = write_asset(root, BOGEY, "bogey", "Fixture shunter truck", (.9, .9, .5),
                        {"a.ground0": (0, -.65, 0), "a.ground1": (0, .65, 0)}, b"")
    folders = {ENGINE[:2]: (engine, ENGINE[2]), BOGEY[:2]: (bogey, BOGEY[2])}
    records = {}
    for resource, powered, title, mass in (
        (DIESEL, 1, "Fixture yard diesel", 48000), (PASSIVE, 0, "Fixture passive control", 18000),
    ):
        fields = integer("engine", powered) + integer("mass", mass)
        fields += chunk("enginespec", 13, ku(ENGINE)) + chunk("bogey", 13, ku(BOGEY))
        car = write_asset(root, resource, "traincar", title, (1.2, 4.5, 2.3),
                          {"a.bog0": (0, -3, 0), "a.bog1": (0, 3, 0),
                           "a.limfront": (0, -5, 0), "a.limback": (0, 5, 0)}, fields)
        folders[resource[:2]] = car, resource[2]
        with ExitStack() as scope:
            report = inspect(FixtureLocator(scope, folders), resource, {})
            if powered:
                assert report["dieselAdmission"] == {"status": "supported", "gaps": []}, report
                assert report["blocking"] == [], report
        prepared_path = output / "prepared" / label(resource).replace(":", "-")
        with patch("prepare_fresh_vehicle98.Locator", lambda scope: FixtureLocator(scope, folders)):
            result = prepare(resource, prepared_path)
        if powered:
            assert result["powered"] is True and "engineProvider" not in result and "donor" not in result
        else:
            assert "powered" not in result and result["engineProvider"] == list(ENGINE)
        inputs = output / "packages"
        inputs.mkdir(exist_ok=True)
        descriptor, files = describe_vehicle(prepared_path)
        write_package(inputs / f"{prepared_path.name}.tlkuid", descriptor, files)
        records[title] = {path.relative_to(prepared_path).as_posix(): sha256(path.read_bytes()).hexdigest()
                          for path in sorted(prepared_path.rglob("*")) if path.is_file()}

    authored_engine(engine, notches=8)
    refusal = output / "refused" / label(DIESEL).replace(":", "-")
    with ExitStack() as scope:
        report = inspect(FixtureLocator(scope, folders), DIESEL, {})
        assert report["dieselAdmission"]["status"] == "unsupported" and any(
            "all nine authored notches" in row for row in report["blocking"]), report
    with patch("prepare_fresh_vehicle98.Locator", lambda scope: FixtureLocator(scope, folders)):
        try:
            prepare(DIESEL, refusal)
        except ValueError as failure:
            assert "all nine authored notches" in str(failure) and not refusal.exists(), failure
            records["incompleteEngineRefusal"] = str(failure)
        else:
            raise AssertionError("Missing ninth notch reached diesel preparation")
    authored_engine(engine)
    (output / "producer-result.json").write_text(json.dumps(records, indent=2) + "\n", encoding="utf-8")
    print(output / "producer-result.json")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("output", type=Path)
    generate(cli.parse_args().output)
