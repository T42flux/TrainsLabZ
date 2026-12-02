"""See every import gap across the whole local content library at once (Claude, 2 December 2026).

Read-only. Lists every asset in the indexed CDPs and loose KUID folders (the wq.py index), resolves each one the
way check_vehicle_import98.py does (exact revision, else the highest installed revision; Classic builds only; mobile
JAs, the Steam TS2012 builtin JAs, indexed CDPs and loose folders), and records per asset:

- the importer host's own verdict with every refusal reason: import_local_kuid98.unsupported() is applied
  repeatedly, removing each reported field, so later blockers are not hidden behind the first one;
- for traincars, check_vehicle_import98.inspect() (features, diesel and queue admission, materials);
- required kuid-table dependencies that no installed or indexed source provides;
- the file formats its config references (.im, .lm, .trainzmesh, .kin, .texture, .gs ...) and its script class.

The summary ranks capabilities by how many assets they block and how many each would unblock on its own, then a
greedy order (which capability to add next to admit the most assets). Host conversion errors (mesh or texture
parsing) are not run here; the format counts show where those readers matter.

  python -B census_import_gaps98.py --out DIR [--path-prefix TEXT ...] [--kind KIND ...] [--limit N]

Outputs in DIR: census.json (one row per asset) and CENSUS.md.
"""

import argparse
from collections import Counter, defaultdict
from concurrent.futures import ProcessPoolExecutor, as_completed
from contextlib import ExitStack
import dataclasses
import json
from pathlib import Path
import re
import shutil
import sqlite3
import sys
import tempfile
import time

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import check_vehicle_import98 as vehicles  # noqa: E402  (sets up the importer's sys.path)
import import_local_kuid98 as host  # noqa: E402
from import_local_kuid98 import SOURCE_ERRORS, label, scalar, unsupported  # noqa: E402
from cdp_source import chunks, files_in, key as cdp_key  # noqa: E402

HOST_KINDS = {"groundtexture", "scenery", "track", "bridge", "consist", "mospeedboard", "mosignal"}
# Kinds that are only ever installed as another asset's dependency; their owners decide whether they are usable.
COMPANION_KINDS = {"bogey", "engine", "enginesound", "hornsound", "interior", "pantograph", "steam-engine", "product",
                   "product-category", "mesh", "mesh-library", "texture", "texture-group", "library", "soundscript",
                   "tracksound", "smoke"}
ROUTE_KINDS = {"map", "profile"}
FIXTURE_USERS = {8123456}  # synthetic positive/negative importer fixtures authored in the delivery folder
OUT_OF_TARGET = "newer than Trainz 12"  # the port targets Trainz 12 and older content (user, 2 December 2026)
META_FIELD = re.compile(r"trackside field: (obsolete-table|region|type|category-keyword|surveyor-only|extensions|"
                        r"category-(?:era|region)(?:-\d+)?|string-table(?:-[a-z]{2})?|folder-icon|name)$")


def group(need):
    """The general capability a gap belongs to."""
    if need == OUT_OF_TARGET:
        return OUT_OF_TARGET
    if need == "rights-restricted":
        return "rights check"
    if META_FIELD.match(need):
        return "trackside metadata fields"
    field = need.split(": ", 1)[1] if need.startswith("trackside field: ") else None
    if field in ("fontsize", "fontcolor", "autoname", "function"):
        return "signal name plates"
    if field is not None:
        return "trackside fields: " + {"light": "light", "speedlimit": "speedlimit"}.get(field, "other")
    if need in ("scenery field: nightmode", "scenery field: soundscript") or need == "scenery field: smoke":
        return need.replace("scenery field: ", "scenery ")
    if "attachment or animation" in need or need.startswith("scenery field: "):
        return "scenery animation and attachments"
    if "Classic bridge field" in need:
        return "bridge fields"
    if "spline" in need.lower() or need.startswith("track field") or "carrate" in need:
        return "spline readers"
    if need in ("kind: mojunction", "kind: mocrossing", "kind: turntable", "kind: water2", "kind: fixedtrack"):
        return "trackside kinds (junction, crossing, turntable, water)"
    if need == "missing dependency":
        return "dependencies"
    if need in ("script", "kind: industry", "kind: drivercommand", "kind: behavior", "vehicle: script") or             "authored class" in need or "authored script" in need:
        return "scripts (GameScript runtime)"
    if need in ("kind: html-asset", "kind: drivercharacter"):
        return "HTML assets and driver characters"
    if need.startswith(("vehicle: ", "diesel: ", "queue: ")):
        return "vehicle features"
    if ".srt" in need:
        return "SpeedTree (left out by design)"
    if need.startswith(("mosignal:", "mospeedboard:")):
        return "incomplete trackside configs"
    if need.startswith("conversion: "):
        return "other conversion readers"
    return "other"

