"""Account for the retained sources required by Northbay's initialized Industry DAT rows."""

import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import re
import struct
from zipfile import ZipFile

from import_local_kuid98 import cdp_assets, chunks, config_key, files_in, label, parse_chump, scan_cdp
from cdp_compression import decode_bitstream
from cdpunpack.bitreader import BitReader
import cdpunpack.huffman as huffman
import cdpunpack.lzss as lzss
from gsl_parse import parse_library
from read_legacy_route_obs98 import read_legacy_obs


HERE = Path(__file__).resolve().parent
LIVE = HERE / "trainz22-route-dependencies-live98"
ROUTE = "44700:829045:1"
OBS = "4d5aa9dd2606abc394391ba6cb852644ec02beceab4ea76349037fa00b38f7eb"
AUTHORITY = "6a4d85151c4a96aa029f3ea82aa3c04951b217faaac7b9e6317ee3c4457ecb24"
CALLBACKS = "ee79040bdb26eab90436b849dcf4fa3231fd77c9f538e0cfb7b29313ad371baa"
PROFILE_SEARCH = "11d0a684252451a72ca8252663a005b3ddf023bcf9fa789ab5a47e998dc970b0"
APK = "ee074541c5aa13b57595d5863343094ab4e06c0fd582971a2ae6417f8a2201c4"
PORTAL = "30501:22006:0"
WATER = "86661:144043:4"
EXTRA_CDPS = {
    "northbay-bridge-library-rev3.cdp": "197485b4d673a910a9550b718411444f769960898c5e591335924960f7ca83aa",
    "northbay-garratt-authorized-deps.cdp": "7712e927618aad620f2eed7736317d111ff72a9c52ec1c2e168307e6f879d27b",
    "northbay-garratt.cdp": "5631ec49f63ff8aeaeae695ddda48fc7d13465215ecfe2d93fddbe205265a572",
    "northbay-local-missing-scenery-r518.cdp": "88f931e37d1241c244b1914d8ca8fa4c6089a331ed88a674b56f1dd2addd6702",
    "northbay-ts10-route-actor-aliases.cdp": "07f96913319be03be935868940037de8c33f48b7f3d6b3434a806154f75bc59b",
    "northbay-water-tower.cdp": "390843c4d359ca6d90cb06a88f43542a71abafe50e2dad8a58b51272c408adee",
    "r532-authorised-industry-deps.cdp": "a21a739859a97c00a2f61fa06f72065e092c669368b0a8608b7a6e9ee51551b8",
    "r532-northbay-hyde-base-official.cdp": "804cd07624a6347c75518a7999b95a9c3d160ba4d30c3e6f045a426bc33a93f7",
}
WRITER_CONTROLS = {
    "usa-fresh-industry-coal-dat-state-r1.json": "c7a66d93efeec3b5d35e2a5cc78cb2ce5c68b7411a7e0a60d5ae4ac835799c0b",
    "usa-fresh-industry-multiple-dat-state-r1.json": "29bc9e6778f02f4cdc5b931c663125e9b2de9c217906ec8fdc6fe06f2c5e3424",
    "northbay-portal-dat-activation-r1.json": "e4902b08abc6ae90c590843defa12302d7e3e9956040dbd850c237264472d63e",
}
BASE_SOURCES = {
    "baseindustry": "a82ebeb2c636ef027b22fa3ad8cd89276d7200e7d606945767ae021d47154a3e",
    "genericindustry": "fc16aeabdbd5313eedeb5bc6c2dee0d58e54d9f28c96bcab8ffd5cc2cbdcb784",
    "genericpassengerstation": "bc35c87e638dd69ee2b9e87bb9f42e7642c22051bfa7d9a9613db195ab22a707",
    "industry": "b9c86c30f48a5423010aaf52ac1f541ae6bebfe827f02408c0cb3260a76abb9b",
    "propertyobject": "760cc3c573e0959a68c7c330f9c521e9518705fb2a32f53a9b368702ef1333f6",
}


def digest(data):
    return sha256(data).hexdigest()


def require(condition, message):
    if not condition:
        raise ValueError(message)


