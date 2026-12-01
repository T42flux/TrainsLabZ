"""Classify Northbay OBS8 actors for the original mobile profile DAT state writer."""

import argparse
from collections import Counter, defaultdict
from hashlib import sha256
import json
from pathlib import Path
import struct

from normalize_local_route_obs98 import packed_kuid
from prepare_northbay_fresh_editor_profile98 import compare_fresh_dat_controls, FRESH_DAT_CONTROLS
from probe_create_session_refresh_dat98 import CAPTURE, runtime, SCENE
from probe_create_session_save_dat98 import decode
from read_legacy_route_obs98 import read_legacy_obs
from actor_test_support import actors as captured_actors
from native81 import BINARY, Native
from unicorn.arm_const import UC_ARM_REG_PC, UC_ARM_REG_R4, UC_ARM_REG_R8, UC_ARM_REG_SP


HERE = Path(__file__).resolve().parent
ROUTE = "44700:829045:1"
OBS_SHA = "4d5aa9dd2606abc394391ba6cb852644ec02beceab4ea76349037fa00b38f7eb"
ELF_SHA = "c4f0d3215ef3c10fd2ee817b425ff8403793fe24b59e8b764091ba8d14527a66"
CAPTURE_SHA = "187c89d91a09d309fbc1859079a5d2b680b8bf8b841622852974954b3d697d24"
INDUSTRY_SHA = "6a4d85151c4a96aa029f3ea82aa3c04951b217faaac7b9e6317ee3c4457ecb24"
BINDING_SHA = "481525e794b88019a6c3b1f36320ef9afce3b66714664662c867ff054ffb16b9"
ACTOR_FLAG = 0x02000000
STATE_MASK = 4
NULL = "-1:4294967295:127"
SOURCE_VERSION = 0xe3b270
NULL_CONSTRUCTORS = {b"2Ost": 0x4ba08c, b"IUBm": 0x4fa9c8}
DEFAULT_CASES = {
    "-1:6131:127": ("2Ost", 0x4ba08c),
    "-1:6132:127": ("2Ost", 0x4ba08c),
    "-1:100553:127": ("bOnj", 0x363fa4),
    "30501:22006:0": ("DNIm", 0x4effb8),
}
DISPATCH = {
    "sbom": (0xdce768, 0x181624, 0xfba90),
    "JBOm": (0xde8bb8, 0x4cf7e0, 0x4dcb44),
    "2Ost": (0xde8320, 0x4b9bb8, 0x4dcb44),
    "bOnj": (0xde0368, 0x4b9bb8, 0x4dcb44),
    "bOgs": (0xde0888, 0x4b9bb8, 0x4dcb44),
    "bOmc": (0xde9370, 0x4cf7e0, 0x4dcb44),
    "bOtt": (0xde0d30, 0x4cf7e0, 0x4dcb44),
    "DNIm": (0xde9cc0, 0x4cf7e0, 0x4f66a8),
    "IUBm": (0xdea148, 0x4cf7e0, 0x4dcb44),
}


def digest(raw):
    return sha256(raw).hexdigest()


def require(condition, message):
    if not condition:
        raise ValueError(message)


def pinned(path, sha):
    raw = path.read_bytes()
    require(digest(raw) == sha, f"Unexpected retained source: {path}")
    return raw


def prove_dispatch():
    native = Native()
    actor = native.alloc(0x98)
    results = {}
    for tag, (vtable, flag_getter, writer) in DISPATCH.items():
        require((native.read(vtable + 0x14), native.read(vtable + 0x20)) == (flag_getter, writer),
                f"Original {tag} virtual slots differ")
        native.write(actor, vtable)
        tests = {}
        for field in (0, ACTOR_FLAG):
            native.write(actor + 0x18, field)
            flags = Counter()
            for layer in (*range(64), *range(128, 192)):
                native.write(actor + 0x88, layer, "B")
                result, _ = native.call(flag_getter, [actor], count=256)
                flags[result] += 1
                require(bool(result & STATE_MASK) == (tag != "sbom" and field != 0),
                        f"Original DAT selection differs: {tag}, flags={field:#x}, layer={layer}")
            tests[hex(field)] = dict(sorted(flags.items()))
        results[tag] = dict(vtable=hex(vtable), membershipGetter=hex(flag_getter), stateWriter=hex(writer),
                            gettersByActorFlag=tests)
    return results


