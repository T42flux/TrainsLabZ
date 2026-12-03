"""Import scoreboard (Claude, 2 December 2026): how many local Trainz 12-and-older assets the game itself imports, and
why each of the others doesn't. One command, every asset, a few minutes.

  python -B build98-delivery-20261124/import_scoreboard98.py                    # newest numbered build, every asset
  python -B build98-delivery-20261124/import_scoreboard98.py --lane A           # one helper lane (quick recheck)
  python -B build98-delivery-20261124/import_scoreboard98.py --kind scenery     # one category
  python -B build98-delivery-20261124/import_scoreboard98.py --asset 60238:44:2 --asset 44482:26010:1
  python -B build98-delivery-20261124/import_scoreboard98.py --build 765        # a chosen numbered build

Every asset's local source (the downloaded DLS CDPs, loose KUID folders) goes through the game's own Classic intake and
desktop startup publication: Build98ImportScoreboardProbe.cs is compiled against the build's TrainzLab.dll and run in
parallel slices, one fresh game state per archive. A CDP owner that does not publish with its archive is retried
alone. So the count measures the game's reader, the one the Windows Import folder and the Android picker use.
An asset whose exact KUID and revision is already in the build's stock content counts as ready (the game correctly
skips importing a duplicate).
Assets deferred on a missing KUID are also retested with local providers. The first result stays in the receipt and
the second pass only counts assets published by the game from the combined local sources.

The asset list (which assets exist, their kind and trainz-build, which are in scope) comes from the host census
(`--universe`, default `scoreboard/universe-census.json`). Refresh it with `census_import_gaps98.py` only when new
content is added. TS12 built-in assets that live inside TS12 `.ja` archives are listed but not counted.

Output: `build98-delivery-20261124/scoreboard/<run>/SCOREBOARD.md` and `scoreboard.json`. A full run of a numbered
build (no --lane/--kind/--asset/--limit) becomes the baseline that later runs are compared with, and is copied to
`scoreboard/LATEST.md`. Side builds (try_supplier98.py) and partial runs are compared but never become the baseline.
Only the newest 8 runs are kept. Exit code 0: ok; 1: probe problems; 2: something that imported before is blocked now.
"""
import argparse
from collections import Counter, defaultdict
import datetime as dt
import json
import os
from pathlib import Path
import re
import shutil
import sqlite3
import subprocess
import sys
import time

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
sys.path.insert(0, str(HERE))
import census_import_gaps98 as census  # noqa: E402  scope rules: role(), prepare(), OUT_OF_TARGET
from select_compiled_classic_census98 import archive_case  # noqa: E402  CDP owner framing (Codex)

VALIDATION = ROOT / "TrainsLabZ" / "artifacts" / "build93-validation-20261109"
BOARD = HERE / "scoreboard"
PROBE = HERE / "Build98ImportScoreboardProbe.cs"
FAST_CHECK = ROOT / "TrainsLabZ" / "tools" / "migration" / "run_fast_check83.py"
INDEX = ROOT / "wq-index" / "wq.sqlite"
KEEP_RUNS = 8
DEPENDENCY_ROUNDS = 8
DEPENDENCY_SOURCES = 24
LOCAL_PROVIDERS = "with local providers"
ERAS = [("UTC (1.x)", 0, 2.0), ("TRS2004 (2.0-2.4)", 2.0, 2.5), ("TRS2006/TC (2.5-2.8)", 2.5, 2.9),
        ("TS2009/TS2010 (2.9-3.4)", 2.9, 3.5), ("TS12 (3.5-3.8)", 3.5, 3.85)]
# Helper lanes: kinds that share reader code go to one helper. A gate belongs to the lane that has most of its
# assets, so two helpers never fix the same gate. Lane F waits for the user's scripts decision (IMPORTER-GENERAL98.md).
LANES = [("A", "Scenery", ("scenery", "groundtexture", "html-asset", "tni-render-plugin")),
         ("B", "Signals, junctions and speed boards", ("mosignal", "mojunction", "mospeedboard")),
         ("C", "Track, bridges and other splines", ("track", "bridge")),
         ("D", "Rolling stock and drivers", ("traincar", "drivercharacter")),
         ("E", "Kinds the game has but the reader does not take yet", ("mocrossing", "turntable", "fixedtrack", "water2")),
         ("F", "Scripted kinds (after lanes A to E, user 2 December)", ("industry", "drivercommand", "behavior"))]
LANE_OF = {kind: letter for letter, _, kinds in LANES for kind in kinds}
SCRIPT_GATE = re.compile(r"(?<!sound)script|runtime class", re.I)


def era(build):
    try:
        value = float(build)
    except (TypeError, ValueError):
        return "build not stated"
    return next((name for name, low, high in ERAS if low <= value < high), "build not stated")


def find_build(choice):
    if choice:
        path = Path(choice)
        if not path.is_dir():
            number = re.sub(r"^(stage-)?r?98-?|^r", "", choice)
            path = VALIDATION / f"stage-r98-{number}"
    else:
        numbered = []
        for path in VALIDATION.glob("stage-r98-*"):
            match = re.fullmatch(r"stage-r98-(\d+)", path.name)
            if match:
                numbered.append((int(match.group(1)), path))
        path = None
        for _, candidate in sorted(numbered, reverse=True):
            if ((candidate / "package-manifest.json").is_file() and (candidate / "TrainzLab.dll").is_file()
                    and (candidate / "TrainzResources/prebuilt/assets-index.json").is_file()):
                path = candidate
                break
    if path is None or not (path / "TrainzLab.dll").is_file():
        sys.exit(f"No staged build with TrainzLab.dll found ({choice or 'newest stage-r98-<n>'}).")
    return path.resolve()


