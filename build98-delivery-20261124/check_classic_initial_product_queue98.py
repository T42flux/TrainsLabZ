"""Generate independent passive car, truck and queue fixtures with no stock model copies."""

import argparse
from contextlib import ExitStack
import json
from pathlib import Path
import struct
from unittest.mock import patch

from check_vehicle_import98 import Locator, inspect, authored_product_queue
from check_local_passive_track_objects98 import chunk
from import_local_kuid98 import label, source_folder
from make_local_kuid_fixture98 import USER, im, png
from prepare_fresh_vehicle98 import prepare
from probe_classic_direct_product_queue98 import CAPACITY, COUNT, integer, ku, queue_field, soup


CAR = (USER, 193080, 2)
BOGEY = (USER, 193081, 2)
ENGINE = (-1, 42004201, 127)
ROTATION = (1, 0, 0, 0, 1, 0, 0, 0, 1)


def text(name, value):
    return chunk(name, 3, value.encode("ascii") + b"\0")


def write_asset(root, key, kind, name, size, points, fields, rotations=None):
    folder = root / source_folder(key)
    folder.mkdir(parents=True)
    values = chunk("kuid", 13, ku(key)) + text("kind", kind) + text("username", name)
    values += chunk("trainz-build", 2, struct.pack("<f", 3.5)) + text("asset-filename", "local")
    (folder / "config.chump").write_bytes(soup(values + fields))
    png(folder / "local.png", 16, 16, ((18, 164, 219),))
    (folder / "local.texture.txt").write_bytes(b"Primary=local.png\n")
    model = folder / "local.im"
    im(model, "local.texture", size)
    frames = struct.pack("<II", 100, len(points))
    for attachment, position in points.items():
        key_bytes = attachment.encode("ascii") + b"\0"
        frames += struct.pack("<I", len(key_bytes)) + key_bytes + struct.pack("<12f", *(rotations or {}).get(attachment, ROTATION), *position)
    body = model.read_bytes()[8:] + b"ATCH" + struct.pack("<I", len(frames)) + frames
    model.write_bytes(b"JIRF" + struct.pack("<I", len(body)) + body)
    return folder


class FixtureLocator(Locator):
    def __init__(self, scope, folders, missing_category=False):
        super().__init__(scope)
        self.folders = folders
        self.missing_category = missing_category

    def candidates(self, user, content):
        identity = user, content
        if identity in self.folders:
            path, revision = self.folders[identity]
            return [("folder", path, revision, None)]
        if self.missing_category and identity == (-3, 10044):
            return []
        return super().candidates(user, content)


def generate(output):
    output.mkdir()
    rows = {}
    for count in (0, COUNT, CAPACITY + 1):
        root = output / str(count) / "source"
        plain = integer("engine", 0) + integer("mass", 18000)
        plain += chunk("enginespec", 13, ku(ENGINE)) + chunk("bogey", 13, ku(BOGEY))
        car = write_asset(root, CAR, "traincar", "Fixture tank wagon", (1.2, 4.5, 2.3),
                          {"a.bog0": (0, -3, 0), "a.bog1": (0, 3, 0),
                           "a.limfront": (0, -5, 0), "a.limback": (0, 5, 0)}, plain + queue_field(count))
        bogey = write_asset(root, BOGEY, "bogey", "Fixture static bogey", (0.95, 0.8, 0.5),
                            {"a.ground0": (0, -0.65, 0), "a.ground1": (0, 0.65, 0)}, b"")
        folders = {CAR[:2]: (car, CAR[2]), BOGEY[:2]: (bogey, BOGEY[2])}
        with ExitStack() as scope:
            locator = FixtureLocator(scope, folders)
            report = inspect(locator, CAR, {})
            queue_report = report["queueAdmission"]["tank"]
            rows[str(count)] = queue_report
            assert queue_report["status"] == ("unsupported" if count > CAPACITY else "supported"), report
            if count == COUNT:
                assert queue_report["activeCategory"] == "-3:10044:127"
                missing = inspect(FixtureLocator(scope, folders, missing_category=True), CAR, {})
                rows["missingCategory"] = missing["queueAdmission"]["tank"]
                assert rows["missingCategory"]["status"] == "dependency" and any(
                    "(queues.tank.product-category)" in entry for entry in missing["missingDependencies"])
        package = output / str(count) / "prepared" / label(CAR).replace(":", "-")
        with patch("prepare_fresh_vehicle98.Locator", lambda scope: FixtureLocator(scope, folders)):
            try:
                prepared = prepare(CAR, package)
            except ValueError as error:
                if count <= CAPACITY:
                    raise
                assert "initial count within capacity" in str(error) and not package.exists(), error
            else:
                assert count <= CAPACITY and prepared["productQueues"][0].get("initialCount", 0) == count, prepared
    try:
        authored_product_queue({"size": [1], "product-kuid": {"kuid": "-3:10004", "version": 127}, "allowed-products": {}})
    except ValueError as error:
        assert "alternate filter" in str(error)
        rows["alternateFilter"] = str(error)
    else:
        raise AssertionError("An additional filter reached simple queue preparation")
    (output / "producer-result.json").write_text(json.dumps(rows, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(rows))


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("output", type=Path)
    generate(cli.parse_args().output)
