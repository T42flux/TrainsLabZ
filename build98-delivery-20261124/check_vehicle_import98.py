"""List what every vehicle in a consist needs before it can be imported, in one run.

For each traincar it resolves the full dependency tree (bogeys, enginespec, sounds, cab interior, mounted mesh
assets and every other kuid-table entry) from the same sources the importer uses: the mobile JA archives, the
indexed CDPs and loose KUID folders, located through the wq.py index so only the needed archives are opened.
A request whose exact revision is absent is matched to the highest installed revision of the same asset, the
Classic resolver rule (verified for the older Highland Daylight bogeys in OLDER-HIGHLAND-DAYLIGHT-REVISION-R626.md);
the report marks every such provider. It then lists the features each vehicle uses and which current prepared
vehicle format can carry them, so the remaining generic work is visible for the whole roster at once.

  python -B check_vehicle_import98.py --kuid 591356:100076:0 [--kuid ...] [--route-receipt receipt.json]
      [--all-cdp-traincars] [--out DIR]

Outputs in --out: vehicles.json (per vehicle) and VEHICLES.md (roster table and feature counts).
Read-only: no archive, package or state is changed.
"""

import argparse
from collections import Counter
from contextlib import ExitStack
from decimal import Decimal, InvalidOperation
import json
import math
from pathlib import Path
import re
import sqlite3
import sys
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
WORKSPACE = HERE.parent
LAB = WORKSPACE / "TrainsLabZ"
sys.path[:0] = [str(HERE)] + [str(LAB / relative) for relative in (
    "tools/content", "tools/research/scripts", "artifacts/build92-fix2-20261105")]

from import_local_kuid98 import (SOURCE_ERRORS, JaArchive, checked_key, config_key, folder_key, label,  # noqa: E402
                                 parse_jirf, rights_restricted, safe_member, scalar, scan_cdp, scan_folder, scan_ja)
from classic_vehicle_materials98 import material_gap, material_kind  # noqa: E402
from classic_engine_sound98 import ramping_samples  # noqa: E402
from classic_horn_sound98 import horn_samples  # noqa: E402

MOBILE = Path("C:/Users/tracy/Downloads/Trainz mobile/files (main trainz assets)/TrainzResources")
INDEX = WORKSPACE / "wq-index" / "wq.sqlite"
STOCK_PHYSICS = LAB / "artifacts/build93-validation-20261109/stage-r98-528/TrainzResources/physics/physics_catalog.json"
# Installed Trainz 12 builtin archives, when present. The wq.py index covers only the mobile archives.
TS12_BUILTIN = Path("D:/SteamLibrary/steamapps/common/TS2012/Builtin")
CLASSIC_MAX_BUILD = Decimal("3.8")
NAMED = ("enginespec", "enginesound", "hornsound", "interior", "soundscript-kuid", "smoke-kuid")
BOGEY_FIELD = re.compile(r"^bogey(?:-\d+)?(?:-r)?$")

# What the current prepared vehicle formats carry. Each entry names the code that owns it.
FORMATS = {
    "body": ("generic", "prepare_local_vehicle98.py body mesh, LOD levels and textures"),
    "bogeys": ("generic", "prepare_fresh_vehicle98.py static or animated default-slot bogeys"),
    "bogeyLod": ("one-off", "PreparedBogieLod98 only binds the existing route-specific truck LOD bank"),
    "legacyBogeyReversal": ("none", "prepared vehicle reversal validation currently reads nested bogeys only"),
    "nativePlacement": ("generic", "PreparedFreshNativeStock98 passive and basic diesel placement from original configs"),
    "extraMeshSlots": ("one-off", "only the private older Highland Daylight stagers"),
    "animatedSlots": ("one-off", "only the private older Highland Daylight stagers (doors)"),
    "mountedAssets": ("one-off", "only the private Daylight chair mounts (stage_older_highland_daylight_chair_mounts98.py)"),
    "enginespecStock": ("generic", "enginespec already in the stock physics_catalog.json"),
    "enginespecNew": ("one-off", "basic diesel Engine admission is reported separately; other powered engines require their specific receiver"),
    "steam": ("one-off", "PreparedGarrattVehicle98 /4, pinned to the Garratt manifest"),
    "electric": ("format", "PreparedElectricVehicle98 /3 (--powered-vehicle)"),
    "diesel": ("generic", "prepare_fresh_vehicle98.py donor-free /2 with a supported Classic enginespec"),
    "hornsound": ("one-off", "basic diesel one-shot and two-part horn admission is reported separately; Garratt, C-41 and electric types also bind authored horns"),
    "enginesound": ("one-off", "basic diesel ramping-bank admission is reported separately; Garratt, C-41 and electric formats also bind exact banks"),
    "interior": ("one-off", "Garratt cab source only"),
    "smoke": ("one-off", "Garratt steam only"),
    "queues": ("generic", "PreparedVehicleQueues98 passive single-Product queues; queueAdmission reports other cases"),
    "script": ("none", "authored script/class needs its GS port"),
    "pantograph": ("format", "PreparedElectricVehicle98 /3"),
}


