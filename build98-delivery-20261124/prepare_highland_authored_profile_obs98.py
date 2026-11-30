"""Prepare the exact Highland Steaming Chips OBS projection and profile4 source index."""

import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import struct

from normalize_local_route_obs98 import HEADER9, TRAILER9
from prepare_highland_steaming_chips98 import CONFIG_SHA, PROFILE, PROFILE_SHA, ROUTE, chump_at, kuid, require, rules
from read_partitioned_route_banks98 import (
    MEMBER, PROFILE_ACTOR, PROFILE_ACTOR_END, RULE_BANK_TRAILER, decode_kuid, parse_chump, read_members,
)


ENTRY_SHA = "81b2b5709a0bf41a7a53248239239761f9201ee5d8f6bde16dc18b93751dfc4e"
MAP_EXPORT_SHA = "e15f90c0105d3ca012f0f4e4ba66243b4ed0463edc14bcc53da8fbc187e50303"
ORIGINAL_EMPTY_OBS = "maps/black-forest/surveyor/bundles/447264-100030/session/profile.obs"
ORIGINAL_EMPTY_SHA = "d8c4daf405ac605bec724afa937820363b3b2c146a6fde6369b470d28a9b53b9"
OBS12_HEADER = struct.pack("<III", 8, 12, 0xFFFFFFFF)
OBS12_END = PROFILE_ACTOR_END + struct.pack("<I", 0)
REFERENCE_PREFIX = bytes.fromhex("00000000660000000100000000")
EXPECTED_REFERENCES = {"2Ost": 108, "JBOm": 2, "bOgs": 213, "bOnj": 70, "bOtt": 1, "DNIm": 3}
RULE_LABEL_PREFIX = struct.Struct("<2I3sI5sI")


def digest(raw):
    return sha256(raw).hexdigest()


def pinned(path, expected):
    raw = path.read_bytes()
    require(digest(raw) == expected, f"Source bytes differ: {path.name}")
    return raw


def packed_kuid(content, author):
    return None if (content, author) == (0xFFFFFFFF, 0xFFFFFFFF) else ":".join(
        map(str, decode_kuid(struct.pack("<II", author, content))))


def profile_obs_index(raw):
    require(len(raw) == 56 and struct.unpack_from("<II", raw) == (2, 8), "Unknown source profile OBS index")
    slots = list(struct.iter_unpack("<HHB", raw[8:48]))
    require(slots == [(0, 0, 0), (1, 0, 0), (2, 0, 0), (3, 0, 0), (4, 0, 0),
                      (0, 1, 0), (1, 1, 0), (2, 1, 0)], "Unexpected profile OBS slot order or metadata")
    return [f"profile_{x}_{y}.obs" for x, y, _ in slots], raw[48:].hex()


def industry_state(payload, actor):
    properties, property_hash, end = chump_at(payload, 14, len(payload))
    _, _, route_end = chump_at(actor.body, 10, len(actor.body))
    require(payload[14:end] == actor.body[10:route_end], "Industry profile properties differ from the route owner")
    cursor = end

    def take(size):
        nonlocal cursor
        require(0 <= size <= len(payload) - cursor, "Truncated industry product state")
        result = payload[cursor:cursor + size]
        cursor += size
        return result

    def words(count):
        return struct.unpack(f"<{count}I", take(4 * count))

    def product():
        return packed_kuid(*words(2))

    count, = words(1)
    require(count == properties["baseindustry.ipiccollectionsize"][0] and 1 <= count <= 3,
            "Saved industry queues differ from the authored property collection")
    queues = []
    for slot in range(count):
        start = cursor
        version, flags, capacity, quantity, stacks = words(5)
        collection = properties[f"baseindustry.ipiccollection{slot}"]
        configured = collection["queues0"]
        require((version, flags, stacks) == (100, 0, 1) and 0 < quantity <= capacity and
                [capacity] == configured["queue.queuesize"] and [quantity] == configured["queue.initialamount"],
                "Saved industry product queue differs from the authored initial values")
        stack = product()
        stack_amount, stack_word, size = words(3)
        require(stack_amount == quantity and (stack_word, size) in ((0xFFFFFFFF, 0), (0, quantity)),
                "Unrecognized industry product stack or variant buffer")
        variants = take(size)
        selection_word, = words(1)
        current = product()
        filter_version, accepted_count = words(2)
        require(selection_word == filter_version == 0 and accepted_count == 1, "Unrecognized industry product filter")
        accepted = [product() for _ in range(accepted_count)]
        rejected_count, = words(1)
        require(rejected_count == 0 and accepted == [stack] and stack is not None and current is not None,
                "Unexpected industry product filter contents")
        queues.append(dict(name=configured["queue.queuename"], capacity=capacity, quantity=quantity, product=stack,
                           currentProduct=current, allowedProducts=accepted, variantBytes=variants.hex(),
                           offset=start, bytes=cursor - start, sha256=digest(payload[start:cursor])))
    require(payload[cursor:cursor + 4] == struct.pack("<I", 101), "Unrecognized industry suffix after saved queues")
    return dict(propertiesOffset=14, propertiesBytes=end - 14, propertiesSha256=property_hash,
                propertiesMatchRoute=True, queues=queues, remainingOffset=cursor,
                remainingBytes=len(payload) - cursor, remainingSha256=digest(payload[cursor:]))


