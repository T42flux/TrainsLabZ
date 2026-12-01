"""Stage the exact private Highland Surveyor cohort and review complete descriptor admission."""

import argparse
import json
import os
from hashlib import sha256
from pathlib import Path, PurePosixPath
import struct

from prepare_partitioned_surveyor_ground98 import project as project_ground


HERE = Path(__file__).resolve().parent
MAP_ID = "highland-valley-industries-trs22"
MAP_KUID = "852338:100184:0"
PROFILE_KUID = "852338:100185:0"
PROFILE_ID = "852338-100185"
MAP = f"maps/{MAP_ID}"
BUNDLE = f"{MAP}/surveyor/bundles/{PROFILE_ID}"
SCENE = f"{MAP}/surveyor/scene"
OBS = f"{MAP}/surveyor-obs98"
ROUTE_SOURCE_PIN = "7d9f0c33fe7f0b5e2338e932d8852a2f2928feba993c2cf1aab8b9d389f25430"
ROUTE_RECEIPT_PIN = "e15f90c0105d3ca012f0f4e4ba66243b4ed0463edc14bcc53da8fbc187e50303"
PROFILE_SOURCE_PIN = "6b8c7917c7f1402bb3fcd7f86c2d2dd59c341581ab22b379cff9b87e1311d9e2"
ENTRY_PIN = "81b2b5709a0bf41a7a53248239239761f9201ee5d8f6bde16dc18b93751dfc4e"
GROUND_PIN = "e6b3ae14660b40d38cbdb26328ffd0bd4d8ccae96b1cbbae3c68af2d3a6e7993"
TRACK_PIN = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50"
EMPTY_TRACK_PIN = "4c9ae78837116f31db12ac3a15dfdbc195b90ef3365746787c398f443c897d7b"
EMPTY_OBS_PIN = "d8c4daf405ac605bec724afa937820363b3b2c146a6fde6369b470d28a9b53b9"
ROUTE_LAYER_PIN = "9747d09e910e3671ea1fb3bd027d9c11ba8e58cf52dde9f5ed2b146479f1553f"
PROFILE_LAYER_PIN = "ae989a0ed700c6ffa8bce92c663913bfcf64db582ade60270366044e68fe6b7d"
TRC_PIN = "86ac38c676c6d547ba1957a08f8e131ea398b54505f7a6e08bd1885a0442abc1"
OBS_MEMBERS = ("mapfile.obs", "source_scenery.json", "scenery_assembly.json", "resources/index.json",
               "placed-scene-owners.json", "editor-scene.json")


def digest(data):
    return sha256(data).hexdigest()


def require(condition, message):
    if not condition:
        raise ValueError(message)


def checked(path, pin):
    data = path.read_bytes()
    require(digest(data) == pin, f"Exact native member changed: {path}")
    return data


def member(root, relative):
    text = str(relative)
    path = PurePosixPath(text)
    require(not path.is_absolute() and text == path.as_posix() and not any(
        part in ("..", ".", "") for part in path.parts) and not any(c in text for c in "\\:"), f"Unsafe member {text}")
    full = root / path
    for item in (full, *full.parents):
        if item == root:
            break
        require(not item.is_symlink() and not getattr(item, "is_junction", lambda: False)(), f"Linked member: {item}")
    return full


def config_fields(raw):
    require(raw[:12] == b"ACS$\x01\0\0\0\0\0\0\0" and struct.unpack_from("<I", raw, 12)[0] == len(raw) - 16,
            "Foreign config.chump envelope")
    fields = {}
    cursor = 16
    while cursor < len(raw):
        size, length = struct.unpack_from("<IB", raw, cursor)
        start, end = cursor + 5, cursor + 4 + size
        kind = start + length
        name = raw[start:kind - 1].decode("utf-8")
        require(name not in fields and kind < end <= len(raw) and raw[kind - 1] == 0, "Invalid original CHUMP field")
        fields[name] = raw[kind], raw[kind + 1:end]
        cursor = end
    return fields