def incompatible_build(config, maximum):
    if "trainz-build" not in config:
        return None
    try:
        build = Decimal(str(scalar(config, "trainz-build")))
    except (InvalidOperation, ValueError):
        return "invalid authored Trainz build"
    if not build.is_finite() or build <= 0:
        return "invalid authored Trainz build"
    if build > maximum:
        return f"Trainz build {build} exceeds {maximum}"
    return None


DIESEL_BODY_COMPONENTS = {
    "class", "engine-sound", "interior", "light", "pantograph",
    "queue", "queues", "script", "smoke-kuid", "soundscript", "soundscript-kuid",
}


def basic_diesel_body_gaps(config):
    try:
        engine = float(scalar(config, "engine", 0) or 0)
    except (TypeError, ValueError):
        engine = None
    gaps = [] if engine == 1 else ["original engine flag must be 1"]
    for field in sorted(config):
        if field in DIESEL_BODY_COMPONENTS or field.startswith("smoke"):
            gaps.append(f"authored {field} requires its own receiver")
    return gaps


def basic_diesel_engine_gaps(config):
    if str(scalar(config, "kind", "")).lower() != "engine":
        return ["the exact enginespec must be a non-steam Engine"]
    build = incompatible_build(config, CLASSIC_MAX_BUILD)
    if "trainz-build" not in config or build:
        return [build or "the enginespec omits its Trainz build"]
    motor = config.get("motor")
    if not isinstance(motor, dict):
        return ["the enginespec omits its typed motor section"]

    def number(value):
        try:
            value = float(value)
        except (TypeError, ValueError, OverflowError):
            return math.nan
        return value if math.isfinite(value) and abs(value) <= 3.4028234663852886e38 else math.nan

    gaps = []
    for field in ("maxspeed", "max-accel", "max-decel"):
        if not number(scalar(motor, field)) > 0:
            gaps.append(f"motor {field} requires a positive authored value")
    if number(scalar(motor, "throttle-notches", 8)) != 8:
        gaps.append("the enginespec must use the nine-position throttle receiver")
    curves = config.get("throttle-power")
    if not isinstance(curves, dict) or set(curves) != {str(notch) for notch in range(9)}:
        gaps.append("throttle-power must define all nine authored notches")
        return gaps
    active = False
    for notch, curve in sorted(curves.items()):
        speeds = set()
        if not isinstance(curve, dict) or not curve:
            gaps.append(f"throttle-power notch {notch} must have authored speed/force samples")
            continue
        for speed, field in curve.items():
            speed = number(speed)
            force = number(scalar({"force": field}, "force"))
            if not speed >= 0 or speed in speeds or not force >= 0:
                gaps.append(f"throttle-power notch {notch} has invalid or duplicate speed/force samples")
                break
            speeds.add(speed)
            active |= notch != "0" and force > 0
    if not active:
        gaps.append("throttle-power has no positive force in a driving notch")
    return gaps


def diesel_sound_gap(locator, source, parser):
    cache = locator.__dict__.setdefault("diesel_sound_gaps", {})
    key = source.key, source.origin, parser
    if key not in cache:
        try:
            with TemporaryDirectory(prefix=".diesel-sound-") as work:
                folder = Path(work) / "source"
                source.extract(folder)
                files = {path.relative_to(folder).as_posix().casefold(): path
                         for path in folder.rglob("*") if path.is_file()}
                parser(source.config, files, lambda name: files[name].read_bytes())
        except SOURCE_ERRORS as error:
            cache[key] = str(error) or type(error).__name__
        else:
            cache[key] = None
    return cache[key]