def partition(raw, name, actors, seen):
    require(raw.startswith(OBS12_HEADER), f"Unrecognized profile OBS introduction in {name}")
    rows, replay = [], bytearray(OBS12_HEADER)
    offset = len(OBS12_HEADER)
    while raw[offset:] != OBS12_END:
        require(offset + PROFILE_ACTOR.size + 4 <= len(raw), f"Truncated profile OBS frame in {name}:{offset}")
        identity, tag, length = PROFILE_ACTOR.unpack_from(raw, offset)
        start = offset + PROFILE_ACTOR.size
        end = start + length
        owner = actors.get(identity)
        require(end + 4 <= len(raw) and owner is not None and identity not in seen and
                owner.tag.encode("ascii") == tag and owner.member == name.replace("profile_", "mapfile_", 1),
                f"Profile OBS frame has no unique exact route owner in {name}:{offset}")
        seen.add(identity)
        payload = raw[start:end]
        tail, = struct.unpack_from("<I", raw, end)
        require(payload.startswith(REFERENCE_PREFIX), f"Unsupported profile OBS body in {name}:{offset}")
        decoded = dict(id=identity, tag=owner.tag, kuid=packed_kuid(*owner.kuid),
                       offset=offset, bytes=end + 4 - offset, sha256=digest(raw[offset:end + 4]),
                       routeMember=owner.member, routeOffset=owner.offset, routeBodySha256=digest(owner.body),
                       payloadOffset=start, payloadBytes=length, payloadSha256=digest(payload), tailWord=tail)
        if tag == b"DNIm":
            require(payload[13:14] == b"\x01", "Industry reference has no authored property block")
            decoded["industryState"] = industry_state(payload, owner)
        else:
            require(payload == REFERENCE_PREFIX + b"\0" and tail == 0, f"Unknown reference state in {name}:{offset}")
        rows.append(decoded)
        replay.extend(PROFILE_ACTOR.pack(identity, tag, length) + payload + struct.pack("<I", tail))
        offset = end + 4
    require(bytes(replay) + OBS12_END == raw, f"Profile OBS reference replay differs in {name}")
    return rows


def rule_source(profile_dir, profile, approved):
    native, bank_hash = rules(profile_dir, profile)
    require(bank_hash == approved["sourceRuleBankSha256"] and native == [
        {key: row[key] for key in rule} for rule, row in zip(native, approved["rules"], strict=True)],
        "Profile4 rule identity, instance or extent disagrees with the retained entry bank")
    replay, rows = bytearray(profile[:16]), []
    for ordinal, row in enumerate(native):
        at, end = row["offset"], row["offset"] + row["frameBytes"]
        identity, marker, content, author, length = MEMBER.unpack_from(profile, at)
        properties_at = row["propertiesOffset"]
        prefix = profile[at + MEMBER.size:properties_at]
        version, extent, flags, slot, placement, label_bytes = RULE_LABEL_PREFIX.unpack_from(prefix)
        label_end = RULE_LABEL_PREFIX.size + label_bytes
        require(at == len(replay) and identity == slot == ordinal and version == 6 and extent == length - 8 and
                flags == b"\0\0\x01" and placement == b"\x01\0\0\0\0" and
                label_bytes > 1 and len(prefix) == label_end + 4 and prefix[label_end - 1:] == b"\0" * 5,
                "Unrecognized ordered profile4 rule prefix")
        label = prefix[RULE_LABEL_PREFIX.size:label_end - 1].decode("utf-8")
        replay.extend(MEMBER.pack(identity, marker, content, author, length) + prefix + profile[properties_at:end])
        rows.append(dict(ruleIndex=ordinal, recordId=identity, offset=at, kuid=row["kuid"],
                         label=label, frameBytes=row["frameBytes"], frameSha256=row["recordSha256"],
                         prefixHex=prefix.hex(), propertiesOffset=properties_at, propertiesBytes=end - properties_at,
                         propertiesSha256=row["propertiesSha256"], instance=row["properties"]))
    end += len(RULE_BANK_TRAILER)
    require(bytes(replay) + RULE_BANK_TRAILER + profile[end:] == profile, "Profile4 rule-bank replay differs")
    return rows, dict(sha256=bank_hash, offset=8, bytes=end - 8,
                      followingBytes=len(profile) - end, followingSha256=digest(profile[end:]))