def load_universe(path):
    data = json.loads(path.read_text(encoding="utf-8-sig"))
    rows = census.prepare(data["assets"])
    return [row for row in rows if census.OUT_OF_TARGET not in row["needs"]]


def locate_sources(rows):
    """Map each in-scope asset to the exact local file or folder that provides it (via the wq index)."""
    db = sqlite3.connect(INDEX.resolve().as_uri() + "?mode=ro", uri=True)
    cdps, folders, builtin, missing = defaultdict(dict), {}, [], []
    for row in rows:
        source, provider = row.get("source") or "", row.get("provider")
        if not provider:
            missing.append((row, "no readable local source"))
            continue
        base, revision = provider.rsplit(":", 1)
        if source.startswith("ja:"):
            builtin.append(row)
        elif source.startswith("cdp:"):
            name = source[4:].casefold()
            matches = [(ROOT / path, int(rev or 0)) for path, rev in
                       db.execute("SELECT path, rev FROM cdp WHERE kuid = ?", (base,))
                       if Path(path).name.casefold() == name]
            live = [(path.resolve(), rev) for path, rev in matches if path.is_file()]
            paths = sorted({path for path, rev in live if rev == int(revision)}, key=str)
            if not paths:  # a revision the index stores differently: fall back to the file name alone
                paths = sorted({path for path, _ in live}, key=str)
            original = [p for p in paths if "build98-delivery" not in str(p)] or paths
            if not original:
                missing.append((row, "source archive no longer on disk"))
                continue
            cdps[original[0]].setdefault(provider, {"provider": provider, "requests": []})["requests"].append(row)
        elif source.startswith("folder:"):
            found = [Path(abs_path).parent for abs_path, rev in db.execute("SELECT abs, rev FROM assets WHERE kuid = ?", (base,))
                     if int(rev or 0) == int(revision) and Path(abs_path).is_file()]
            if found:
                folders[row["asset"]] = (found[0], provider)
            else:
                missing.append((row, "source folder no longer on disk"))
        else:
            missing.append((row, "no readable local source"))
    return cdps, folders, builtin, missing


def build_cases(cdps, folders, cache_path):
    cache = json.loads(cache_path.read_text(encoding="utf-8")) if cache_path.is_file() else {}
    fresh, cases, issues = {}, [], []
    for path, providers in sorted(cdps.items(), key=lambda item: str(item[0])):
        try:
            stat = path.stat()
        except OSError as error:
            issues.append({"path": str(path), "reason": str(error), "providers": sorted(providers)})
            continue
        token = f"{stat.st_size}:{int(stat.st_mtime)}"
        entry = cache.get(str(path))
        if not entry or entry["token"] != token:
            try:
                framed = archive_case(path, [])
            except (OSError, ValueError) as error:
                issues.append({"path": str(path), "reason": str(error), "providers": sorted(providers)})
                continue
            entry = {"token": token, "headerVersion": framed["headerVersion"],
                     "owners": [{"ordinal": o["ordinal"], "key": o["key"], "offset": o["offset"], "length": o["length"]}
                                for o in framed["originalOwners"]]}
        fresh[str(path)] = entry
        by_key = defaultdict(list)
        for owner in entry["owners"]:
            by_key[owner["key"]].append(owner["ordinal"])
        cases.append({"id": len(cases), "type": "cdp", "path": str(path), "size": stat.st_size,
                      "headerVersion": entry["headerVersion"], "owners": entry["owners"],
                      "expected": [{"provider": p, "ownerOrdinals": by_key.get(p, [])} for p in sorted(providers)]})
    for asset, (folder, provider) in sorted(folders.items()):
        cases.append({"id": len(cases), "type": "folder", "path": str(folder), "size": 0,
                      "headerVersion": 0, "owners": [], "expected": [{"provider": provider, "ownerOrdinals": []}]})
    cache.update(fresh)
    cache_path.write_text(json.dumps(cache), encoding="utf-8")
    return cases, issues


def compile_probe(stage, assets, run):
    """Compile the probe once against the build (the fast-check cache reuses it), then return its run command."""
    empty = run / "compile-cases.json"
    empty.write_text(json.dumps({"cases": []}), encoding="utf-8")
    env = dict(os.environ, B98_SCOREBOARD_CASES=str(empty), B98_SCOREBOARD_RESULT=str(run / "compile-result.jsonl"),
               B98_SCOREBOARD_ASSETS=str(assets), BUILD93_PAYLOAD=str(stage))
    started = time.time()
    with (run / "compile.log").open("wb") as log:
        process = subprocess.run([sys.executable, "-B", str(FAST_CHECK), "--source", str(PROBE), "--candidate", str(stage),
                                  "--out", str(run / "compile")], cwd=ROOT, env=env, stdout=log, stderr=subprocess.STDOUT)
    execution = run / "compile" / "execution.json"
    if not execution.is_file():
        tail = (run / "compile.log").read_text(encoding="utf-8", errors="replace")[-3000:]
        sys.exit(f"Probe compile failed (exit {process.returncode}). See {run / 'compile.log'}\n{tail}")
    data = json.loads(execution.read_text(encoding="utf-8"))
    if not data.get("command"):
        sys.exit(f"Probe compile produced no runnable command. See {run / 'compile'}")
    print(f"probe ready in {time.time() - started:.0f} s ({'reused' if data.get('runnerReused') else 'compiled'})", flush=True)
    return data