class VehicleSourceSelection:
    """Classic revision and obsolete-table selection over available source records."""

    def resolve(self, key, *, maximum_build=None):
        """Choose the exact eligible revision, then the highest eligible same-asset revision."""
        found, rejected = {}, {}
        for source, origin, path in self.matching_sources(key):
            if maximum_build is not None and (reason := incompatible_build(source.config, maximum_build)):
                rejected.setdefault(source.key, reason)
            else:
                found.setdefault(source.key[2], (source, origin, path))
        if not found:
            if rejected:
                summary = ", ".join(f"{label(key)} ({reason})" for key, reason in sorted(rejected.items()))
                return None, "incompatible source: " + summary, None
            return None, "missing", None
        if key[2] in found:
            source, origin, path = found[key[2]]
            return source, "exact", f"{origin}:{Path(path).name}"
        revision = max(found)
        source, origin, path = found[revision]
        return source, f"provider revision {revision}", f"{origin}:{Path(path).name}"


    def obsolete_bindings(self, providers):
        """Index only obsolete-table entries from explicitly selected exact Classic providers."""
        result = {}
        for key in dict.fromkeys(providers):
            source, rule, origin = self.resolve(key, maximum_build=CLASSIC_MAX_BUILD)
            if source is None or source.key != key:
                raise ValueError(f"Obsolete provider {label(key)} is unavailable at its exact revision ({rule})")
            table = source.config.get("obsolete-table")
            if not isinstance(table, dict):
                raise ValueError(f"Obsolete provider {label(key)} has no authored obsolete-table")
            for value in table.values():
                if (request := kuid_of(value)) is not None:
                    result.setdefault(request, {})[key] = (source, origin)
        return result

    def resolve_dependency(self, key, obsolete_bindings):
        direct = self.resolve(key, maximum_build=CLASSIC_MAX_BUILD)
        if direct[0] is not None or not (matches := obsolete_bindings.get(key)):
            return direct
        if len(matches) != 1:
            candidates = ", ".join(label(key) for key in sorted(matches))
            return None, "ambiguous obsolete providers: " + candidates, None
        (source, origin), = matches.values()
        return source, "provider obsolete-table", origin


class Locator(VehicleSourceSelection):
    """Find every installed revision of an asset through the wq.py index, then load only those sources."""

    def __init__(self, scope, archives=None):
        self.scope = scope
        self.db = sqlite3.connect(f"file:{INDEX.as_posix()}?mode=ro", uri=True)
        scope.callback(self.db.close)
        self.loaded = {}
        self.errors = []
        self.archives = {}
        self.named = {}
        self.discovered_obsoletes = {}
        if archives is None:
            for name in ("Base.ja", "Data.ja"):
                path = TS12_BUILTIN.parent / name
                if not path.is_file():
                    continue
                for source in scan_ja(path, scope, named_only=True, errors=self.errors, opened=self.archive(path)):
                    self.named.setdefault(source.key[:2], []).append((source, "ja", path))
                    try:
                        if incompatible_build(source.config, CLASSIC_MAX_BUILD) or rights_restricted(source.config):
                            continue
                        table = source.config.get("obsolete-table")
                        if isinstance(table, dict):
                            for value in table.values():
                                if (request := kuid_of(value)) is not None:
                                    self.discovered_obsoletes.setdefault(request, {})[source.key] = (
                                        source, f"ja:{path.name}")
                    except SOURCE_ERRORS as error:
                        self.errors.append(dict(source=source.origin, reason=str(error) or type(error).__name__))
        # Extra JA archives (Trainz 12 builtins by default): index their KUID folders by member name only.
        self.extra = {}
        for path in (sorted(TS12_BUILTIN.glob("ts12*.ja")) if archives is None else archives):
            archive = self.archive(path)
            for row in archive.idx:
                parts = row["name"].replace("\\", "/").split("/")
                if len(parts) < 2 or parts[-1].casefold() not in ("config.chump", "config.txt"):
                    continue
                try:
                    key = folder_key(parts[-2])
                except ValueError:
                    continue
                if key:
                    self.extra.setdefault(key[:2], []).append((Path(path), "/".join(parts[:-1]), key[2]))

    def archive(self, path):
        if path not in self.archives:
            self.archives[path] = self.scope.enter_context(JaArchive(path))
        return self.archives[path]

    def candidates(self, user, content):
        kuid = f"{user}:{content}"
        rows = []
        for path, rev in self.db.execute("SELECT path, rev FROM cdp WHERE kuid = ?", (kuid,)):
            rows.append(("cdp", Path(path) if Path(path).is_absolute() else WORKSPACE / path, rev or 0, None))
        for archive, member in self.db.execute("SELECT archive, member FROM ja WHERE kuid = ?", (kuid,)):
            parts = member.replace("\\", "/").split("/")
            if parts[-1].casefold() not in ("config.chump", "config.txt"):
                continue
            key = next((folder_key(part) for part in reversed(parts[:-1]) if folder_key(part)), None)
            if key and key[:2] == (user, content):
                rows.append(("ja", MOBILE / archive, key[2], "/".join(parts[:-1])))
        for path, rev in self.db.execute("SELECT abs, rev FROM assets WHERE kuid = ?", (kuid,)):
            rows.append(("folder", Path(path).parent, rev or 0, None))
        for path, member, rev in self.extra.get((user, content), []):
            rows.append(("ja", path, rev, member))
        return rows

    def load(self, origin, path, member):
        cache = (origin, str(path), member)
        if cache not in self.loaded:
            sources = {}
            try:
                if origin == "cdp":
                    rows = scan_cdp(path, self.errors)
                elif origin == "ja":
                    rows = scan_ja(path, self.scope, requested={folder_key(member.rsplit("/", 1)[-1])},
                                   errors=self.errors, include_named=False, opened=self.archive(path))
                else:
                    rows = [scan_folder(path)]
                for source in rows:
                    sources[source.key] = source
            except SOURCE_ERRORS as error:
                self.errors.append(dict(source=str(path), reason=str(error) or type(error).__name__))
            self.loaded[cache] = sources
        return self.loaded[cache]

    def matching_sources(self, key):
        for origin, path, _, member in self.candidates(*key[:2]):
            for source_key, source in self.load(origin, path, member).items():
                if source_key[:2] == key[:2]:
                    yield source, origin, path
        yield from self.named.get(key[:2], ())

    def resolve_dependency(self, key, obsolete_bindings):
        if discovered := self.discovered_obsoletes.get(key):
            candidates = discovered | obsolete_bindings.get(key, {})
            obsolete_bindings = {key: candidates}
        return super().resolve_dependency(key, obsolete_bindings)