def prepare(sources, stock_resources):
    route_dir = sources / "highland-trs22-map-source"
    profile_dir = sources / "highland-steaming-chips-session-source"
    entry = json.loads(pinned(sources / "highland-steaming-chips-entry-bank-r1.json", ENTRY_SHA))
    map_export = json.loads(pinned(sources / "highland-trs22-map-source.json", MAP_EXPORT_SHA))
    source_config = pinned(profile_dir / "config.chump", CONFIG_SHA)
    config = parse_chump(source_config)
    route_config = parse_chump(pinned(route_dir / "config.chump", map_export["configSha256"]))
    require((kuid(route_config["kuid"]), kuid(config["map-kuid"]), kuid(config["kuid"])) == (ROUTE, ROUTE, PROFILE),
            "The retained Highland map and Steaming Chips profile do not match")
    route_pins = {row["path"]: row["sha256"] for row in map_export["members"] if row["path"].endswith(".obs")}
    pinned(route_dir / "mapfile_index.obs", route_pins["mapfile_index.obs"])
    owners, members = read_members(route_dir, "obs", 12)
    require({name: row["sha256"] for name, row in members.items()} == {
        name: sha for name, sha in route_pins.items() if name != "mapfile_index.obs"}, "Route OBS owner bytes differ")

    source_pins = entry["sourceMembers"]
    require((entry["routeKuid"], entry["profileKuid"], source_pins["profile.dat"], entry["profileConfigSha256"]) ==
            (ROUTE, PROFILE, PROFILE_SHA, CONFIG_SHA), "The entry bank profile identity or pins differ")
    index = pinned(profile_dir / "profile_index.obs", source_pins["profile_index.obs"])
    names, index_tail = profile_obs_index(index)
    require(set(names) == {name for name in source_pins if name.endswith(".obs") and name != "profile_index.obs"},
            "Profile OBS index differs from the approved source member list")
    seen, banks = set(), {}
    for name in names:
        raw = pinned(profile_dir / name, source_pins[name])
        banks[name] = dict(sha256=digest(raw), bytes=len(raw), records=partition(raw, name, owners, seen))
    counts = Counter(row["tag"] for bank in banks.values() for row in bank["records"])
    require(counts == EXPECTED_REFERENCES, "Incomplete Highland session OBS cohort")

    profile = pinned(profile_dir / "profile.dat", PROFILE_SHA)
    rule_rows, rule_bank = rule_source(profile_dir, profile, entry)
    empty_objects = HEADER9 + TRAILER9
    require(empty_objects == pinned(stock_resources / ORIGINAL_EMPTY_OBS, ORIGINAL_EMPTY_SHA),
            "The empty portable placement bank differs from the retained original comparator")
    receipt = dict(schema="trainzlab-highland-authored-profile-intake/1", routeKuid=ROUTE, profileKuid=PROFILE,
                   sourceSha256=PROFILE_SHA, profileBytes=len(profile), profileConfigSha256=digest(source_config),
                   retainedProfilePins=source_pins,
                   verifiedProfileMembers=["config.chump", "profile.dat", "profile_index.obs", *names],
                   routeObsMembers=route_pins, ruleBank=rule_bank,
                   semantics=dict(rules=rule_rows), obsIndexSha256=digest(index), obsIndexTailHex=index_tail,
                   obsReferenceCounts=dict(counts), obsReferenceBanks=banks, sessionLocalPlacementCount=0,
                   placementProjection=dict(path="profile.obs", bytes=len(empty_objects), sha256=digest(empty_objects),
                                            comparator=ORIGINAL_EMPTY_OBS, comparatorSha256=ORIGINAL_EMPTY_SHA),
                   playableAdmission=False)
    return empty_objects, receipt


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("sources", "stock_resources", "output"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    objects, receipt = prepare(args.sources, args.stock_resources)
    args.output.mkdir()
    (args.output / "profile.obs").write_bytes(objects)
    with (args.output / "profile-intake.json").open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(receipt, stream, ensure_ascii=False, indent=2)
        stream.write("\n")
    print(f"Verified {sum(receipt['obsReferenceCounts'].values())} OBS route references and {len(receipt['semantics']['rules'])} authored rule frames.")


if __name__ == "__main__":
    main()
