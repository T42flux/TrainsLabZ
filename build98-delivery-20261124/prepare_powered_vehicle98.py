"""Prepare a legacy powered traincar and its local binary-config dependencies for Build 98."""

from contextlib import ExitStack
from pathlib import Path, PurePosixPath
import argparse
import json
import math
import os
import re
import struct
import tempfile

from import_local_kuid98 import (MIB, SOURCE_ERRORS, Source, checked_key, chunks, config_key, data_root, file_sha256,
                                 indexed_vehicle_directories, installed_family_conflict, installed_keys,
                                 installed_kuid_families, legacy_index_paths, lock_store, make_source,
                                 prepared_vehicle_dependency_keys, read_prepared_vehicle, reparse, rights_restricted,
                                 safe_member, same_tree, scalar, scan_inputs, vehicle_store_names, write_json)
from import_local_stock98 import reject_link
from prepare_local_pantograph98 import attachment_frames, pantograph_files, select_asset
from prepare_local_vehicle98 import asset_label, digest, gl, levels
from classic_vehicle_materials98 import ClassicVehicleConversion
from build55_crossing_anim import Kin
from build_vehicle_animation_resources74 import skeleton
from chump_read import decode_kuid
from classic_engine_sound98 import pcm_sample
from classic_horn_sound98 import horn_samples
from classic_progressive_mesh98 import validate_progressive_model
from classic_vehicle_numbers98 import check_surfaces, read_fonts
from classic_rigid_influences98 import source_owners


SCHEMA = "trainzlab-local-vehicle-preparation/3"
EU43_SCRIPT_SHA256 = "3dde59b57df9e7c61476a50139088e6624f65d65e16fc4212a2678d0dcda793c"
TRAXX_RED_CORONA = (-3, 10112, 127)
TRAXX_RED_REPLACEMENT = (-25, 761, 127)


def exact_config(blob):
    """Keep native binary32 values instead of the display decoder's decimal rounding."""
    if blob[:4] != b"ACS$" or len(blob) < 16 or struct.unpack_from("<I", blob, 12)[0] != len(blob) - 16:
        raise ValueError("Invalid original CDP config header")

    def read_children(data, depth=0):
        if depth > 32:
            raise ValueError("Original CDP config nesting exceeds the supported depth")
        result = {}
        for name, kind, raw, _ in chunks(data):
            if name in result:
                raise ValueError(f"Duplicate original tag {name}")
            if kind == 0:
                val = read_children(raw, depth + 1)
            elif kind in (1, 2):
                if len(raw) % 4:
                    raise ValueError(f"Invalid numeric original tag {name}")
                val = list(struct.unpack(f"<{len(raw) // 4}{'i' if kind == 1 else 'f'}", raw))
            elif kind == 3:
                val = raw.split(b"\0", 1)[0].decode("utf-8", "replace")
            elif kind == 13 and len(raw) == 8:
                user, content, version = decode_kuid(raw)
                val = {"kuid": f"{user}:{content}", "version": version}
            else:
                val = raw.hex()
            result[name] = val
        return result

    return read_children(blob[16:])


class PreparedSource:
    def __init__(self, source, root, archive_asset=None):
        self.source = source
        self.archive_asset = archive_asset
        source.extract(root)
        self.files = {}
        for path in root.rglob("*"):
            if path.is_file():
                member = path.relative_to(root).as_posix().casefold()
                if path.suffix.lower() in (".tzarc", ".cdp", ".cdp2"):
                    raise ValueError(f"Unsupported nested source member {member}")
                self.files[member] = path
        if "config.chump" not in self.files:
            raise ValueError("Powered preparation requires its original config.chump")
        self.config = exact_config(self.read("config.chump"))
        make_source(source.origin, source.key, self.config, source.extract)

    def read(self, member):
        path = self.files[safe_member(member).as_posix().casefold()]
        if not 0 < path.stat().st_size <= 64 * 1024 * 1024:
            raise ValueError(f"Invalid original member extent {member}")
        return path.read_bytes()

    def provenance(self):
        package = self.source.archive_path or Path(self.source.origin)
        members = {member: {"sha256": file_sha256(path), "bytes": path.stat().st_size}
                   for member, path in sorted(self.files.items())}
        if self.archive_asset is None and self.source.archive_digest is None and package.is_dir():
            tree = json.dumps(members, sort_keys=True, separators=(",", ":")).encode("utf-8")
            return {"sourceKind": "loose", "directory": package.name, "sourceTreeSha256": digest(tree),
                    "kuid": list(self.source.key), "members": members}
        result = {"archive": package.name, "kuid": list(self.source.key), "members": members}
        if self.archive_asset is None:
            result["archiveSha256"] = (self.source.archive_digest() if self.source.archive_digest is not None
                                       else file_sha256(package))
            if self.source.archive_directory is not None:
                result["directory"] = self.source.archive_directory
        else:
            result["directory"] = self.archive_asset.root
            for name, pin in result["members"].items():
                pin["entry"] = self.archive_asset.pins[name]["entry"]
                pin["crc32"] = self.archive_asset.members()[name]["chk"]
        return result