class SuppliedVehicleSources(VehicleSourceSelection):
    """Resolve only assets from the folders and archives supplied to this import."""
    def __init__(self, sources):
        self.by_asset = {}
        providers = {"engine": [], "product": []}
        for source in sources.values():
            if source.archive_path is not None:
                origin, path = "ja", source.archive_path
            elif source.config_member and source.config_member.endswith("/config.chump"):
                origin, path = "cdp", source.origin
            else:
                origin, path = "folder", source.origin
            self.by_asset.setdefault(source.key[:2], []).append((source, origin, path))
            if source.kind in providers and isinstance(source.config.get("obsolete-table"), dict) and not (
                    incompatible_build(source.config, CLASSIC_MAX_BUILD) or rights_restricted(source.config)):
                providers[source.kind].append(source.key)
        self.product_obsoletes = self.obsolete_bindings(providers["product"])
        self.engine_obsoletes = self.obsolete_bindings(providers["engine"])

    def matching_sources(self, key):
        return self.by_asset.get(key[:2], ())


def kuid_of(value):
    try:
        return config_key(value)
    except (ValueError, TypeError, KeyError, AttributeError):
        return None


def declared_reference(value, declarations):
    """Decode a full KUID or a Classic content-only reference with a unique declared identity."""
    if (key := kuid_of(value)) is not None:
        return key
    if isinstance(value, list) and len(value) == 1:
        value = value[0]
    if isinstance(value, str) and value.isascii() and value.isdecimal():
        value = int(value)
    if type(value) is int:
        matches = {key for key in declarations if key[1] == value}
        if len(matches) == 1:
            return matches.pop()
    return None


def parse_full_kuid(text):
    user, content, revision = map(int, text.split(":"))
    return checked_key(user, content, revision)


def references(cfg):
    """(field, key) for every dependency a traincar names: kuid-table, named fields, bogeys and mesh assets."""
    seen = []
    table = cfg.get("kuid-table", {})
    if isinstance(table, dict):
        for name, value in table.items():
            if (key := kuid_of(value)) is not None:
                seen.append((f"kuid-table.{name}", key))
    declarations = {key for _, key in seen}
    for field in list(cfg):
        if BOGEY_FIELD.fullmatch(field):
            key = declared_reference(cfg[field], declarations)
        elif field in NAMED:
            key = kuid_of(cfg[field])
        else:
            continue
        if key is not None:
            seen.append((field, key))
    bogeys = cfg.get("bogeys")
    if isinstance(bogeys, dict):
        for name, entry in bogeys.items():
            if isinstance(entry, dict) and (key := declared_reference(
                    entry.get("bogey-kuid", entry.get("bogey")), declarations)) is not None:
                seen.append((f"bogeys.{name}", key))
    slots = cfg.get("mesh-table")
    if isinstance(slots, dict):
        for name, entry in slots.items():
            if isinstance(entry, dict) and "mesh-asset" in entry and (key := kuid_of(entry["mesh-asset"])) is not None:
                seen.append((f"mesh-table.{name}.mesh-asset", key))
    queues = cfg.get("queues")
    if isinstance(queues, dict):
        for name, entry in queues.items():
            if not isinstance(entry, dict):
                continue
            if (key := kuid_of(entry.get("product-kuid"))) is not None:
                seen.append((f"queues.{name}.product-kuid", key))
            for group in ("allowed-products", "allowed-categories"):
                items = entry.get(group)
                if not isinstance(items, dict):
                    continue
                for slot, value in items.items():
                    if (key := kuid_of(value)) is not None:
                        seen.append((f"queues.{name}.{group}.{slot}", key))
    return seen


def safe(cfg, name, default=None):
    try:
        return scalar(cfg, name, default)
    except ValueError:
        return cfg.get(name, default)


def truthy(value):
    return value not in (None, "", 0, "0", 0.0, [], [0], ["0"])


