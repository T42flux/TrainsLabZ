"""Install the two shared Surveyor asset supplements in a fresh candidate."""

from hashlib import sha256
import json
import os
from pathlib import Path
from shutil import copyfile, copytree


HERE = Path(__file__).resolve().parent
SUPPLEMENTS = {"surveyor-scenery98": "surveyor-scenery98-r6",
               "surveyor-splines98": "surveyor-splines98-invisible"}
CATALOGUE_FILES = {"catalog/surveyor-stock98/447264-100030.dat": "original-donor-447264-100030.dat",
                   "catalog/surveyor-animated98.bin.gz": "surveyor-animated98.bin.gz"}
LEGACY_STOCK = {"catalog/surveyor-stock98/mobile-447264-100007.dat": "original-donor-mobile-447264-100007.dat"}
CREATED_STOCK = {"catalog/surveyor-stock98/ang1-created-stock.dat": "original-created-stock-r3.dat"}
ROSWORTH_CATALOGUE = {"surveyor-rosworth-scenery98": "surveyor-rosworth-scenery98-r4",
                      "surveyor-paint98": "surveyor-paint98-r1"}


def install_verified_pack(assets, name, source, receipt):
    manifest = json.loads((HERE / receipt).read_bytes())
    return install_hashed_files(assets, Path("catalog") / name, HERE / source, manifest["entries"], manifest["files"])


def install_hashed_files(assets, relative, supplier, entries, hashes):
    target = assets / relative
    files = []
    for member, expected in sorted(hashes.items()):
        source = supplier / member
        destination = target / member
        data = source.read_bytes()
        if sha256(data).hexdigest() != expected:
            raise ValueError(f"Original {relative} member differs: {member}")
        destination.parent.mkdir(parents=True, exist_ok=True)
        if destination.exists():
            if sha256(destination.read_bytes()).hexdigest() != expected:
                raise ValueError(f"Staged {relative} member differs: {member}")
        else:
            with destination.open("xb") as output:
                output.write(data)
        files.append(dict(path=(relative / member).as_posix(), bytes=len(data), sha256=expected))
    return dict(name=relative.name, entries=entries, files=files)


def install_r350_content(assets):
    packs = [install_verified_pack(assets, name, source, receipt) for name, source, receipt in (
        ("track-decorations98", "track-decorations98-r2", "track-decorations98-receipt.json"),
        ("fixed-track-marks98", "fixed-track-marks98-r1", "fixed-track-marks98-receipt.json"),
        ("surveyor-context-scenery98", "surveyor-context-scenery98", "surveyor-context-scenery98-receipt.json"),
    )]
    signal_receipt = json.loads((HERE / "fresh-signal-pack-r4-98.json").read_bytes())
    packs.append(install_hashed_files(assets, Path("catalog/track-signals98"), HERE / "fresh-signals98-r4",
                                      signal_receipt["ready"], signal_receipt["files"]))
    packs.append(install_ground_aliases(assets))
    packs.append(install_displacements(assets))
    return packs


def install_displacements(assets):
    source = HERE / "surveyor-displacement98"
    manifest = (source / "catalog.json").read_bytes()
    pinned = "81d2febc3d3e680af7e35f4a84d90701b10fb39155eda5d87714db7a1f5cdf95"
    if sha256(manifest).hexdigest() != pinned:
        raise ValueError("Original displacement catalogue manifest differs")
    maps = json.loads(manifest)["maps"]
    hashes = {row["file"]: row["sha256"] for row in maps}
    if len(hashes) != 14:
        raise ValueError("Expected the 14 original displacement images")
    hashes["catalog.json"] = pinned
    return install_hashed_files(assets, Path("effects/surveyor-displacement"), source, len(maps), hashes)


def install_compound_surveyor_content(assets):
    shapes = {
        "surveyor-composite-shapes98.json.gz": "28183b54b26d24108b19fa2749382f3705e399b737117553bb2110a9eadf348b",
        "surveyor-industry-shapes98.json.gz": "adc7351aaec4319e417ab57724d34680f3b3e7ff58ebbb2a21020c62c8ec93bb",
    }
    actors = install_hashed_files(assets, Path("catalog"), HERE, 17, shapes)
    actors["name"] = "original-compound-shapes98"
    packs = [actors]
    for directory, supplier in (("driver-compound-models98", "driver-compound-models98-r2"),
                                ("driver-industry-models98", "driver-industry-models98")):
        receipt = json.loads((HERE / f"{supplier}-receipt.json").read_bytes())
        packs.append(install_hashed_files(assets, Path("catalog") / directory, HERE / supplier,
                                         len(receipt["entries"]), receipt["files"]))
    return packs