def read_number(cfg, name):
    value = scalar(cfg, name)
    if isinstance(value, bool) or not isinstance(value, (int, float, str)):
        raise ValueError(f"Authored numeric value required for {name}")
    value = float(value)
    if not math.isfinite(value):
        raise ValueError(f"Non-finite original value for {name}")
    return value


def load_sources(inputs, scope, *, output=None):
    known = {}
    errors = []
    skip_directory = Path(os.path.abspath(output)) if output is not None else None
    for source in scan_inputs(inputs, scope, errors, archive_limit=128 * MIB, skip_directory=skip_directory):
        if source.key in known:
            raise ValueError(f"Repeated source asset {asset_label(source.key)}")
        cfg = source.config
        if any(str(scalar(cfg, name, "0")).casefold() not in ("", "0", "false") for name in (
                "payware", "is-payware", "payware-status", "privileges", "drm")) or re.search(
                r"\bpayware\b|\bpaid content\b|\brequires purchase\b",
                str(cfg.get("license", "")), re.I):
            raise ValueError(f"Restricted source asset {asset_label(source.key)}")
        known[source.key] = source
    if errors:
        raise ValueError(errors)
    return known


def resolve(sources, requested, expected_kind, *, legacy_latest=False):
    exact = sources.get(requested)
    if exact is None and requested[2] == 0 and legacy_latest:
        from check_vehicle_import98 import CLASSIC_MAX_BUILD, incompatible_build

        choices = [s for key, s in sources.items() if key[:2] == requested[:2] and s.kind == expected_kind and
                   not incompatible_build(s.config, CLASSIC_MAX_BUILD)]
        if choices:
            exact = max(choices, key=lambda value: value.key[2])
    if exact is None or exact.kind != expected_kind:
        raise ValueError(f"Missing authored {expected_kind} source {asset_label(requested)}")
    if rights_restricted(exact.config):
        raise ValueError(f"Restricted source asset {asset_label(exact.key)}")
    return exact


def engine_data(asset):
    cfg = asset.config
    motor = cfg["motor"]
    data = {"kind": "engine", "source": "original/engine/config.chump",
            "sha256": digest(asset.read("config.chump")),
            "trainz_build": read_number(cfg, "trainz-build") if "trainz-build" in cfg else None}
    for tag in ("maxspeed", "max-accel", "max-decel", "adhesion", "brakeratio",
                "moving-friction-coefficient", "air-drag-coefficient", "surface-area", "axle-count",
                "resistance", "maxvoltage", "throttle-notches", "driving-wheel-weight-ratio", "throttle-adjustment-rate"):
        if tag in motor:
            data[tag.replace("-", "_")] = read_number(motor, tag)
    for tag, field in (("pressure", "pressures"), ("volume", "volumes"), ("flowsize", "flowsizes"),
                       ("mass", "raw_mass")):
        group = cfg.get(tag, {})
        data[field] = {name: read_number(group, name) for name in group}
    for tag in ("throttle-power", "dynamic-brake"):
        data[tag.replace("-", "_")] = {
            notch: sorted((float(speed), read_number(points, speed)) for speed in points)
            for notch, points in cfg.get(tag, {}).items()
        }
    if set(data["throttle_power"]) != {str(i) for i in range(9)}:
        raise ValueError("The powered legacy engine requires all nine authored traction tables")
    return data


def frames(parsed):
    result = {row["name"]: row for row in parsed["attachments"]}
    if len(result) != len(parsed["attachments"]):
        raise ValueError("Duplicate authored attachment name")
    return result