def run_slices(cases, workers, execution, stage, assets, run, timeout):
    slices = [[] for _ in range(max(1, min(workers, len(cases))))]
    for index, case in enumerate(sorted(cases, key=lambda c: -c["size"])):
        slices[index % len(slices)].append(case)
    processes = []
    for number, chunk in enumerate(slices):
        folder = run / f"slice-{number:02d}"
        folder.mkdir()
        (folder / "cases.json").write_text(json.dumps({"cases": chunk}), encoding="utf-8")
        env = dict(os.environ, **execution.get("environment", {}), B98_SCOREBOARD_CASES=str(folder / "cases.json"),
                   B98_SCOREBOARD_RESULT=str(folder / "result.jsonl"), B98_SCOREBOARD_ASSETS=str(assets),
                   BUILD93_PAYLOAD=str(stage), DOTNET_CLI_HOME=str(folder / "dotnet-home"), DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1")
        log = (folder / "process.log").open("wb")
        command = [*execution["command"][:-1], str(folder)]
        processes.append((number, folder, log, subprocess.Popen(command, cwd=execution.get("cwd", str(ROOT)), env=env, stdout=log,
                                                                 stderr=subprocess.STDOUT,
                                                                 creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))))
    deadline = time.time() + timeout
    results, problems = {}, []
    for number, folder, log, process in processes:
        try:
            process.wait(timeout=max(1, deadline - time.time()))
        except subprocess.TimeoutExpired:
            process.kill()
            problems.append(f"slice {number} timed out after {timeout} s")
        log.close()
        if process.returncode not in (0, None):
            problems.append(f"slice {number} exited {process.returncode} (see {folder / 'process.log'})")
        result = folder / "result.jsonl"
        if result.is_file():
            for line in result.read_text(encoding="utf-8").splitlines():
                record = json.loads(line)
                if record.get("record") == "case":
                    results[record["id"]] = record
    return results, problems


KUID = re.compile(r"<?kuid2?[: ]-?\d+[: ]\d+(?:[: ]\d+)?>?|-?\d+:\d+:\d+|-?\d+:\d+", re.I)
DATA_TYPES = ("InvalidDataException: ", "NotSupportedException: ", "FormatException: ", "KeyNotFoundException: ",
              "IOException: ", "ArgumentException: ", "OverflowException: ", "JsonException: ", "OperationCanceledException: ")


REQUIRES = re.compile(r"requires\s+(?:<?kuid2?[: ])?(-?\d+[: ]\d+(?:[: ]\d+)?)", re.I)
NEEDS_EXACT = re.compile(r"needs exact [a-z-]+\s+(-?\d+:\d+:\d+)", re.I)


def gate_text(text):
    text = text.strip()
    text = re.sub(r"^[\w.+]*PortableDependencyUnavailable\d*: ", "", text)
    for prefix in DATA_TYPES:
        if text.startswith(prefix):
            text = text[len(prefix):]
            break
    if REQUIRES.search(text) and "dependency" in text.lower():
        return "missing dependency (not in the archive, the game or the imports)"
    text = text.split(" at TrainzLab.", 1)[0]
    # The same gate in different files reads the same: drop mesh, texture and byte names.
    text = re.sub(r"(?:\[[0-9A-Fa-f]{2}\])+", "[..]", text)
    text = re.sub(r"^Classic IM [^:]+?\.(?:im|pm|lm): ", "Classic IM mesh: ", text, flags=re.I)
    text = re.sub(r"^[^:]+?\.im: unsupported MATL type .*?(m\.\w+)$", r"IM mesh: unsupported MATL type \1", text, flags=re.I)
    text = re.sub(r"^[^:]+?\.im: ", "IM mesh: ", text, flags=re.I)
    text = re.sub(r"(Expected one authored Classic scenery IM/PM mesh at) .*$", r"\1 <mesh>", text)
    text = re.sub(r"(Ambiguous packaged members for authored scenery texture:) .*$", r"\1 <texture>", text)
    text = re.sub(r"^(Baked Classic \.texture) [^:]+:", r"\1:", text)
    text = KUID.sub("<kuid>", text)
    text = re.sub(r"\d+", "#", text)
    text = re.sub(r"\s+", " ", text)
    text = text.replace("–", "-").replace("—", "-").replace("‘", "'").replace("’", "'")
    return text.encode("ascii", "replace").decode("ascii")[:220]


