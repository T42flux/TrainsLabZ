"""Verify all remaining Northbay JBOm memberships and stage default-state controls."""

import argparse
from collections import Counter
import json
from pathlib import Path
import struct

from import_local_kuid98 import JaArchive, cdp_assets, config_key, label
from normalize_local_route_obs98 import packed_kuid
from probe_native_stock_factory98 import bind_large_buffers
from probe_northbay_dat_actor_membership98 import (
    ACTOR_FLAG, BINARY, CAPTURE, CAPTURE_SHA, DISPATCH, ELF_SHA, HERE, OBS_SHA, ROUTE,
    SCENE, STATE_MASK, call, digest, pinned, require, resolve, runtime,
)
from probe_northbay_typed_dat_membership98 import CENSUS, read_soup
from read_legacy_route_obs98 import read_legacy_obs
from virtual_outputs import VirtualOutputs


LIVE = HERE / "trainz22-route-dependencies-live98"
MODELS = "2dd52b04e664a7f6661e453df2f48aca9159de3d66e5c9f65e74afe5b73b4c28"
APPROVAL = "c495a6553c16cb2c262c0042265c50c386dde713a2113a936bf0b8d9e267cf26"
LOCATORS = "0d66845af61d77007c272a61c0cbb2e6b61811b0989f11b0abfec9f88ff04959"
TYPED = "507dc91b62b11c51462f1a75c17a881fc31d9609f1af5f66d429d3e781ccaee7"
ACTIVATED_PORTAL = "e4902b08abc6ae90c590843defa12302d7e3e9956040dbd850c237264472d63e"
ANDROID_ARCHIVE = "8c3555ad1be4a47d716902192b6418edb92e866dd6b010e4d8e84fd54e00aa83"
ANDROID_CONFIG = "ff4e5e6616867eb31eaa8c49a75dc05c4a42d9615ac81b3045d1d592bac64579"
ANDROID_MEMBER = "hash-4C/kuid _1 101318/config.chump"
ANDROID_GUEST = "/sdcard/Android/data/com.n3vgames.android.trainz/files/TrainzResources/builtin/android-1.ja"
BUILTIN = "-1:101318:127"
PORTAL = "30501:22006:0"


def load(path, sha):
    return json.loads(pinned(path, sha))


def parse_sources(path):
    return {label(member["key"]): member for member in cdp_assets(path)}


def source_locators(value, wanted):
    if isinstance(value, dict):
        if (value.get("kuid") in wanted and value.get("status") == "exact-local-config" and
                value.get("selected", "").lower().endswith(".cdp")):
            yield value["kuid"], HERE.parent / value["selected"]
        for child in value.values():
            yield from source_locators(child, wanted)
    elif isinstance(value, list):
        for child in value:
            yield from source_locators(child, wanted)


