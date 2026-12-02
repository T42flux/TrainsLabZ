"""Author binary Classic passive resource queues and independently prepare their host oracle."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import runpy
import shutil

from check_basic_diesel_import98 import real, sections
from check_classic_initial_product_queue98 import text, write_asset
from check_classic_vehicle_source_cli98 import write_stored_cdp
from check_local_passive_track_objects98 import chunk
from import_local_kuid98 import cdp_chunk_views, folder_key, label, package_sources, source_folder
from make_classic_passive_vehicle_intake_fixture98 import mesh_material
from make_classic_raw_basic_diesel_fixture98 import BODY_POINTS, ENGINE, FRONT, REAR
from make_local_kuid_fixture98 import USER
from probe_classic_direct_product_queue98 import integer, ku, soup


WAGON, PRODUCT, CATEGORY = ((USER, content, 2) for content in range(196491, 196494))
PRODUCT_PROVIDER, SECOND_PROVIDER, ENGINE_PROVIDER = ((USER, content, 2) for content in range(196494, 196497))
POINTS = ("a.cargo0", "a.cargo1")
UNIT_MASS = 42.5


def config(root, key, kind, name, fields=b""):
    folder = root / source_folder(key)
    folder.mkdir(parents=True)
    original = chunk("kuid", 13, ku(key)) + text("kind", kind) + text("username", name)
    (folder / "config.chump").write_bytes(soup(original + real("trainz-build", 3.5) + fields))


def generate(base, output, assets):
    output.mkdir()
    writer = runpy.run_path(Path(__file__).parent / "r711-classic-consist-source-isolated/build_envelope_cases.py")
    cases = {}
    for case in ("loaded-and-filter", "empty-category-unselected", "authored-obsolete-providers",
                 "ambiguous-obsolete-providers", "missing-category", "wrong-product-revision",
                 "invalid-attachment", "overflow", "multiple-filter", "instance-product", "powered-queue"):
        folder = output / case
        source = folder / "owners"
        aliased = case in ("authored-obsolete-providers", "ambiguous-obsolete-providers")
        for owner in (FRONT, REAR):
            relative = source_folder(owner)
            shutil.copytree(base / "plain-static" / "owners" / relative, source / relative)
        engine_dir = base / "plain-static" / "owners" / source_folder(ENGINE)
        if aliased:
            config_bytes = (engine_dir / "config.chump").read_bytes()
            fields = b"".join(field[3] for field in cdp_chunk_views(memoryview(config_bytes)[16:]) if field[0] != "kuid")
            target = source / source_folder(ENGINE_PROVIDER)
            target.mkdir(parents=True)
            engine_alias = chunk("obsolete-table", 0, chunk("0", 13, ku(ENGINE)))
            (target / "config.chump").write_bytes(soup(chunk("kuid", 13, ku(ENGINE_PROVIDER)) + fields + engine_alias))
        else:
            shutil.copytree(engine_dir, source / engine_dir.name)
        include_category = case not in ("empty-category-unselected", "missing-category")
        if include_category:
            config(source, CATEGORY, "product-category", "Fixture dry mineral category")
        actual_product = PRODUCT_PROVIDER if aliased else (*PRODUCT[:2], 1) if case == "wrong-product-revision" else PRODUCT
        product_fields = (real("mass", UNIT_MASS)
                          + text("instance-type", "instance" if case == "instance-product" else "resource")
                          + chunk("product-category", 13, ku(CATEGORY)))
        if aliased:
            product_fields += chunk("obsolete-table", 0, chunk("0", 13, ku(PRODUCT)))
        config(source, actual_product, "product", "Fixture dry mineral Product", product_fields)
        if case == "ambiguous-obsolete-providers":
            config(source, SECOND_PROVIDER, "product", "Second fixture dry mineral Product", product_fields)
        allowed = chunk("0", 13, ku(PRODUCT))
        if case == "multiple-filter":
            allowed += chunk("1", 13, ku(CATEGORY))
        points = (POINTS[0], "a.absent") if case == "invalid-attachment" else POINTS
        reserve = integer("size", 2) + chunk("allowed-products", 0, allowed)
        reserve += chunk("attachment-points", 0, b"".join(text(str(i), point) for i, point in enumerate(points)))
        initial = 18 if case == "overflow" else 4
        loaded = integer("size", 17) + integer("initial-count", initial) + chunk("product-kuid", 13, ku(PRODUCT))
        rows = {"TransferTank": reserve}
        if case != "empty-category-unselected":
            rows = {"MainTank": loaded, **rows}
        bogeys = sections({"0": chunk("bogey", 13, ku(FRONT)), "1": chunk("bogey", 13, ku(REAR))})
        fields = integer("engine", 1 if case == "powered-queue" else 0) + integer("mass", 24750)
        fields += chunk("enginespec", 13, ku(ENGINE)) + chunk("bogeys", 0, bogeys) + chunk("queues", 0, sections(rows))
        car = write_asset(source, WAGON, "traincar", "Fixture mineral resource wagon", (1.2, 4.5, 1.6),
                          {**BODY_POINTS, POINTS[0]: (0., -.75, 1.), POINTS[1]: (0., .75, 1.25)}, fields)
        mesh_material(car / "local.im", .9375)
        archive = folder / "owners.cdp2"
        write_stored_cdp(source, archive)
        owners = [label(folder_key(p.parent.name)) for p in sorted(source.rglob("config.chump"))]
        refs = [label(key) for key in (ENGINE, FRONT, REAR, PRODUCT, CATEGORY)]
        if case == "wrong-product-revision":
            refs.remove(label(CATEGORY))
        tables = writer["table"]("contents-table", owners) + writer["table"]("kuid-table", refs)
        if aliased:
            tables += writer["table"]("obsolete-table", [label(ENGINE), label(PRODUCT)])
        archive.write_bytes(writer["envelope"](archive.read_bytes()[16:] + tables, 1))
        facts = cases[case] = {"archiveSha256": sha256(archive.read_bytes()).hexdigest()}
        if case in ("loaded-and-filter", "empty-category-unselected", "authored-obsolete-providers"):
            host = folder / "host"
            package_sources([source], assets, host, directory=True)
            facts["host"] = host.relative_to(output).as_posix()
            facts["productProvider"] = label(actual_product)
            facts["queues"] = [{"name": name, "capacity": 17 if name == "MainTank" else 2,
                                "initialCount": 4 if name == "MainTank" else 0,
                                "points": list(POINTS) if name == "TransferTank" else None}
                               for name in rows]
    (output / "fixture.json").write_text(json.dumps({"wagon": label(WAGON), "product": label(PRODUCT),
        "category": label(CATEGORY), "unitMass": UNIT_MASS, "cases": cases}, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("assets", type=Path)
    args = parser.parse_args()
    generate(args.base, args.output, args.assets)
