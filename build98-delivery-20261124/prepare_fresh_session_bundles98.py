"""Build test source cohorts from verified original route-only session data."""

import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import re
import struct
import tarfile

HERE = Path(__file__).resolve().parent
USA_FRESH_REVISION = 392
LOCAL_SAVE = HERE.parent / ("TrainsLabZ/artifacts/surveyor-decode-20261027/"
                            "full-pass-20261029/content-r3-after-save/local-editing.tar")
WIRES = ("profile.obs", "profile.trk", "profile.lyr", "profile.rlr", "config.chump")


def digest(data):
    return sha256(data).hexdigest()


def encoded(value):
    return json.dumps(value, sort_keys=True, separators=(",", ":"), ensure_ascii=True).encode("utf-8")


def load(path):
    return json.loads(path.read_bytes())


def editor_programs(assets):
    source = (HERE / "SurveyorGlobalRuleSource98.Generated.cs").read_text(encoding="utf-8")
    templates = json.loads(source.split('"""')[1])
    installed = load(assets / "catalog/m5/compiled-sessions.json")
    groups = {}
    for field, key in (("programs", "programKey"), ("blockedPrograms", "blockedProgramKey")):
        required = {rule["descriptor"][key] for rule in templates.values() if rule["descriptor"].get(key)}
        programs = {row["programKey"]: row for row in installed[field]}
        if not required <= programs.keys():
            raise ValueError(f"Installed source is missing original Surveyor programs: {sorted(required - programs.keys())}")
        groups[field] = [programs[name] for name in sorted(required)]
    return groups


def original_wire_inputs():
    with tarfile.open(LOCAL_SAVE) as archive:
        members = {}
        for name in WIRES:
            member, = (row for row in archive if row.name.endswith("kuid _2 325665511/" + name))
            members[name] = archive.extractfile(member).read()
    return members


def route_words(kuid):
    if not re.fullmatch(r"-?\d+:\d+(?::\d+)?", kuid):
        raise ValueError("Invalid route KUID: " + kuid)
    author, content, *revision = map(int, kuid.split(":"))
    version = revision[0] if revision else 0
    if not -(1 << 24) <= author < (1 << 24) or not 0 <= content < (1 << 32) or not 0 <= version < 128:
        raise ValueError("Route KUID exceeds the native field widths: " + kuid)
    return (author & 0x1ffffff) | (version << 25), content


def draft_config(template, map_content, route_kuid=None):
    """Use the original saved-root grammar with this port's draft identity."""
    assert template[:12] == b"ACS$\x01\0\0\0\0\0\0\0"
    assert struct.unpack_from("<I", template, 12)[0] == len(template) - 16
    map_author, map_number = route_words(route_kuid or f"447264:{map_content}")
    if map_number != map_content:
        raise ValueError("Draft session belongs to a different route asset")
    map_id = struct.pack("<II", map_author, map_number)
    changes = {b"kuid": struct.pack("<2I", 970000, map_content), b"map-kuid": map_id,
               b"username": b"New Session\0", b"kuid-table": b"\x0c\0\0\0\x02" + b"0\0\x0d" + map_id}
    fields = bytearray()
    offset = 16
    names = set()
    while offset < len(template):
        length, = struct.unpack_from("<I", template, offset)
        start, end = offset + 4, offset + 4 + length
        size = template[start]
        name = template[start + 1:start + size]
        payload = start + size + 2
        assert end <= len(template) and name not in names and template[start + size] == 0
        names.add(name)
        if name != b"string-table":
            body = template[start:payload] + changes.get(name, template[payload:end])
            fields.extend(struct.pack("<I", len(body)) + body)
        offset = end
    assert changes.keys() <= names
    return template[:12] + struct.pack("<I", len(fields)) + fields


