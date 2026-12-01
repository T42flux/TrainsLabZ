"""Join Northbay typed track objects and turntable to their native DAT state policy."""

import argparse
from collections import Counter
import json
from pathlib import Path
import struct

from import_local_kuid98 import cdp_assets, config_key, label
from normalize_local_route_obs98 import packed_kuid
from probe_northbay_dat_actor_membership98 import (
    ACTOR_FLAG, BINARY, CAPTURE, CAPTURE_SHA, DISPATCH, ELF_SHA, HERE, OBS_SHA, ROUTE,
    SCENE, STATE_MASK, call, digest, pinned, require, runtime,
)
from read_legacy_route_obs98 import read_legacy_obs
from unicorn import UC_HOOK_CODE
from unicorn.arm_const import UC_ARM_REG_PC, UC_ARM_REG_R4, UC_ARM_REG_R6, UC_ARM_REG_R7, UC_ARM_REG_SP


CENSUS = "8e8e91a11445449b72948dad795e9398a9a1a626e9f95a3893807780dfb531f7"
CONFIGS = "ffa368a4a44211d34e872887e9b8235a9817cdd7113fdf010c5496eacbff40cf"
TURNTABLE = "3b2550fa358c843e2da97aa4174a14b5c3c546006af8d48ba8caa90ca0a64038"
COUNTS = {"bOnj": 107, "bOgs": 36, "bOtt": 1, "2Ost": 51}
KINDS = {
    "bOnj": ("mojunction", 0xde0308, 0x362dd4, 0x4d4664, 0x363fa4, "junction.gsl", "Junction"),
    "bOgs": ("mosignal", 0xde0c60, 0x367d04, 0x4d4664, 0x36a648, "signal.gsl", "Signal"),
    "bOtt": ("turntable", 0xde1100, 0x36fb28, 0x3728c8, 0x370c84, "turntable.gsl", "Turntable"),
    "2Ost": ("trackside", 0xde82b0, 0x4b9334, 0x4d4664, 0x4ba08c, "trackside.gsl", "Trackside"),
}


def exact_config_sources(claims, turntable_archive):
    trackside = json.loads(pinned(HERE / "northbay-trackside-config-evidence-r524.json", CONFIGS))
    turntable = json.loads(pinned(HERE / "northbay-turntable-authority-r521.json", TURNTABLE))
    require(trackside["routeKuid"] == turntable["routeKuid"] == ROUTE and
            trackside["originalObsSha256"] == turntable["sourceObsSha256"] == OBS_SHA,
            "Northbay asset authority belongs to another source map")
    archives = {}
    config_receipts, wires = {}, {}
    for row in claims:
        tag, key = row["tag"], row["selectedKuid"]
        if tag == "bOtt":
            require(row["actorIds"] == [turntable["actor"]] and row["wireKuid"] == turntable["kuid"] == key,
                    "The turntable authority does not own this exact actor")
            source = turntable_archive
            source_sha, config_sha = turntable["originalArchiveSha256"], turntable["configSha256"]
        else:
            authority = trackside["configs"][key]
            source = HERE.parent / authority["source"]
            source_sha, config_sha = authority["archiveSha256"], authority["configSha256"]
            require(len(row["actorIds"]) == authority["uses"], f"Trackside usage differs for {key}")
        if source not in archives:
            pinned(source, source_sha)
            archives[source] = {label(asset["key"]): asset for asset in cdp_assets(source)}
        asset = archives[source][key]
        config = asset["config"]
        allowed_kinds = ("scenery", "mospeedboard") if tag == "2Ost" else (KINDS[tag][0],)
        require(digest(asset["configBytes"]) == config_sha and label(config_key(config["kuid"])) == key and
                config["kind"] in allowed_kinds, f"The exact selected configuration differs for {key}")
        forbidden = {"script", "class", "has-profile-data", ".mapobject"}
        require(not forbidden.intersection(config),
                f"Explicit class, script or profile-data declaration needs its own native proof: {key}")
        require(key not in config_receipts, f"Duplicate source-config ownership for {key}")
        config_receipts[key] = dict(kind=config["kind"], configSha256=config_sha, archiveSha256=source_sha,
                                    source=str(source), script=None, scriptClass=None, hasProfileData=None)
        require(tag != "2Ost" or config["trackside"] == [0], f"Unexpected trackside geometry for {key}")
        wires[key] = (tag, asset["configBytes"])
    return config_receipts, wires