def animation_rows(asset, model, clip, parts, *, parsed=None):
    raw = asset.read(clip)
    kin = Kin(raw)
    original = asset.read(model)
    bones = skeleton(original)
    parents = {part["parent"] for part in parts if part["parent"] is not None}
    source_bones = {bone["name"] for bone in bones}
    if not source_bones and not parents and parsed is not None:
        influence = source_owners(original, parsed["meshes"])
        if influence is not None:
            source_bones, weighted_parents = influence
            parents = set(weighted_parents) - {None}
    if (kin.info["version"] != 100 or kin.info["fps"] <= 0 or len(kin.frames) != kin.info["frames"]
            or not parents or not parents <= source_bones
            or any(not (source_bones if not bones else parents) <= frame.keys() for frame in kin.frames)):
        raise ValueError("Original rigid animation differs from the authored mesh hierarchy")
    return {"animation": clip, "animationSha256": digest(raw), "animationFrames": len(kin.frames),
            "animationFps": kin.info["fps"], "bones": bones}


def read_audio_sample(asset, member, directory):
    return pcm_sample(asset.read(member), member, directory)


def audio_rows(raw, horn_requested, engine_requested):
    horn, engine = raw["hornsound"], raw["enginesound"]
    ids = range(1, 9)
    phases = {"idle": {str(i): f"idle {i}.wav" for i in ids},
              "up": {str(i): f"up {i} - {i+1}.wav" for i in range(1, 8)},
              "down": {str(i): f"down {i} - {i-1}.wav" for i in range(2, 9)}}
    result = {}
    authored_horn = None
    if {"horn.wav", "idle.wav"} <= horn.files.keys():
        result["horn"] = {"requested": list(horn_requested), "kuid": list(horn.source.key),
                          "samples": {name: read_audio_sample(horn, name + ".wav", "hornsound") for name in ("horn", "idle")}}
    else:
        if horn.source.key != horn_requested:
            raise ValueError("Prepared Classic electric HornSoundSpec requires the exact authored provider")
        authored_horn = {"kuid": list(horn.source.key), "samples": horn_samples(horn.config, horn.files, horn.read)}
    result["engine"] = {"requested": list(engine_requested), "kuid": list(engine.source.key),
                        **{phase: {notch: read_audio_sample(engine, path, "enginesound")
                                   for notch, path in entries.items()} for phase, entries in phases.items()}}
    return result, authored_horn


def cabin_rows(cab, body_frames, conversion):
    cfg = cab.config
    if any(tag in cfg for tag in ("script", "class", "soundscript")):
        raise ValueError("This legacy cab requires additional authored handlers")
    if "mesh-table" in cfg:
        table = cfg["mesh-table"]
        default = table.get("default")
        if default is None or set(default) != {"mesh", "auto-create"} or scalar(default, "auto-create") != 1:
            raise ValueError("The legacy cab requires one authored default shell")
        mesh = scalar(default, "mesh")
    else:
        mesh = scalar(cfg, "asset-filename") + ".im"
    path = safe_member(mesh).as_posix()
    parts, shell, sha = conversion.mesh(cab, PurePosixPath("interior"), path, "legacy-cab", False)
    cameras = cfg["cameralist"]
    default = int(read_number(cfg, "cameradefault"))
    if f"camera{default}" not in cameras or any(len(row) not in (3, 4, 5) or
            any(not math.isfinite(value) for value in row) for row in cameras.values()):
        raise ValueError("Invalid authored cab cameras")
    result = {"kuid": list(cab.source.key), "sourceMesh": path, "sourceMeshSha256": sha, "parts": parts,
              "camerasTrainz": cameras, "defaultCamera": default,
              "attachments": [body_frames[key] for key in ("a.cabfront", "a.cabback") if key in body_frames]}
    if "mesh-table" in cfg and len(table) > 1:
        source_frames = frames(shell)
        slots = []
        allowed = {"kind", "mesh", "att", "limits", "angles", "notches", "notchheight",
                   "radius", "mousespeed", "mousemode", "opacity", "auto-create"}
        for name, slot in table.items():
            if name == "default":
                continue
            kind = scalar(slot, "kind", "")
            attachment = scalar(slot, "att")
            opacity = scalar(slot, "opacity", 1)
            if (kind not in ("", "needle", "lever", "light") or set(slot) - allowed or
                    scalar(slot, "auto-create", 1) not in (0, 1) or not 0 <= opacity <= 1 or
                    attachment is not None and attachment.casefold() not in source_frames):
                raise ValueError(f"Unsupported legacy cab slot: {name}")
            member = safe_member(scalar(slot, "mesh")).as_posix()
            projected, _, digest_ = conversion.mesh(cab, PurePosixPath("interior"), member, "legacy-cab/" + name, False)
            slots.append({"name": name, "sourceMesh": member, "sourceMeshSha256": digest_, "parts": projected})
        result["slots"] = slots
    return result


