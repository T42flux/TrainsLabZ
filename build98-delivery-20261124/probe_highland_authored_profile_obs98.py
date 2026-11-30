"""Reopen the Highland OBS intake and compare its locations against retained source and ledgers."""

import argparse
import json
from pathlib import Path
import struct

from prepare_highland_authored_profile_obs98 import (
    ORIGINAL_EMPTY_OBS, digest, partition, prepare, profile_obs_index, require, rule_source,
)
from read_partitioned_route_banks98 import read_members


def verify(sources, stock, retained_replay, generated):
    checks = []

    def check(label, condition):
        require(condition, f"Readback failed: {label}")
        checks.append(label)

    def refuse(label, read):
        try:
            read()
        except ValueError as error:
            refusals[label] = str(error)
            checks.append(label)
        else:
            raise ValueError(f"Readback accepted a damaged {label}")

    refusals = {}
    reference = json.loads(retained_replay.read_bytes())["profile"]
    json_bytes = (generated / "profile-intake.json").read_bytes()
    receipt = json.loads(json_bytes)
    observed = (generated / "profile.obs").read_bytes()
    objects, replay = prepare(sources, stock)
    check("deterministic generation", receipt == replay and observed == objects)
    check("empty placement bank matches stock OBS9 bytes", observed == (stock / ORIGINAL_EMPTY_OBS).read_bytes())
    check("exact source rule-bank hash", receipt["ruleBank"]["sha256"] == reference["ruleBankSha256"])
    check("all ordered rule identities, offsets and byte extents", [
        (row["recordId"], row["kuid"], row["offset"], row["frameSha256"], row["propertiesSha256"])
        for row in receipt["semantics"]["rules"]] == [
        (row["id"], ":".join(map(str, row["kuid"])), row["offset"], row["recordSha256"], row["propertiesSha256"])
        for row in reference["rules"]])

    source = sources / "highland-steaming-chips-session-source"
    raw_profile = (source / "profile.dat").read_bytes()
    check("original Profile4 bytes and all five CHUMPs resolve", digest(raw_profile) == receipt["sourceSha256"] and all(
        digest(raw_profile[row["propertiesOffset"]:row["propertiesOffset"] + row["propertiesBytes"]]) == row["propertiesSha256"]
        for row in receipt["semantics"]["rules"]))
    check("unconverted Profile4 tail resolves exactly", digest(raw_profile[1800:]) == receipt["ruleBank"]["followingSha256"])
    check("five recovered labels preserve UTF-8 bytes", [row["label"] for row in receipt["semantics"]["rules"]] == [
        "Настройки машиниста", "Тип управления", "Time and Rate", "Погода", "Команды машиниста"])
    check("all eight source partition hashes and counts agree with retained replay", {
        name: {"sha256": bank["sha256"], "count": len(bank["records"])} for name, bank in receipt["obsReferenceBanks"].items()
    } == reference["actorOverrideMembers"])

    industries = {}
    actual = {}
    for name, bank in receipt["obsReferenceBanks"].items():
        raw = (source / name).read_bytes()
        for row in bank["records"]:
            at = row["offset"]
            payload_at = row["payloadOffset"]
            actual[str(row["id"])] = dict(tag=row["tag"], member=name, offset=at, routeMember=row["routeMember"],
                                          routeOffset=row["routeOffset"], recordSha256=digest(raw[at:at + row["bytes"]]),
                                          bodySha256=digest(raw[payload_at:payload_at + row["payloadBytes"]]),
                                          tailWord=row["tailWord"])
            if state := row.get("industryState"):
                industries[row["id"]] = state
    check("all 397 original route-reference extents and identities match retained replay", actual == reference["actorOverrides"])
    check("six named original industry queues and quantities", {
        key: [(q["name"], q["capacity"], q["quantity"], q["product"]) for q in state["queues"]]
        for key, state in industries.items()} == {
        40: [("woodchips_q", 302500, 121000, "-3:10002:127"), ("gen_goods_q", 108, 45, "-25:1544:127")],
        135: [("logs_q", 41, 28, "-25:1357:127"), ("lumber_q", 36, 2, "-25:988:127"),
              ("woodchips_q", 1210000, 302500, "-3:10002:127")],
        136: [("logs_out", 45, 25, "-25:1357:127")],
    })
    check("Pulp Mill item variants retain their complete byte sequence", industries[40]["queues"][1]["variantBytes"] ==
          "040506070704070305010704070507020404020302050205030207020403050501050102020706020404040403")

    index = bytearray((source / "profile_index.obs").read_bytes())
    index[13] = 0
    refuse("repeated OBS index slot", lambda: profile_obs_index(index))
    actors, _ = read_members(sources / "highland-trs22-map-source", "obs", 12)
    name = "profile_0_0.obs"
    bank = (source / name).read_bytes()
    foreign = bytearray(bank)
    struct.pack_into("<I", foreign, 12, 0xFFFFFFFE)
    refuse("unknown actor owner", lambda: partition(foreign, name, actors, set()))
    refuse("truncated reference partition", lambda: partition(bank[:-1], name, actors, set()))
    bad_queue = bytearray(bank)
    industry = next(row for row in receipt["obsReferenceBanks"][name]["records"] if row["id"] == 135)
    quantity_at = industry["payloadOffset"] + industries[135]["queues"][0]["offset"] + 12
    bad_queue[quantity_at] ^= 1
    refuse("altered authored industry queue quantity", lambda: partition(bad_queue, name, actors, set()))
    entry = json.loads((sources / "highland-steaming-chips-entry-bank-r1.json").read_bytes())
    bad_rule = bytearray(raw_profile)
    bad_rule[16 + 20 + 20] ^= 1
    refuse("altered Profile4 rule label extent", lambda: rule_source(source, bad_rule, entry))
    return dict(passed=True, checks=checks, refusalDetails=refusals, generatedManifestSha256=digest(json_bytes),
                sourceProfileSha256=receipt["sourceSha256"], emptyObs9ComparatorMatched=True,
                referenceActors=len(actual), authoredRules=len(receipt["semantics"]["rules"]),
                industryQueues=sum(len(state["queues"]) for state in industries.values()))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("sources", "stock_resources", "retained_replay", "generated", "receipt"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    report = verify(args.sources, args.stock_resources, args.retained_replay, args.generated)
    with args.receipt.open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(report, stream, indent=2)
        stream.write("\n")
    print(f"Passed {len(report['checks'])} retained-source checks.")


if __name__ == "__main__":
    main()