def staged_members(delivery, resources):
    retained = delivery / "trainz22-route-dependencies-live98"
    route = retained / "highland-trs22-map-source"
    profile = retained / "highland-steaming-chips-session-source"
    route_readback = json.loads(checked(retained / "highland-trs22-map-source.json", ROUTE_RECEIPT_PIN))
    entry = json.loads(checked(retained / "highland-steaming-chips-entry-bank-r1.json", ENTRY_PIN))
    require(route_readback["kuid"] == [852338, 100184, 0] and route_readback["configSha256"] == ROUTE_SOURCE_PIN and
            entry["routeKuid"] == MAP_KUID and entry["profileKuid"] == PROFILE_KUID, "Foreign map or profile source receipt")
    r_cfg = checked(route / "config.chump", ROUTE_SOURCE_PIN)
    p_cfg = checked(profile / "config.chump", entry["profileConfigSha256"])
    route_config, profile_config = config_fields(r_cfg), config_fields(p_cfg)
    route_key = 13, struct.pack("<II", 852338, 100184)
    profile_key = 13, struct.pack("<II", 852338, 100185)
    require(route_config["kuid"] == profile_config["map-kuid"] == route_key and profile_config["kuid"] == profile_key and
            route_config["kind"] == (3, b"map\0") and profile_config["kind"] == (3, b"profile\0"), "CHUMP identity mismatch")
    raw_route = {row["path"]: checked(member(route, row["path"]), row["sha256"]) for row in route_readback["members"]}
    raw_profile = {name: checked(member(profile, name), pin) for name, pin in entry["sourceMembers"].items()}
    raw_route["config.chump"], raw_profile["config.chump"] = r_cfg, p_cfg
    require(digest(raw_route["mapfile.lyr"]) == ROUTE_LAYER_PIN and digest(raw_profile["profile.lyr"]) == PROFILE_LAYER_PIN and
            digest(raw_route["mapfile.trc"]) == TRC_PIN and digest(raw_profile["profile.dat"]) == PROFILE_SOURCE_PIN,
            "Wrong native layer, route train or authored profile authority")
    raw_ground, proof = project_ground(route)
    require(digest(raw_ground) == GROUND_PIN and len(proof["sectors"]) == 4, "Ground projection differs from verified GND14")
    graph = checked(resources / MAP / "authored_route.trk", TRACK_PIN)
    require(graph == checked(retained / "highland-trs22-track-graph-r1/authored_route.trk", TRACK_PIN),
            "Installed and retained source track differ")
    stock = resources / "maps/black-forest/surveyor/bundles/447264-100030/session"
    empty_trk = checked(stock / "profile.trk", EMPTY_TRACK_PIN)
    empty_obs = checked(stock / "profile.obs", EMPTY_OBS_PIN)
    require(empty_obs == checked(delivery / "r551-highland-authored-profile-obs-private-r2/profile.obs", EMPTY_OBS_PIN) and
            all(raw_profile[f"profile_{sector}_0.trk"] ==
                struct.pack("<7I", 8, 2, *([0xffffffff] * 4), 0) for sector in range(4)) and
            len(raw_profile["profile_index.trk"]) == 36, "The portable empty profile views lack their source evidence")
    installed_profile = resources / MAP / "sessions/steaming-chips"
    require(raw_profile["profile.dat"] == checked(installed_profile / "profile.dat", PROFILE_SOURCE_PIN) and
            checked(installed_profile / "entry.json", ENTRY_PIN) == (retained / "highland-steaming-chips-entry-bank-r1.json").read_bytes(),
            "Installed Highland authored profile differs")
    result = {
        f"{BUNDLE}/route/config.chump": r_cfg,
        f"{BUNDLE}/route/mapfile.gnd": raw_ground,
        f"{BUNDLE}/route/mapfile.trk": graph,
        f"{BUNDLE}/route/mapfile.trc": raw_route["mapfile.trc"],
        f"{BUNDLE}/route/mapfile.lyr": raw_route["mapfile.lyr"],
        f"{BUNDLE}/route/mapfile.bmk": raw_route["mapfile.bmk"],
        f"{BUNDLE}/session/config.chump": p_cfg,
        f"{BUNDLE}/session/profile.dat": raw_profile["profile.dat"],
        f"{BUNDLE}/session/profile.lyr": raw_profile["profile.lyr"],
        f"{BUNDLE}/session/profile.trk": empty_trk,
        f"{BUNDLE}/session/profile.obs": empty_obs,
        f"{SCENE}/mapfile.gnd": raw_ground,
        f"{SCENE}/mapfile.trk": graph,
    }
    result.update((f"{BUNDLE}/source/route/{name}", data) for name, data in raw_route.items())
    result.update((f"{BUNDLE}/source/session/{name}", data) for name, data in raw_profile.items())
    return result


def encoded(value):
    return (json.dumps(value, ensure_ascii=False, sort_keys=True, indent=2) + "\n").encode("utf-8")


def inventory(files):
    return [{"path": relative, "sha256": digest(data)} for relative, data in sorted(files.items())]


def stage(files, destination):
    destination.mkdir()
    first = {}
    for relative, data in files.items():
        path = member(destination, relative)
        path.parent.mkdir(parents=True, exist_ok=True)
        pin = digest(data)
        if pin in first:
            try:
                os.link(first[pin], path)
            except PermissionError:
                with path.open("xb") as output:
                    output.write(data)
        else:
            with path.open("xb") as output:
                output.write(data)
            first[pin] = path
        checked(path, pin)


def file_inventory(folder):
    return {path.relative_to(folder).as_posix() for path in folder.rglob("*") if path.is_file()}


def verify_core(core, expected):
    require(file_inventory(core) == {*expected, "cohort-receipt.json"}, "Private core has missing, extra or prematurely published files")
    for name, data in expected.items():
        checked(member(core, name), digest(data))
    receipt = json.loads((core / "cohort-receipt.json").read_bytes())
    require(receipt["files"] == inventory(expected), "Private core receipt differs")