def script_text(native, pointer):
    return bytes(native.uc.mem_read(pointer + 0x18, 64)).split(b"\0", 1)[0].decode("ascii") if pointer else None


def read_soup(native, raw):
    stream, reader, buffer, soup = native.alloc(0x4200), native.alloc(0x80), native.alloc(len(raw)), native.alloc(4)
    call(native, 0x63d9bc, [stream, SCENE])
    storage = native.read(stream + 0x1058)
    require(storage == stream + 0x18, "Unexpected original read storage")
    native.uc.mem_write(buffer, raw)
    for offset, word in ((0, buffer), (4, 0), (8, len(raw)), (12, len(raw))):
        native.write(storage + offset, word)
    call(native, 0x87a248, [reader])
    require(call(native, 0x87c8dc, [reader, stream + 0x48]) == 1 and native.read(storage + 4) == len(raw),
            "Original ACS reader refused the exact config")
    call(native, 0x87c740, [soup, reader])
    return soup


def native_config_policy(native, wires):
    got = native.base + 0xe0c9bc

    def reference(literal):
        return native.read(got + native.read(native.base + literal))

    trackside_key = reference(0x5ae3bc)
    has_profile_key = reference(0x4db1b0)
    require(script_text(native, native.read(trackside_key)) == "trackside" and
            script_text(native, native.read(has_profile_key)) == "has-profile-data" and
            reference(0x5ae3c0) - native.base == 0x86ed34 and reference(0x5ae3cc) - native.base == 0x4bc8bc and
            reference(0x5ae3d4) - native.base == 0x4d4bb8 and
            all(native.read(native.base + v) - native.base == 0x5ae1d4 for v in (0xdec8e0, 0xdec930)),
            "Original scenery/speedboard selector ownership differs")
    selections = {}
    for key, (tag, raw) in wires.items():
        soup = read_soup(native, raw)
        membership_value = call(native, 0x871a60, [soup, has_profile_key])
        require(membership_value == 0, f"Unexpected native DAT state key value: {key}")
        selection = None
        if tag == "2Ost":
            selection = call(native, 0x86ed34, [soup, trackside_key])
            require(selection == 1, f"Original factory rejected the retained trackside declaration: {key}")
        selections[key] = dict(acceptedConfigBytes=len(raw), hasProfileDataValue=False,
                               selectsTracksideSpec=selection == 1 if selection is not None else None)

    spec, stack = native.alloc(0x380), native.alloc(0x100)
    predicate_offset = native.read(native.base + 0x4da1c0)
    require(native.read(got + predicate_offset) - native.base == 0x871a60, "Original state-key predicate differs")
    native.write(stack + 0x58, predicate_offset)
    branch_proofs = []
    key = b"has-profile-data\0"
    for value in (None, 0, 1):
        fields = b""
        if value is not None:
            entry = bytes([len(key)]) + key + b"\x01" + struct.pack("<I", value)
            fields = struct.pack("<I", len(entry)) + entry
        soup = read_soup(native, b"ACS$" + struct.pack("<III", 1, 0, len(fields)) + fields)
        enabled = call(native, 0x871a60, [soup, has_profile_key])
        require(bool(enabled) == (value == 1), "Original state-key boolean differs")
        native.write(spec + 0x190, 0x44)
        for register, word in ((UC_ARM_REG_R4, got), (UC_ARM_REG_R6, soup),
                               (UC_ARM_REG_R7, spec), (UC_ARM_REG_SP, stack)):
            native.uc.reg_write(register, word)
        end = native.base + 0x4daba4
        native.uc.emu_start(native.base + 0x4dab5c, end, count=4000)
        flags = native.read(spec + 0x190)
        require(native.uc.reg_read(UC_ARM_REG_PC) == end and flags == (0x44 | (ACTOR_FLAG if enabled else 0)),
                "Original state-key flag branch differs")
        branch_proofs.append(dict(authoredInteger=value, nativeBoolean=bool(enabled), outputSpecFlags=hex(flags)))
    return dict(configs=selections, sceneryFactoryVtable="0xdec8e0", speedboardFactoryVtable="0xdec930",
                factory="0x5ae1d4", tracksideSelection="0x86ed34", tracksideSpecConstructor="0x4bc8bc",
                ordinaryScenerySpecConstructor="0x4d4bb8", flagBooleanPredicate="0x871a60",
                flagBooleanCases=branch_proofs)