def pinned(path, sha):
    data = path.read_bytes()
    require(digest(data) == sha, f"Retained input differs: {path}")
    return data


def previous_and_extra_profiles():
    prior = json.loads(pinned(HERE / "northbay-legacy-editor-intake-r548.json", PROFILE_SEARCH))["retainedProfileSearch"]
    require(prior["compatibleCount"] == 0 and prior["assetConfigs"] == 356, "Previous exact route inventory differs")
    old = {Path(name).name for name in prior["archives"]}
    examined, profiles = {}, []
    for name, sha in EXTRA_CDPS.items():
        path = LIVE / name
        require(name not in old, "Earlier profile search already counted this archive")
        pinned(path, sha)
        errors = []
        assets = list(scan_cdp(path, errors))
        require(not errors, f"Unreadable configs in Northbay profile search: {errors}")
        examined[name] = dict(sha256=sha, configCount=len(assets))
        for asset in assets:
            if asset.kind == "profile":
                profiles.append(dict(asset=label(asset.key), routeKuid=label(config_key(asset.config["map-kuid"])),
                                     archive=name))
    return dict(previousReceiptSha256=PROFILE_SEARCH, priorConfigs=prior["assetConfigs"],
                priorCandidates=prior["profileCandidates"], additionalArchives=examined,
                totalConfigs=prior["assetConfigs"] + sum(row["configCount"] for row in examined.values()),
                additionalCandidates=profiles,
                matchingExactRouteProfiles=[row for row in profiles if row["routeKuid"] == ROUTE])


def retained_mobile_profiles(userdata):
    directory = userdata / "local"
    rows = []
    for path in sorted(directory.glob("hash-*/*/config.chump")):
        raw = path.read_bytes()
        cfg = parse_chump(raw)
        row = dict(member=path.relative_to(directory).as_posix(), sha256=digest(raw), kind=cfg["kind"])
        if cfg["kind"] == "profile":
            row["routeKuid"] = label(config_key(cfg["map-kuid"]))
        rows.append(row)
    require(len(rows) == 2, "The bounded original mobile local source inventory changed")
    return dict(configs=rows, matching=[row for row in rows if row.get("routeKuid") == ROUTE])


def retained_base_libraries(apk, userdata):
    pinned(apk, APK)
    libraries = userdata / "libraries"
    controls = {}
    with ZipFile(apk) as mobile:
        for name, sha in BASE_SOURCES.items():
            member = f"assets/TrainzResources/scripts/{name}.gs"
            script = mobile.read(member)
            require(digest(script) == sha, f"Original mobile script differs: {member}")
            path = libraries / (name + ".gsl")
            compiled = parse_library(path)
            require(compiled["script"].casefold() == name + ".gs", f"Retained compiled source identity differs: {name}")
            controls[name] = dict(sourceMember=member, sourceSha256=sha, compiledSha256=digest(path.read_bytes()),
                                  compiledLibraryId=compiled["libId"],
                                  propertyExports=sorted({word for word in compiled["strings"] if
                                      any(part in word for part in ("::GetProperties(", "::SetProperties(")) and
                                      any(owner in word for owner in ("@PropertyObject::", "@BaseIndustry::",
                                                                       "@GenericIndustry::", "@GenericPassengerStation::"))}))
            if name == "baseindustry":
                require(b"industryProductInfoCollection.GetProperties(soup, me)" in script and
                        b'GenericIndustry.userDescription' in script,
                        "Retained BaseIndustry no longer identifies its property state")
            elif name == "genericpassengerstation":
                require(b"InitPassengerStation(2)" in script, "Passenger platform initializer differs")
    return controls


class StrictBits(BitReader):
    def read_bits(self, count):
        if self.position + count > self.num_bits:
            raise ValueError("Truncated CDP script bitstream")
        return super().read_bits(count)

    def read_bit(self):
        if self.position >= self.num_bits:
            raise ValueError("Truncated CDP script bitstream")
        return super().read_bit()


