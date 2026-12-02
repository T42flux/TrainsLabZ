"""Prepare a passive traincar or basic diesel as a donor-free local vehicle package (nativePlacement "queue-free/1").

The package has the prepare_local_vehicle98.py layout (meshes.bin, textures/, original/<role>/, vehicle.json schema
/2) with two differences:

- No donor train bank. The engine writes the car's fresh native record from its own traincar and enginespec configs
  (PreparedFreshNativeStock98, supplier fresh_native_placement98.py; checked against ten original ANG1 records,
  VEHICLE-IMPORT98.md).
- Sources come from CDPs, JAs or KUID folders. They are located through the wq.py index (check_vehicle_import98.Locator),
  so only the archives that hold the car and its dependencies are opened, and they are read with the powered
  preparer's exact binary-config reader. A request whose exact revision is absent uses the highest installed revision
  of the same asset (the Classic rule), and the receipt records it.

Bogeys follow the original converter (ANG1 0x8e5590), which turns bogey, bogey-r, bogey-1, bogey-1-r, ... into
numbered "bogeys" entries in that order. A single entry goes on every a.bogN point, as on the 99 stock cars that
declare one "bogey" tag and the port's stock catalogue; otherwise entry i goes on a.bog<i>. Reversed entries and any
other count are refused until traced.

Scope: unpowered traincars and basic diesels with static or animated trucks. Passive cars support empty and
initially loaded queues with one accepted Product each. A basic diesel uses its powered Engine's nine-notch
traction table and may declare an exact Classic ramping style 0 EngineSoundSpec and a one-shot or two-part
HornSoundSpec with an optional bell. Other sound types, scripted receivers, cabs and extra mesh slots require
separate support. Each refusal identifies the unsupported source data.

  python -B prepare_fresh_vehicle98.py --vehicle 58422:10107:5 --out <UserData>/local/vehicles/58422-10107-5
"""

import argparse
from contextlib import ExitStack
from hashlib import sha256
import json
import math
from pathlib import Path, PurePosixPath
import re
import shutil
import struct
import sys
import tempfile

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

from check_vehicle_import98 import (  # noqa: E402
    CLASSIC_MAX_BUILD, Locator, authored_product_queue, basic_diesel_body_gaps, basic_diesel_engine_gaps,
    declared_reference, kuid_of, parse_full_kuid, queue_instance_meshes, safe, truthy, validate_queue_product,
)
from import_local_kuid98 import SOURCE_ERRORS, checked_key, file_sha256, label, rights_restricted, safe_member, scalar, write_json  # noqa: E402
from classic_vehicle_materials98 import ClassicVehicleConversion  # noqa: E402
from classic_engine_sound98 import ramping_samples  # noqa: E402
from classic_horn_sound98 import horn_samples  # noqa: E402
from prepare_local_vehicle98 import gl, levels  # noqa: E402
from prepare_powered_vehicle98 import PreparedSource  # noqa: E402

STOCK_PHYSICS = HERE.parent / "TrainsLabZ/artifacts/build93-validation-20261109/stage-r98-528/TrainzResources/physics/physics_catalog.json"
PASSIVE_REFUSALS = ("script", "class", "interior", "hornsound", "enginesound", "light")


def digest(data):
    return sha256(data).hexdigest()


class SourceAsset:
    """The read/pins/unpack surface WagonConversion expects, over an exact PreparedSource."""

    def __init__(self, prepared):
        self.prepared = prepared
        self.pins = {}

    def read(self, member):
        data = self.prepared.read(member)
        self.pins[safe_member(member).as_posix().casefold()] = {"sha256": digest(data), "bytes": len(data)}
        return data

    def unpack(self, root):
        total = 0
        for member, path in sorted(self.prepared.files.items()):
            if member.endswith(".tzarc"):
                continue
            total += path.stat().st_size
            if total > 128 * 1024 * 1024:
                raise ValueError("Original model payload is too large")
            target = root / member
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(path, target)