def native_proofs(expected_body, wires):
    pinned(BINARY, ELF_SHA)
    pinned(CAPTURE / "manifest.json", CAPTURE_SHA)
    native = runtime()
    config_policy = native_config_policy(native, wires)
    proofs = {}
    for tag, (kind, table, default_script, finalizer, actor_ctor, script, class_name) in KINDS.items():
        require(native.read(native.base + table + 0x18) == native.base + default_script and
                native.read(native.base + table + 0x28) == native.base + finalizer,
                f"Unexpected original {kind} spec dispatch")
        spec = native.alloc(0x380)
        native.write(spec, native.base + table)
        native.write(spec + 0x190, 0x44)
        entry = finalizer
        if tag == "bOtt":
            # The typed finalizer delegates to this compound tail. The geometry
            # cohort stays separate from the exact default script/flag check.
            got = native.base + 0xe0c9bc
            tail = native.read(got + native.read(native.base + 0x3730a4))
            require(tail - native.base == 0x4cc8a8, "The original turntable finalizer tail differs")
            native.write(spec + 0x298, 1)
            entry = tail - native.base
        observed = []

        def record(_cpu, address, _size, _data):
            observed.append(address - native.base)

        expected_calls = (0x4d4664, 0x7c51f8, 0x7c1dec, default_script, 0x90dc7c)
        hooks = [native.uc.hook_add(UC_HOOK_CODE, record, begin=native.base + at, end=native.base + at)
                 for at in expected_calls]
        try:
            call(native, entry, [spec])
        finally:
            for hook in hooks:
                native.uc.hook_del(hook)
        require(tuple(observed) == expected_calls and (script, class_name) ==
                (script_text(native, native.read(spec + 0x44)), script_text(native, native.read(spec + 0x48))) and
                native.read(spec + 0x190) == 0x44 | ACTOR_FLAG, f"Original {kind} did not enable DAT state")
        ancestry = call(native, 0x90dc7c, [native.read(spec + 0x4c), native.base + 0xc76c0c])
        require(ancestry == 1, f"The original built-in {class_name} does not derive from PropertyObject")
        actor, ref, stream = native.alloc(0x800), native.alloc(4), native.alloc(0x4100)
        native.write(ref, spec)
        call(native, actor_ctor, [actor, ref, SCENE])
        vtable, getter, writer = DISPATCH[tag]
        require(native.read(actor) == native.base + vtable and native.read(actor + 0x18) & ACTOR_FLAG,
                f"Original typed actor {tag} lost its resolved spec flag")
        mask = call(native, getter, [actor])
        require(mask & STATE_MASK, f"Original typed actor {tag} was excluded from DAT state")
        call(native, 0x63d9bc, [stream, SCENE])
        call(native, writer, [actor, stream + 0x48])
        raw = bytes(native.uc.mem_read(native.read(stream + 0x18), native.read(stream + 0x1c)))
        require(raw == expected_body, f"Original {kind} default state differs from the archived controls")
        proofs[tag] = dict(specVtable=hex(table), typedFinalizer=hex(finalizer), executedEntry=hex(entry),
                           originalCalls=[hex(at) for at in observed], script=script, scriptClass=class_name,
                           propertyObjectAncestry=True, initialSpecFlags="0x44",
                           finalSpecFlags=hex(native.read(spec + 0x190)), typedConstructor=hex(actor_ctor),
                           membershipGetter=hex(getter), actorMembershipFlags=hex(mask), stateWriter=hex(writer),
                           unactivatedDefaultStateHex=raw.hex())

    negative = native.alloc(0x380)
    native.write(negative, native.base + 0xde8b70)
    native.write(negative + 0x190, 0x44)
    call(native, 0x4d4664, [negative])
    require(native.read(negative + 0x190) == 0x44 and not native.read(negative + 0x4c),
            "Original generic scenery negative control unexpectedly joined DAT state")
    return proofs, dict(specVtable="0xde8b70", initialSpecFlags="0x44", finalSpecFlags="0x44", scriptClass=None), config_policy