def read_obs_authority(folder, receipt_pin, resources):
    authority_bytes = checked(folder / "editor-scene.json", receipt_pin)
    authority = json.loads(authority_bytes)
    require(authority["schema"] == "trainzlab-highland-surveyor-editor-scene/1" and
            authority["routeKuid"] == MAP_KUID and authority["originalActorCount"] == 2885 and
            authority["sceneryActors"] == 89 and authority["actualPlacements"] == 1149,
            "Scenery handoff matches another map or actor population")
    for name, expected in authority["sourceInputs"].items():
        checked(member(resources / MAP, name), expected)
    pins = authority["members"]
    if isinstance(pins, list):
        require(len({row["path"] for row in pins}) == len(pins), "Duplicate scenery source path")
        pins = {row["path"]: row["sha256"] for row in pins}
    require(set(OBS_MEMBERS) - {"editor-scene.json"} <= pins.keys() and "editor-scene.json" not in pins and
            file_inventory(folder) == {*pins, "editor-scene.json"}, "Missing or unpinned scenery assembly, resource or projection")
    files = {name: checked(member(folder, name), pin) for name, pin in pins.items()}
    files["editor-scene.json"] = authority_bytes
    raw = files["mapfile.obs"]
    require(raw[:12] == bytes.fromhex("090000000500000009000000") and raw[-24:] ==
            bytes.fromhex("ffffffff10000000ebceedfe0500000009000000ffffffff"), "Missing complete portable OBS9 editor cohort")
    mapping = json.loads(files["source_scenery.json"])
    assembly = json.loads(files["scenery_assembly.json"])
    require(mapping["schema"] == "source-scenery/1" and assembly["schema"] == "source-scenery-assembly/1" and
            mapping["records"] and assembly["assets"], "Unpopulated portable placement or shape authority")
    return files


def descriptor_files(expected, obs_folder, obs_pin, resources):
    obs = read_obs_authority(obs_folder, obs_pin, resources)
    complete = {**expected, **{f"{OBS}/{name}": data for name, data in obs.items()}}
    complete[f"{BUNDLE}/route/mapfile.obs"] = obs["mapfile.obs"]
    descriptor = {
        "schema": "trainslabz-surveyor-content/1", "mapId": MAP_ID, "user": -2,
        "resources": f"{OBS}/resources", "sceneObs": f"{OBS}/mapfile.obs",
        "sceneGround": f"{SCENE}/mapfile.gnd", "sceneTrack": f"{SCENE}/mapfile.trk",
        "mapping": f"{OBS}/source_scenery.json", "assembly": f"{OBS}/scenery_assembly.json",
        "profiles": [{"sourceIdentity": PROFILE_KUID, "bundle": BUNDLE, "runtimeSessionId": PROFILE_ID,
                      "profileSha256": PROFILE_SOURCE_PIN}],
        "files": inventory(complete),
    }
    # The stock menu only opens surveyor-content.json. Keep the fully pinned
    # candidate outside that name until the integrated host and smoke accept it.
    return {**complete, "surveyor-content.review.json": encoded(descriptor)}


def verify_descriptor(destination, expected):
    require(file_inventory(destination) == set(expected), "Incomplete or changed private Highland descriptor member set")
    for name, data in expected.items():
        checked(member(destination, name), digest(data))


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("resources", type=Path)
    cli.add_argument("destination", type=Path)
    mode = cli.add_mutually_exclusive_group()
    mode.add_argument("--review", nargs=3, metavar=("CORE", "OBS", "OBS_RECEIPT_SHA256"))
    mode.add_argument("--validate", nargs=2, metavar=("OBS", "OBS_RECEIPT_SHA256"))
    args = cli.parse_args()
    resources = args.resources.resolve()
    files = staged_members(HERE, resources)
    if args.review:
        core, obs, pin = args.review
        verify_core(Path(core).resolve(), files)
        expected = descriptor_files(files, Path(obs).resolve(), pin, resources)
        stage(expected, args.destination)
        verify_descriptor(args.destination, expected)
        return
    if args.validate:
        obs, pin = args.validate
        expected = descriptor_files(files, Path(obs).resolve(), pin, resources)
        verify_descriptor(args.destination, expected)
        print(f"Verified {len(expected) - 1} private descriptor pins and its exact review bytes.")
        return
    receipt = {"schema": "trainzlab-highland-surveyor-cohort/1", "mapKuid": MAP_KUID, "profileKuid": PROFILE_KUID,
               "menuPublished": False, "missing": list(OBS_MEMBERS), "files": inventory(files)}
    stage({**files, "cohort-receipt.json": encoded(receipt)}, args.destination)
    verify_core(args.destination, files)
    print(f"Verified {len(files)} private Highland editor members. Original scenery authority is separate.")


if __name__ == "__main__":
    main()