def authored_lamps(body, attachments, white, conversion, red=None):
    cfg = body.config
    raw = body.read("lights.gs")
    if ((scalar(cfg, "script"), scalar(cfg, "class")) != ("lights", "EU43")
            or digest(raw) != EU43_SCRIPT_SHA256):
        raise ValueError("No verified implementation is available for this authored traincar script")
    source = raw.decode("latin-1")
    states = {}
    block = source.split("  void SetLamps(int position, bool facing)", 1)[1].split("  int PosCheck(void)", 1)[0]
    calls = r'SetFXCoronaTexture\("(\d+)", (null|coronawhite|coronared)\);'
    for state, program in re.findall(r"case CAR_(DERAILED|CENTER|FRONT|BACK|SINGLE):(.+?)break;", block, re.S):
        if state in ("DERAILED", "CENTER"):
            branches = {"facing": program, "reversed": program}
        else:
            forward, backward = program.split("} else {")
            branches = {"facing": forward, "reversed": backward}
        for orientation, contents in branches.items():
            rows = re.findall(calls, contents)
            if [int(slot) for slot, _ in rows] != list(range(10)):
                raise ValueError("Incomplete authored EU43 lamp state")
            states[f"{state.lower()}:{orientation}"] = [None if value == "null" else value[6:] for _, value in rows]
    if len(states) != 10:
        raise ValueError("Incomplete authored EU43 direction monitor")
    car_dependencies = cfg["kuid-table"]
    textures = {}
    for alias, model in (("white", white), ("red", red)):
        reference = config_key(car_dependencies[f"corona_{alias}"])
        row = {"kuid": list(reference)}
        if model is not None:
            # The asset must already have the same owner/content as the exact effect.
            obsolete = {config_key(value) for value in model.config.get("obsolete-table", {}).values()}
            if model.source.key[:2] != reference[:2] and reference not in obsolete:
                raise ValueError("Authored corona identity differs")
            filename = scalar(model.config, "asset-filename") + ".texture"
            texture_base = "corona-" + alias
            conversion.files = {path[len(texture_base) + 1:]: file for path, file in conversion.payloads.items()
                                if path.startswith(texture_base + "/")}
            row.update({"kuid": list(model.source.key), "texture": conversion.texture(filename, ""),
                        "requested": list(reference)})
        textures[alias] = row
    effects = []
    for key, effect in cfg["mesh-table"]["default"]["effects"].items():
        att = scalar(effect, "att")
        ref = config_key(effect["texture-kuid"])
        if att not in attachments or scalar(effect, "kind") != "corona":
            raise ValueError("Invalid authored EU43 corona attachment")
        aliases = [alias for alias in textures if config_key(car_dependencies["corona_" + alias]) == ref]
        alias, = aliases
        effects.append({"id": int(key), "texture": alias, "attachment": attachments[att],
                        "directional": read_number(effect, "directional") != 0,
                        "size": read_number(effect, "object-size")})
    return {"script": "lights", "class": "EU43", "scriptSha256": digest(raw), "textures": textures,
            "effects": sorted(effects, key=lambda effect: effect["id"]), "states": states,
            "intervalSeconds": float(re.search(r"Sleep\(([0-9.]+)\)", source)[1]),
            "scriptProperties": ["oto", "left", "right"]}


