"""Mount original Classic turntable shapes using a captured installed mesh layout."""

import json
from build57_attachments import read_tlsp
from prepare_classic_scene_models98 import appended_placements


def mount_turntable_meshes(assets, layout_path, track_pin, tables, scenery, effective, encoded, digest):
    if layout_path is None:
        return {}, []
    layout = json.loads(layout_path.read_bytes())
    manifest = (assets / "manifest.json").read_bytes()
    catalogue = (assets / json.loads(manifest)["catalog"]).resolve().parent
    packs = [directory / "driver-compound-models98/entries.json" for directory in (assets / "catalog", catalogue)]
    if (layout.get("schema") != "trainzlab-classic-turntable-layout/1" or
            layout.get("trackSha256") != track_pin or layout.get("assetsManifestSha256") != digest(manifest)):
        raise ValueError("Installed turntable layout does not belong to these route and catalogue inputs")
    entries = next((path.read_bytes() for path in dict.fromkeys(packs) if path.is_file() and
                    digest(path.read_bytes()) == layout.get("entriesSha256")), None)
    if entries is None:
        raise ValueError("Installed turntable layout does not match the current compound mesh catalogue")
    pack = json.loads(entries)["entries"]
    geometry = {}
    offsets = set()
    for kuid, model in layout["models"].items():
        entry = pack[kuid]
        parts = model["parts"]
        if (entry.get("kind") != "turntable" or entry["name"] != model["name"] or
                len(entry["parts"]) != len(parts) or sum(part["spinner"] for part in parts) != 1):
            raise ValueError(f"Installed turntable model differs from its compound definition: {kuid}")
        for part, spec in zip(parts, entry["parts"], strict=True):
            if (part["file"], part["spinner"]) != (spec["file"], spec["spinner"]) or type(part["meshId"]) is not int:
                raise ValueError(f"Installed turntable part differs from its compound definition: {kuid}")
            offsets.add(part["meshId"] - spec["mesh"])
        geometry[kuid] = dict(name=model["name"], sourceKuid=kuid, meshes=parts)
    if len(offsets) != 1 or min(offsets) < 0:
        raise ValueError("Captured turntable parts do not share the installed catalogue offset")

    raw = effective("scenery.bin")
    placed, names = read_tlsp(raw)
    named = {name: index for index, name in enumerate(names)}
    new_names, added, mounted = [], [], []
    assembly = json.loads(effective("scenery_assembly.json"))
    for table, ledger in tables:
        wire, kuid = table["sourceKuid"], table["kuid"]
        if ledger["placementIndices"] or wire not in geometry:
            continue
        model = geometry[wire]
        if kuid in assembly["assets"] and assembly["assets"][kuid] != model:
            raise ValueError(f"An existing route model has a different owner: {wire}")
        name = model["name"]
        if name not in named:
            named[name] = len(names) + len(new_names)
            new_names.append(name)
        start = len(placed) + len(added)
        added.extend((part["meshId"], table["position"], table["yawDeg"], named[name]) for part in model["meshes"])
        ledger["placementIndices"] = list(range(start, len(placed) + len(added)))
        assembly["assets"][kuid] = model
        table["deck_handle98"] = table["outlets"][-1]["handle"]
        mounted.append(table["recordId"])
    if not added:
        return {}, mounted
    return {"scenery.bin": appended_placements(raw, len(placed), len(names), added, new_names),
            "scenery_assembly.json": encoded(assembly), "source_scenery.json": encoded(scenery)}, mounted