CLASSIC = vehicles.CLASSIC_MAX_BUILD
METADATA = {"kuid", "kind", "username", "asset-filename", "description", "author", "contact-email", "contact-website",
            "license", "organisation", "trainz-build", "category-class", "category-era", "category-region",
            "category-keyword", "thumbnails", "thumbnail", "kuid-table", "optional-kuid-table", "obsolete-table",
            "__chump_version", "__declared_len", "privileges", "dsid", "region", "name", "workingscale"}
LOCALIZED = re.compile(r"(?:username|description|name|category-(?:era|region))-[a-z0-9]{1,3}$")
FILE_REF = re.compile(r"\.(im|pm|lm|trainzmesh|kin|texture|tga|bmp|jpg|jpeg|png|dds|wav|gs|gsl|html?|txt|js|ogg)$", re.I)
SMOKE = re.compile(r"smoke\d+$")


def host_blockers(source):
    """Every reason the importer host refuses this asset, peeling one reported reason at a time."""
    found, config = [], dict(source.config)
    for _ in range(16):
        try:
            reason = unsupported(dataclasses.replace(source, config=config))
        except SOURCE_ERRORS as error:
            found.append("host-error: " + (str(error) or type(error).__name__)[:120])
            return found
        if reason is None:
            return found
        keys, removable = classify(reason, source.kind)
        found.extend(keys)
        if not removable:
            return found
        config = {name: value for name, value in config.items() if name not in removable}
    return found


def classify(reason, kind):
    """Map one unsupported() sentence to capability keys and the config fields that produced it."""
    if reason.startswith("Payware"):
        return ["rights-restricted"], None
    if reason.startswith("Supply the matching map") or reason.startswith("Use import_local_route98"):
        return ["route-asset"], None
    if reason.startswith("For a supported powered traincar") or reason.startswith("Use prepare_local_vehicle98"):
        return ["vehicle-path"], None
    if reason.startswith("Authored script or runtime class") or reason.startswith("An authored MOSignal selector"):
        return ["script"], {"script", "class"}
    if reason.startswith("Standalone signals require"):
        return ["mosignal: needs trackside, signals and lights tables"], None
    if reason.startswith("Speedboards require"):
        return ["mospeedboard: needs speedlimit and trackside"], None
    if reason.startswith("Kind "):
        return [f"kind: {kind or '(unspecified)'}"], None
    match = re.match(r"(Track Object fields|Authored fields|Classic spline field) require[s]? their own runtime support: (.*)", reason)
    if match:
        fields = [name.strip() for name in match[2].split(",") if name.strip()]
        prefix = "trackside" if match[1].startswith("Track Object") else kind or "asset"
        return sorted({f"{prefix} field: {'smoke' if SMOKE.fullmatch(name) else name}" for name in fields}), set(fields)
    return ["host: " + reason[:120]], None


def referenced_formats(value, found):
    if isinstance(value, dict):
        for item in value.values():
            referenced_formats(item, found)
    elif isinstance(value, list):
        for item in value:
            referenced_formats(item, found)
    elif isinstance(value, str) and (match := FILE_REF.search(value.strip())):
        found.add(match[1].lower().replace("jpeg", "jpg").replace("htm", "html").replace("htmll", "html"))
    return found


_CDP_MEMBERS = {}