def configs_for(claims):
    models = load(LIVE / "northbay-ts10-scenery-models-r8/scenery.json", MODELS)
    require((models["routeKuid"], models["sourceObsSha256"]) == (ROUTE, OBS_SHA),
            "Prepared scenery ledger belongs to another map")
    wanted = {row["selectedKuid"]: row for row in claims if row["wireKuid"] != BUILTIN}
    sources, controls, receipts = {}, {}, {}

    def add(key, path, authority, expected_config=None, archive_sha=None):
        if path not in sources:
            sources[path] = parse_sources(path)
        asset = sources[path][key]
        cfg = asset["config"]
        raw = asset["configBytes"]
        config_sha = digest(raw)
        require(expected_config is None or config_sha == expected_config, f"Pinned scenery config differs: {key}")
        require(label(config_key(cfg["kuid"])) == key and cfg["kind"] == "scenery" and
                not {"script", "class", "trackside", "has-profile-data", ".mapobject"}.intersection(cfg),
                f"The selected scenery config requires an independent selector: {key}")
        controls[key] = raw
        receipts[key] = dict(wireKuid=wanted[key]["wireKuid"], resolvedKuid=key, source=str(path),
                             sourceAuthority=authority, sha256=config_sha, archiveSha256=archive_sha,
                             bytes=len(raw), actors=len(wanted[key]["actorIds"]))

    for key, row in wanted.items():
        model = models["models"].get(row["wireKuid"])
        if model is None:
            continue
        require(model["bindingKuid"] == key, f"Prepared model resolved a different KUID for {row['wireKuid']}")
        add(key, HERE.parent / model["source"], "prepared-scene-model", model["configSha256"])
    require(len(controls) == 4 and sum(row["actors"] for row in receipts.values()) == 42 and
            models["models"][BUILTIN]["bindingKuid"] == BUILTIN and models["models"][BUILTIN]["actors"] == 1,
            "Priority prepared source groups differ")

    approved = LIVE / "approved-export-r1"
    export = load(approved / "receipt.json", APPROVAL)
    for archive in export["exports"]:
        keys = {key.removeprefix("<kuid2:").removesuffix(">") for key in archive["keys"]
                if key.startswith("<kuid2:")}
        wanted_here = sorted((keys & wanted.keys()) - controls.keys())
        if not wanted_here:
            continue
        path = approved / archive["file"]
        pinned(path, archive["sha256"])
        for key in wanted_here:
            add(key, path, "approved-dependency-export", archive_sha=archive["sha256"])

    lookup = load(LIVE / "official-variant-closure.json", LOCATORS)
    for key, path in source_locators(lookup, wanted.keys() - controls.keys()):
        if key in controls or not path.is_file():
            continue
        add(key, path, "retained-official-variant-exact-config", archive_sha=digest(path.read_bytes()))
    require(controls.keys() == wanted.keys() and len(controls) == 53,
            f"Missing exact selected scenery config groups: {sorted(wanted.keys() - controls.keys())}")
    return controls, receipts


def builtin_archive(native, fs, archive):
    with JaArchive(str(archive)) as source:
        _, entry = source.find(ANDROID_MEMBER)
        raw, complete, _ = source.get_data(entry, allow_partial=False)
        require(complete and source.check(entry, raw) is True and digest(raw) == ANDROID_CONFIG,
                "Built-in People_Group original config failed CRC or SHA-256")
    before = len(fs.events)
    record, spec = resolve(native, BUILTIN)
    require(record["status"] == "exact" and record["specVtable"] == "0xde8b70" and not record["stateFlag"] and
            not record["hasScriptSource"] and not record["hasResolvedClass"],
            "Original People_Group did not resolve the exact built-in and clear state flag")
    reads = [row for row in fs.events[before:] if row["nr"] == 3 and row.get("path") == ANDROID_GUEST]
    require(reads, "Exact built-in did not read the mounted original archive")
    return dict(wireKuid=BUILTIN, archive=archive.name, archiveSha256=ANDROID_ARCHIVE,
                member=ANDROID_MEMBER, configSha256=ANDROID_CONFIG, configCrcVerified=True,
                nativeResolver=record, archiveReads=len(reads), resultSpecFlags=hex(native.read(spec + 0x190)))