def authored_product_queue(queue):
    fields = {"size", "initial-count", "product-kuid", "allowed-products", "attachment-points"}
    if not isinstance(queue, dict) or set(queue) - fields:
        raise ValueError("requires an alternate filter or attachment receiver")
    default_product = kuid_of(queue.get("product-kuid"))
    reference = default_product
    explicit_filter = "allowed-products" in queue
    if explicit_filter:
        allowed = queue["allowed-products"]
        if not isinstance(allowed, dict) or set(allowed) != {"0"} or (reference := kuid_of(allowed["0"])) is None:
            raise ValueError("requires an alternate filter receiver for multiple or nonnumbered Products")
        if "product-kuid" in queue and default_product != reference:
            raise ValueError("requires an alternate filter receiver for a different default Product")
    capacity, quantity = safe(queue, "size"), safe(queue, "initial-count", 0)
    if reference is None or type(capacity) is not int or not 0 < capacity <= 0x7fffffff:
        raise ValueError("requires one Product and a positive integer capacity")
    if type(quantity) is float and quantity == 0:
        quantity = 0
    if type(quantity) is not int or not 0 <= quantity <= capacity:
        raise ValueError("requires an integer initial count within capacity")
    if quantity and default_product is None:
        raise ValueError("requires an authored default Product for a positive initial count")
    attachments = []
    if "attachment-points" in queue:
        points = queue["attachment-points"]
        if not isinstance(points, dict) or not 0 < len(points) <= capacity or set(points) != {str(i) for i in range(len(points))}:
            raise ValueError("requires numbered attachment points within capacity")
        attachments = [safe(points, str(i)) for i in range(len(points))]
        if any(not isinstance(name, str) or not 0 < len(name) <= 1024 or "\0" in name
               for name in attachments) or len(set(attachments)) != len(attachments):
            raise ValueError("requires unique nonempty attachment names")
    return reference, capacity, quantity, explicit_filter, attachments


def queue_instance_meshes(config, explicit_filter, attachments, capacity):
    if not explicit_filter and not attachments:
        return []
    kind = safe(config, "instance-type")
    table = config.get("mesh-table", {})
    if kind == "resource" and table == {} and "product-texture" not in config:
        return []
    if kind != "instance" or "product-texture" in config:
        raise ValueError("requires an item-mesh or product-texture receiver for this Product")
    if len(attachments) != capacity or capacity > 256:
        raise ValueError("instance cargo requires one unique authored attachment point per unit and at most 256 units")
    if not isinstance(table, dict) or not 1 <= len(table) <= 255 or (len(table) == 1 and "default" not in table):
        raise ValueError("requires a supported ordered item-mesh table for this Product")
    if any(name in config for name in ("script", "class")):
        raise ValueError("requires a scripted or animated item-mesh receiver for this Product")
    meshes = []
    for name, mesh in table.items():
        if not isinstance(mesh, dict) or set(mesh) - {"mesh", "auto-create"} or safe(mesh, "auto-create") != 1:
            raise ValueError(f"item-mesh {name} requires an authored automatically created rigid slot")
        path = safe(mesh, "mesh")
        if not isinstance(path, str) or not path.casefold().endswith(".im"):
            raise ValueError(f"item-mesh {name} requires an authored IM mesh")
        meshes.append((name, safe_member(path).as_posix().casefold()))
    return meshes


def validate_queue_product(config, requested, physical):
    if requested != physical:
        obsolete = config.get("obsolete-table")
        if not isinstance(obsolete, dict) or requested not in {kuid_of(value) for value in obsolete.values()}:
            raise ValueError("resolved Product omits its original obsolete binding")
    mass = safe(config, "mass")
    if type(mass) not in (int, float) or not math.isfinite(mass) or mass < 0:
        raise ValueError("resolved Product has no supported original unit mass")


def queue_inventory(locator, queues, product_sources, dependencies):
    if not isinstance(queues, dict) or not queues:
        return {"queues": {"status": "unsupported", "reason": "requires a nonempty typed queue container"}}
    rows = {}
    for name, queue in queues.items():
        try:
            reference, capacity, quantity, explicit_filter, attachments = authored_product_queue(queue)
        except ValueError as error:
            rows[name] = dict(status="unsupported", reason=str(error))
            continue
        row = rows[name] = dict(status="supported", capacity=capacity, initialCount=quantity, product=label(reference))
        if explicit_filter:
            row["allowedProducts"] = [label(reference)]
        if attachments:
            row["attachmentPoints"] = attachments
        product = product_sources.get(f"queues.{name}.product-kuid") or product_sources.get(f"queues.{name}.allowed-products.0")
        if product is None:
            row.update(status="dependency", reason="Product source unavailable")
            continue
        if product.kind != "product":
            row.update(status="unsupported", reason="resolved source is not a Product")
            continue
        try:
            validate_queue_product(product.config, reference, product.key)
            meshes = queue_instance_meshes(product.config, explicit_filter, attachments, capacity)
            if len(meshes) == 1:
                row["instanceMesh"] = meshes[0][1]
            elif meshes:
                row["instanceMeshes"] = [dict(slot=slot, source=path) for slot, path in meshes]
                if quantity:
                    row["initialVariants"] = "generated by the shared R250 on live admission unless saved choices are supplied"
        except ValueError as error:
            row.update(status="unsupported", reason=str(error))
            continue
        if quantity == 0:
            continue
        category = kuid_of(product.config.get("product-category"))
        if category is None:
            row.update(status="unsupported", reason="initial Product omits its authored category")
            continue
        provider, how, where = locator.resolve(category, maximum_build=CLASSIC_MAX_BUILD)
        entry = dict(field=f"queues.{name}.product-category", request=label(category), resolution=how, source=where)
        dependencies.append(entry)
        row["activeCategory"] = label(category)
        if provider is None:
            row.update(status="dependency", reason="original Product category source unavailable")
        else:
            entry.update(provider=label(provider.key), kind=provider.kind, name=provider.name)
            if provider.key != category or provider.kind != "product-category":
                row.update(status="unsupported", reason="requires the exact original Product category")
    return rows