def member_names(source):
    """File names inside the asset without extracting it (CDP file table or folder listing)."""
    if source.config_member and source.config_member.endswith("/config.chump"):
        path = Path(source.origin)
        if path not in _CDP_MEMBERS:
            table = {}
            try:
                data = memoryview(path.read_bytes())[16:]
                assets = next(raw for name, kind, raw, _ in host.cdp_chunk_views(data) if name == "assets" and kind == 0)
                for name, kind, raw, _ in host.cdp_chunk_views(assets):
                    files = [bytes(row[2]) for row in host.cdp_chunk_views(raw) if row[0] == "files"]
                    table[host.checked_key(*cdp_key(name))] = [member for member, _ in files_in(chunks(files[0]))] if files else []
            except (StopIteration, *SOURCE_ERRORS):
                pass
            _CDP_MEMBERS.clear()  # one archive at a time keeps memory flat
            _CDP_MEMBERS[path] = table
        return _CDP_MEMBERS[path].get(source.key, [])
    folder = Path(source.origin)
    if folder.is_dir():
        return [item.relative_to(folder).as_posix() for item in folder.rglob("*") if item.is_file()]
    return []


def try_convert(source):
    """Run the importer host's own extraction and conversion in a scratch folder; return the error, if any."""
    scratch = Path(tempfile.mkdtemp(prefix="census-"))
    try:
        original = scratch / "original"
        source.extract(original)
        host.convert(source, original, scratch / "output")
        return None
    except SOURCE_ERRORS as error:
        return (str(error) or type(error).__name__)[:140]
    except Exception as error:  # a reader crash is itself a gap worth listing
        return f"{type(error).__name__}: {error}"[:140]
    finally:
        shutil.rmtree(scratch, ignore_errors=True)


def authored_tags(cfg):
    return sorted(name for name in cfg if name not in METADATA and not LOCALIZED.fullmatch(name))


def vehicle_blockers(row):
    keys = []
    for item in row.get("blocking", []):
        if item.startswith("diesel: "):
            keys.append("diesel: " + item[8:].split(":")[0][:90])
        elif item.startswith("queue "):
            keys.append("queue: " + item.split(": ", 1)[-1][:90])
        elif item.startswith("Rights-restricted"):
            keys.append("rights-restricted")
        else:
            keys.append("vehicle: " + item[:90])
    return keys


class Census:
    def __init__(self, scope, stock, convert=False):
        self.locator = vehicles.Locator(scope)
        self.stock = stock
        self.convert = convert
        self.dependency_cache = {}

    def dependency(self, key):
        if key not in self.dependency_cache:
            source, how, where = self.locator.resolve_dependency(key, {})
            self.dependency_cache[key] = (None if source is None else (label(source.key), source.kind), how, where)
        return self.dependency_cache[key]

    def inspect(self, key):
        source, how, where = self.locator.resolve(key, maximum_build=CLASSIC)
        row = dict(asset=label(key), resolution=how, source=where)
        if source is None:
            row["needs"] = [OUT_OF_TARGET] if how.startswith("incompatible") else ["unreadable or missing source"]
            row["detail"] = how
            return row
        cfg = source.config
        row.update(provider=label(source.key), name=source.name[:80], kind=source.kind or "(unspecified)",
                   build=str(scalar(cfg, "trainz-build", "")) if not isinstance(cfg.get("trainz-build"), dict) else "",
                   tags=authored_tags(cfg))
        formats = referenced_formats(cfg, set())
        for member in member_names(source):
            if (match := FILE_REF.search(member)) and not member.casefold().endswith("config.txt"):
                formats.add(match[1].lower().replace("jpeg", "jpg").replace("htm", "html").replace("htmll", "html"))
        row["formats"] = sorted(formats)
        script = {name: str(cfg.get(name))[:80] for name in ("script", "class") if cfg.get(name) not in (None, "", [])}
        if script:
            row["script"] = script
        needs = []
        if source.kind == "traincar":
            try:
                inspected = vehicles.inspect(self.locator, source.key, self.stock, None)
            except SOURCE_ERRORS as error:
                inspected = dict(blocking=["inspect error: " + (str(error) or type(error).__name__)[:100]])
            row["vehicle"] = {name: inspected.get(name) for name in ("features", "blocking", "missingDependencies",
                                                                       "providerRevisions", "dieselAdmission")}
            needs.extend(vehicle_blockers(inspected))
            missing = inspected.get("missingDependencies", [])
        else:
            needs.extend(host_blockers(source))
            missing = []
            try:
                declared = dict(source.dependencies())
            except SOURCE_ERRORS as error:
                declared = {}
                needs.append("dependency table error: " + (str(error) or type(error).__name__)[:100])
            resolved = []
            for dependency in declared.get("kuid-table", []):
                found, dep_how, _ = self.dependency(dependency)
                if found is None:
                    missing.append(f"{label(dependency)} ({dep_how[:60]})")
                elif dep_how != "exact":
                    resolved.append(f"{label(dependency)} -> {found[0]}")
            if resolved:
                row["providerRevisions"] = resolved
        if missing:
            row["missingDependencies"] = missing
            needs.append("missing dependency")
        if self.convert and not needs and source.kind in HOST_KINDS:
            if error := try_convert(source):
                row["conversionError"] = error
                needs.append("conversion: " + re.sub(r"[0-9a-f]{16,}|\d+(?:\.\d+)?", "#", error)[:90])
        row["needs"] = sorted(set(needs))
        return row