def install_ground_aliases(assets):
    """Keep original Ballast revision bindings and the historical Alps Snow key."""
    name = "surveyor-paint98"
    catalogue = assets / "catalog"
    root = catalogue / name
    manifest_path = root / "manifest.json"
    original = (HERE / "surveyor-paint98-r1/manifest.json").read_bytes()
    manifest = json.loads(original)
    rows = {(row["content"], row["packed"]): row for row in manifest["entries"]}
    (root / "textures").mkdir(exist_ok=True)
    common_texture = {"height": 128, "width": 128}
    bindings = [
        ("Alps_snow1", "tex_2487.png", "f42e4b6445bef017d6bccea22652f93a45fae488c92a49686faca2977b0c6c31", [(100661, 0xffffffff)]),
        ("Ballast", "tex_2489.png", "e1093a71de59afd5cb6d2faa0398c98fa4e45b0b050992c3c4702f885c6564b4", [(21501, 36713), (21501, 33591145)]),
    ]
    files = []
    for label, source_name, expected, keys in bindings:
        source = catalogue / "textures" / source_name
        if sha256(source.read_bytes()).hexdigest() != expected:
            raise ValueError(f"Original ground alias source differs: {source}")
        target = root / "textures" / (expected + ".png")
        if target.exists():
            if sha256(target.read_bytes()).hexdigest() != expected:
                raise ValueError(f"Staged ground alias digest differs: {target}")
        else:
            os.link(source, target)
        texture_key = "addons/textures/" + target.name
        for content, packed in keys:
            row = rows.setdefault((content, packed), {"content": content, "packed": packed, "name": label})
            if row["name"] != label:
                raise ValueError(f"Original ground alias name differs for {content}:{packed}")
            row.update(common_texture, texture=texture_key)
        files.append({"path": target.relative_to(assets).as_posix(), "bytes": target.stat().st_size, "sha256": expected})
    manifest["entries"] = list(rows.values())
    updated = (json.dumps(manifest, sort_keys=True, separators=(",", ":")) + "\n").encode("utf-8")
    current = manifest_path.read_bytes()
    if current not in (original, updated):
        raise ValueError(f"Unexpected paint manifest at {manifest_path}")
    if current != updated:
        # The inherited file shares its data with r349. Publish a new file.
        pending = manifest_path.with_suffix(".r350-pending")
        with pending.open("xb") as stream:
            stream.write(updated)
        pending.replace(manifest_path)
    files.append({"path": manifest_path.relative_to(assets).as_posix(), "bytes": len(updated),
                  "sha256": sha256(updated).hexdigest()})
    return {"name": "surveyor-paint-context-aliases", "entries": 3, "files": files}


def install(assets, stock_and_animation=False, legacy_stock=False, reflective_scenery=False, brick_scenery=False,
            original_created_stock=False, rosworth_catalogue=False, track_objects=False, fresh_speedboards=False):
    ledger = []
    supplements = SUPPLEMENTS | ROSWORTH_CATALOGUE if rosworth_catalogue else SUPPLEMENTS
    if track_objects:
        supplements = supplements | {"track-objects98": "shared-track-objects98-r3"}
    if fresh_speedboards:
        supplements = supplements | {"track-speedboards98": "fresh-speedboards98-r2"}
    for name, supplier in supplements.items():
        if name == "surveyor-scenery98":
            if brick_scenery:
                supplier = "surveyor-scenery98-r8"
            elif reflective_scenery:
                supplier = "surveyor-scenery98-r7"
        original = HERE / supplier
        target = assets / "catalog" / name
        installed = not target.exists()
        if installed:
            copytree(original, target)
        files = []
        for path in sorted(original.rglob("*")):
            if not path.is_file():
                continue
            relative = path.relative_to(original)
            expected = sha256(path.read_bytes()).hexdigest()
            receipt = target / relative
            if sha256(receipt.read_bytes()).hexdigest() != expected:
                raise ValueError(f"Staged Surveyor supplement differs: {receipt}")
            files.append({"path": (Path("catalog") / name / relative).as_posix(),
                          "bytes": receipt.stat().st_size, "sha256": expected})
        ledger.append({"name": name, "installed": installed, "files": files})
    files_to_stage = dict(CATALOGUE_FILES) if stock_and_animation else {}
    if legacy_stock:
        files_to_stage.update(LEGACY_STOCK)
    if original_created_stock:
        files_to_stage.update(CREATED_STOCK)
    if rosworth_catalogue:
        files_to_stage["catalog/surveyor-rosworth-scenery98/identities.json"] = "rosworth-surveyor-identities98.json"
    for relative, supplier in files_to_stage.items():
        original = HERE / supplier
        target = assets / relative
        installed = not target.exists()
        if installed:
            target.parent.mkdir(parents=True, exist_ok=True)
            copyfile(original, target)
        expected = sha256(original.read_bytes()).hexdigest()
        if sha256(target.read_bytes()).hexdigest() != expected:
            raise ValueError(f"Staged Surveyor supplement differs: {target}")
        ledger.append({"name": relative, "installed": installed, "files": [
            {"path": relative, "bytes": target.stat().st_size, "sha256": expected}]})
    return ledger


if __name__ == "__main__":
    import argparse

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("assets", type=Path)
    parser.add_argument("receipt", type=Path)
    parser.add_argument("--stock-and-animation", action="store_true")
    parser.add_argument("--legacy-stock", action="store_true")
    parser.add_argument("--reflective-scenery", action="store_true")
    parser.add_argument("--brick-scenery", action="store_true")
    parser.add_argument("--original-created-stock", action="store_true")
    parser.add_argument("--rosworth-catalogue", action="store_true")
    parser.add_argument("--track-objects", action="store_true")
    parser.add_argument("--fresh-speedboards", action="store_true")
    args = parser.parse_args()
    ledger = install(args.assets.resolve(strict=True), args.stock_and_animation, args.legacy_stock,
                     args.reflective_scenery, args.brick_scenery, args.original_created_stock,
                     args.rosworth_catalogue, args.track_objects, args.fresh_speedboards)
    with args.receipt.open("x", encoding="utf-8") as out:
        json.dump(ledger, out, indent=2)
        out.write("\n")
    print(json.dumps({row["name"]: len(row["files"]) for row in ledger}))