def features(cfg, kinds, stock_engines):
    found = {"body": True}
    slots = cfg.get("mesh-table") if isinstance(cfg.get("mesh-table"), dict) else {}
    extra = sorted(set(slots) - {"default", "shadow"})
    if extra:
        found["extraMeshSlots"] = extra
    animated = sorted(name for name, entry in slots.items() if isinstance(entry, dict) and entry.get("anim"))
    if animated:
        found["animatedSlots"] = animated
    mounted = sorted(name for name, entry in slots.items() if isinstance(entry, dict) and "mesh-asset" in entry)
    if mounted:
        found["mountedAssets"] = mounted
    bogeys = sorted({field for field, kind in kinds.items() if kind == "bogey"})
    if bogeys:
        found["bogeys"] = bogeys
    engine = int(safe(cfg, "engine", 0) or 0)
    spec = kuid_of(cfg.get("enginespec")) if "enginespec" in cfg else None
    if spec is not None:
        found["enginespecStock" if f"{spec[0]}:{spec[1]}" in stock_engines else "enginespecNew"] = label(spec)
    spec_kind = kinds.get("enginespec")
    if engine:
        if spec_kind == "steam-engine" or "smoke0" in cfg:
            found["steam"] = True
        elif truthy(safe(cfg, "pantograph", 0)):
            found["electric"] = True
        else:
            found["diesel"] = True
    for field in ("hornsound", "enginesound", "interior"):
        if field in cfg:
            found[field] = True
    if truthy(safe(cfg, "pantograph", 0)):
        found["pantograph"] = True
    if any(field.startswith("smoke") for field in cfg):
        found["smoke"] = sorted(field for field in cfg if field.startswith("smoke"))
    if cfg.get("queues"):
        found["queues"] = sorted(cfg["queues"]) if isinstance(cfg["queues"], dict) else True
    if safe(cfg, "script", "") or safe(cfg, "class", ""):
        found["script"] = dict(script=str(safe(cfg, "script", "")), cls=str(safe(cfg, "class", "")))
    found["nativePlacement"] = True
    return found


def mesh_material_inventory(locator, source):
    cache = locator.__dict__.setdefault("material_inventory", {})
    provider = source.key, source.origin
    if provider in cache:
        return cache[provider]
    rows = []
    with TemporaryDirectory(prefix=".vehicle-material-audit-") as work:
        folder = Path(work) / "source"
        source.extract(folder)
        for member in sorted(folder.rglob("*")):
            if not member.is_file() or member.suffix.casefold() not in (".im", ".pm"):
                continue
            relative = member.relative_to(folder).as_posix()
            try:
                if not 0 < member.stat().st_size <= 64 * 1024 * 1024:
                    raise ValueError("original mesh outside the supported inspection extent")
                original = parse_jirf(member.read_bytes())
                for mesh in original["meshes"]:
                    material = mesh["material"]
                    kind = material_kind(material["name"])
                    gap = material_gap(material)
                    if kind == "tbumptex" and not mesh["geom"].get("tangents"):
                        gap = "normal map has no original tangent bank"
                    rows.append(dict(member=relative, name=material["name"], kind=kind,
                        roles=[binding["type"] for binding in material["textures"]], gap=gap))
            except SOURCE_ERRORS as error:
                rows.append(dict(member=relative, gap=str(error) or type(error).__name__))
    cache[provider] = rows
    return rows