def population(prefixes, kinds, fixtures=False):
    """Distinct indexed assets, ordered by source path so each worker reuses the archives it opens."""
    db = sqlite3.connect(f"file:{vehicles.INDEX.as_posix()}?mode=ro", uri=True)
    rows = {}
    try:
        for path, kuid, rev, kind in db.execute("SELECT path, kuid, rev, lower(kind) FROM cdp"):
            rows.setdefault((kuid, rev or 0), (kind or "", str(path)))
        for path, kuid, rev, kind in db.execute("SELECT abs, kuid, rev, lower(kind) FROM assets"):
            rows.setdefault((kuid, rev or 0), (kind or "", str(path)))
    finally:
        db.close()
    keys = []
    for (kuid, rev), (kind, path) in sorted(rows.items(), key=lambda item: (item[1][1], item[0])):
        if prefixes and not any(path.replace("\\", "/").casefold().startswith(p.replace("\\", "/").casefold())
                                for p in prefixes):
            continue
        if kinds and kind not in kinds:
            continue
        try:
            user, content = (int(part) for part in kuid.split(":"))
        except ValueError:
            continue
        if user in FIXTURE_USERS and not fixtures:
            continue
        keys.append((user, content, rev))
    return keys


def init_worker(convert):
    """Keep each worker's original archives open across chunks."""
    import atexit
    global WORKER_CENSUS
    stock = json.loads(vehicles.STOCK_PHYSICS.read_bytes()).get("engines", {}) if vehicles.STOCK_PHYSICS.is_file() else {}
    scope = ExitStack()
    atexit.register(scope.close)
    WORKER_CENSUS = Census(scope, stock, convert)


def run_chunk(keys):
    census = WORKER_CENSUS
    rows = []
    for key in keys:
        try:
            rows.append(census.inspect(key))
        except SOURCE_ERRORS as error:
            rows.append(dict(asset=label(key), needs=["census error: " + (str(error) or type(error).__name__)[:100]]))
        if len(census.locator.loaded) > 48:
            census.locator.loaded.clear()
    census.locator.loaded.clear()
    errors = census.locator.errors[:]
    census.locator.errors.clear()
    return rows, errors


def role(row):
    kind = row.get("kind", "")
    return "route" if kind in ROUTE_KINDS else "companion" if kind in COMPANION_KINDS else "asset"


def prepare(rows):
    """Companion kinds are judged by their owners: drop their stand-alone 'kind' refusal, keep real gaps."""
    for row in rows:
        if role(row) == "companion":
            row["needs"] = [need for need in row["needs"] if not need.startswith("kind: ")]
    return rows