def mesh_slots(cfg, original):
    """The asset's mesh table, or the Classic asset-filename default when it has none."""
    table = cfg.get("mesh-table")
    if isinstance(table, dict) and table:
        return table
    stem = scalar(cfg, "asset-filename", None)
    if not stem:
        raise ValueError("The asset has neither a mesh-table nor an asset-filename")
    stem = safe_member(stem).as_posix().casefold()
    # Classic TrainCars can store the implicit body in a sibling <stem>_body directory.
    candidates = (stem, f"{stem}_body/{stem}_body") if scalar(cfg, "kind") == "traincar" else (stem,)
    matches = [root + ext for root in candidates for ext in (".im", ".pm") if root + ext in original.files]
    if len(matches) != 1:
        raise ValueError("The Classic asset-filename does not select one original body or model member")
    return {"default": {"mesh": matches[0], "auto-create": [1]}}


def bogey_entries(cfg):
    """Bogey requests in the original converter's order, as (requested KUID, reversed)."""
    declared = {kuid_of(value) for value in (cfg.get("kuid-table") or {}).values()} - {None}

    def resolve(field, value):
        if (key := declared_reference(value, declared)) is None:
            raise ValueError(f"{field} has no unique full KUID in its original dependency table")
        return key

    container = cfg.get("bogeys")
    if isinstance(container, dict):
        rows = []
        for name in sorted(container, key=lambda value: int(value) if str(value).isdigit() else 1 << 30):
            entry = container[name]
            value = entry.get("bogey-kuid", entry.get("bogey")) if isinstance(entry, dict) else None
            key = resolve(f"bogeys.{name}", value)
            reversal = None
            if "reversed" in entry:
                flag = scalar(entry, "reversed")
                if type(flag) not in (int, float) or flag not in (0, 1):
                    raise ValueError(f"bogeys.{name} needs an authored binary reversed value")
                reversal = int(flag)
            rows.append((key, reversal))
        if any(flag is not None for _, flag in rows) and set(container) != {str(i) for i in range(len(rows))}:
            raise ValueError("Authored bogey reversal requires ordinal placements")
        return rows

    rows = []
    for field, reversed_ in (("bogey", False), ("bogey-r", True)):
        if field in cfg:
            rows.append((resolve(field, cfg[field]), reversed_))
    index = 1
    while True:
        found = False
        for field, reversed_ in ((f"bogey-{index}", False), (f"bogey-{index}-r", True)):
            if field in cfg:
                rows.append((resolve(field, cfg[field]), reversed_))
                found = True
        if not found:
            return rows
        index += 1


def saved_queue_variants(raw, capacity, product, category, mesh_count):
    """Validate the original v100 singleton instance inventory wire, including its occupied slot choices."""
    if not 56 <= len(raw) <= 72 + capacity:
        raise ValueError("saved Queue100 frame has an invalid byte extent")
    quantity, = struct.unpack_from("<I", raw, 12)
    if quantity > capacity:
        raise ValueError("saved Queue100 quantity exceeds its authored attachment capacity")

    def key(value):
        user, content, revision = value
        return content, (revision << 25) | (user & 0x1FFFFFF)

    wire = struct.pack("<5I", 100, 0, capacity, quantity, int(quantity != 0))
    if quantity:
        wire += struct.pack("<4I", *key(product), quantity, 0)
    offset = len(wire) + 4
    choices = raw[offset:offset + quantity]
    if len(choices) != quantity or any(not 1 <= choice <= min(mesh_count, 254) + 1 for choice in choices):
        raise ValueError("saved Queue100 has a variant outside its authored item-mesh table")
    wire += struct.pack("<I", quantity) + choices
    wire += struct.pack("<8I", 0, *(key(category) if quantity else (0xffffffff, 0xffffffff)), 0, 1, *key(product), 0)
    if wire != raw:
        raise ValueError("saved Queue100 differs from the authored Product, category, attachment offsets or filters")
    return choices


