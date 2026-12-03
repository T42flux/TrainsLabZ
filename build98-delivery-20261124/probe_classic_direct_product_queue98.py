"""Replay an independently authored simple traincar ProductQueue source."""

import argparse
import json
from pathlib import Path
import struct

from check_local_passive_track_objects98 import chunk
from probe_northbay_water_dat_state98 import (
    BINARY, CAPTURE, CAPTURE_SHA, ELF_SHA, QueueReplay, WATER, call, digest,
    exact_water_archive, pinned, read_soup, require, resolve, stock_context,
)
from read_northbay_industry_dat_body98 import queue


CAPACITY = 27
COUNT = 4
QUEUE_NAME = "tank"


def ku(key):
    user, content, version = key
    return struct.pack("<II", (user & 0x1FFFFFF) | (version << 25), content)


def integer(name, value):
    return chunk(name, 1, struct.pack("<i", value))


def soup(body):
    return b"ACS$" + struct.pack("<III", 1, 0, len(body)) + body


def queue_field(count):
    row = integer("size", CAPACITY) + integer("initial-count", count) + chunk("product-kuid", 13, ku(WATER))
    return chunk("queues", 0, chunk(QUEUE_NAME, 0, row))


class DirectQueueReplay(QueueReplay):
    def __init__(self, native, scene, donor, source, queue_name=QUEUE_NAME):
        self.native, self.scene, self.donor = native, scene, donor
        self.donor_spec = native.read(donor + 0x32C)
        self.soup = read_soup(native, source)
        self.queue_row, self.queue_name = self.source_row("queues", queue_name)

    def native_bytes(self, quantity):
        n = self.native
        definition, state = n.alloc(0x8C), n.alloc(0x1D4)
        call(n, 0x4D0274, [definition])
        call(n, 0x30D470, [definition, self.donor_spec, self.queue_row, self.queue_name])
        require(n.read(definition + 4) == CAPACITY and n.read(definition + 8) == quantity and
                n.read(definition + 0x10) == 0xFFFFFFFF, "Original queue source words differ")
        exact = resolve(n, WATER)
        require(exact and n.read(exact) - n.base == 0xDED758, "Original Water owner differs")
        require(call(n, 0x30B818, [definition, self.donor_spec, self.queue_row]) == 1 and
                n.read(definition + 0x2C) == exact, "Original queue filter differs")
        call(n, 0x30CB80, [state])
        call(n, 0x30B544, [state, self.donor, definition])
        table = n.read(state)
        require(n.read(table + 0x14) - n.base == 0x30B780 and
                n.read(table + 0x18) - n.base == 0x3097E8, "Original queue dispatch differs")
        raw = self.counter_body(state, 0x30B780)
        decoded, end = queue(raw, 0)
        require(end == len(raw) and decoded["quantity"] == quantity and decoded["capacity"] == CAPACITY and
                decoded["allowedProducts"] == ["-3:10004:127"] and not decoded["allowedCategories"] and
                decoded["coverageBytes"] == 0, "Original queue body differs from authored source")
        return dict(sourceSha256=digest(soup(queue_field(quantity))), raw=raw.hex(), words=decoded)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("userdata", type=Path)
    parser.add_argument("receipt", type=Path)
    args = parser.parse_args()
    pinned(BINARY, ELF_SHA)
    pinned(CAPTURE / "manifest.json", CAPTURE_SHA)
    exact_water_archive()
    n, scene, donor = stock_context(args.userdata)
    results = {str(count): DirectQueueReplay(n, scene, donor, soup(queue_field(count))).native_bytes(count)
               for count in (0, COUNT)}
    with args.receipt.open("x", encoding="utf-8", newline="\n") as out:
        json.dump(dict(schema="trainzlab-synthetic-direct-queue-original/1", elfSha256=ELF_SHA,
                       captureSha256=CAPTURE_SHA, cases=results), out, indent=2)
        out.write("\n")
    print(json.dumps({key: case["words"] for key, case in results.items()}))


if __name__ == "__main__":
    main()
