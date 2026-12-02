"""Prepare an independent Classic native profile for Miniature Import Yard."""

import argparse
from hashlib import sha256
from io import BytesIO
import json
from pathlib import Path
import shutil
import struct
from PIL import Image

from build_route_catalogues98 import authored_session_catalogues
from prepare_fresh_session_bundles98 import encoded, route_words
from prepare_runtime_scene_miniature98 import make
from prepare_runtime_scene_package98 import prepare


MAP = "miniature-import-yard"
ROUTE_KUID = "971234:200001:0"
PROFILE_KUID = "971234:200002:0"
PROFILE_ID = "971234-200002"
PAINT_KUID = "971234:200003:0"
TITLE = "Miniature Yard Inspection"
DESCRIPTION = "An afternoon inspection of the independently authored yard's single track."
MAGIC = 0xFEEDCEEB
END = 0xFFFFFFFF


def words(*values):
    return struct.pack(f"<{len(values)}I", *values)


def native_config(kind, kuid, name, description, route=None, dependencies=()):
    def field(key, field_type, value):
        label = key.encode() + b"\0"
        data = bytes([len(label)]) + label + bytes([field_type]) + value
        return words(len(data)) + data

    def string(key, value):
        return field(key, 3, value.encode() + b"\0")

    data = field("kuid", 13, words(*route_words(kuid)))
    data += string("kind", kind) + string("username", name) + string("description", description)
    if kind == "map":
        data += field("region", 13, words(*route_words("-1:78032:127")))
    if route is not None:
        route_key = words(*route_words(route))
        data += field("map-kuid", 13, route_key)
        data += field("kuid-table", 0, b"".join(field(str(index), 13, words(*route_words(key)))
                                               for index, key in enumerate([route, *dependencies])))
    return b"ACS$" + words(1, 0, len(data)) + data


def typed_empty(kind):
    return words(5, kind, END, 16, MAGIC, 5, kind, END)


def route_layer(name, session):
    label = name.encode()
    scope = bytes([0, 1, 128]) if session else b""
    return words(2) + struct.pack("<H", 1) + scope + words(len(label) + 1) + label + b"\0\1"


def authored_profile():
    # Six native v3 packets and the duplicate clock suffix written by the Classic
    # save owner. This source yard has no junctions, vehicles, actors or rules.
    clock = struct.pack("<3I2f", 0, 0, 0, 0.625, 2000.0)
    packets = [
        typed_empty(0),
        words(12, MAGIC, 1, END),
        b"",
        words(16, MAGIC, 5, 9, END),
        typed_empty(0),
        clock,
    ]
    return words(3) + b"".join(words(len(packet)) + packet for packet in packets) + clock


def digest(data):
    return sha256(data).hexdigest()