def judge(row, record, stock):
    """Return (ready, gate, detail, how) for one asset from its case record."""
    provider = row["provider"]
    if tuple(int(x) for x in provider.split(":")) in stock:
        return True, "", "", "already in the game's stock content"
    if record is None:
        return False, "not tested (probe slice failed)", "", ""
    if record.get("inputError"):
        return False, "unreadable source file", record["inputError"], ""
    original = record.get("original") or {}
    if provider in original.get("published", []):
        return True, "", "", "archive"
    alone = (record.get("isolated") or {}).get(provider)
    if alone and provider in alone.get("published", []):
        return True, "", "", "owner alone"
    attempt = alone or original
    log = attempt.get("log") or []
    mention = next((line for line in log if provider.rsplit(":", 1)[0] in line), log[0] if log else "")
    if attempt.get("queueError"):
        return False, gate_text(attempt["queueError"]), attempt["queueError"], "refused"
    if attempt.get("startupError"):
        return False, "startup failed: " + gate_text(attempt["startupError"]), attempt["startupError"], "startup"
    if provider not in attempt.get("queued", []):
        return False, "game intake did not queue this asset", mention, "not queued"
    if attempt.get("deferred"):
        return False, "deferred at startup: " + gate_text(mention.split(": ", 1)[-1]) if mention else "deferred at startup",\
            mention, "deferred"
    return False, "queued but not published: " + gate_text(mention.split(": ", 1)[-1]) if mention else "queued but not published",\
        mention, "unpublished"


def missing_requirements(messages):
    keys = {}
    for message in messages:
        normalized = message.lower()
        if "classic vehicle dependencies must accompany the traincar" in normalized:
            keys.update((match.group(1), True) for match in NEEDS_EXACT.finditer(message))
        if "dependency" in normalized:
            for match in REQUIRES.finditer(message):
                parts = match.group(1).replace(" ", ":").split(":")
                keys.setdefault(":".join(parts if len(parts) == 3 else [*parts, "0"]), False)
    return dict(sorted(keys.items()))


def local_source(row, frames):
    cdps, folders, _, missing = locate_sources([row])
    provider = row["provider"]
    if folders:
        path, _ = next(iter(folders.values()))
        return {"type": "folder", "path": str(path), "provider": provider, "size": 0}, ""
    if not cdps:
        return None, missing[0][1] if missing else "no local CDP or loose folder"
    path = next(iter(cdps))
    try:
        if path not in frames:
            frames[path] = archive_case(path, [])
        archive = frames[path]
    except (OSError, ValueError) as error:
        return None, f"{path}: {error}"
    owners = [{name: item[name] for name in ("key", "offset", "length")} for item in archive["originalOwners"]]
    selected = [owner for owner in owners if owner["key"] == provider]
    if len(selected) != 1:
        return None, f"{path}: expected one original owner frame for {provider}, found {len(selected)}"
    return {"type": "cdp", "path": str(path), "provider": provider, "size": archive["length"],
            "sha256": archive["sha256"], "owners": owners}, ""


def retest_dependencies(rows, universe, *, workers, execution, stage, assets, run, deadline):
    eligible = defaultdict(dict)
    direct_sources = {}
    for row in universe:
        key = row.get("provider")
        if key and (row.get("source") or "").startswith(("cdp:", "folder:")):
            base, version = key.rsplit(":", 1)
            eligible[base].setdefault(int(version), row)
            direct_sources.setdefault(key, row)

    frames, located = {}, {}

    def source_for(candidate):
        key = candidate["provider"]
        if key not in located:
            located[key] = local_source(candidate, frames)
        return located[key]

    pending = []
    for row in rows:
        if row["ready"]:
            continue
        keys = missing_requirements([row["detail"]])
        if not keys:
            continue
        active, failure = source_for(direct_sources.get(row["provider"], row))
        trial = {"target": {"provider": row["provider"], "path": active["path"] if active else None,
                            "error": failure}, "requests": {}, "unresolved": list(keys), "attempts": []}
        row["dependencyRetest"] = trial
        if active:
            pending.append((row, {active["provider"]: active}, keys))

    problems = []
    for round_number in range(1, DEPENDENCY_ROUNDS + 1):
        cases, submitted = [], []
        if not pending:
            break
        timeout = int(deadline - time.time())
        if timeout < 1:
            problems.append("local-provider retests exhausted the whole probe timeout")
            break
        for row, sources, keys in pending:
            trial = row["dependencyRetest"]
            added = False
            for key, exact in keys.items():
                previous = trial["requests"].get(key)
                if previous and (previous["exact"] or not exact):
                    continue
                base, version = key.rsplit(":", 1)
                candidates = eligible.get(base, {})
                versions = [int(version)] if exact else [v for v in sorted(candidates) if v >= int(version)]
                options = [candidates[v] for v in versions if v in candidates]
                choice = {"exact": exact, "candidates": []}
                trial["requests"][key] = choice
                if len(sources) >= DEPENDENCY_SOURCES:
                    choice["error"] = "source limit reached"
                    continue
                for candidate in options:
                    provider = candidate["provider"]
                    source, failure = source_for(candidate)
                    choice["candidates"].append({"provider": provider, "source": candidate["source"],
                                                 "path": source["path"] if source else None, "error": failure})
                    if not source:
                        continue
                    choice["selected"] = provider
                    if provider not in sources:
                        sources[provider] = source
                        added = True
                    break
                if not options:
                    choice["error"] = "no in-scope local source at the exact revision" if exact else \
                        "no in-scope local source at the requested revision or later"
            if not added:
                continue
            case = {"id": len(cases), "type": "dependencies", "path": trial["target"]["path"], "expected": [],
                    "size": sum(source["size"] for source in sources.values()), "sources": list(sources.values())}
            cases.append(case)
            submitted.append((row, sources))
        if not cases:
            break
        folder = run / "dependencies" / f"round-{round_number:02d}"
        folder.mkdir(parents=True)
        print(f"local providers round {round_number}: {len(cases)} closures", flush=True)
        results, failures = run_slices(cases, workers, execution, stage, assets, folder, timeout)
        problems.extend(f"local providers round {round_number}: {failure}" for failure in failures)
        pending = []
        for index, (row, sources) in enumerate(submitted):
            trial = row["dependencyRetest"]
            record = results.get(index) or {"inputError": "probe case did not report a result"}
            trial["attempts"].append({"round": round_number, "providers": list(sources), "result": record})
            tested = record.get("original") or {}
            errors = [tested.get(field) for field in ("queueError", "startupError", "packageError")]
            if not any(errors) and set(sources) <= set(tested.get("queued", [])) and set(sources) <= set(tested.get("published", [])):
                row.update(ready=True, gate="", detail="", how=LOCAL_PROVIDERS)
                trial["unresolved"] = []
                continue
            keys = missing_requirements([*filter(None, errors), *(tested.get("log") or [])])
            if keys:
                trial["unresolved"] = list(keys)
                pending.append((row, sources, keys))
    return problems