def prepare(inputs, key, output, red_archive=None, *, allow_passive=False, assets=None, source_records=None,
            source_locator=None):
    reject_link(output.parent)
    reject_link(output)
    with ExitStack() as scope:
        sources = load_sources(inputs, scope, output=output) if source_records is None else source_records
        body_source = resolve(sources, key, "traincar")
        powered = str(scalar(body_source.config, "engine", 0)) == "1"
        if not powered and not allow_passive:
            raise ValueError("The selected traincar is unpowered; use --vehicle to prepare it")
        output.parent.mkdir(parents=True, exist_ok=True)
        work = scope.enter_context(tempfile.TemporaryDirectory(dir=output.parent, prefix=".prepare-powered-vehicle-"))
        stage = Path(work) / "prepared"
        if not body_source.config.get("pantograph"):
            from check_vehicle_import98 import SuppliedVehicleSources
            from prepare_fresh_vehicle98 import STOCK_PHYSICS, prepare as prepare_fresh

            physics = assets / "physics/physics_catalog.json" if assets is not None else STOCK_PHYSICS
            locator = SuppliedVehicleSources(sources) if source_locator is None else source_locator
            manifest = prepare_fresh(key, stage, physics if physics.is_file() else None, source_locator=locator)
            if output.exists():
                if not same_tree(stage, output):
                    raise ValueError("A different prepared vehicle already owns the destination")
            else:
                stage.rename(output)
            return manifest
        if not powered or body_source.config.get("queues"):
            raise ValueError("The electric preparation requires a powered locomotive without vehicle queues")
        original = stage / "original"
        original.mkdir(parents=True)
        body = PreparedSource(body_source, original / "body")
        cfg = body.config
        from prepare_fresh_vehicle98 import bogey_entries

        links = {tag: config_key(cfg[tag]) for tag in ("enginespec", "pantograph", "interior", "enginesound", "hornsound")}
        nested_bogeys = isinstance(cfg.get("bogeys"), dict)
        bogey_mounts = tuple(bogey_entries(cfg))
        if nested_bogeys and len(bogey_mounts) == 1:
            bogey_mounts *= 2
        if len(bogey_mounts) != 2 or not nested_bogeys and any(reversed_ for _, reversed_ in bogey_mounts):
            raise ValueError("Electric preparation requires two authored bogey placements with supported reversal")
        dependencies = cfg.get("kuid-table", {})
        lamp_names = {"corona_white", "corona_red"} & dependencies.keys()
        if lamp_names:
            if len(lamp_names) != 2:
                raise ValueError("The authored electric marker program requires both named corona bindings")
            lamp_refs = {name: config_key(dependencies[name]) for name in lamp_names}
        else:
            lamp_refs = {}
            if {"script", "class", "light", "effects", "soundscript"} & cfg.keys() or any(
                    {"effects", "att", "att-parent", "mesh-asset", "anim"} & slot.keys()
                    for slot in cfg.get("mesh-table", {}).values()):
                raise ValueError("Electric preparation needs a receiver for additional authored light or script effects")
        references = {config_key(value) for value in dependencies.values()}
        if references != {*links.values(), *(requested for requested, _ in bogey_mounts),
                          *lamp_refs.values()} or cfg.get("optional-kuid-table"):
            raise ValueError("The powered traincar has additional authored dependencies")
        roles = {
            "engine": (links["enginespec"], "engine"), "interior": (links["interior"], "interior"),
            "pantograph": (links["pantograph"], "pantograph"), "enginesound": (links["enginesound"], "enginesound"),
            "hornsound": (links["hornsound"], "hornsound"), "bogey-0": (bogey_mounts[0][0], "bogey"),
        }
        if lamp_refs:
            red_ref = lamp_refs["corona_red"]
            roles["corona-white"] = (lamp_refs["corona_white"], "texture")
            if red_ref in sources:
                roles["corona-red"] = (red_ref, "texture")
            elif red_archive is None or red_ref != TRAXX_RED_CORONA:
                raise ValueError("Missing original corona " + asset_label(red_ref))
        raw = {"body": body}
        for role, (requested, kind) in roles.items():
            source = resolve(sources, requested, kind, legacy_latest=role in ("hornsound", "bogey-0"))
            raw[role] = PreparedSource(source, original / role)
        if lamp_refs and "corona-red" not in raw:
            if reparse(red_archive) or not red_archive.is_file() or red_archive.suffix.lower() != ".ja":
                raise ValueError("Expected a regular local original archive for the red corona")
            archive_asset, meta = select_asset(scope, red_archive, TRAXX_RED_REPLACEMENT)
            if meta.kind != "texture" or red_ref not in {config_key(value) for value in meta.config["obsolete-table"].values()}:
                raise ValueError("The replacement corona does not obsolete the authored exact source")
            red_source = Source(str(red_archive), meta.key, meta.config, archive_asset.unpack)
            raw["corona-red"] = PreparedSource(red_source, original / "corona-red", archive_asset)
        shared_bogey = bogey_mounts[0][0] == bogey_mounts[1][0]
        if not shared_bogey:
            raw["bogey-1"] = PreparedSource(resolve(sources, bogey_mounts[1][0], "bogey", legacy_latest=True),
                                            original / "bogey-1")
        pant = raw["pantograph"]
        pant_mesh, pant_clip, pant_recipe = pantograph_files(pant.config)
        if not lamp_refs and pant_mesh.casefold().endswith(".pm"):
            validate_progressive_model(pant.read(pant_mesh), pant_mesh, required=True)
        conversion = ClassicVehicleConversion(original)
        table = cfg["mesh-table"]
        if set(table) - {"default", "shadow"} or scalar(table["default"], "auto-create") != 1:
            raise ValueError("Unsupported powered mesh table")
        body_levels, lod = levels(body, table["default"]["mesh"])
        levels_out = []
        fixed_mounts = None
        font_count = None
        digit_surfaces = 0
        for threshold, mesh in body_levels:
            parts, parsed, sha = conversion.mesh(body, PurePosixPath("body"), mesh, "powered-body/" + mesh, False)
            if not levels_out:
                font_count = read_fonts(body, conversion)
            if font_count is not None:
                digit_surfaces += check_surfaces(parsed, font_count)
            mounts = attachment_frames(parsed)
            if fixed_mounts is not None and mounts != fixed_mounts:
                raise ValueError("Pantograph attachment frames change across authored body LODs")
            fixed_mounts = mounts
            levels_out.append({"threshold": threshold, "source": mesh, "sourceMeshSha256": sha, "parts": parts})
        if font_count is not None and not digit_surfaces:
            raise ValueError("Classic TrainCar fonts have no authored body digit surfaces")
        body_frames = frames(parsed)
        front, rear = -body_frames["a.limfront"]["position"][1], body_frames["a.limback"]["position"][1]
        mass = read_number(cfg, "mass")
        if min(front, rear, mass) <= 0:
            raise ValueError("Positive authored mass and coupler distances are required")
        bogeys = []
        for i, (requested, reversed_) in enumerate(bogey_mounts):
            directory = "bogey-0" if i == 0 or shared_bogey else "bogey-1"
            bogey = raw[directory]
            cfg_bogey = bogey.config
            table_bogey = cfg_bogey["mesh-table"]
            if set(table_bogey) - {"default", "shadow"} or scalar(table_bogey["default"], "auto-create") != 1:
                raise ValueError("Unsupported powered bogey mesh table")
            name = table_bogey["default"]["mesh"]
            # Preserve separate catalogue occurrence names; the original dependency bytes stay shared.
            meshes, bogey_model, sha = conversion.mesh(bogey, PurePosixPath(directory), name, f"powered-bogey/{i}", True)
            contact = body_frames[f"a.bog{i}"]
            ground = [point["position"] for point in bogey_model["attachments"] if re.fullmatch(r"a\.ground\d+", point["name"])]
            bogeys.append({"requested": list(requested), "source": list(bogey.source.key), "sourceDirectory": directory,
                           "attachmentGl": gl(contact["position"]), "orientationTrainz": contact["orientation"],
                           "sourceMesh": name, "sourceMeshSha256": sha, "parts": meshes, "groundTrainz": ground,
                           "directDrive": int(scalar(cfg_bogey, "direct-drive", 0)),
                           "animationDistanceM": read_number(cfg_bogey, "animdist"),
                           **animation_rows(bogey, name, "anim.kin", meshes, parsed=bogey_model)})
            if nested_bogeys and reversed_ is not None:
                bogeys[-1]["reversed"] = reversed_
        pant_parts, _, pant_sha = conversion.mesh(pant, PurePosixPath("pantograph"), pant_mesh,
                                                   "powered-pantograph", True)
        pantograph = {"kuid": list(links["pantograph"]), "sourceMesh": pant_mesh, "sourceMeshSha256": pant_sha,
                      "sourceRecipe": pant_recipe, "parts": pant_parts, "attachments": fixed_mounts,
                      **animation_rows(pant, pant_mesh, pant_clip, pant_parts)}
        engine = engine_data(raw["engine"])
        cab = cabin_rows(raw["interior"], body_frames, conversion)
        lamps = authored_lamps(body, body_frames, raw["corona-white"], conversion, raw["corona-red"]) if lamp_refs else None
        audio, authored_horn = audio_rows(raw, links["hornsound"], links["enginesound"])
        conversion.mesh_file(stage / "meshes.bin")
        texture_root = stage / "textures"
        texture_root.mkdir()
        for name, png in conversion.images.items():
            (texture_root / name).write_bytes(png)
        manifest = {
            "schema": SCHEMA, "kuid": list(key), "name": scalar(cfg, "username"), "massKg": mass,
            "origin": scalar(cfg, "origin", ""), "company": scalar(cfg, "company", ""), "description": scalar(cfg, "description", ""),
            "powered": True, "nativePlacement": "queue-free-electric/1",
            "enginespec": list(links["enginespec"]), "engineConfigSha256": engine["sha256"],
            "engineData": engine, "materials": conversion.materials, "meshesSha256": file_sha256(stage / "meshes.bin"),
            "bodyLevels": levels_out, "lod": lod, "frontCouplerM": front, "rearCouplerM": rear,
            "sourceShadow": scalar(table.get("shadow", {}), "mesh"), "bodyAttachments": list(body_frames.values()),
            "bogeys": bogeys, "pantograph": pantograph, "cab": cab,
            **({"lamps": lamps} if lamps is not None else {}), "audio": audio,
            "sources": {role: resource.provenance() for role, resource in raw.items()}
        }
        if conversion.bump_bank:
            (stage / "bump_tangents.bin").write_bytes(conversion.bump_bank)
            manifest["bumpTangentsSha256"] = digest(conversion.bump_bank)
        if authored_horn is not None:
            manifest["hornSound"] = authored_horn
        write_json(stage / "vehicle.json", manifest)
        if output.exists():
            if not same_tree(stage, output):
                raise ValueError("A different prepared vehicle already owns the destination")
        else:
            stage.rename(output)
        return manifest