def prove_industry_loader():
    native = Native()
    require(native.read(0xdea088 + 8) == 0x4f6298, "The original Industry spec loader slot differs")
    spec = native.alloc(0x340)
    stack = 0x30ff000
    native.uc.reg_write(UC_ARM_REG_SP, stack)
    native.uc.reg_write(UC_ARM_REG_R4, spec)
    native.write(stack + 0x1c, 0)
    native.uc.reg_write(UC_ARM_REG_R8, 0)
    native.uc.emu_start(0x4f62bc, 0x4f62c0, count=8)
    require(native.uc.reg_read(UC_ARM_REG_R8) == 0x06080000, "The original Industry flag operand differs")
    cases = []
    high = 0x5a000000
    for before in (0, 0x44, ACTOR_FLAG, 0x100005, 0x80000000):
        native.write(spec + 0x190, before)
        native.write(spec + 0x194, high)
        native.uc.emu_start(0x4f62c8, 0x4f62ec, count=32)
        after = native.read(spec + 0x190)
        require(native.uc.reg_read(UC_ARM_REG_PC) == 0x4f62ec and
                after == before | 0x06080000 and native.read(spec + 0x194) == high,
                "Original Industry spec flag assignment differs")
        cases.append(dict(before=hex(before), after=hex(after)))
    return dict(specVtable="0xdea088", loader="0x4f6298", writeBranch="0x4f62c8", originalCases=cases)


def resolve(native, key):
    source = tuple(map(int, key.split(":")))
    argument, result = native.alloc(12), native.alloc(4)
    native.uc.mem_write(argument, struct.pack("<iiI", *source))
    call = native.native(0x81aa74, [result, 0, argument, 0], stack=struct.pack("<II", 0, 1), count=12_000_000)
    if call["status"] != "executed":
        return dict(call), 0
    spec = native.read(result)
    if not spec:
        return dict(status="absent"), 0
    found = struct.unpack("<iiI", bytes(native.uc.mem_read(spec + 0x10, 12)))
    return dict(status="exact" if found == source else "substitution",
                resolvedKuid=":".join(map(str, found)), specVtable=hex(native.read(spec) - native.base),
                specFlags=hex(native.read(spec + 0x190)), stateFlag=bool(native.read(spec + 0x190) & ACTOR_FLAG),
                hasScriptSource=bool(native.read(spec + 0x44)), hasResolvedClass=bool(native.read(spec + 0x4c))), spec


def call(native, entry, args):
    result = native.native(entry, args, count=2_000_000)
    require(result["status"] == "executed", f"Original native call {entry:#x} failed: {result}")
    return result["r0"]


def null_cases(native, source_rows):
    source_version = native.base + SOURCE_VERSION
    before = native.read(source_version)
    native.write(source_version, 8)
    outcomes = []
    try:
        for row in source_rows:
            if row.tag == b"sbom" or row.content != 0xffffffff or row.packed_user != 0xffffffff:
                continue
            tag = row.tag.decode("ascii")
            constructor = NULL_CONSTRUCTORS[row.tag]
            actor, spec_reference, stream = native.alloc(0x800), native.alloc(4), native.alloc(0x1014)
            call(native, constructor, [actor, spec_reference, SCENE])
            table = native.read(actor)
            require(table - native.base == DISPATCH[tag][0], f"Unexpected original null actor class: {row.id}")
            reader = native.read(table + 8) - native.base
            native.uc.mem_write(stream, struct.pack("<3I", 0, len(row.body), 0) + row.body)
            call(native, reader, [actor, stream])
            flags = call(native, DISPATCH[tag][1], [actor])
            require(flags & STATE_MASK == 0 and
                    native.read(stream + 4) + native.read(stream + 8) == len(row.body),
                    f"Unexpected original null actor membership: {row.id}")
            outcomes.append(dict(actorId=row.id, tag=tag, constructor=hex(constructor), reader=hex(reader),
                                 membershipFlags=hex(flags), consumedBytes=native.read(stream + 8),
                                 sourceBodyBytes=len(row.body)))
    finally:
        native.write(source_version, before)
    return outcomes