RIGHTS_REFUSAL = re.compile(
    r"\b(?:is payware or rights-restricted|has rights-restricted metadata|is restricted or payware)\b", re.I
)
SOURCE_ABSENT = {"source archive no longer on disk", "source folder no longer on disk"}


def indexed_sources(db, key, exact):
    base, revision = key.rsplit(":", 1)
    wanted = int(revision)
    matches = set()
    for query, root in (
        ("SELECT path, rev FROM cdp WHERE kuid = ?", ROOT),
        ("SELECT abs, rev FROM assets WHERE kuid = ?", Path()),
    ):
        for path, found in db.execute(query, (base,)):
            # Negative-author CDP names may omit the special stock revision.
            found = int(found if found is not None else 127 if query.startswith("SELECT path") and base.startswith("-") else 0)
            if (found == wanted if exact else found >= wanted) and (root / path).is_file():
                matches.add(str((root / path).resolve()))
    return sorted(matches)


def blocker(row, db, stock, source, issue):
    """Classify the last observed intake gate, keeping the single and grouped evidence intact."""
    gate = row["gate"]
    details = [row["detail"]] if row["detail"] else []
    evidence = [f"Input: {source or row.get('source') or 'no source in the fixed census'}"]
    category = "capabilityGap"
    trial = row.get("dependencyRetest") or {}
    attempts = trial.get("attempts") or []
    if attempts:
        last = attempts[-1]
        result = last["result"]
        attempt = result.get("original") or {}
        latest = [attempt[field] for field in ("queueError", "startupError", "packageError") if attempt.get(field)]
        if result.get("inputError"):
            latest.append(result["inputError"])
        if not latest:
            latest = [line for line in attempt.get("log", []) if "requires " in line.lower()]
        evidence.append(f"Grouped intake round {last['round']} with {', '.join(last['providers'])}")
        details = latest
    evidence.extend(details or [gate])
    if issue:
        evidence.append(f"Source framing failed: {issue['path']} â€” {issue['reason']}")
    elif any(RIGHTS_REFUSAL.search(line.splitlines()[0]) for line in details if line):
        category = "missingContent"
    elif gate in SOURCE_ABSENT:
        category = "missingContent"
    elif gate == "no readable local source":
        files = indexed_sources(db, row["provider"], False)
        if files:
            evidence.append("Local indexed source found. The fixed census did not identify a usable owner: " + ", ".join(files))
        else:
            evidence.append("No live provider in the local archive and loose-folder index at this revision or later")
            category = "missingContent"
    elif any("Classic scenery SoundScript is missing its attached recording:" in line for line in details):
        category = "missingContent"
    else:
        keys = missing_requirements(details)
        requests = trial.get("requests") or {}
        absent = []
        for key, exact in keys.items():
            request = requests.get(key, {})
            if request.get("selected") and attempts and request["selected"] in attempts[-1]["providers"]:
                evidence.append(f"{key}: grouped intake included provider {request['selected']} and still refused it")
                continue
            user, asset, revision = map(int, key.split(":"))
            installed = any(u == user and a == asset and (v == revision if exact else v >= revision)
                            for u, a, v in stock)
            files = indexed_sources(db, key, exact)
            if installed or files:
                evidence.append(f"{key}: matching provider exists in " + ("the stock index" if installed else ", ".join(files)))
                continue
            if request.get("error", "").startswith("no in-scope local source"):
                evidence.append(f"{key}: {request['error']}; no match in the stock or indexed local files")
                absent.append(key)
            else:
                evidence.append(f"{key}: no confirmed absence; local provider retest must resolve it")
        if keys and len(absent) == len(keys):
            category = "missingContent"
        if not details and (attempts or gate.startswith("not tested")):
            evidence.append("No conclusive probe result; requires a repeat")
    return {"category": category, "evidence": evidence}


def classify_blockers(rows, cases, issues, stock):
    paths = {entry["provider"]: case["path"] for case in cases for entry in case["expected"]}
    source_issues = {key: issue for issue in issues for key in issue["providers"]}
    with sqlite3.connect(INDEX.resolve().as_uri() + "?mode=ro", uri=True) as db:
        for row in rows:
            if not row["ready"]:
                key = row["provider"]
                row["blocker"] = blocker(row, db, stock, paths.get(key), source_issues.get(key))
    return dict(Counter(row["blocker"]["category"] for row in rows if "blocker" in row))