def summarize(all_rows):
    all_rows = prepare(all_rows)
    newer = [row for row in all_rows if OUT_OF_TARGET in row["needs"]]
    all_rows = [row for row in all_rows if OUT_OF_TARGET not in row["needs"]]
    rows = [row for row in all_rows if role(row) == "asset"]
    companions = [row for row in all_rows if role(row) == "companion"]
    routes = [row for row in all_rows if role(row) == "route"]
    lines = ["# Import gap census", "",
             f"Target: Trainz 12 and older. {len(newer)} indexed assets built for newer Trainz versions are left out "
             "by design and not counted below.", "",
             f"{len(all_rows)} indexed assets: {len(rows)} placeable or vehicle assets, {len(companions)} dependency-only "
             f"assets (bogeys, meshes, products, sounds, interiors ...), {len(routes)} maps and sessions.", ""]
    by_kind = defaultdict(Counter)
    for row in rows:
        kind = row.get("kind", "(no source)")
        by_kind[kind]["total"] += 1
        by_kind[kind]["ready" if not row["needs"] else "blocked"] += 1
    total = len(rows)
    ready = sum(1 for row in rows if not row["needs"])
    lines += [f"{total} assets, {ready} need nothing more from the importer or the content library "
              f"(traincars: check_vehicle_import98 rules; other kinds: import_local_kuid98.unsupported).", "",
              "| Kind | Assets | Ready | Blocked |", "|---|---:|---:|---:|"]
    for kind, counts in sorted(by_kind.items(), key=lambda item: -item[1]["total"]):
        lines.append(f"| {kind} | {counts['total']} | {counts['ready']} | {counts['blocked']} |")

    blocked = [row for row in rows if row["needs"]]
    grouped = [{group(need) for need in row["needs"]} for row in blocked]
    group_any = Counter(name for names in grouped for name in names)
    group_alone = Counter(next(iter(names)) for names in grouped if len(names) == 1)
    lines += ["", "## Gaps grouped by capability", "",
              "Greedy order: add the capability that completes the most assets next. `Alone` = the only gap left.", "",
              "| Step | Capability | Blocks | Alone | Newly ready | Ready total |", "|---:|---|---:|---:|---:|---:|"]
    chosen, admitted = set(), ready
    for step in range(1, len(group_any) + 1):
        open_groups = [names - chosen for names in grouped if names - chosen]
        if not open_groups:
            break
        gain = Counter(next(iter(left)) for left in open_groups if len(left) == 1)
        choice = (gain or Counter(name for left in open_groups for name in left)).most_common(1)[0][0]
        chosen.add(choice)
        now = ready + sum(1 for names in grouped if names <= chosen)
        lines.append(f"| {step} | {choice} | {group_any[choice]} | {group_alone.get(choice, 0)} | {now - admitted} | {now} |")
        admitted = now
    any_count = Counter(need for row in blocked for need in row["needs"])
    sole = Counter(row["needs"][0] for row in blocked if len(row["needs"]) == 1)
    lines += ["", "## Capabilities by assets blocked", "",
              "`Alone` counts assets for which this is the only remaining gap.", "",
              "| Capability | Blocks | Alone | Kinds |", "|---|---:|---:|---|"]
    kinds_of = defaultdict(Counter)
    for row in blocked:
        for need in row["needs"]:
            kinds_of[need][row.get("kind", "?")] += 1
    for need, count in any_count.most_common(60):
        kinds = ", ".join(f"{kind} {n}" for kind, n in kinds_of[need].most_common(4))
        lines.append(f"| {need} | {count} | {sole.get(need, 0)} | {kinds} |")

    lines += ["", "## Greedy order", "", "Add capabilities in this order to admit the most assets at each step.", "",
              "| Step | Capability | Newly ready | Ready total |", "|---:|---|---:|---:|"]
    remaining = [set(row["needs"]) for row in blocked]
    done, admitted = set(), ready
    for step in range(1, 26):
        open_needs = [needs - done for needs in remaining if needs - done]
        if not open_needs:
            break
        # A capability's gain is the number of assets it completes together with those already chosen.
        gain = Counter(next(iter(left)) for left in open_needs if len(left) == 1)
        if gain:
            choice = gain.most_common(1)[0][0]
        else:
            choice = Counter(need for left in open_needs for need in left).most_common(1)[0][0]
        done.add(choice)
        now = ready + sum(1 for needs in remaining if needs <= done)
        lines.append(f"| {step} | {choice} | {now - admitted} | {now} |")
        admitted = now

    missing = Counter()
    for row in all_rows:
        for text in row.get("missingDependencies", []):
            missing[text.split(" ")[0]] += 1
    lines += ["", "## Missing dependencies by dependents (all assets, routes included)", "",
              "| KUID | Assets needing it |", "|---|---:|"]
    lines += [f"| {kuid} | {count} |" for kuid, count in missing.most_common(40)]

    formats = defaultdict(Counter)
    for row in rows:
        for fmt in row.get("formats", []):
            formats[fmt][row.get("kind", "?")] += 1
    lines += ["", "## Referenced file formats", "", "| Format | Assets | Kinds |", "|---|---:|---|"]
    for fmt, kinds in sorted(formats.items(), key=lambda item: -sum(item[1].values())):
        lines.append(f"| .{fmt} | {sum(kinds.values())} | " + ", ".join(f"{k} {n}" for k, n in kinds.most_common(5)) + " |")

    scripts = Counter()
    for row in all_rows:
        if "script" in row:
            scripts[(row.get("kind", "?"), row["script"].get("class", ""), row["script"].get("script", ""))] += 1
    lines += ["", "## Script classes", "", f"{sum(scripts.values())} assets declare a script or class.", "",
              "| Kind | Class | Script | Assets |", "|---|---|---|---:|"]
    lines += [f"| {k} | {c} | {s} | {n} |" for (k, c, s), n in scripts.most_common(40)]

    builds = Counter(row.get("build") or "?" for row in rows)
    lines += ["", "## Authored trainz-build", "", ", ".join(f"{b}: {n}" for b, n in sorted(builds.items()))]
    return "\n".join(lines) + "\n"


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--path-prefix", action="append", default=[], help="only sources whose indexed path starts with this")
    parser.add_argument("--kind", action="append", default=[], help="only these kinds (lowercase)")
    parser.add_argument("--asset", action="append", default=[], metavar="USER:CONTENT:REVISION",
                        help="recheck a selected indexed identity (repeatable)")
    parser.add_argument("--limit", type=int)
    parser.add_argument("--convert", action="store_true", help="also run the host conversion for assets with no other gap")
    parser.add_argument("--workers", type=int, default=8)
    parser.add_argument("--include-fixtures", action="store_true", help="also count the synthetic importer fixtures")
    parser.add_argument("--from-json", type=Path, help="re-summarize an existing census.json without scanning")
    args = parser.parse_args(argv)
    if args.from_json:
        rows = json.loads(args.from_json.read_bytes())["assets"]
        if not args.include_fixtures:
            rows = [row for row in rows if int(row["asset"].split(":")[0]) not in FIXTURE_USERS]
        for row in rows:
            row["needs"] = [OUT_OF_TARGET if need == "beyond Trainz 12 build" else need for need in row["needs"]]
        text = summarize(rows)
        args.out.mkdir(parents=True, exist_ok=True)
        (args.out / "CENSUS.md").write_text(text, encoding="utf-8")
        print(text[:8000])
        return 0
    started = time.perf_counter()
    keys = population(args.path_prefix, set(args.kind), args.include_fixtures)
    if args.asset:
        requested = set(args.asset)
        keys = [key for key in keys if label(key) in requested]
        unknown = requested - {label(key) for key in keys}
        if unknown:
            parser.error("requested assets not in the selected census: " + ", ".join(sorted(unknown)))
    if args.limit:
        keys = keys[:args.limit]
    size = max(8, min(40, len(keys) // (args.workers * 4) or 8))
    jobs = [keys[start:start + size] for start in range(0, len(keys), size)]
    rows, errors = [], []
    with ProcessPoolExecutor(max_workers=args.workers, initializer=init_worker, initargs=(args.convert,)) as pool:
        futures = [pool.submit(run_chunk, job) for job in jobs]
        for done, future in enumerate(as_completed(futures), 1):
            chunk_rows, chunk_errors = future.result()
            rows.extend(chunk_rows)
            errors.extend(chunk_errors)
            if done % 5 == 0 or done == len(futures):
                print(f"{len(rows)}/{len(keys)} assets, {time.perf_counter() - started:.0f} s", flush=True)
    order = {label(key): number for number, key in enumerate(keys)}
    rows.sort(key=lambda row: order.get(row["asset"], len(order)))
    args.out.mkdir(parents=True, exist_ok=True)
    report = dict(schema="trainzlab-import-gap-census/1", assets=rows, sourceErrors=errors[:200],
                  seconds=round(time.perf_counter() - started, 1))
    (args.out / "census.json").write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8")
    text = summarize(rows)
    (args.out / "CENSUS.md").write_text(text, encoding="utf-8")
    print(text[:6000])
    print(f"{len(rows)} assets in {report['seconds']} s -> {args.out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