def plan(assets, map_name, map_content, data_path, receipt_path, route_kuid=None):
    from probe_create_session_save_dat98 import decode, SHA256 as ANG1_SHA

    if not re.fullmatch(r"[a-z0-9]+(?:-[a-z0-9]+)*", map_name):
        raise ValueError("Invalid staged route key")
    data, receipt = data_path.read_bytes(), load(receipt_path)
    assert receipt["nativeSha256"] == ANG1_SHA and receipt["world"]["0xa60"] == "0x0"
    assert receipt["world"]["0xab4"] == "0x2"
    refresh = receipt["continuation"][-1]
    assert refresh["entry"] == "0x415b8c" and refresh["result"]["status"] == "executed"
    assert refresh["savedDat"]["sha256"] == digest(data)
    blocks, _ = decode(data)
    assert [digest(block) for block in blocks] == [row["sha256"] for row in refresh["sections"]]
    assert not blocks[2] and len(blocks[0]) == 32
    base = f"maps/{map_name}"
    if route_kuid is not None:
        source = load(assets / base / "manifest.json")["sourceRoute"]
        installed = source["kuid"] if isinstance(source, dict) else source
        if route_words(route_kuid) != route_words(installed):
            raise ValueError("The requested KUID does not match the installed route")
    else:
        route_kuid = f"447264:{map_content}"
    outer = load(assets / base / "surveyor-content.json")
    context = outer.get("sceneAssetsRoot")
    local = assets / context if context else assets
    inner = load(local / base / "surveyor-content.json") if context else outer
    native_obs = (local / inner["sceneObs"]).read_bytes()
    if digest(native_obs) != refresh["verifiedAuthoredObs"]["sha256"]:
        raise ValueError(f"{map_name} editor OBS differs from the original replay; the fresh DAT belongs to another scene")
    stock_bundle = inner["profiles"][0]["bundle"]
    route_files = {f.relative_to(local / stock_bundle).as_posix(): f
                   for f in sorted((local / stock_bundle / "route").iterdir()) if f.is_file()}
    known = {pin["path"]: pin["sha256"] for pin in inner["files"]}
    for name, file in route_files.items():
        assert digest(file.read_bytes()) == known[stock_bundle + "/" + name]

    identity_ceiling, cursor = 0, 12
    assert struct.unpack_from("<2I", native_obs) == (9, 5)
    while struct.unpack_from("<I", native_obs, cursor)[0] != 0xFFFFFFFF:
        stable, _, _, _, length = struct.unpack_from("<5I", native_obs, cursor)
        identity_ceiling = max(stable, identity_ceiling)
        cursor += 20 + length

    draft = f"{base}/surveyor/fresh-session"
    profile_id, profile_kuid = f"fresh-session-{map_name}", f"970000:{map_content}"
    profile_sha = digest(data)
    original = original_wire_inputs()
    original["config.chump"] = draft_config(original["config.chump"], map_content, route_kuid)
    original["profile.dat"] = data
    generated = {f"{draft}/session/{name}": content for name, content in original.items()}
    links = {f"{draft}/{name}": file for name, file in route_files.items()}
    semantics = {"rules": [], "objects": []}
    placement = {"schema": "native-session/1", "source": f"original-profile:{profile_kuid}",
                 "sourceSha256": profile_sha, "trains": [], "vehicles": 0, "semantics": semantics}
    placement_path = draft + "/placement.json"
    generated[placement_path] = encoded(placement)
    placement_sha = digest(generated[placement_path])
    stock_population = load(local / "catalog/authored_session_placements.json")
    stock_row = next(row for row in stock_population["profiles"] if row["mapId"] == map_name)
    contacts = load(local / stock_row["inputsPath"])["payload"]["contactCatalogSha256"]
    payload = {"evidenceKind": "source-extraction", "mapId": map_name, "sessionSha256": placement_sha,
               "profileSha256": profile_sha, "contactCatalogSha256": contacts, "trains": [], "vehicles": [], "meshes": {}}
    payload_bytes = encoded(payload)
    inputs_path = draft + "/vehicle-inputs.json"
    generated[inputs_path] = (b'{"schema":"native-vehicle-initial-inputs/1","payloadSha256":"' +
                              digest(payload_bytes).encode("ascii") + b'","payload":' + payload_bytes + b"}")
    index_path = base + "/surveyor/create-session-placement-index.json"
    generated[index_path] = encoded({"schema": "original-authored-session-placements/1", "profiles": [{
        "mapId": map_name, "id": profile_id, "kuid": profile_kuid, "sourceSha256": profile_sha,
        "identityCeiling": identity_ceiling, "placementPath": placement_path, "placementSha256": placement_sha,
        "inputsPath": inputs_path, "inputsSha256": digest(generated[inputs_path]), "trains": 0, "vehicles": 0}]})
    data_path = draft + "/session.json"
    generated[data_path] = encoded({"schema": "original-authored-session/1", "id": profile_id,
                                    "kuid": profile_kuid, "name": "New Session", "routeKuid": route_kuid,
                                    "sourceSha256": profile_sha, "config": {}, "semantics": semantics})
    entry = {"sessionId": profile_id, "route": map_name, "routeKuid": route_kuid, "kuid": profile_kuid,
             "name": "New Session", "sourceSha256": profile_sha, "dataPath": data_path,
             "dataSha256": digest(generated[data_path]), "ruleCount": 0, "compiledRules": 0, "blockedRules": 0,
             "roots": [], "objectiveRoots": [], "terminalRules": [], "containerRules": [],
             "waitRules": [], "rules": []}
    entry["contentSha256"] = digest(encoded(entry))
    catalogue = {"schema": "avd-m5-compiled-sessions/1", "sessions": [entry], **editor_programs(assets),
                 "coverage": {"catalogSchema": "original-authored-sessions/1",
                 "ok": True, "sessionCount": 1, "ruleCount": 0, "compiledRules": 0, "blockedRules": 0}}
    catalogue["contentSha256"] = digest(encoded(catalogue))
    catalogue_path = f"catalog/m5/compiled-sessions-create-{map_name}.json"
    generated[catalogue_path] = encoded(catalogue)

    profile = {"sourceIdentity": profile_kuid, "bundle": draft, "runtimeSessionId": profile_id,
               "profileSha256": profile_sha}
    pins = dict((path, digest(body)) for path, body in generated.items())
    pins.update((target, known[file.relative_to(local).as_posix()]) for target, file in links.items())
    desc_path = base + "/surveyor/create-session.json"

    def descriptor(source, prefix, extra):
        output = dict(source)
        output["profiles"] = [dict(profile, bundle=prefix + draft)]
        irrelevant = tuple(row["bundle"] + "/" for row in source["profiles"])
        old = {pin["path"]: pin["sha256"] for pin in source["files"] if not pin["path"].startswith(irrelevant)}
        old.update((prefix + key, value) for key, value in pins.items())
        old.update(extra)
        output["files"] = [{"path": name, "sha256": value} for name, value in sorted(old.items())]
        return encoded(output)

    generated[desc_path] = descriptor(inner, "", {})
    outputs = {local / name: content for name, content in generated.items()}
    hardlinks = {local / name: path for name, path in links.items()}
    if context:
        # Publication starts against the outer catalogue. The scene consumes
        # the same two source files via its authenticated local context.
        shared = (catalogue_path, data_path)
        hardlinks.update((assets / name, local / name) for name in shared)
        outer_pins = {name: pins[name] for name in shared}
        outer_pins[context + "/" + desc_path] = digest(generated[desc_path])
        outputs[assets / desc_path] = descriptor(outer, context + "/", outer_pins)
    return outputs, hardlinks