def blocker_cell(text):
    return " ".join(text.split()).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace("|", "&#124;")


def previous_full():
    pointer = BOARD / "latest-full.txt"
    if pointer.is_file():
        path = BOARD / pointer.read_text(encoding="utf-8").strip() / "scoreboard.json"
        if path.is_file():
            return json.loads(path.read_text(encoding="utf-8"))
    return None


def table(header, rows):
    out = ["| " + " | ".join(header) + " |", "|" + "|".join("---:" if h.startswith("#") or h in ("Ready", "Blocked", "Assets", "Total", "Share") else "---"
                                                           for h in header) + "|"]
    out += ["| " + " | ".join(str(c) for c in r) + " |" for r in rows]
    return out


def changes(rows, before):
    """(text, up, down) against an earlier run's rows, matched by provider."""
    if not before:
        return "", [], []
    old = {r["provider"]: r for r in before["rows"]}
    common = [r for r in rows if r["provider"] in old]
    up = [r for r in common if r["ready"] and not old[r["provider"]]["ready"]]
    down = [r for r in common if not r["ready"] and old[r["provider"]]["ready"]]
    was, now = sum(old[r["provider"]]["ready"] for r in common), sum(r["ready"] for r in common)
    text = (f"Since the last full run ({before['run']['build']}, {before['run']['when']}): {was} -> {now} of "
            f"{len(common)}, +{len(up)} newly ready, -{len(down)} newly blocked.")
    return text, up, down


def direct_regressions(rows, before):
    if not before:
        return []
    old = {r["provider"] for r in before["rows"] if r.get("direct", r)["ready"]}
    return [r for r in rows if r["provider"] in old and not r["direct"]["ready"]]


def gate_lane(members):
    votes = Counter(LANE_OF.get(r["kind"], "-") for r in members)
    return max(votes, key=lambda lane: (votes[lane], -ord(lane[0])))


def report(rows, builtin, run_info, before, partial):
    ready = [r for r in rows if r["ready"]]
    lines = [f"# Import scoreboard: {run_info['build']}", "",
             f"{run_info['when']} - {run_info['seconds']:.0f} s - {run_info['cases']} sources - "
             f"universe `{run_info['universe']}`" + (" - partial run" if partial else ""), ""]
    headline = f"**{len(ready)} of {len(rows)}** Trainz 12-and-older assets import through the game's own reader ({len(ready) / max(len(rows), 1):.0%})."
    lines.append(headline)
    lines += ["", f"**{sum(r['direct']['ready'] for r in rows)} of {len(rows)}** ready on the single-source pass."]
    since, up, down = changes(rows, before)
    if before:
        lines += ["", since]
    lines += ["", "Run it again after each batch. The ready count should only go up; anything under *Newly blocked* is a regression.", ""]

    lines += ["", "## Remaining asset blockers", ""]
    counts = run_info["blockers"]
    lines += [f"**{counts.get('capabilityGap', 0)} capability gaps** and "
              f"**{counts.get('missingContent', 0)} missing-content blockers** (assets counted once).",
              "", "A capability gap includes inconclusive reader or probe failures until source evidence establishes "
              "an absent file, provider or existing rights exclusion."]
    for category, title in (("capabilityGap", "Capability gaps"), ("missingContent", "Missing content")):
        members = [r for r in rows if r.get("blocker", {}).get("category") == category]
        lines += ["", f"### {title}", ""]
        lines += table(["KUID", "Kind", "Recorded gate", "Evidence"],
                       [[r["provider"], r["kind"] or "unknown", blocker_cell(r["gate"]),
                         "<br>".join(blocker_cell(line.splitlines()[0]) for line in r["blocker"]["evidence"] if line.strip())]
                        for r in members]) if members else ["None."]

    lines += ["", "## By Trainz version", ""]
    by_era = defaultdict(Counter)
    for r in rows:
        by_era[era(r["build"])]["total"] += 1
        by_era[era(r["build"])]["ready"] += r["ready"]
    lines += table(["Era", "Ready", "Total", "Share"],
                   [[name, by_era[name]["ready"], by_era[name]["total"], f"{by_era[name]['ready'] / max(by_era[name]['total'], 1):.0%}"]
                    for name in [e[0] for e in ERAS] + ["build not stated"] if by_era[name]["total"]])

    gates = defaultdict(list)
    for r in rows:
        if not r["ready"]:
            gates[r["gate"]].append(r)
    ordered = sorted(gates.items(), key=lambda kv: (-len(kv[1]), kv[0]))
    owner = {g: gate_lane(m) for g, m in ordered}

    lines += ["", "## Helper lanes", "",
              "One helper per lane. Work your lane's gates (the Lane column below) from the top. When none is left that "
              "you can fix from the source, take the next lane that has no helper. Fix the gate, not the asset.", ""]
    lane_rows = []
    for letter, title, kinds in LANES + [("-", "Kind unavailable in the census", ())]:
        members = [r for r in rows if LANE_OF.get(r["kind"], "-") == letter]
        if not members:
            continue
        blocked = sum(not r["ready"] for r in members)
        per_kind = Counter(r["kind"] or "(unknown)" for r in members)
        kind_text = ", ".join(f"{k} {sum(r['ready'] for r in members if (r['kind'] or '(unknown)') == k)}/{n}"
                              for k, n in per_kind.most_common())
        top = [f"{len(m)} x {g}" for g, m in ordered if owner[g] == letter][:3]
        lane_rows.append([f"{letter} {title}", kind_text, f"{len(members) - blocked}/{len(members)}", blocked,
                          "<br>".join(x.replace("|", "/") for x in top) or "-"])
    lines += table(["Lane", "Kinds (ready/total)", "Ready", "Blocked", "Biggest gates"], lane_rows)

    lines += ["", "## Gates, biggest first", "",
              "A gate is the first thing that stops an asset in the game's reader. Fixing a gate unblocks those assets or "
              "shows their next gate on the next run. *script* marks gates that need the GameScript runtime (after lanes A to E).", ""]
    lines += table(["#", "Lane", "Gate", "Assets", "Kinds", "Examples"],
                   [[i + 1, owner[g], g.replace("|", "/") + (" *script*" if SCRIPT_GATE.search(g) else ""), len(m),
                     ", ".join(f"{k} {n}" for k, n in Counter(r["kind"] or "(unknown)" for r in m).most_common(3)),
                     ", ".join(r["provider"] for r in m[:3])]
                    for i, (g, m) in enumerate(ordered)])

    if before:
        lines += ["", "## Changes since the last full run", ""]
        direct_down = direct_regressions(rows, before)
        if up:
            lines += ["Newly ready: " + ", ".join(f"{r['provider']} ({r['kind']})" for r in up[:60]) + (" ..." if len(up) > 60 else ""), ""]
        if down:
            lines += ["**Newly blocked (regressions):**", ""]
            lines += [f"- {r['provider']} ({r['kind']}): {r['gate']}" for r in down]
            lines.append("")
        if direct_down:
            lines += ["**Newly blocked on the single-source pass (regressions):**", ""]
            lines += [f"- {r['provider']} ({r['kind']}): {r['direct']['gate']}" for r in direct_down]
            lines.append("")
        if not up and not down and not direct_down:
            lines += ["No change.", ""]
    needed = Counter()
    for r in rows:
        if not r["ready"]:
            trial = r.get("dependencyRetest") or {}
            needed.update(trial.get("unresolved", list(missing_requirements([r["detail"]]))))
    if needed:
        lines += ["", "## Missing dependencies", "", "Assets that wait for a KUID nobody has imported yet:", ""]
        lines += table(["KUID needed", "Assets"], needed.most_common(25))
    how = Counter(r["how"] for r in rows if r["ready"] and r["how"] != LOCAL_PROVIDERS)
    lines += ["", "Ready because: " + (", ".join(f"{n} {k}" for k, n in how.most_common()) or "0 single-source results") + ".",
              "", f"Ready because: {sum(r['how'] == LOCAL_PROVIDERS for r in ready)} {LOCAL_PROVIDERS}."]
    lines += ["", "## Not counted", "",
              f"- {len(builtin)} TS12 built-in assets that only exist inside TS12 `.ja` archives (not player imports).",
              f"- Probe problems: {', '.join(run_info['problems']) or 'none'}. Source issues: {run_info['issues']}.", ""]
    return "\n".join(lines)


