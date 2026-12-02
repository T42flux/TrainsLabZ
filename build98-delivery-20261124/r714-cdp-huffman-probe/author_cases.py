"""Encode independently authored token sequences with the pinned host codebooks."""

import argparse
import hashlib
import json
from pathlib import Path
import random
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / 'TrainsLabZ/artifacts/build92-fix2-20261105/vendor'))
from cdpunpack import lzss
from cdpunpack.bitreader import BitReader
from cdpunpack.error import CdpError
from cdpunpack.huffman import AdaptiveHuffmanTree


class StrictBits(BitReader):
    def read_bit(self):
        if self.position >= self.num_bits:
            raise ValueError('Truncated bitstream')
        return super().read_bit()

    def read_bits(self, count):
        if self.position + count > self.num_bits:
            raise ValueError('Truncated bitstream')
        return super().read_bits(count)


class EncoderTree(AdaptiveHuffmanTree):
    def __init__(self, count):
        super().__init__(count)
        self.rescales = 0

    def rebuild(self):
        self.rescales += 1
        super().rebuild()


class Member:
    def __init__(self, mode, level=9):
        self.mode = mode
        self.level = level
        self.bits = []
        self.raw = bytearray()
        self.tokens = EncoderTree(273)
        _, distance_symbols, self.distance_bits = lzss.mode_params(mode)
        self.distances = EncoderTree(distance_symbols)

    def emit(self, tree, symbol):
        path = []
        index = tree.symbol_to_node[symbol]
        while index != tree.root_idx:
            parent = tree.parent[index]
            branch = index - tree.child[parent]
            assert branch in (0, 1)
            path.append(branch)
            index = parent
        self.bits.extend(reversed(path))
        tree.update(symbol)

    def extra(self, value, count):
        assert 0 <= value < 1 << count
        self.bits.extend(value >> bit & 1 for bit in range(count))

    def literal(self, value):
        self.emit(self.tokens, value)
        self.raw.append(value)

    def match(self, length_index, extra, distance):
        length, length_bits = lzss.LENGTH_TABLE[length_index]
        self.emit(self.tokens, 256 + length_index)
        self.extra(extra, length_bits)
        self.emit(self.distances, distance >> self.distance_bits)
        self.extra(distance & ((1 << self.distance_bits) - 1), self.distance_bits)
        # Compute the plain bytes from the authored token plan independently of the codebooks.
        distance = max(1, distance)
        if len(self.raw) < distance:
            history = bytes(distance - len(self.raw)) + self.raw
        else:
            history = self.raw[-distance:]
        total = length + extra + 3
        self.raw.extend((history * ((total + distance - 1) // distance))[:total])

    def bytes(self):
        packed = bytes(sum(bit << j for j, bit in enumerate(self.bits[i:i + 8])) for i in range(0, len(self.bits), 8))
        return bytes([self.mode << 4 | self.level]) + packed


def main(output):
    output.mkdir(exist_ok=False)
    lzss.BitReader = StrictBits
    manifest = []

    def add(name, member, *, size=None, error=None, adjust=lambda data: data, host=True):
        expected = bytes(member.raw)
        size = len(expected) if size is None else size
        encoded = adjust(member.bytes())
        expected = expected[:size]
        if host:
            try:
                raw = lzss.decompress_lzss(encoded, size)
            except (ValueError, CdpError):
                assert error, name
            else:
                assert not error and raw == expected, name
        (output / (name + '.packed')).write_bytes(encoded)
        manifest.append(dict(name=name, size=size, expectedSha256=hashlib.sha256(expected).hexdigest(), error=error,
                             literalRescales=member.tokens.rescales, distanceRescales=member.distances.rescales,
                             hostCompared=host))

    # This short sequence repeats low and high symbols enough for different paths after swaps.
    for mode, level, distance in ((0, 7, 194), (1, 9, 3079), (2, 15, 13287)):
        member = Member(mode, level)
        member.match(7, 2, distance)
        for value in b'CABabc\x00\xffCAB':
            member.literal(value)
        member.match(5, 1, 3)
        member.match(15, 121, 1)
        member.match(0, 0, 0)
        for i in range(distance):
            member.literal((i * 43 + i // 13) & 255)
        member.match(8, 3, distance)
        member.emit(member.tokens, 272)
        add(f'mode-{mode}-backreferences', member)

    member = Member(2)
    for value in b'ABCDE':
        member.literal(value)
    member.match(7, 2, 3)
    add('host-final-copy-clamp', member, size=9)

    # Exercise separate rebuilds of the adaptive literal and distance tables under skewed and mixed traffic.
    randomizer = random.Random(714)
    for mode, skewed in ((0, False), (1, True), (2, False)):
        member = Member(mode)
        for i in range(34_000):
            distance = randomizer.randrange(1 << (8, 12, 14)[mode])
            if skewed and i % 19 != 0:
                distance = 61
            member.match(i % 4, 0, distance)
            if i % 2 == 0:
                member.literal(i % 256)
        assert member.tokens.rescales and member.distances.rescales
        add(f'mode-{mode}-both-codebooks-rescale', member)

    member = Member(1)
    add('empty-size', member)
    member.emit(member.tokens, 272)
    add('premature-end-marker', member, size=1, error='End marker precedes')

    member = Member(0)
    member.emit(member.tokens, 273)
    add('unused-symbol', member, size=1, error='Invalid literal or match symbol')

    member = Member(2)
    member.match(15, 127, 16383)
    add('truncated-distance', member, error='Truncated bitstream', adjust=lambda data: data[:-1])
    add('invalid-mode', member, error='Unsupported mode', adjust=lambda data: bytes([0x39]) + data[1:])
    add('declared-size-over-limit', member, size=64 * 1024 * 1024 + 1, error='outside the member budget', host=False)

    member = Member(1)
    member.literal(0x43)
    add('truncated-first-symbol', member, error='Truncated bitstream', adjust=lambda data: data[:1])
    # The host stops by declared size, so padding after the end marker belongs to the enclosing member.
    member.emit(member.tokens, 272)
    add('member-end-marker-and-padding', member, adjust=lambda data: data + b'\0\0')

    (output / 'manifest.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('output', type=Path)
    main(parser.parse_args().output)