def native_controls(configs, archive):
    pinned(BINARY, ELF_SHA)
    pinned(CAPTURE / "manifest.json", CAPTURE_SHA)
    fs = VirtualOutputs("/data/__surveyor_research__")
    fs.mount_readonly_file(ANDROID_GUEST, archive)
    require(fs.readonly_sources[-1]["sha256"] == ANDROID_ARCHIVE, "The retained original Android archive differs")
    native = runtime(fs)
    buffers = bind_large_buffers(native)
    got = native.base + 0xe0c9bc

    def reference(literal):
        return native.read(got + native.read(native.base + literal))

    trackside_key, state_key = reference(0x5ae3bc), reference(0x4db1b0)
    require(reference(0x5ae3c0) - native.base == 0x86ed34 and reference(0x5ae3d4) - native.base == 0x4d4bb8
            and reference(0x7c2050) - native.base == 0x819898 and reference(0x4da1c0) - native.base == 0x871a60,
            "The native factory, explicit script or state configuration predicate differs")
    selections = {}
    for key, raw in configs.items():
        soup = read_soup(native, raw)
        filename, class_ref = native.alloc(260), native.alloc(4)
        marker = call(native, 0x86ed34, [soup, trackside_key])
        authored = call(native, 0x819898, [soup, filename, class_ref])
        state = call(native, 0x871a60, [soup, state_key])
        require((marker, authored, native.read(class_ref), state) == (0, 0, 0, 0),
                f"The exact original source config selected a different state branch: {key}")
        selections[key] = dict(consumedConfigBytes=len(raw), tracksideSelection=False, authoredScript=False,
                               authoredProfileData=False)

    params, spec, actor, spec_reference = native.alloc(16), native.alloc(0x380), native.alloc(0x800), native.alloc(4)
    call(native, 0x120528, [params])
    default_flags = native.read(params)
    require(default_flags == 0x44, "Original MapObject spec constructor flag defaults differ")
    native.write(spec, native.base + 0xde8b70)
    native.write(spec + 0x190, default_flags)
    call(native, 0x4d4664, [spec])
    require(native.read(spec + 0x190) == default_flags and not native.read(spec + 0x4c),
            "The original ordinary scenery spec acquired an unproven state flag")
    native.write(spec_reference, spec)
    call(native, 0x4d8ab8, [actor, spec_reference, SCENE])
    vtable, getter, _ = DISPATCH["JBOm"]
    require(native.read(actor) == native.base + vtable, "Ordinary native constructor created a different actor class")
    flags = call(native, getter, [actor])
    require(not flags & STATE_MASK, "Generic scenery unexpectedly participates in the actor-state section")
    builtin = builtin_archive(native, fs, archive)
    return dict(configSelectors=selections,
                ordinarySceneryDefault=dict(specParametersConstructor="0x120528", specFactory="0x5ae1d4",
                                            ordinarySpecConstructor="0x4d4bb8", specFinalizer="0x4d4664",
                                            actorConstructor="0x4d8ab8", originalClassVtable=hex(vtable),
                                            initialSpecFlags=hex(default_flags), actorMembershipFlags=hex(flags)),
                builtin=builtin, boundedArchiveAllocations=buffers)


def default_records(census, typed, original):
    portal = load(HERE / "northbay-portal-dat-activation-r1.json", ACTIVATED_PORTAL)
    portal_body = portal["datActorState"]
    require(portal["asset"] == PORTAL and portal["passed"] and portal_body["meshActivated"] and
            portal_body["writer"] == "0x4f66a8", "Missing activated exact PortalTunnel default control")
    rows = {}

    def join(group, body):
        for actor_id in group["actorIds"]:
            row = original[actor_id]
            require(actor_id not in rows and row.tag.decode("ascii") == group["tag"] and
                    packed_kuid(row.content, row.packed_user) == group["wireKuid"],
                    f"Default-writer evidence did not join original actor {actor_id}")
            rows[actor_id] = (row.tag, body)

    for group in typed["targetExactActorJoins"]:
        control = typed["nativeDefaults"][group["tag"]]
        require(control["stateWriter"] == "0x4dcb44", "Unexpected typed default-writer procedure")
        join(group, bytes.fromhex(control["unactivatedDefaultStateHex"]))
    for group in census["classAndResource"]:
        if group["membership"] != "included-by-exact-spec":
            continue
        asset = group["wireKuid"]
        control = census["originalDefaultWriterControls"][asset]
        raw = bytes.fromhex(control["unactivatedBodyHex"])
        if asset == PORTAL:
            require(raw == bytes.fromhex(portal_body["bytes"]) and digest(raw) == portal_body["sha256"],
                    "Activated and unactivated exact portal defaults differ")
        else:
            require(control["matchingFreshOutbackActorIds"], f"Missing same-KUID fresh control for {asset}")
        join(group, raw)
    require(len(rows) == 251, "Controlled typed-default source population differs")
    encoded = b"".join(struct.pack("<I4sI", identity, tag, len(body)) + body
                       for identity, (tag, body) in sorted(rows.items()))
    cursor, checked = 0, {}
    while cursor < len(encoded):
        identity, tag, size = struct.unpack_from("<I4sI", encoded, cursor)
        cursor += 12
        checked[identity] = (tag, encoded[cursor:cursor + size])
        cursor += size
    require(cursor == len(encoded) and checked == rows and list(checked) == sorted(rows),
            "Controlled default row framing did not round trip")
    return encoded, dict(rows=len(rows), actorIds=sorted(rows), sourceCensusSha256=CENSUS,
                         typedDefaultReceiptSha256=TYPED, activatedPortalReceiptSha256=ACTIVATED_PORTAL,
                         stateScope="Original writer default-control rows at exact Northbay actor IDs. "
                                    "Evidence fixture only, independent of live route-state initialization.")