def ordinary_control_members(native):
    path = HERE / "original-create-session-outback-australia-r1.dat"
    state = decode(pinned(path, FRESH_DAT_CONTROLS["outback-australia-r1"]))[0][3]
    cursor, rows = 16, {}
    previous = -1
    while cursor < len(state) - 4:
        identity, tag, length = struct.unpack_from("<I4sI", state, cursor)
        cursor += 12
        require(identity > previous and cursor + length <= len(state) - 4,
                "Unexpected stable ID order or size in the original actor-state control")
        rows[identity] = (tag.decode("ascii"), state[cursor:cursor + length])
        previous = identity
        cursor += length
    require(state[cursor:] == b"\xff" * 4, "Unexpected original actor-state end")
    result = defaultdict(list)
    for row in captured_actors(native, native.read(SCENE + 0xc))["objects"]:
        if row["stableId"] not in rows:
            continue
        pointer = int(row["pointer"], 16)
        fields = struct.unpack("<iiI", bytes(native.uc.mem_read(pointer + 0x5c, 12)))
        key = ":".join(map(str, fields))
        if key in DEFAULT_CASES:
            result[key].append((row["stableId"], *rows[row["stableId"]]))
    return result


def writer_controls(native, specs):
    fresh_members = ordinary_control_members(native)
    outcomes = {}
    for key, (tag, constructor) in DEFAULT_CASES.items():
        actor, spec_reference, stream = native.alloc(0x800), native.alloc(4), native.alloc(0x4100)
        native.write(spec_reference, specs[key])
        call(native, constructor, [actor, spec_reference, SCENE])
        vtable, flag_getter, writer = DISPATCH[tag]
        require(native.read(actor) - native.base == vtable and call(native, flag_getter, [actor]) & STATE_MASK,
                f"Native constructor did not propagate state membership for {key}")
        call(native, 0x63d9bc, [stream, SCENE])
        call(native, writer, [actor, stream + 0x48])
        address, length = native.read(stream + 0x18), native.read(stream + 0x1c)
        require(address and 0 < length <= 65536, f"Invalid original state body for {key}")
        raw = bytes(native.uc.mem_read(address, length))
        same_key = fresh_members.get(key, [])
        require(all(saved_tag == tag and body == raw for _, saved_tag, body in same_key) and
                (tag == "DNIm" or same_key), f"Failed exact-KUID fresh writer comparison: {key}")
        outcomes[key] = dict(tag=tag, constructor=hex(constructor), writer=hex(writer),
                             unactivatedBodyHex=raw.hex(), matchingFreshOutbackActorIds=sorted(i for i, _, _ in same_key))
    return outcomes