def prepare(vehicle, output, stock_physics=STOCK_PHYSICS, product_bindings=None, engine_providers=(), queue_states=None,
            *, source_locator=None):
    from build55_crossing_anim import Kin
    from build_vehicle_animation_resources74 import skeleton

    if output.exists():
        raise FileExistsError(f"{output} exists; choose a fresh package folder")
    engines = json.loads(stock_physics.read_bytes())["engines"] if stock_physics is not None else {}
    receipt = {"vehicle": label(vehicle), "resolutions": {}}
    output.parent.mkdir(parents=True, exist_ok=True)
    with ExitStack() as scope, tempfile.TemporaryDirectory(dir=output.parent, prefix=".fresh-vehicle-") as scratch:
        locator = Locator(scope) if source_locator is None else source_locator
        engines_by_request = dict(getattr(locator, "engine_obsoletes", {}))
        for key, providers in locator.obsolete_bindings(engine_providers).items():
            engines_by_request[key] = engines_by_request.get(key, {}) | providers
        obsolete_by_kind = {"engine": engines_by_request, "product": getattr(locator, "product_obsoletes", {})}
        scratch = Path(scratch)

        def source(role, key, kind):
            if kind in obsolete_by_kind:
                found, how, where = locator.resolve_dependency(key, obsolete_by_kind[kind])
            else:
                found, how, where = locator.resolve(key, maximum_build=CLASSIC_MAX_BUILD)
            if found is None:
                detail = how
                if how == "missing":
                    detail = "was not found in the supplied sources" if source_locator is not None else "is in no indexed source"
                raise ValueError(f"{role} {label(key)} {detail}")
            prepared = PreparedSource(found, scratch / role)
            if str(scalar(prepared.config, "kind", "")).lower() != kind:
                raise ValueError(f"{role} {label(found.key)} is a {scalar(prepared.config, 'kind', '')}, not {kind}")
            if rights_restricted(prepared.config):
                raise ValueError(f"Rights-restricted source: {label(found.key)}")
            receipt["resolutions"][role] = {"requested": label(key), "provider": label(found.key), "rule": how,
                                            "source": where}
            return SourceAsset(prepared), prepared.config, found.key, prepared

        body, cfg, body_key, body_prepared = source("body", vehicle, "traincar")
        if body_key != vehicle:
            raise ValueError(f"The traincar resolved to {label(body_key)}, not the requested {label(vehicle)}")
        diesel = float(scalar(cfg, "engine", 0) or 0) != 0
        if diesel:
            if gaps := basic_diesel_body_gaps(cfg):
                raise ValueError("Basic diesel admission: " + "; ".join(gaps))
        else:
            refused = [field for field in PASSIVE_REFUSALS if truthy(safe(cfg, field, ""))]
            if truthy(safe(cfg, "pantograph", 0)):
                refused.append("pantograph")
            if refused:
                raise ValueError("Needs support beyond a passive car: " + ", ".join(refused))
        source_queues = cfg.get("queues", {})
        if "queues" in cfg and (not isinstance(source_queues, dict) or not source_queues):
            raise ValueError("Original train queues are not a nonempty typed configuration container")
        saved_states = queue_states or {}
        if unknown := set(saved_states) - source_queues.keys():
            raise ValueError("Saved Queue100 frame does not name an original queue: " + ", ".join(sorted(unknown)))
        choices = product_bindings or {}
        queue_rows, queue_sources, queue_models, queue_references, queue_frames = [], {}, {}, set(), {}
        for name, queue in source_queues.items():
            try:
                reference, capacity, quantity, explicit_filter, attachments = authored_product_queue(queue)
            except ValueError as error:
                raise ValueError(f"{name} {error}") from error
            role = f"product-{len(queue_rows)}"
            binding = choices.get(label(reference))
            requested = tuple(map(int, binding["provider"].split(":"))) if binding else reference
            product, product_cfg, physical, owner = source(role, requested, "product")
            if binding and (physical != requested or digest(product.read("config.chump")) != binding["configSha256"]):
                raise ValueError(f"Approved Product config differs from its original resolver selection for {label(reference)}")
            try:
                validate_queue_product(product_cfg, reference, physical)
                instance_meshes = queue_instance_meshes(product_cfg, explicit_filter, attachments, capacity)
            except ValueError as error:
                raise ValueError(f"{name} {label(physical)}: {error}") from error
            queue_sources[role] = product, owner
            if instance_meshes:
                queue_models[role] = instance_meshes
            queue_references.add(reference)
            prepared_queue = dict(name=name, capacity=capacity, requested=list(reference), provider=list(physical))
            if attachments:
                prepared_queue["attachmentPoints"] = attachments
            if quantity:
                prepared_queue["initialCount"] = quantity
            saved = saved_states.get(name)
            if saved is not None and len(instance_meshes) < 2:
                raise ValueError(f"{name} saved Queue100 input requires a multi-variant rigid Product")
            effective_count = quantity
            category = None
            if saved is not None:
                with saved.open("rb") as stream:
                    frame = stream.read(73 + capacity)
                if not 56 <= len(frame) <= 72 + capacity:
                    raise ValueError(f"{name} saved Queue100 frame has an invalid byte extent")
                effective_count, = struct.unpack_from("<I", frame, 12)
            if effective_count:
                category = kuid_of(product_cfg.get("product-category"))
                if category is None:
                    raise ValueError(f"{name} initial Product omits its authored category")
                category_role = f"product-category-{len(queue_rows)}"
                category_asset, _, category_key, category_owner = source(category_role, category, "product-category")
                if category_key != category:
                    raise ValueError(f"{name} requires the exact original Product category {label(category)}")
                queue_sources[category_role] = category_asset, category_owner
                prepared_queue["activeCategory"] = list(category)
            if saved is not None:
                try:
                    saved_queue_variants(frame, capacity, physical, category, len(instance_meshes))
                except ValueError as error:
                    raise ValueError(f"{name} {error}") from error
                queue_frames[len(queue_rows)] = frame
                prepared_queue["savedQueueSha256"] = digest(frame)
            queue_rows.append(prepared_queue)
        slots = mesh_slots(cfg, body_prepared)
        if set(slots) - {"default", "shadow"} or int(float(scalar(slots.get("default", {}), "auto-create", 0) or 0)) != 1:
            raise ValueError("Extra or animated mesh slots are step 3 of VEHICLE-IMPORT98.md")
        mass = float(scalar(cfg, "mass"))
        if not math.isfinite(mass) or mass <= 0:
            raise ValueError("Positive authored vehicle mass is required")

        engine_ref = kuid_of(cfg.get("enginespec"))
        if engine_ref is None:
            raise ValueError("The traincar names no enginespec")
        engine, engine_cfg, engine_key, engine_prepared = source("engine", engine_ref, "engine")
        if diesel:
            if engine_key != engine_ref:
                raise ValueError("Basic diesel admission requires the exact authored enginespec")
            if gaps := basic_diesel_engine_gaps(engine_cfg):
                raise ValueError("Basic diesel admission: " + "; ".join(gaps))
        stock_engine = engines.get(f"{engine_key[0]}:{engine_key[1]}")
        engine_sha = digest(engine.read("config.chump"))
        aliases = engine_cfg.get("obsolete-table", {})
        if engine_key != engine_ref and (
                not isinstance(aliases, dict) or engine_ref not in {kuid_of(value) for value in aliases.values()}):
            raise ValueError(f"Enginespec {label(engine_key)} omits the authored obsolete binding for {label(engine_ref)}")
        prepared_engine = engine_key != engine_ref or stock_engine is None or stock_engine.get("sha256") != engine_sha
        sound_ref = None
        diesel_sound = None
        if diesel and "enginesound" in cfg:
            sound_ref = kuid_of(cfg["enginesound"])
            if sound_ref is None:
                raise ValueError("The authored enginesound is not an exact KUID")
            sound, sound_cfg, sound_key, sound_prepared = source("enginesound", sound_ref, "enginesound")
            if sound_key != sound_ref:
                raise ValueError("Basic diesel admission requires the exact authored enginesound")
            diesel_sound = {"kuid": list(sound_key), "samples": ramping_samples(sound_cfg, sound_prepared.files, sound.read)}
        horn_ref = None
        horn_sound = None
        if diesel and "hornsound" in cfg:
            horn_ref = kuid_of(cfg["hornsound"])
            if horn_ref is None:
                raise ValueError("The authored hornsound is not an exact KUID")
            horn, horn_cfg, horn_key, horn_prepared = source("hornsound", horn_ref, "hornsound")
            if horn_key != horn_ref:
                raise ValueError("Basic diesel admission requires the exact authored hornsound")
            horn_sound = {"kuid": list(horn_key), "samples": horn_samples(horn_cfg, horn_prepared.files, horn.read)}

        entries = bogey_entries(cfg)
        if not entries:
            raise ValueError("The traincar declares no bogeys")
        nested_bogeys = isinstance(cfg.get("bogeys"), dict)
        if not nested_bogeys and any(reversed_ for _, reversed_ in entries):
            raise ValueError("Legacy reversed bogey tags require a separate prepared receiver")
        table = cfg.get("kuid-table") or {}
        declared = {kuid_of(value) for value in (table.values() if isinstance(table, dict) else [])} - {None}
        icons = {kuid_of(value) for field, value in cfg.items()
                 if field.startswith("icon") and field[4:].isdigit()} - {None}
        declared_extra = declared - {key for key, _ in entries} - {engine_ref} - queue_references - icons
        declared_extra -= {sound_ref, horn_ref}
        if declared_extra:
            raise ValueError("The traincar declares dependencies beyond its bogeys and enginespec: " +
                             ", ".join(label(key) for key in sorted(declared_extra)))

        stage = scratch / "prepared"
        raw = stage / "original"
        stage.mkdir()
        if queue_frames:
            frames = raw / "queue-state"
            frames.mkdir(parents=True)
            for ordinal, frame in queue_frames.items():
                (frames / f"{ordinal}.bin").write_bytes(frame)
        body.unpack(raw / "body")
        engine.unpack(raw / "engine")
        if diesel_sound is not None:
            sound.unpack(raw / "enginesound")
        if horn_sound is not None:
            horn.unpack(raw / "hornsound")
        for role, (product, owner) in queue_sources.items():
            icon_declared = scalar(owner.config, "kind", "") == "product" and "icon-texture" in owner.config
            if role in queue_models or icon_declared:
                product.read("config.chump")
                product.unpack(raw / role)
                if icon_declared:
                    icon = scalar(owner.config, "icon-texture", "")
                    if not isinstance(icon, str) or not icon.strip():
                        raise ValueError(f"Invalid authored Classic Product icon-texture: {label(owner.key)}")
                    images = ClassicVehicleConversion(raw / role)
                    member = images.relative(icon)
                    if member not in images.files and member.endswith(".texture"):
                        member += ".txt"
                    if member not in images.files:
                        raise ValueError(f"Missing authored Classic Product icon-texture: {icon}")
                    if not member.endswith((".bmp", ".png", ".tga", ".texture", ".texture.txt")):
                        raise ValueError(f"Unsupported Classic Product icon encoding: {icon}")
                    image = images.read_image(member, ground=True)
                    if not all(1 <= dimension <= 4096 for dimension in image.size):
                        raise ValueError(f"Classic Product icon exceeds portable dimensions: {icon}")
            else:
                member = raw / role / "config.chump"
                member.parent.mkdir()
                member.write_bytes(product.read("config.chump"))
        cv_entries = []
        body_levels, lod = levels(body, slots["default"]["mesh"])
        bogey_sources = {}
        for index, (requested, _) in enumerate(entries):
            bogey_sources[index] = source(f"bogey-{index}", requested, "bogey")

        # Attachment points come from the converted body; convert after unpacking every role used.
        mounts = []
        cv = None
        body_attachments = None
        levels_out = []
        unpacked = set()

        def ensure_unpacked(index):
            if index not in unpacked:
                bogey_sources[index][0].unpack(raw / f"bogey-{index}")
                unpacked.add(index)

        # Probe the body attachments first with a throwaway conversion of the top level.
        probe = ClassicVehicleConversion(raw)
        _, parsed, _ = probe.mesh(body, PurePosixPath("body"), body_levels[-1][1], f"{label(vehicle)}/probe", False)
        names = {value["name"] for value in parsed["attachments"]}
        count = 0
        while f"a.bog{count}" in names:
            count += 1
        if count == 0:
            raise ValueError("The body mesh has no a.bog0 attachment")
        if len(entries) == 1:
            mounts = [0] * count
        elif len(entries) == count:
            mounts = list(range(count))
        else:
            raise ValueError(f"{len(entries)} bogey entries for {count} a.bogN points; this case is not traced")
        for index in sorted(set(mounts)):
            ensure_unpacked(index)
        # A shared bogey is mounted at several points; give each mount its own role folder so meshes and pins stay
        # per mount, as the /2 loader reads them.
        for point, index in enumerate(mounts):
            if point != index:
                shutil.copytree(raw / f"bogey-{index}", raw / f"bogey-{point}")

        cv = ClassicVehicleConversion(raw)
        for threshold, ref in body_levels:
            parts, parsed, model_sha = cv.mesh(body, PurePosixPath("body"), ref, f"{label(vehicle)}/body/{ref}", False)
            levels_out.append({"threshold": threshold, "sourceMeshSha256": model_sha, "source": ref, "parts": parts})
            body_attachments = {value["name"]: value for value in parsed["attachments"]}
        for queue in queue_rows:
            missing = [name for name in queue.get("attachmentPoints", []) if name not in body_attachments]
            if missing:
                raise ValueError(f"{queue['name']} requires original body attachment points: {', '.join(missing)}")
        if not all(name in body_attachments for name in ("a.limfront", "a.limback")):
            raise ValueError("Missing original coupler attachment")
        bogeys = []
        for point, index in enumerate(mounts):
            asset, bogey_cfg, bound_key, _ = bogey_sources[index]
            bogey_table = mesh_slots(bogey_cfg, bogey_sources[index][3])
            if set(bogey_table) - {"default", "shadow"} or int(float(scalar(bogey_table["default"], "auto-create", 0) or 0)) != 1:
                raise ValueError("Additional bogey mesh slots require their own bindings")
            model_path = bogey_table["default"]["mesh"]
            if model_path.casefold().endswith(".lm"):
                raise ValueError(f"Bogey {label(bound_key)} requires authored LOD support for {model_path}")
            parts, bogey_mesh, model_sha = cv.mesh(asset, PurePosixPath(f"bogey-{point}"), model_path,
                                                   f"{label(vehicle)}/bogey/{point}", True)
            contacts = {value["name"]: value["position"] for value in bogey_mesh["attachments"]}
            ground = []
            while f"a.ground{len(ground)}" in contacts:
                ground.append(contacts[f"a.ground{len(ground)}"])
            bound_bones = {part["parent"] for part in parts if part["parent"] is not None}
            if "anim.kin" in asset.prepared.files:
                kin = Kin(asset.read("anim.kin"))
                distance = float(scalar(bogey_cfg, "animdist"))
                if not math.isfinite(distance) or distance <= 0 or not kin.frames:
                    raise ValueError("Original bogey animation needs a positive source distance and frames")
                if any(not bound_bones.issubset(frame) for frame in kin.frames):
                    raise ValueError("A rendered bogey bone is missing from the authored animation")
                clip = dict(animation="anim.kin", animationDistanceM=distance, animationFrames=len(kin.frames),
                            animationSha256=asset.pins["anim.kin"]["sha256"])
            else:
                if any(slot.get("anim") or slot.get("animation") for slot in bogey_table.values() if isinstance(slot, dict)):
                    raise ValueError("The bogey names an animation absent from its supported source members")
                clip = dict(animation=None, animationDistanceM=0, animationFrames=0, animationSha256=None)
            attachment = body_attachments[f"a.bog{point}"]
            bogeys.append({"requested": list(entries[index][0]), "source": list(bound_key),
                           "attachmentGl": gl(attachment["position"]), "orientationTrainz": attachment["orientation"],
                           "sourceMesh": model_path, "sourceMeshSha256": model_sha,
                           "bones": skeleton(asset.read(model_path)), "groundTrainz": ground,
                           "parts": parts, "animation": clip["animation"],
                           "directDrive": int(float(scalar(bogey_cfg, "direct-drive", 0) or 0)),
                           "animationDistanceM": clip["animationDistanceM"], "animationFrames": clip["animationFrames"],
                           "animationSha256": clip["animationSha256"]})
            if nested_bogeys and entries[index][1] is not None:
                bogeys[-1]["reversed"] = entries[index][1]
        front = gl(body_attachments["a.limfront"]["position"])
        rear = gl(body_attachments["a.limback"]["position"])
        if front[2] <= 0 or rear[2] >= 0:
            raise ValueError("Original coupler distances do not straddle the body origin")
        for ordinal, queue in enumerate(queue_rows):
            role = f"product-{ordinal}"
            if role not in queue_models:
                continue
            product, _ = queue_sources[role]
            meshes = []
            for slot, mesh in queue_models[role]:
                if mesh not in product.prepared.files or skeleton(product.read(mesh)):
                    raise ValueError(f"{queue['name']} item-mesh {slot} requires an existing rigid Product mesh without a skeleton")
                parts, model, source_sha = cv.mesh(product, PurePosixPath(role), mesh, f"{label(vehicle)}/{role}/{slot}", False)
                if not parts or model["attachments"] or any(part["parent"] is not None for part in parts):
                    raise ValueError(f"{queue['name']} item-mesh {slot} requires a rigid Product mesh without nested model owners")
                meshes.append(dict(slot=slot, source=mesh, sourceMeshSha256=source_sha, parts=parts))
            if len(meshes) == 1:
                del meshes[0]["slot"]
                queue["instanceMesh"] = meshes[0]
            else:
                queue["instanceMeshes"] = meshes
        cv.mesh_file(stage / "meshes.bin")
        (stage / "textures").mkdir()
        for name, image in cv.images.items():
            (stage / "textures" / name).write_bytes(image)
        sources = {"body": body_prepared.provenance(), "engine": engine_prepared.provenance()}
        if diesel_sound is not None:
            sources["enginesound"] = sound_prepared.provenance()
        if horn_sound is not None:
            sources["hornsound"] = horn_prepared.provenance()
        for point, index in enumerate(mounts):
            sources[f"bogey-{point}"] = bogey_sources[index][3].provenance()
        for role, (product, owner) in queue_sources.items():
            provenance = owner.provenance()
            if role not in queue_models:
                provenance["members"] = {"config.chump": product.pins["config.chump"]}
            sources[role] = provenance
        spec = {"schema": "trainzlab-local-vehicle-preparation/2", "kuid": list(vehicle),
                "name": scalar(cfg, "username", scalar(cfg, "name")), "massKg": mass, "enginespec": list(engine_ref),
                "origin": scalar(cfg, "origin", ""), "company": scalar(cfg, "company", ""),
                "description": scalar(cfg, "description", ""), "engineConfigSha256": engine_sha,
                "materials": cv.materials, "meshesSha256": file_sha256(stage / "meshes.bin"),
                "bodyLevels": levels_out, "lod": lod, "bogeys": bogeys, "frontCouplerM": front[2],
                "rearCouplerM": -rear[2], "sourceShadow": scalar(slots.get("shadow", {}), "mesh"),
                "nativePlacement": "queue-free/1", "sources": sources,
                "bogeyMounts": {"entries": len(entries), "points": count, "rule": "single entry on every point"
                                if len(entries) == 1 else "entry i on a.bog<i>"},
                "resolutions": receipt["resolutions"]}
        if diesel:
            spec["powered"] = True
            if diesel_sound is not None:
                spec["engineSound"] = diesel_sound
            if horn_sound is not None:
                spec["hornSound"] = horn_sound
        elif prepared_engine:
            spec["engineProvider"] = list(engine_key)
        if cv.bump_bank:
            (stage / "bump_tangents.bin").write_bytes(cv.bump_bank)
            spec["bumpTangentsSha256"] = digest(cv.bump_bank)
        if queue_rows:
            spec["productQueues"] = queue_rows
        write_json(stage / "vehicle.json", spec)
        stage.rename(output)
        return spec


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--vehicle", required=True, help="user:content:revision")
    parser.add_argument("--out", required=True, type=Path, help="fresh package folder, named user-content-revision")
    parser.add_argument("--product-bindings", type=Path, help="original Product resolver selections with config hashes")
    parser.add_argument("--engine-provider", action="append", type=parse_full_kuid, default=[],
                        help="exact Classic Engine source with the authored obsolete-table")
    parser.add_argument("--queue-state", action="append", default=[], metavar="QUEUE=FILE",
                        help="exact saved Queue100 frame for an authored multi-variant rigid Product queue")
    args = parser.parse_args(argv)
    key = checked_key(*map(int, args.vehicle.split(":")))
    if args.out.name != "-".join(map(str, key)):
        parser.error("The package folder must be named user-content-revision")
    queue_states = {}
    for value in args.queue_state:
        name, sep, path = value.partition("=")
        if not sep or not name or not path or name in queue_states:
            parser.error("Each --queue-state must name a different original queue and a frame file")
        queue_states[name] = Path(path)
    try:
        choices = json.loads(args.product_bindings.read_bytes())["providers"] if args.product_bindings else None
        spec = prepare(key, args.out, product_bindings=choices, engine_providers=args.engine_provider,
                       queue_states=queue_states)
    except SOURCE_ERRORS as error:
        print(json.dumps({"vehicle": args.vehicle, "refused": str(error)}))
        return 2
    print(json.dumps({"vehicle": args.vehicle, "name": spec["name"], "levels": len(spec["bodyLevels"]),
                      "bogeys": len(spec["bogeys"]), "bogeyMounts": spec["bogeyMounts"],
                      "resolutions": spec["resolutions"]}))
    return 0


if __name__ == "__main__":
    sys.exit(main())