def prepare(source, archive):
    census = load(HERE / "northbay-dat-actor-membership-r4.json", CENSUS)
    typed = load(HERE / "northbay-typed-dat-membership-r2.json", TYPED)
    require((census["routeKuid"], typed["routeKuid"], census["sourceObsSha256"], typed["sourceObsSha256"]) ==
            (ROUTE, ROUTE, OBS_SHA, OBS_SHA) and typed["combinedMembership"]["unresolved"] == 156,
            "Prior source and typed membership evidence differ")
    actors = {row.id: row for row in read_legacy_obs(pinned(source, OBS_SHA))}
    claims = [row for row in census["classAndResource"] if row["tag"] == "JBOm" and
              row["membership"] == "unresolved-exact-spec"]
    claimed = set()
    for group in claims:
        ids = group["actorIds"]
        require(not claimed.intersection(ids) and all(actors[i].tag == b"JBOm" and
                packed_kuid(actors[i].content, actors[i].packed_user) == group["wireKuid"] for i in ids),
                "Original JBOm actor identity does not match the previous source census")
        claimed.update(ids)
    require(len(claims) == 54 and len(claimed) == 156, "The JBOm actor or config count differs")
    configs, sources = configs_for(claims)
    native = native_controls(configs, archive)
    encoded, fixture = default_records(census, typed, actors)
    totals = typed["combinedMembership"]
    counts = dict(included=totals["included"], excluded=totals["excluded"] + len(claimed),
                  unresolved=totals["unresolved"] - len(claimed))
    require(sum(counts.values()) == len(actors) and counts["unresolved"] == 0, "Incomplete combined membership")
    report = dict(schema="trainzlab-northbay-jbom-profile-dat-membership/1", routeKuid=ROUTE,
                  sourceObsSha256=OBS_SHA, originalElfSha256=ELF_SHA, originalCaptureManifestSha256=CAPTURE_SHA,
                  combinedMembership=counts, classifiedJBOmGroups=len(claims), classifiedJBOmPlacements=len(claimed),
                  priorityPreparedPlacements=43, sourceAuthorityGroups=dict(Counter(v["sourceAuthority"] for v in sources.values())),
                  selectedConfigSources=sources, nativeControls=native,
                  excludedGroups=[dict(wireKuid=row["wireKuid"], resolvedKuid=row["selectedKuid"],
                                       actorIds=row["actorIds"]) for row in claims],
                  defaultRowFixture=dict(fixture, path="typed-default-actor-records.bin", bytes=len(encoded),
                                         sha256=digest(encoded)),
                  unavailableInitializedIndustryPayloads=sorted(row["actorId"] for row in census["industrySourceInputs"]
                                                              if row["wireKuid"] != PORTAL),
                  completeInitializedDat=False)
    return encoded, report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("source", "android_archive", "output"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    require(not args.output.exists(), "Use a fresh output directory")
    frames, receipt = prepare(args.source, args.android_archive)
    args.output.mkdir()
    with (args.output / receipt["defaultRowFixture"]["path"]).open("xb") as stream:
        stream.write(frames)
    with (args.output / "receipt.json").open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(receipt, stream, indent=2)
        stream.write("\n")
    print(json.dumps(receipt["combinedMembership"], sort_keys=True))


if __name__ == "__main__":
    main()