def install(inputs, key, state, red_archive=None, *, allow_passive=False, assets=None):
    leaf = f"{key[0]}-{key[1]}-{key[2]}"
    user_data = data_root(state)
    local = user_data / "local"
    output = local / "vehicles" / leaf
    reject_link(local)
    local.mkdir(parents=True, exist_ok=True)
    builtin = installed_keys(assets) if assets is not None else set()
    with lock_store(local):
        active_path = user_data / "assets-index.json"
        active = json.loads(active_path.read_bytes()) if active_path.is_file() else None
        indexes = [] if active is None else [active]
        for path in legacy_index_paths(state, user_data, include_legacy=True):
            if path.is_file():
                indexes.append(json.loads(path.read_bytes()))
        prepared = prepared_vehicle_dependency_keys(user_data, active)
        families = installed_kuid_families(builtin, indexes, prepared)
        if conflict := installed_family_conflict(key, True, families, vehicle_store_names(local)):
            raise ValueError(conflict)
        if active is not None and (indexed := indexed_vehicle_directories(user_data, active).get(key)) is not None:
            reject_link(indexed.parent)
            read_prepared_vehicle(indexed)
            output = indexed
        return prepare(inputs, key, output, red_archive, allow_passive=allow_passive, assets=assets), output


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", "--cdp", type=Path, action="append", required=True, help="Original loose folder, CDP/CDP2 or compatible JA")
    parser.add_argument("--red-corona-archive", type=Path, help="Local ts12h.ja with exact legacy red-corona successor")
    parser.add_argument("--vehicle", required=True)
    destination = parser.add_mutually_exclusive_group(required=True)
    destination.add_argument("--out", type=Path)
    destination.add_argument("--state-dir", type=Path)
    args = parser.parse_args()
    try:
        key = checked_key(*map(int, args.vehicle.split(":")))
        leaf = f"{key[0]}-{key[1]}-{key[2]}"
        if args.state_dir is not None:
            row, output = install(args.source, key, args.state_dir, args.red_corona_archive)
        else:
            output = args.out
            if output.name != leaf:
                raise ValueError(f"Use {leaf} as the prepared vehicle directory name")
            row = prepare(args.source, key, output, args.red_corona_archive)
    except SOURCE_ERRORS as error:
        parser.exit(2, f"Powered vehicle preparation failed: {error}\n")
    print(json.dumps({"kuid": row["kuid"], "name": row["name"], "manifest": str(output / "vehicle.json"),
                      "sourceBodies": len(row["bodyLevels"]),
                      "pantographMounts": len(row.get("pantograph", {}).get("attachments", []))}))


if __name__ == "__main__":
    main()