def selected_member(archives, evidence, key, name):
    archive_name = evidence["archive"]
    path = LIVE / archive_name
    if not path.is_file():
        path = LIVE / "approved-export-r1" / archive_name
    if path not in archives:
        pinned(path, evidence["archiveSha256"])
        archives[path] = {label(member["key"]): member for member in cdp_assets(path)}
    asset = archives[path][key]
    require([node[2].rstrip(b"\0") for node in asset["nodes"] if node[0] == "compression"] == [b"LZSS"],
            "The expected retained CDP compression differs")
    files, = [node[2] for node in asset["nodes"] if node[0] == "files"]
    entry, = [blob for label_, blob in files_in(chunks(files)) if label_.casefold() == name.casefold()]
    require(len(entry) >= 4, f"Truncated approved script record: {name}")
    size, = struct.unpack_from("<I", entry)
    require(0 < size <= 512 * 1024, "Script record exceeds the replay bound")
    raw = lzss.decompress_lzss(entry[4:], size)
    require(len(raw) == size, f"Wrong restored script extent for {key}/{name}")
    return raw


def source_families(authored, callbacks, original_actors, userdata):
    huffman.BitReader = lzss.BitReader = StrictBits
    lzss.decompress_bitstream = decode_bitstream
    indexed = {row["sourceKuid"]: row for row in callbacks["assets"]}
    archives, families, classes = {}, {}, Counter()
    for key, evidence in authored["assets"].items():
        if key == PORTAL:
            continue
        claim = indexed[key]
        config = evidence["config"]
        rows = [row for row in authored["records"] if row["sourceKuid"] == key]
        require(len(rows) == claim["placements"] and
                claim["configSha256"] == evidence["sourceSha256"] and
                (config["class"], config["script"]) == (claim["className"], claim["scriptName"]),
                f"Industry source lineage differs for {key}")
        identities = []
        for row in rows:
            source = original_actors[row["recordId"]]
            require(source.tag == b"DNIm" and digest(source.body) == row["frameSha256"] and
                    source.subclass.industry.hex() == row["industryExtensionHex"],
                    f"An original placed industry row differs: {row['recordId']}")
            identities.append(row["recordId"])
        queues = config.get("queues", {})
        processes = config.get("processes", {})
        require(list(queues) == claim["queueKeys"] and list(processes) == claim["processKeys"] and
                processes and all(value["start-enabled"] == [1] for value in processes.values()),
                f"The retained authored process inventory differs for {key}")
        policy = claim.get("policy", {})
        file = config["script"]
        verification = claim["verification"]
        user, content, revision = key.split(":")
        cache = userdata / "cache/libraries"
        candidates = (cache / f"kuid {user} {content}", cache / f"kuid2 {user} {content} {revision}")
        compiled = sorted(filename.relative_to(cache).as_posix() for root in candidates for filename in root.glob("*.gsl"))
        require(not compiled, f"Recheck newly available exact Industry script cache for {key}")
        if verification == "protected-record":
            protected = selected_member(archives, evidence, key, file)
            script = dict(protectedMember=file, protectedSha256=digest(protected))
            contract = "protected-child-script"
        else:
            member = file if file.casefold().endswith(".gs") else file + ".gs"
            origin = evidence.get("meshAlias", evidence)
            actual = selected_member(archives, origin, origin.get("kuid", key), member)
            require(digest(actual) == claim["scriptSha256"], f"Approved readable script bytes differ for {key}")
            script = dict(readableMember=member, readableSha256=digest(actual), sourceKuid=origin.get("kuid", key),
                          includes=policy["includes"], bases=policy["bases"],
                          callbacks={m: policy["methods"][m] for m in ("Init", "GetProperties", "SetProperties")
                                     if m in policy["methods"]})
            if verification == "readable-declared-alias":
                protected_member = callbacks["hyde"]["placedWrapperScript"]
                exact = selected_member(archives, evidence, key, protected_member["member"])
                require(digest(exact) == protected_member["sha256"], "Hyde placed wrapper provenance differs")
                script.update(protectedMember=protected_member["member"], protectedSha256=digest(exact))
                contract = "protected-wrapper-with-readable-alias"
            elif policy["bases"] == ["GenericIndustry"]:
                contract = "generic-industry-thread"
            elif policy["bases"] == ["GenericPassengerStation"]:
                contract = "passenger-platform-init"
            elif "GetProperties" in policy["methods"]:
                contract = "base-industry-child-property-writer"
            else:
                contract = "base-industry-inherited-property-writer"
        classes[contract] += len(rows)
        families[key] = dict(actors=identities, wireKuids=claim["wireKuids"], configSha256=claim["configSha256"],
                             className=claim["className"], contract=contract, script=script, compiledCandidates=compiled,
                             authoredQueues=queues, authoredProcesses=processes)
    require(len(families) == 15 and sum(classes.values()) == 37 and classes["generic-industry-thread"] == 21,
            "Northbay Industry contract population differs")
    water = families[WATER]
    q, = water["authoredQueues"].values()
    process, = water["authoredProcesses"].values()
    require(len(water["actors"]) == 10 and q["size"] == q["initial-count"] == [18000] and
            process["duration"] == [60] and process["outputs"]["0"]["amount"] == [500],
            "The Northbay water tank initial declaration differs")
    return families, dict(sorted(classes.items()))