def report(source):
    raw = pinned(source, OBS_SHA)
    pinned(BINARY, ELF_SHA)
    pinned(CAPTURE / "manifest.json", CAPTURE_SHA)
    rows = list(read_legacy_obs(raw))
    classes, usage = Counter(), defaultdict(list)
    for actor in rows:
        tag = actor.tag.decode("ascii")
        classes[tag] += 1
        if tag != "sbom":
            usage[(tag, packed_kuid(actor.content, actor.packed_user))].append(actor.id)
    selectors = prove_dispatch()
    industry_loader = prove_industry_loader()
    require(classes.keys() == selectors.keys(), "Northbay OBS classes differ from the original dispatch proof")
    bindings_path = HERE / "trainz22-route-dependencies-live98/northbay-ts10-source-bindings-r2.json"
    bindings = json.loads(pinned(bindings_path, BINDING_SHA))
    require((bindings["route"], bindings["hashes"]["mapfile.obs"]) == (ROUTE, OBS_SHA),
            "Retained binding ledger belongs to another route")
    selected = {row["wireKuid"]: row.get("bindingKuid") for row in bindings["resources"]}
    industry = json.loads(pinned(HERE / "northbay-industry-authority-r533-r5.json", INDUSTRY_SHA))
    require(industry["routeKuid"] == ROUTE, "Retained industry assets belong to another route")
    industry_inputs = []
    original_industry_bodies = {actor.id: actor.body for actor in rows if actor.tag == b"DNIm"}
    for row in industry["records"]:
        key = row["wireKuid"]
        identity = row["recordId"]
        require(identity in usage[("DNIm", key)] and digest(original_industry_bodies[identity]) == row["frameSha256"],
                "Industry authority has an unrelated actor identity or wire frame")
        asset = industry["assets"][row["sourceKuid"]]
        cfg = asset["config"]
        require(cfg["kind"] == "industry", "Northbay resolved DNIm configuration has a foreign asset kind")
        industry_inputs.append(dict(actorId=row["recordId"], wireKuid=key, selectedKuid=row["sourceKuid"],
                                    configSha256=asset["sourceSha256"], declaredClass=cfg.get("class"),
                                    declaredScript=cfg.get("script"), explicitProfileData=cfg.get("has-profile-data"),
                                    queueNames=list(cfg.get("queues", {})), processNames=list(cfg.get("processes", {}))))
    require(len(industry_inputs) == classes["DNIm"], "Industry ledger does not cover every Northbay industry actor")
    industry_ids = {row["actorId"] for row in industry_inputs}

    native = runtime()
    require(native.manifest["nativeSha256"] == ELF_SHA, "Retained original mapped binary differs")
    entry = native.read(native.base + 0xf154dc)
    key_string = bytes(native.uc.mem_read(entry + 0x18, 17))
    require(key_string == b"has-profile-data\0", "Original initialized profile membership key differs")
    candidates = set(key for _, key in usage if key != NULL)
    candidates.update(key for _, wire in usage if (key := selected.get(wire)) not in (None, NULL))
    lookups, pointers = {}, {}
    for key in sorted(candidates):
        lookups[key], pointers[key] = resolve(native, key)
    require(all(lookups[key]["status"] == "exact" for key in DEFAULT_CASES),
            "Missing exact mobile spec for a default writer control")
    default_writers = writer_controls(native, pointers)
    null = null_cases(native, rows)
    null_ids = {row["actorId"] for row in null}
    outcomes = Counter({"excluded-by-class": classes["sbom"]})
    classifications = []
    for (tag, wire), ids in sorted(usage.items()):
        lookup = lookups.get(wire)
        if lookup is not None and lookup["status"] == "exact":
            membership = "included-by-exact-spec" if lookup["stateFlag"] else "excluded-by-exact-spec"
        elif tag == "DNIm":
            require(set(ids) <= industry_ids, "Industry spec classification lacks one of its exact source owners")
            membership = "included-by-industry-kind"
        elif wire == NULL:
            require(set(ids) <= null_ids, "Null actors lacked a typed source replay")
            membership = "excluded-by-null-spec-replay"
        else:
            membership = "unresolved-exact-spec"
        outcomes[membership] += len(ids)
        classifications.append(dict(tag=tag, wireKuid=wire, selectedKuid=selected.get(wire),
                                    actorIds=sorted(ids), membership=membership))
    return dict(schema="trainzlab-northbay-dat-actor-membership/1", routeKuid=ROUTE, sourceObsSha256=OBS_SHA,
                originalElfSha256=ELF_SHA, nativeCapture=CAPTURE.name, nativeCaptureManifestSha256=CAPTURE_SHA,
                registryWriter="0x844520", membershipMask=STATE_MASK, actorFlag=hex(ACTOR_FLAG), rowOrder="ascending stable ID",
                specCopyConstructor="0x4d8ab8", specFlagOffset="0x190", actorFlagOffset="0x18",
                authoredKey=key_string[:-1].decode("ascii"), authoredKeyLookup="0x4db028",
                propertyObjectClassPromotion="0x4d4664", nativeSpecResolver="0x81aa74",
                classes=dict(sorted(classes.items())), originalDispatch=selectors,
                counts=dict(sorted(outcomes.items())), classAndResource=classifications,
                nativeSpecLookups=lookups, industrySourceInputs=industry_inputs,
                originalIndustryMembershipLoader=industry_loader,
                originalNullSourceReplays=null, originalDefaultWriterControls=default_writers,
                freshDatControls=compare_fresh_dat_controls(), completeActorSection=False)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, help="The exact retained Northbay TS10 mapfile.obs")
    parser.add_argument("output", type=Path, help="Fresh JSON receipt")
    args = parser.parse_args()
    require(not args.output.exists(), "Use a fresh receipt path")
    result = report(args.source)
    with args.output.open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(result, stream, indent=2)
        stream.write("\n")
    print(json.dumps(result["counts"], sort_keys=True))


if __name__ == "__main__":
    main()