def stage(assets, route, map_content, data, receipt, install=False, route_kuid=None):
    output, links = plan(assets, route, map_content, data, receipt, route_kuid)
    if install:
        assert all(not path.exists() for path in (*output, *links)), "Existing source cohort"
        descriptors = {path: data for path, data in output.items() if path.name == "create-session.json"}
        for path, content in output.items():
            if path in descriptors:
                continue
            path.parent.mkdir(parents=True, exist_ok=True)
            with path.open("xb") as stream:
                stream.write(content)
        for path, source in links.items():
            path.parent.mkdir(parents=True, exist_ok=True)
            os.link(source, path)
        for path, content in descriptors.items():
            path.parent.mkdir(parents=True, exist_ok=True)
            with path.open("xb") as stream:
                stream.write(content)
    return {"route": route, "files": len(output), "newBytes": sum(map(len, output.values())),
            "linkedFiles": len(links), "installed": install}


def stage_verified_usa(assets, install=False):
    return stage(assets, "usa-city-and-country", 100001, HERE / "original-create-session-usa-r9.dat",
                 HERE / "usa-create-session-route-r9.json", install)


def stage_verified_routes(assets, install=False, include_usa=False):
    cohorts = (
        ("outback-australia", 100005, "original-create-session-outback-australia-r1.dat",
         "r321-create-session-gles-outback-australia-r1.json"),
        ("black-forest", 100029, "original-create-session-black-forest-bionic-r6.dat",
         "r323-create-session-black-forest-bionic-r6.json"),
        ("british-midlands", 100003, "original-create-session-british-built-in-r324.dat",
         "r324-create-session-british-built-in-replay.json"),
    )
    results = [stage(assets, route, kuid, HERE / data, HERE / receipt, install)
               for route, kuid, data, receipt in cohorts]
    if include_usa:
        results.append(stage_verified_usa(assets, install))
    return results


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("assets", type=Path)
    parser.add_argument("route")
    parser.add_argument("map_content", type=int)
    parser.add_argument("data", type=Path)
    parser.add_argument("receipt", type=Path)
    parser.add_argument("--route-kuid", help="Validate and retain the imported route's actual author, asset and revision")
    parser.add_argument("--install", action="store_true")
    args = parser.parse_args()
    print(json.dumps(stage(args.assets, args.route, args.map_content, args.data, args.receipt, args.install, args.route_kuid)))


if __name__ == "__main__":
    main()