def writer_controls():
    fixtures = {}
    for name, sha in WRITER_CONTROLS.items():
        receipt = json.loads(pinned(HERE / name, sha))
        state = receipt["datActorState"]
        raw = bytes.fromhex(state["bytes"])
        require(receipt["passed"] and state["writer"] == "0x4f66a8" and digest(raw) == state["sha256"]
                and len(raw) == state["size"], "Original Industry writer control differs")
        fixtures[receipt["asset"]] = dict(receiptSha256=sha, stateSha256=state["sha256"],
                                           stateBytes=len(raw), activated=state["meshActivated"])
    require(sorted(row["stateBytes"] for row in fixtures.values()) == [22, 123, 323],
            "Original Industry writer control population differs")
    return fixtures


def verify(source, apk, userdata):
    actors = {row.id: row for row in read_legacy_obs(pinned(source, OBS))}
    authored = json.loads(pinned(HERE / "northbay-industry-authority-r533-r5.json", AUTHORITY))
    callbacks = json.loads(pinned(HERE / "northbay-industry-callback-authority-r3.json", CALLBACKS))
    require(authored["routeKuid"] == ROUTE and callbacks["sourceAuthoritySha256"] == AUTHORITY,
            "Retained Industry authority belongs to another route")
    profile = previous_and_extra_profiles()
    local_profiles = retained_mobile_profiles(userdata)
    require(profile["totalConfigs"] == 390 and not profile["matchingExactRouteProfiles"] and not local_profiles["matching"],
            "A new retained profile match needs independent analysis")
    families, contracts = source_families(authored, callbacks, actors, userdata)
    return dict(schema="trainzlab-northbay-initialized-industry-source-census/1", routeKuid=ROUTE,
                sourceObsSha256=OBS, sourceAuthoritySha256=AUTHORITY, callbackAuthoritySha256=CALLBACKS,
                retainedProfileSearch=profile, originalMobileLocalProfileSearch=local_profiles,
                compiledBaseLibraryEvidence=retained_base_libraries(apk, userdata),
                sourceFamilies=families, placementsByContract=contracts, originalWriterControls=writer_controls(),
                industryWriter=dict(entry="0x4f66a8", baseWriter="0x4dcb44", extensionVersion=101,
                    countOffset="0x420", processTableOffset="0x424", processStride="0x38",
                    activationRequired=["base GameObject state", "script property Soup", "actor queue state",
                                        "process enable byte", "active input and output vectors", "process timer word"]),
                sameRouteInitializedBodies=0,
                scope="Byte-authenticated config, script, source actor and original writer controls. "
                      "Initialized source actors require the exact live script and process state.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("source", "original_mobile_apk", "original_mobile_userdata", "output"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    require(not args.output.exists(), "Use a fresh receipt path")
    result = verify(args.source, args.original_mobile_apk, args.original_mobile_userdata)
    with args.output.open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(result, stream, indent=2)
        stream.write("\n")
    print(json.dumps(dict(families=len(result["sourceFamilies"]), contracts=result["placementsByContract"],
                          profilesChecked=result["retainedProfileSearch"]["totalConfigs"])))


if __name__ == "__main__":
    main()