def inspect(locator, key, stock_engines, obsolete_bindings=None):
    source, how, where = locator.resolve(key, maximum_build=CLASSIC_MAX_BUILD)
    row = dict(request=label(key), resolution=how, source=where)
    if source is None:
        row["blocking"] = ["vehicle config not found in any indexed source" if how == "missing" else how]
        return row
    cfg = source.config
    row.update(provider=label(source.key), name=source.name, kind=source.kind)
    try:
        restricted = rights_restricted(cfg)
    except ValueError as error:
        row["blocking"] = [f"Invalid source rights metadata: {error}"]
        return row
    if restricted:
        row["blocking"] = [f"Rights-restricted source: {label(source.key)}"]
        return row
    dependencies, kinds, product_sources = [], {}, {}
    diesel_engine = None
    diesel_sounds = {}
    material_sources = {source.key: source}
    bogey_lod = set()
    for field, ref in references(cfg):
        dep, dep_how, dep_where = locator.resolve_dependency(ref, obsolete_bindings or {})
        entry = dict(field=field, request=label(ref), resolution=dep_how, source=dep_where)
        if dep is not None:
            entry.update(provider=label(dep.key), kind=dep.kind, name=dep.name)
            kinds[field] = dep.kind
            if field == "enginespec":
                diesel_engine = dep, ref
            elif field in ("enginesound", "hornsound"):
                diesel_sounds[field] = dep, ref
            if field.startswith("queues.") and (field.endswith(".product-kuid") or field.endswith(".allowed-products.0")):
                product_sources[field] = dep
            if dep.kind in ("bogey", "mesh", "mesh-library"):
                material_sources.setdefault(dep.key, dep)
            if dep.kind == "bogey" and (BOGEY_FIELD.fullmatch(field) or field.startswith("bogeys.")):
                slots = dep.config.get("mesh-table")
                slot = slots.get("default") if isinstance(slots, dict) else None
                mesh = scalar(slot, "mesh", "") if isinstance(slot, dict) else ""
                if isinstance(mesh, str) and mesh.casefold().endswith(".lm"):
                    bogey_lod.add((label(dep.key), mesh))
            if dep.kind == "interior":
                entry["interiorDependencies"] = [label(k) for _, k in references(dep.config)]
        dependencies.append(entry)
    row["dependencies"] = dependencies
    row["features"] = features(cfg, kinds, stock_engines)
    if bogey_lod:
        row["features"]["bogeyLod"] = [f"{owner}/{mesh}" for owner, mesh in sorted(bogey_lod)]
    if not isinstance(cfg.get("bogeys"), dict):
        reversed_fields = sorted(field for field in cfg if BOGEY_FIELD.fullmatch(field) and field.endswith("-r"))
        if reversed_fields:
            row["features"]["legacyBogeyReversal"] = reversed_fields
    row["blocking"] = sorted(name for name in row["features"]
                             if FORMATS.get(name, ("none",))[0] not in ("generic",))
    if "diesel" in row["features"]:
        gaps = basic_diesel_body_gaps(cfg)
        if diesel_engine is None or diesel_engine[0].key != diesel_engine[1]:
            gaps.append("requires the exact authored enginespec")
        else:
            gaps.extend(basic_diesel_engine_gaps(diesel_engine[0].config))
        for field, parser in (("enginesound", ramping_samples), ("hornsound", horn_samples)):
            if field not in cfg:
                continue
            dependency = diesel_sounds.get(field)
            if dependency is None or dependency[0].key != dependency[1]:
                gaps.append("requires the exact authored " + field)
            elif reason := diesel_sound_gap(locator, dependency[0], parser):
                gaps.append(reason)
            elif field in row["blocking"]:
                row["blocking"].remove(field)
        row["dieselAdmission"] = {"status": "unsupported" if gaps else "supported", "gaps": gaps}
        row["blocking"].extend("diesel: " + gap for gap in gaps)
        if not gaps and "enginespecNew" in row["blocking"]:
            row["blocking"].remove("enginespecNew")
    if "queues" in cfg:
        reported = row["queueAdmission"] = queue_inventory(locator, cfg["queues"], product_sources, dependencies)
        row["blocking"].extend(f"queue {name}: {result['reason']}" for name, result in reported.items()
                               if result["status"] != "supported")
    row["missingDependencies"] = sorted({f"{entry['request']} ({entry['field']})" for entry in dependencies
                                         if entry["resolution"] == "missing"})
    row["unavailableDependencies"] = sorted({f"{entry['request']} ({entry['field']}) {entry['resolution']}"
                                              for entry in dependencies
                                              if "provider" not in entry and entry["resolution"] != "missing"})
    row["providerRevisions"] = sorted({f"{entry['request']} -> {entry['provider']}" for entry in dependencies
                                       if entry["resolution"].startswith("provider")})
    material_rows = []
    for owner in material_sources.values():
        try:
            material_rows.extend(dict(provider=label(owner.key), **entry) for entry in mesh_material_inventory(locator, owner))
        except SOURCE_ERRORS as error:
            material_rows.append(dict(provider=label(owner.key), gap=str(error) or type(error).__name__))
    row["materials"] = material_rows
    row["materialGaps"] = [entry for entry in material_rows if entry.get("gap")]
    if row["materialGaps"]:
        row["blocking"].append("mesh materials")
    return row