def verify(source, turntable_archive):
    census = json.loads(pinned(HERE / "northbay-dat-actor-membership-r4.json", CENSUS))
    require(census["routeKuid"] == ROUTE and census["sourceObsSha256"] == OBS_SHA, "R4 source differs")
    claims = [row for row in census["classAndResource"] if row["membership"] == "unresolved-exact-spec" and
              row["tag"] in KINDS]
    actual = Counter()
    source_rows = {row.id: row for row in read_legacy_obs(pinned(source, OBS_SHA))}
    seen = set()
    joins = []
    for row in claims:
        ids, tag, placed = row["actorIds"], row["tag"], row["wireKuid"]
        require(len(ids) == len(set(ids)) and not seen.intersection(ids), "Target actor IDs overlap")
        require(all(source_rows[i].tag.decode("ascii") == tag and
                    packed_kuid(source_rows[i].content, source_rows[i].packed_user) == placed for i in ids),
                f"Target {tag} OBS8 records differ from the exact placed KUID {placed}")
        seen.update(ids)
        actual[tag] += len(ids)
        joins.append(dict(tag=tag, actorIds=ids, wireKuid=placed, resolvedKuid=row["selectedKuid"]))
    require(dict(actual) == COUNTS, "Target Northbay class population differs")
    configs, wires = exact_config_sources(claims, turntable_archive)
    require(len(configs) == 17, "The target exact config count differs")
    proofs, negative, config_policy = native_proofs(bytes.fromhex(census["freshDatControls"]["commonActorBodyHex"]), wires)
    prior = census["counts"]
    return dict(schema="trainzlab-northbay-typed-profile-dat-membership/1", routeKuid=ROUTE,
                sourceObsSha256=OBS_SHA, initialCensusSha256=CENSUS, originalElfSha256=ELF_SHA,
                originalCaptureManifestSha256=CAPTURE_SHA, targetClassCounts=COUNTS, configSources=configs,
                targetExactActorJoins=joins, nativeConfigPolicy=config_policy, nativeDefaults=proofs, genericNegativeControl=negative,
                combinedMembership=dict(included=prior["included-by-exact-spec"] + prior["included-by-industry-kind"] +
                                          len(seen), excluded=sum(v for k, v in prior.items() if k.startswith("excluded-")),
                                          unresolved=prior["unresolved-exact-spec"] - len(seen)),
                scope="Exact retained asset config plus original class default and actor-state selection. "
                      "State bytes cover the native default constructor control and archived fresh control bodies.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("source", "turntable_archive", "output"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    require(not args.output.exists(), "Use a fresh receipt")
    receipt = verify(args.source, args.turntable_archive)
    with args.output.open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(receipt, stream, indent=2)
        stream.write("\n")
    print(json.dumps(receipt["combinedMembership"]))


if __name__ == "__main__":
    main()