def prune():
    runs = sorted([p for p in BOARD.iterdir() if p.is_dir() and re.match(r"\d{8}-\d{6}", p.name)], key=lambda p: p.name)
    keep = set(p.name for p in runs[-KEEP_RUNS:])
    pointer = BOARD / "latest-full.txt"
    if pointer.is_file():
        keep.add(pointer.read_text(encoding="utf-8").strip())
    for path in runs:
        if path.name not in keep and path.resolve().parent == BOARD.resolve():
            shutil.rmtree(path, ignore_errors=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--build", help="numbered build (765, r98-765) or a stage folder; default: newest stage-r98-<n>")
    parser.add_argument("--universe", type=Path, default=BOARD / "universe-census.json",
                        help="host census.json listing the assets (refresh only when new content is added)")
    parser.add_argument("--kind", action="append", default=[], help="only this category (repeatable)")
    parser.add_argument("--lane", action="append", default=[], choices=[letter for letter, _, _ in LANES],
                        help="only this helper lane's kinds (repeatable)")
    parser.add_argument("--asset", action="append", default=[], help="only this KUID (repeatable)")
    parser.add_argument("--limit", type=int, help="only the first N source archives (smoke test of the tool)")
    parser.add_argument("--workers", type=int, default=6)
    parser.add_argument("--timeout", type=int, default=1800, help="seconds for the whole probe run")
    parser.add_argument("--assets", type=Path, help="content folder instead of the build's own TrainzResources "
                        "(try_supplier98.py light stages: the game refuses content behind a junction)")
    args = parser.parse_args()
    started = time.time()
    stage = find_build(args.build)
    BOARD.mkdir(exist_ok=True)
    args.kind += [kind for letter, _, kinds in LANES if letter in args.lane for kind in kinds]
    partial = bool(args.kind or args.asset or args.limit)
    numbered = re.fullmatch(r"stage-r98-\d+", stage.name) is not None  # side builds never become the baseline
    run = BOARD / f"{dt.datetime.now():%Y%m%d-%H%M%S}-{stage.name.replace('stage-', '')}{'-partial' if partial else ''}"
    run.mkdir()
    print(f"build {stage.name}; run folder {run}", flush=True)

    universe = load_universe(args.universe)
    rows = [r for r in universe if census.role(r) == "asset"]
    if args.kind:
        rows = [r for r in rows if r.get("kind") in args.kind]
    if args.asset:
        wanted = set(args.asset)
        rows = [r for r in rows if {r.get("asset"), r.get("provider")} & wanted]
    cdps, folders, builtin, missing = locate_sources(rows)
    if args.limit:
        cdps = dict(list(sorted(cdps.items(), key=lambda kv: str(kv[0])))[:args.limit])
        tested = {p for providers in cdps.values() for p in providers}
        rows = [r for r in rows if r.get("provider") in tested]
        folders, missing = {}, []
    cases, issues = build_cases(cdps, folders, BOARD / "cdp-frames-cache.json")
    print(f"{len(rows)} assets in scope, {len(cases)} sources to test, {len(builtin)} TS12 built-ins not counted, "
          f"{len(missing)} without a local source", flush=True)

    assets = args.assets or stage / "TrainzResources"
    execution = compile_probe(stage, assets, run)
    probe_started = time.time()
    results, problems = run_slices(cases, args.workers, execution, stage, assets, run, args.timeout)
    print(f"probe finished in {time.time() - probe_started:.0f} s; {len(results)}/{len(cases)} sources reported"
          + (f"; problems: {problems}" if problems else ""), flush=True)

    stock_index = json.loads((assets / "prebuilt/assets-index.json").read_text(encoding="utf-8"))
    stock = {tuple(int(x) for x in entry[:3]) for entry in stock_index["assets"]}
    case_of = {}
    for case in cases:
        for wanted in case["expected"]:
            case_of[wanted["provider"]] = case["id"]
    builtin_ids = {id(r) for r in builtin}
    out_rows = []
    missing_reason = {id(r): reason for r, reason in missing}
    for row in rows:
        if id(row) in builtin_ids:
            continue
        base = {"asset": row.get("asset"), "provider": row.get("provider") or row.get("asset"), "kind": row.get("kind"),
                "build": row.get("build"), "name": row.get("name"), "source": row.get("source")}
        if id(row) in missing_reason:
            out_rows.append({**base, "ready": False, "gate": missing_reason[id(row)], "detail": "", "how": ""})
            continue
        record = results.get(case_of.get(row["provider"]))
        ok, gate, detail, how = judge(row, record, stock)
        out_rows.append({**base, "ready": ok, "gate": gate, "detail": detail, "how": how})
    for row in out_rows:
        row["direct"] = {field: row[field] for field in ("ready", "gate", "detail", "how")}

    problems += retest_dependencies(out_rows, universe, workers=args.workers, execution=execution, stage=stage,
                                    assets=assets, run=run, deadline=probe_started + args.timeout)

    before = previous_full()
    info = {"build": stage.name, "stage": str(stage), "when": f"{dt.datetime.now():%Y-%m-%d %H:%M}",
            "seconds": time.time() - started, "cases": len(cases), "universe": str(args.universe),
            "problems": problems, "issues": len(issues), "partial": partial}
    info["blockers"] = classify_blockers(out_rows, cases, issues, stock)
    if partial and before:
        keep = {r["provider"] for r in out_rows}
        before = {**before, "rows": [r for r in before["rows"] if r["provider"] in keep]}
    text = report(out_rows, builtin, info, before, partial)
    since, up, down = changes(out_rows, before)
    direct_down = direct_regressions(out_rows, before)
    (run / "SCOREBOARD.md").write_text(text, encoding="utf-8")
    (run / "scoreboard.json").write_text(json.dumps({"schema": "trainzlab-import-scoreboard/1", "run": info,
                                                     "rows": out_rows, "sourceIssues": issues,
                                                     "newlyReady": [r["provider"] for r in up],
                                                     "newlyBlocked": [{"provider": r["provider"], "gate": r["gate"]} for r in down],
                                                     "directReady": sum(r["direct"]["ready"] for r in out_rows),
                                                     "withLocalProviders": sum(r["how"] == LOCAL_PROVIDERS for r in out_rows),
                                                     "newlyDirectBlocked": [{"provider": r["provider"], "gate": r["direct"]["gate"]}
                                                                            for r in direct_down],
                                                     "builtin": [r.get("provider") or r.get("asset") for r in builtin]},
                                                    indent=1), encoding="utf-8")
    if not partial and not problems and numbered:
        (BOARD / "LATEST.md").write_text(text, encoding="utf-8")
        (BOARD / "latest-full.txt").write_text(run.name, encoding="utf-8")
    for slice_dir in [*run.glob("slice-*"), *run.glob("dependencies/round-*/slice-*")]:
        shutil.rmtree(slice_dir / "dotnet-home", ignore_errors=True)
    prune()
    ready = sum(r["ready"] for r in out_rows)
    print(f"\n{ready} of {len(out_rows)} assets import in game ({ready / max(len(out_rows), 1):.0%}). {since}")
    for r in down[:10]:
        print(f"  NEWLY BLOCKED {r['provider']} ({r['kind']}): {r['gate']}")
    print(f"Report: {run / 'SCOREBOARD.md'}  ({time.time() - started:.0f} s)")
    return 1 if problems else 2 if down or direct_down else 0


if __name__ == "__main__":
    raise SystemExit(main())