def markdown(rows):
    lines = ["# Vehicle import inventory", "",
             "Generated by `check_vehicle_import98.py`. *generic* means a current prepared vehicle format carries "
             "the feature for any vehicle; *one-off* means only code written for one vehicle carries it.", "",
             "| Vehicle | Resolved | Missing deps | Other unavailable deps | Providers | Needs beyond generic formats |",
             "|---|---|---|---|---|---|"]
    for row in rows:
        lines.append(f"| `{row['request']}` {row.get('name', '')} ({row.get('kind', '?')}) | {row['resolution']} "
                     f"| {', '.join(row.get('missingDependencies', [])) or '-'} "
                     f"| {', '.join(row.get('unavailableDependencies', [])) or '-'} "
                     f"| {', '.join(row.get('providerRevisions', [])) or '-'} | {', '.join(row['blocking']) or 'none'} |")
    queue_rows = [(row["request"], name, entry)
                  for row in rows for name, entry in row.get("queueAdmission", {}).items()]
    if queue_rows:
        lines += ["", "## Product queue admission", "",
                  "| Vehicle | Queue | Status | Capacity | Initial count | Product | Category | Reason |",
                  "|---|---|---|---|---|---|---|---|"]
        for key, name, entry in queue_rows:
            lines.append(f"| {key} | {name} | {entry['status']} | {entry.get('capacity', '-')} | "
                         f"{entry.get('initialCount', '-')} | {entry.get('product', '-')} | "
                         f"{entry.get('activeCategory', '-')} | {entry.get('reason', '-')} |")
    counts = Counter(name for row in rows for name in row["blocking"])
    lines += ["", "## Features that block vehicles, most common first", "",
              "| Feature | Vehicles | Current owner |", "|---|---|---|"]
    for name, count in counts.most_common():
        status, owner = FORMATS.get(name, ("none", ""))
        lines.append(f"| {name} | {count} | {status}: {owner} |")
    gaps = [(row["request"], item) for row in rows for item in row.get("materialGaps", [])]
    if gaps:
        lines += ["", "## Material gaps", "", "| Vehicle | Provider | Member | Material | Gap |", "|---|---|---|---|---|"]
        for vehicle, gap in gaps:
            values = (vehicle, gap["provider"], gap.get("member", ""), gap.get("name", ""), gap["gap"])
            lines.append("| " + " | ".join(str(value).replace("|", "\\|").replace("\n", " ") for value in values) + " |")
    return "\n".join(lines) + "\n"


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--kuid", action="append", default=[], help="traincar KUID user:content:revision")
    parser.add_argument("--route-receipt", type=Path, action="append", default=[],
                        help="prepare_legacy_route_import98 receipt.json; adds every vehicle of its trains")
    parser.add_argument("--all-cdp-traincars", action="store_true", help="add every traincar in the indexed CDPs")
    parser.add_argument("--out", type=Path)
    parser.add_argument("--dependency-provider", action="append", default=[], help="exact Classic KUID with an authored obsolete-table")
    args = parser.parse_args(argv)
    keys = []
    for text in args.kuid:
        user, content, *rest = (int(part) for part in text.split(":"))
        keys.append((user, content, rest[0] if rest else 0))
    for receipt in args.route_receipt:
        for train in json.loads(receipt.read_bytes()).get("trains", []):
            for text in train["vehicles"]:
                user, content, revision = (int(part) for part in text.split(":"))
                keys.append((user, content, revision))
    if args.all_cdp_traincars:
        with sqlite3.connect(f"file:{INDEX.as_posix()}?mode=ro", uri=True) as db:
            for kuid, rev in db.execute("SELECT kuid, rev FROM cdp WHERE lower(kind) = 'traincar'"):
                user, content = (int(part) for part in kuid.split(":"))
                keys.append((user, content, rev or 0))
    keys = list(dict.fromkeys(keys))
    stock = json.loads(STOCK_PHYSICS.read_bytes()).get("engines", {}) if STOCK_PHYSICS.is_file() else {}
    with ExitStack() as scope:
        locator = Locator(scope)
        try:
            obsolete = locator.obsolete_bindings(parse_full_kuid(text) for text in args.dependency_provider)
        except SOURCE_ERRORS as error:
            parser.error(str(error))
        rows = [inspect(locator, key, stock, obsolete) for key in keys]
        errors = locator.errors
    report = dict(schema="trainzlab-vehicle-import-inventory/1", vehicles=rows, sourceErrors=errors[:50],
                  formats={name: dict(status=s, owner=o) for name, (s, o) in FORMATS.items()})
    text = markdown(rows)
    if args.out:
        args.out.mkdir(parents=True, exist_ok=True)
        (args.out / "vehicles.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
        (args.out / "VEHICLES.md").write_text(text, encoding="utf-8")
    print(text)
    return 0


if __name__ == "__main__":
    sys.exit(main())