def write_json(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(encoded(value))


def add_paint(route, source, install):
    image = BytesIO()
    Image.new("RGBA", (128, 128), (91, 133, 83, 255)).save(image, format="PNG")
    pixels = image.getvalue()
    texture = "addons/textures/" + digest(pixels) + ".png"
    prefix = f"maps/{MAP}/external-ground-catalogue"
    install(f"{prefix}/{texture.removeprefix('addons/')}", pixels)
    path = texture.encode()
    count = 73 * 73
    ground = b"TLGT" + struct.pack("<IHI", 1, 1, len(path)) + path + bytes(count * 2)
    layers = b"TLGL" + words(1, count) + bytes([1, 0, 0, 255, 0]) * count
    tiles = {"ground.bin": ground, "ground_layers.bin": layers}
    for name, data in tiles.items():
        install(f"{prefix}/{name}", data)
    ground_sha = digest((source / "mapfile.gnd").read_bytes())
    manifest = encoded(dict(schema="trainzlab-external-route-ground/1", routeKuid=ROUTE_KUID,
        sourceGndSha256=ground_sha, vertexCount=count,
        ground=dict(file="ground.bin", layersFile="ground_layers.bin", palette=[texture]),
        entries=[dict(wireKuid=PAINT_KUID, name="Inspection Yard Ground", diffuse=dict(texture=texture,
                       dimensions=[128, 128], bytes=len(pixels), sha256=digest(pixels)))],
        tileFiles={name: dict(bytes=len(data), sha256=digest(data)) for name, data in tiles.items()}))
    install(f"{prefix}/manifest.json", manifest)
    scene = route / "manifest.json"
    declaration = json.loads(scene.read_bytes())
    declaration["externalGroundCatalogue98"] = dict(manifestSha256=digest(manifest), sourceGndSha256=ground_sha)
    declaration["splineIdentityModel"] = "record-prefix"
    write_json(scene, declaration)


CLOCK_KUID = "-3:10113:0"
CLOCK_ID = 20
CLOCK_NAME = "Set inspection time"
CLOCK_PROPERTIES = {
    "scenariobehavior.stateflags": 1,
    "timeraterule.hour": 15,
    "timeraterule.mins": 17,
    "timeraterule.rate": 0,
}
DRIVER_SETUP_KUID = "-16:2025:0"
DRIVER_SETUP_ID = 21
BEHAVIORS = (
    (CLOCK_KUID, CLOCK_ID, "TimeRateRule", CLOCK_NAME, CLOCK_PROPERTIES),
    (DRIVER_SETUP_KUID, DRIVER_SETUP_ID, "DriverSetupRule", "Assign inspection crew", {"scenariobehavior.stateflags": 1}),
)


def author_rules(dat):
    from native_session import profile_packets
    from probe_classic_direct_product_queue98 import integer, soup
    [(start, end)] = profile_packets(dat, 1)
    if dat[start:end] != typed_empty(0):
        raise ValueError("Rule authoring needs the newly saved profile's empty rule packet")
    packet = words(5, 0)
    for kuid, identity, _, title, properties in BEHAVIORS:
        name = title.encode() + b"\0"
        native = struct.pack("<3IBI", 3, identity, 0, 1, len(name)) + name + words(0)
        native += soup(b"".join(integer(key, value) for key, value in properties.items()))
        author, content = route_words(kuid)
        packet += words(identity) + b"RVHB" + words(content, author, len(native)) + native
    packet += typed_empty(0)[8:]
    return dat[:start - 4] + words(len(packet)) + packet + dat[end:]


def compile_rules(stock, semantics):
    catalogue = json.loads((stock / "catalog/m5/compiled-sessions.json").read_bytes())
    descriptors, programs = [], {}
    for index, (authored, behavior) in enumerate(zip(semantics["rules"], BEHAVIORS, strict=True)):
        kuid, identity, script_class, title, expected = behavior
        properties = {key: value for key, value in authored["instance"].items() if not key.startswith("__")}
        if (f"{authored['kuid']}:{authored['revision']}" != kuid or authored["recordId"] != identity or
                properties != {key: [value] for key, value in expected.items()}):
            raise ValueError(f"The authored {script_class} packet did not decode to its exact source")
        descriptor = next(rule for session in catalogue["sessions"] for rule in session["rules"]
                          if rule["resolvedScriptAsset"] == kuid and rule["scriptClass"] == script_class)
        program = next(program for program in catalogue["programs"] if program["programKey"] == descriptor["programKey"])
        if program["contentSha256"] != descriptor["programSha256"]:
            raise ValueError("Installed rule and its compiled library have different identities")
        authored.update(script=script_class, name=title, resolvedScriptAsset=kuid, librarySha256=descriptor["librarySha256"])
        descriptors.append(dict(descriptor, ruleIndex=index, nativeManagerIndex=authored["nativeManagerIndex"],
                                recordId=authored["recordId"], children=authored["children"], parent=authored["parent"],
                                stateFlags=properties["scenariobehavior.stateflags"], properties=properties))
        programs[program["programKey"]] = program
    return descriptors, list(programs.values())


def build(root, stock, undeclared=False, foreign_inventory=False, vehicle_profile=None, vehicle=None, vehicle_package=None):
    if any((vehicle_profile, vehicle, vehicle_package)) != all((vehicle_profile, vehicle, vehicle_package)):
        raise ValueError("Provide the saved native profile, prepared vehicle and portable package together")
    vehicle_kuid = ":".join(map(str, json.loads((vehicle / "vehicle.json").read_bytes())["kuid"])) if vehicle else None
    make(root, stock, full_track_trailer=True, paint=route_words(PAINT_KUID), track_user=route_words("-1:15:127")[0])
    assets = root / "source"
    prefix = f"maps/{MAP}"
    route = assets / prefix
    source = route / "native-source" / "route"
    bundle = f"{prefix}/surveyor/bundles/{PROFILE_ID}"
    session = f"{bundle}/session"
    paths = {}

    def install(path, data):
        member = assets / path
        member.parent.mkdir(parents=True, exist_ok=True)
        member.write_bytes(data)
        paths[path] = digest(data)

    add_paint(route, source, install)
    for name, data in {
        "config.chump": native_config("map", ROUTE_KUID, "Miniature Import Yard", "A one-board Classic yard."),
        "mapfile.bmk": words(7, END, END) + struct.pack("<2h6f", 0, 0, 300, 310, 0.2, 160, 2.0, 0) + bytes(290),
        "mapfile.lyr": route_layer("Yard route", False),
        "mapfile.rlr": words(14) + typed_empty(14),
        "mapfile.trc": typed_empty(9),
    }.items():
        (source / name).write_bytes(data)
    for item in sorted(source.iterdir()):
        install(f"{bundle}/route/{item.name}", item.read_bytes())

    if vehicle_profile is None:
        dat = authored_profile()
    else:
        from prepare_route_authored_population98 import prepare_population, prepared_contacts
        from source_semantics62 import session_inventory
        dat = author_rules(vehicle_profile.read_bytes())
    dat_sha = digest(dat)
    for name, data in {
        "config.chump": native_config("profile", PROFILE_KUID, TITLE, DESCRIPTION, ROUTE_KUID,
                                      (vehicle_kuid, *(rule[0] for rule in BEHAVIORS)) if vehicle else ()),
        "profile.dat": dat,
        "profile.obs": words(9) + typed_empty(9),
        "profile.trk": words(2) + typed_empty(2) * 2,
        "profile.lyr": route_layer("Yard inspection", True),
        "profile.rlr": words(14) + typed_empty(14),
    }.items():
        install(f"{session}/{name}", data)

    for member in ("native-source/route/mapfile.obs", "native-source/route/mapfile.gnd", "native-source/route/mapfile.trk",
                   "manifest.json", "source_scenery.json", "scenery_assembly.json", "terrain.bin", "authored_route.trk",
                   "source_attachments.json", "trackside_scripts.json", "crossing_data.json", "special_records.json",
                   "curve_geometry.json", "link_handles.json", "speedboards.json", "source_bridge_specs.json"):
        path = f"{prefix}/{member}"
        paths[path] = digest((assets / path).read_bytes())

    semantics = {"rules": [], "objects": []}
    compiled_rules, compiled_programs, train_count, vehicle_count = [], [], 0, 0
    bank = f"{prefix}/authored"
    placement = f"{bank}/placement.json"
    inputs = f"{bank}/vehicle-inputs.json"
    if vehicle:
        semantics = session_inventory(assets / session)
        compiled_rules, compiled_programs = compile_rules(stock, semantics)
        native_placement, native_inputs, train_count, vehicle_count = prepare_population(
            route, MAP, assets / session / "profile.dat", PROFILE_KUID, semantics,
            lambda key: prepared_contacts(vehicle, key))
        install(placement, native_placement)
        install(inputs, native_inputs)
    else:
        install(placement, encoded(dict(schema="native-session/1", source=f"original-profile:{PROFILE_KUID}",
                                         sourceSha256=dat_sha, trains=[], vehicles=0, semantics=semantics)))
        installed = json.loads((stock / "catalog/authored_session_placements.json").read_bytes())
        contact_input = json.loads((stock / installed["profiles"][0]["inputsPath"]).read_bytes())
        contacts_sha = contact_input["payload"]["contactCatalogSha256"]
        payload = encoded(dict(evidenceKind="source-extraction", mapId=MAP, sessionSha256=paths[placement],
                               profileSha256=dat_sha, contactCatalogSha256=contacts_sha, trains=[], vehicles=[], meshes={}))
        install(inputs, b'{"schema":"native-vehicle-initial-inputs/1","payloadSha256":"' + digest(payload).encode() +
                b'","payload":' + payload + b"}")

    inventory = f"{bank}/inventory.json"
    row = dict(id=PROFILE_ID, kuid=PROFILE_KUID, name=TITLE, description=DESCRIPTION, trainCount=train_count,
               vehicleCount=vehicle_count, ruleCount=len(compiled_rules), unresolvedRules=0, tutorial=False)
    install(inventory, encoded(dict(schema="original-authored-sessions/1",
                                    routes={MAP: dict(defaultSession=PROFILE_ID, sessions=[row])})))
    placements = f"{bank}/placements.json"
    population = dict(mapId=MAP, id=PROFILE_ID, kuid=PROFILE_KUID, sourceSha256=dat_sha,
                      identityCeiling=max(rule[1] for rule in BEHAVIORS) if vehicle else 3,
                      placementPath=placement, placementSha256=paths[placement], inputsPath=inputs,
                      inputsSha256=paths[inputs], trains=train_count, vehicles=vehicle_count)
    install(placements, encoded(dict(schema="original-authored-session-placements/1", profiles=[population])))

    data = f"{bank}/session.json"
    install(data, encoded(dict(schema="original-authored-session/1", id=PROFILE_ID, kuid=PROFILE_KUID,
                               name=TITLE, routeKuid=ROUTE_KUID, sourceSha256=dat_sha, config={}, semantics=semantics)))
    program = dict(sessionId=PROFILE_ID, route=MAP, routeKuid=ROUTE_KUID, kuid=PROFILE_KUID, name=TITLE,
                   sourceSha256=dat_sha, dataPath=data, dataSha256=paths[data], ruleCount=len(compiled_rules), compiledRules=len(compiled_rules),
                   blockedRules=0, roots=list(range(len(compiled_rules))), objectiveRoots=[], terminalRules=[], containerRules=[], waitRules=[], rules=compiled_rules)
    program["contentSha256"] = digest(encoded(program))
    compiled = dict(schema="avd-m5-compiled-sessions/1", sessions=[program], programs=compiled_programs, blockedPrograms=[],
                    coverage=dict(catalogSchema="original-authored-sessions/1", ok=True, sessionCount=1,
                                   ruleCount=len(compiled_rules), compiledRules=len(compiled_rules), blockedRules=0))
    compiled["contentSha256"] = digest(encoded(compiled))
    programs = f"{bank}/programs.json"
    install(programs, encoded(compiled))

    declaration_file = route / "route-catalogues.json"
    if not undeclared:
        declaration = json.loads(declaration_file.read_bytes())
        declaration["catalogues"].update(authored_session_catalogues(
            route, MAP, [assets / path for path in (inventory, placements, programs)]))
        if foreign_inventory:
            # Preserve the package's valid hash and exercise the runtime owner check.
            invalid = json.loads((assets / inventory).read_bytes())
            invalid["routes"]["foreign-yard"] = invalid["routes"].pop(MAP)
            install(inventory, encoded(invalid))
            declaration["catalogues"]["authoredSessions"]["sha256"] = paths[inventory]
        write_json(declaration_file, declaration)

    registry = stock / "manifest.json"
    install("manifest.json", registry.read_bytes())
    descriptor = f"{prefix}/surveyor-content.json"
    write_json(assets / descriptor, dict(schema="trainslabz-surveyor-content/1", mapId=MAP, user=971234,
               profiles=[dict(sourceIdentity=PROFILE_KUID, bundle=bundle, runtimeSessionId=PROFILE_ID,
                              profileSha256=dat_sha)], resources=f"{prefix}/surveyor/resources",
               sceneObs=f"{prefix}/native-source/route/mapfile.obs", sceneGround=f"{prefix}/native-source/route/mapfile.gnd",
               sceneTrack=f"{prefix}/native-source/route/mapfile.trk", mapping=f"{prefix}/source_scenery.json",
               assembly=f"{prefix}/scenery_assembly.json",
               files=[dict(path=path, sha256=sha) for path, sha in sorted(paths.items())]))

    plan = root / "authored-plan.json"
    plan_data = json.loads((root / "plan.json").read_bytes())
    plan_data["mapSha256"] = digest((route / "manifest.json").read_bytes())
    plan_data["cataloguesSha256"] = digest(declaration_file.read_bytes())
    plan_data["editorDescriptors"] = {descriptor: digest((assets / descriptor).read_bytes())}
    write_json(plan, plan_data)
    inbox = root / "authored-state" / "UserData" / "editing" / "kuid-inbox" / "prepared-scenes"
    inbox.mkdir(parents=True)
    receipt = prepare(plan, inbox / "miniature-authored")
    if vehicle:
        shutil.copy2(vehicle_package, inbox.parent / vehicle_package.name)
    write_json(root / "authored-source.json", dict(map=MAP, routeKuid=ROUTE_KUID, kuid=PROFILE_KUID,
               session=PROFILE_ID, datSha256=dat_sha, authoredFiles=paths, profileOrigin="workspace-authored-native-v3",
                vehicleKuid=vehicle_kuid, authoredClock=CLOCK_PROPERTIES if vehicle else None,
                authoredDriverSetup=DRIVER_SETUP_KUID if vehicle else None,
               undeclared=undeclared, foreignInventory=foreign_inventory, packaged=receipt))
    return receipt


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path)
    parser.add_argument("--stock", type=Path, required=True)
    controls = parser.add_mutually_exclusive_group()
    controls.add_argument("--undeclared", action="store_true", help="Control that leaves the authored catalogue undeclared")
    controls.add_argument("--foreign-inventory", action="store_true", help="Control with a hash-valid inventory that names the wrong route")
    parser.add_argument("--vehicle-profile", type=Path)
    parser.add_argument("--vehicle", type=Path)
    parser.add_argument("--vehicle-package", type=Path)
    args = parser.parse_args()
    print(json.dumps(build(args.root, args.stock, args.undeclared, args.foreign_inventory,
                           args.vehicle_profile, args.vehicle, args.vehicle_package)))
