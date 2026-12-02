"""Bind a Classic profile's authored rule instances to installed, compiled programs."""

from collections import defaultdict
from hashlib import sha256
import json

from stage_prepared_classic_playtest98 import member


CATEGORIES = ("objectiveRoots", "terminalRules", "containerRules", "waitRules")
PROGRAM_FIELDS = ("resolvedScriptAsset", "scriptClass", "librarySha256", "libraryScript",
                  "programKey", "programSha256", "methodCount", "instructionCount")


def bind_rules(stock, semantics, local_providers=()):
    instances = semantics["rules"]
    categories = {name: [] for name in CATEGORIES}
    if not instances:
        return [], [], [], categories
    if not semantics["scenarioTreeSupported"]:
        raise ValueError(f"Unsupported authored rule tree version {semantics['scenarioTreeVersion']}")
    wanted = {rule["kuid"] for rule in instances}
    aliases = defaultdict(set)
    roles = defaultdict(set)
    owners = {}
    programs = {}
    native = {}
    blocked = defaultdict(set)
    for path in sorted((stock / "catalog/m5").glob("compiled-sessions*.json")):
        catalogue = json.loads(path.read_bytes())
        if catalogue["schema"] != "avd-m5-compiled-sessions/1":
            raise ValueError(f"Unsupported installed rule catalogue {path.name}")
        available = {item["programKey"]: item for item in catalogue["programs"]}
        native_available = {item["programKey"]: item for item in catalogue["blockedPrograms"]}
        for session in catalogue["sessions"]:
            rows = [row for row in session["rules"] if (row.get("resolvedScriptAsset") or "").rpartition(":")[0] in wanted]
            if not rows:
                continue
            raw = member(stock, session["dataPath"]).read_bytes()
            if sha256(raw).hexdigest() != session["dataSha256"]:
                raise ValueError(f"Installed rule source changed: {session['dataPath']}")
            original = json.loads(raw)["semantics"]["rules"]
            for row in rows:
                key = row["resolvedScriptAsset"]
                index = row["ruleIndex"]
                witness = original[index]
                if witness["recordId"] != row["recordId"] or witness.get("resolvedScriptAsset") != key:
                    raise ValueError(f"Installed rule source does not bind {key} at index {index}")
                aliases[f"{witness['kuid']}:{witness['revision']}"].add(key)
                program_key = row.get("programKey")
                if (row.get("scriptClass") == "SetSignalExtendedRule" and
                        row.get("refusalDetail") == "M5-UNRESOLVED-BRANCH" and
                        row.get("blockedProgramKey") in native_available):
                    # This installed class dispatches through GslHost.CompiledSessionNativeEffects83.
                    program_key = row["blockedProgramKey"]
                    program = native_available[program_key]
                    if (program["scriptClass"] != row["scriptClass"] or program["librarySha256"] != row["librarySha256"]
                            or program["unsupportedCodes"] != ["M5-UNRESOLVED-BRANCH"]):
                        raise ValueError(f"Installed native rule contract changed for {key}")
                    owner = {field: row[field] for field in ("resolvedScriptAsset", "scriptClass", "librarySha256",
                             "libraryScript", "blockedProgramKey", "refusal", "refusalDetail", "refusals")}
                    native[key] = program_key
                elif row.get("refusals") or program_key not in available:
                    blocked[key].update(reason["code"] for reason in row.get("refusals", []))
                    continue
                else:
                    program = available[program_key]
                    if (program["contentSha256"] != row["programSha256"] or program["unsupportedCodes"] or
                            program["librarySha256"] != row["librarySha256"] or program["scriptClass"] != row["scriptClass"]):
                        raise ValueError(f"Installed rule and program identities disagree for {key}")
                    owner = {field: row[field] for field in PROGRAM_FIELDS}
                if owners.setdefault(key, owner) != owner:
                    raise ValueError(f"Conflicting installed rule providers for {key}")
                if programs.setdefault(program["programKey"], program) != program:
                    raise ValueError(f"Conflicting installed program {program['programKey']}")
                roles[key].update(name for name in CATEGORIES if name != "objectiveRoots" and index in session[name])

    typed = {}
    for program in local_providers:
        provider = program["typedProvider"]
        key = provider["scriptAsset"]
        if key.rpartition(":")[0] not in wanted:
            continue
        if key in owners or key in typed:
            raise ValueError(f"Conflicting compiled rule providers for {key}")
        if (program["scriptClass"] != "WorkTable" or key.rpartition(":")[0] != "131986:1012" or
                provider["extraConstantMethods"] != {"$string@WorkTable::GetChildRelationshipIcon(ScenarioBehavior)": "none"}):
            raise ValueError(f"Unsupported typed rule source receiver for {key}")
        typed[key] = program
        program_key = program["programKey"]
        programs[program_key] = program
        owners[key] = dict(resolvedScriptAsset=key, scriptClass=program["scriptClass"],
                           librarySha256=program["librarySha256"], libraryScript=program["libraryScript"],
                           programKey=program_key, programSha256=program["contentSha256"],
                           methodCount=0, instructionCount=0)

    descriptors, used, gaps = [], {}, []
    for index, rule in enumerate(instances):
        wire = f"{rule['kuid']}:{rule['revision']}"
        candidates = {wire} if wire in owners or wire in blocked else aliases[wire]
        if not candidates and rule["revision"] == 127:
            family = [key for key in owners.keys() | blocked.keys() if key.rpartition(":")[0] == rule["kuid"]]
            zero = rule["kuid"] + ":0"
            if family:
                candidates = {zero if zero in family else max(family, key=lambda k: int(k.rpartition(":")[2]))}
        if len(candidates) != 1 or (key := next(iter(candidates))) not in owners:
            details = sorted({reason for candidate in candidates for reason in blocked[candidate]})
            gaps.append(f"record {rule['recordId']}, {wire}" + (f" ({', '.join(details)})" if details else ""))
            continue
        owner = owners[key]
        if key in typed and rule["children"]:
            raise ValueError(f"Unsupported children for typed rule {key} record {rule['recordId']}")
        properties = {k: v for k, v in (rule.get("instance") or {}).items()
                      if k not in ("__chump_version", "__declared_len")}
        root = rule["parent"] is None
        row = dict(owner, ruleIndex=index, recordId=rule["recordId"], nativeManagerIndex=rule["nativeManagerIndex"],
                   parent=rule["parent"], children=rule["children"], isRoot=root, isChild=not root,
                   stateFlags=properties.get("scenariobehavior.stateflags"), properties=properties,
                   refusals=owner.get("refusals", []))
        descriptors.append(row)
        rule.update(scriptClass=owner["scriptClass"], resolvedScriptAsset=key,
                    compiledLibrary=dict(script=owner["libraryScript"], sha256=owner["librarySha256"]))
        if rule.get("authoredName"):
            rule["name"] = rule["authoredName"]
        program_key = owner.get("programKey") or native[key]
        used[program_key] = programs[program_key]
        if root and rule["children"]:
            categories["objectiveRoots"].append(index)
        for name in roles[key]:
            categories[name].append(index)
    if gaps:
        raise ValueError("No unique installed compiled rule provider for " + "; ".join(gaps))
    for program in used.values():
        body = {k: v for k, v in program.items() if k != "contentSha256"}
        raw = json.dumps(body, sort_keys=True, separators=(",", ":")).encode()
        if sha256(raw).hexdigest() != program["contentSha256"]:
            raise ValueError(f"Installed program content changed: {program['programKey']}")
    native_keys = set(native.values())
    return (descriptors, [used[k] for k in sorted(used) if k not in native_keys],
            [used[k] for k in sorted(used) if k in native_keys], categories)
